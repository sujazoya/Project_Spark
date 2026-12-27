using System;
using System.Collections.Generic;
using System.Linq;
using ProjectSpark.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace ProjectSpark.AdaptiveUI.GesturePilot.Editor
{
    public static class SparkGesturePilotStudio
    {
        const string Menu="Tools/Project Spark/Universal Adaptive UI/Gesture Pilot/";
        const string KnownHostGuid="30655e4712322784bb347de4374f0ec3";
        static bool ValidScene() => !EditorApplication.isPlayingOrWillChangePlaymode &&
            SceneManager.GetActiveScene().isLoaded && SceneManager.GetActiveScene().name=="MainMenu";
        static T[] InScene<T>() where T:Component =>
            SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
        static bool KnownHost(GameObject go)
        {
            if(!go || go.transform.parent || !go.GetComponent<SparkNativeWindowHost>())return false;
            var source=PrefabUtility.GetCorrespondingObjectFromSource(go);
            return source && AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source))==KnownHostGuid;
        }
        static SparkWireListUI SingleWire()
        {
            var rows=InScene<SparkWireListUI>();
            if(rows.Length!=1)throw new InvalidOperationException("Expected exactly one native Wire Manager in MainMenu.");
            return rows[0];
        }
        static void Record(UnityEngine.Object obj)
        {
            Undo.RecordObject(obj,"Spark Gesture Pilot");
        }
        static void Mark(UnityEngine.Object obj)
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
            EditorUtility.SetDirty(obj);
        }
        static bool RequireClone()
        {
            if(!ValidScene()){EditorUtility.DisplayDialog("Gesture Pilot","Open saved MainMenu in Edit Mode in an isolated project clone.","OK");return false;}
            if(Application.dataPath.IndexOf("Project_Spark_Master_Project",StringComparison.OrdinalIgnoreCase)>=0)
            {EditorUtility.DisplayDialog("Gesture Pilot","Master project refused. Use an isolated clone.","OK");return false;}
            return true;
        }

        static void Enable()
        {
            if(!RequireClone())return;
            try
            {
                var wire=SingleWire();
                var so=new SerializedObject(wire);
                if(so.FindProperty("gesturePilotEnabled").boolValue){Debug.Log("[Gesture Pilot] Already enabled.");return;}
                var events=InScene<EventSystem>().Where(e=>e.isActiveAndEnabled).ToArray();
                if(events.Length!=1 || !events[0].GetComponents<BaseInputModule>().Any(m=>m.isActiveAndEnabled))
                    throw new InvalidOperationException("Expected exactly one active existing EventSystem and input module. Resolve before pilot.");
                var hosts=InScene<SparkNativeWindowHost>().Where(h=>h.isActiveAndEnabled).ToArray();
                var legacy=InScene<SparkAdaptivePanel>();
                Debug.Log($"[Gesture Pilot] MainMenu: EventSystems={events.Length}, active V3 hosts={hosts.Length}, old adaptive components={legacy.Length}.");
                if(hosts.Length>1 || hosts.Any(h=>!KnownHost(h.gameObject)))
                    throw new InvalidOperationException("Unexpected V3 host; refusing automatic scene overrides.");
                GameObject host=hosts.Length==1?hosts[0].gameObject:null;
                if(host && (host.GetComponentsInChildren<SparkWireListUI>(true).Length!=0 || host.GetComponentsInChildren<EventSystem>(true).Length!=0))
                    throw new InvalidOperationException("Host contains unrelated native components; refusing.");
                if(!EditorUtility.DisplayDialog("Enable isolated Wire Manager pilot",
                    "This will opt in only Wire Manager and temporarily deactivate the reviewed V3.3 host (if active). Other native panels remain native; older V1/V2 components are not removed. All changes are Undoable. Save the clone scene manually if you wish.",
                    "Enable pilot","Cancel"))return;
                Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Enable Spark Gesture Pilot");
                Record(wire);
                so.FindProperty("gesturePilotEnabled").boolValue=true;
                so.FindProperty("gesturePilotMinimizeVerified").boolValue=false;
                so.FindProperty("gesturePilotLegacyHost").objectReferenceValue=host;
                so.ApplyModifiedProperties();Mark(wire);
                if(host){Record(host);host.SetActive(false);Mark(host);}
                EditorSceneManager.MarkSceneDirty(wire.gameObject.scene);
                Undo.CollapseUndoOperations(undo);
                Debug.Log("[Gesture Pilot] Enabled in clone. Enter Play Mode, open Wire Manager using existing launcher, then test gestures.");
            }
            catch(Exception ex){Debug.LogError("[Gesture Pilot] Refused: "+ex.Message);}
        }

        static void TestNativeMinimize()
        {
            if(!EditorApplication.isPlaying){Debug.LogWarning("[Gesture Pilot] Enter Play Mode first.");return;}
            var manager=ProjectSpark.UIManagement.SparkUIManager.Instance;
            if(!manager || !manager.Find("wires") || !manager.Minimize("wires"))
                Debug.LogWarning("[Gesture Pilot] Native minimize refused. Open Wire Manager before testing.");
            else Debug.Log("[Gesture Pilot] Native manager minimized Wire Manager. Restore it using the original workshop tools shortcut.");
        }

        static void EnableMinimize()
        {
            if(!RequireClone())return;
            try
            {
                var wire=SingleWire();var so=new SerializedObject(wire);
                if(!so.FindProperty("gesturePilotEnabled").boolValue)throw new InvalidOperationException("Enable pilot first.");
                if(!EditorUtility.DisplayDialog("Confirm native launcher test",
                    "Have you verified in Play Mode that the existing Wire Manager shortcut reliably opens the native panel after it has been minimized? Enable long-press only after that test.","Restore tested","Cancel"))return;
                Record(wire);so.FindProperty("gesturePilotMinimizeVerified").boolValue=true;so.ApplyModifiedProperties();Mark(wire);
                EditorSceneManager.MarkSceneDirty(wire.gameObject.scene);
            }
            catch(Exception ex){Debug.LogError("[Gesture Pilot] "+ex.Message);}
        }

        static void Restore()
        {
            if(!RequireClone())return;
            try
            {
                var wire=SingleWire();var so=new SerializedObject(wire);
                var host=so.FindProperty("gesturePilotLegacyHost").objectReferenceValue as GameObject;
                if(host && !KnownHost(host))throw new InvalidOperationException("Recorded host changed; restore manually.");
                if(!EditorUtility.DisplayDialog("Restore pilot scene",
                    "Disable the native pilot and reactivate only the V3.3 host previously disabled by this tool. No assets are deleted.",
                    "Restore","Cancel"))return;
                Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Record(wire);
                so.FindProperty("gesturePilotEnabled").boolValue=false;
                so.FindProperty("gesturePilotMinimizeVerified").boolValue=false;
                so.FindProperty("gesturePilotLegacyHost").objectReferenceValue=null;
                so.ApplyModifiedProperties();Mark(wire);
                if(host&&!host.activeSelf){Record(host);host.SetActive(true);Mark(host);}
                EditorSceneManager.MarkSceneDirty(wire.gameObject.scene);Undo.CollapseUndoOperations(undo);
                Debug.Log("[Gesture Pilot] Original scene configuration restored. Save clone scene before source rollback.");
            }
            catch(Exception ex){Debug.LogError("[Gesture Pilot] "+ex.Message);}
        }
    }
}
