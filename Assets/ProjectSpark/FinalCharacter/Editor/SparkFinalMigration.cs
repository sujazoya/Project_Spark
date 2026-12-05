using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ProjectSpark.SparkV5.Pro;

namespace ProjectSpark.FinalCharacter.Editor
{
    public static class SparkFinalMigration
    {
        const string Base="Assets/ProjectSpark/FinalCharacter";
        const string Source=Base+"/Source/Spark.fbx";
        const string Existing="Assets/ProjectSpark/SparkV5/Untitled.fbx";
        const string Generated=Base+"/Generated";
        const string Pro="Assets/ProjectSpark/SparkV5/Pro/Generated/SparkV5Pro.prefab";
        const string AI="Assets/ProjectSpark/SparkV5/Pro/Generated/Spark AI.prefab";
        const string Expected="9e0153b7cedd5b7b8df6dce7caec3fc5b5698d42a6a1e76e5da37b5ca263d0cc";
        static string backup;
        internal static readonly List<string> report=new List<string>();
        static string Hash(string p){using(var sha=SHA256.Create())using(var f=File.OpenRead(p))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant();}
        static GameObject Model(){string p=File.Exists(Existing)&&Hash(Existing)==Expected?Existing:Source;if(!File.Exists(p)||Hash(p)!=Expected)throw new InvalidOperationException("Final FBX hash mismatch: "+p);var o=AssetDatabase.LoadAssetAtPath<GameObject>(p);if(!o)throw new InvalidOperationException("Import final FBX first: "+p);foreach(var r in o.GetComponentsInChildren<MeshRenderer>(true)){if(r.sharedMaterials.Length==0||r.sharedMaterials.Any(m=>!m))throw new InvalidOperationException("Missing imported material: "+r.name);}return o;}
        static Transform Find(Transform root,string name){return root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==name);}
        static Transform Need(Transform root,string name){var t=Find(root,name);if(!t)throw new InvalidOperationException("Missing mapping: "+name);return t;}
        static Renderer Render(Transform t){var r=t.GetComponent<Renderer>();if(!r)throw new InvalidOperationException("No renderer on "+t.name);return r;}
        static Transform Node(string name,Transform parent,Vector3 p,Quaternion q){var t=new GameObject(name).transform;t.SetParent(parent,false);t.SetPositionAndRotation(p,q);return t;}
        internal static void Begin(string mode){report.Clear();backup="Reports/Spark_Final_Character/Backups/"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");Directory.CreateDirectory(backup);report.Add(mode+" "+DateTime.UtcNow.ToString("O"));}
        internal static void Backup(string path){string dst=Path.Combine(backup,path);if(File.Exists(dst))return;Directory.CreateDirectory(Path.GetDirectoryName(dst));File.Copy(path,dst);if(File.Exists(path+".meta"))File.Copy(path+".meta",dst+".meta");File.AppendAllText(Path.Combine(backup,"manifest.txt"),path+Environment.NewLine);}
        internal static void End(){Directory.CreateDirectory("Reports/Spark_Final_Character");report.Add("Backup: "+backup);File.WriteAllLines("Reports/Spark_Final_Character/Latest.txt",report);File.WriteAllLines(Path.Combine(backup,"report.txt"),report);Debug.Log(string.Join("\n",report));}
        [MenuItem("Project Spark/Final Character/01 Audit only")]
        public static void Audit(){Begin("AUDIT — no Unity assets changed");try{var m=Model();report.Add("FBX: "+AssetDatabase.GetAssetPath(m));foreach(var r in m.GetComponentsInChildren<MeshRenderer>(true))report.Add("Mesh: "+r.name+" | "+string.Join(",",r.sharedMaterials.Select(x=>x?x.name:"MISSING")));foreach(var p in Candidates())report.Add("Candidate: "+p);}finally{End();}}
        internal static IEnumerable<string> Candidates(){string guid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(FindCharacterAsset())));if(string.IsNullOrEmpty(guid))throw new InvalidOperationException("Cannot identify character script GUID");foreach(var path in AssetDatabase.GetAllAssetPaths()){if(path.StartsWith(Base+"/",StringComparison.Ordinal)||!path.StartsWith("Assets/",StringComparison.Ordinal)||!(path.EndsWith(".prefab")||path.EndsWith(".unity")))continue;if(path==Pro||path==AI){yield return path;continue;}if(!File.Exists(path))continue;string data=File.ReadAllText(path);if(AssetDatabase.GetDependencies(path,false).Contains(Pro)||AssetDatabase.GetDependencies(path,false).Contains(AI)||data.Contains(guid)||data.Contains("Spark_V4_ReferenceShell")||data.Contains("V4_Right_ArmSkin")||data.Contains("V4_Left_ArmSkin"))yield return path;}}
        static SparkProCharacter FindCharacterAsset(){var p=AssetDatabase.LoadAssetAtPath<GameObject>(Pro);var c=p?p.GetComponentInChildren<SparkProCharacter>(true):null;if(!c)throw new InvalidOperationException("Canonical SparkV5Pro prefab missing or incompatible: "+Pro);return c;}
        [MenuItem("Project Spark/Final Character/02 Auto replace canonical and direct prefabs")]
        public static void ApplyAuto(){SparkFinalReleaseGate.Require();if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first");if(!Application.isBatchMode&&!EditorUtility.DisplayDialog("Spark final migration","Replace canonical and candidate prefabs? Run the pilot first. Existing files will be backed up.","Replace","Cancel"))return;Begin("APPLY PREFABS");try{Model();FindCharacterAsset();string[] paths=Candidates().Where(p=>p.EndsWith(".prefab")).Distinct().ToArray();ApplyPrefab(Pro);if(File.Exists(AI))ApplyPrefab(AI);foreach(var p in paths)if(p!=Pro&&p!=AI)ApplyPrefab(p);foreach(var s in Candidates().Where(p=>p.EndsWith(".unity")))report.Add("Scene audit candidate (not edited): "+s);AssetDatabase.SaveAssets();}catch(Exception e){report.Add("STOPPED: "+e);throw;}finally{End();}}
        internal static void ApplyPrefab(string path){GameObject root=PrefabUtility.LoadPrefabContents(path);try{bool changed=ApplyRoot(root);if(changed){Backup(path);PrefabUtility.SaveAsPrefabAsset(root,path,out bool ok);if(!ok)throw new InvalidOperationException("Save failed: "+path);report.Add("Migrated: "+path);}else report.Add("No changes: "+path);}finally{PrefabUtility.UnloadPrefabContents(root);}}
        internal static bool ApplyRoot(GameObject root)
        {
            bool changed=false;var chars=root.GetComponentsInChildren<SparkProCharacter>(true);foreach(var c in chars){var existingRig=c.GetComponent<SparkFinalRig>();if(existingRig){changed|=EnsureR3(c.gameObject);if(existingRig.nativeArms&&existingRig.obstructionLayers.value==0){var mask=new SerializedObject(existingRig.nativeArms).FindProperty("obstructionLayers");if(mask!=null&&mask.intValue!=0){existingRig.obstructionLayers=mask.intValue;EditorUtility.SetDirty(existingRig);changed=true;}}continue;}Build(c);EnsureR3(c.gameObject);changed=true;}
            // Hide only named old visual overlays; never disable gameplay components or whole roots.
            if(chars.Length>0){bool found=false;foreach(var r in root.GetComponentsInChildren<Renderer>(true)){for(var t=r.transform;t&&t!=root.transform;t=t.parent){if(SparkFinalLegacyVisualGuard.IsOld(t.name)){found=true;if(r.enabled){r.enabled=false;changed=true;}break;}}}if(found&&!root.GetComponent<SparkFinalLegacyVisualGuard>()){root.AddComponent<SparkFinalLegacyVisualGuard>();changed=true;}}
            return changed;
        }
        [MenuItem("Project Spark/Final Character/03 Replace selected scene character (Undo)")]
        public static void Selected(){SparkFinalReleaseGate.Require();if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode");var root=Selection.activeGameObject;if(!root||EditorUtility.IsPersistent(root))throw new InvalidOperationException("Select scene Spark AI root");Begin("SELECTED SCENE ROOT");try{Undo.RegisterFullObjectHierarchyUndo(root,"Spark final migration");if(!string.IsNullOrEmpty(root.scene.path))Backup(root.scene.path);if(ApplyRoot(root)){EditorSceneManager.MarkSceneDirty(root.scene);report.Add("Changed scene in memory; inspect and save manually.");}}finally{End();}}
        [MenuItem("Project Spark/Final Character/04 Audit open scene")]
        public static void AuditOpen(){foreach(var root in SceneManager.GetActiveScene().GetRootGameObjects())foreach(var c in root.GetComponentsInChildren<SparkProCharacter>(true))Debug.Log($"[Spark Final] {c.name} migrated={c.GetComponent<SparkFinalRig>()!=null}",c);}
        [MenuItem("Project Spark/Final Character/00 Create isolated pilot prefab")]
        public static void Pilot()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Exit Play Mode first");
            Begin("PILOT PREFAB (production prefabs unchanged)");
            GameObject root=null;
            try{Model();root=PrefabUtility.LoadPrefabContents(File.Exists(AI)?AI:Pro);ApplyRoot(root);Directory.CreateDirectory(Generated);AssetDatabase.Refresh();string p=AssetDatabase.GenerateUniqueAssetPath(Generated+"/Spark Final Pilot.prefab");PrefabUtility.SaveAsPrefabAsset(root,p,out bool ok);if(!ok)throw new IOException("Pilot save failed");report.Add("Pilot: "+p);AssetDatabase.SaveAssets();Selection.activeObject=AssetDatabase.LoadAssetAtPath<GameObject>(p);}
            catch(Exception e){report.Add("STOPPED: "+e);throw;}
            finally{if(root)PrefabUtility.UnloadPrefabContents(root);End();}
        }
        static bool EnsureR3(GameObject go){bool changed=false;if(!go.GetComponent<SparkFinalNativeGate>()){go.AddComponent<SparkFinalNativeGate>();changed=true;}if(!go.GetComponent<SparkFinalFaceSignals>()){go.AddComponent<SparkFinalFaceSignals>();changed=true;}return changed;}
        static void Build(SparkProCharacter c)
        {
            var so=new SerializedObject(c);var roots=so.FindProperty("modelRoots");if(roots==null||roots.arraySize<1)throw new InvalidOperationException("Missing legacy modelRoots");var legacy=roots.GetArrayElementAtIndex(0).objectReferenceValue as Transform;if(!legacy)throw new InvalidOperationException("Legacy primary rig missing");
            var head=Need(legacy,"Head");var mouth=Need(legacy,"MouthPivot");var oldL=Need(legacy,"Shoulder_L");var oldR=Need(legacy,"Shoulder_R");
            var oldRender=new List<Renderer>();for(int i=0;i<roots.arraySize;i++){var t=roots.GetArrayElementAtIndex(i).objectReferenceValue as Transform;if(t)oldRender.AddRange(t.GetComponentsInChildren<Renderer>(true));}
            var root=Node("Spark_Final_Visual",c.transform,c.transform.position,c.transform.rotation);SparkFinalRig rig=null;
            try{
                var model=UnityEngine.Object.Instantiate(Model(),root,false);model.name="Original_Spark_FBX";var body=model.transform;var shell=Render(Need(body,"Circle"));var emblem=Render(Need(body,"Plane"));
                var front=Vector3.ProjectOnPlane(emblem.bounds.center-shell.bounds.center,root.up).normalized;var targetFront=Vector3.ProjectOnPlane(mouth.position-head.position,root.up).normalized;if(front.sqrMagnitude<.9f||targetFront.sqrMagnitude<.9f)throw new InvalidOperationException("Cannot infer face orientation");
                body.rotation=Quaternion.FromToRotation(front,targetFront)*body.rotation;
                // One initial uniform fit to legacy shoulder spacing. No runtime scaling.
                var srcL=Render(Need(body,"Arm.L"));var srcR=Render(Need(body,"Arm.R"));float srcSpan=Vector3.Distance(srcL.bounds.center,srcR.bounds.center);float dstSpan=Vector3.Distance(oldL.position,oldR.position);if(srcSpan<.001f||dstSpan<.001f)throw new InvalidOperationException("Invalid shoulder width");body.localScale*=dstSpan/srcSpan;
                body.position+=head.position-shell.bounds.center;
                rig=c.gameObject.AddComponent<SparkFinalRig>();rig.character=c;rig.nativeArms=c.GetComponent<SparkTelescopicArms>();rig.visualRoot=root;rig.body=body;rig.headDriver=head;rig.bodyOffset=Quaternion.Inverse(head.rotation)*body.rotation;rig.bodyPositionOffset=head.InverseTransformPoint(body.position);rig.legacyRenderers=oldRender.ToArray();
                rig.left=BuildArm(rig,legacy,"L");rig.right=BuildArm(rig,legacy,"R");
                if(rig.nativeArms){var nativeSettings=new SerializedObject(rig.nativeArms);var mask=nativeSettings.FindProperty("obstructionLayers");if(mask!=null)rig.obstructionLayers=mask.intValue;}
                if(rig.obstructionLayers.value==0)report.Add("WARNING: no obstruction layers mapped; configure in inspector before production certification.");
                CreateFace(rig,shell,targetFront);
                if(!SparkFinalValidation.Check(rig,false))throw new InvalidOperationException("Structural rig validation failed");
                rig.enforceLegacySuppression=false;rig.Evaluate(.05f);rig.enforceLegacySuppression=true;
                // Commit old visual suppression only after the complete rig has mapped successfully.
                foreach(var r in oldRender){if(r){r.enabled=false;r.forceRenderingOff=true;}}
                foreach(var group in c.GetComponents<LODGroup>())group.enabled=false;
                if(rig.nativeArms){var ar=new SerializedObject(rig.nativeArms);foreach(string field in new[]{"showMechanicalStages","showJointBridges","showTelescopicSleeves","stretchOriginalArmMeshes"}){var p=ar.FindProperty(field);if(p!=null)p.boolValue=false;}ar.ApplyModifiedPropertiesWithoutUndo();}
                EditorUtility.SetDirty(rig);report.Add("Mapped "+c.name+" original hands; L/R joints="+rig.left.joints.Length+"/"+rig.right.joints.Length+". Contact calibration and Play Mode QA required.");
            }catch{if(rig){if(rig.face)UnityEngine.Object.DestroyImmediate(rig.face);UnityEngine.Object.DestroyImmediate(rig);}UnityEngine.Object.DestroyImmediate(root.gameObject);throw;}
        }
        static SparkFinalRig.Arm BuildArm(SparkFinalRig rig,Transform legacy,string side)
        {
            var original=Need(rig.body,"Arm."+side);var h=Need(rig.body,"Hand."+side);var baseR=Render(original);var children=original.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.transform!=original&&r.GetComponent<MeshFilter>()&&r.GetComponent<MeshFilter>().sharedMesh&&r.GetComponent<MeshFilter>().sharedMesh.vertexCount>0).OrderBy(r=>Vector3.Distance(r.bounds.center,baseR.bounds.center)).ToArray();if(children.Length<3)throw new InvalidOperationException("Not enough arm link meshes "+side);
            var sample=children[0];Vector3 direction=(children[1].bounds.center-sample.bounds.center).normalized;float pitch=Vector3.Distance(children[1].bounds.center,sample.bounds.center);if(pitch<.001f)throw new InvalidOperationException("Invalid link pitch "+side);
            var shoulder=Node("FinalShoulder_"+side,rig.body,baseR.bounds.center-direction*pitch*.5f,rig.visualRoot.rotation);
            var wrist=Need(legacy,"Wrist_"+side);var elbow=Need(legacy,"Elbow_"+side);var hand=Node("FinalHand_"+side,rig.visualRoot,h.position,h.rotation);h.SetParent(hand,true);
            var a=new SparkFinalRig.Arm{side=side,shoulder=shoulder,elbowDriver=elbow,wristDriver=wrist,hand=hand,pitch=pitch/Mathf.Abs(rig.visualRoot.lossyScale.x),links=new Transform[64],linkRestScales=new Vector3[64]};
            // Each pool item is a clone of one authored rigid link only. No hands, mesh edits or material instances.
            Vector3 up=Vector3.ProjectOnPlane(rig.visualRoot.up,direction).normalized;if(up.sqrMagnitude<.01f)up=Vector3.ProjectOnPlane(rig.visualRoot.forward,direction).normalized;
            for(int i=0;i<a.links.Length;i++){var pivot=Node("Link_"+side+"_"+i.ToString("00"),rig.visualRoot,sample.bounds.center,Quaternion.LookRotation(direction,up));var copy=UnityEngine.Object.Instantiate(sample.gameObject,sample.transform.parent,false);copy.name="Authored_Link";for(int j=copy.transform.childCount-1;j>=0;j--)UnityEngine.Object.DestroyImmediate(copy.transform.GetChild(j).gameObject);copy.transform.SetParent(pivot,true);a.links[i]=pivot;a.linkRestScales[i]=copy.transform.localScale;pivot.gameObject.SetActive(false);}
            foreach(var rr in original.GetComponentsInChildren<Renderer>(true))rr.enabled=false;
            var palm=Need(h,"palm_low."+(side=="L"?"001":"002"));string[] numbers=side=="L"?new[]{"001","005","006","002"}:new[]{"003","007","008","004"};
            var joints=new List<SparkFinalRig.Joint>();var tipList=new List<Transform>();
            for(int i=0;i<4;i++){
                string n=numbers[i];var j1=Need(h,"Finger_brace_03_low."+n);var j2=Need(h,"Finger_brace_04_low."+n);var j3=Need(h,"Finger_brace_05_low."+n);
                int legacyFinger=side=="L"?3-i:i;var driver=Need(legacy,"Finger"+legacyFinger+"_"+side);var distal=Need(legacy,"FingerTip"+legacyFinger+"_"+side);
                // Curl toward the palm center; axis is derived from the actual joint geometry and can be manually corrected.
                joints.Add(Joint(j1,driver,j2.position,palm.position,i+1,1f,70));joints.Add(Joint(j2,distal,j3.position,palm.position,i+1,.7f,75));var tip=Tip("ActualTip_"+i,j3);joints.Add(Joint(j3,distal,tip.position,palm.position,i+1,.45f,55));tipList.Add(tip);
            }
            var thumb=Need(h,"Finger_brace_00_low."+(side=="L"?"001":"003"));var thumbTip=Need(h,"Finger_case_01_low."+(side=="L"?"002":"001"));var td=Need(legacy,"Thumb_"+side);
            var thumbMid=Need(h,"Finger_servo_01_low."+(side=="L"?"004":"003"));var thumbDistal=Need(h,"Finger_servo_01_low."+(side=="L"?"001":"002"));
            joints.Add(Joint(thumb,td,thumbMid.position,palm.position,0,.75f,45));joints.Add(Joint(thumbMid,td,thumbDistal.position,palm.position,0,.5f,55));joints.Add(Joint(thumbDistal,td,thumbTip.position,palm.position,0,.35f,40));a.thumbTip=Tip("ActualThumbTip",thumbTip);a.indexTip=tipList[0];a.fingerTips=tipList.ToArray();a.joints=joints.ToArray();
            a.legacyGrip=Find(wrist,"SparkGrip_"+side);a.legacyIndex=Find(wrist,"FingerTip0_"+side);a.legacyThumb=Find(wrist,"ThumbTip_"+side)??td;
            hand.position=wrist.position;
            if(!SparkFinalRig.CalibratePalm(a))throw new InvalidOperationException("Missing thumb/index palm frame "+side);
            hand.rotation=wrist.rotation*a.wristOffset;
            a.restWristLocal=rig.visualRoot.InverseTransformPoint(hand.position);a.manualPosition=a.restWristLocal;a.manualEuler=(Quaternion.Inverse(rig.visualRoot.rotation)*hand.rotation).eulerAngles;
            return a;
        }
        static Transform Tip(string name,Transform t){var bounds=Render(t).bounds;Vector3 direction=(bounds.center-t.position).normalized;float length=Vector3.Dot(bounds.extents,new Vector3(Mathf.Abs(direction.x),Mathf.Abs(direction.y),Mathf.Abs(direction.z)));return Node(name,t,bounds.center+direction*length*.65f,t.rotation);}
        static SparkFinalRig.Joint Joint(Transform j,Transform driver,Vector3 next,Vector3 palm,int finger,float gain,float limit){Vector3 axis=Vector3.Cross(next-j.position,palm-j.position).normalized;if(axis.sqrMagnitude<.01f)axis=j.right;return new SparkFinalRig.Joint{visual=j,driver=driver,rest=j.localRotation,driverRest=driver.localRotation,axis=j.InverseTransformDirection(axis).normalized,limit=limit,finger=finger,driverGain=gain};}
        static void CreateFace(SparkFinalRig rig,Renderer shell,Vector3 front)
        {
            Directory.CreateDirectory(Generated);AssetDatabase.Refresh();var shader=AssetDatabase.LoadAssetAtPath<Shader>(Base+"/Shaders/SparkFinalFace.shader");if(!shader)throw new InvalidOperationException("Face shader missing");
            string matPath=Generated+"/FaceDisplay.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);if(!mat){mat=new Material(shader);AssetDatabase.CreateAsset(mat,matPath);}
            var display=Node("Digital_Face_Display",rig.body,shell.bounds.center,Quaternion.LookRotation(front,rig.visualRoot.up));
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Generated + "/FaceSurface.asset");
            if (!mesh || mesh.vertexCount != 825)
                throw new InvalidOperationException("The approved curved visor asset is required for migration.");
            display.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var r=display.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;var f=rig.gameObject.AddComponent<SparkFinalFace>();f.character=rig.character;f.display=r;rig.face=f;
        }

        internal static Mesh ProjectFaceSurface(Renderer shell, Transform display)
        {
            if (!shell.TryGetComponent(out MeshFilter source) || !source.sharedMesh)
                throw new InvalidOperationException("Original visor shell mesh is missing.");
            const int columns = 32, rows = 24;
            const float width = .645f, height = .385f, verticalCenter = .024f, clearance = .0035f;
            var vertices = new List<Vector3>((columns + 1) * (rows + 1));
            var uv = new List<Vector2>(vertices.Capacity);
            var triangles = new List<int>(columns * rows * 6);
            float diameter = shell.bounds.size.y;
            Vector3 center = shell.bounds.center;
            Vector3 front = display.forward;
            var projection = shell.gameObject.AddComponent<MeshCollider>();
            try
            {
                projection.sharedMesh = source.sharedMesh;
                Physics.SyncTransforms();
                for (int y = 0; y <= rows; y++)
                for (int x = 0; x <= columns; x++)
                {
                    float u = x / (float)columns, v = y / (float)rows;
                    Vector3 plane = center + display.right * ((u - .5f) * diameter * width) +
                        display.up * (((v - .5f) * height + verticalCenter) * diameter);
                    if (!projection.Raycast(new Ray(plane + front * diameter * 2f, -front), out var hit, diameter * 4f))
                        throw new InvalidOperationException($"Visor projection missed the original shell at {u:F2}, {v:F2}.");
                    vertices.Add(display.InverseTransformPoint(hit.point + front * diameter * clearance));
                    uv.Add(new Vector2(u, v));
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(projection); }

            for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                int i = y * (columns + 1) + x;
                int above = i + columns + 1;
                triangles.Add(i);
                triangles.Add(above);
                triangles.Add(i + 1);
                triangles.Add(i + 1);
                triangles.Add(above);
                triangles.Add(above + 1);
            }
            var mesh = new Mesh { name = "Final curved digital face" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
