using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using ProjectSpark.Cameras;
using Unity.Cinemachine;
using AAAUI.VFX;
namespace ProjectSpark.Gameplay.Shelf.Editor
{
    public static class SparkDigitalShelfV81InputProbe
    {
        private const string Menu="Tools/Project Spark/Digital Shelf V8.1/";
        private static string PathOf(Transform t)
        { if(!t)return "none";return t.parent?PathOf(t.parent)+"/"+t.name:t.name; }
        [MenuItem(Menu+"01 Capture input ownership (Play Mode)")]
        public static void Capture()
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter Play Mode first.");
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var panels=new List<SparkDigitalShelfV3Panel>();
            foreach(var root in scene.GetRootGameObjects())panels.AddRange(root.GetComponentsInChildren<SparkDigitalShelfV3Panel>(true));
            if(panels.Count!=1)throw new InvalidOperationException("Expected exactly one Digital Shelf in active scene.");
            var panel=panels[0];var so=new SerializedObject(panel);
            var body=so.FindProperty("bodyRect").objectReferenceValue as RectTransform;
            var group=so.FindProperty("bodyGroup").objectReferenceValue as CanvasGroup;
            var launcher=so.FindProperty("launcher").objectReferenceValue as Button;
            var rig=so.FindProperty("cameraRig").objectReferenceValue as SparkGameCameraRig;
            var es=EventSystem.current;
            if(!body||!group||!launcher||!es)throw new InvalidOperationException("Missing panel references or EventSystem.");
            var sb=new StringBuilder();
            sb.AppendLine("Read-only input snapshot; does not simulate mouse/touch or alter camera/scene.");
            sb.AppendLine($"frame={Time.frameCount} screen={Screen.width}x{Screen.height} safe={Screen.safeArea}");
            sb.AppendLine($"Shelf open={panel.IsOpen} bodyActive={body.gameObject.activeInHierarchy} alpha={group.alpha} raycast={group.blocksRaycasts} interactable={group.interactable} launcher={launcher.gameObject.activeInHierarchy}");
            sb.AppendLine("Selected UI: "+(es.currentSelectedGameObject?PathOf(es.currentSelectedGameObject.transform):"none"));
            sb.AppendLine($"ApplicationFocused={Application.isFocused} (Editor menu may change focus) WireDrawing={SignalWireBuilder.AnyWireDrawing} ConsoleVisible={ProjectSpark.UIManagement.SparkUIMonitorDashboard.IsConsoleVisible}");
            if(rig){var brain=rig.GetComponent<CinemachineBrain>();sb.AppendLine($"Camera={PathOf(rig.transform)} enabled={rig.isActiveAndEnabled} owns={rig.OwnsCamera} wall={rig.ActiveWallDisplay} brainChannel={(brain?brain.ChannelMask.ToString():"none")}");}
            var hits=new List<RaycastResult>(64);var pointer=new PointerEventData(es);int samples=0,violations=0;
            var canvas=panel.GetComponent<Canvas>();var cam=canvas&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
            for(int y=0;y<5;y++)for(int x=0;x<7;x++)
            {
                var point=new Vector2(Screen.width*(x+.5f)/7f,Screen.height*(y+.5f)/5f);
                pointer.Reset();pointer.position=point;hits.Clear();es.RaycastAll(pointer,hits);
                bool inShelf=panel.IsRaycastLocationValid(point,cam);int shelfHits=0,otherUI=0;
                sb.AppendLine($"POINT {point} allowedShelfRegion={inShelf} cameraHUD={(rig&&rig.IsPointerOverViewControls(point))} totalHits={hits.Count}");
                foreach(var hit in hits)
                {
                    if(!hit.gameObject)continue;
                    bool own=hit.gameObject.transform.IsChildOf(panel.transform);
                    if(own)shelfHits++;else if(hit.module is GraphicRaycaster)otherUI++;
                    sb.AppendLine("  "+(own?"SHELF ":"OTHER ")+hit.module.GetType().Name+" "+PathOf(hit.gameObject.transform));
                }
                if(!inShelf&&shelfHits>0)violations++;
                sb.AppendLine($"  shelfHits={shelfHits} otherUI={otherUI}");samples++;
            }
            sb.AppendLine($"SUMMARY samples={samples} shelfHitsOutsideAllowedRegion={violations}");
            var dir=Path.Combine("Reports","SparkDigitalShelfV81");Directory.CreateDirectory(dir);
            var file=Path.Combine(dir,"InputOwnership_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff")+".txt");File.WriteAllText(file,sb.ToString());
            Debug.Log("[DigitalShelfV8.1] Input capture: "+file+"; shelf hits outside allowed area="+violations,panel);
        }
    }
}
