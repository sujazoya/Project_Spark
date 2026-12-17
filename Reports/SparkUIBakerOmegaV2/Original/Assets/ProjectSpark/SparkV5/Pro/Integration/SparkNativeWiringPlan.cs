using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using ProjectSpark.Gameplay;
using UnityEngine;

namespace ProjectSpark.SparkV5.Pro
{
    /// <summary>An explicitly reviewed practice wiring plan. Never grants achievements or modifies evaluators.</summary>
    [CreateAssetMenu(fileName = "SparkNativeWiringPlan", menuName = "Project Spark/Spark AI/Native Wiring Plan")]
    public sealed class SparkNativeWiringPlan : ScriptableObject
    {
        public enum BoardProcedure
        {
            None, DigitalNexusIsolated, DigitalNexusCommissioning, SiliconBrainCommissioning,
            TransientShieldCommissioning, PulseArchitectCommissioning, BoardFoundryCommissioning, SensorMatrixCommissioning,
            VoltageGuardianCommissioning
        }

        [Serializable]
        public sealed class WireStep
        {
            public string fromId;
            public string toId;
        }

        [Serializable]
        public sealed class ResistorReplacement
        {
            public string slotId, inputId, outputId, supplyId, switchId, graspBand;
            public int resistanceOhms;
        }

        [Serializable]
        public sealed class RecordedDraft
        {
            public int schemaVersion = 1;
            public int levelNumber;
            public string layoutName;
            public string recordedUtc;
            public WireStep[] wires;
            public SparkLevel48Registration.ConstructionControl[] registrationControls;
            public ResistorReplacement replacement;
            public BoardProcedure boardProcedure;
            public bool kelvinProcedure;
            public bool workstationProcedure;
            public string completionSupplyId;
            public bool isolateSupplyBeforeWiring;
        }

        [SerializeField] private int levelNumber;
        [SerializeField] private string layoutName;
        [SerializeField, TextArea] private string schematicReference;
        [SerializeField] private string reviewedBy;
        [SerializeField] private bool approved;
        [SerializeField, HideInInspector] private string approvedDigest;
        [SerializeField, HideInInspector] private SparkLevelDefinition reviewedDefinition;
        [SerializeField, HideInInspector] private SparkLevelLayout reviewedLayout;
        [SerializeField, HideInInspector] private string reviewedRevision;
        [SerializeField, HideInInspector] private string reviewedEngineeringInputs;
        [SerializeField, HideInInspector] private string revisionApprovalDigest;
        [SerializeField] private List<WireStep> wires = new List<WireStep>();
        [SerializeField] private SparkLevel48Registration.ConstructionControl[] registrationControls;
        [SerializeField] private ResistorReplacement replacement;
        [SerializeField] private BoardProcedure boardProcedure;
        [SerializeField] private bool kelvinProcedure;
        [SerializeField] private bool workstationProcedure;
        [SerializeField] private string completionSupplyId;
        [SerializeField] private bool isolateSupplyBeforeWiring;

        public int LevelNumber => levelNumber;
        public string LayoutName => layoutName;
        public IReadOnlyList<WireStep> Wires => wires;
        public ResistorReplacement Replacement => replacement is { resistanceOhms: > 0 } ? replacement : null;
        public BoardProcedure NativeBoardProcedure => boardProcedure;
        public bool KelvinProcedure => kelvinProcedure;
        public bool WorkstationProcedure => workstationProcedure;
        public string CompletionSupplyId => completionSupplyId;
        public bool IsolateSupplyBeforeWiring => isolateSupplyBeforeWiring;
        public IReadOnlyList<SparkLevel48Registration.ConstructionControl> RegistrationControls =>
            registrationControls ?? Array.Empty<SparkLevel48Registration.ConstructionControl>();
        public string Reviewer => reviewedBy;
        public string SchematicReference => schematicReference;
        public bool HasRevisionReview => !string.IsNullOrEmpty(revisionApprovalDigest);
        public bool HasRecordedApproval => approved;
        public string ReviewedRevision => reviewedRevision;

