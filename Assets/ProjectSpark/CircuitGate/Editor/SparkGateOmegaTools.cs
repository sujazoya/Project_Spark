#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectSpark.CircuitGate.Editor
{
    public static class SparkGateOmegaTools
    {
        [MenuItem("Tools/Project Spark/Circuit Gate/Run Ownership Self Tests")]
        public static void RunTests()
        {
            int passed=0;
            CheckTest("single owner and stale ticket",() =>
            {
                var t=new GateTransaction();
                Require(t.Begin(1));Require(!t.Begin(2));Require(!t.MarkStarted(2));Require(t.MarkStarted(1));
                Require(!t.MarkReveal(1,false));Require(t.MarkReveal(1,true));Require(!t.MarkReveal(1,true));
                Require(t.End(1));Require(t.Begin(2));Require(!t.MarkReveal(1,true));Require(!t.End(1));
            },ref passed);
            CheckTest("early cancellation",() =>
            {
                var t=new GateTransaction();Require(t.Begin(3));Require(t.RequestCancel(3));Require(!t.MarkStarted(3));
                Require(t.MarkReveal(3,true));Require(t.End(3));Require(!t.Busy);
            },ref passed);
            CheckTest("timeout and recovery",() =>
            {
                var t=new GateTransaction();Require(t.Begin(4));Require(t.MarkStarted(4));Require(t.MarkTimeout(4));
                Require(!t.MarkTimeout(4));Require(t.Busy);Require(t.RequireRecovery(4));Require(!t.End(4));
                Require(!t.MarkReveal(4,false));Require(t.MarkReveal(4,true));Require(t.End(4));
            },ref passed);
            CheckTest("cancel while native loading",() =>
            {
                var t=new GateTransaction();Require(t.Begin(5));Require(t.MarkStarted(5));Require(t.RequestCancel(5));
                Require(!t.RequestCancel(5));Require(t.Busy);Require(!t.MarkReveal(5,false));
                Require(t.MarkReveal(5,true));Require(t.End(5));
            },ref passed);
            Debug.Log("[CircuitGate OMEGA] PURE OWNERSHIP TESTS PASS "+passed+"/4. Not a scene/Android test.");
        }
        private static void CheckTest(string name,Action test,ref int passed)
        { test();passed++;Debug.Log("[CircuitGate OMEGA] PASS "+name); }
        private static void Require(bool value) { if (!value) throw new InvalidOperationException("Transaction assertion failed"); }

        [MenuItem("Tools/Project Spark/Circuit Gate/Validate Baked Prefab")]
        public static void ValidatePrefab()
        {
            const string path="Assets/ProjectSpark/CircuitGate/SparkCircuitGate.prefab";
            var p=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!p) throw new InvalidOperationException("Bake Overlay Prefab first.");
            var g=p.GetComponent<SparkCircuitGate>();
            if (!g || !p.GetComponent<SparkGateCoordinator>() || !p.GetComponent<Canvas>())
                throw new InvalidOperationException("Rebake OMEGA prefab; components missing.");
            var so=new SerializedObject(g);
            foreach(string prop in new[]{"visual","textFrame","textGroup","statusText","percentText","gateMaterial","audioSource","closeCue","readyCue","openCue","failureCue"})
                if (so.FindProperty(prop)==null || !so.FindProperty(prop).objectReferenceValue)
                    throw new InvalidOperationException("Missing binding "+prop);
            var raw=so.FindProperty("visual").objectReferenceValue as RawImage;
            if (!raw || raw.gameObject.activeSelf || !raw.raycastTarget)
                throw new InvalidOperationException("Overlay must start inactive and block UI while active.");
            Debug.Log("[CircuitGate OMEGA] PREFAB BINDINGS PASS. Shader and Play Mode still require testing.");
        }
    }

    [CustomEditor(typeof(SparkGateCoordinator))]
    public sealed class SparkGateCoordinatorInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var c=(SparkGateCoordinator)target;
            if (!Application.isPlaying) { EditorGUILayout.HelpBox("Play Mode previews simulate navigation only; no game scenes or levels change.",MessageType.Info);return; }
            EditorGUILayout.LabelField("Transaction",c.Stage.ToString());
            EditorGUILayout.LabelField("Ticket",c.ActiveTicket.ToString());
            using(new EditorGUI.DisabledScope(c.IsBusy))
            {
                if(GUILayout.Button("Preview coordinated success")) c.PreviewCoordinated(false);
                if(GUILayout.Button("Preview coordinated failure")) c.PreviewCoordinated(true);
            }
            using(new EditorGUI.DisabledScope(!c.IsBusy))
                if(GUILayout.Button("Request safe cancellation")) c.Cancel(c.ActiveTicket);
            for(int i=0;i<c.HistoryCount;i++)
            {
                var r=c.GetHistory(i);
                EditorGUILayout.HelpBox(r.Route+" | "+r.Outcome+" | "+r.ElapsedSeconds.ToString("F2")+" s\n"+r.Detail,MessageType.None);
            }
            if(c.IsBusy) Repaint();
        }
    }
}
#endif
