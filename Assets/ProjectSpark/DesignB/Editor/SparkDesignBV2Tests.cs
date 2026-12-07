using System;
using UnityEditor;
using UnityEngine;
namespace ProjectSpark.DesignB.Editor
{
    public static class SparkDesignBV2Tests
    {
        [MenuItem("Project Spark/Design B/05 - Advanced Geometry Self-Test")]
        public static void Run()
        {
            int checks=0;
            void Check(bool ok,string name){if(!ok)throw new InvalidOperationException("Design B V2 FAIL: "+name);checks++;}
            var path=new Vector3[SparkDesignBGeometry.PathPoints];var lengths=new float[path.Length];
            Check(SparkDesignBGeometry.TryCircularPath(Vector3.zero,Vector3.right,Vector3.right+Vector3.up,.4f,path,lengths,out float arc,out float radius),"circular elbow");
            Check(Mathf.Abs(radius-.4f)<1e-5f,"constant radius");
            Check(Mathf.Abs(arc-(1.2f+.4f*Mathf.PI*.5f))<.0001f,"arc length");
            Check(Vector3.Distance(path[0],Vector3.zero)<1e-6f && Vector3.Distance(path[path.Length-1],Vector3.right+Vector3.up)<1e-6f,"endpoints");
            var poses=new[]{new SparkDesignBPoseSample(.4f,1f),new SparkDesignBPoseSample(.55f,.3f),new SparkDesignBPoseSample(.65f,1f)};
            Check(SparkDesignBGeometry.TryEnvelope(poses,24,.018f,.025f,1.5f,out float material,out float floor,out _),"sampled envelope");
            foreach(var pose in poses){float p=pose.Length/24;Check(p>=floor-1e-6f&&SparkDesignBGeometry.TryDepth(p,material,.025f,out _),"envelope includes sample");}
            Check(!SparkDesignBGeometry.TryEnvelope(new[]{new SparkDesignBPoseSample(.2f,.02f),new SparkDesignBPoseSample(1f,1f)},24,.018f,.025f,1.5f,out _,out _,out _),"tight bend rejected");
            Check(!SparkDesignBGeometry.TryEnvelope(new[]{new SparkDesignBPoseSample(.2f,1f),new SparkDesignBPoseSample(3f,1f)},24,.018f,.025f,1.5f,out _,out _,out _),"impossible envelope rejected");
            foreach(int radial in new[]{8,16,32})foreach(float len in new[]{.4f,.55f,.65f})
            {
                const int folds=24;int rings=folds*SparkDesignBGeometry.SamplesPerFold+1,stride=radial+1,count=rings*stride;
                var v=new Vector3[count];var n=new Vector3[count];var t=new Vector4[count];var uv=new Vector2[count];var idx=new int[(rings-1)*radial*6];
                Check(SparkDesignBGeometry.TryCircularPath(Vector3.zero,Vector3.right*len*.5f,Vector3.right*len,.4f,path,lengths,out float actual,out _),"straight path");
                Check(SparkDesignBGeometry.TryDepth(actual/folds,material,.025f,out float depth),"fold depth");
                Check(SparkDesignBSurface.TryBuild(path,lengths,actual,.018f,depth,folds,radial,Vector3.up,Vector3.forward,Matrix4x4.identity,v,n,t,material,out float deviation,out _),"surface build");
                Check(deviation<.0002f,"straight meridian contour");
                SparkDesignBSurface.FillTopology(folds,radial,uv,idx);
                for(int i=0;i<rings;i++)
                {
                    Check(v[i*stride]==v[i*stride+radial]&&n[i*stride]==n[i*stride+radial],"seam");
                    Check(Mathf.Abs(n[i*stride].magnitude-1f)<1e-5f,"normal");
                    Check(Mathf.Abs(Vector3.Dot(n[i*stride],new Vector3(t[i*stride].x,t[i*stride].y,t[i*stride].z)))<1e-4f,"tangent orthogonal");
                }
                foreach(int index in idx)if(index<0||index>=count)throw new InvalidOperationException("Topology index out of range");checks++;
            }
            // Curved fixture uses the identical surface builder used by the runtime follower.
            {
                const int f=24,r=24;int rings=f*SparkDesignBGeometry.SamplesPerFold+1,stride=r+1,count=rings*stride;
                Vector3 end=new Vector3(.325f,.325f,0);
                Check(SparkDesignBGeometry.TryCircularPath(Vector3.zero,Vector3.right*.325f,end,.45f,path,lengths,out float length,out float bendRadius),"curved path");
                Check(SparkDesignBGeometry.TryDepth(length/f,material,.025f,out float depth),"curved fold solve");
                Check(bendRadius>(.018f+depth)*1.5f,"curved clearance");
                var v=new Vector3[count];var n=new Vector3[count];var t=new Vector4[count];
                Check(SparkDesignBSurface.TryBuild(path,lengths,length,.018f,depth,f,r,Vector3.up,Vector3.forward,Matrix4x4.identity,v,n,t,material,out float strain,out _),"curved surface");
                Check(SparkDesignBGeometry.Finite(strain)&&strain>0f,"curved meridian diagnostic");
                Vector3 a=Vector3.zero,b=Vector3.zero;
                for(int j=0;j<r;j++){a+=v[j];b+=v[(rings-1)*stride+j];}
                Check((a/r).magnitude<.00001f&&Vector3.Distance(b/r,end)<.00001f,"end-ring center alignment");
                Check(SparkDesignBSurface.TryBuild(path,lengths,length,.018f,depth,f,r,Vector3.up,Vector3.forward,Matrix4x4.identity,v,n,t,material,out float disabled,out _,false)&&disabled==-1f,"optional diagnostic bypass");
            }
            // A partial fold can arrive at the shoulder over a full native-length sleeve.
            {
                const float contour = .058f, pitch = contour*.71f, reach = 6f;
                const int radial = 12;
                int rings = Mathf.CeilToInt(reach/pitch*SparkDesignBGeometry.SamplesPerFold-.001f)+1;
                int vertices = rings*(radial+1);
                var v = new Vector3[vertices];
                var n = new Vector3[vertices];
                var t = new Vector4[vertices];
                Check(SparkDesignBGeometry.TryCircularPath(Vector3.zero, Vector3.right*3f, Vector3.right*reach,
                    .45f, path, lengths, out float actual, out _), "full-length deployment path");
                Check(SparkDesignBGeometry.TryDepth(pitch, contour, .024f, out float depth), "deployment contour");
                Check(SparkDesignBSurface.TryBuild(path, lengths, actual, .035f, depth, 24, radial, Vector3.up,
                    Vector3.forward, Matrix4x4.identity, v, n, t, contour, out float error, out _, true,
                    path.Length, pitch, rings, .024f) && error < .0003f, "full-length contour retained");
                Check(Mathf.Abs(v[0].x) < .00001f && Mathf.Abs(v[vertices-1].x-reach) < .00001f,
                    "full-length shoulder and wrist planes");
            }
            Debug.Log("[Design B V2] "+checks+" advanced geometry checks PASS. Native gameplay and visual certification remain separate.");
        }
    }
}
