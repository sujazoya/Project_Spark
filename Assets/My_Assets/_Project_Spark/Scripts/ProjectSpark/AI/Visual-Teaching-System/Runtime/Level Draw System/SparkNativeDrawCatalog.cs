using System;
using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.UI.VisualTeaching
{
    // Read-only, design-time native relationships; never an executable wiring plan.
    public sealed class SparkNativeDrawCatalog : ScriptableObject
    {
        [Serializable] public sealed class Pair { public string fromId, toId; }
        [Serializable] public sealed class SlotBinding
        {
            public string slotId, componentId, inputId, outputId;
        }
        [Serializable] public sealed class Record
        {
            public SparkLevelDefinition definition;
            public SparkLevelLayout source;
            public string evidence, revision, slotId, inputId, outputId;
            public float resistanceOhms;
            public Pair[] pairs = Array.Empty<Pair>();
            public SlotBinding[] slotBindings = Array.Empty<SlotBinding>();
        }
        public Record[] records = Array.Empty<Record>();
        internal static Record Find(SparkLevelDefinition definition, SparkLevelLayout source)
        {
            if (!definition || !source) return null;
            var catalog = Resources.Load<SparkNativeDrawCatalog>("SparkNativeDrawCatalog");
            if (!catalog || catalog.records == null) return null;
            Record result = null;
            foreach (var record in catalog.records)
            {
                if (record == null || record.definition != definition || record.source != source) continue;
                if (result != null) return null; // duplicate registrations are not authoritative
                result = record;
            }
            return result;
        }
    }
}
