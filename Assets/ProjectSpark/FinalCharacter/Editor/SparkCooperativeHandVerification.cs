#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using ProjectSpark.Circuit;
using ProjectSpark.SparkV5.Pro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Side = ProjectSpark.SparkV5.Pro.SparkTelescopicArms.ManipulatorSide;

namespace ProjectSpark.FinalCharacter.Editor
{
    internal static class SparkCooperativeHandVerification
    {
        internal static async Task Run(SparkProExecutive executive, string directory, Action<string> log,
            Material carrierMaterial = null, Action<Vector3> captureGrip = null)
        {
            var manager = executive.ActiveLevelManager;
            var rig = executive.GetComponent<SparkFinalRig>();
            var arms = rig.nativeArms;
            string key = manager.LevelProgression ? new SerializedObject(manager.LevelProgression).FindProperty("saveKey").stringValue : null;
            string Checkpoint() => string.IsNullOrEmpty(key) || !PlayerPrefs.HasKey(key) ? null : PlayerPrefs.GetString(key);
            if (manager.LevelProgression) manager.LevelProgression.enabled = false;
            string saved = Checkpoint();
            foreach (var rewards in Object.FindObjectsByType<SparkLevelRewardBridge>(FindObjectsSortMode.None)) rewards.enabled = false;
            using (var settings = new SerializedObject(manager))
            {
                settings.FindProperty("enforceProgressionAccess").boolValue = false;
                settings.FindProperty("autoAdvanceOnCompletion").boolValue = false;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            int level = manager.GetCampaignLevelIndices().Single(i => manager.GetLevel(i).LevelNumber == 21);
            Require(manager.StartLevel(level), "Level 21 did not start");
            await Until(() => manager.ActiveLevel && manager.ActiveLevel.LevelNumber == 21 && manager.HasCurrentElectricalEvaluation && arms.AreOriginalArmsResting);
            // Scene load can schedule additional native circuit registrations after the first evaluation.
            await Task.Delay(500);
            await Until(() => manager.HasCurrentElectricalEvaluation && !manager.CircuitSystem.IsTopologyDirty);
            Require(ShoulderSeam(rig.left) && ShoulderSeam(rig.right),
                "The two moving arm chains did not start at their original shoulder seams");
            log("PASS the left and right chains start at their original, fixed shoulder collars.");
            int topology = manager.CircuitSystem.TopologyVersion;
            ulong[] connections = ConnectionIds();
            int initialObjectives = manager.SatisfiedTargetCount;
            var operation = executive.gameObject.AddComponent<SparkFinalCooperativeHands>();
            var station = new GameObject("Cooperative native gameplay verification station");
            try
            {
                Vector3 l = default, r = default;
                Require(arms.TryGetGripPosition(Side.Left, out l) && arms.TryGetGripPosition(Side.Right, out r), "Native grips unavailable");
                Vector3 horizontal = Vector3.ProjectOnPlane(r - l, Vector3.up);
                Vector3 forward = Vector3.Cross(horizontal.normalized, Vector3.up);
                if (Vector3.Dot(forward, rig.face.display.transform.forward) < 0f) forward = -forward;
                var rotation = Quaternion.LookRotation(forward, Vector3.up);
                Vector3 center = (l + r) * .5f + forward * .21f + Vector3.up * .13f;
                float span = Mathf.Clamp(horizontal.magnitude, .18f, .45f);
                float side = Vector3.Dot(rotation * Vector3.right, r - l) >= 0f ? 1f : -1f;
                var item = Child("Insulated carrier", center, rotation);
                var bodyShape = item.AddComponent<BoxCollider>();
                bodyShape.size = new Vector3(span - .075f, .042f, .058f);
                var body = item.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                var mover = item.AddComponent<SparkSmartMove>();
                var left = Handle("Left grip", -side);
                var right = Handle("Right grip", side);
                AddVisual(item.transform, bodyShape.size, carrierMaterial);
                var desired = new Pose(center + forward * .17f, Quaternion.AngleAxis(14f, Vector3.up) * rotation);
                var support = Child("Placement support", desired.position - Vector3.up * .051f, desired.rotation).AddComponent<BoxCollider>();
                support.size = new Vector3(span + .08f, .05f, .11f);
                var originalSupport = Child("Pickup support", center - Vector3.up * .051f, rotation).AddComponent<BoxCollider>();
                originalSupport.size = support.size;
                AddVisual(support.transform, support.size);
                AddVisual(originalSupport.transform, originalSupport.size);
                Physics.SyncTransforms();
                log($"Native cooperative fixture at {center:F3}; grip spacing {span:F3} m; destination {desired.position:F3}.");

                var cancelled = operation.Transfer(mover, left, right, support, desired);
                await Until(() => cancelled.IsCompleted || operation.BothHolding && body.position.y > center.y + .025f);
                if (cancelled.IsCompleted) await cancelled;
                operation.Cancel();
                try { await cancelled; throw new InvalidOperationException("Cancellation unexpectedly completed the placement."); }
                catch (OperationCanceledException) { }
                Require(Vector3.Distance(center, body.position) <= .003f && arms.AreOriginalArmsResting, "Cancelled cooperative lift did not restore pickup and original-arm rest");
                log("PASS mid-lift cancellation returned the same native rigidbody to pickup and retracted both original hands.");

                bool stabilized = false;
                var transfer = operation.Transfer(mover, left, right, support, desired, async cancellation =>
                {
                    Require(operation.RightStabilizing && arms.OwnsPose(Side.Right) && !arms.OwnsPose(Side.Left), "Right hand support was not isolated");
                    Require(arms.TryReachInspection(originalSupport.transform, Side.Left, out var inspection), "Free left-hand inspection could not start");
                    try
                    {
                        await Until(() => cancellation.IsCancellationRequested || arms.LeftContactConfirmed);
                        cancellation.ThrowIfCancellationRequested();
                        stabilized = operation.RightStabilizing && arms.RightContactConfirmed &&
                            arms.TryGetGripPosition(Side.Left, out var leftObserved) && Vector3.Distance(leftObserved, inspection) <= .012f &&
                            Vector3.Distance(body.position, desired.position) < .003f;
                    }
                    finally
                    {
                        arms.RetractLeft();
                        await Until(() => !arms.OwnsPose(Side.Left));
                    }
                });
                bool carried = false, gripCaptured = false;
                int motionFrames = 0;
                float maximumSeamGap = 0f, maximumLinkError = 0f;
                while (!transfer.IsCompleted)
                {
                    carried |= operation.BothHolding && body.position.y > center.y + .045f;
                    if (carried && !gripCaptured && captureGrip != null)
                    {
                        gripCaptured = true;
                        captureGrip(body.position);
                    }
                    CheckChain(rig.left);
                    CheckChain(rig.right);
                    motionFrames++;
                    await Task.Yield();
                }
                await transfer;
                Require(motionFrames > 20 && maximumSeamGap < .005f && maximumLinkError < .0002f,
                    $"A moving arm lost its shoulder seam or changed link length over {motionFrames} samples.");
                log($"PASS both shoulder seams stayed attached over {motionFrames} native motion samples. " +
                    $"Maximum seam gap {maximumSeamGap:F5} m. Maximum link-length error {maximumLinkError:F6} m.");
                Require(carried && stabilized && arms.AreOriginalArmsResting && Vector3.Distance(body.position, desired.position) < .003f &&
                    Quaternion.Angle(body.rotation, desired.rotation) < .5f, "One of the native custody, rotation, placement or rest checks failed");
                Require(ShoulderSeam(rig.left) && ShoulderSeam(rig.right),
                    "A visible chain detached from its original shoulder collar after native handling");
                await Until(() => manager.HasCurrentElectricalEvaluation);
                log($"Circuit topology revision {topology} → {manager.CircuitSystem.TopologyVersion}; connection IDs preserved {connections.SequenceEqual(ConnectionIds())}; " +
                    $"official objective count {initialObjectives} → {manager.SatisfiedTargetCount}; checkpoint preserved {Checkpoint() == saved}.");
                Require(connections.SequenceEqual(ConnectionIds()) && manager.SatisfiedTargetCount == initialObjectives && Checkpoint() == saved,
                    "The native fixture changed circuit connections, official evaluation or saved progress");
                Require(mover.TryAcquireHandMotion(operation), "Object motion ownership was not released");
                mover.ReleaseHandMotion(operation);
                log("PASS two original arms lifted the same collision-owned rigidbody, carried it, rotated it 14 degrees, placed it within 3 mm and transferred support to the right hand.");
                log("PASS the right hand stabilized the placed item while the left reached and withdrew from an independent native inspection target.");
                log("PASS native object ownership released, original arms resting, circuit topology and player checkpoint preserved.");

                void CheckChain(SparkFinalRig.Arm arm)
                {
                    var joints = arm.solver.Best;
                    maximumSeamGap = Mathf.Max(maximumSeamGap, Vector3.Distance(joints[0], rig.VisibleShoulder(arm)));
                    float pitch = arm.pitch * Mathf.Abs(rig.visualRoot.lossyScale.x);
                    for (int i = 0; i < arm.activeLinks; i++)
                        maximumLinkError = Mathf.Max(maximumLinkError,
                            Mathf.Abs(Vector3.Distance(joints[i], joints[i + 1]) - pitch));
                }

                GameObject Child(string name, Vector3 position, Quaternion orientation)
                {
                    var obj = new GameObject(name);
                    obj.transform.SetParent(station.transform);
                    obj.transform.SetPositionAndRotation(position, orientation);
                    return obj;
                }
                BoxCollider Handle(string name, float sign)
                {
                    var grip = new GameObject(name);
                    grip.transform.SetParent(item.transform, false);
                    grip.transform.localPosition = Vector3.right * (span * sign * .5f);
                    var shape = grip.AddComponent<BoxCollider>();
                    shape.size = new Vector3(.028f, .018f, .032f);
                    shape.isTrigger = true;
                    return shape;
                }
            }
            finally
            {
                operation.Cancel();
                Object.Destroy(station);
                Object.Destroy(operation);
            }

            bool ShoulderSeam(SparkFinalRig.Arm arm) =>
                arm.solver != null && Vector3.Distance(arm.shoulder.position, rig.VisibleShoulder(arm)) > .02f &&
                Vector3.Distance(arm.solver.Best[0], rig.VisibleShoulder(arm)) < .005f;

            ulong[] ConnectionIds()
            {
                var current = new List<SparkCircuitConnection>();
                manager.CircuitSystem.CopyConnections(current);
                return current.Select(connection => connection.Id).OrderBy(id => id).ToArray();
            }
        }

        private static void AddVisual(Transform parent, Vector3 size, Material material = null)
        {
            var mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            mesh.transform.SetParent(parent, false);
            mesh.transform.localScale = size;
            if (material) mesh.GetComponent<MeshRenderer>().sharedMaterial = material;
            var collider = mesh.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
        }

        private static async Task Until(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 25f;
            while (!condition())
            {
                Require(Application.isPlaying && Time.realtimeSinceStartup < deadline, "Native fixture timed out");
                await Task.Yield();
            }
        }

        private static void Require(bool value, string reason)
        {
            if (!value) throw new InvalidOperationException(reason + ".");
        }
    }
}
#endif
