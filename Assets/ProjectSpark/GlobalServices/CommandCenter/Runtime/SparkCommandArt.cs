using UnityEngine;
using UnityEngine.UI;

namespace ProjectSpark.GlobalServices.CommandCenter
{
    public enum SparkCommandTheme { White, Red, Blue, Pink, Orange, Green }
    public enum SparkCommandArtKind { Grid, Frame, Icon, Instrument }
    public static class SparkCommandVisualRules
    {
        public static int Columns(float width) => width < 760f ? 3 : 6;
        public static float NavigationHeight(int columns) => columns == 6 ? 72f : 132f;
        public static Color Accent(SparkCommandTheme theme)
        {
            switch(theme){
                case SparkCommandTheme.White:return new Color32(224,240,250,255);
                case SparkCommandTheme.Red:return new Color32(255,102,117,255);
                case SparkCommandTheme.Pink:return new Color32(250,132,219,255);
                case SparkCommandTheme.Orange:return new Color32(255,179,91,255);
                case SparkCommandTheme.Green:return new Color32(113,231,172,255);
                default:return new Color32(105,222,255,255);
            }
        }
    }

    // Procedural Canvas geometry. No texture downloads, lights, post processing or per-frame rebuilds.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SparkCommandArt : MaskableGraphic
    {
        SparkCommandArtKind kind;
        int glyph;
        public void Configure(SparkCommandArtKind value, Color accent, int symbol)
        {kind=value;glyph=symbol;color=accent;raycastTarget=false;SetVerticesDirty();}
        public void SetAccent(Color value){if(color!=value)color=value;}
        static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
        {
            int n=vh.currentVertCount;
            vh.AddVert(a,col,Vector2.zero);vh.AddVert(b,col,Vector2.zero);vh.AddVert(c,col,Vector2.zero);vh.AddVert(d,col,Vector2.zero);
            vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n,n+2,n+3);
        }
        static void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color col)
        {
            Vector2 d=b-a;if(d.sqrMagnitude<.0001f)return;Vector2 p=new Vector2(-d.y,d.x).normalized*(width*.5f);
            Quad(vh,a-p,a+p,b+p,b-p,col);
        }
        static void Arc(VertexHelper vh,Vector2 c,float r,float from,float to,int count,float width,Color col)
        {
            for(int i=0;i<count;i++){
                float a=Mathf.Lerp(from,to,i/(float)count)*Mathf.Deg2Rad;
                float b=Mathf.Lerp(from,to,(i+1)/(float)count)*Mathf.Deg2Rad;
                Line(vh,c+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r,c+new Vector2(Mathf.Cos(b),Mathf.Sin(b))*r,width,col);
            }
        }
        void Symbol(VertexHelper v, Vector2 center,float s,Color col)
        {
            Vector2 P(float x,float y)=>center+new Vector2(x,y)*s;
            void L(float x,float y,float a,float b)=>Line(v,P(x,y),P(a,b),Mathf.Max(1.2f,s*.09f),col);
            void Box(float x,float y,float a,float b){L(x,y,a,y);L(a,y,a,b);L(a,b,x,b);L(x,b,x,y);}
            switch(glyph){
                case 0: // profile
                    Arc(v,P(0,.25f),s*.23f,0,360,18,s*.09f,col);Arc(v,P(0,-.50f),s*.50f,15,165,14,s*.09f,col);L(-.48f,-.40f,.48f,-.40f);break;
                case 1: // layers
                    for(int i=0;i<3;i++){float y=.30f-i*.28f;L(-.52f,y,0,y+.22f);L(0,y+.22f,.52f,y);L(.52f,y,0,y-.22f);L(0,y-.22f,-.52f,y);}break;
                case 2: // award
                    Arc(v,P(0,.12f),s*.35f,0,360,24,s*.09f,col);L(-.22f,-.14f,-.30f,-.55f);L(-.30f,-.55f,0,-.37f);L(0,-.37f,.30f,-.55f);L(.30f,-.55f,.22f,-.14f);Arc(v,P(0,.12f),s*.13f,0,360,12,s*.07f,col);break;
                case 3: // rankings
                    L(-.55f,-.48f,.55f,-.48f);Box(-.43f,-.42f,-.23f,-.08f);Box(-.10f,-.42f,.10f,.22f);Box(.23f,-.42f,.43f,.48f);break;
                case 4: // vault
                    for(int i=0;i<3;i++){float y=.35f-i*.32f;for(int n=0;n<20;n++){float a=n*18*Mathf.Deg2Rad,b=(n+1)*18*Mathf.Deg2Rad;L(Mathf.Cos(a)*.45f,y+Mathf.Sin(a)*.14f,Mathf.Cos(b)*.45f,y+Mathf.Sin(b)*.14f);}}L(-.45f,.35f,-.45f,-.29f);L(.45f,.35f,.45f,-.29f);break;
                default: // system
                    Arc(v,center,s*.40f,0,360,24,s*.09f,col);Arc(v,center,s*.15f,0,360,16,s*.08f,col);for(int i=0;i<8;i++){float a=i*45*Mathf.Deg2Rad;L(Mathf.Cos(a)*.39f,Mathf.Sin(a)*.39f,Mathf.Cos(a)*.55f,Mathf.Sin(a)*.55f);}break;
            }
        }
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();Rect r=GetPixelAdjustedRect();if(r.width<2||r.height<2)return;Color col=color;
            if(kind==SparkCommandArtKind.Grid){
                float step=Mathf.Max(40,Mathf.Max(r.width,r.height)/32f);Color faint=col;faint.a*=.45f;
                for(float x=r.xMin;x<r.xMax;x+=step)Line(v,new Vector2(x,r.yMin),new Vector2(x,r.yMax),.65f,faint);
                for(float y=r.yMin;y<r.yMax;y+=step)Line(v,new Vector2(r.xMin,y),new Vector2(r.xMax,y),.65f,faint);
                return;
            }
            if(kind==SparkCommandArtKind.Frame){
                float l=r.xMin+1,b=r.yMin+1,h=r.yMax-1,w=r.xMax-1;float cut=Mathf.Min(9,Mathf.Min(r.width,r.height)*.18f);Color faint=col;faint.a*=.4f;
                Line(v,new Vector2(l+cut,b),new Vector2(w-cut,b),1,faint);Line(v,new Vector2(l+cut,h),new Vector2(w-cut,h),1,faint);
                Line(v,new Vector2(l,b+cut),new Vector2(l,h-cut),1,faint);Line(v,new Vector2(w,b+cut),new Vector2(w,h-cut),1,faint);
                foreach(int x in new[]{-1,1})foreach(int y in new[]{-1,1}){Vector2 p=new Vector2(x<0?l:w,y<0?b:h);Line(v,p-new Vector2(x*cut,0),p-new Vector2(0,y*cut),1.5f,col);Line(v,p-new Vector2(x*cut,0),p-new Vector2(x*cut*2,0),1.5f,col);}
                return;
            }
            Vector2 c=r.center;float size=Mathf.Min(r.width,r.height);
            if(kind==SparkCommandArtKind.Instrument){float rad=size*.45f;Color faint=col;faint.a*=.30f;Arc(v,c,rad,0,360,48,1,faint);Arc(v,c,rad*.78f,0,360,48,1,faint);for(int i=0;i<8;i++){Arc(v,c,rad*.90f,i*45+4,i*45+32,6,1.6f,col);}for(int i=0;i<24;i++){float a=i*15*Mathf.Deg2Rad;Vector2 d=new Vector2(Mathf.Cos(a),Mathf.Sin(a));Line(v,c+d*rad*.97f,c+d*rad*.86f,1,faint);}Symbol(v,c,size*.54f,col);}
            else Symbol(v,c,size*.78f,col);
        }
    }
}
