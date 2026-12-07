using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using ProjectSpark.FinalCharacter;

namespace ProjectSpark.FinalCharacter.Editor
{
    public static class SparkAdaptiveV6Probe
    {
        [InitializeOnLoadMethod]
        private static void SetupLocalProbeQueue() => EditorApplication.update += RunLocalProbe;

        private static void RunLocalProbe()
        {
            const string request = "Logs/SparkWorkbench/mechanical-v6-solver-probe.request";
            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(request)) return;
            string[] rates = File.ReadAllLines(request);
            File.Delete(request);
            foreach (string rate in rates)
            {
                if (int.TryParse(rate, out int fps) && fps is 30 or 60 or 120) Run(fps);
            }
        }

        [MenuItem("Project Spark/Final Character/Verification/V6 Comparison/30 FPS")]
        public static void Run30()=>Run(30);
        [MenuItem("Project Spark/Final Character/Verification/V6 Comparison/60 FPS")]
        public static void Run60()=>Run(60);
        [MenuItem("Project Spark/Final Character/Verification/V6 Comparison/120 FPS")]
        public static void Run120()=>Run(120);
        static void Run(int fps)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Run in Edit Mode.");
            string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../Reports/Spark_Auto_QA/Ultimate_Certification/MechanicalMotionV6/Probe_"+DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")));
            Directory.CreateDirectory(folder);
            try
            {
            using(var csv=new StreamWriter(Path.Combine(folder,"Frames.csv")))
            using(var summary=new StreamWriter(Path.Combine(folder,"Summary.txt")))
            {
                csv.WriteLine("Variant,Scenario,FPS,Frame,Accepted,PlanState,Attempts,ElapsedMs,Count,FeedM,GoalErrorM,StepErrorM,ReachM,ContinuingSwingDeg,LengthErrorM,RejectMutatedState");
                summary.WriteLine("Actual C# comparison; synthetic routes, no world colliders, not a native gameplay pass.");
                foreach(string scenario in new[]{"straight","curved","translated","reversal"})
                        foreach(bool adaptive in new[]{false,true})
                            summary.WriteLine(Probe(fps,scenario,adaptive,csv));
            }
            }
            catch(OperationCanceledException)
            {
                File.AppendAllText(Path.Combine(folder,"Summary.txt"),"\nCANCELLED. Partial evidence only; no pass.\n");
            }
            finally { EditorUtility.ClearProgressBar(); }
            Debug.Log("[Spark V6] Probe outputs: "+folder);
        }
        static Vector3 Target(string scenario,float t,float pitch)
        {
            float arc=Mathf.Sin(Mathf.PI*t);float amount=arc*arc;
            if(scenario=="reversal")amount=Mathf.Pow(Mathf.Sin(2f*Mathf.PI*t),2f);
            Vector3 direction=scenario=="straight"?Vector3.right:new Vector3(1f,-.18f+.04f*Mathf.Sin(t*2f*Mathf.PI),.10f*Mathf.Sin(t*2f*Mathf.PI)).normalized;
            return direction*Mathf.Lerp(pitch*1.78f,2.85f,amount);
        }
        static string Probe(int fps,string scenario,bool adaptive,StreamWriter csv)
        {
            const float pitch=.13454516f,bend=85f;float dt=1f/fps;
            var w=new SparkFinalChainSolver.Workspace(64);Vector3 exit=Vector3.right;
            Vector3 initial=Target(scenario,0,pitch);
            var seed=w.Solve(Vector3.zero,initial,Vector3.down,Vector3.up,pitch,2,bend,16,(LayerMask)0,.20f,null,null,exit,false,Vector3.zero,true);
            string label=adaptive?"V6":"V51";
            if(seed.blocked)return label+" "+scenario+" "+fps+" FPS: seed blocked; no pass.";
            var prior=new Vector3[65];int rejected=0,spikes=0,mutations=0,run=0,longest=0;
            float peak=0,reach=0,maxGap=0,maxLen=0;int frames=24*fps;
            var times=new double[frames];
            for(int f=1;f<=frames;f++)
            {
                if(f%60==0 && EditorUtility.DisplayCancelableProgressBar("Spark V6 solver probe",label+" "+scenario+" "+fps+" FPS",f/(float)frames))
                    throw new OperationCanceledException();
                // Includes a 4 second settle period; not allowed to pass by holding still.
                float t=Mathf.Clamp01(f/(20f*fps));
                Vector3 start=scenario=="translated"?Vector3.up*(.05f*Mathf.Sin(2f*Mathf.PI*t)):Vector3.zero;
                Vector3 goal=start+Target(scenario,t,pitch);
                Vector3 oldEnd=w.Best[w.Count]+start-w.Best[0];
                Vector3 step=Vector3.MoveTowards(oldEnd,goal,Mathf.Min(1.4f*dt,pitch*.24f));
                int old=w.Count;float feed=w.FeedLength,exposure=w.FirstExposedLength;
                Array.Copy(w.Best,prior,old+1);
                float cap=Mathf.Clamp(600f*dt,2f,30f);
                var watch=System.Diagnostics.Stopwatch.StartNew();
                SparkFinalChainSolver.Result result;
                bool ok=adaptive?w.TryAdvancePredictive(start,step,goal,Vector3.down,Vector3.up,pitch,bend,16,(LayerMask)0,.20f,null,null,exit,Vector3.zero,cap,dt,out result):
                    w.TryAdvanceInspection(start,step,Vector3.down,Vector3.up,pitch,bend,16,(LayerMask)0,.20f,null,null,exit,Vector3.zero,cap,dt,out result);
                watch.Stop();times[f-1]=watch.Elapsed.TotalMilliseconds;
                bool mutated=false;
                if(!ok)
                {
                    rejected++;run++;longest=Mathf.Max(longest,run);
                    mutated=old!=w.Count || feed!=w.FeedLength || exposure!=w.FirstExposedLength;
                    for(int i=0;i<=old && !mutated;i++)mutated=w.Best[i]!=prior[i];
                    if(mutated)mutations++;
                }
                else run=0;
                float swing=0,len=0;
                for(int i=0;i<w.Count;i++)
                {
                    int j=w.Count-1-i,k=old-1-i;
                    Vector3 d=w.Best[j+1]-w.Best[j];
                    len=Mathf.Max(len,Mathf.Abs(d.magnitude-(j==0?w.FirstExposedLength:pitch)));
                    if(k>=0)swing=Mathf.Max(swing,Vector3.Angle(prior[k+1]-prior[k],d));
                }
                float gap=Vector3.Distance(goal,w.Best[w.Count]);float actual=Vector3.Distance(start,w.Best[w.Count]);
                reach=Mathf.Max(reach,actual);peak=Mathf.Max(peak,swing);maxGap=Mathf.Max(maxGap,gap);maxLen=Mathf.Max(maxLen,len);if(swing>45f)spikes++;
                csv.WriteLine(FormattableString.Invariant($"{label},{scenario},{fps},{f},{ok},{(adaptive?w.PredictiveState:0)},{(adaptive?w.PredictiveAttempts:0)},{times[f-1]:F4},{w.Count},{w.FeedLength:F7},{gap:F7},{Vector3.Distance(step,w.Best[w.Count]):F7},{actual:F7},{swing:F3},{len:F7},{mutated}"));
            }
            Array.Sort(times);double p95=times[Math.Min(times.Length-1,(int)(.95*times.Length))];
            float restGap=Vector3.Distance(initial,w.Best[w.Count]);
            return FormattableString.Invariant($"{label} {scenario} {fps} FPS: rejected={rejected}/{frames}, longest reject streak={longest}, rejected mutation={mutations}, >45 swing={spikes}, peak swing={peak:F3}, peak reach={reach:F4} m, max tracking gap={maxGap:F4} m, rest gap={restGap:F4} m, rest count={w.Count}, length error={maxLen:F7} m, solver p95={p95:F3} ms. Review reach, recovery and cost separately.");
        }
    }
}
