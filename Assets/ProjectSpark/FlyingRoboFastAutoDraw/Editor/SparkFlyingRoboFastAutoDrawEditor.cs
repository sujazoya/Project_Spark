#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ProjectSpark.SparkV5.Pro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ProjectSpark.FlyingRoboFastAutoDraw;

namespace ProjectSpark.FlyingRoboFastAutoDraw.Editor
{
    /// <summary>
    /// One-click integration with the REAL SparkNativeWireCinematic, with exact-anchor
    /// verification and a file backup outside Assets. Never replaces the native executor.
    /// </summary>
    public sealed class SparkFlyingRoboFastAutoDrawEditor : EditorWindow
    {
        private const string MenuRoot = "Project Spark/SUPER AI/Flying Robo/Fast Auto Draw v6/";
        private const string CinematicName = "SparkNativeWireCinematic.cs";
        private const string PatchTag = "SPARK_FAST_AUTODRAW_V6_POLICY_BEGIN";
        private Vector2 scroll;
        private string last = "Ready. Select the ACTIVE Flying Robo / SparkV5Pro root in the Hierarchy.";

        [MenuItem(MenuRoot + "Open Control Center")]
        private static void Open() => GetWindow<SparkFlyingRoboFastAutoDrawEditor>("Flying Robo Fast Auto Draw v6");

        [MenuItem(MenuRoot + "ONE CLICK: Setup Flying Robo + Flight-First")]
        private static void InstallAll()
        {
            string summary = "";
            if (!TryGetSelectedSpark(out GameObject root, out string choose))
            {
                EditorUtility.DisplayDialog("Select Flying Robo", choose, "OK");
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Close Play Mode", "Apply this integration in Edit Mode only.", "OK");
                return;
            }
            if (!EditorUtility.DisplayDialog("Enable Flight-First Auto Draw",
                "Selected: " + root.name + "\n\n" +
                "This adds ONE monitoring component to the selected Executive and patches " +
                "the existing native cinematic to prefer collision-checked flight in Auto mode. " +
                "The source is backed up outside Assets. Level 20 remains excluded. " +
                "NO plans, levels, wire limits or approvals are modified.", "Apply", "Cancel"))
                return;

            var monitor = root.GetComponent<SparkFlyingRoboFastAutoDraw>();
            if (!monitor)
            {
                monitor = Undo.AddComponent<SparkFlyingRoboFastAutoDraw>(root);
                summary += "Attached the Fast Auto Draw monitor.\n";
            }
            else summary += "Monitor already attached; no duplicate created.\n";
            monitor.BindExisting();
            EditorUtility.SetDirty(monitor);
            if (PrefabUtility.IsPartOfPrefabInstance(root))
                PrefabUtility.RecordPrefabInstancePropertyModifications(monitor);
            if (root.scene.IsValid()) EditorSceneManager.MarkSceneDirty(root.scene);

            if (TryPatchCinematic(out string patch)) summary += "Native flight-first integration: " + patch + "\n";
            else summary += "Native flight-first integration NOT applied: " + patch +
                "\nThe monitor remains safe but flight-first mode will be unavailable until source compatibility is resolved.\n";
            if (TryPatchFlightCache(out string cache)) summary += "Flight motion memory: " + cache;
            else summary += "Flight motion memory NOT applied: " + cache;
            Debug.Log("[Spark Fast Auto Draw v6] " + summary);
            EditorUtility.DisplayDialog("Fast Auto Draw v6", summary +
                "\n\nWait for Unity compilation. Test an eligible approved level in Play Mode and export the journal.", "OK");
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Flying Robo Fast Auto Draw v6", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("This integrates with the existing Flight Controller, Engineering Hub and native Wire Tool. " +
                "It does not auto-approve plans, fabricate connections or override electrical safety.", MessageType.Info);
            GameObject selected = Selection.activeGameObject;
            EditorGUILayout.LabelField("Selected", selected ? selected.name : "None — select the active SparkV5Pro root");
            EditorGUILayout.Space();
            if (GUILayout.Button("1 — ONE CLICK: SETUP + FLIGHT-FIRST", GUILayout.Height(36))) InstallAll();
            if (GUILayout.Button("2 — AUDIT SELECTED CHARACTER")) last = AuditSelected();
            if (GUILayout.Button("3 — CHECK SOURCE PATCH"))
            {
                if (TryFindCinematicSource(out string path, out string why))
                    last = path + ": " + (File.ReadAllText(path).Contains(PatchTag) ? "v6 patch is present." : "v6 patch is NOT present.");
                else last = why;
            }
            if (GUILayout.Button("4 — EXPORT LIVE JOURNAL (Play Mode)"))
                last = ExportJournal();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Live runtime information", EditorStyles.boldLabel);
            if (Application.isPlaying)
            {
                var host = selected ? selected.GetComponent<SparkFlyingRoboFastAutoDraw>() : null;
                if (!host) host = UnityEngine.Object.FindFirstObjectByType<SparkFlyingRoboFastAutoDraw>();
                EditorGUILayout.HelpBox(host ? host.Status : "No runtime Fast Auto Draw component found in the active scene.", MessageType.None);
                if (host != null) EditorGUILayout.LabelField("Journal entries", host.Journal.Count.ToString());
            }
            else EditorGUILayout.HelpBox("Enter Play Mode to see actual Flight, Hub and Wire Tool statuses.", MessageType.None);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.TextArea(last, GUILayout.MinHeight(88));
            EditorGUILayout.EndScrollView();
        }

