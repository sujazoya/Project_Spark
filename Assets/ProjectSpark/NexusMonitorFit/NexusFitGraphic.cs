using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ProjectSpark.Circuit;
namespace ProjectSpark.Gameplay
{
    // All geometry is monitor-local. No physics, solver or circuit mutation.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class NexusFitGraphic : MaskableGraphic
    {
        public int mode, instrument;
        public int channel = -1;
        public float value, displayValue, phase;
        public bool validValue;
        public Color accent = Color.cyan;
        public float[,] samples;
        public bool[] valid;
        public float[] times;
        public float historyRight, historySpan=30f, maxGap=.7f;
        public int head, count;
        public override Texture mainTexture => Texture2D.whiteTexture;
        static readonly Color[] ChannelColors = {new Color32(20,219,255,255),new Color32(172,92,255,255),new Color32(255,169,40,255)};
        readonly List<SparkTerminal> nodes = new List<SparkTerminal>(48);
        readonly List<Vector2Int> edges = new List<Vector2Int>(100);
        readonly List<bool> powered = new List<bool>(100);
        readonly Dictionary<SparkTerminal,int> index = new Dictionary<SparkTerminal,int>(48);
        readonly Vector2[] points = new Vector2[48];
        public void SetTopology(List<SparkCircuitConnection> data,bool fresh)
        {
            nodes.Clear(); edges.Clear(); powered.Clear(); index.Clear();
            foreach(var e in data)
            {
                if(!e.IsValid || edges.Count>=100) continue;
                int a=Node(e.A), b=Node(e.B); if(a<0 || b<0)continue;
                edges.Add(new Vector2Int(a,b));
                // Powered endpoints are not proof of current direction.
                powered.Add(fresh && e.A.IsPowered && e.B.IsPowered);
            }
            SetVerticesDirty();
        }
        public bool HasPoweredLinks => powered.Contains(true);
        int Node(SparkTerminal t){if(!t)return -1;int i;if(index.TryGetValue(t,out i))return i;if(nodes.Count>=48)return -1;i=nodes.Count;nodes.Add(t);index.Add(t,i);return i;}
        static Color Alpha(Color c,float a){c.a*=a;return c;}
        static void Quad(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color col){int i=vh.currentVertCount;vh.AddVert(a,col,Vector2.zero);vh.AddVert(b,col,Vector2.zero);vh.AddVert(c,col,Vector2.zero);vh.AddVert(d,col,Vector2.zero);vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);}
        static void GradientQuad(VertexHelper vh,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color ca,Color cb,Color cc,Color cd)
        {int i=vh.currentVertCount;vh.AddVert(a,ca,Vector2.zero);vh.AddVert(b,cb,Vector2.zero);vh.AddVert(c,cc,Vector2.zero);vh.AddVert(d,cd,Vector2.zero);vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);}
        static void SoftLine(VertexHelper vh,Vector2 a,Vector2 b,float width,float fringe,Color c)
        {Vector2 delta=b-a;if(delta.sqrMagnitude<.0001f)return;Vector2 n=new Vector2(-delta.y,delta.x).normalized;Vector2 inner=n*width*.5f,outer=n*(width*.5f+fringe);Color clear=Alpha(c,0);Quad(vh,a-inner,a+inner,b+inner,b-inner,c);GradientQuad(vh,a-outer,a-inner,b-inner,b-outer,clear,c,c,clear);GradientQuad(vh,a+inner,a+outer,b+outer,b+inner,c,clear,clear,c);}
        static void Line(VertexHelper vh,Vector2 a,Vector2 b,float width,Color col){Vector2 d=b-a;if(d.sqrMagnitude<.0001f)return;Vector2 n=new Vector2(-d.y,d.x).normalized*width*.5f;Quad(vh,a-n,a+n,b+n,b-n,col);}
        static void Fill(VertexHelper vh,Rect r,Color c){Quad(vh,new Vector2(r.xMin,r.yMin),new Vector2(r.xMin,r.yMax),new Vector2(r.xMax,r.yMax),new Vector2(r.xMax,r.yMin),c);}
        static Vector2 Polar(Vector2 center,float radius,float angle){float a=angle*Mathf.Deg2Rad;return center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius;}
        static void Arc(VertexHelper vh,Vector2 c,float r0,float r1,float a,float b,Color color){int steps=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(b-a)/5f));for(int j=0;j<steps;j++){float u=Mathf.Lerp(a,b,j/(float)steps),v=Mathf.Lerp(a,b,(j+1)/(float)steps);Quad(vh,Polar(c,r0,u),Polar(c,r1,u),Polar(c,r1,v),Polar(c,r0,v),color);}}
        static void Disk(VertexHelper vh,Vector2 c,float radius,Color col){Arc(vh,c,0,radius,0,360,col);}
        void Grid(VertexHelper vh,Rect r,int cols,int rows)
        {
            GradientQuad(vh,new Vector2(r.xMin,r.yMin),new Vector2(r.xMin,r.yMax),new Vector2(r.xMax,r.yMax),new Vector2(r.xMax,r.yMin),new Color(.008f,.025f,.065f,.98f),new Color(.018f,.065f,.12f,.98f),new Color(.018f,.065f,.12f,.98f),new Color(.008f,.025f,.065f,.98f));
            for(int i=0;i<=cols;i++){float x=Mathf.Lerp(r.xMin,r.xMax,i/(float)cols);Line(vh,new Vector2(x,r.yMin),new Vector2(x,r.yMax),i%5==0?1f:.65f,new Color(.10f,.48f,.74f,i%5==0?.30f:.11f));}
            for(int j=0;j<=rows;j++){float y=Mathf.Lerp(r.yMin,r.yMax,j/(float)rows);Line(vh,new Vector2(r.xMin,y),new Vector2(r.xMax,y),j==0||j==rows?1f:.65f,new Color(.10f,.48f,.74f,j==0||j==rows?.30f:.16f));}
        }
        void PanelEdges(VertexHelper vh,Rect r)
        {
            float x=r.xMin+17,y=r.yMax-6,w=r.width;
            SoftLine(vh,new Vector2(x,y),new Vector2(x+Mathf.Min(80,w*.23f),y),2.2f,3.2f,Alpha(color,.95f));
            SoftLine(vh,new Vector2(r.xMax-18,r.yMin+6),new Vector2(r.xMax-18-Mathf.Min(62,w*.18f),r.yMin+6),2f,3f,Alpha(color,.85f));
            SoftLine(vh,new Vector2(r.xMax-18,r.yMin+6),new Vector2(r.xMax-6,r.yMin+18),2f,2.7f,Alpha(color,.85f));

        }
        Vector2 ringCenter, ringRadii;
        Vector2 RingPoint(float r,float angle){float a=angle*Mathf.Deg2Rad;return ringCenter+new Vector2(Mathf.Cos(a)*ringRadii.x,Mathf.Sin(a)*ringRadii.y)*r;}
        void RingArc(VertexHelper vh,float r0,float r1,float a,float b,Color inner,Color outer)
        {int steps=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(b-a)/3));for(int j=0;j<steps;j++){float u=Mathf.Lerp(a,b,j/(float)steps),v=Mathf.Lerp(a,b,(j+1)/(float)steps);GradientQuad(vh,RingPoint(r0,u),RingPoint(r1,u),RingPoint(r1,v),RingPoint(r0,v),inner,outer,outer,inner);}}
        Color MetalLight(float angle,float inner)
        {
            float t=.5f+.5f*Mathf.Cos((angle-125f)*Mathf.Deg2Rad);
            return Color.Lerp(new Color(.018f,.047f,.095f,1),new Color(.45f,.64f,.82f,1),Mathf.Clamp01(t*inner));
        }
        void MachinedRing(VertexHelper vh,float r0,float r1,float inner,float outer)
        {
            for(int i=0;i<120;i++){
                float a=i*3,b=a+3;
                GradientQuad(vh,RingPoint(r0,a),RingPoint(r1,a),RingPoint(r1,b),RingPoint(r0,b),MetalLight(a,inner),MetalLight(a,outer),MetalLight(b,outer),MetalLight(b,inner));
            }
        }
        void Instrument(VertexHelper vh,Rect r)
        {
            // Use the actual transform scale to keep circular instruments circular.
            var ls=rectTransform.lossyScale;float sx=Mathf.Max(.00001f,Mathf.Abs(ls.x)),sy=Mathf.Max(.00001f,Mathf.Abs(ls.y));
            float rr=Mathf.Min(r.width*sx,r.height*sy)*.425f;ringCenter=r.center;ringRadii=new Vector2(rr/sx,rr/sy);Color col=color;
            Color dark=new Color(.004f,.013f,.032f,.99f),well=new Color(.025f,.075f,.15f,.99f);
            // Inset black well, broad metal flange, beveled inner rim, and antialiased light seal.
            RingArc(vh,0,1.13f,0,360,dark,well);
            RingArc(vh,1.09f,1.15f,0,360,new Color(.01f,.016f,.023f,.88f),Alpha(col,0));
            MachinedRing(vh,1.00f,1.10f,.70f,.24f);
            MachinedRing(vh,.94f,1.00f,.20f,.90f);
            RingArc(vh,.92f,.945f,0,360,Alpha(col,.65f),Alpha(col,.92f));
            RingArc(vh,1.10f,1.17f,0,360,Alpha(col,.32f),Alpha(col,0));
            RingArc(vh,.60f,.65f,0,360,Alpha(col,.38f),Alpha(col,.08f));
            for(int q=0;q<8;q++){float a=q*45+9;Color trim=q%3==0?new Color(1,.45f,.08f):col;RingArc(vh,1.015f,1.075f,a,a+17,Alpha(trim,.50f),Alpha(trim,.92f));}
            RingArc(vh,.52f,.64f,0,360,dark,well);
            RingArc(vh,.48f,.52f,0,360,Alpha(col,.05f),Alpha(col,.18f));
            // Radial instrument is a 270 degree scale; status and objective instruments are full circles.
            float start=instrument==0?225:90,sweep=instrument==0?270:360;int segments=instrument==0?27:36;
            float amount=validValue?Mathf.Clamp01(displayValue)*segments:0;
            for(int i=0;i<segments;i++){
                float a=start-i*sweep/segments,b=a-sweep/segments+2.0f;
                RingArc(vh,.66f,.90f,a,b,Alpha(col,.10f),Alpha(col,.25f));
                float fill=Mathf.Clamp01(amount-i);
                if(fill>0){
                    float end=Mathf.Lerp(a,b,fill);Color inner=Color.Lerp(col,Color.black,.18f),outer=Color.Lerp(col,Color.white,.26f);
                    RingArc(vh,.66f,.90f,a,end,Alpha(inner,.98f),Alpha(outer,.98f));
                    RingArc(vh,.90f,.96f,a,end,Alpha(col,.55f),Alpha(col,0));
                    RingArc(vh,.67f,.70f,a,end,Alpha(col,.35f),Alpha(Color.white,.48f));
                    RingArc(vh,.90f,.913f,a,end,Alpha(Color.white,.34f),Alpha(col,.50f));
                }
                if(i%3==0)SoftLine(vh,RingPoint(1.03f,a),RingPoint(1.105f,a),1.2f,.6f,Alpha(Color.Lerp(col,Color.white,.3f),.75f));
            }
            // Mechanical zero/end marks; light travel is ornamental, never a measured value.
            if(instrument==0){
                SoftLine(vh,RingPoint(.91f,start),RingPoint(1.15f,start),1.4f,.75f,Alpha(col,.7f));
                SoftLine(vh,RingPoint(.91f,start-sweep),RingPoint(1.15f,start-sweep),1.4f,.75f,Alpha(col,.7f));
                if(validValue){float a=start-sweep*Mathf.Clamp01(displayValue);SoftLine(vh,RingPoint(.50f,a),RingPoint(.88f,a),2f,1.6f,Alpha(Color.Lerp(col,Color.white,.5f),.90f));}
            }
            // Fixed engraved reference ticks are not telemetry.
            for(int j=0;j<36;j++){float a=90-j*10;SoftLine(vh,RingPoint(1.015f,a),RingPoint(j%3==0?1.09f:1.055f,a),j%3==0?1.1f:.65f,.55f,new Color(.67f,.69f,.68f,.55f));}
        }
        bool InWindow(int i){return valid[i]&&times[i]>=historyRight-historySpan&&times[i]<=historyRight;}
        void Trend(VertexHelper vh,Rect r)
        {
            Grid(vh,r,15,5);if(samples==null||valid==null||times==null||count<1||historySpan<=0)return;
            int capacity=valid.Length;
            for(int k=0;k<3;k++){
                if(channel>=0&&channel!=k)continue;float lo=float.PositiveInfinity,hi=float.NegativeInfinity;
                for(int j=0;j<count;j++){int i=(head-count+j+capacity)%capacity;if(!InWindow(i))continue;float v=samples[k,i];lo=Mathf.Min(lo,v);hi=Mathf.Max(hi,v);}
                if(float.IsInfinity(lo))continue;float range=Mathf.Max(hi-lo,.000001f);Vector2 prev=Vector2.zero;bool was=false;int last=-1;
                for(int j=0;j<count;j++){
                    int i=(head-count+j+capacity)%capacity;if(!InWindow(i)){was=false;continue;}
                    float y=hi==lo?.5f:Mathf.Clamp01((samples[k,i]-lo)/range),x=Mathf.Clamp01(1-(historyRight-times[i])/historySpan);
                    Vector2 pt=new Vector2(Mathf.Lerp(r.xMin+3,r.xMax-3,x),Mathf.Lerp(r.yMin+5,r.yMax-5,y));Color c=ChannelColors[k];
                    if(was&&last>=0&&times[i]-times[last]<=maxGap){GradientQuad(vh,new Vector2(prev.x,r.yMin),prev,pt,new Vector2(pt.x,r.yMin),Alpha(c,0),Alpha(c,.16f),Alpha(c,.16f),Alpha(c,0));SoftLine(vh,prev,pt,4.8f,4.2f,Alpha(c,.12f));SoftLine(vh,prev,pt,2.2f,1.8f,Alpha(c,.98f));}
                    prev=pt;was=true;last=i;
                }
                if(last>=0){Disk(vh,prev,5,Alpha(ChannelColors[k],.15f));Disk(vh,prev,2.3f,ChannelColors[k]);}
            }
        }
        void Circuit(VertexHelper vh,Rect r)
        {
            Grid(vh,r,14,5);int n=nodes.Count;if(n==0)return;
            // Map actual terminal positions onto the two largest world-space axes.
            // This is explicitly a projected topology view, not a simulated schematic.
            Vector3 lo=new Vector3(float.PositiveInfinity,float.PositiveInfinity,float.PositiveInfinity),hi=-lo;
            for(int i=0;i<n;i++)if(nodes[i]){var p=nodes[i].transform.position;lo=Vector3.Min(lo,p);hi=Vector3.Max(hi,p);}
            if(float.IsInfinity(lo.x))return;
            Vector3 span=hi-lo;int ax=span.x>=span.y&&span.x>=span.z?0:span.y>=span.z?1:2;int ay=ax==0?(span.y>=span.z?1:2):ax==1?(span.x>=span.z?0:2):(span.x>=span.y?0:1);
            for(int i=0;i<n;i++){if(!nodes[i]){points[i]=r.center;continue;}var p=nodes[i].transform.position;float x=span[ax]>.00001f?(p[ax]-lo[ax])/span[ax]:.5f,y=span[ay]>.00001f?(p[ay]-lo[ay])/span[ay]:.5f;points[i]=new Vector2(Mathf.Lerp(r.xMin+12,r.xMax-12,x),Mathf.Lerp(r.yMin+12,r.yMax-12,y));}
            for(int i=0;i<edges.Count;i++){var e=edges[i];if(!nodes[e.x]||!nodes[e.y])continue;Vector2 a=points[e.x],b=points[e.y];Color c=powered[i]?color:new Color(.37f,.55f,.65f,.8f);if(powered[i]){
                    SoftLine(vh,a,b,4f,1.8f,Alpha(c,.12f));SoftLine(vh,a,b,2.0f,.9f,c);
                    // Symmetric glow only: powered endpoints do not establish current direction.
                    float pulse=.25f+.20f*Mathf.Sin(phase*6.28318f);Vector2 mid=(a+b)*.5f;
                    SoftLine(vh,Vector2.Lerp(mid,a,pulse),Vector2.Lerp(mid,b,pulse),2.5f,2.8f,Alpha(Color.Lerp(c,Color.white,.4f),.75f));
                }else SoftLine(vh,a,b,1.6f,.9f,c);}
            for(int i=0;i<n;i++)if(nodes[i]){Disk(vh,points[i],5,Alpha(color,.16f));Disk(vh,points[i],2.7f,color);}
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();Rect r=rectTransform.rect;if(r.width<=0||r.height<=0)return;
            switch(mode){
                case 0: case 5:PanelEdges(vh,r);break;
                case 1:Instrument(vh,r);break;
                case 2:Trend(vh,r);break;
                case 3:Circuit(vh,r);break;
                case 4: // Actual voice amplitude, not invented frequency bins.
                    Grid(vh,r,16,4);Fill(vh,new Rect(r.xMin+3,r.center.y-8,(r.width-6)*Mathf.Clamp01(value),16),color);break;
                case 6:
                    Fill(vh,new Rect(r.xMin+2,r.yMin+2,r.width-4,r.height-4),Alpha(color,value>.5f?.9f:.06f));Line(vh,new Vector2(r.xMin+2,r.yMin+2),new Vector2(r.xMax-2,r.yMin+2),1.5f,Alpha(color,.75f));Line(vh,new Vector2(r.xMax-2,r.yMin+2),new Vector2(r.xMax-2,r.yMax-2),1.5f,Alpha(color,.75f));Line(vh,new Vector2(r.xMax-2,r.yMax-2),new Vector2(r.xMin+2,r.yMax-2),1.5f,Alpha(color,.75f));Line(vh,new Vector2(r.xMin+2,r.yMax-2),new Vector2(r.xMin+2,r.yMin+2),1.5f,Alpha(color,.75f));if(value>.5f){Line(vh,r.center+new Vector2(-6,0),r.center+new Vector2(-1,-5),2.5f,new Color(.015f,.11f,.08f));Line(vh,r.center+new Vector2(-1,-5),r.center+new Vector2(7,6),2.5f,new Color(.015f,.11f,.08f));}break;
                case 9:Quad(vh,new Vector2(r.xMin,r.yMin),new Vector2(r.xMax-5,r.yMax),new Vector2(r.xMax,r.yMax),new Vector2(r.xMin+5,r.yMin),color);break;
                case 7:Disk(vh,r.center,Mathf.Min(r.width,r.height)*.47f,Alpha(color,.09f));Arc(vh,r.center,Mathf.Min(r.width,r.height)*.32f,Mathf.Min(r.width,r.height)*.40f,0,360,Alpha(color,.65f));Disk(vh,r.center,Mathf.Min(r.width,r.height)*.21f,color);Disk(vh,r.center+new Vector2(-1.1f,1.1f),Mathf.Min(r.width,r.height)*.075f,Alpha(Color.white,.48f));break;
            }
        }
    }
}
