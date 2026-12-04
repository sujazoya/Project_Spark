using System;
using UnityEditor;
using UnityEngine;
using ProjectSpark.SparkV5.Pro;

namespace ProjectSpark.FinalCharacter.Editor
{
    public sealed class SparkFinalStudio : EditorWindow
    {
        SparkFinalRig rig; bool left=true, showJoints; Vector2 scroll;
        SparkFinalRig.HandPose pose;
        [MenuItem("Project Spark/Final Character/05 Animation Studio")]
        static void Open()=>GetWindow<SparkFinalStudio>("Spark Animation Studio");
        void OnSelectionChange(){var go=Selection.activeGameObject;if(go){var r=go.GetComponentInParent<SparkFinalRig>();if(!r)r=go.GetComponentInChildren<SparkFinalRig>(true);if(r)rig=r;}Repaint();}
        void OnGUI(){
            EditorGUILayout.LabelField("SPARK / FINAL ANIMATION STUDIO",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Play Mode preview only. Native action ownership and warning state take precedence. Manual pose controls do not acquire or move gameplay objects.",MessageType.Info);
            rig=(SparkFinalRig)EditorGUILayout.ObjectField("Character",rig,typeof(SparkFinalRig),true);
            if(!rig){if(GUILayout.Button("Use selected character"))OnSelectionChange();return;}
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField(rig.Status,EditorStyles.wordWrappedLabel);
            if(!Application.isPlaying)EditorGUILayout.HelpBox("Enter Play Mode in an isolated pilot scene to preview animation. Use the normal Inspector to edit persistent mapping and calibration fields.",MessageType.Warning);
            using(new EditorGUI.DisabledScope(!Application.isPlaying)){
                left=GUILayout.Toolbar(left?0:1,new[]{"LEFT HAND","RIGHT HAND"})==0;var a=rig.GetArm(left);
                if(a!=null){
                    bool owned=rig.NativeOwnsArm(left);
                    if(owned)EditorGUILayout.HelpBox("Native AI currently owns this arm. Manual preview cannot override it.",MessageType.Warning);
                    using(new EditorGUI.DisabledScope(owned)){
                        rig.manualPreview=EditorGUILayout.Toggle("Manual preview",rig.manualPreview);a.manual=EditorGUILayout.Toggle("Control this arm",a.manual);
                        a.manualPosition=EditorGUILayout.Vector3Field("Wrist target (local)",a.manualPosition);a.manualEuler=EditorGUILayout.Vector3Field("Wrist rotation",a.manualEuler);
                        a.manualMinimumLinks=EditorGUILayout.IntSlider("Minimum active links",a.manualMinimumLinks,2,a.links!=null?Mathf.Max(2,a.links.Length):2);
                        EditorGUILayout.BeginHorizontal();if(GUILayout.Button("Rest target")){a.manualPosition=a.restWristLocal;}if(GUILayout.Button("Extend +")){a.manualPosition+=Vector3.forward*a.pitch;}if(GUILayout.Button("Retract −")){a.manualPosition=Vector3.MoveTowards(a.manualPosition,a.restWristLocal,a.pitch);}EditorGUILayout.EndHorizontal();
                        pose=(SparkFinalRig.HandPose)EditorGUILayout.EnumPopup("Hand gesture",pose);if(GUILayout.Button("Preview gesture"))rig.PreviewPose(left,pose);
                        showJoints=EditorGUILayout.Foldout(showJoints,"Independent finger joints",true);
                        if(showJoints&&a.joints!=null)foreach(var j in a.joints)if(j!=null&&j.visual)
                        {
                            j.manualCurl=EditorGUILayout.Slider(j.visual.name,j.manualCurl,0,1);
                            if(j.spreadLimit > 0f)
                                j.manualSpread=EditorGUILayout.Slider(j.finger==0 ? "Thumb opposition" : "Digit "+j.finger+" spread",j.manualSpread,-1,1);
                        }
                    }
                    EditorGUILayout.LabelField("Active links",a.activeLinks.ToString());EditorGUILayout.LabelField("Chain endpoint error",a.endpointError.ToString("F5"));EditorGUILayout.LabelField("Visual grip error",a.gripError.ToString("F5"));EditorGUILayout.LabelField("Link bend",a.bendDegrees.ToString("F1")+"°");
                    EditorGUILayout.LabelField("Grip aperture / desired",a.aperture.ToString("F4")+" / "+a.desiredAperture.ToString("F4"));
                    EditorGUILayout.LabelField("Grip aperture error",a.apertureError.ToString("F4"));
                    EditorGUILayout.LabelField("Max per-sample link turn",a.maximumJointChange.ToString("F1")+"°");
                    EditorGUILayout.LabelField("Topology changes",a.topologyChanges.ToString());
                    EditorGUILayout.LabelField("Peak relative wrist step",a.peakEndpointJump.ToString("F5"));EditorGUILayout.LabelField("Peak link turn",a.peakLinkTurn.ToString("F2"));
                    if(GUILayout.Button("Reset motion telemetry")){a.peakEndpointJump=0;a.peakLinkTurn=0;a.topologyChanges=0;}
                    var gate=rig.GetComponent<SparkFinalNativeGate>();if(gate){EditorGUILayout.LabelField("Native gate",gate.LastDecision);EditorGUILayout.LabelField("Accepted / rejected",gate.Accepted+" / "+gate.Rejected);}
                    if(a.clearanceBlocked)EditorGUILayout.HelpBox("No acceptable chain route found. Native ownership is unchanged; reject this pilot configuration.",MessageType.Error);
                    if(a.capacityExceeded)EditorGUILayout.HelpBox("Reach exceeds fixed-size link capacity.",MessageType.Error);
                    if(a.bendDegrees>rig.maximumLinkBend)EditorGUILayout.HelpBox("Bend exceeds diagnostic threshold; calibrate before deployment.",MessageType.Warning);
                }
                if(rig.face){EditorGUILayout.Space();EditorGUILayout.LabelField("Digital face",EditorStyles.boldLabel);rig.face.preview=EditorGUILayout.Toggle("Preview expression",rig.face.preview);rig.face.previewState=(SparkState)EditorGUILayout.EnumPopup("Expression",rig.face.previewState);rig.face.previewMouth=EditorGUILayout.Slider("Speech opening",rig.face.previewMouth,0,1);rig.face.previewViseme=EditorGUILayout.Toggle("Preview viseme",rig.face.previewViseme);rig.face.mouthShape=(SparkMouth)EditorGUILayout.EnumPopup("Mouth shape",rig.face.mouthShape);}
                var lab = UnityEngine.Object.FindFirstObjectByType<SparkFinalAnimationLab>();
                if (lab && lab.rig == rig)
                {
                    EditorGUILayout.LabelField("Isolated laboratory", lab.Status);
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("Showcase")) lab.Play();
                    if (GUILayout.Button(lab.Paused ? "Resume" : "Pause")) lab.SetPaused(!lab.Paused);
                    if (GUILayout.Button("Cancel")) lab.Stop();
                    EditorGUILayout.EndHorizontal();
                    if (GUILayout.Button("Run selected hand contact fixture")) lab.StartContact(left);
                }
                if(GUILayout.Button("Return to automatic")){rig.ResetManual();if(rig.face)rig.face.preview=false;}
            }
            if(GUILayout.Button("Validate selected rig"))SparkFinalValidation.Check(rig,true);
            EditorGUILayout.EndScrollView();if(Application.isPlaying)Repaint();
        }
        void OnDisable(){if(Application.isPlaying&&rig){rig.ResetManual();if(rig.face)rig.face.preview=false;}}
    }
}
