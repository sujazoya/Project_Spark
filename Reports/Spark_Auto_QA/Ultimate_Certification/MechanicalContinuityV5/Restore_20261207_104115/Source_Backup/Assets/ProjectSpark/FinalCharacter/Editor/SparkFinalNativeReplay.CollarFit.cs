#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.SparkV5.Pro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectSpark.FinalCharacter.Editor
{
    internal static partial class SparkFinalNativeReplay
    {
        private static async Task CaptureV6CollarFit(SparkProExecutive executive, Action<string> log)
        {
            var rig = executive.GetComponent<SparkFinalRig>();
            if (!rig || rig.inspectionContinuityV51 || rig.inspectionPredictiveV6 ||
                !rig.nativeLinkContinuityV5 || !rig.parkInspectionSiblingV5)
                throw new InvalidOperationException("The saved production rig must have V5 on and both experimental switches off.");
            await WaitForFlight(() => rig.HasStableRestPose && rig.left.hasAuthoredSocket && rig.right.hasAuthoredSocket,
                "authored shoulder sockets and parked hands", 10f);
            string root = Path.Combine("Reports", "Spark_Auto_QA", "Ultimate_Certification", "MechanicalMotionV6",
                "Collar_Fit_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "Scene_SHA256.txt"), Digest(MainMenu));
            using var metrics = new StreamWriter(Path.Combine(root, "Collar_Exposure.csv"));
            metrics.WriteLine("Arm,ExposurePercent,PitchM,InsertedM,ExposedM,LinkScaleX,LinkScaleY,LinkScaleZ,SameMesh,SameMaterials,ChildScalePreserved");
            foreach (var arm in new[] { rig.left, rig.right }) CaptureArm(arm);
            log("PASS Collar review captured both original authored collars with mesh- and material-identical rigid links at five exposures. Inspect all views for fit.");
            log("V6_COLLAR_FIT | " + root);

            void CaptureArm(SparkFinalRig.Arm arm)
            {
                var source = arm.links[0];
                var meshes = source.GetComponentsInChildren<MeshRenderer>(true);
                if (meshes.Length == 0 || meshes.Any(renderer => !renderer.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh))
                    throw new InvalidOperationException("The original moving link mesh is absent: " + arm.side);
                var moving = arm.links.Where(link => link).SelectMany(link => link.GetComponentsInChildren<Renderer>(true)).ToArray();
                bool[] visibility = moving.Select(renderer => renderer.forceRenderingOff).ToArray();
                var clone = new GameObject("QA rigid proximal link preview") { hideFlags = HideFlags.HideAndDontSave };
                try
                {
                    clone.transform.SetParent(source.parent, false);
                    clone.transform.localScale = source.localScale;
                    var copied = new Dictionary<Transform, Transform> { [source] = clone.transform };
                    foreach (var renderer in meshes)
                    {
                        var piece = CopyTransform(renderer.transform).gameObject;
                        piece.AddComponent<MeshFilter>().sharedMesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                        piece.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
                    }
                    Transform CopyTransform(Transform original)
                    {
                        if (copied.TryGetValue(original, out var existing)) return existing;
                        var parent = CopyTransform(original.parent);
                        var piece = new GameObject(original.name) { hideFlags = HideFlags.HideAndDontSave };
                        var transform = piece.transform;
                        transform.SetParent(parent, false);
                        transform.SetLocalPositionAndRotation(original.localPosition, original.localRotation);
                        transform.localScale = original.localScale;
                        copied.Add(original, transform);
                        return transform;
                    }
                    foreach (var renderer in moving) renderer.forceRenderingOff = true;
                    var socket = rig.VisibleShoulder(arm);
                    var tangent = rig.body.TransformDirection(arm.socketDirection).normalized;
                    var forward = Vector3.ProjectOnPlane(rig.face.display.bounds.center - rig.body.position, Vector3.up).normalized;
                    if (forward.sqrMagnitude < .9f) forward = executive.transform.forward;
                    var up = Vector3.ProjectOnPlane(Vector3.up, tangent).normalized;
                    var outside = Vector3.ProjectOnPlane(tangent, Vector3.up).normalized;
                    if (outside.sqrMagnitude < .9f) outside = Vector3.Cross(forward, Vector3.up).normalized;
                    float pitch = arm.pitch * Mathf.Abs(rig.visualRoot.lossyScale.x);
                    foreach (int percent in new[] { 0, 25, 50, 75, 100 })
                    {
                        float exposed = pitch * percent / 100f;
                        clone.transform.SetPositionAndRotation(socket + tangent * (exposed - pitch * .5f), Quaternion.LookRotation(tangent, up));
                        Vector3 scale = clone.transform.localScale;
                        bool scalesMatch = copied.All(pair => pair.Key.localScale == pair.Value.localScale);
                        metrics.WriteLine(FormattableString.Invariant($"{arm.side},{percent},{pitch:F7},{pitch - exposed:F7},{exposed:F7},{scale.x:F7},{scale.y:F7},{scale.z:F7},True,True,{scalesMatch}"));
                        string stem = $"{arm.side}-{percent:000}";
                        CapturePosition(root, stem + "-front", socket, forward, Vector3.up, .80f, .07f, .01f, 36f);
                        CapturePosition(root, stem + "-side", socket, outside, Vector3.up, .76f, .09f, .01f, 36f);
                        CapturePosition(root, stem + "-rear", socket, -forward, Vector3.up, .80f, .07f, .01f, 36f);
                        CapturePosition(root, stem + "-close", socket, (outside + forward * .6f).normalized, Vector3.up, .52f, .025f, .01f, 32f);
                    }
                }
                finally
                {
                    for (int i = 0; i < moving.Length; i++) moving[i].forceRenderingOff = visibility[i];
                    Object.Destroy(clone);
                }
            }

        }
    }
}
#endif
