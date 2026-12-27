using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace ProjectSpark.AdaptiveUI.GesturePilot.Editor
{
    public static class SparkGestureUnifiedStudio
    {
        const string Menu="Tools/Project Spark/Gesture UI/";
        const string KnownHostGuid="30655e4712322784bb347de4374f0ec3";
        static T[] Rows<T>() where T:Component => SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
        static void Mark(UnityEngine.Object o){PrefabUtility.RecordPrefabInstancePropertyModifications(o);EditorUtility.SetDirty(o);}
        static void Set(GameObject g,bool active){if(g && g.activeSelf!=active){Undo.RecordObject(g,"Retire gesture chrome");g.SetActive(active);Mark(g);}}
        static bool KnownHost(SparkNativeWindowHost h)
        {
            var source=PrefabUtility.GetCorrespondingObjectFromSource(h.gameObject);
            return !h.transform.parent && source && AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source))==KnownHostGuid &&
                !h.GetComponentInChildren<EventSystem>(true) && !h.GetComponentInChildren<SparkWireListUI>(true);
        }
        [MenuItem(Menu+"1. Migrate and enable PC + Mobile")]
        public static void Migrate()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlayingOrWillChangePlaymode || scene.name!="MainMenu" || scene.isDirty ||
               Application.dataPath.IndexOf("Project_Spark_Master_Project",StringComparison.OrdinalIgnoreCase)>=0)
            {EditorUtility.DisplayDialog("Gesture UI","Use a saved MainMenu in the isolated debug clone, outside Play Mode.","OK");return;}
            var wires=Rows<SparkWireListUI>();var hosts=Rows<SparkNativeWindowHost>();var old=Rows<SparkAdaptivePanel>();
            if(wires.Length!=1 || Rows<EventSystem>().Count(x=>x.isActiveAndEnabled)!=1 ||
                !Rows<EventSystem>().Any(x=>x.isActiveAndEnabled && x.GetComponents<BaseInputModule>().Any(m=>m.isActiveAndEnabled)) ||
                hosts.Any(h=>!KnownHost(h)) || Rows<SparkGestureCohortConfig>().Any(c=>c.gameObject!=wires[0].gameObject))
            {Debug.LogError("[Gesture UI] Migration refused: unexpected native owner, old host, or EventSystem.");return;}
            foreach(var a in old)
                if(!a.Toolbar || !a.ResizeGrip || a.Toolbar.transform==a.transform ||
                    a.ResizeGrip.transform==a.transform || !a.Toolbar.IsChildOf(a.transform) ||
                    !a.ResizeGrip.transform.IsChildOf(a.transform))
                {Debug.LogError("[Gesture UI] Unreviewed legacy chrome: "+a.name+". No scene changed.");return;}
            if(!EditorUtility.DisplayDialog("Replace earlier adaptive UI",
                "Disable "+old.Length+" legacy adapters and "+hosts.Length+" V3 hosts; retain native panel objects and source references. Review native roots and enable the merged runtime. The saved scene remains backed up.","Migrate","Cancel"))return;
            var project=Directory.GetParent(Application.dataPath).FullName;
            var backup=Path.Combine(project,"Reports","SparkGestureFinalInstall","SceneBeforeMigration.unity");
            if(!Directory.Exists(Path.GetDirectoryName(backup)))
            {Debug.LogError("[Gesture UI] Run the unified source installer first.");return;}
            if(!File.Exists(backup))File.Copy(Path.Combine(project,scene.path),backup);
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Migrate SPARK gesture UI");
            try
            {
                foreach(var h in hosts)Set(h.gameObject,false);
                foreach(var a in old)
                {
                    Undo.RecordObject(a,"Retire old adapter");a.enabled=false;Mark(a);
                    Set(a.Toolbar.gameObject,false);Set(a.ResizeGrip.gameObject,false);
                }
                foreach(var target in Rows<SparkNativeWindowTarget>())
                {Undo.RecordObject(target,"Retire old registration");target.enabled=false;Mark(target);}
                var wire=wires[0];var so=new SerializedObject(wire);
                so.FindProperty("gesturePilotEnabled").boolValue=true;
                so.FindProperty("gesturePilotLegacyHost").objectReferenceValue=null;
                so.ApplyModifiedProperties();Mark(wire);
                var config=wire.GetComponent<SparkGestureCohortConfig>();
                if(!config)config=Undo.AddComponent<SparkGestureCohortConfig>(wire.gameObject);
                var previous=config.routes??Array.Empty<SparkGestureCohortConfig.Route>();
                var routes=new List<SparkGestureCohortConfig.Route>();
                foreach(var key in SparkGestureCohortStudio.Keys)
                {
                    var route=SparkNativeWindowRoutes.Defaults().Single(r=>r.key==key);
                    var rect=SparkGestureCohortStudio.Exact(route.path);
                    if(!SparkGestureCohortStudio.NativeOwnerMatches(key,rect))
                    {Debug.LogWarning("[Gesture UI] SKIP "+key+": native visual/owner mismatch.");continue;}
                    if(!SparkGestureCohortStudio.Review(rect,out var unused,out var reason))
                    {Debug.LogWarning("[Gesture UI] SKIP "+key+": "+reason);continue;}
                    if(routes.Any(r=>r.reviewedVisual && (rect.IsChildOf(r.reviewedVisual)||r.reviewedVisual.IsChildOf(rect))))
                    {Debug.LogWarning("[Gesture UI] SKIP "+key+": nested gesture window.");continue;}
                    routes.Add(new SparkGestureCohortConfig.Route{key=key,reviewedVisual=rect,
                        minimizeVerified=previous.Any(r=>r!=null&&r.key==key&&r.reviewedVisual==rect&&r.minimizeVerified)});
                }
                if(Rows<SparkEngineeringMissionAdvisorPanel>().Length<=1)
                    routes.Add(new SparkGestureCohortConfig.Route{key="level-readiness",nativeGenerated=true});
                Undo.RecordObject(config,"Unified allowlist");config.routes=routes.ToArray();config.enabled=true;Mark(config);
                EditorSceneManager.MarkSceneDirty(scene);Undo.CollapseUndoOperations(group);
                Debug.Log("[Gesture UI] Migrated. Wire Manager + "+routes.Count+" candidates: "+string.Join(", ",routes.Select(r=>r.key))+
                    ". Save scene; enter Play Mode. Skipped panels retain native UI.");
            }
            catch(Exception e){Undo.RevertAllDownToGroup(group);Debug.LogException(e);}
        }
        [MenuItem(Menu+"2. Run source fixture tests")]
        public static void Tests()
        {
            SparkGesturePilotTests.Run();SparkGestureCohortTests.Run();
            if(SparkGestureWindow.ProfilePrefix(true)==SparkGestureWindow.ProfilePrefix(false) ||
               !Mathf.Approximately(SparkGestureWindow.WheelSteps(120),1) ||
               !Mathf.Approximately(SparkGestureWindow.WheelSteps(-120),-1))
                throw new InvalidOperationException("PC/mobile profile or wheel fixture failed.");
            Debug.Log("[Gesture UI] PC/mobile profile and wheel fixtures passed. Device and PC play tests still required.");
        }
        private static readonly string[] ExpectedRoutes={
            "wires","faults","tutorial","shop-quick","whiteboard","three-tools","telemetry","experiments",
            "level-readiness","voltage","meter","component-shop","inventory","learning","quick-ai","measurement",
            "view-tools","wire-controls","guided-paths","learning-coach","unified-tutorial","assessment",
            "engineering","device-operator","tools"
        };

        [MenuItem(Menu+"5. Audit live panel bindings (Play Mode)")]
        public static void AuditLive()
        {
            if(!Application.isPlaying || SceneManager.GetActiveScene().name!="MainMenu")
            {Debug.LogWarning("[Gesture Audit] Enter MainMenu Play Mode first.");return;}
            var all=UnityEngine.Object.FindObjectsByType<SparkGestureWindow>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            var bound=all.Where(x=>x.DiagnosticBound && !string.IsNullOrEmpty(x.DiagnosticRoute)).ToArray();
            var ids=new HashSet<string>(bound.Select(x=>x.DiagnosticRoute));
            int activeEvents=UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include,FindObjectsSortMode.None).Count(x=>x.isActiveAndEnabled);
            int oldHosts=UnityEngine.Object.FindObjectsByType<SparkNativeWindowHost>(FindObjectsInactive.Include,FindObjectsSortMode.None).Count(x=>x.isActiveAndEnabled);
            int legacy=UnityEngine.Object.FindObjectsByType<SparkAdaptivePanel>(FindObjectsInactive.Include,FindObjectsSortMode.None).Count(x=>x.isActiveAndEnabled);
            int oldTargets=UnityEngine.Object.FindObjectsByType<SparkNativeWindowTarget>(FindObjectsInactive.Include,FindObjectsSortMode.None).Count(x=>x.isActiveAndEnabled);
            var duplicates=bound.GroupBy(x=>x.DiagnosticRoute).Where(g=>g.Count()>1).Select(g=>g.Key).ToArray();
            var output=new System.Text.StringBuilder();
            output.AppendLine("[Gesture Audit] Snapshot — not a gesture or performance test.");
            output.AppendLine($"Bound unique routes {ExpectedRoutes.Count(x=>ids.Contains(x))}/{ExpectedRoutes.Length}; shown/ready {bound.Count(x=>x.DiagnosticReady)}; capture {bound.Count(x=>x.DiagnosticCaptured)}.");
            output.AppendLine($"Active EventSystems {activeEvents}; legacy adapters {legacy}; V3 hosts {oldHosts}; V3 targets {oldTargets}.");
            output.AppendLine("Duplicate route IDs: "+(duplicates.Length==0?"none":string.Join(", ",duplicates)));
            output.AppendLine("Missing/not yet built: "+string.Join(", ",ExpectedRoutes.Where(x=>!ids.Contains(x))));
            foreach(var w in bound.OrderBy(x=>x.DiagnosticRoute))
            {
                var path=w.name;
                for(var t=w.transform.parent;t;t=t.parent)path=t.name+"/"+path;
                output.AppendLine(w.DiagnosticRoute+" | "+(w.DiagnosticReady?"ready":"hidden/not ready")+" | "+path);
            }
            output.AppendLine("Smart Switch uses its native pooled gesture path; verify independently on a wired-switch level.");
            if(activeEvents!=1 || oldHosts!=0 || legacy!=0 || oldTargets!=0 || duplicates.Length>0)
                Debug.LogWarning(output.ToString());
            else Debug.Log(output.ToString());
        }
        [MenuItem(Menu+"3. Test selected panel native minimize (Play Mode)")]
        public static void TestMinimize()=>SparkGestureCohortStudio.TestSelectedMinimize();
        [MenuItem(Menu+"4. Verify Wire Manager launcher (Edit Mode)")]
        public static void VerifyWire()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            var wires=Rows<SparkWireListUI>();if(wires.Length!=1)return;
            if(!EditorUtility.DisplayDialog("Native restore","Confirm you tested Wire Manager minimize and restore via the existing launcher on this clone.","Confirmed","Cancel"))return;
            var s=new SerializedObject(wires[0]);s.FindProperty("gesturePilotMinimizeVerified").boolValue=true;
            s.ApplyModifiedProperties();Mark(wires[0]);EditorSceneManager.MarkSceneDirty(wires[0].gameObject.scene);
        }
    }
}
