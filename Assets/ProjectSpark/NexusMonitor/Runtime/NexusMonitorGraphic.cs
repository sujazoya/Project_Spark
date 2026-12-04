using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ProjectSpark.Circuit;
using ProjectSpark.Gameplay;

namespace ProjectSpark.NexusMonitor
{
    // A single UI mesh per graph, gauge, or connection view. No per-point GameObjects.
    public sealed class NexusMonitorGraphic : MaskableGraphic
    {
        public enum Mode { Panel, Ring, Graph, Topology, Pulse, Rail, StatusTrace }
        public Mode mode;
        public Color accent = new Color(.12f,.85f,1f);
        public float value;
        public bool valid;
        public float phase;
        public bool motion = true;
        public bool selected, instrument;
        public bool stacked = true;
        public float windowSeconds = 30f;
        public int style; // 0 instrument panel, 1 navigation/control, 2 header, 3 inset
        public static Color Mix(Color a, Color b, float t) => Color.Lerp(a,b,t);
        public readonly List<Vector3> samples = new List<Vector3>(600);
        public readonly List<SparkCircuitConnection> connections = new List<SparkCircuitConnection>(64);
        public readonly List<SparkTerminal> nodes = new List<SparkTerminal>(64);
        public static readonly Color[] Channels = {new Color(.13f,.88f,1),new Color(.72f,.42f,1),new Color(1,.73f,.27f)};
        public int channel = -1;
        public int sampleCapacity = 300;
        public readonly List<float> times = new List<float>(600);
        public float windowEnd;
        public Vector3 lower, upper;
        public int omitted;
        public void Refresh() { SetVerticesDirty(); }
        static Color Alpha(Color c,float a) { c.a*=a;return c; }
        static void Quad(VertexHelper v,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color ca,Color cb)
        { int n=v.currentVertCount;v.AddVert(a,ca,Vector2.zero);v.AddVert(b,ca,Vector2.right);v.AddVert(c,cb,Vector2.one);v.AddVert(d,cb,Vector2.up);v.AddTriangle(n,n+1,n+2);v.AddTriangle(n,n+2,n+3); }
        static void Line(VertexHelper v,Vector2 a,Vector2 b,float w,Color c)
        { var d=b-a;if(d.sqrMagnitude<.00001f)return; var p=new Vector2(-d.y,d.x).normalized*w*.5f;Quad(v,a-p,b-p,b+p,a+p,c,c); }
        static void Glow(VertexHelper v,Vector2 a,Vector2 b,float w,Color c)
        { Line(v,a,b,w*4,Alpha(c,.07f));Line(v,a,b,w*2,Alpha(c,.17f));Line(v,a,b,w,c); }
        static void FillRect(VertexHelper v,Rect r,Color c) { Quad(v,new Vector2(r.xMin,r.yMin),new Vector2(r.xMax,r.yMin),new Vector2(r.xMax,r.yMax),new Vector2(r.xMin,r.yMax),c,c); }
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();var r=rectTransform.rect;if(r.width<=0||r.height<=0)return;
            switch(mode){case Mode.Panel: Panel(v,r);break;case Mode.Ring:Ring(v,r);break;case Mode.Graph:Graph(v,r);break;case Mode.Topology:Topology(v,r);break;case Mode.Pulse:Pulse(v,r);break;case Mode.Rail:Rail(v,r);break;case Mode.StatusTrace:StatusTrace(v,r);break;}
        }
        static Vector2[] Chamfer(Rect r,float c)
        {
            c=Mathf.Min(c,Mathf.Min(r.width,r.height)*.24f);
            return new[]{new Vector2(r.xMin+c,r.yMin),new Vector2(r.xMax-c,r.yMin),new Vector2(r.xMax,r.yMin+c),new Vector2(r.xMax,r.yMax-c),new Vector2(r.xMax-c,r.yMax),new Vector2(r.xMin+c,r.yMax),new Vector2(r.xMin,r.yMax-c),new Vector2(r.xMin,r.yMin+c)};
        }
        static Rect Inset(Rect r,float d)=>new Rect(r.xMin+d,r.yMin+d,Mathf.Max(0,r.width-2*d),Mathf.Max(0,r.height-2*d));
        static void Surface(VertexHelper v,Vector2[] p,Rect r,Color bottom,Color top)
        {
            int n=v.currentVertCount;v.AddVert(r.center,Color.Lerp(bottom,top,.47f),Vector2.zero);
            for(int i=0;i<8;i++)v.AddVert(p[i],Color.Lerp(bottom,top,Mathf.InverseLerp(r.yMin,r.yMax,p[i].y)),Vector2.zero);
            for(int i=0;i<8;i++)v.AddTriangle(n,n+1+i,n+1+(i+1)%8);
        }
        static void Rim(VertexHelper v,Vector2[] p,float width,Color top,Color bottom)
        { for(int i=0;i<8;i++)Line(v,p[i],p[(i+1)%8],width,i>=3&&i<=6?top:bottom); }
        void Panel(VertexHelper v,Rect r)
        {
            if(r.width<12||r.height<12)return;
            float c=Mathf.Min(style==1?15:24,Mathf.Min(r.width,r.height)*.22f);
            var shadow=Inset(r,1);var p=Chamfer(shadow,c);Surface(v,p,shadow,new Color(.005f,.011f,.018f),new Color(.035f,.065f,.082f));
            Rim(v,p,2.2f,new Color(.26f,.40f,.46f,.85f),new Color(.025f,.15f,.20f,.9f));
            var bezelLip=Inset(r,2);var lip=Chamfer(bezelLip,c-1);Rim(v,lip,1.7f,new Color(.38f,.49f,.54f,.8f),new Color(.016f,.028f,.038f,.96f));
            var bevel=Inset(r,4);p=Chamfer(bevel,c-1);Surface(v,p,bevel,new Color(.035f,.073f,.099f),new Color(.13f,.24f,.29f));
            Rim(v,p,1.2f,Alpha(accent,selected?.95f:.48f),Alpha(accent,.20f));
            var face=Inset(r,8);p=Chamfer(face,c-4);
            Color bottom=new Color(.005f,.017f,.028f),top=new Color(.025f,.086f,.121f);
            if(style==1){bottom=new Color(.013f,.046f,.066f);top=new Color(.047f,.115f,.157f);}
            if(style==3){bottom=new Color(.009f,.027f,.045f);top=new Color(.028f,.071f,.105f);}
            if(selected){bottom=Color.Lerp(bottom,accent,.15f);top=Color.Lerp(top,accent,.35f);}
            Surface(v,p,face,bottom,top);
            // Recessed smoked glass with a narrow specular shoulder; geometry remains editable.
            if(face.width>80&&face.height>28){
                float l=face.xMin+Mathf.Max(4,c-4), rr=face.xMax-Mathf.Max(4,c-4), y=face.yMax-2;
                Quad(v,new Vector2(l,y-8),new Vector2(rr,y-8),new Vector2(rr,y),new Vector2(l,y),new Color(.17f,.50f,.65f,0),new Color(.24f,.58f,.72f,selected?.20f:.10f));
                Line(v,new Vector2(l,face.yMin+1),new Vector2(rr,face.yMin+1),1.5f,new Color(0,0,0,.8f));
            }
            Rim(v,p,1,Alpha(accent,selected?.8f:.19f),new Color(.004f,.014f,.024f,.9f));
            // Narrow machined lip, corner energy rails and a quiet inner header divider.
            Glow(v,p[5],Vector2.Lerp(p[5],p[4],style==1?.23f:.17f),selected?3:1.8f,Alpha(accent,selected?1:.85f));
            Glow(v,p[1],Vector2.Lerp(p[1],p[0],.13f),1.5f,Alpha(accent,.54f));
            if(selected){Glow(v,p[6],p[7],2.8f,accent);Glow(v,p[3],p[2],2.2f,Alpha(accent,.8f));}
            if(style==0&&r.height>150&&r.width>300){float y=r.yMax-45;Line(v,new Vector2(r.xMin+15,y),new Vector2(r.xMax-15,y),1,Alpha(accent,.23f));}
            if(style!=1&&r.width>350){
                float x0=r.xMin+28;for(int j=0;j<4;j++)Line(v,new Vector2(x0+j*9,r.yMin+5),new Vector2(x0+j*9+5,r.yMin+5),1.6f,Alpha(accent,.25f));
                for(int i=0;i<3;i++){float x=r.xMax-30-i*7;Line(v,new Vector2(x,r.yMin+9),new Vector2(x+4,r.yMin+14),1.1f,Alpha(accent,.4f));}}
        }
        static Vector2 Polar(Vector2 o,float r,float degrees){float a=degrees*Mathf.Deg2Rad;return o+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;}
        static void Arc(VertexHelper v,Vector2 o,float r,float width,float start,float sweep,Color c,int steps=48)
        { for(int i=0;i<steps;i++){float a=start+sweep*i/steps,b=start+sweep*(i+1)/steps;Line(v,Polar(o,r,a),Polar(o,r,b),width,c);} }
        void Ring(VertexHelper v,Rect r)
        {
            float rad=Mathf.Min(r.width,r.height)*.43f;var o=r.center;int count=instrument?32:48;float start=instrument?225:90,sweep=instrument?270:360;
            Arc(v,o,rad*1.16f,1.1f,start,-sweep,new Color(.22f,.38f,.44f,.55f));
            Arc(v,o,rad*1.08f,1.4f,start,-sweep,Alpha(accent,.38f));
            Arc(v,o,rad*.57f,1.2f,start,-sweep,Alpha(accent,.12f));
            if(!instrument)Arc(v,o,rad*.50f,2f,0,360,new Color(.015f,.045f,.057f,.85f));Arc(v,o,rad*.65f,1.2f,start,-sweep,Alpha(accent,.32f));
            Arc(v,o,rad*.86f,rad*.27f,start,-sweep,new Color(.015f,.043f,.057f));
            for(int i=0;i<count;i++){
                float a=start-i*sweep/count,b=start-(i+.70f)*sweep/count;
                bool on=valid&&i<count*Mathf.Clamp01(value);Color c=on?accent:Alpha(accent,.14f);
                if(on)Quad(v,Polar(o,rad*.68f,a),Polar(o,rad*1.03f,a),Polar(o,rad*1.03f,b),Polar(o,rad*.68f,b),Alpha(c,.09f),Alpha(c,.09f));
                Quad(v,Polar(o,rad*.75f,a),Polar(o,rad*.98f,a),Polar(o,rad*.98f,b),Polar(o,rad*.75f,b),Color.Lerp(c,Color.white,on?.15f:0),c);
                if(i%4==0){float a2=a;Line(v,Polar(o,rad*.61f,a2),Polar(o,rad*.67f,a2),1.2f,Alpha(accent,on?.8f:.26f));}
                if(i%4==0)Line(v,Polar(o,rad*1.02f,a),Polar(o,rad*1.14f,a),1.2f,Alpha(accent,on?.8f:.25f));
            }
            if(instrument&&valid){float a=start-sweep*Mathf.Clamp01(value);Glow(v,Polar(o,rad*.14f,a),Polar(o,rad*.68f,a),2,accent);FillRect(v,new Rect(o.x-2,o.y-2,4,4),accent);}
            if(motion&&valid&&!instrument){float a=phase*360;Arc(v,o,rad*1.13f,2.5f,a,28,accent,10);}
        }
        void Graph(VertexHelper v,Rect r)
        {
            r=new Rect(r.xMin+3,r.yMin+3,r.width-6,r.height-6);
            FillRect(v,r,new Color(.005f,.021f,.034f,.88f));
            for(int i=0;i<=6;i++){float y=Mathf.Lerp(r.yMin,r.yMax,i/6f);Line(v,new Vector2(r.xMin,y),new Vector2(r.xMax,y),1,new Color(.16f,.42f,.51f,i%3==0?.48f:.18f));}
            for(int i=0;i<=12;i++){float x=Mathf.Lerp(r.xMin,r.xMax,i/12f);Line(v,new Vector2(x,r.yMin),new Vector2(x,r.yMax),1,new Color(.16f,.42f,.51f,i%3==0?.38f:.14f));}
            if(samples.Count<2)return;
            for(int k=0;k<3;k++){
                if(channel>=0&&channel!=k)continue;
                float lo=lower[k],hi=upper[k];if(hi<=lo)hi=lo+1;
                Rect lane=r;
                if(channel<0&&stacked){float h=r.height/3f;lane=new Rect(r.xMin,r.yMax-(k+1)*h+3,r.width,h-6);Line(v,new Vector2(r.xMin,lane.yMin-3),new Vector2(r.xMax,lane.yMin-3),1,Alpha(Channels[k],.24f));}
                Vector2 last=Vector2.zero;bool hasLast=false;
                for(int i=1;i<samples.Count;i++){
                    if(times.Count!=samples.Count||times[i]<windowEnd-windowSeconds)continue;
                    float a=samples[i-1][k],b=samples[i][k];if(float.IsNaN(a)||float.IsNaN(b)||float.IsInfinity(a)||float.IsInfinity(b))continue;
                    if(times.Count!=samples.Count||times[i]-times[i-1]>2.5f*windowSeconds/Mathf.Max(1,sampleCapacity))continue;
                    float x1=Mathf.Lerp(r.xMin,r.xMax,Mathf.Clamp01(1-(windowEnd-times[i-1])/Mathf.Max(1,windowSeconds))),x2=Mathf.Lerp(r.xMin,r.xMax,Mathf.Clamp01(1-(windowEnd-times[i])/Mathf.Max(1,windowSeconds)));
                    Vector2 p=new Vector2(x1,Mathf.Lerp(lane.yMin,lane.yMax,Mathf.Clamp01((a-lo)/(hi-lo)))),q=new Vector2(x2,Mathf.Lerp(lane.yMin,lane.yMax,Mathf.Clamp01((b-lo)/(hi-lo))));if(channel>=0||stacked)Quad(v,new Vector2(p.x,lane.yMin),new Vector2(q.x,lane.yMin),q,p,Alpha(Channels[k],.012f),Alpha(Channels[k],.15f));Glow(v,p,q,1.5f,Channels[k]);last=q;hasLast=i==samples.Count-1;
                }
                if(hasLast){Arc(v,last,3.2f,1.2f,0,360,Channels[k],12);FillRect(v,new Rect(last.x-1,last.y-1,2,2),Color.white);}
            }
        }
        public Vector2 NodePosition(int index)
        { var r=rectTransform.rect;int cols=Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(nodes.Count*1.8f)),2,10);int rows=Mathf.Max(1,Mathf.CeilToInt(nodes.Count/(float)cols));int col=index%cols,row=index/cols;return new Vector2(r.xMin+(col+.5f)*r.width/cols,r.yMax-(row+.5f)*r.height/rows); }
        // A 2.5D terminal map: all endpoints and edges come from the real circuit.
        // The moving highlight means data activity, not current direction.
        void Topology(VertexHelper v,Rect r)
        {
            for(int i=0;i<=10;i++){float x=r.xMin+r.width*i/10;Line(v,new Vector2(x,r.yMin),new Vector2(Mathf.Lerp(x,r.center.x,.32f),r.yMax),1,Alpha(accent,.10f));}
            for(int i=0;i<7;i++){float y=Mathf.Lerp(r.yMin,r.yMax,Mathf.Pow(i/7f,.7f));Line(v,new Vector2(r.xMin,y),new Vector2(r.xMax,y),1,Alpha(accent,.09f));}
            foreach(var edge in connections){int a=nodes.IndexOf(edge.A),b=nodes.IndexOf(edge.B);if(a<0||b<0||!edge.A||!edge.B)continue;
                var p=NodePosition(a);var q=NodePosition(b);var mid=new Vector2((p.x+q.x)*.5f,p.y);var mid2=new Vector2(mid.x,q.y);
                bool powered=valid&&edge.A.IsPowered&&edge.B.IsPowered;
                Color c=powered?accent:Alpha(accent,.32f);
                Line(v,p+Vector2.down*3,mid+Vector2.down*3,4,new Color(0,0,0,.8f));Line(v,mid+Vector2.down*3,mid2+Vector2.down*3,4,new Color(0,0,0,.8f));Line(v,mid2+Vector2.down*3,q+Vector2.down*3,4,new Color(0,0,0,.8f));
                Glow(v,p,mid,1.8f,c);Glow(v,mid,mid2,1.8f,c);Glow(v,mid2,q,1.8f,c);
                if(powered&&motion){float t=.5f+.5f*Mathf.Sin(phase*6.28318f);var a1=Vector2.Lerp(p,mid,t);var b1=Vector2.Lerp(q,mid2,t);Arc(v,a1,2,1,0,360,Color.white,8);Arc(v,b1,2,1,0,360,Color.white,8);}
            }
            float size=nodes.Count>15?5:8;
            for(int i=0;i<nodes.Count;i++){var p=NodePosition(i);Color c=valid&&nodes[i]&&nodes[i].IsPowered?accent:Alpha(accent,.5f);
                var left=p+new Vector2(-size,0);var right=p+new Vector2(size,0);var top=p+new Vector2(0,size*.65f);var bot=p+new Vector2(0,-size*.65f);var d=Vector2.down*4;
                Quad(v,left,bot,bot+d,left+d,new Color(.03f,.10f,.13f),new Color(.08f,.24f,.30f));Quad(v,bot,right,right+d,bot+d,new Color(.02f,.05f,.08f),new Color(.10f,.25f,.30f));
                Quad(v,left,bot,right,top,new Color(.08f,.24f,.30f),Color.Lerp(c,new Color(.02f,.10f,.14f),.6f));Glow(v,left,top,1,c);Glow(v,top,right,1,c);Line(v,right,bot,1,c);Line(v,bot,left,1,c);Arc(v,p,2.5f,1.6f,0,360,c,10);
            }
        }
        void Rail(VertexHelper v,Rect r)
        {
            float y=r.center.y;var a=new Vector2(r.xMin,y);var b=new Vector2(r.xMax,y);
            Line(v,a,b,1,Alpha(accent,.24f));if(!motion)return;
            float x=Mathf.Lerp(r.xMin,r.xMax,phase);float len=r.width*.10f;
            Glow(v,new Vector2(Mathf.Max(r.xMin,x-len),y),new Vector2(Mathf.Min(r.xMax,x+len),y),1.4f,Alpha(accent,.84f));
        }
        void StatusTrace(VertexHelper v,Rect r)
        {
            // Status activity glyph, explicitly not an electrical waveform.
            var a=new Vector2(r.xMin,r.center.y);var b=new Vector2(r.xMax,r.center.y);Line(v,a,b,1,Alpha(accent,.23f));
            if(!valid)return;float x=motion?Mathf.Lerp(r.xMin+12,r.xMax-12,phase):r.center.x;
            for(int i=0;i<3;i++){float xx=x+(i-1)*6;Line(v,new Vector2(xx,r.center.y-3-i*2),new Vector2(xx,r.center.y+3+i*2),2,Alpha(accent,.8f));}
        }
        void Pulse(VertexHelper v,Rect r)
        { if(!motion)return;float x=Mathf.Lerp(r.xMin,r.xMax,phase);FillRect(v,new Rect(x-2,r.yMin,4,r.height),Alpha(accent,.12f)); }
    }
}
