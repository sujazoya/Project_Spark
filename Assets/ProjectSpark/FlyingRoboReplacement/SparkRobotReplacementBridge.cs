using UnityEngine;
using System.Linq;
using ProjectSpark.SparkV5.Pro;

namespace ProjectSpark.FlyingRoboReplacement
{
    /// <summary>Visual migration only; leaves existing Spark Executive/Engineering Hub/Native Wire Director untouched.</summary>
    [DisallowMultipleComponent]
    public sealed class SparkRobotReplacementBridge : MonoBehaviour
    {
        [SerializeField] private SparkRobotVisualRig visual;
        [SerializeField] private Transform nativeLeftHand;
        [SerializeField] private Transform nativeRightHand;
        [SerializeField] private bool enableNativeHandFollowing;
        [SerializeField] private bool hideLegacyCharacterRenderers;
        [SerializeField] private Transform[] originalModelRoots;
        private Renderer[] hiddenRenderers;
        private bool[] previousVisibility;

        public bool ReadyForVisualReplacement => visual && visual.HasCompleteModel && nativeLeftHand && nativeRightHand && nativeLeftHand != nativeRightHand;
        internal bool LegacyPresentationHidden => hiddenRenderers != null && hiddenRenderers.Length > 0 &&
            hiddenRenderers.All(renderer => renderer && !renderer.enabled);
        public void Configure(SparkRobotVisualRig newVisual, Transform left, Transform right)
        {
            visual = newVisual;
            nativeLeftHand = left;
            nativeRightHand = right;
            enableNativeHandFollowing = ReadyForVisualReplacement;
            if (visual != null) visual.BindNativeHands(nativeLeftHand, nativeRightHand, enableNativeHandFollowing);
        }
        private void Awake()
        {
            if (visual == null) visual = GetComponentInChildren<SparkRobotVisualRig>(true);
            if (!visual) return;
            if (TryGetComponent<SparkProCharacter>(out var character))
            {
                if (!nativeLeftHand) nativeLeftHand = character.ResolveOriginalAnchor("Wrist_L");
                if (!nativeRightHand) nativeRightHand = character.ResolveOriginalAnchor("Wrist_R");
                if (originalModelRoots == null || !originalModelRoots.Any(root => root))
                    originalModelRoots = character.OriginalModelRoots.Where(root => root && root != transform &&
                        !visual.transform.IsChildOf(root)).ToArray();
            }
            visual.BindNativeHands(nativeLeftHand, nativeRightHand, enableNativeHandFollowing);
            if (hideLegacyCharacterRenderers && ReadyForVisualReplacement) HideLegacyVisuals();
        }

        internal void ConfigureVisibility(Transform[] authoredRoots, bool showFlyingRobo)
        {
            originalModelRoots = authoredRoots;
            hideLegacyCharacterRenderers = showFlyingRobo;
            if (Application.isPlaying && showFlyingRobo && ReadyForVisualReplacement) HideLegacyVisuals();
        }

        private void OnDisable()
        {
            if (hiddenRenderers == null) return;
            for (int i = 0; i < hiddenRenderers.Length; ++i)
                if (hiddenRenderers[i]) hiddenRenderers[i].enabled = previousVisibility[i];
            hiddenRenderers = null;
        }

        private void HideLegacyVisuals()
        {
            if (hiddenRenderers != null || originalModelRoots == null || originalModelRoots.Length == 0) return;
            hiddenRenderers = originalModelRoots.Where(root => root && root != transform && root.IsChildOf(transform))
                .SelectMany(root => root.GetComponentsInChildren<Renderer>(true)).Distinct().ToArray();
            previousVisibility = new bool[hiddenRenderers.Length];
            for (int i = 0; i < hiddenRenderers.Length; i++)
            {
                previousVisibility[i] = hiddenRenderers[i].enabled;
                hiddenRenderers[i].enabled = false;
            }
        }
    }
}