        private static bool TryGetSelectedSpark(out GameObject root, out string diagnostic)
        {
            root = null;
            var selected = Selection.activeGameObject;
            if (!selected)
            {
                diagnostic = "Select the CURRENT Flying Robo / SparkV5Pro object in the scene Hierarchy.";
                return false;
            }
            var executive = selected.GetComponentInParent<SparkProExecutive>();
            if (!executive)
            {
                diagnostic = "The selected object is not part of a SparkProExecutive. Select its actual Executive root.";
                return false;
            }
            root = executive.gameObject;
            if (!root.GetComponent<SparkEngineeringControlHub>() ||
                !root.GetComponent<SparkNativeWireCinematic>() ||
                !root.GetComponent<SparkNativeWireDirector>() ||
                !root.GetComponent<SparkV5FlightController>())
            {
                diagnostic = "The selected Executive lacks a required Hub, native cinematic, director or flight controller. " +
                    "Do not attach this upgrade to an unrelated character.";
                return false;
            }
            diagnostic = "Ready: " + root.name;
            return true;
        }

        private static string AuditSelected()
        {
            if (!TryGetSelectedSpark(out GameObject root, out string problem)) return problem;
            var f = root.GetComponent<SparkV5FlightController>();
            var monitor = root.GetComponent<SparkFlyingRoboFastAutoDraw>();
            var hub = root.GetComponent<SparkEngineeringControlHub>();
            var director = root.GetComponent<SparkNativeWireDirector>();
            var cinematic = root.GetComponent<SparkNativeWireCinematic>();
            return "Executive: " + root.name + "\n" +
                "Native Director: " + (director ? "FOUND" : "MISSING") + "\n" +
                "Native Cinematic: " + (cinematic ? "FOUND" : "MISSING") + "\n" +
                "Engineering Hub: " + (hub ? "FOUND" : "MISSING") + "\n" +
                "Flight Controller: " + (f ? (f.AllowAutoWiringFlight ? "ENABLED" : "AUTO WIRE FLIGHT DISABLED") : "MISSING") + "\n" +
                "Fast Auto Draw: " + (monitor ? (monitor.FlightFirstSourceAvailable ? "ATTACHED; PATCH AVAILABLE" : "ATTACHED; SOURCE PATCH MISSING") : "NOT ATTACHED") + "\n" +
                "IMPORTANT: Type presence is NOT a Play Mode pass or native connection proof.";
        }

        private static bool TryFindCinematicSource(out string sourceFile, out string diagnostic)
        {
            sourceFile = null;
            var hits = new List<string>();
            string[] guids = AssetDatabase.FindAssets("SparkNativeWireCinematic t:MonoScript");
            for (int i = 0; i < guids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (p.EndsWith("/" + CinematicName, StringComparison.OrdinalIgnoreCase) &&
                    p.StartsWith("Assets/", StringComparison.Ordinal)) hits.Add(p);
            }
            if (hits.Count != 1)
            {
                diagnostic = "Expected exactly one live SparkNativeWireCinematic.cs, found " + hits.Count +
                    ". Resolve duplicate native executors before patching.";
                return false;
            }
            sourceFile = Path.GetFullPath(hits[0]);
            diagnostic = hits[0];
            return true;
        }