        public bool MatchesReviewedLayout(SparkLevelDefinition definition, SparkLevelLayout source, out string error)
        {
            error = null;
            if (!IsApproved || !HasRevisionReview)
                error = "The plan requires an explicit layout revision review.";
            else if (!definition || !source || reviewedDefinition != definition || reviewedLayout != source ||
                     source.LevelDefinition != definition || revisionApprovalDigest != ComputeRevisionDigest())
                error = "Reviewed layout identity or revision has changed.";
            return error == null;
        }

#if UNITY_EDITOR
        public bool ValidateStoredAuthoredRevision(out string error)
        {
            if (!MatchesReviewedLayout(reviewedDefinition, reviewedLayout, out error)) return false;
            if (!string.IsNullOrEmpty(reviewedEngineeringInputs))
            {
                string current = SparkEngineeringSourceRevision.Capture(reviewedDefinition, reviewedLayout, schematicReference.Split('|'));
                if (current == reviewedEngineeringInputs) return true;
                error = "Authored engineering inputs changed after review. " +
                    SparkEngineeringSourceRevision.DescribeChanges(reviewedEngineeringInputs, current);
                return false;
            }
            if (AuthoredRevision(reviewedDefinition, reviewedLayout, schematicReference) == reviewedRevision ||
                ComputeAuthoredRevision(reviewedDefinition, reviewedLayout, schematicReference, normalizeLineEndings: false) == reviewedRevision)
                return true;
            error = "Authored layout or definition changed after review.";
            return false;
        }

        public static string AuthoredRevision(SparkLevelDefinition definition, SparkLevelLayout layout, string evidence = null) =>
            ComputeAuthoredRevision(definition, layout, evidence, normalizeLineEndings: true);

        internal static string WorkstationDrawingPath(int level) =>
            "Assets/My_Assets/_Project_Spark/Scripts/ProjectSpark/AI/Visual-Teaching-System/Runtime/Level Draw System/Levels/" +
            $"Level_{level}_Drawing.asset";

