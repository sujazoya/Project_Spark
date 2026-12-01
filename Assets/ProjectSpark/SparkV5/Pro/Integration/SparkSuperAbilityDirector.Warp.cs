using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.SparkV5.Pro
{
    // Native extension: all physical translation stays in the existing swept Follow routine.
    public sealed partial class SparkV5FlightController
    {
        Coroutine warpHandle;
        int warpTicket, warpCompletedTicket;
        const int WarpRecoveryLimit = 2;
        int warpRecoveryAttempts;
        string warpAudit = "No native WARP execution.";
        internal string WarpAudit => warpAudit;
        internal int WarpTicket => warpTicket;
        internal bool WarpCompleted(int ticket) => ticket != 0 && warpCompletedTicket == ticket;
        internal bool WarpOwns => warpHandle != null && manualAction == warpHandle;
        internal bool WarpIdle => isActiveAndEnabled && !moving && manualAction == null && IsSafeToFly();
        internal bool WarpPreview(Vector3 point, bool alternate, out Vector3[] preview, out string reason)
        {
            preview = null;
            if (!WarpIdle) { reason="Native flight is not idle or safe."; return false; }
            if (!WarpRoutes(point,alternate,out var route,out reason)) return false;
            preview=new Vector3[route.Length+1]; preview[0]=transform.position;
            for(int i=0;i<route.Length;i++)preview[i+1]=route[i].Position;
            return true;
        }
        bool WarpRoutes(Vector3 point,bool alternate,out FlightPose[] best,out string reason)
        {
            best=null;reason="No verified upright route.";
            if (!WarpIdle || !RefreshWorkspace(true)) {reason="Idle native flight and valid tabletop required.";return false;}
            CaptureBody();
            // No banked or inverted destination. Keep the whole rig upright.
            var forward=Vector3.ProjectOnPlane(transform.forward,workspace.Up);
            if(forward.sqrMagnitude<.001f)forward=Vector3.ProjectOnPlane(workspace.LocalToWorld.MultiplyVector(Vector3.forward),workspace.Up);
            if(forward.sqrMagnitude<.001f)return false;
            var upright=Quaternion.LookRotation(forward.normalized,workspace.Up);
            if(Vector3.Angle(transform.up,workspace.Up)>10f){reason="Body not upright; use native recovery first.";return false;}
            float cost=float.PositiveInfinity;
            int count=alternate?9:1;
            for(int i=0;i<count;i++)
            {
                Vector3 dest=point;
                if(i>0)dest+=Quaternion.AngleAxis((i-1)*45f,workspace.Up)*forward.normalized*.45f;
                var goal=new FlightPose(dest,upright);
                var origin=CurrentPose;
                if(!workspace.Contains(dest))continue;
                FlightPose[] candidate;
                if(CanTravel(origin,goal,out reason))candidate=new[]{goal};
                else
                {
                    candidate=new FlightPose[CruiseWaypoints];
                    if(!TryCruiseRoute(origin,goal,candidate,out reason)&&!TryCruiseRoute(origin,goal,candidate,out reason,.45f))continue;
                }
                float travel=0;var previous=origin.Position;
                foreach(var p in candidate){travel+=Vector3.Distance(previous,p.Position);previous=p.Position;}
                // Prefer nearby alternatives only if they are actually reachable.
                travel+=Vector3.Distance(dest,point)*.5f;
                if(travel<cost){cost=travel;best=candidate;}
            }
            if(best==null){reason="No swept upright route: "+(reason??"outside workspace or obstructed");return false;}
            reason=$"Verified candidate: {best.Length} waypoints; weighted cost {cost:F2} m. Live sweeps still required.";return true;
        }
        internal bool WarpStart(Vector3 point,bool alternate,Func<bool> valid,out int ticket,out Vector3 goal,out Vector3[] path,out string reason,bool recover = false)
        {
            ticket=0;goal=default;path=null;
            if(valid==null||!valid()){reason="WARP context invalid.";return false;}
            if(!WarpRoutes(point,alternate,out var route,out reason))return false;
            if(!valid()||!BeginFlight()){reason="Native launch rejected.";return false;}
            // The native manual action slot prevents competing native wire flight.
            lastSucceeded=false;lastError=null;warpCompletedTicket=0;ticket=++warpTicket;goal=route[route.Length-1].Position;
            path=new Vector3[route.Length+1];path[0]=transform.position;for(int i=0;i<route.Length;i++)path[i+1]=route[i].Position;
            warpRecoveryAttempts=0;
            warpAudit="Native flight dispatched; recovery="+(recover?"enabled":"disabled")+"; exact destination "+goal.ToString("F3");
            warpHandle=StartCoroutine(WarpFollow(route,valid,recover));manualAction=warpHandle;
            return true;
        }
        // Recovery never changes the already dispatched destination or the worktable frame.
        // Every segment is checked using the native body probes, then swept again by Follow.
        bool WarpRecoverRoute(FlightPose goal,out FlightPose[] route,out string why)
        {
            route=null;why="No collision-checked route to the original destination.";
            if(!workspace.IsCurrent || !IsSafeToFly() || !workspace.Contains(goal.Position))return false;
            Physics.SyncTransforms();CaptureBody();
            var origin=CurrentPose;
            if(CanTravel(origin,goal,out why)){route=new[]{goal};return true;}
            var cruise=new FlightPose[CruiseWaypoints];
            if(TryCruiseRoute(origin,goal,cruise,out why) || TryCruiseRoute(origin,goal,cruise,out why,.45f))
            {route=cruise;return true;}
            var direction=Vector3.ProjectOnPlane(goal.Position-origin.Position,workspace.Up);
            if(direction.sqrMagnitude<.001f)direction=Vector3.ProjectOnPlane(origin.Rotation*Vector3.forward,workspace.Up);
            if(direction.sqrMagnitude<.001f)return false;
            var side=Vector3.Cross(workspace.Up,direction.normalized).normalized;
            float best=float.PositiveInfinity;
            for(int i=0;i<8;i++)
            {
                float lateral=(i%2==0?1f:-1f)*(i<4?.45f:.85f);
                float rise=(i%4>=2?.35f:0f);
                var offset=side*lateral+workspace.Up*rise;
                var a=new FlightPose(origin.Position+offset,origin.Rotation);
                var b=new FlightPose(goal.Position+offset,goal.Rotation);
                if(!CanTravel(origin,a,out _) || !CanTravel(a,b,out _) || !CanTravel(b,goal,out _))continue;
                float length=Vector3.Distance(origin.Position,a.Position)+Vector3.Distance(a.Position,b.Position)+Vector3.Distance(b.Position,goal.Position);
                if(length<best){best=length;route=new[]{a,b,goal};}
            }
            if(route==null)return false;
            why="Verified lateral bypass.";return true;
        }
        IEnumerator WarpFollow(FlightPose[] route,Func<bool> valid,bool recover)
        {
            yield return null;
            var goal=route[route.Length-1];
            float started=Time.realtimeSinceStartup;
            while(true)
            {
                yield return Follow(route,route.Length,valid,approachStarted:started);
                if(!recover || string.IsNullOrEmpty(lastError) || !lastError.StartsWith("Physical flight corridor blocked by ",StringComparison.Ordinal))break;
                if(warpRecoveryAttempts>=WarpRecoveryLimit || !valid() || !workspace.IsCurrent || !IsSafeToFly() || Time.realtimeSinceStartup-started>=motionTimeoutSeconds)break;
                string blocked=lastError;
                warpRecoveryAttempts++;
                // Yield a frame to refresh dynamic collider transforms and recheck authorization.
                yield return null;
                if(!valid() || !workspace.IsCurrent || !IsSafeToFly() || Time.realtimeSinceStartup-started>=motionTimeoutSeconds)break;
                if(!WarpRecoverRoute(goal,out var recovered,out var reason))
                {warpAudit+=" | Attempt "+warpRecoveryAttempts+" rejected: "+blocked+" "+reason;break;}
                warpAudit+=" | Attempt "+warpRecoveryAttempts+" replanned "+recovered.Length+" waypoints after "+blocked;
                route=recovered;lastError=null;
            }
            lastSucceeded=string.IsNullOrEmpty(lastError)&&valid()&&workspace.IsCurrent&&Vector3.Distance(transform.position,goal.Position)<=.025f&&Quaternion.Angle(transform.rotation,goal.Rotation)<=2f;
            warpAudit+=" | Recovery attempts "+warpRecoveryAttempts+"/"+WarpRecoveryLimit+"; arrival "+(lastSucceeded?"verified":"not verified")+"; position error "+Vector3.Distance(transform.position,goal.Position).ToString("F3",CultureInfo.InvariantCulture)+" m.";
            if(lastSucceeded)warpCompletedTicket=warpTicket;
            if(!lastSucceeded&&string.IsNullOrEmpty(lastError))lastError="WARP arrival not verified.";
            manualAction=null;warpHandle=null;
        }
        internal bool WarpCancel(int ticket)
        {
            if(ticket!=warpTicket||!WarpOwns)return false;
            StopMotionAndHover();warpHandle=null;lastSucceeded=false;lastError="WARP cancelled; native hover retained.";warpAudit+=" | Cancelled; arrival not asserted.";return true;
        }
    }

    public sealed partial class SparkSuperAbilityDirector
    {
        sealed class WarpPlanData
        {
            public LevelGamePlayManager Manager; public Transform Layout, Target;
            public Vector3 TargetOrigin, Destination, Start; public bool Alternate;
        }
        WarpPlanData warpPlan,warpBookmark;
        Coroutine warpWatch,warpPreviewTimer;
        GameObject warpVisual;
        int warpOwnedTicket;
        float warpHeight=.65f;
        string warpLast="No WARP route executed.";
        readonly Queue<string> warpHistory=new Queue<string>(16);
        bool WarpActive=>warpWatch!=null;
        public string WarpRibbon=>WarpActive?"WARP / FLIGHT":"WARP / IDLE";
        static bool WarpCommand(string c)=>c!=null&&c.StartsWith("warp ",StringComparison.Ordinal);
        static bool WarpKnown(string c)=>c=="warp plan"||c=="warp preview"||c=="warp selected"||c=="warp auto"||c=="warp execute"||c=="warp bookmark"||c=="warp return"||c=="warp land"||c=="warp hover"||c=="warp status"||c=="warp history"||c=="warp clear"||c=="warp cancel"||c=="warp self test"||c=="warp portal"||c=="warp height"||c.StartsWith("warp height ",StringComparison.Ordinal);
        bool WarpSafety=>Allowed&&isActiveAndEnabled&&MotionBodySafe&&arms&&arms.IsBound&&arms.HasNativeCollisionConfiguration&&arms.AreOriginalArmsResting&&!arms.IsActive&&flight&&flight.isActiveAndEnabled;
        bool WarpReady=>WarpSafety&&flight.WarpIdle&&!MotionBusy&&!ForgeWatching&&!FusionBusy&&!FieldBusy&&effect==null&&queueRunner==null&&jobs.Count==0&&!ownsArm;
        bool WarpContext(WarpPlanData p)
        {
            return p!=null&&WarpSafety&&ObservationContext(out var m,out var root)&&m==p.Manager&&root==p.Layout&&
                (ReferenceEquals(p.Target,null)||(p.Target&&p.Target.gameObject.activeInHierarchy&&p.Target.IsChildOf(root)&&Selected()==p.Target&&(p.Target.position-p.TargetOrigin).sqrMagnitude<=.000225f));
        }
        string WarpBlocker(string c)
        {
            if(!WarpKnown(c))return "Unknown WARP command.";
            if(c=="warp cancel"||c=="warp hover")return "";
            if(!executive||executive.ExamMode||!isActiveAndEnabled)return "WARP unavailable during examination or inactive AI.";
            if(c=="warp status"||c=="warp history"||c=="warp self test")return "";
            if(WarpActive)return "WARP owns a flight; cancel or wait.";
            if(c=="warp clear"||c=="warp height"||c.StartsWith("warp height ",StringComparison.Ordinal))return "";
            return WarpReady?"":"Requires idle native flight, collision-configured resting hands and no conflicting activity.";
        }
        void WarpRemember(string s){warpLast=s;if(warpHistory.Count>=16)warpHistory.Dequeue();warpHistory.Enqueue(s);Trace(s);}
        void WarpHide(){if(warpPreviewTimer!=null){StopCoroutine(warpPreviewTimer);warpPreviewTimer=null;}if(warpVisual){warpVisual.SetActive(false);Destroy(warpVisual);warpVisual=null;}}
        IEnumerator WarpHideLater(){yield return new WaitForSecondsRealtime(8f);warpPreviewTimer=null;if(warpVisual){warpVisual.SetActive(false);Destroy(warpVisual);warpVisual=null;}}
        void WarpShow(Vector3[] points,Transform layout)
        {
            WarpHide();var material=LineMaterial();if(!material||points==null||points.Length<2||!layout)return;
            warpVisual=new GameObject("WARP spatial route preview");warpVisual.transform.SetParent(layout,true);
            var line=warpVisual.AddComponent<LineRenderer>();line.sharedMaterial=material;line.useWorldSpace=true;line.positionCount=points.Length;line.SetPositions(points);line.widthMultiplier=.012f;line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.receiveShadows=false;
            // Portal rings are visual only; no collision or interaction surfaces.
            foreach(var center in new[]{points[0],points[points.Length-1]})
            for(int ring=0;ring<2;ring++){
                var go=new GameObject("WARP portal ring");go.transform.SetParent(warpVisual.transform,false);
                var l=go.AddComponent<LineRenderer>();l.sharedMaterial=material;l.useWorldSpace=true;l.loop=true;l.positionCount=48;l.widthMultiplier=.008f;l.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;l.receiveShadows=false;
                for(int i=0;i<48;i++){float a=i*Mathf.PI*2/48;float r=.16f+ring*.045f;l.SetPosition(i,center+new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r));}
            }
            warpPreviewTimer=StartCoroutine(WarpHideLater());
        }
        bool WarpCapture(bool alternate,out WarpPlanData p,out string reason)
        {
            p=null;reason="Select an active-level object.";
            if(!ObservationContext(out var m,out var layout))return false;
            var t=Selected();if(!t||!t.IsChildOf(layout)||!t.gameObject.activeInHierarchy)return false;
            p=new WarpPlanData{Manager=m,Layout=layout,Target=t,TargetOrigin=t.position,Destination=t.position+Vector3.up*warpHeight,Start=flight.transform.position,Alternate=alternate};return true;
        }
        string WarpPreviewPlan(WarpPlanData p)
        {
            if(!WarpContext(p))return "Preview rejected: context changed.";
            if(!flight.WarpPreview(p.Destination,p.Alternate,out var points,out var why))return "Preview rejected: "+why;
            WarpShow(points,p.Layout);warpPlan=p;return "PREVIEW ONLY | "+why+" | use warp execute to revalidate and travel.";
        }
        string WarpLaunch(WarpPlanData p)
        {
            if(!WarpReady||!WarpContext(p))return "Route context or native ownership changed. Preview again.";
            StopPending();WarpHide();warpPlan=null;
            if(!flight.WarpStart(p.Destination,p.Alternate,()=>WarpContext(p),out warpOwnedTicket,out var goal,out var path,out var why,p.Manager.ActiveLevel.LevelNumber!=20))return "WARP blocked: "+why;
            WarpRemember("Dispatched native upright route; arrival pending. "+why);
            warpWatch=StartCoroutine(WarpMonitor(p,goal,warpOwnedTicket));
            WarpShow(path,p.Layout);return warpLast;
        }
        IEnumerator WarpMonitor(WarpPlanData p,Vector3 goal,int ticket)
        {
            yield return null;float start=Time.unscaledTime;
            while(flight&&flight.WarpTicket==ticket&&flight.WarpOwns){
                if(!WarpContext(p)||Time.unscaledTime-start>flight.WireFlightTimeBudgetSeconds){flight.WarpCancel(ticket);warpWatch=null;WarpHide();WarpRemember("Interrupted: context, safety or timeout. Native hover/rest not equivalent.");yield break;}
                yield return null;
            }
            warpWatch=null;WarpHide();
            bool ok=flight&&flight.WarpTicket==ticket&&flight.WarpCompleted(ticket)&&WarpContext(p)&&Vector3.Distance(flight.transform.position,goal)<=.025f;
            WarpRemember((ok?"COMPLETED: native waypoint arrival verified; Spark is hovering.":"NOT COMPLETED: "+(flight?flight.LastError??"native flight interrupted or ownership changed":"flight unavailable"))+(flight?" | "+flight.WarpAudit:""));
        }
        void WarpCancelOwned(string reason)
        {
            if(warpWatch!=null){StopCoroutine(warpWatch);warpWatch=null;if(flight)flight.WarpCancel(warpOwnedTicket);WarpRemember(reason+" | Native landing not asserted.");}
            WarpHide();warpPlan=null;
        }
        void WarpReset(){WarpCancelOwned("Context reset.");warpBookmark=null;warpHistory.Clear();warpLast="No WARP route in this context.";}
        static bool WarpHeightValid(float h)=>!float.IsNaN(h)&&!float.IsInfinity(h)&&h>=.25f&&h<=1.5f;
        string WarpExecute(string c)
        {
            string blocked=WarpBlocker(c);if(blocked.Length>0)return blocked;
            switch(c){
                case "warp cancel":case "warp hover":bool wasActive=WarpActive;WarpCancelOwned("WARP cancelled by player.");return wasActive?warpLast:"No WARP-owned flight; unrelated native flight left unchanged.";
                case "warp status":return warpLast+" | "+(flight?flight.FlightStatus+" | "+flight.WarpAudit:"Flight unavailable.");
                case "warp history":return warpHistory.Count==0?"No WARP history.":string.Join("\n",warpHistory.ToArray());
                case "warp clear":WarpReset();return "WARP session memory cleared.";
                case "warp height":return "Height "+warpHeight.ToString("F2",CultureInfo.InvariantCulture)+" m; use warp height 0.65 (0.25–1.50).";
                case "warp self test":return WarpSelfTest();
                case "warp land":flight.RequestLanding(out var land);return land+" | Native landing result pending; check flight status.";
                case "warp execute":return warpPlan!=null?WarpLaunch(warpPlan):"Preview a route first.";
                case "warp bookmark":
                    if(!flight.IsFlying||!ObservationContext(out var m,out var root))return "Bookmark an idle hovering position inside an active layout.";
                    warpBookmark=new WarpPlanData{Manager=m,Layout=root,Destination=flight.transform.position,Start=flight.transform.position};return "Hover bookmark stored; return revalidates route.";
                case "warp return":return warpBookmark!=null?WarpLaunch(warpBookmark):"No hover bookmark in current context.";
            }
            if(c.StartsWith("warp height ",StringComparison.Ordinal)){
                if(!float.TryParse(c.Substring(12),NumberStyles.Float,CultureInfo.InvariantCulture,out float h)||!WarpHeightValid(h))return "Height must be finite, 0.25–1.50 m.";
                warpHeight=h;warpPlan=null;WarpHide();return "WARP destination height updated.";
            }
            bool auto=c=="warp auto";if(!WarpCapture(auto||c=="warp preview",out var p,out var reason))return reason;
            if(c=="warp selected"||auto)return WarpLaunch(p);
            return WarpPreviewPlan(p);
        }
        static string WarpSelfTest(){int pass=0,total=0;void T(bool b){total++;if(b)pass++;}T(WarpKnown("warp auto"));T(WarpKnown("warp portal"));T(!WarpKnown("warp teleport"));T(WarpHeightValid(.25f));T(WarpHeightValid(1.5f));T(!WarpHeightValid(.24f));T(!WarpHeightValid(1.51f));T(!WarpHeightValid(float.NaN));T(!WarpHeightValid(float.PositiveInfinity));T(!WarpCommand("field auto"));return $"WARP self-test {pass}/{total} {(pass==total?"PASS":"FAIL")} (routing and input limits; not native flight tests).";}
        internal static bool WarpAsk(SparkProExecutive source,string q,out string response)
        {
            response=null;if(!source||string.IsNullOrEmpty(q))return false;
            if(q.StartsWith("spark ",StringComparison.Ordinal))q=q.Substring(6);
            if(q.StartsWith("ability warp ",StringComparison.Ordinal)){response=Ensure(source).WarpExecute(q.Substring(8));return true;}
            var d=source.GetComponent<SparkSuperAbilityDirector>();if(!d||!d.WarpActive)return false;
            if(q=="stop"||q=="emergency stop"||q=="return to idle"||q=="hover"||q=="ability cancel"){d.WarpCancelOwned("WARP interrupted by stop command.");return false;}
            if(q=="ability status"||q=="flight status"||q=="stop speaking"||q=="mute microphone")return false;
            response="WARP owns native flight. Finish or use warp cancel before another command.";return true;
        }
    }
}
