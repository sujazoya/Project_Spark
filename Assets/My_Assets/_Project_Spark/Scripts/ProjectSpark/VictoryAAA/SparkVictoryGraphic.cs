using UnityEngine;
using UnityEngine.UI;

namespace ProjectSpark.Victory
{
    // Bounded, texture-free UI geometry. No particles, materials, or GameObjects created per win.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SparkVictoryGraphic : MaskableGraphic
    {
        public bool sealMode;
        public bool special, lowQuality;
        float phase, strength;
        static readonly Color Cyan = new Color(.14f,.87f,1f,1f);
        static readonly Color Gold = new Color(1f,.73f,.27f,1f);
        static readonly Color White = new Color(.88f,.99f,1f,1f);
        public void SetPhase(float t,float opacity)
        {
            phase = Mathf.Clamp01(t); strength = Mathf.Clamp01(opacity); SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            float s = Mathf.Min(rect.width, rect.height);
            if (s <= 0f || strength <= 0f) return;
            Vector2 c = rect.center;
            if (sealMode)
            {
                float r = s*.40f;
                Arc(vh,c,r,3f,0f,360f,lowQuality?32:64,Tint(Cyan,.25f));
                Arc(vh,c,r*.67f,2f,phase*90f,285f,lowQuality?24:48,Tint(Gold,.65f));
                if(special) Arc(vh,c,r*1.23f,4f,0f,360f,48,Tint(Gold,.75f));
                Arc(vh,c,r*.84f,6f,-90f,360f*Mathf.Clamp01(phase*3f+.05f),60,Tint(Cyan,.95f));
                for(int i=0;i<(lowQuality?18:36);i++)
                {
                    float a = (i*(lowQuality?20f:10f)+phase*25f)*Mathf.Deg2Rad;
                    Vector2 d = new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                    Line(vh,c+d*r*1.05f,c+d*r*1.14f,2f,Tint(i%3==0?Gold:Cyan,.7f));
                }
                Line(vh,c+new Vector2(-.19f,-.01f)*s,c+new Vector2(-.045f,-.15f)*s,9f,Tint(White,.97f));
                Line(vh,c+new Vector2(-.045f,-.15f)*s,c+new Vector2(.21f,.15f)*s,9f,Tint(White,.97f));
                return;
            }
            float fade = Mathf.Pow(1f-phase,1.5f)*strength;
            if (fade <= .002f) return;
            for(int j=0;j<(lowQuality?2:special?5:3);j++)
            {
                float radius = s*(.18f + phase*.75f + j*.11f);
                Arc(vh,c,radius,3f+j,phase*65f+j*120f,235f,lowQuality?26:52,Tint(j==1?Gold:Cyan,fade*.45f));
            }
            for(int i=0;i<(lowQuality?24:special?72:48);i++)
            {
                float a = (i*137.508f)*Mathf.Deg2Rad;
                Vector2 d = new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                float speed = .32f+(i%7)*.07f;
                Vector2 p = c+d*s*(.14f+phase*speed);
                float len = 7f+(i%5)*4f;
                Line(vh,p,p+d*len,2f+(i%3),Tint(i%4==0?Gold:Cyan,fade*.8f));
                if(!lowQuality && i%3==0) { Vector2 n=new Vector2(-d.y,d.x); Line(vh,p-n*3f,p+n*3f,2f,Tint(White,fade*.7f)); }
            }
        }
        Color32 Tint(Color value,float a) { value.a = Mathf.Clamp01(a*strength); return value; }
        static void Arc(VertexHelper vh,Vector2 c,float radius,float width,float start,float sweep,int steps,Color32 col)
        {
            Vector2 previous = c+Dir(start)*radius;
            for(int i=1;i<=steps;i++) { Vector2 next = c+Dir(start+sweep*i/steps)*radius; Line(vh,previous,next,width,col); previous=next; }
        }
        static Vector2 Dir(float angle) { float a=angle*Mathf.Deg2Rad; return new Vector2(Mathf.Cos(a),Mathf.Sin(a)); }
        static void Line(VertexHelper vh,Vector2 a,Vector2 b,float w,Color32 color)
        {
            Vector2 d=b-a; if(d.sqrMagnitude<.0001f) return;
            Vector2 n=new Vector2(-d.y,d.x).normalized*w*.5f;
            int start=vh.currentVertCount;
            Add(vh,a-n,color); Add(vh,a+n,color); Add(vh,b+n,color); Add(vh,b-n,color);
            vh.AddTriangle(start,start+1,start+2); vh.AddTriangle(start,start+2,start+3);
        }
        static void Add(VertexHelper vh,Vector2 p,Color32 color)
        {
            UIVertex v=UIVertex.simpleVert; v.position=new Vector3(p.x,p.y,0f); v.color=color; v.uv0=Vector2.zero; vh.AddVert(v);
        }
    }
}
