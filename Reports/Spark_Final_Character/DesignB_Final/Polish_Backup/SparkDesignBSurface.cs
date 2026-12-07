using UnityEngine;
namespace ProjectSpark.DesignB
{
    [System.Serializable]
    public struct SparkDesignBPoseSample
    {
        public float Length, BendRadius;
        public SparkDesignBPoseSample(float length,float radius){Length=length;BendRadius=radius;}
    }
    /// <summary>Shared allocation-free surface generator for native visual follower and isolated Editor preview.</summary>
    public static class SparkDesignBSurface
    {
        private static Vector3 Unit(Vector3 v)
        {
            float magnitude=v.magnitude;
            return SparkDesignBGeometry.Finite(magnitude)&&magnitude>1e-12f?v/magnitude:Vector3.zero;
        }
        public static bool TryBuild(Vector3[] path,float[] cumulative,float length,float inner,float depth,int folds,int radial,
            Vector3 up,Vector3 right,Matrix4x4 worldToMesh,Vector3[] vertices,Vector3[] normals,Vector4[] tangents,
            float material,out float deviation,out string reason,bool measureDeviation=true,
            int pathCount = 0, float deploymentPitch = 0f, int deployedRings = 0, float maximumFoldDepth = 0f)
        {
            deviation=0;reason="Invalid surface buffers or dimensions";
            if(folds<8||folds>96||radial<8||radial>32||!SparkDesignBGeometry.Finite(length)||length<=0||!SparkDesignBGeometry.Finite(inner)||inner<=0||!SparkDesignBGeometry.Finite(depth)||depth<0||!SparkDesignBGeometry.Finite(material)||material<=0)return false;
            bool deploying = deployedRings > 0;
            int rings=deploying ? deployedRings : folds*SparkDesignBGeometry.SamplesPerFold+1,stride=radial+1,count=rings*stride;
            if(path==null||cumulative==null||cumulative.Length!=path.Length||vertices==null||normals==null||tangents==null||vertices.Length<count||normals.Length<count||tangents.Length<count)return false;
            if (deploying && (pathCount < 2 || pathCount > path.Length || !(deploymentPitch > 0f) || rings < 3)) return false;
            float pitch=deploying ? deploymentPitch : length/folds,step=Mathf.Min(pitch*.15f,length*.01f);
            float contourRise = deploying ? Mathf.Sqrt(Mathf.Max(1e-8f, material*material-pitch*pitch)) : 0f;
            Vector3 tangent=Vector3.zero,normal=Vector3.zero;
            float angleStep=2f*Mathf.PI/radial,cosStep=Mathf.Cos(angleStep),sinStep=Mathf.Sin(angleStep);
            for(int i=0;i<rings;i++)
            {
                // Anchor fold phase at the wrist. New material enters at the shoulder seam.
                float d=deploying ? (i == 0 ? 0f : Mathf.Max(0f,length-(rings-1-i)*pitch/SparkDesignBGeometry.SamplesPerFold)) : length*i/(rings-1);
                Vector3 center=SparkDesignBGeometry.Sample(path,cumulative,d,pathCount);
                Vector3 next=Unit(SparkDesignBGeometry.Sample(path,cumulative,d+step,pathCount)-SparkDesignBGeometry.Sample(path,cumulative,d-step,pathCount));
                if(next.sqrMagnitude<.5f){reason="Degenerate centerline tangent";return false;}
                if(i==0){normal=Vector3.ProjectOnPlane(up,next).normalized;if(normal.sqrMagnitude<.5f)normal=Vector3.ProjectOnPlane(right,next).normalized;}
                else normal=Vector3.ProjectOnPlane(Quaternion.FromToRotation(tangent,next)*normal,next).normalized;
                if(normal.sqrMagnitude<.5f){reason="Degenerate transport frame";return false;}
                tangent=next;Vector3 binormal=Vector3.Cross(tangent,normal).normalized;
                float fold = deploying ? SparkDesignBGeometry.Profile(rings-1-i)*Mathf.SmoothStep(0f,1f,d/(pitch*.5f)) : SparkDesignBGeometry.Profile(i);
                Vector3 curvature = Vector3.zero;
                if (deploying && fold > 0f)
                {
                    // Average across neighboring rings so a small native chord transition cannot crease a fold.
                    float window = pitch*.75f;
                    var behind = Unit(center-SparkDesignBGeometry.Sample(path,cumulative,d-window,pathCount));
                    var ahead = Unit(SparkDesignBGeometry.Sample(path,cumulative,d+window,pathCount)-center);
                    if (behind.sqrMagnitude > .5f && ahead.sqrMagnitude > .5f)
                        curvature = (ahead-behind)/window;
                }
                float cosine=1f,sine=0f;
                for(int j=0;j<stride;j++)
                {
                    if(j==radial){cosine=1f;sine=0f;}
                    Vector3 outward = cosine*normal+sine*binormal;
                    float localDepth = depth;
                    if (deploying && maximumFoldDepth >= depth && curvature.sqrMagnitude > .0001f)
                    {
                        // On a bend the outer folds open and the inner folds store more contour.
                        float axial = Mathf.Clamp(pitch*(1f-Vector3.Dot(curvature,outward)*inner), pitch*.65f, material*.98f);
                        float rise = Mathf.Sqrt(material*material-axial*axial);
                        localDepth = Mathf.Clamp(depth*Mathf.Lerp(1f,rise/contourRise,.72f), depth*.55f, maximumFoldDepth);
                    }
                    Vector3 v=worldToMesh.MultiplyPoint3x4(center+(inner+localDepth*fold)*outward);
                    if(!SparkDesignBGeometry.Finite(v)){reason="Nonfinite surface vertex";return false;}
                    vertices[i*stride+j]=v;
                    float nextCos=cosine*cosStep-sine*sinStep;sine=sine*cosStep+cosine*sinStep;cosine=nextCos;
                }
            }
            for(int i=0;i<rings;i++)for(int j=0;j<radial;j++)
            {
                Vector3 circum=vertices[i*stride+(j+1)%radial]-vertices[i*stride+(j+radial-1)%radial];
                Vector3 longitudinal=vertices[Mathf.Min(i+1,rings-1)*stride+j]-vertices[Mathf.Max(i-1,0)*stride+j];
                Vector3 n=Unit(Vector3.Cross(circum,longitudinal)),t=Unit(Vector3.ProjectOnPlane(circum,n));
                if(n.sqrMagnitude<.5f||t.sqrMagnitude<.5f){reason="Degenerate surface frame";return false;}
                int index=i*stride+j;normals[index]=n;tangents[index]=new Vector4(t.x,t.y,t.z,1f);
                if(j==0){normals[index+radial]=n;tangents[index+radial]=tangents[index];}
            }
            // Measure world-space meridian length for each fold and angular sample, not just centerline.
            // Curved bellows can compress/stretch the inner/outer meridians even when straight contour is fixed.
            if(!measureDeviation){deviation=-1f;reason="Valid surface (meridian diagnostics disabled)";return true;}
            Matrix4x4 toWorld=worldToMesh.inverse;
            int measuredFolds = deploying ? Mathf.Max(0,(rings-2)/SparkDesignBGeometry.SamplesPerFold-1) : folds;
            for(int j=0;j<radial;j++)for(int f=0;f<measuredFolds;f++)
            {
                float sum=0;int first=deploying ? rings-1-(f+1)*SparkDesignBGeometry.SamplesPerFold : f*SparkDesignBGeometry.SamplesPerFold;
                for(int k=first+1;k<=first+SparkDesignBGeometry.SamplesPerFold;k++)sum+=toWorld.MultiplyVector(vertices[k*stride+j]-vertices[(k-1)*stride+j]).magnitude;
                if(!SparkDesignBGeometry.Finite(sum)){reason="Nonfinite surface measurement";return false;}
                deviation=Mathf.Max(deviation,Mathf.Abs(sum/material-1f));
            }
            reason="Valid surface";return true;
        }
        public static void FillTopology(int folds,int radial,Vector2[] uv,int[] indices)
        {
            int rings=folds*SparkDesignBGeometry.SamplesPerFold+1,stride=radial+1;
            if(uv==null||indices==null||uv.Length!=rings*stride||indices.Length!=(rings-1)*radial*6)throw new System.ArgumentException("Surface topology buffer mismatch");
            for(int i=0;i<rings;i++)for(int j=0;j<stride;j++)uv[i*stride+j]=new Vector2((float)j/radial,(float)i/(rings-1));
            int k=0;
            for(int i=0;i<rings-1;i++)for(int j=0;j<radial;j++)
            {int a=i*stride+j,b=a+1,c=a+stride,d=c+1;indices[k++]=a;indices[k++]=b;indices[k++]=c;indices[k++]=b;indices[k++]=d;indices[k++]=c;}
        }
    }
}
