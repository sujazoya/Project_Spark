#if UNITY_EDITOR
using System.Text;
using System;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.SparkV5.Pro;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.AdaptiveBody.Editor
{
    public static class SparkAdaptiveBodyDiagnostics
    {
        private const string Menu = "Project Spark/SUPER AI/Adaptive Body/";
        [MenuItem(Menu + "V27 Diagnostics for Selected Spark")]
        public static void Validate()
        {
            GameObject selected = Selection.activeGameObject;
            if (!selected) { Debug.LogWarning("[Spark Body] Select the original Spark character"); return; }
            var rig=selected.GetComponentInChildren<SparkAdaptiveBodyRig>(true);
            var controller=selected.GetComponentInChildren<SparkAdaptiveBodyController>(true);
            var cycle=selected.GetComponentInChildren<SparkBodyFullCycleSolver>(true);
            var executive=selected.GetComponentInChildren<SparkAdaptiveBodyOrchestrator>(true);
            var character = selected.GetComponentInChildren<SparkProCharacter>(true);
            var arms = selected.GetComponentsInChildren<SparkTelescopicArms>(true);
            var report=new StringBuilder("[Spark Adaptive Body v27]\n");
            report.AppendLine("Original rig: " +(rig ? rig.Describe() : "MISSING"));
            report.AppendLine("Native owner: " +(controller && controller.NativeArmsAvailable ? "FOUND" : "NOT FOUND"));
            report.AppendLine("Full-cycle solver: " +(cycle ? "INSTALLED" : "MISSING"));
            report.AppendLine("Executive bridge: " +(executive ? "INSTALLED" : "MISSING"));
            report.AppendLine("Approval: external Engineering Control Hub must authorize actions");
            report.AppendLine("Native executor owner: " +
                (controller && controller.TryGetComponent<SparkNativeWireCinematic>(out _) ? "BOUND" : "MISSING"));
            var bridge = character ? character.GetComponent<SparkTelescopicNativeWireBridge>() : null;
            var director = character ? character.GetComponent<SparkNativeWireDirector>() : null;
            var port = character ? character.GetComponent<SparkAINativeSignalWirePort>() : null;
            var hub = character ? character.GetComponent<SparkEngineeringControlHub>() : null;
            bool nativeStack = bridge && bridge.CinematicExtensionEnabled && director && port && hub;
            report.AppendLine($"Native Wire/Hub stack installed: {nativeStack}");
            if (Application.isPlaying && bridge && port)
                report.AppendLine($"Live original-hand bridge configured: {bridge.IsConfigured} | Live native tool port configured: {port.IsConfigured}");
            report.AppendLine("Native actions observed: " + (executive ? executive.NativeActionsStarted : 0));
            bool originalHands = rig && character && rig.RightHand == character.ResolveOriginalAnchor("Wrist_R") &&
                rig.LeftHand == character.ResolveOriginalAnchor("Wrist_L") && rig.LeftHand != rig.RightHand;
            bool unique = arms.Length == 1 && selected.GetComponentsInChildren<SparkAdaptiveBodyController>(true).Length == 1 &&
                selected.GetComponentsInChildren<SparkAdaptiveBodyOrchestrator>(true).Length == 1;
            bool nativeCollision = arms.Length == 1 && arms[0].HasNativeCollisionConfiguration;
            report.AppendLine($"Original wrist identities: {originalHands} | Singular native/body owners: {unique}");
            report.AppendLine($"Native arm collision configured: {nativeCollision} | Authored reach: {(arms.Length == 1 ? arms[0].MaximumReach : 0):F2} m");
            if (executive) report.AppendLine($"State: {executive.CurrentState} | {executive.LastReason}");
            if(!rig || !rig.IsBound || !controller || !controller.NativeArmsAvailable || !originalHands || !unique || !nativeCollision || !nativeStack)
                Debug.LogWarning(report.ToString(),selected);
            else Debug.Log(report.ToString(),selected);
        }
        [MenuItem(Menu + "V27 Static Self-Test")]
        public static void SelfTest()
        {
            var go=new GameObject("Spark Adaptive Body v25 isolated test");
            try
            {
                var rig=go.AddComponent<SparkAdaptiveBodyRig>();
                var body=go.AddComponent<SparkAdaptiveBodyController>();
                var solver=go.AddComponent<SparkBodyFullCycleSolver>();
                var orchestrator=go.AddComponent<SparkAdaptiveBodyOrchestrator>();
                SparkBodyCyclePlan result;
                bool unauthorized=orchestrator.TryPrepareAction("test",true,null,Vector3.zero,1f,out result);
                if(unauthorized) throw new System.Exception("Invalid target was permitted");
                var plan=solver.Evaluate(true,Vector3.zero,null,0f,Vector3.zero,"test");
                if(plan.Valid) throw new System.Exception("Unbound body was permitted");
                if(rig.IsBound || body.Ready) throw new System.Exception("Missing original rig was accepted");
                Debug.Log("[Adaptive Body v25] Isolated static self-test PASS: invalid target, missing rig and native ownership are rejected");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [MenuItem(Menu + "Toggle Original Rig Motion Preview")]
        private static void ToggleMotionPreview()
        {
            showingMotion = !showingMotion;
            if (showingMotion) SceneView.duringSceneGui += DrawMotion;
            else SceneView.duringSceneGui -= DrawMotion;
            SceneView.RepaintAll();
        }

        private static bool showingMotion;
        private static void DrawMotion(SceneView view)
        {
            var selected = Selection.activeGameObject;
            if (!selected || !selected.TryGetComponent<SparkAdaptiveBodyRig>(out var rig) || !rig.IsBound) return;
            using (new Handles.DrawingScope(Color.cyan))
            {
                Handles.DrawLine(rig.RightShoulder.position, rig.RightElbow.position, 2f);
                Handles.DrawLine(rig.RightElbow.position, rig.RightHand.position, 2f);
                Handles.DrawLine(rig.LeftShoulder.position, rig.LeftElbow.position, 2f);
                Handles.DrawLine(rig.LeftElbow.position, rig.LeftHand.position, 2f);
                if (rig.GetComponent<SparkAdaptiveBodyOrchestrator>() is { } body)
                    Handles.Label(rig.RightHand.position, body.CurrentState + " | " + body.LastReason);
            }
        }

        internal static async Task VerifyCampaign(Action<string> log)
        {
            SelfTest();
            const string path = "Assets/ProjectSpark/SparkV5/Pro/Generated/Spark AI.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Check(prefab && GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(prefab) == 0, "The campaign character prefab must resolve.");
            var character = UnityEngine.Object.FindObjectsByType<SparkProCharacter>(FindObjectsSortMode.None)
                .Single(candidate => candidate.GetComponent<SparkNativeWireCinematic>());
            var body = character.GetComponent<SparkAdaptiveBodyController>();
            var orchestrator = character.GetComponent<SparkAdaptiveBodyOrchestrator>();
            var arms = character.GetComponent<SparkTelescopicArms>();
            Check(body && orchestrator && arms && body.Validate(out _), "The live Adaptive Body could not bind to the original rig.");
            Check(character.GetComponentsInChildren<SparkTelescopicArms>(true).Length == 1 &&
                body.Rig.RightShoulder == character.GetAnchor("Shoulder_R") && body.Rig.RightElbow == character.GetAnchor("Elbow_R") &&
                body.Rig.RightHand == character.GetAnchor("Wrist_R") && body.Rig.LeftShoulder == character.GetAnchor("Shoulder_L") &&
                body.Rig.LeftElbow == character.GetAnchor("Elbow_L") && body.Rig.LeftHand == character.GetAnchor("Wrist_L") &&
                body.Rig.Spine == character.GetAnchor("Body") && body.Rig.Head == character.GetAnchor("Head") &&
                character.GetAnchor("Thumb_R") && character.GetAnchor("FingerTip0_R") &&
                character.GetAnchor("Thumb_L") && character.GetAnchor("FingerTip0_L"),
                "Adaptive Body must use the same original wrist, elbow, shoulder, torso and finger pivots.");
            log("PASS MainMenu original rig and one native arm owner. Body and head anchors resolved on the existing Spark character.");
            Check(!orchestrator.ObserveAuthorizedNativeMotion("denied", body.Rig.RightHand, () => false) &&
                !orchestrator.TryPrepareAction("denied", true, body.Rig.RightHand, Vector3.zero, 1f, out _),
                "An unauthorized adaptive action was accepted.");
            Check(orchestrator.ObserveAuthorizedNativeMotion("verification-only", body.Rig.RightHand, () => true),
                "The native body observer did not accept an authorized test lifecycle.");
            Vector3 point = body.Rig.RightHand.position;
            Check(orchestrator.CheckNativeLead("verification-only", point, point + Vector3.right, 1f, .025f) &&
                !orchestrator.CheckNativeLead("verification-only", point, point + Vector3.right * 1.06f, 1f, .025f),
                "Native span limits did not reject the measured overrun.");
            orchestrator.ObserveNativeMotionFinished("verification-only", true);
            log("PASS Adaptive authorization, lifecycle and unchanged native lead limit.");
            orchestrator.CancelAndRecover();
            await Task.Delay(100);
            Check(body.Mode == SparkAdaptiveBodyController.BodyMode.Idle && arms.AreOriginalArmsResting,
                "Adaptive recovery did not confirm both original arms at rest.");
            orchestrator.EmergencyStop();
            Check(!orchestrator.ObserveAuthorizedNativeMotion("emergency", body.Rig.RightHand, () => true),
                "Emergency latch admitted a new adaptive action.");
            Check(!body.SetMode(SparkAdaptiveBodyController.BodyMode.Idle), "General animation state cleared the emergency latch.");
            var executive = character.GetComponent<SparkProExecutive>();
            executive.Ask("Hey Spark, return to idle.");
            Check(body.Mode == SparkAdaptiveBodyController.BodyMode.Idle &&
                orchestrator.CurrentState == SparkAdaptiveBodyOrchestrator.State.Idle,
                "Spark Live could not acknowledge recovery and clear the emergency latch.");
            log("PASS Idle recovery and emergency latch on the live original rig.");
        }

        private static void Check(bool ok, string reason)
        { if (!ok) throw new InvalidOperationException(reason); }
    }
}
#endif