        private static string ComputeAuthoredRevision(SparkLevelDefinition definition, SparkLevelLayout layout,
            string evidence, bool normalizeLineEndings)
        {
            if (!definition || !layout) return string.Empty;
            string entry = UnityEditor.AssetDatabase.GetAssetPath(definition);
            string prefab = UnityEditor.AssetDatabase.GetAssetPath(layout);
            if (string.IsNullOrEmpty(entry) || string.IsNullOrEmpty(prefab)) return string.Empty;
            string[] dependencies = UnityEditor.AssetDatabase.GetDependencies(prefab);
            Array.Sort(dependencies, StringComparer.Ordinal);
            var inputs = new StringBuilder().Append(entry).Append(':').Append(HashAuthoredFile(entry, normalizeLineEndings));
            for (int i = 0; i < dependencies.Length; i++)
                if (dependencies[i].EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                    inputs.Append('\n').Append(dependencies[i]).Append(':').Append(HashAuthoredFile(dependencies[i], normalizeLineEndings));
            foreach (string source in (evidence ?? string.Empty).Split('|'))
            {
                int separator = source.IndexOf('#');
                if (separator <= 0) continue;
                string controller = source.Substring(0, separator);
                if (controller.StartsWith("Assets/", StringComparison.Ordinal) &&
                    controller.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                {
                    if (!UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.MonoScript>(controller))
                        return string.Empty;
                    inputs.Append('\n').Append(controller).Append(':').Append(HashAuthoredFile(controller, normalizeLineEndings));
                }
                else if (controller.StartsWith("Game-Creations/Level Creations/", StringComparison.Ordinal) &&
                    controller.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
                {
                    if (!System.IO.File.Exists(controller)) return string.Empty;
                    inputs.Append('\n').Append(controller).Append(':').Append(HashAuthoredFile(controller, normalizeLineEndings));
                }
                else if (controller == "Assets/My_Assets/_Project_Spark/Prefabs/Levels/Level_98_Layout/PIS6_Training_Profile.asset")
                {
                    if (!UnityEditor.AssetDatabase.LoadAssetAtPath<SparkLevel98Profile>(controller)) return string.Empty;
                    inputs.Append('\n').Append(controller).Append(':').Append(HashAuthoredFile(controller, normalizeLineEndings));
                }
                else if (controller == "Assets/My_Assets/_Project_Spark/Prefabs/Levels/Level_96_Layout/Level96/Data/SMX4_Educational_Design.asset")
                {
                    if (!UnityEditor.AssetDatabase.LoadAssetAtPath<SparkLevel103Design>(controller)) return string.Empty;
                    inputs.Append('\n').Append(controller).Append(':').Append(HashAuthoredFile(controller, normalizeLineEndings));
                }
                else if (controller == WorkstationDrawingPath(21) || controller == WorkstationDrawingPath(25))
                {
                    if (!UnityEditor.AssetDatabase.LoadMainAssetAtPath(controller)) return string.Empty;
                    inputs.Append('\n').Append(controller).Append(':').Append(HashAuthoredFile(controller, normalizeLineEndings));
                }
                else if (controller == "Assets/My_Assets/_Project_Spark/Prefabs/Levels/Level_97_Layout/Level97/Data/VGR5_Educational_Design.asset")
                {
                    if (!UnityEditor.AssetDatabase.LoadAssetAtPath<SparkLevel104Design>(controller)) return string.Empty;
                    inputs.Append('\n').Append(controller).Append(':').Append(HashAuthoredFile(controller, normalizeLineEndings));
                }
            }
            using SHA256 sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(inputs.ToString()))).Replace("-", "");
        }

        private static string HashAuthoredFile(string path, bool normalizeLineEndings)
        {
            using SHA256 sha = SHA256.Create();
            var bytes = System.IO.File.ReadAllBytes(path);
            int length = bytes.Length;
            if (normalizeLineEndings)
            {
                // Unity YAML and C# inputs are text. CRLF and LF checkouts
                // have identical authored content; all other bytes still count.
                length = 0;
                for (int i = 0; i < bytes.Length; i++)
                {
                    if (bytes[i] == 13 && i + 1 < bytes.Length && bytes[i + 1] == 10) continue;
                    bytes[length++] = bytes[i];
                }
            }
            return BitConverter.ToString(sha.ComputeHash(bytes, 0, length)).Replace("-", "");
        }

        public bool ReviewAuthoredRevision(SparkLevelDefinition definition, SparkLevelLayout layout, out string error)
        {
            error = null;
            if (!IsApproved || !definition || !layout || layout.LevelDefinition != definition ||
                LevelNumber != definition.LevelNumber || LayoutName != layout.name)
            { error = "An existing approved plan and its exact authored definition and layout are required."; return false; }
            string records = SparkEngineeringSourceRevision.Capture(definition, layout, schematicReference.Split('|'));
            string revision = AuthoredRevision(definition, layout, schematicReference);
            if (string.IsNullOrEmpty(records) || string.IsNullOrEmpty(revision))
            { error = "The authored layout or definition is unsaved."; return false; }
            reviewedDefinition = definition;
            reviewedLayout = layout;
            reviewedEngineeringInputs = records;
            reviewedRevision = revision;
            revisionApprovalDigest = ComputeRevisionDigest();
            return true;
        }
#endif
        public bool IsApproved => approved && !string.IsNullOrWhiteSpace(reviewedBy) &&
            !string.IsNullOrWhiteSpace(schematicReference) &&
            string.Equals(approvedDigest, ComputeDigest(), StringComparison.Ordinal);

        public void LoadDraft(RecordedDraft draft)
        {
            if (draft == null) throw new ArgumentNullException(nameof(draft));
            levelNumber = draft.levelNumber;
            layoutName = draft.layoutName;
            wires.Clear();
            registrationControls = draft.registrationControls == null
                ? null : (SparkLevel48Registration.ConstructionControl[])draft.registrationControls.Clone();
            replacement = draft.replacement;
            boardProcedure = draft.boardProcedure;
            kelvinProcedure = draft.kelvinProcedure;
            workstationProcedure = draft.workstationProcedure;
            completionSupplyId = draft.completionSupplyId;
            isolateSupplyBeforeWiring = draft.isolateSupplyBeforeWiring;
            if (draft.wires != null)
                for (int i = 0; i < draft.wires.Length; i++)
                    if (draft.wires[i] != null)
                        wires.Add(new WireStep { fromId = draft.wires[i].fromId, toId = draft.wires[i].toId });
            approved = false;
            approvedDigest = string.Empty;
            reviewedBy = string.Empty;
            schematicReference = string.Empty;
            reviewedDefinition = null;
            reviewedLayout = null;
            reviewedEngineeringInputs = string.Empty;
            reviewedRevision = revisionApprovalDigest = string.Empty;
        }

        public bool TryApprove(string reviewer, string schematic, out string error)
        {
            reviewedDefinition = null;
            reviewedLayout = null;
            reviewedEngineeringInputs = string.Empty;
            reviewedRevision = revisionApprovalDigest = string.Empty;
            reviewedBy = reviewer == null ? string.Empty : reviewer.Trim();
            schematicReference = schematic == null ? string.Empty : schematic.Trim();
            approved = false;
            approvedDigest = string.Empty;
            if (!Validate(out error)) return false;
            approvedDigest = ComputeDigest();
            approved = true;
            return true;
        }

        public bool Validate(out string error)
        {
            if (!ValidateStructure(out error)) return false;
            if (string.IsNullOrWhiteSpace(reviewedBy) || string.IsNullOrWhiteSpace(schematicReference))
                error = "Reviewer and verified schematic reference are required.";
            return error == null;
        }

        public bool ValidateStructure(out string error)
        {
            error = null;
            if (levelNumber < 1 || levelNumber > 9999 || string.IsNullOrWhiteSpace(layoutName))
                error = "A valid level number and layout name are required.";
            else if (isolateSupplyBeforeWiring && string.IsNullOrWhiteSpace(completionSupplyId) ||
                !string.IsNullOrWhiteSpace(completionSupplyId) && (workstationProcedure || kelvinProcedure ||
                    boardProcedure != BoardProcedure.None || Replacement != null || RegistrationControls.Count != 0))
                error = "Commissioning power requires an exact supply and a stand-alone wiring procedure.";
            else if (workstationProcedure && (kelvinProcedure || boardProcedure != BoardProcedure.None ||
                Replacement != null || RegistrationControls.Count != 0 ||
                !SparkWorkstationConstruction.MatchesWires(levelNumber, wires)))
                error = "The workstation plan requires its exact authored stock procedure and ordered wire pairs.";
            else if (kelvinProcedure && (levelNumber != 37 || boardProcedure != BoardProcedure.None ||
                     Replacement != null || RegistrationControls.Count != 0 || wires?.Count != 7))
                error = "The Kelvin procedure requires its exact seven connections and dedicated Level 37 controller.";
            else if (boardProcedure != BoardProcedure.None)
            {
                int expectedLevel = boardProcedure switch
                {
                    BoardProcedure.DigitalNexusIsolated or BoardProcedure.DigitalNexusCommissioning => 100,
                    BoardProcedure.SiliconBrainCommissioning => 99,
                    BoardProcedure.TransientShieldCommissioning => 98,
                    BoardProcedure.PulseArchitectCommissioning => 95,
                    BoardProcedure.BoardFoundryCommissioning => 94,
                    BoardProcedure.SensorMatrixCommissioning => 96,
                    BoardProcedure.VoltageGuardianCommissioning => 97,
                    _ => 0
                };
                if (levelNumber != expectedLevel ||
                    wires?.Count > 0 || RegistrationControls.Count != 0 || Replacement != null)
                    error = "The board procedure requires its exact level and a dedicated plan.";
                return error == null;
            }
            else if (wires == null || wires.Count == 0)
                error = "The plan contains no wires.";
            else
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < wires.Count; i++)
                {
                    WireStep w = wires[i];
                    if (w == null || string.IsNullOrWhiteSpace(w.fromId) ||
                        string.IsNullOrWhiteSpace(w.toId) || w.fromId == w.toId)
                        { error = "Invalid endpoints at step " + (i + 1); break; }
                    string a = w.fromId.Trim(), b = w.toId.Trim();
                    string pair = string.CompareOrdinal(a, b) < 0 ? a + "\n" + b : b + "\n" + a;
                    if (!seen.Add(pair)) { error = "Duplicate wire at step " + (i + 1); break; }
                }
            }
            if (error == null && RegistrationControls.Count != 0)
            {
                var native = SparkLevel48Registration.ConstructionProcedure;
                if (levelNumber != 48 || RegistrationControls.Count != native.Count)
                    error = "The plan does not contain the complete native registration procedure.";
                else
                    for (int i = 0; i < native.Count; i++)
                        if (registrationControls[i] != native[i])
                        { error = "Registration controls are out of authored order at step " + (i + 1); break; }
            }
            if (error == null && Replacement is { } part &&
                (RegistrationControls.Count != 0 || levelNumber < 11 || levelNumber > 15 ||
                 string.IsNullOrWhiteSpace(part.slotId) || string.IsNullOrWhiteSpace(part.supplyId) ||
                 string.IsNullOrWhiteSpace(part.switchId) || string.IsNullOrWhiteSpace(part.graspBand) ||
                 string.IsNullOrWhiteSpace(part.inputId) || string.IsNullOrWhiteSpace(part.outputId) ||
                 part.inputId == part.outputId ||
                 !wires.Exists(wire => wire.fromId == part.inputId || wire.toId == part.inputId) ||
                 !wires.Exists(wire => wire.fromId == part.outputId || wire.toId == part.outputId)))
                error = "Resistor replacement requires the exact workstation, terminals, controls and stock grip.";
            return error == null;
        }

