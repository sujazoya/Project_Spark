using System;
using System.Collections.Generic;
using UnityEngine;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;

namespace ProjectSpark.UI.VisualTeaching
{
    // Internal-only native visual data. JSON cannot create or inject world references.
    internal sealed class SparkEngineeringVisualV6
    {
        internal sealed class Stroke
        {
            internal Vector2[] points;
            internal Color color;
            internal float width;
            internal int group;
            internal bool closed;
        }
        internal sealed class Text
        {
            internal Vector2 position;
            internal string value;
            internal Color color;
            internal float width;
            internal int group;
        }
        internal sealed class Guide
        {
            internal Transform a,b,anchor;
            // Optional presentation-only local coordinates; never terminal registrations.
            internal Vector3 localOffsetA,localOffsetB;
            internal LineRenderer path;
            internal Color color;
            internal int group;
            internal bool bounds,terminal,footprint;
        }

        internal readonly SparkLevelLayout layout;
        internal readonly List<Stroke> strokes=new List<Stroke>();
        internal readonly List<Text> labels=new List<Text>();
        internal readonly List<Guide> guides=new List<Guide>();
        internal int groups=1;
        internal float physicalAspect;
        internal SparkTerminal samplePin;
        internal void Sample(SparkTerminal pin){if(!samplePin&&pin&&Own(pin.transform))samplePin=pin;}
        private int segments;
        internal SparkEngineeringVisualV6(SparkLevelLayout layout) { this.layout=layout; }
        internal static bool Finite(Vector3 p)=>!float.IsNaN(p.x)&&!float.IsNaN(p.y)&&!float.IsNaN(p.z)&&!float.IsInfinity(p.x)&&!float.IsInfinity(p.y)&&!float.IsInfinity(p.z);
        internal bool Own(Transform t)=>layout && t && (t==layout.transform || t.IsChildOf(layout.transform));
        // Level 1 and specialist board rendering retain the existing behavior.
        internal bool PrecisionBench=>layout&&layout.LevelDefinition&&
            layout.LevelDefinition.LevelNumber>1&&layout.LevelDefinition.LevelNumber<94;
        private static SparkShelfSlot SlotForAnchor(Transform target)
        {
            if(!target)return null;
            var slot=target.GetComponentInParent<SparkShelfSlot>();
            return slot&&(slot.Anchor==target||slot.transform==target)?slot:null;
        }
        internal static bool TrySlotBox(Transform target,out BoxCollider box)
        {
            box=null;var slot=SlotForAnchor(target);
            if(!slot)return false;
            box=slot.GetComponent<BoxCollider>();
            return box&&box.enabled&&box.gameObject.activeInHierarchy&&Finite(box.center)&&Finite(box.size)&&
                box.size.x>0&&box.size.y>0&&box.size.z>0;
        }
        internal int NewGroup()=>groups++;
        internal float Fraction(float progress,int group)
        {
            if(group==0)return 1f;
            return Mathf.Clamp01(progress*Mathf.Max(1,groups-1)-group+1);
        }
        internal void Line(Color c,int g,float width,bool closed,params Vector2[] points)
        {
            // Cap native geometry well below UGUI's 65k vertex index budget.
            if(points==null||points.Length<2||points.Length>64||segments+points.Length>5000||strokes.Count>=760)return;
            foreach(var p in points)if(!Finite(new Vector3(p.x,p.y,0))||p.x<0||p.x>1||p.y<0||p.y>1)return;
            segments+=points.Length;strokes.Add(new Stroke{points=points,color=c,group=g,width=width,closed=closed});
        }
        internal void Box(Vector2 p,Vector2 h,Color c,int g,float width=1.4f)
        {
            Line(c,g,width,true,p+new Vector2(-h.x,-h.y),p+new Vector2(h.x,-h.y),p+h,p+new Vector2(-h.x,h.y));
        }
        internal void Ring(Vector2 p,float radius,Color c,int g)
        {
            var points=new Vector2[12];
            for(int i=0;i<points.Length;i++){float a=i*Mathf.PI*2f/points.Length;points[i]=p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius;}
            Line(c,g,1.5f,true,points);
        }
        internal void Label(Vector2 p,string value,Color c,int g,float width=.22f)
        {
            if(labels.Count>=48||string.IsNullOrWhiteSpace(value))return;
            labels.Add(new Text{position=new Vector2(Mathf.Clamp(p.x,.06f,.94f),Mathf.Clamp(p.y,.04f,.96f)),
                value=SparkLevelDrawingAsset.Clip(value,48),color=c,group=g,width=width});
        }
        private void AddGuide(Guide guide)
        {
            if(guides.Count<32){guides.Add(guide);return;}
            if(PrecisionBench)
            {
                // Connection guides have priority over decorative markers even when a
                // shared net already owns another guide in the same reveal group.
                bool Route(Guide value)=>value.path||(value.b&&!value.footprint);
                if(Route(guide))
                {
                    int victim=guides.FindLastIndex(value=>!Route(value));
                    if(victim>=0){guides.RemoveAt(victim);guides.Add(guide);}
                }
                return;
            }
            // A multi-path PCB group may have multiple guides. Preserve representation
            // for each new group by giving up a later secondary guide when needed.
            foreach(var existing in guides)if(existing.group==guide.group)return;
            for(int i=guides.Count-1;i>=1;i--)
                for(int j=0;j<i;j++)if(guides[i].group==guides[j].group)
                {guides.RemoveAt(i);guides.Add(guide);return;}
        }
        internal void Highlight(Transform a,Color c,int group)
        {
            if(!Own(a)||!a.gameObject.activeInHierarchy)return;
            if(PrecisionBench)
            {
                if(SlotForAnchor(a))
                {AddGuide(new Guide{a=a,color=c,group=group,bounds=true});return;}
                var direct=a.GetComponent<SparkTerminal>();
                if(direct){if(direct.isActiveAndEnabled)Terminal(a,c,group);return;}
                // Only exact native ownership, never broad descendant renderer bounds.
                if(a==layout.transform||!a.GetComponent<SparkElectronicObject>())return;
                var pins=new List<SparkTerminal>(4);
                foreach(var pin in a.GetComponentsInChildren<SparkTerminal>(false))
                {
                    if(!pin||!pin.isActiveAndEnabled||!pin.Owner||pin.Owner.transform!=a||!Own(pin.transform))continue;
                    if(!pins.Contains(pin))pins.Add(pin);
                    if(pins.Count>=4)break;
                }
                if(pins.Count==2)Footprint(a,pins[0].transform,pins[1].transform,c,group);
                else foreach(var pin in pins)Terminal(pin.transform,c,group);
                // No exact pins/slot marker: no invented physical outline.
                return;
            }
            AddGuide(new Guide{a=a,color=c,group=group,bounds=true});
        }
        internal void Footprint(Transform target,Transform a,Transform b,Color c,int group)
        {
            if(Own(target)&&Own(a)&&Own(b)&&a!=b&&a.gameObject.activeInHierarchy&&b.gameObject.activeInHierarchy)
            {
                if(PrecisionBench)
                {
                    var delta=b.position-a.position;var up=layout.transform.up;
                    float span=Vector3.ProjectOnPlane(delta,up).magnitude;
                    if(!Finite(delta)||span<.025f||span>.85f||Mathf.Abs(Vector3.Dot(delta,up))>.13f)
                    {Terminal(a,c,group);Terminal(b,c,group);return;}
                }
                AddGuide(new Guide{anchor=target,a=a,b=b,color=c,group=group,footprint=true});
            }
            else if(!PrecisionBench)Highlight(target,c,group);
            else
            {
                if(Own(a)&&a.gameObject.activeInHierarchy)Terminal(a,c,group);
                if(Own(b)&&b.gameObject.activeInHierarchy&&b!=a)Terminal(b,c,group);
            }
        }
        internal void Terminal(Transform a,Color c,int group)
            => Terminal(a,c,group,Vector3.zero);
        internal void Terminal(Transform a,Color c,int group,Vector3 localOffset)
        {
            if(Own(a)&&a.gameObject.activeInHierarchy&&Finite(localOffset))
                AddGuide(new Guide{a=a,color=c,group=group,terminal=true,localOffsetA=localOffset});
        }
        internal void Connect(Transform a,Transform b,Color c,int group)
            => Connect(a,b,c,group,Vector3.zero,Vector3.zero);
        internal void Connect(Transform a,Transform b,Color c,int group,Vector3 localOffsetA,Vector3 localOffsetB)
        {
            if(Own(a)&&Own(b)&&a.gameObject.activeInHierarchy&&b.gameObject.activeInHierarchy&&
                Finite(localOffsetA)&&Finite(localOffsetB)&&(a!=b||localOffsetA!=localOffsetB))
                AddGuide(new Guide{a=a,b=b,color=c,group=group,localOffsetA=localOffsetA,localOffsetB=localOffsetB});
        }
        internal void Trace(LineRenderer path,Color c,int group)
        {
            if(path&&Own(path.transform))AddGuide(new Guide{path=path,color=c,group=group});
        }
        internal bool HasWorld=>guides.Count>0;
    }
}
