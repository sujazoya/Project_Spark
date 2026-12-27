using System;
using UnityEngine;

namespace ProjectSpark.UI.VisualTeaching
{
    [CreateAssetMenu(fileName = "Level_Drawing", menuName = "Project Spark/Visual Teaching/Level Drawing")]
    public sealed class SparkLevelDrawingAsset : ScriptableObject
    {
        [Tooltip("Exactly matches SparkLevelDefinition.LevelId, for example level_08.")]
        public string levelId = "level_08";
        [Tooltip("Optional human-friendly title displayed on the whiteboard.")]
        public string levelTitle = "Level Drawing";
        public int initialPage;
        public SparkLevelDrawingPage[] pages = Array.Empty<SparkLevelDrawingPage>();

        internal static string Clip(string value, int limit)
        {
            value = value ?? "";
            if (value.Length <= limit) return value;
            // Avoid splitting a UTF-16 surrogate pair in the visible text.
            int length = limit - 1;
            if (length > 0 && char.IsHighSurrogate(value[length - 1])) length--;
            return value.Substring(0, length) + "…";
        }

        public int PageCount => pages == null ? 0 : pages.Length;

        public SparkVisualTeachingPlan BuildPlan(int index)
        {
            if (pages == null || index < 0 || index >= pages.Length || pages[index] == null)
                return null;
            SparkLevelDrawingPage page = pages[index];
            // Only trusted, serialized author pages are length-bounded here. The shared
            // validator remains unchanged for all external teaching plans.
            const string disclaimer = "\nILLUSTRATIVE AUTHOR DRAWING — NOT A LIVE CIRCUIT VERIFICATION.";
            var schematic = new SparkSchematicData
            {
                caption = Clip(page.caption, 150),
                parts = page.parts ?? Array.Empty<SparkSchematicPart>(),
                wires = page.wires ?? Array.Empty<SparkSchematicWire>()
            };
            // V3 authored mission/service pages are labels, not electrical components.
            // Render those labels with the existing reference-card renderer, not junction dots.
            bool infoMap = schematic.parts.Length > 0 && schematic.parts.Length <= 6 && schematic.wires.Length == 0;
            foreach (var part in schematic.parts)
                if (part == null || string.IsNullOrEmpty(part.id) ||
                    !part.id.StartsWith("info-", StringComparison.Ordinal)) infoMap = false;
            if (infoMap)
            {
                // Validate the original bounded part data before deriving internal presentation-only cards.
                if (SparkTeachingValidator.Validate(schematic, out _))
                {
                    schematic.objectiveCards = new SparkObjectiveCard[schematic.parts.Length];
                    for (int i = 0; i < schematic.parts.Length; i++)
                    {
                        var part = schematic.parts[i];
                        schematic.objectiveCards[i] = new SparkObjectiveCard
                        {
                            Title = Clip(part.label, 80), Description = "",
                            Status = "REFERENCE", Accent = part.color
                        };
                    }
                }
            }
            return new SparkVisualTeachingPlan
            {
                title = Clip(string.IsNullOrWhiteSpace(page.title) ? levelTitle : page.title, 100),
                explanation = Clip(page.explanation, 500 - disclaimer.Length) + disclaimer,
                instruction = Clip(string.IsNullOrWhiteSpace(page.title) ? page.caption : page.title, 180),
                status = "Authored reference, not a verified electrical solution.",
                annotations = Array.Empty<SparkVisualCommand>(),
                schematic = schematic
            };
        }
    }

    [Serializable]
    public sealed class SparkLevelDrawingPage
    {
        public string title = "Circuit Overview";
        [TextArea(3, 8)] public string explanation = "Illustrative intended wiring.";
        public string caption = "CIRCUIT DRAWING";
        public SparkSchematicPart[] parts = Array.Empty<SparkSchematicPart>();
        public SparkSchematicWire[] wires = Array.Empty<SparkSchematicWire>();
    }
}
