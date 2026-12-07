using UnityEngine;
namespace ProjectSpark.DesignB
{
    [System.Serializable]
    public struct SparkDesignBPoseSample
    {
        public float Length, BendRadius;
        public SparkDesignBPoseSample(float length,float radius){Length=length;BendRadius=radius;}
    }
    public struct SparkDesignBMeridianChange
    {
        public float Extension { get; internal set; }
        public float Compression { get; internal set; }
        public float Peak => Mathf.Max(Extension, Compression);
    }

    // Fixed-contour geometry for a fold on a circular arc. The signed curvature is positive
    // on the inner meridian. Interpolate the calibrated depths in the per-vertex loop.
    internal sealed class SparkDesignBFoldCalibration
    {
        private const int Samples = 65;
        private const int PitchSamples = 9;
        private const float MinimumPitchScale = 1f / (1f + SparkDesignBGeometry.MaximumBendPayout);
        private readonly float[] depths = new float[Samples * PitchSamples];
        private float pitch, material, radius, maximumDepth, curvatureLimit;

        internal float StraightDepth { get; private set; }

        internal bool Resolve(float pitch, float material, float radius, float maximumDepth, float clearance)
        {
            float limit = 1f / ((radius + maximumDepth) * clearance);
            if (this.pitch == pitch && this.material == material && this.radius == radius &&
                this.maximumDepth == maximumDepth && curvatureLimit == limit) return true;
            if (!SparkDesignBGeometry.TryDepth(pitch, material, maximumDepth, out float straightDepth)) return false;
            this.pitch = pitch;
            this.material = material;
            this.radius = radius;
            this.maximumDepth = maximumDepth;
            curvatureLimit = limit;
            StraightDepth = straightDepth;
            const int middle = Samples / 2;
            for (int band = 0; band < PitchSamples; band++)
            {
                float bandPitch = pitch * Mathf.Lerp(MinimumPitchScale, 1f, band / (float)(PitchSamples - 1));
                for (int i = 0; i < Samples; i++)
                {
                    if (i == middle && band == PitchSamples - 1)
                    {
                        depths[band * Samples + i] = straightDepth;
                        continue;
                    }
                    float curvature = (i - middle) * (limit / middle);
                    float step = bandPitch / SparkDesignBGeometry.SamplesPerFold;
                    float arc = curvature * step * .5f;
                    float chord = Mathf.Abs(arc) > 1e-5f ? step * Mathf.Sin(arc) / arc : step;
                    float low = straightDepth * .55f;
                    float high = maximumDepth;
                    for (int iteration = 0; iteration < 15; iteration++)
                    {
                        float depth = (low + high) * .5f;
                        float sum = 0f, previous = radius;
                        for (int ring = 1; ring <= SparkDesignBGeometry.SamplesPerFold; ring++)
                        {
                            float current = radius + SparkDesignBGeometry.Profile(ring) * depth;
                            float rise = current - previous;
                            sum += Mathf.Sqrt(rise * rise + chord * chord * (1f - curvature * current) * (1f - curvature * previous));
                            previous = current;
                        }
                        if (sum < material) low = depth;
                        else high = depth;
                    }
                    depths[band * Samples + i] = (low + high) * .5f;
                }
            }
            return true;
        }

        internal float Depth(float curvature, float physicalPitch)
        {
            const int middle = Samples / 2;
            float index = Mathf.Clamp(curvature * (middle / curvatureLimit) + middle, 0f, Samples - 1f);
            int lower = Mathf.Min((int)index, Samples - 2);
            float band = Mathf.Clamp01((physicalPitch / pitch - MinimumPitchScale) / (1f - MinimumPitchScale)) * (PitchSamples - 1);
            int lowerBand = Mathf.Min((int)band, PitchSamples - 2);
            int element = lowerBand * Samples + lower;
            float first = Mathf.LerpUnclamped(depths[element], depths[element + 1], index - lower);
            float second = Mathf.LerpUnclamped(depths[element + Samples], depths[element + Samples + 1], index - lower);
            return Mathf.LerpUnclamped(first, second, band - lowerBand);
        }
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
            bool valid = TryBuildMeasured(path, cumulative, length, inner, depth, folds, radial, up, right,
                worldToMesh, vertices, normals, tangents, material, out var change, out reason, measureDeviation,
                pathCount, deploymentPitch, deployedRings, maximumFoldDepth);
            deviation = measureDeviation ? change.Peak : -1f;
            return valid;
        }

