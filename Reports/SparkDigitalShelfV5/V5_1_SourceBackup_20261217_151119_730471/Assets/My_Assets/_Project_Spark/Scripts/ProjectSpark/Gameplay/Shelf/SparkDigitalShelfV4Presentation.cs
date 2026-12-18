using System;
using System.Collections;
using UnityEngine;

namespace ProjectSpark.Gameplay.Shelf
{
    // Keep the original script name and serialized fields so existing scene bindings survive.
    [DisallowMultipleComponent]
    public sealed class SparkDigitalShelfV4Presentation : MonoBehaviour
    {
        [SerializeField] private SparkDigitalShelfV3Panel panel;
        [SerializeField] private SparkShelfSlot[] storage = Array.Empty<SparkShelfSlot>();
        [SerializeField] private Renderer[] decoration = Array.Empty<Renderer>();
        private bool[] previous;
        private bool started, applied;
        private Coroutine startup;
        public bool Applied => applied;
        public string LastStatus { get; private set; } = "Waiting for startup";
        public void Configure(SparkDigitalShelfV3Panel view, SparkShelfSlot[] slots, Renderer[] renderers)
        { panel = view; storage = slots; decoration = renderers; }
        private void Start() { started = true; Begin(); }
        private void OnEnable() { if (started) Begin(); }
        private void Begin()
        {
            if (!applied && startup == null) startup = StartCoroutine(ActivateAfterInitialization());
        }
        private IEnumerator ActivateAfterInitialization()
        {
            // Let other native Start methods finish before checking the baked UI.
            yield return null;
            float deadline = Time.realtimeSinceStartup + 2f;
            do
            {
                LastStatus = ValidateBindings();
                if (LastStatus == null) { Apply(); startup = null; yield break; }
                // Only transient UI activation gets a bounded retry. Invalid bindings fail closed.
                if (LastStatus != "Digital UI not active yet") break;
                yield return null;
            } while (Time.realtimeSinceStartup < deadline);
            Debug.LogError("[DigitalShelfV5] Presentation blocked: " + LastStatus, this);
            startup = null;
        }
        private string ValidateBindings()
        {
            if (!panel || !panel.ReferencesValid) return "Digital UI references invalid";
            if (storage == null || storage.Length != 12) return "Expected 12 native storage bindings";
            foreach (var slot in storage)
                if (!slot || slot.Kind != SparkShelfSlotKind.Storage || !slot.transform.IsChildOf(transform)) return "Invalid storage slot";
            if (decoration == null || decoration.Length == 0) return "No rack renderer bindings";
            foreach (var renderer in decoration)
                if (!renderer || !renderer.transform.IsChildOf(transform) || renderer.GetComponentInParent<SparkShelfItem>(true))
                    return "Invalid decoration binding: " + (renderer ? renderer.name : "missing renderer");
            if (!panel.isActiveAndEnabled) return "Digital UI not active yet";
            return null;
        }
        private void Apply()
        {
            if (applied) return;
            previous = new bool[decoration.Length];
            for (int i = 0; i < decoration.Length; i++)
            { previous[i] = decoration[i].forceRenderingOff; decoration[i].forceRenderingOff = true; }
            foreach (var slot in storage) slot.SetDigitalStoragePresentation(true);
            applied = true;
            LastStatus = "Active";
            Debug.Log("[DigitalShelfV5] DIGITAL PRESENTATION ACTIVE: " + storage.Length + " storage slots; " + decoration.Length + " rack renderers masked. Native stock retained.", this);
        }
        private void OnDisable()
        {
            if (startup != null) { StopCoroutine(startup); startup = null; }
            if (!applied) return;
            foreach (var slot in storage) if (slot) slot.SetDigitalStoragePresentation(false);
            for (int i = 0; i < decoration.Length; i++) if (decoration[i]) decoration[i].forceRenderingOff = previous[i];
            applied = false;
            LastStatus = "Disabled; runtime masks restored";
            Debug.Log("[DigitalShelfV5] " + LastStatus, this);
        }
    }
}
