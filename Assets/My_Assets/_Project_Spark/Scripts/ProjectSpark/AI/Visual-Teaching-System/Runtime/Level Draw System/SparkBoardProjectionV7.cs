using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectSpark.UI.VisualTeaching
{
    // Board plane is derived from native board substrate / route evidence, not movable inventory.
    internal sealed class SparkBoardProjectionV7
    {
        private readonly int u,v;
        private readonly Vector2 min,max;
        internal readonly bool substrate;
        internal float Aspect => (max.x-min.x)/(max.y-min.y);
        internal Rect Outline => new Rect(.10f,.10f,.80f,.80f);
        private SparkBoardProjectionV7(int u,int v,Vector2 min,Vector2 max,bool substrate)
        {this.u=u;this.v=v;this.min=min;this.max=max;this.substrate=substrate;}
        internal Vector2 Project(Vector3 world)
        {
            if(!SparkEngineeringVisualV6.Finite(world))return new Vector2(-10,-10);
            return new Vector2(.10f+.80f*(world[u]-min.x)/(max.x-min.x),.10f+.80f*(world[v]-min.y)/(max.y-min.y));
        }
        internal static bool Visible(Vector2 p,float margin=.015f)
            =>p.x>=margin&&p.x<=1-margin&&p.y>=margin&&p.y<=1-margin;
        internal static SparkBoardProjectionV7 Fit(IList<Vector3> source,bool substrate)
        {
            if(source==null||source.Count<3)return null;
            var lo=Vector3.one*float.PositiveInfinity;var hi=Vector3.one*float.NegativeInfinity;
            var samples=new List<float>[] {new List<float>(),new List<float>(),new List<float>()};
            foreach(var p in source)
            {
                if(!SparkEngineeringVisualV6.Finite(p))continue;
                for(int axis=0;axis<3;axis++)samples[axis].Add(p[axis]);
            }
            if(samples[0].Count<3)return null;
            // Isolated extreme samples are not allowed to flatten an otherwise real board.
            for(int axis=0;axis<3;axis++)
            {
                var s=samples[axis];s.Sort();int a=0,b=s.Count-1;
                if(!substrate&&s.Count>=12)
                {
                    int q=Mathf.Max(1,s.Count/10);
                    float inner=Mathf.Max(.00001f,s[b-q]-s[q]);
                    if(s[q]-s[0]>inner*3f)a=q;
                    if(s[b]-s[b-q]>inner*3f)b-=q;
                }
                lo[axis]=s[a];hi[axis]=s[b];
            }
            var span=hi-lo;
            // The native workbench is horizontal. Prefer XZ unless evidence is degenerate.
            int u=0,v=2;
            float horizontal=span.x*span.z;
            float xy=span.x*span.y,yz=span.y*span.z;
            if(horizontal<Mathf.Max(xy,yz)*.15f){if(xy>=yz)v=1;else {u=1;v=2;}}
            float w=span[u],h=span[v];
            if(w<=.00001f||h<=.00001f||Mathf.Min(w,h)/Mathf.Max(w,h)<.015f)return null;
            var pad=substrate?0f:.045f;
            return new SparkBoardProjectionV7(u,v,new Vector2(lo[u]-w*pad,lo[v]-h*pad),
                new Vector2(hi[u]+w*pad,hi[v]+h*pad),substrate);
        }
        internal static void AddBounds(List<Vector3> points,Bounds b)
        {
            if(!SparkEngineeringVisualV6.Finite(b.center)||!SparkEngineeringVisualV6.Finite(b.size)||b.size.sqrMagnitude<1e-10f)return;
            for(int i=0;i<8;i++)points.Add(new Vector3((i&1)==0?b.min.x:b.max.x,(i&2)==0?b.min.y:b.max.y,(i&4)==0?b.min.z:b.max.z));
        }
        public static string SelfTest()
        {
            var p=new List<Vector3>();
            AddBounds(p,new Bounds(new Vector3(10,5,-9),new Vector3(4,.05f,2)));
            var f=Fit(p,true);
            if(f==null||Mathf.Abs(f.Aspect-2)>.001f||Vector2.Distance(f.Project(new Vector3(10,5,-9)),new Vector2(.5f,.5f))>.001f)return "FAIL substrate frame";
            if(Visible(f.Project(new Vector3(100,5,-9))))return "FAIL exterior point was clamped";
            p.Clear();
            for(int x=0;x<5;x++)for(int z=0;z<5;z++)p.Add(new Vector3(x,0,z));
            p.Add(new Vector3(900,0,0));
            f=Fit(p,false);
            if(f==null||f.Aspect<.5f||f.Aspect>2f)return "FAIL isolated outlier";
            p.Clear();p.Add(Vector3.zero);p.Add(Vector3.right);p.Add(Vector3.right*2);
            if(Fit(p,false)!=null)return "FAIL degenerate board";
            return "PASS substrate aspect, origin offset, isolated outlier, exterior rejection and degenerate frame";
        }
    }
}
