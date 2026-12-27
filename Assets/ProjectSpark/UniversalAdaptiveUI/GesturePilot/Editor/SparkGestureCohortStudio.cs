using System;
using System.Linq;
using System.Collections.Generic;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.UI;
using ProjectSpark.UI.VisualTeaching;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ProjectSpark.AdaptiveUI.GesturePilot.Editor
{
    public static class SparkGestureCohortStudio
    {
        const string Menu="Tools/Project Spark/Universal Adaptive UI/Gesture Pilot/";
        internal static readonly string[] Keys={"faults","tutorial","shop-quick","whiteboard","three-tools","telemetry","experiments","voltage","meter"};
        static bool CloneScene()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().name!="MainMenu" ||
               Application.dataPath.IndexOf("Project_Spark_Master_Project",StringComparison.OrdinalIgnoreCase)>=0)
            { EditorUtility.DisplayDialog("Gesture Cohort","Open MainMenu in Edit Mode in the isolated debug clone. Master is refused.","OK");return false; }
            return true;
        }
        static T[] InScene<T>() where T:Component => SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(g=>g.GetComponentsInChildren<T>(true)).ToArray();
        internal static RectTransform Exact(string path)
        {
            var parts=path.Split('/');
            var matches=SceneManager.GetActiveScene().GetRootGameObjects().Where(g=>g.name==parts[0]).ToArray();
            if(matches.Length!=1)return null;
            Transform current=matches[0].transform;
            for(int i=1;i<parts.Length;i++)
            {
                var children=new List<Transform>();
                foreach(Transform t in current)if(t.name==parts[i])children.Add(t);
                if(children.Count!=1)return null;current=children[0];
            }
            return current as RectTransform;
        }
        static bool OwnerMatches<T>(RectTransform root,string field,Func<T,RectTransform> fallback=null) where T:Component
        {
            var owners=InScene<T>();
            if(owners.Length!=1 || !root)return false;
            var property=new SerializedObject(owners[0]).FindProperty(field);
            if(property==null)return false;
            var value=property.objectReferenceValue;
            var actual=value as RectTransform;
            if(!actual && value is GameObject go)actual=go.transform as RectTransform;
            if(!actual && value is Component component)actual=component.transform as RectTransform;
            if(!actual && fallback!=null)actual=fallback(owners[0]);
            return actual==root;
        }
        internal static bool NativeOwnerMatches(string key,RectTransform root)
        {
            switch(key)
            {
                case "voltage":return OwnerMatches<SparkVoltageDrawer>(root,"drawerPanel");
                case "meter":return OwnerMatches<SparkVirtualMultimeter>(root,"panel");
                case "faults":return OwnerMatches<SparkWorkbenchFaultInspector>(root,"expandedPanel");
                case "tutorial":return OwnerMatches<ProjectSparkTutorialHub>(root,"drawer",o=>o.transform.Find("Drawer") as RectTransform);
                case "shop-quick":return OwnerMatches<ProjectSparkShopHUDDrawer>(root,"drawer",o=>o.transform as RectTransform);
                case "whiteboard":return OwnerMatches<SparkVisualTeachingManager>(root,"whiteboardGroup");
                case "three-tools":return OwnerMatches<ProjectSparkThreeModeToolsPanel>(root,"drawer",o=>o.transform as RectTransform);
                case "telemetry":return OwnerMatches<SparkElectricalTelemetryBridge>(root,"telemetryCard");
                case "experiments":return OwnerMatches<SparkCircuitExperimentLab>(root,"window");
                default:return false;
            }
        }
        internal static bool Review(RectTransform root,out SparkAdaptivePanel old,out string reason)
        {
            old=null;reason=null;
            if(!root || !(root.parent is RectTransform) || root.GetComponent<Canvas>())
            {reason="not a floating RectTransform";return false;}
            var canvas=root.GetComponentInParent<Canvas>(true);
            if(!canvas || canvas.rootCanvas.renderMode==RenderMode.WorldSpace || root.parent.GetComponent<LayoutGroup>())
            {reason="world-space or layout-owned";return false;}
            for(var t=root.parent;t;t=t.parent)
                if(t.GetComponent<Mask>() || t.GetComponent<RectMask2D>())
                {reason="clipping ancestor";return false;}
            if(Quaternion.Angle(root.localRotation,Quaternion.identity)>.01f || root.localScale.x<=0 ||
               Mathf.Abs(root.localScale.x-root.localScale.y)>.001f)
            {reason="unsupported rotation/scale";return false;}
            if(root.GetComponent<Animator>() && root.GetComponent<Animator>().enabled)
            {reason="animated visual transform";return false;}
            var ancestry=root.GetComponentsInParent<SparkAdaptivePanel>(true);
            var descendants=root.GetComponentsInChildren<SparkAdaptivePanel>(true);
            if(ancestry.Any(x=>x.transform!=root && x.enabled)||descendants.Any(x=>x.transform!=root && x.enabled)||
                root.GetComponents<SparkAdaptivePanel>().Length>1)
            {reason="nested legacy geometry";return false;}
            old=root.GetComponent<SparkAdaptivePanel>();
            if(old && (!old.Toolbar || !old.ResizeGrip || old.Toolbar.transform==root ||
                old.ResizeGrip.transform==root || !old.Toolbar.IsChildOf(root) || !old.ResizeGrip.transform.IsChildOf(root)))
            {reason="unknown legacy chrome references";return false;}
            return true;
        }
        static void Mark(UnityEngine.Object obj)
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
            EditorUtility.SetDirty(obj);
        }

        public static void Enable()
        {
            if(!CloneScene())return;
            var wires=InScene<SparkWireListUI>();
            if(wires.Length!=1 || !wires[0].GesturePilotEnabled)
            { Debug.LogWarning("[Gesture Cohort] Enable Wire Manager pilot first.");return; }
            var wire=wires[0];
            if(wire.GetComponent<SparkGestureCohortConfig>())
            { Debug.LogWarning("[Gesture Cohort] Already configured; restore cohort before re-audit.");return; }
            if(InScene<SparkNativeWindowHost>().Any(h=>h.isActiveAndEnabled))
            { Debug.LogWarning("[Gesture Cohort] V3 host active. Use pilot setup first.");return; }
            if(InScene<EventSystem>().Count(e=>e.isActiveAndEnabled)!=1)
            { Debug.LogWarning("[Gesture Cohort] Exactly one active EventSystem required.");return; }
            var routes=new List<SparkGestureCohortConfig.Route>();
            foreach(var key in Keys)
            {
                var route=SparkNativeWindowRoutes.Defaults().Single(r=>r.key==key);
                var rt=Exact(route.path);
                if(!NativeOwnerMatches(key,rt))
                {Debug.LogWarning("[Gesture Cohort] SKIP "+key+": native owner or reference differs");continue;}
                if(!Review(rt,out var old,out var reason))
                {Debug.LogWarning("[Gesture Cohort] SKIP "+key+": "+reason);continue;}
                var item=new SparkGestureCohortConfig.Route{key=key,reviewedVisual=rt,legacy=old};
                if(old)
                {
                    item.legacyWasEnabled=old.enabled;
                    item.toolbar=old.Toolbar.gameObject;item.toolbarWasActive=item.toolbar.activeSelf;
                    item.resize=old.ResizeGrip.gameObject;item.resizeWasActive=item.resize.activeSelf;
                }
                routes.Add(item);
            }
            if(InScene<SparkEngineeringMissionAdvisorPanel>().Length==1)
                routes.Add(new SparkGestureCohortConfig.Route{key="level-readiness",nativeGenerated=true});
            if(routes.Count==0){Debug.LogWarning("[Gesture Cohort] No supported exact routes resolved.");return;}
            if(!EditorUtility.DisplayDialog("Enable reviewed floating panels",
                "Opt in these exact native panels in clone only:\n"+string.Join(", ",routes.Select(x=>x.key))+
                "\nOnly each reviewed root's own legacy adapter/chrome is temporarily disabled. Other panels stay unchanged. Save the scene manually if desired.",
                "Enable cohort","Cancel"))return;
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Enable gesture cohort");
            var config=Undo.AddComponent<SparkGestureCohortConfig>(wire.gameObject);
            Undo.RecordObject(config,"Record legacy state");config.routes=routes.ToArray();Mark(config);
            foreach(var r in routes)
            {
                if(!r.legacy)continue;
                Undo.RecordObject(r.legacy,"Disable previous geometry");r.legacy.enabled=false;Mark(r.legacy);
                Undo.RecordObject(r.toolbar,"Hide previous toolbar");r.toolbar.SetActive(false);Mark(r.toolbar);
                if(r.resize!=r.toolbar){Undo.RecordObject(r.resize,"Hide previous resize grip");r.resize.SetActive(false);Mark(r.resize);}
            }
            EditorSceneManager.MarkSceneDirty(wire.gameObject.scene);Undo.CollapseUndoOperations(group);
            Debug.Log("[Gesture Cohort] Enabled "+routes.Count+" reviewed candidates: "+string.Join(", ",routes.Select(x=>x.key)));
        }

        public static void TestSelectedMinimize()
        {
            if(!EditorApplication.isPlaying || !Selection.activeGameObject)
            {Debug.LogWarning("[Gesture Cohort] In Play Mode select the actual bound panel visual in Hierarchy.");return;}
            var window=Selection.activeGameObject.GetComponentInParent<SparkGestureWindow>();
            if(!window || !window.TestNativeMinimize())
                Debug.LogWarning("[Gesture Cohort] Native manager minimize unavailable or refused.");
            else Debug.Log("[Gesture Cohort] Restore via original launcher. Enable minimizeVerified for that route in clone Inspector only after successful test.");
        }

        public static void Restore()
        {
            if(!CloneScene())return;
            var configs=InScene<SparkGestureCohortConfig>();
            if(configs.Length!=1){Debug.LogWarning("[Gesture Cohort] Exactly one configuration expected.");return;}
            var config=configs[0];
            if(config.routes.Any(r=>r==null || (!r.nativeGenerated && !r.reviewedVisual) ||
                (r.legacy && (!r.toolbar || !r.resize || r.legacy.transform!=r.reviewedVisual))))
            {Debug.LogError("[Gesture Cohort] Recorded references changed; review scene manually. No automatic changes.");return;}
            if(!EditorUtility.DisplayDialog("Restore legacy configuration",
                "Restore recorded original adapter and chrome states for cohort only. The Wire Manager pilot is retained.","Restore","Cancel"))return;
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Restore gesture cohort");
            foreach(var r in config.routes)
            {
                if(!r.legacy)continue;
                Undo.RecordObject(r.legacy,"Restore legacy");r.legacy.enabled=r.legacyWasEnabled;Mark(r.legacy);
                Undo.RecordObject(r.toolbar,"Restore toolbar");r.toolbar.SetActive(r.toolbarWasActive);Mark(r.toolbar);
                if(r.resize!=r.toolbar){Undo.RecordObject(r.resize,"Restore grip");r.resize.SetActive(r.resizeWasActive);Mark(r.resize);}
            }
            var scene=config.gameObject.scene;
            Undo.DestroyObjectImmediate(config);
            EditorSceneManager.MarkSceneDirty(scene);Undo.CollapseUndoOperations(group);
            Debug.Log("[Gesture Cohort] Restored recorded cohort only. Save if rolling back source.");
        }
    }
}