        internal static bool TryBuildMeasured(Vector3[] path, float[] cumulative, float length, float inner, float depth,
            int folds, int radial, Vector3 up, Vector3 right, Matrix4x4 worldToMesh, Vector3[] vertices,
            Vector3[] normals, Vector4[] tangents, float material, out SparkDesignBMeridianChange change,
            out string reason, bool measureDeviation, int pathCount, float deploymentPitch,
            int deployedRings, float maximumFoldDepth, SparkDesignBFoldCalibration calibration = null, float[] deploymentDistances = null)
        {
            change = default;
            reason="Invalid surface buffers or dimensions";
            if(folds<8||folds>96||radial<8||radial>32||!SparkDesignBGeometry.Finite(length)||length<=0||!SparkDesignBGeometry.Finite(inner)||inner<=0||!SparkDesignBGeometry.Finite(depth)||depth<0||!SparkDesignBGeometry.Finite(material)||material<=0)return false;
            bool deploying = deployedRings > 0;
            int rings=deploying ? deployedRings : folds*SparkDesignBGeometry.SamplesPerFold+1,stride=radial+1,count=rings*stride;
            if(path==null||cumulative==null||cumulative.Length!=path.Length||vertices==null||normals==null||tangents==null||vertices.Length<count||normals.Length<count||tangents.Length<count)return false;
            if (deploying && (pathCount < 2 || pathCount > path.Length || !(deploymentPitch > 0f) || rings < 3)) return false;
            float pitch=deploying ? deploymentPitch : length/folds,step=Mathf.Min(pitch*.15f,length*.01f);
            float contourRise = deploying ? Mathf.Sqrt(Mathf.Max(1e-8f, material*material-pitch*pitch)) : 0f;
            Vector3 tangent=Vector3.zero,normal=Vector3.zero;
            float angleStep=2f*Mathf.PI/radial,cosStep=Mathf.Cos(angleStep),sinStep=Mathf.Sin(angleStep);
            int lastFold = -1;
            float actualPitch = pitch;
            float materialDistance = deploymentDistances != null ? deploymentDistances[pathCount - 1] : length;
            Vector3 calibratedCurvature = Vector3.zero;
            for(int i=0;i<rings;i++)
            {
                // Anchor fold phase at the wrist. New material enters at the shoulder seam.
                float d=deploying ? (i == 0 ? 0f : DistanceOnChain(materialDistance-(rings-1-i)*pitch/SparkDesignBGeometry.SamplesPerFold)) : length*i/(rings-1);
                Vector3 center=SparkDesignBGeometry.Sample(path,cumulative,d,pathCount);
                Vector3 next=Unit(SparkDesignBGeometry.Sample(path,cumulative,d+step,pathCount)-SparkDesignBGeometry.Sample(path,cumulative,d-step,pathCount));
                if(next.sqrMagnitude<.5f){reason="Degenerate centerline tangent";return false;}
                if(i==0){normal=Vector3.ProjectOnPlane(up,next).normalized;if(normal.sqrMagnitude<.5f)normal=Vector3.ProjectOnPlane(right,next).normalized;}
                else
                {
                    if (Vector3.Dot(tangent, next) < .999999f)
                        normal = Quaternion.FromToRotation(tangent, next) * normal;
                    normal = Unit(Vector3.ProjectOnPlane(normal, next));
                }
                if(normal.sqrMagnitude<.5f){reason="Degenerate transport frame";return false;}
                tangent=next;Vector3 binormal=Vector3.Cross(tangent,normal).normalized;
                float fold = deploying ? SparkDesignBGeometry.Profile(rings-1-i)*Mathf.SmoothStep(0f,1f,d/(pitch*.5f)) : SparkDesignBGeometry.Profile(i);
                Vector3 curvature = Vector3.zero;
                if (deploying && fold > 0f)
                {
                    // Solve the meridian around the center of a complete fold. A shared fold depth
                    // avoids shearing its sides when the source chain crosses a native joint.
                    if (calibration == null)
                        curvature = CurvatureAt(d, pitch * .75f, center);
                    else
                    {
                        int foldIndex = (rings - 1 - i) / SparkDesignBGeometry.SamplesPerFold;
                        if (foldIndex != lastFold)
                        {
                            float materialStart = materialDistance - (foldIndex + 1) * pitch;
                            float first = DistanceOnChain(materialStart);
                            float last = DistanceOnChain(materialStart + pitch);
                            actualPitch = materialStart < 0f ? pitch : Mathf.Max(last - first, pitch / (1f + SparkDesignBGeometry.MaximumBendPayout));
                            float middle = (first + last) * .5f;
                            calibratedCurvature = CurvatureAt(middle, actualPitch * .6f,
                                SparkDesignBGeometry.Sample(path, cumulative, middle, pathCount));
                            lastFold = foldIndex;
                        }
                        curvature = calibratedCurvature;
                    }
                }
                bool compensate = deploying && maximumFoldDepth >= depth &&
                    (curvature.sqrMagnitude > .0001f || (calibration != null && actualPitch < pitch * .999f));
                float cosine=1f,sine=0f;
                for(int j=0;j<stride;j++)
                {
                    if(j==radial){cosine=1f;sine=0f;}
                    Vector3 outward = cosine*normal+sine*binormal;
                    float localDepth = depth;
                    if (compensate)
                    {
                        float signedCurvature = Vector3.Dot(curvature, outward);
                        if (calibration != null) localDepth = calibration.Depth(signedCurvature, actualPitch);
                        else
                        {
                            float axial = Mathf.Clamp(pitch * (1f - signedCurvature * inner), pitch * .65f, material * .98f);
                            float rise = Mathf.Sqrt(material * material - axial * axial);
                            localDepth = Mathf.Clamp(depth * Mathf.Lerp(1f, rise / contourRise, .72f), depth * .55f, maximumFoldDepth);
                        }
                    }
                    Vector3 v=worldToMesh.MultiplyPoint3x4(center+(inner+localDepth*fold)*outward);
                    if(!SparkDesignBGeometry.Finite(v)){reason="Nonfinite surface vertex";return false;}
                    vertices[i*stride+j]=v;
                    float nextCos=cosine*cosStep-sine*sinStep;sine=sine*cosStep+cosine*sinStep;cosine=nextCos;
                }
            }
            for (int i = 0; i < rings; i++)
            {
                int row = i * stride;
                int before = Mathf.Max(0, row - stride);
                int after = Mathf.Min(row + stride, (rings - 1) * stride);
                for (int j = 0; j < radial; j++)
                {
                    int index = row + j;
                    Vector3 circum = vertices[index + 1] - vertices[j == 0 ? row + radial - 1 : index - 1];
                    Vector3 longitudinal = vertices[after + j] - vertices[before + j];
                    Vector3 n = Unit(Vector3.Cross(circum, longitudinal));
                    // The cross product is already orthogonal to the circumferential tangent.
                    Vector3 t = Unit(circum);
                    if (n.sqrMagnitude < .5f || t.sqrMagnitude < .5f) { reason = "Degenerate surface frame"; return false; }
                    normals[index] = n;
                    tangents[index] = new Vector4(t.x, t.y, t.z, 1f);
                }
                normals[row + radial] = normals[row];
                tangents[row + radial] = tangents[row];
            }
            // Measure world-space meridian length for each fold and angular sample, not just centerline.
            // Curved bellows can compress/stretch the inner/outer meridians even when straight contour is fixed.
            if(!measureDeviation){reason="Valid surface (meridian diagnostics disabled)";return true;}
            Matrix4x4 toWorld=worldToMesh.inverse;
            int measuredFolds = deploying ? Mathf.Max(0,(rings-2)/SparkDesignBGeometry.SamplesPerFold-1) : folds;
            for(int j=0;j<radial;j++)for(int f=0;f<measuredFolds;f++)
            {
                float sum=0;int first=deploying ? rings-1-(f+1)*SparkDesignBGeometry.SamplesPerFold : f*SparkDesignBGeometry.SamplesPerFold;
                for(int k=first+1;k<=first+SparkDesignBGeometry.SamplesPerFold;k++)sum+=toWorld.MultiplyVector(vertices[k*stride+j]-vertices[(k-1)*stride+j]).magnitude;
                if(!SparkDesignBGeometry.Finite(sum)){reason="Nonfinite surface measurement";return false;}
                float signedChange = sum / material - 1f;
                change.Extension = Mathf.Max(change.Extension, signedChange);
                change.Compression = Mathf.Max(change.Compression, -signedChange);
            }
            reason="Valid surface";return true;

            float DistanceOnChain(float unfolded)
            {
                if (deploymentDistances == null) return Mathf.Max(0f, unfolded);
                if (unfolded <= 0f) return 0f;
                int low = 0, high = pathCount - 1;
                if (unfolded >= deploymentDistances[high]) return cumulative[high];
                while (high - low > 1)
                {
                    int middle = (high + low) / 2;
                    if (deploymentDistances[middle] < unfolded) low = middle;
                    else high = middle;
                }
                float step = deploymentDistances[high] - deploymentDistances[low];
                float t = step > 1e-8f ? (unfolded - deploymentDistances[low]) / step : 0f;
                return Mathf.LerpUnclamped(cumulative[low], cumulative[high], t);
            }

            Vector3 CurvatureAt(float distance, float window, Vector3 middle)
            {
                Vector3 behind = Unit(middle - SparkDesignBGeometry.Sample(path, cumulative, distance - window, pathCount));
                Vector3 ahead = Unit(SparkDesignBGeometry.Sample(path, cumulative, distance + window, pathCount) - middle);
                return behind.sqrMagnitude > .5f && ahead.sqrMagnitude > .5f ? (ahead - behind) / window : Vector3.zero;
            }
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
