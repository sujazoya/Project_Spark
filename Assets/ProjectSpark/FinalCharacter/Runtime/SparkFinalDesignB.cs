using System.Collections.Generic;
using ProjectSpark.DesignB;
using UnityEngine;

namespace ProjectSpark.FinalCharacter
{
    /// <summary>Legacy API for scenes using floating palms.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(SparkFinalRig)), DefaultExecutionOrder(2100)]
    public sealed class SparkFinalDesignB : MonoBehaviour
    {
        [SerializeField] private Material rubber;
        [SerializeField] private Camera qualityCamera;
        [SerializeField, Min(.001f)] private float innerRadius = .035f;
        [SerializeField, Min(.001f)] private float foldContourLength = .058f;
        [SerializeField, Min(.001f)] private float maximumFoldDepth = .024f;
        [SerializeField] private bool measureSurface;

        // Compatibility for existing serialized scenes and editor callers.
        public SparkDesignBBellows Left => null;
        public SparkDesignBBellows Right => null;
        public string BindingStatus => "Floating palms active. Sleeves removed.";
        internal void Configure(Material material, Camera camera, bool measure)
        {
            rubber = material;
            qualityCamera = camera;
            measureSurface = measure;
        }
        internal static bool TryResolve(SparkFinalRig rig, out Renderer[][] chains, out string reason)
        {
            chains = null;
            reason = "Floating palms have no mechanical chains.";
            return false;
        }
    }
}
