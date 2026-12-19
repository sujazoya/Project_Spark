using System.Collections.Generic;
using ProjectSpark.DesignB;
using UnityEngine;

namespace ProjectSpark.FinalCharacter
{
    /// <summary>Connects Design B sleeves to the production V5 visual chains.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(SparkFinalRig)), DefaultExecutionOrder(2100)]
    public sealed class SparkFinalDesignB : MonoBehaviour
    {
        [SerializeField] private Material rubber;
        [SerializeField] private Camera qualityCamera;
        [SerializeField, Min(.001f)] private float innerRadius = .035f;
        [SerializeField, Min(.001f)] private float foldContourLength = .058f;
        [SerializeField, Min(.001f)] private float maximumFoldDepth = .024f;
        [SerializeField] private bool measureSurface;

        private SparkFinalRig rig;
        public SparkDesignBBellows Left { get; private set; }
        public SparkDesignBBellows Right { get; private set; }
        public string BindingStatus { get; private set; } = "Awaiting production rig";

        internal void Configure(Material material, Camera camera, bool measure)
        {
            rubber = material;
            qualityCamera = camera;
            measureSurface = measure;
        }

        internal static bool TryResolve(SparkFinalRig rig, out Renderer[][] chains, out string reason)
        {
            chains = null;
            reason = "Production rig or visual root unavailable";
            if (!rig || !rig.visualRoot || !rig.body || !rig.face || !rig.nativeArms || !rig.character) return false;
            var pivots = new HashSet<Transform>();
            var renderers = new HashSet<Renderer>();
            var result = new Renderer[2][];
            for (int index = 0; index < 2; index++)
            {
                var arm = rig.GetArm(index == 0);
                reason = "Incomplete production arm references";
                if (arm == null || !arm.shoulder || !arm.elbowDriver || !arm.wristDriver || !arm.hand ||
                    arm.links == null || arm.links.Length < 2 || !arm.hand.IsChildOf(rig.visualRoot)) return false;
                // SparkFinalRig.shoulder is the sculpted socket. The original driver is the elbow's parent.
                Transform nativeShoulder = arm.elbowDriver.parent;
                reason = "Original driver hierarchy or visual socket mismatch";
                if (!nativeShoulder || nativeShoulder.name != "Shoulder_" + arm.side ||
                    !nativeShoulder.IsChildOf(rig.transform) || !arm.shoulder.IsChildOf(rig.body) ||
                    arm.wristDriver.parent != arm.elbowDriver || !pivots.Add(nativeShoulder) ||
                    !pivots.Add(arm.elbowDriver) || !pivots.Add(arm.wristDriver)) return false;
                if (Application.isPlaying && (rig.character.GetAnchor("Shoulder_" + arm.side) != nativeShoulder ||
                    rig.character.GetAnchor("Elbow_" + arm.side) != arm.elbowDriver ||
                    rig.character.GetAnchor("Wrist_" + arm.side) != arm.wristDriver))
                {
                    reason = "Visual binding differs from the live original arm drivers";
                    return false;
                }
                var pool = new List<Renderer>(arm.links.Length);
                foreach (Transform link in arm.links)
                {
                    reason = "Invalid or shared V5 moving link renderer";
                    if (!link || !link.IsChildOf(rig.visualRoot) || link.IsChildOf(rig.body) ||
                        link.IsChildOf(arm.hand) || arm.hand.IsChildOf(link)) return false;
                    var linkMeshes = link.GetComponentsInChildren<MeshRenderer>(true);
                    if (linkMeshes.Length == 0) return false;
                    foreach (var renderer in linkMeshes)
                    {
                        if (!renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh || !renderers.Add(renderer)) return false;
                        pool.Add(renderer);
                    }
                }
                result[index] = pool.ToArray();
            }
            chains = result;
            reason = "Six original pivots and two exclusive V5 moving link pools";
            return true;
        }

        private void LateUpdate()
        {
            if (!rig) rig = GetComponent<SparkFinalRig>();
            if (!rubber || !rig.isActiveAndEnabled)
            {
                Left?.RejectNativePose("Sleeve material or production rig unavailable");
                Right?.RejectNativePose("Sleeve material or production rig unavailable");
                return;
            }
            if (!Left || !Right)
            {
                if (!TryResolve(rig, out var chains, out string reason))
                {
                    BindingStatus = reason;
                    enabled = false;
                    return;
                }
                if (!qualityCamera) qualityCamera = Camera.main;
                Left = Create(rig.left, chains[0]);
                Right = Create(rig.right, chains[1]);
                BindingStatus = reason;
            }
            Refresh(Left, rig.left);
            Refresh(Right, rig.right);
        }

        private SparkDesignBBellows Create(SparkFinalRig.Arm arm, Renderer[] links)
        {
            var sleeve = new GameObject($"Design B sleeve {arm.side}") { layer = links[0].gameObject.layer };
            sleeve.transform.SetParent(transform, false);
            var follower = sleeve.AddComponent<SparkDesignBBellows>();
            follower.shoulder = arm.elbowDriver.parent;
            follower.elbow = arm.elbowDriver;
            follower.wrist = arm.wristDriver;
            follower.rubberMaterial = rubber;
            follower.innerRadius = innerRadius;
            follower.maximumFoldDepth = maximumFoldDepth;
            follower.materialLengthPerFold = foldContourLength;
            follower.bendClearance = 1.12f;
            follower.radialSegments = 16;
            follower.distantRadialSegments = 12;
            follower.qualityCamera = qualityCamera;
            follower.useDistanceQuality = qualityCamera != null;
            follower.measureMeridianDeviation = measureSurface;
            follower.UseSolvedChain(links);
            return follower;
        }

        private static void Refresh(SparkDesignBBellows sleeve, SparkFinalRig.Arm arm)
        {
            if (arm.sampleValid && arm.sampleFrame == Time.frameCount && !arm.clearanceBlocked && arm.hasAuthoredSocket)
                sleeve.RefreshSolvedChain(arm.solver.Best, arm.activeLinks + 1);
            else
                sleeve.RejectNativePose("Waiting for a valid production arm pose");
        }

        private void OnEnable()
        {
            if (Left) Left.enabled = true;
            if (Right) Right.enabled = true;
        }

        private void OnDisable()
        {
            if (Left) Left.enabled = false;
            if (Right) Right.enabled = false;
        }

        private void OnDestroy()
        {
            if (Left) Destroy(Left.gameObject);
            if (Right) Destroy(Right.gameObject);
        }
    }
}