        private static bool TryPatchCinematic(out string detail)
        {
            if (!TryFindCinematicSource(out string file, out detail)) return false;
            string original = File.ReadAllText(file);
            if (original.Contains(PatchTag))
            {
                detail = "Already applied; no changes made.";
                return true;
            }
            string normalized = original.Replace("\r\n", "\n");
            const string field = "        [SerializeField] private bool autoFlyWhenWalkingCannotReach = true;";
            const string first = "            if (!stillValid() || !terminal || !SocketIsClear(terminal, layout)) yield break;";
            const string second = "            Stage = CableStage.Prepare;\n            character.FocusOn(a.transform);";
            if (Count(normalized, field) != 1 || Count(normalized, first) != 1 || Count(normalized, second) != 1 ||
                !normalized.Contains("private IEnumerator ApproachWireTerminal(") ||
                !normalized.Contains("private IEnumerator PerformNativeCable(") ||
                !normalized.Contains("private IEnumerator FlyNear(") ||
                !normalized.Contains("private IEnumerator PerformTelescopicNativeCable("))
            {
                detail = "The installed cinematic differs from the inspected Spark V5 source. " +
                    "The patch was NOT applied. Share the current SparkNativeWireCinematic.cs for a targeted update.";
                return false;
            }

            const string flightField = "\n        // SPARK_FAST_AUTODRAW_V6_POLICY_BEGIN\n" +
                "        [SerializeField] private bool preferFlightForOriginalHand;\n" +
                "        // SPARK_FAST_AUTODRAW_V6_POLICY_END";

            const string sourceBranch = "\n            // SPARK_FAST_AUTODRAW_V6_APPROACH_BEGIN\n" +
                "            // An original-hand operation uses flight first when its current pose is not reachable.\n" +
                "            // Existing FlyNear applies the real full-body collision, IK, table and reach checks.\n" +
                "            if (preferFlightForOriginalHand && allowOriginalHand && !pointer &&\n" +
                "                autoFlyWhenWalkingCannotReach && flight && flight.AllowAutoWiringFlight &&\n" +
                "                !flight.ManualFlightIsBusy && telescopicBridge &&\n" +
                "                !telescopicBridge.CanReachWithOriginalHand(terminal))\n" +
                "            {\n" +
                "                yield return FlyNear(terminal, stillValid,\n" +
                "                    \"Using a collision-checked flight-first approach for my original hand.\", originalHand: true);\n" +
                "                yield break;\n" +
                "            }\n" +
                "            // SPARK_FAST_AUTODRAW_V6_APPROACH_END";

            const string cableBranch = "\n            // SPARK_FAST_AUTODRAW_V6_CABLE_BEGIN\n" +
                "            // Prefer one bounded flight approach to repeated floor stance searches.\n" +
                "            // Native cable creation, lead limits and approvals are NOT changed here.\n" +
                "            if (preferFlightForOriginalHand && autoFlyWhenWalkingCannotReach && flight &&\n" +
                "                flight.AllowAutoWiringFlight && !flight.ManualFlightIsBusy &&\n" +
                "                telescopicBridge && telescopicBridge.IsRightArmResting &&\n" +
                "                (!telescopicBridge.CanReachWithOriginalHand(a.transform) ||\n" +
                "                 !telescopicBridge.CanDrawTo(b.transform) ||\n" +
                "                 !BoardRestFits(transform.position, transform.rotation)))\n" +
                "            {\n" +
                "                yield return FlyNear(a.transform, stillValid,\n" +
                "                    \"Planning a direct, collision-checked hover position for native wiring.\", originalHand: true);\n" +
                "                if (failure != null || !stillValid()) yield break;\n" +
                "                if (telescopicBridge.CanReachWithOriginalHand(a.transform))\n" +
                "                {\n" +
                "                    if (BoardRestFits(transform.position, transform.rotation) &&\n" +
                "                        telescopicBridge.CanDrawTo(b.transform))\n" +
                "                    {\n" +
                "                        yield return PerformTelescopicNativeCable(a, b, port, layout, stillValid, canHover);\n" +
                "                        yield break;\n" +
                "                    }\n" +
                "                    if (flight.IsFlying)\n" +
                "                    {\n" +
                "                        // Carry flight remains subject to the real live lead and arm limits.\n" +
                "                        yield return PerformTelescopicNativeCable(a, b, port, layout, stillValid, canHover, flightCarry: true);\n" +
                "                        yield break;\n" +
                "                    }\n" +
                "                }\n" +
                "            }\n" +
                "            // SPARK_FAST_AUTODRAW_V6_CABLE_END";

            string patched = normalized.Replace(field, field + flightField)
                .Replace(first, first + sourceBranch)
                .Replace(second, second + cableBranch);
            if (patched == normalized || Count(patched, PatchTag) != 1 ||
                Count(patched, "SPARK_FAST_AUTODRAW_V6_CABLE_BEGIN") != 1 ||
                Count(patched, "SPARK_FAST_AUTODRAW_V6_APPROACH_BEGIN") != 1)
            {
                detail = "Patch verification failed before writing. No source files changed.";
                return false;
            }
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string backupFolder = Path.Combine(projectRoot, "SparkBackups", "FastAutoDraw_v6_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(backupFolder);
            File.Copy(file, Path.Combine(backupFolder, CinematicName), false);
            if (File.Exists(file + ".meta")) File.Copy(file + ".meta", Path.Combine(backupFolder, CinematicName + ".meta"), false);
            File.WriteAllText(file, original.Contains("\r\n") ? patched.Replace("\n", "\r\n") : patched,
                new UTF8Encoding(false));
            AssetDatabase.Refresh();
            detail = "Applied to " + file + ". Backup: " + backupFolder;
            return true;
        }

        // An optional, additive fast-path for previously successful flight poses.
        // All live occupancy, reach, recovery and route checks are ALWAYS repeated.
        private static bool TryPatchFlightCache(out string detail)
        {
            string file = null;
            string[] guids = AssetDatabase.FindAssets("SparkV5FlightController t:MonoScript");
            int count = 0;
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (path.EndsWith("/SparkV5FlightController.cs", StringComparison.OrdinalIgnoreCase))
                { file = Path.GetFullPath(path); count++; }
            }
            if (count != 1)
            {
                detail = "Expected one existing flight source, found " + count + ".";
                return false;
            }
            string original = File.ReadAllText(file);
            if (original.Contains("SPARK_FAST_AUTODRAW_V6_CACHE_BEGIN"))
            {
                detail = "Already applied; no changes made.";
                return true;
            }
            string normalized = original.Replace("\r\n", "\n");
            const string declarationAnchor = "        private readonly List<Candidate> candidates = new List<Candidate>(5760);";
            const string sceneAnchor = "            StopMotionAndHover();\n            // Object is often destroyed/reloaded here;";
            const string searchAnchor = "            candidates.Clear();\n            selectedApproach = false;";
            const string successAnchor = "                    lastSucceeded = true;\n                    SuccessfulApproaches++;";
            if (Count(normalized, declarationAnchor) != 1 || Count(normalized, sceneAnchor) != 1 ||
                Count(normalized, searchAnchor) != 1 || Count(normalized, successAnchor) != 1 ||
                !normalized.Contains("private bool TrySelectArmApproach(") ||
                !normalized.Contains("public IEnumerator FlyToArmReach("))
            {
                detail = "Current flight API does not match the tested source anchors. " +
                    "No flight source was changed; request a version-specific patch.";
                return false;
            }
            const string cacheFields = "\n        // SPARK_FAST_AUTODRAW_V6_CACHE_BEGIN\n" +
                "        private struct FastCachedHover\n" +
                "        {\n" +
                "            public Vector3 Contact;\n" +
                "            public Vector3 ShoulderLocal;\n" +
                "            public float Reach;\n" +
                "            public FlightPose Pose;\n" +
                "        }\n" +
                "        // Cache only verified destinations; never cached executable routes.\n" +
                "        private readonly Dictionary<int, FastCachedHover> fastHoverCache =\n" +
                "            new Dictionary<int, FastCachedHover>(32);\n" +
                "        // SPARK_FAST_AUTODRAW_V6_CACHE_END";
            const string cacheSearch = "\n            // SPARK_FAST_AUTODRAW_V6_RECHECK_BEGIN\n" +
                "            if (fastHoverCache.TryGetValue(terminal.GetInstanceID(), out var saved))\n" +
                "            {\n" +
                "                Vector3 currentShoulderLocal = Quaternion.Inverse(transform.rotation) *\n" +
                "                    (shoulder.position - transform.position);\n" +
                "                Vector3 predictedShoulder = saved.Pose.Position + saved.Pose.Rotation * currentShoulderLocal;\n" +
                "                if ((saved.Contact - terminal.position).sqrMagnitude < .0001f &&\n" +
                "                    Mathf.Abs(saved.Reach - usableArmReach) < .045f &&\n" +
                "                    (saved.ShoulderLocal - currentShoulderLocal).sqrMagnitude < .0036f &&\n" +
                "                    workspace.Contains(saved.Pose.Position) &&\n" +
                "                    Vector3.Distance(predictedShoulder, terminal.position) <= usableArmReach - .018f &&\n" +
                "                    (canReach == null || canReach(predictedShoulder)) &&\n" +
                "                    CanOccupy(saved.Pose, out _) &&\n" +
                "                    (recoveryBlocker == null ||\n" +
                "                     recoveryBlocker(saved.Pose.Position, saved.Pose.Rotation) == null) &&\n" +
                "                    TryApproachRoute(CurrentPose, saved.Pose, out int cachedRouteCount, out _))\n" +
                "                {\n" +
                "                    approach = saved.Pose;\n" +
                "                    selectedWaypoints = cachedRouteCount;\n" +
                "                    Array.Copy(trialRoute, selectedRoute, cachedRouteCount);\n" +
                "                    selectedApproach = true;\n" +
                "                    lastApproachReport = \"Revalidated previously successful hover destination with LIVE sweeps.\";\n" +
                "                    return true;\n" +
                "                }\n" +
                "                fastHoverCache.Remove(terminal.GetInstanceID());\n" +
                "            }\n" +
                "            // SPARK_FAST_AUTODRAW_V6_RECHECK_END";
            const string cacheSave = "\n                    // SPARK_FAST_AUTODRAW_V6_SAVE_BEGIN\n" +
                "                    // The operation has passed actual reach and recovery checks.\n" +
                "                    if (fastHoverCache.Count > 128) fastHoverCache.Clear();\n" +
                "                    fastHoverCache[terminal.GetInstanceID()] = new FastCachedHover\n" +
                "                    {\n" +
                "                        Contact = terminal.position,\n" +
                "                        ShoulderLocal = Quaternion.Inverse(transform.rotation) *\n" +
                "                            (shoulder.position - transform.position),\n" +
                "                        Reach = selectedReach,\n" +
                "                        Pose = approach\n" +
                "                    };\n" +
                "                    // SPARK_FAST_AUTODRAW_V6_SAVE_END";
            string patched = normalized.Replace(declarationAnchor, declarationAnchor + cacheFields)
                .Replace(sceneAnchor, "            StopMotionAndHover();\n            fastHoverCache.Clear();\n            // Object is often destroyed/reloaded here;")
                .Replace(searchAnchor, searchAnchor + cacheSearch)
                .Replace(successAnchor, successAnchor + cacheSave);
            if (patched == normalized || Count(patched, "SPARK_FAST_AUTODRAW_V6_CACHE_BEGIN") != 1 ||
                Count(patched, "SPARK_FAST_AUTODRAW_V6_RECHECK_BEGIN") != 1 ||
                Count(patched, "SPARK_FAST_AUTODRAW_V6_SAVE_BEGIN") != 1)
            {
                detail = "Flight cache patch validation failed; no files modified.";
                return false;
            }
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string backupFolder = Path.Combine(projectRoot, "SparkBackups", "FastFlightCache_v6_" +
                DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            Directory.CreateDirectory(backupFolder);
            File.Copy(file, Path.Combine(backupFolder, "SparkV5FlightController.cs"), false);
            if (File.Exists(file + ".meta"))
                File.Copy(file + ".meta", Path.Combine(backupFolder, "SparkV5FlightController.cs.meta"), false);
            File.WriteAllText(file, original.Contains("\r\n") ? patched.Replace("\n", "\r\n") : patched,
                new UTF8Encoding(false));
            AssetDatabase.Refresh();
            detail = "Added live-revalidated hover cache; source backup: " + backupFolder;
            return true;
        }

        private static int Count(string source, string pattern)
        {
            int matches = 0, from = 0;
            while ((from = source.IndexOf(pattern, from, StringComparison.Ordinal)) >= 0)
            { matches++; from += pattern.Length; }
            return matches;
        }

        private static string ExportJournal()
        {
            if (!Application.isPlaying) return "Enter Play Mode before exporting a live journal.";
            var host = UnityEngine.Object.FindFirstObjectByType<SparkFlyingRoboFastAutoDraw>();
            if (!host) return "No active SparkFlyingRoboFastAutoDraw component found.";
            string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Reports", "FlyingRoboFastAutoDraw_v6");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "Live_Journal_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv");
            var output = new StringBuilder("Utc,Kind,Level,Phase,Action,Flight,Detail,RuntimeSeconds\n");
            foreach (var row in host.Journal)
                output.Append(Escape(row.Utc)).Append(',').Append(Escape(row.Kind)).Append(',')
                    .Append(row.Level).Append(',').Append(Escape(row.Phase)).Append(',')
                    .Append(Escape(row.Action)).Append(',').Append(Escape(row.Flight)).Append(',')
                    .Append(Escape(row.Detail)).Append(',').Append(row.RuntimeSeconds.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            File.WriteAllText(path, output.ToString(), new UTF8Encoding(true));
            return "Exported " + host.Journal.Count + " live events to " + path;
        }

        private static string Escape(string s) => "\"" + (s ?? "").Replace("\"", "\"\"").Replace("\r", " ").Replace("\n", " ") + "\"";
    }
}
#endif
