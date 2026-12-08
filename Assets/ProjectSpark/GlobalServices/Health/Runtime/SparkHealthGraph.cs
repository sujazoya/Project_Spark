using UnityEngine;
using UnityEngine.UI;
namespace ProjectSpark.GlobalServices.Health
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SparkHealthGraph : MaskableGraphic
    {
        public SparkHealthMonitor monitor;
        public void Refresh()=>SetVerticesDirty();
        void Line(VertexHelper vh,Vector2 a,Vector2 b,float width,Color tint){var delta=b-a;if(delta.sqrMagnitude<.0001f)return;var n=new Vector2(-delta.y,delta.x).normalized*width*.5f;int i=vh.currentVertCount;vh.AddVert(a-n,tint,Vector2.zero);vh.AddVert(a+n,tint,Vector2.zero);vh.AddVert(b+n,tint,Vector2.zero);vh.AddVert(b-n,tint,Vector2.zero);vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);}
        protected override void OnPopulateMesh(VertexHelper vh){vh.Clear();var r=rectTransform.rect;if(r.width<=0||r.height<=0)return;var grid=new Color(.14f,.29f,.36f,.8f);for(int i=0;i<=4;i++){float y=Mathf.Lerp(r.yMin,r.yMax,i/4f);Line(vh,new Vector2(r.xMin,y),new Vector2(r.xMax,y),1,grid);}for(int i=0;i<=10;i++){float x=Mathf.Lerp(r.xMin,r.xMax,i/10f);Line(vh,new Vector2(x,r.yMin),new Vector2(x,r.yMax),1,grid);}if(monitor==null||monitor.Archive.Count<2)return;int count=monitor.Archive.Count;float scale=50;for(int i=0;i<count;i++)scale=Mathf.Max(scale,(float)monitor.Archive.At(i).p95Ms);float threshold=1000f/Mathf.Clamp(monitor.targetFps,30,120);float ty=r.yMin+r.height*Mathf.Clamp01(threshold/scale);Line(vh,new Vector2(r.xMin,ty),new Vector2(r.xMax,ty),1,new Color(.9f,.68f,.35f,.8f));for(int i=1;i<count;i++){var a=monitor.Archive.At(i-1);var b=monitor.Archive.At(i);float xa=r.xMin+r.width*(i-1)/(count-1),xb=r.xMin+r.width*i/(count-1);Line(vh,new Vector2(xa,r.yMin+r.height*(float)a.p95Ms/scale),new Vector2(xb,r.yMin+r.height*(float)b.p95Ms/scale),2.5f,color);}}
    }
}
