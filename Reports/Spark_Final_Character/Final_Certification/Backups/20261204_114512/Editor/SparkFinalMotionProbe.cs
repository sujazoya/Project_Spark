using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.FinalCharacter.Editor
{
    // Play-mode animation-only probe. No gameplay acquisition/placement calls.
    public static class SparkFinalMotionProbe
    {
        static SparkFinalRig rig;
        static SparkFinalRig.Arm arm;
        static Vector3 originalTarget, originalEuler;
        static bool originalPreview, originalManual;
        static float[] originalCurls;
        static int stage, initialLinks, extendedLinks, originalMinimum;
        static double start;
        static readonly List<string> results=new List<string>();
        static Vector3 shoulder, direction;
        [MenuItem("Project Spark/Final Character/08 Run isolated motion probe (Play Mode)")]
        static void Run(){
            if(!Application.isPlaying)throw new InvalidOperationException("Enter Play Mode in an isolated pilot scene first.");
            if(rig)throw new InvalidOperationException("Probe already running");
            var selected=Selection.activeGameObject;var r=selected?selected.GetComponentInParent<SparkFinalRig>():null;if(!r&&selected)r=selected.GetComponentInChildren<SparkFinalRig>(true);
            if(!r||r.right==null||!r.right.shoulder||!r.right.hand)throw new InvalidOperationException("Select pilot character.");
            if(r.NativeOwnsArm(false)||r.NativeOwnsArm(true)||r.character.WarningActive)throw new InvalidOperationException("Native action or warning active. Use an isolated idle pilot.");
            if(!EditorUtility.DisplayDialog("Animation-only probe","Move the visible right hand through a short extension, long extension, wrist rotation, grasp and retraction? Do not run on a live gameplay task.","Run probe","Cancel"))return;
            rig=r;arm=r.right;originalTarget=arm.manualPosition;originalEuler=arm.manualEuler;originalMinimum=arm.manualMinimumLinks;originalPreview=r.manualPreview;originalManual=arm.manual;
            originalCurls=new float[arm.joints.Length];for(int i=0;i<originalCurls.Length;i++)originalCurls[i]=arm.joints[i].manualCurl;
            shoulder=r.visualRoot.InverseTransformPoint(arm.shoulder.position);direction=(r.visualRoot.InverseTransformPoint(arm.hand.position)-shoulder).normalized;if(direction.sqrMagnitude<.5f)direction=Vector3.right;
            results.Clear();stage=0;initialLinks=extendedLinks=0;rig.manualPreview=true;arm.manual=true;arm.manualMinimumLinks=2;
            rig.PreviewPose(false,SparkFinalRig.HandPose.Open);Target(2.5f);EditorApplication.update+=Tick;
        }
        static void Target(float count){arm.manualPosition=shoulder+direction*(arm.pitch*count);start=EditorApplication.timeSinceStartup;}
        static void Tick(){
            if(!Application.isPlaying||!rig){Finish("ABORT: exited Play Mode or rig destroyed");return;}
            if(rig.NativeOwnsArm(false)||rig.NativeOwnsArm(true)||rig.character.WarningActive){Finish("ABORT: native action or warning");return;}
            if(EditorApplication.timeSinceStartup-start<1.8)return;
            var distance=Vector3.Distance(arm.hand.position,rig.visualRoot.TransformPoint(arm.manualPosition));
            if(distance>.01f&&EditorApplication.timeSinceStartup-start<12)return;
            bool ok=distance<=.01f&&!arm.capacityExceeded&&!arm.clearanceBlocked&&arm.endpointError<.002f;
            results.Add((ok?"PASS ":"FAIL ")+"Stage "+stage+" links="+arm.activeLinks+" wrist error="+distance.ToString("F5")+" endpoint="+arm.endpointError.ToString("F5"));
            switch(stage++){
                case 0:initialLinks=arm.activeLinks;Target(10.5f);break;
                case 1:extendedLinks=arm.activeLinks;results.Add((extendedLinks>initialLinks?"PASS":"FAIL")+" link count increased");arm.manualEuler+=new Vector3(20,45,25);rig.PreviewPose(false,SparkFinalRig.HandPose.Grasp);start=EditorApplication.timeSinceStartup;break;
                case 2:var j=arm.joints[0];float angle=Quaternion.Angle(j.visual.localRotation,j.rest);results.Add((angle>5?"PASS":"FAIL")+" sampled finger rotation="+angle.ToString("F1"));rig.PreviewPose(false,SparkFinalRig.HandPose.Open);arm.manualEuler=originalEuler;Target(2.5f);break;
                default:results.Add((arm.activeLinks<extendedLinks?"PASS":"FAIL")+" link count decreased");Finish("Animation-only probe ended; visual and gameplay review required.");break;
            }
        }
        static void Finish(string reason){
            EditorApplication.update-=Tick;results.Add(reason);
            if(rig&&arm!=null){arm.manualPosition=originalTarget;arm.manualEuler=originalEuler;arm.manualMinimumLinks=originalMinimum;arm.manual=originalManual;rig.manualPreview=originalPreview;for(int i=0;i<originalCurls.Length;i++)arm.joints[i].manualCurl=originalCurls[i];}
            Directory.CreateDirectory("Reports/Spark_Final_Character");string report=string.Join("\n",results);File.WriteAllText("Reports/Spark_Final_Character/MotionProbe.txt",report);Debug.Log(report);rig=null;arm=null;
        }
    }
}
