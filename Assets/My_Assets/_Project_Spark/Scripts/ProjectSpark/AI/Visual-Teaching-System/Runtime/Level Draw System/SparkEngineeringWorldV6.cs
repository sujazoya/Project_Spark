using System.Collections.Generic;
using UnityEngine;

namespace ProjectSpark.UI.VisualTeaching
{
    // Teaching-only geometry: pooled, no colliders, no gameplay registration,
    // no interaction/selection/render-state writes to original objects.
    public sealed class SparkEngineeringWorldV6 : MonoBehaviour
    {
        private sealed class Item
        {
            internal SparkEngineeringVisualV6.Guide guide;
            internal LineRenderer line;
            internal readonly Vector3[] points=new Vector3[64];
            internal readonly Vector3[] uploaded=new Vector3[64];
            internal readonly float[] lengths=new float[64];
            internal int uploadedCount;
            internal float uploadedWidth=-1f;
            internal Color uploadedColor;
            internal bool hasColor;
            internal Vector3[] localBounds;
            internal int lane;
            internal float markerRadius;
        }
        private readonly List<Item> items=new List<Item>();
        private readonly Stack<Item> pool=new Stack<Item>();
        private SparkEngineeringVisualV6 visual;
        private Material material;
        private const int Limit=32, IdleLimit=12;
        private float nextStableRefresh;
        private int lastFocus;
        private bool hidden=true;
        private bool benchCircuit,precisionBench;
        internal int ActiveGuideCount
        {
            get {int n=0;foreach(var item in items)if(item.line&&item.line.enabled)n++;return n;}
        }
        internal int IdleGuideCount=>pool.Count;
        internal int LeasedGuideCount=>items.Count;
        private Item Rent()
        {
            while(pool.Count>0){var old=pool.Pop();if(old.line)return old;}
            if(!material)
            {
                var shader=Shader.Find("Sprites/Default");if(!shader)return null;
                material=new Material(shader){name="SPARK V9 teaching guides",hideFlags=HideFlags.DontSave};
            }
            var go=new GameObject("V9 reference guide"){hideFlags=HideFlags.DontSave};
            go.transform.SetParent(transform,false);
            var line=go.AddComponent<LineRenderer>();
            line.sharedMaterial=material;line.useWorldSpace=true;line.loop=false;line.alignment=LineAlignment.View;
            line.numCapVertices=3;line.numCornerVertices=2;
            line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows=false;line.enabled=false;return new Item{line=line};
        }
        internal void SetPage(SparkEngineeringVisualV6 page)
        {
            ReleasePage(false);visual=page;nextStableRefresh=0;
            if(page==null||!page.layout){TrimIdle(IdleLimit);return;}
            // Board traces retain their original scale; bench guides are made legible at
            // the workshop camera distance. Guide count remains capped and pooled.
            benchCircuit=page.layout.LevelDefinition && page.layout.LevelDefinition.LevelNumber<94;
            precisionBench=page.PrecisionBench;
            foreach(var guide in page.guides)
            {
                if(items.Count>=Limit)break;
                var item=Rent();if(item==null)break;
                item.guide=guide;item.uploadedCount=0;item.uploadedWidth=-1f;item.hasColor=false;item.localBounds=null;
                item.lane=0;item.markerRadius=0f;
                if(guide.bounds&&guide.a)item.localBounds=precisionBench?SlotPath(guide.a):BoundsPath(guide.a);
                if(precisionBench&&guide.terminal&&guide.a)
                {
                    // Sample only the terminal's own collider, never unrelated child meshes.
                    var collider=guide.a.GetComponent<Collider>();
                    if(collider&&collider.enabled&&SparkEngineeringVisualV6.Finite(collider.bounds.size))
                    {
                        var e=collider.bounds.extents;
                        item.markerRadius=Mathf.Clamp(Mathf.Max(e.x,e.z)*.8f,.025f,.09f);
                    }
                }
                if(precisionBench&&guide.a&&guide.b&&!guide.path&&!guide.footprint)
                    item.lane=ChooseLane(guide);
                items.Add(item);
            }
            TrimIdle(IdleLimit);
        }
        private static Vector3[] SlotPath(Transform target)
        {
            if(!SparkEngineeringVisualV6.TrySlotBox(target,out var box))return null;
            var scale=box.transform.lossyScale;var size=box.size;
            float x=Mathf.Abs(size.x*scale.x),y=Mathf.Abs(size.y*scale.y),z=Mathf.Abs(size.z*scale.z);
            // Native workstation colliders are small placement markers (not room bounds).
            if(x<.02f||z<.02f||x>1.3f||z>1.3f||y> .35f)return null;
            var half=size*.5f;var c=box.center;float top=c.y+half.y;
            var result=new[]{new Vector3(c.x-half.x,top,c.z-half.z),
                new Vector3(c.x+half.x,top,c.z-half.z),new Vector3(c.x+half.x,top,c.z+half.z),
                new Vector3(c.x-half.x,top,c.z+half.z),new Vector3(c.x-half.x,top,c.z-half.z)};
            for(int i=0;i<result.Length;i++)
                result[i]=target.InverseTransformPoint(box.transform.TransformPoint(result[i])+box.transform.up*.008f);
            return result;
        }
        private int ChooseLane(SparkEngineeringVisualV6.Guide guide)
        {
            // A bounded, deterministic height assignment for projected crossing pairs.
            // It is presentation only: no collision physics, route commit or scene writes.
            int used=0;
            foreach(var previous in items)
            {
                var other=previous.guide;
                if(other==null||!other.a||!other.b||other.path||other.footprint)continue;
                if(Crosses(guide,other))used|=1<<previous.lane;
            }
            for(int i=0;i<4;i++)if((used&(1<<i))==0)return i;
            return 3;
        }
        private bool Crosses(SparkEngineeringVisualV6.Guide a,SparkEngineeringVisualV6.Guide b)
        {
            if(!a.a||!a.b)return false;
            Vector2 P(Transform t,Vector3 offset)
            {var p=visual.layout.transform.InverseTransformPoint(t.TransformPoint(offset));return new Vector2(p.x,p.z);}
            var p0=P(a.a,a.localOffsetA);var p1=P(a.b,a.localOffsetB);
            var q0=P(b.a,b.localOffsetA);var q1=P(b.b,b.localOffsetB);
            float Cross(Vector2 x,Vector2 y)=>x.x*y.y-x.y*y.x;
            var r=p1-p0;var s=q1-q0;float denom=Cross(r,s);
            if(Mathf.Abs(denom)<.00001f)return false; // parallel/shared endpoints need no crossing lane
            float t=Cross(q0-p0,s)/denom,u=Cross(q0-p0,r)/denom;
            return t>.035f&&t<.965f&&u>.035f&&u<.965f;
        }
        private static Vector3[] BoundsPath(Transform target)
        {
            // Chamfered top footprint follows actual original renderer bounds; no enclosing 3D cage.
            var renderers=target.GetComponentsInChildren<Renderer>(false);
            bool found=false;Bounds bounds=default;
            foreach(var r in renderers)
            {
                if(!r||!r.enabled||r is LineRenderer||!SparkEngineeringVisualV6.Finite(r.bounds.center)||!SparkEngineeringVisualV6.Finite(r.bounds.size))continue;
                if(!found){bounds=r.bounds;found=true;}else bounds.Encapsulate(r.bounds);
            }
            if(!found||bounds.size.sqrMagnitude<.000001f||bounds.size.magnitude>8f)return null;
            bounds.Expand(Mathf.Clamp(bounds.size.magnitude*.045f,.006f,.05f));
            var lo=bounds.min;var hi=bounds.max;
            float cut=Mathf.Min(hi.x-lo.x,hi.z-lo.z)*.18f;
            var result=new[]{new Vector3(lo.x+cut,hi.y,lo.z),new Vector3(hi.x-cut,hi.y,lo.z),
                new Vector3(hi.x,hi.y,lo.z+cut),new Vector3(hi.x,hi.y,hi.z-cut),
                new Vector3(hi.x-cut,hi.y,hi.z),new Vector3(lo.x+cut,hi.y,hi.z),
                new Vector3(lo.x,hi.y,hi.z-cut),new Vector3(lo.x,hi.y,lo.z+cut),new Vector3(lo.x+cut,hi.y,lo.z)};
            for(int i=0;i<result.Length;i++)result[i]=target.InverseTransformPoint(result[i]);
            return result;
        }
        internal void Tick(float progress,bool visible,int focus)
        {
            if(visual==null||!visual.layout||!visible){Hide();nextStableRefresh=0;return;}
            if(!hidden&&focus==lastFocus&&Time.unscaledTime<nextStableRefresh)return;
            hidden=false;
            lastFocus=focus;
            nextStableRefresh=Time.unscaledTime+(Application.isMobilePlatform ? .05f : .033f);
            foreach(var item in items)
            {
                var g=item.guide;var line=item.line;if(!line)continue;
                float fraction=visual.Fraction(progress,g.group);
                // Reveal is cumulative: a completed pair stays visible regardless of
                // length or circuit density. Explicit tap-to-isolate is the sole focus filter.
                if(focus!=0&&focus!=g.group){line.enabled=false;continue;}
                var c=g.color;
                if(precisionBench&&(g.bounds||g.footprint)){c.a*=.62f;}
                if(!item.hasColor||item.uploadedColor!=c)
                {line.startColor=line.endColor=c;item.uploadedColor=c;item.hasColor=true;}
                if(fraction<=0){line.enabled=false;continue;}
                if(g.footprint&&(!visual.Own(g.anchor)||!visual.Own(g.b)||!g.b.gameObject.activeInHierarchy))
                {line.enabled=false;continue;}
                int count=0;float width=.006f;
                if(g.path&&visual.Own(g.path.transform)&&g.path.positionCount>=2&&g.path.positionCount<=4096)
                {
                    count=Mathf.Min(48,g.path.positionCount);
                    width=Mathf.Clamp(g.path.startWidth*1.4f,.003f,.025f);
                    for(int i=0;i<count;i++)
                    {
                        var q=g.path.GetPosition(i*(g.path.positionCount-1)/(count-1));
                        item.points[i]=(g.path.useWorldSpace?q:g.path.transform.TransformPoint(q))+visual.layout.transform.up*width*1.5f;
                    }
                }
                else if(visual.Own(g.a)&&g.a.gameObject.activeInHierarchy)
                {
                    if(g.footprint&&visual.Own(g.anchor)&&visual.Own(g.b)&&g.b.gameObject.activeInHierarchy)
                    {
                        // Pin-anchored footprint follows live terminal orientation instead of
                        // the tall whole-component AABB (e.g. floating bulb/glow meshes).
                        var up=visual.layout.transform.up;
                        var a=g.a.position;var b=g.b.position;
                        var axis=Vector3.ProjectOnPlane(b-a,up);
                        float span=axis.magnitude;
                        if(span<.001f||span>3f){line.enabled=false;continue;}
                        axis/=span;var side=Vector3.Cross(up,axis);
                        if(precisionBench&&(span>.85f||Mathf.Abs(Vector3.Dot(b-a,up))>.13f))
                        {line.enabled=false;continue;}
                        float margin=precisionBench?Mathf.Clamp(span*.075f,.012f,.035f):Mathf.Clamp(span*.17f,.012f,.08f);
                        float half=span*.5f+margin;
                        float breadth=precisionBench?Mathf.Clamp(span*.12f,.025f,.065f):Mathf.Clamp(span*.23f,.016f,.10f);
                        var middle=(a+b)*.5f+up*(Mathf.Abs(Vector3.Dot(b-a,up))*.5f+.008f);
                        width=precisionBench?Mathf.Clamp(span*.006f,.0025f,.005f):Mathf.Clamp(span*.009f,.0025f,.008f);
                        count=9;
                        item.points[0]=middle-axis*(half-margin*.5f)-side*breadth;
                        item.points[1]=middle+axis*(half-margin*.5f)-side*breadth;
                        item.points[2]=middle+axis*half-side*breadth*.65f;
                        item.points[3]=middle+axis*half+side*breadth*.65f;
                        item.points[4]=middle+axis*(half-margin*.5f)+side*breadth;
                        item.points[5]=middle-axis*(half-margin*.5f)+side*breadth;
                        item.points[6]=middle-axis*half+side*breadth*.65f;
                        item.points[7]=middle-axis*half-side*breadth*.65f;
                        item.points[8]=item.points[0];
                    }
                    else if(g.terminal||(g.bounds&&item.localBounds==null))
                    {
                        count=25;float radius=precisionBench?(item.markerRadius>0?item.markerRadius:.035f):Mathf.Clamp(g.a.lossyScale.magnitude*.012f,.012f,.065f);
                        width=Mathf.Clamp(radius*.12f,.0025f,.007f);
                        Vector3 up=visual.layout.transform.up;
                        Vector3 right=visual.layout.transform.right;Vector3 forward=visual.layout.transform.forward;
                        var center=g.a.TransformPoint(g.localOffsetA);
                        if(g.localOffsetA!=Vector3.zero){radius=Mathf.Clamp(radius,.018f,.04f);width=Mathf.Max(width,.004f);}
                        for(int i=0;i<count;i++){float angle=i*Mathf.PI*2f/(count-1);item.points[i]=center+up*width*2f+radius*(right*Mathf.Cos(angle)+forward*Mathf.Sin(angle));}
                    }
                    else if(g.bounds&&item.localBounds!=null)
                    {
                        count=item.localBounds.Length;
                        for(int i=0;i<count;i++)item.points[i]=g.a.TransformPoint(item.localBounds[i]);
                        width=precisionBench?.004f:Mathf.Clamp((item.points[0]-item.points[2]).magnitude*.018f,.003f,.025f);
                    }
                    else if(visual.Own(g.b)&&g.b.gameObject.activeInHierarchy)
                    {
                        // Raised teaching arc only. Virtual slot endpoints are local visual
                        // offsets on the real anchor; native terminal positions never move.
                        var a=g.a.TransformPoint(g.localOffsetA);var b=g.b.TransformPoint(g.localOffsetB);
                        if(!SparkEngineeringVisualV6.Finite(a)||!SparkEngineeringVisualV6.Finite(b)){line.enabled=false;continue;}
                        float distance=Vector3.Distance(a,b);
                        if(distance<.0001f){line.enabled=false;continue;}
                        count=24;
                        float lift=benchCircuit?Mathf.Clamp(distance*.12f,.035f,.26f):Mathf.Clamp(distance*.09f,.018f,.14f);
                        width=benchCircuit?Mathf.Clamp(distance*.010f,.006f,.018f):Mathf.Clamp(distance*.008f,.0025f,.009f);
                        float clearance=benchCircuit ? .018f : .012f;
                        if(precisionBench)
                        {
                            // Start/end at the same native transform positions used by
                            // SignalWireBuilder. Only a tiny visual depth offset is added.
                            float baseLift=Mathf.Clamp(distance*.075f,.018f,.13f);
                            lift=baseLift+item.lane*.045f;
                            width=Mathf.Clamp(distance*.0055f,.0035f,.008f);
                            clearance=.005f;
                        }
                        for(int i=0;i<count;i++){float t=i/(float)(count-1);item.points[i]=Vector3.Lerp(a,b,t)+visual.layout.transform.up*(lift*Mathf.Sin(t*Mathf.PI)+clearance);}
                    }
                }
                bool valid=count>=2;
                for(int i=0;i<count&&valid;i++)valid=SparkEngineeringVisualV6.Finite(item.points[i]);
                if(!valid){line.enabled=false;continue;}
                // Distance-based reveal: irregularly sampled native PCB routes move at a steady rate.
                item.lengths[0]=0f;
                for(int i=1;i<count;i++)item.lengths[i]=item.lengths[i-1]+Vector3.Distance(item.points[i-1],item.points[i]);
                float total=item.lengths[count-1];
                if(total<.000001f||float.IsNaN(total)||float.IsInfinity(total)){line.enabled=false;continue;}
                float revealDistance=total*Mathf.Clamp01(fraction);int whole=0;
                while(whole+1<count&&item.lengths[whole+1]<=revealDistance)whole++;
                int visibleCount=Mathf.Min(count,whole+2);
                bool resized=item.uploadedCount!=visibleCount;
                if(resized)line.positionCount=visibleCount;
                for(int i=0;i<visibleCount;i++)
                {
                    var value=item.points[i];
                    if(i==visibleCount-1&&whole<count-1)
                    {
                        float segment=item.lengths[whole+1]-item.lengths[whole];
                        value=Vector3.Lerp(item.points[whole],item.points[whole+1],
                            segment>.000001f?(revealDistance-item.lengths[whole])/segment:1f);
                    }
                    if(resized||(item.uploaded[i]-value).sqrMagnitude>1e-10f)
                    {line.SetPosition(i,value);item.uploaded[i]=value;}
                }
                item.uploadedCount=visibleCount;
                if(!Mathf.Approximately(item.uploadedWidth,width))
                {line.startWidth=line.endWidth=width;item.uploadedWidth=width;}
                if(!line.enabled)line.enabled=true;
            }
        }
        internal void Hide(){if(hidden)return;hidden=true;nextStableRefresh=0;foreach(var item in items)if(item.line)item.line.enabled=false;}
        internal void Clear()=>ReleasePage(true);
        private void ReleasePage(bool trim)
        {
            foreach(var item in items)
            {
                item.guide=null;item.localBounds=null;item.uploadedCount=0;
                if(item.line){item.line.enabled=false;item.line.positionCount=0;pool.Push(item);}
            }
            items.Clear();visual=null;hidden=true;
            if(trim)TrimIdle(IdleLimit);
        }
        private void TrimIdle(int keep){while(pool.Count>keep){var item=pool.Pop();if(item.line)Destroy(item.line.gameObject);}}
        private void TrimForLowMemory()=>TrimIdle(0);
        private void OnEnable()=>Application.lowMemory+=TrimForLowMemory;
        private void OnDisable(){Application.lowMemory-=TrimForLowMemory;Hide();TrimIdle(0);}
        private void OnDestroy(){Application.lowMemory-=TrimForLowMemory;Clear();TrimIdle(0);if(material)Destroy(material);}
    }
}
