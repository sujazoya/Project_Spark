using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.Electrical;
using ProjectSpark.Circuit;
using ProjectSpark.Measurement;
using ProjectSpark.AI;
using ProjectSpark.AI.Tutorial;

namespace ProjectSpark.SparkV5.Pro
{
    // V15: bounded read-only parallel visual inspection; no physical drone navigation.
    public sealed partial class SparkSuperAbilityDirector
    {
        const string OverlordPrefix = "overlord ";
        readonly List<Transform> overlordRoster = new List<Transform>(6);
        readonly List<string> overlordEvidence = new List<string>(6);
        LevelGamePlayManager overlordManager;
        Transform overlordLayout;
        int overlordTopology;
        bool overlordRecall;
        string overlordLast = "No OVERLORD survey in this context.";
        int OverlordLimit => Application.isMobilePlatform ? 3 : 6;
        bool OverlordActive => effect != null && (activeMode == "overlord run" || activeMode == "overlord auto");
        static bool OverlordCommand(string c) => c != null && c.StartsWith(OverlordPrefix, StringComparison.Ordinal);
        bool OverlordSafe => Allowed && isActiveAndEnabled && !MotionBusy && MotionBodySafe &&
            !(arms && arms.IsActive) && !(flight && (flight.IsMoving || flight.IsFlying));
        bool OverlordScope(LevelGamePlayManager m, Transform layout) => overlordManager == m && overlordLayout == layout && m && m.CircuitSystem && m.CircuitSystem.TopologyVersion == overlordTopology;
        bool OverlordContext(LevelGamePlayManager m, Transform layout, int topology) => OverlordSafe &&
            ObservationContext(out var current, out var root) && current == m && root == layout && m.CircuitSystem.TopologyVersion == topology;
        bool OverlordTarget(Transform t, Transform layout) => t && layout && t.IsChildOf(layout) && t.gameObject.activeInHierarchy;
        void OverlordSync(LevelGamePlayManager m, Transform layout)
        {
            if (OverlordScope(m,layout)) return;
            OverlordReset(); overlordManager=m; overlordLayout=layout; overlordTopology=m.CircuitSystem.TopologyVersion;
        }
        void OverlordReset()
        {
            overlordRoster.Clear(); overlordEvidence.Clear(); overlordManager=null; overlordLayout=null;
            overlordRecall=false; overlordLast="No OVERLORD survey in this context.";
        }
        internal static void OverlordObserveNativeStop(SparkProExecutive source,string q)
        {
            if(q is "stop" or "spark stop" or "emergency stop" or "spark emergency stop" or "return to idle" or "spark return to idle")
            {
                var director=source?source.GetComponent<SparkSuperAbilityDirector>():null;
                if(director && director.OverlordActive)director.CancelOwned();
            }
        }
        void OverlordCancelled()
        {
            if (!OverlordActive) return;
            overlordLast="Survey cancelled; visual probes removed. Recall not verified. Partial evidence is historical.";
            overlordRecall=false;
        }
        string OverlordBlocker(string c)
        {
            if (!executive || executive.ExamMode || !isActiveAndEnabled) return "OVERLORD restricted or inactive.";
            if (c=="overlord recall") return OverlordActive ? "" : "No active OVERLORD survey.";
            if (!ObservationContext(out var m,out var layout)) return "Load an active circuit layout.";
            if (c=="overlord status" || c=="overlord report") return "";
            if (!OverlordSafe || effect!=null || queueRunner!=null || jobs.Count>0 || ownsArm)
                return "Finish the current native/OMEGA operation first; grounded idle body required.";
            if (c=="overlord plan" || c=="overlord auto") return "";
            if (c=="overlord clear") return "";
            if (c=="overlord run") return OverlordScope(m,layout) && overlordRoster.Count>0 ? "" : "Assign selected targets first.";
            if (c=="overlord add" || c=="overlord remove")
            {
                var t=Selected(); if(!OverlordTarget(t,layout)) return "Select a supported active-level object.";
                if(c=="overlord remove") return OverlordScope(m,layout) && overlordRoster.Contains(t) ? "" : "Target is not assigned.";
                if(OverlordScope(m,layout) && overlordRoster.Contains(t)) return "Target already assigned.";
                if(OverlordScope(m,layout) && overlordRoster.Count>=OverlordLimit) return "Drone roster full.";
                return "";
            }
            return "Unknown OVERLORD command.";
        }
        // Select nearest authored selectable mesh targets; never infer electrical functionality from geometry.
        List<Transform> OverlordCandidates(Transform layout)
        {
            var result=new List<Transform>(OverlordLimit);
            var scores=new List<float>(OverlordLimit);
            foreach(var item in layout.GetComponentsInChildren<SparkSelectable>(false))
            {
                if(!item || result.Contains(item.transform)) continue;
                var t=item.transform;
                if(!OverlordTarget(t,layout) || !OverlordBounds(t,out var bounds,out _)) continue;
                float score=(bounds.center-transform.position).sqrMagnitude;
                int at=0; while(at<scores.Count && scores[at]<=score) at++;
                if(at>=OverlordLimit) continue;
                scores.Insert(at,score);result.Insert(at,t);
                if(result.Count>OverlordLimit){result.RemoveAt(OverlordLimit);scores.RemoveAt(OverlordLimit);}
            }
            return result;
        }
        bool OverlordBounds(Transform t,out Bounds bounds,out int count)
        {
            bounds=new Bounds();count=0;
            if(!t) return false;
            foreach(var r in InspectableRenderers(t))
            {
                if(!r || !r.gameObject.activeInHierarchy) continue;
                if(count++==0) bounds=r.bounds;else bounds.Encapsulate(r.bounds);
            }
            return count>0;
        }
        string OverlordNames(List<Transform> targets)
        {
            var names=new List<string>(targets.Count);
            for(int i=0;i<targets.Count;i++) names.Add("Drone "+(i+1)+" → "+(targets[i]?targets[i].name:"missing"));
            return names.Count==0?"No targets.":string.Join("\n",names);
        }
        string OverlordExecute(string c)
        {
            string reason=OverlordBlocker(c);if(reason.Length!=0)return reason;
            if(c=="overlord recall"){overlordRecall=true;return "Recall requested. Await verified return or timeout.";}
            if(!ObservationContext(out var m,out var layout))return "Active layout unavailable.";
            if(c=="overlord status" || c=="overlord report")
            {
                if(!OverlordScope(m,layout))return "No OVERLORD evidence for this layout/topology.";
                if(c=="overlord report")return overlordLast+"\n"+(overlordEvidence.Count==0?"No captured observations.":string.Join("\n\n",overlordEvidence))+"\nHistorical read-only evidence, not probe measurements.";
                return overlordLast+" | "+(OverlordActive?stage:"IDLE")+" | Assigned "+overlordRoster.Count+"/"+OverlordLimit+"\n"+OverlordNames(overlordRoster);
            }
            OverlordSync(m,layout);
            if(c=="overlord plan")return "Nearest eligible visual targets (preview, no deployment):\n"+OverlordNames(OverlordCandidates(layout));
            if(c=="overlord clear"){overlordRoster.Clear();overlordEvidence.Clear();return overlordLast="Roster and session evidence cleared.";}
            if(c=="overlord remove"){overlordRoster.Remove(Selected());return "Assignment removed.\n"+OverlordNames(overlordRoster);}
            if(c=="overlord add")
            {
                var t=Selected();if(!OverlordBounds(t,out _,out _))return "No inspectable renderers on selected target.";
                overlordRoster.Add(t);return "Assigned selected target.\n"+OverlordNames(overlordRoster);
            }
            var targets=c=="overlord auto"?OverlordCandidates(layout):new List<Transform>(overlordRoster);
            if(targets.Count==0)return "No eligible selectable geometry. Check authored selection bindings.";
            foreach(var t in targets)if(!OverlordTarget(t,layout)||!OverlordBounds(t,out _,out _))return "Roster contains a stale or uninspectable target. Clear and reassign.";
            if(!LineMaterial())return "No effect shader available; assign existing URP material.";
            StopPending();ClearVisual();overlordEvidence.Clear();overlordRecall=false;
            overlordRoster.Clear();overlordRoster.AddRange(targets);
            activeMode=c;activeTarget=targets[0];stage="OVERLORD DEPLOY";progress=0;
            overlordLast="Parallel visual survey started: "+targets.Count+" assignments. Await evidence.";
            effect=StartCoroutine(OverlordSurvey(m,layout,overlordTopology,targets));
            return status=overlordLast;
        }
        IEnumerator OverlordSurvey(LevelGamePlayManager m, Transform layout, int topology,List<Transform> targets)
        {
            yield return null;
            if(!OverlordContext(m,layout,topology)){OverlordFinish(false,"Context changed before deployment.");yield break;}
            visual=new GameObject("Spark OVERLORD visual fleet");visual.transform.SetParent(transform,false);
            int n=targets.Count, visited=0, returned=0;
            var drones=new Transform[n];var beams=new LineRenderer[n];var markers=new LineRenderer[n];
            var centers=new Vector3[n];var origins=new Vector3[n];var goals=new Vector3[n];var counts=new int[n];
            var settled=new float[n];var done=new bool[n];var docked=new bool[n];
            for(int i=0;i<n;i++)
            {
                if(!OverlordTarget(targets[i],layout)||!OverlordBounds(targets[i],out var b,out counts[i])){OverlordFinish(false,"Target lost before deployment.");yield break;}
                centers[i]=b.center;origins[i]=targets[i].position;
                goals[i]=b.center+Vector3.up*(Mathf.Max(.35f,b.extents.y)+.45f)+Vector3.right*.2f;
                drones[i]=Drone(i).transform;drones[i].position=OverlordDock(i,n);
                beams[i]=Line(2,.02f);beams[i].sharedMaterial=Sensor();beams[i].enabled=false;
                markers[i]=Line(33,.014f);markers[i].sharedMaterial=Sensor();
                float radius=Mathf.Max(.12f,Mathf.Max(b.extents.x,b.extents.z)+.05f);
                for(int j=0;j<33;j++){float a=j*Mathf.PI*2/32;markers[i].SetPosition(j,b.center+new Vector3(Mathf.Cos(a)*radius,-b.extents.y+.025f,Mathf.Sin(a)*radius));}
            }
            float until=Time.realtimeSinceStartup+18f;
            bool recall=false;bool early=false;
            while(OverlordContext(m,layout,topology))
            {
                for(int i=0;i<n;i++) if(!OverlordTarget(targets[i],layout)||(targets[i].position-origins[i]).sqrMagnitude>.0025f){OverlordFinish(false,"Target moved or disappeared. Survey stopped; recall not verified.");yield break;}
                if(!recall&&(overlordRecall||visited==n||Time.realtimeSinceStartup>=until))
                {early=visited<n;recall=true;until=Time.realtimeSinceStartup+15f;stage="OVERLORD RECALL";}
                float dt=Mathf.Min(.1f,Time.unscaledDeltaTime);
                for(int i=0;i<n;i++)
                {
                    if(recall&&docked[i])continue;
                    var destination=recall?OverlordDock(i,n):goals[i];
                    var d=drones[i];d.position=Vector3.MoveTowards(d.position,destination,4f*dt);
                    Vector3 facing=(recall?destination:centers[i])-d.position;if(facing.sqrMagnitude>.0001f)d.rotation=Quaternion.LookRotation(facing);
                    beams[i].enabled=!recall&&!done[i];markers[i].enabled=!recall;
                    if(beams[i].enabled){beams[i].SetPosition(0,d.position);beams[i].SetPosition(1,centers[i]);}
                    bool near=(destination-d.position).sqrMagnitude<=.0225f;
                    if(recall&&near){docked[i]=true;returned++;d.gameObject.SetActive(false);}
                    if(!recall&&!done[i])
                    {
                        settled[i]=near?settled[i]+dt:0;
                        if(settled[i]>=.35f)
                        {
                            done[i]=true;visited++;
                            overlordEvidence.Add("Drone "+(i+1)+" | "+targets[i].name+" | "+counts[i]+" rendered objects at deployment | visual arrival confirmed.\n"+ElectricalEvidence(targets[i]));
                        }
                    }
                }
                stage=recall?"OVERLORD RETURN "+returned+"/"+n:"OVERLORD SURVEY "+visited+"/"+n;
                progress=recall?.8f+.2f*returned/n:.8f*visited/n;
                if(recall&&(returned==n||Time.realtimeSinceStartup>=until))
                {OverlordFinish(!early&&visited==n&&returned==n,"Survey "+visited+"/"+n+"; visual recall "+returned+"/"+n+(early?"; early recall or survey timeout.":"."));yield break;}
                yield return null;
            }
            OverlordFinish(false,"Safety, native operation or layout/topology changed. Visual probes removed; recall not verified.");
        }
        Vector3 OverlordDock(int i,int n)
        {
            float angle=i*Mathf.PI*2/Mathf.Max(1,n);
            return transform.position+Vector3.up*.35f+new Vector3(Mathf.Cos(angle)*.45f,0,Mathf.Sin(angle)*.45f);
        }
        void OverlordFinish(bool success,string detail)
        {
            ClearVisual();effect=null;activeMode="";activeTarget=null;overlordRecall=false;
            progress=success?1:0;stage=success?"COMPLETED":"STOPPED";
            overlordLast="OVERLORD "+detail;status=overlordLast;Trace(overlordLast);
        }
    }
}
