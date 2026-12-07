using UnityEngine;

namespace ProjectSpark.AutoLevelGenerator
{
    public sealed class SparkAutoPlacementTarget : MonoBehaviour
    {
        [SerializeField] private string partId;
        [SerializeField] private string partType;
        [SerializeField] private SparkAutoLevelRuntime levelRuntime;
        [SerializeField] private bool isReferenceArt;
        [SerializeField] private GameObject installedVisualPrefab;
        [SerializeField] private bool spawnVisualAfterAuthorizedPlacement = true;
        private GameObject installedVisual;

        public string PartId => partId;
        public string PartType => partType;
        public bool IsReferenceArt => isReferenceArt;

        public void Configure(string id, string type, SparkAutoLevelRuntime owner, bool reference, GameObject visualPrefab = null)
        {
            partId = id;
            partType = type;
            levelRuntime = owner;
            isReferenceArt = reference;
            installedVisualPrefab = visualPrefab;
        }

        internal void ShowApprovedVisual()
        {
            if (!spawnVisualAfterAuthorizedPlacement || installedVisualPrefab == null || installedVisual != null) return;
            installedVisual = Instantiate(installedVisualPrefab, transform);
            installedVisual.name = partId + "_INSTALLED_APPROVED_VISUAL";
            installedVisual.transform.localPosition = Vector3.zero;
            installedVisual.transform.localRotation = Quaternion.identity;
        }

        /// <summary>Call from existing mouse/touch selection or component placement tool after real placement.</summary>
        public bool CommitFromExistingPlacementTool(out string reason)
        {
            if (isReferenceArt || levelRuntime == null) { reason = "Reference-only or unbound target"; return false; }
            return levelRuntime.TryCommitPart(partId, this, out reason);
        }
    }
}