        private string ComputeDigest()
        {
            var text = new StringBuilder().Append(levelNumber).Append('|').Append(layoutName)
                .Append('|').Append(schematicReference).Append('|').Append(reviewedBy);
            if (wires != null)
                for (int i = 0; i < wires.Count; i++)
                    text.Append('\n').Append(wires[i]?.fromId).Append("->").Append(wires[i]?.toId);
            if (registrationControls != null)
                foreach (var control in registrationControls)
                    text.Append("\nregistration-control:").Append((int)control);
            if (Replacement is { } part)
                text.Append("\nresistor-replacement:").Append(part.resistanceOhms).Append('|').Append(part.slotId)
                    .Append('|').Append(part.inputId).Append('|').Append(part.outputId).Append('|')
                    .Append(part.supplyId).Append('|').Append(part.switchId).Append('|').Append(part.graspBand);
            if (kelvinProcedure) text.Append("\nkelvin-procedure:Level37");
            if (workstationProcedure) text.Append("\nworkstation-procedure:").Append(levelNumber);
            if (!string.IsNullOrWhiteSpace(completionSupplyId))
                text.Append("\ncompletion-supply:").Append(completionSupplyId).Append('|').Append(isolateSupplyBeforeWiring);
            if (boardProcedure != BoardProcedure.None)
                text.Append("\nboard-procedure:").Append((int)boardProcedure);
            using (SHA256 sha = SHA256.Create())
            {
                byte[] digest = sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()));
                return BitConverter.ToString(digest).Replace("-", "");
            }
        }

        private string ComputeRevisionDigest()
        {
            using SHA256 sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(
                Encoding.UTF8.GetBytes(approvedDigest + "\n" + reviewedRevision +
                    (string.IsNullOrEmpty(reviewedEngineeringInputs) ? "" : "\n" + reviewedEngineeringInputs)))).Replace("-", "");
        }

        private void OnValidate()
        {
            // An edited plan automatically loses its *effective* approval through the digest mismatch.
        }
    }
}
