using System;
using UnityEngine;

namespace ProjectSpark.Gameplay.Shelf
{
    // Baked scene bindings; no runtime UI creation, polling or object deletion.
    [DisallowMultipleComponent]
    public sealed class SparkDigitalShelfV4Presentation : MonoBehaviour
    {
        [SerializeField] private SparkDigitalShelfV3Panel panel;
        [SerializeField] private SparkShelfSlot[] storage = Array.Empty<SparkShelfSlot>();
        [SerializeField] private Renderer[] decoration = Array.Empty<Renderer>();
        private bool[] previous;
        private bool started, applied;
        public bool Applied => applied;
        public void Configure(SparkDigitalShelfV3Panel view, SparkShelfSlot[] slots, Renderer[] renderers)
        { panel = view; storage = slots; decoration = renderers; }
        private void Start() { started = true; Apply(); }
        private void OnEnable() { if (started) Apply(); }
        private void Apply()
        {
            if (applied) return;
            if (!panel || !panel.ReferencesValid || !panel.isActiveAndEnabled || storage.Length != 12)
            { Debug.LogError("[DigitalShelfV4] Presentation blocked: native digital UI or storage bindings invalid.", this); return; }
            foreach (var slot in storage)
                if (!slot || slot.Kind != SparkShelfSlotKind.Storage || !slot.transform.IsChildOf(transform))
                { Debug.LogError("[DigitalShelfV4] Presentation blocked: invalid storage slot.", this); return; }
            foreach (var renderer in decoration)
                if (!renderer || !renderer.transform.IsChildOf(transform) || renderer.GetComponentInParent<SparkShelfItem>(true))
                { Debug.LogError("[DigitalShelfV4] Presentation blocked: invalid decoration binding.", this); return; }
            previous = new bool[decoration.Length];
            for (int i = 0; i < decoration.Length; i++)
            { previous[i] = decoration[i].forceRenderingOff; decoration[i].forceRenderingOff = true; }
            foreach (var slot in storage) slot.SetDigitalStoragePresentation(true);
            applied = true;
            Debug.Log("[DigitalShelfV4] DIGITAL PRESENTATION ACTIVE: " + storage.Length + " storage slots; " + decoration.Length + " rack renderers hidden. Native stock retained.", this);
        }
        private void OnDisable()
        {
            if (!applied) return;
            foreach (var slot in storage) if (slot) slot.SetDigitalStoragePresentation(false);
            for (int i = 0; i < decoration.Length; i++) if (decoration[i]) decoration[i].forceRenderingOff = previous[i];
            applied = false;
        }
    }
}
