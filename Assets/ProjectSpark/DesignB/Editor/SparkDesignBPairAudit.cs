using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ProjectSpark.DesignB.Editor
{
    public static class SparkDesignBPairAudit
    {
        [MenuItem("Project Spark/Design B/06 - Audit Selected Rig Pair (Read Only)")]
        public static void Audit()
        {
            Transform root=Selection.activeTransform;
            if(!root){Debug.LogWarning("Select the actual character root containing both Design B followers.");return;}
            var arms=root.GetComponentsInChildren<SparkDesignBBellows>(true);
            var output=new StringBuilder("Design B pair audit (read only)\n");
            bool ok=arms.Length==2;
            var pivots=new HashSet<Transform>();var renderers=new HashSet<Renderer>();
            foreach(var a in arms)
            {
                bool binding=a.ValidateBinding(out string reason);ok &= binding;
                output.AppendLine(a.name+": "+reason);
                foreach(var pivot in new[]{a.shoulder,a.elbow,a.wrist})
                {
                    if(!pivot||!pivot.IsChildOf(root)&&pivot!=root||!pivots.Add(pivot)){ok=false;output.AppendLine("Missing, outside root or duplicated pivot");continue;}
                    output.AppendLine(pivot.name+" scale="+pivot.localScale+" active="+pivot.gameObject.activeInHierarchy);
                }
                if(a.replaceLegacyVisuals&&a.legacyArmOnlyRenderers!=null)foreach(var renderer in a.legacyArmOnlyRenderers)
                    if(!renderer||!renderers.Add(renderer)){ok=false;output.AppendLine("Invalid/shared legacy renderer");}
                if(a.CapturePose(out var pose,out reason))output.AppendLine("Centerline="+pose.Length.ToString("F4")+"; sampled radius="+pose.BendRadius.ToString("G5"));
                if(Application.isPlaying)
                {
                    ok &= a.IsValid;
                    output.AppendLine("Runtime="+a.Status+" | maximum meridian deviation="+(a.MeasuredMeridianDeviation<0f?"disabled":(a.MeasuredMeridianDeviation*100).ToString("F2")+"%"));
                    if (a.IsValid && a.UsesSolvedChain)
                    {
                        output.AppendLine($"V5 end-ring center errors. Shoulder {a.ShoulderSeamError:G5} m, wrist {a.WristSeamError:G5} m.");
                        ok &= a.ShoulderSeamError < .0001f && a.WristSeamError < .0001f;
                    }
                    else if(a.IsValid && a.GeneratedMesh && a.ActiveRadialSegments>=8)
                    {
                        var v=new List<Vector3>();a.GeneratedMesh.GetVertices(v);int radial=a.ActiveRadialSegments,stride=radial+1;
                        var filter=a.GetComponentInChildren<MeshFilter>(); // do not assume this is generated; find actual mesh below
                        foreach(var candidate in a.GetComponentsInChildren<MeshFilter>(true))if(candidate.sharedMesh==a.GeneratedMesh){filter=candidate;break;}
                        if(filter&&filter.sharedMesh==a.GeneratedMesh&&v.Count>=stride*2)
                        {
                            Vector3 start=Vector3.zero,end=Vector3.zero;
                            for(int j=0;j<radial;j++){start+=v[j];end+=v[v.Count-stride+j];}
                            float first=Vector3.Distance(filter.transform.TransformPoint(start/radial),a.shoulder.TransformPoint(a.shoulderOffset));
                            float last=Vector3.Distance(filter.transform.TransformPoint(end/radial),a.wrist.TransformPoint(a.wristOffset));
                            output.AppendLine("End-ring center errors: shoulder="+first.ToString("G5")+", wrist="+last.ToString("G5")+" world units (not physical cuff gap)");
                            ok &= first<.0001f&&last<.0001f;
                        }else{ok=false;output.AppendLine("Generated mesh not found");}
                    }
                }
            }
            output.AppendLine("Followers="+arms.Length+" unique pivots="+pivots.Count+"; "+(ok&&pivots.Count==6?"structural checks PASS":"structural checks require attention"));
            output.AppendLine("Native ownership, LOD switching, visible cuff gaps, scale history and collision require separate gameplay verification.");
            if(ok&&pivots.Count==6)Debug.Log(output.ToString(),root);else Debug.LogWarning(output.ToString(),root);
        }
    }
}
