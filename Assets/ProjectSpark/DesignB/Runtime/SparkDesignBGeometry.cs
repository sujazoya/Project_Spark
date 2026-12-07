using UnityEngine;

namespace ProjectSpark.DesignB
{
    /// <summary>World-space centerline and fixed discretized meridian-length fold model.</summary>
    public static class SparkDesignBGeometry
    {
        public const int SamplesPerFold = 8;
        public const int BendSamples = 40;
        internal const float MaximumBendPayout = .26f;
        public const int PathPoints = BendSamples + 3;
        public static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        public static bool Finite(Vector3 p) => Finite(p.x) && Finite(p.y) && Finite(p.z);
        private static readonly float[] FoldProfile = BuildFoldProfile();
        public static float Profile(int i) => FoldProfile[Mathf.Abs(i % SamplesPerFold)];

        private static float[] BuildFoldProfile()
        {
            var profile = new float[SamplesPerFold];
            for (int i = 0; i < profile.Length; i++)
                profile[i] = .5f - .5f * Mathf.Cos(2f * Mathf.PI * i / SamplesPerFold);
            return profile;
        }

        public static float FoldLength(float pitch, float depth)
        {
            float step = pitch / SamplesPerFold, length = 0f, prev = 0f;
            for (int i = 1; i <= SamplesPerFold; i++)
            {
                float y = Profile(i) * depth, dy = y - prev;
                length += Mathf.Sqrt(step * step + dy * dy);
                prev = y;
            }
            return length;
        }

        public static bool TryDepth(float pitch, float materialLength, float maxDepth, out float depth)
        {
            depth = 0f;
            if (!Finite(pitch) || !Finite(materialLength) || !Finite(maxDepth) || pitch <= 0f || maxDepth <= 0f || materialLength <= 0f) return false;
            if (pitch > materialLength + 1e-6f || FoldLength(pitch, maxDepth) < materialLength - 1e-6f) return false;
            float lo = 0f, hi = maxDepth;
            for (int i = 0; i < 24; i++)
            {
                float mid = (lo + hi) * .5f;
                if (FoldLength(pitch, mid) < materialLength) lo = mid; else hi = mid;
            }
            depth = (lo + hi) * .5f;
            return true;
        }

        public static float MinimumFeasiblePitch(float material,float depth,float floor)
        {
            if(!Finite(material)||!Finite(depth)||!Finite(floor)||material<=0||depth<=0||floor<=0||floor>material)return float.NaN;
            if(FoldLength(floor,depth)>=material)return floor;
            float lo=floor,hi=material;
            for(int i=0;i<28;i++){float mid=(lo+hi)*.5f;if(FoldLength(mid,depth)<material)lo=mid;else hi=mid;}
            return hi;
        }
        // Conservative envelope: one fixed fold contour for every sampled pose, with per-pose bend clearance.
        // Samples do not prove intervening poses, collision or native authorization.
        public static bool TryEnvelope(SparkDesignBPoseSample[] poses,int folds,float inner,float maxDepth,float clearance,out float material,out float pitch,out string reason)
        {
            material=0;pitch=0;reason="Invalid envelope inputs";
            if(poses==null||poses.Length<2||folds<8||folds>96||!Finite(inner)||!Finite(maxDepth)||!Finite(clearance)||inner<=0||maxDepth<=0||clearance<1.1f)return false;
            float longest=0,shortest=float.PositiveInfinity,upper=float.PositiveInfinity;
            foreach(var pose in poses)
            {
                if(!Finite(pose.Length)||pose.Length<=0||float.IsNaN(pose.BendRadius)||pose.BendRadius<=0){reason="Invalid pose sample";return false;}
                float p=pose.Length/folds,cap=Mathf.Min(maxDepth,pose.BendRadius/clearance-inner);
                if(cap<=0){reason="A sampled bend cannot fit the base radius";return false;}
                longest=Mathf.Max(longest,p);shortest=Mathf.Min(shortest,p);upper=Mathf.Min(upper,FoldLength(p,cap));
            }
            // Keep a small positive fold depth at maximum recorded extension when feasible.
            if(upper<longest){reason="No common fold contour fits sampled travel; change fold count/radius/depth or review native reach";return false;}
            material=longest+(upper-longest)*.2f;pitch=shortest;
            foreach(var pose in poses)
            {
                float p=pose.Length/folds,cap=Mathf.Min(maxDepth,pose.BendRadius/clearance-inner);
                if(!TryDepth(p,material,cap,out _)){reason="Envelope numerical validation failed";material=0;pitch=0;return false;}
            }
            reason="Envelope calibrated for "+poses.Length+" captured poses only; native limits unchanged";return true;
        }

        // Rounded polyline: shoulder -> tangent point -> quadratic elbow -> tangent point -> wrist.
        // Returns a sampled arc-length table. No transform is moved or scaled.
        public static bool TryPath(Vector3 a, Vector3 b, Vector3 c, float rounding, Vector3[] path, float[] cumulative, out float length, out float minRadius)
        {
            length = 0f; minRadius = float.PositiveInfinity;
            if (path == null || cumulative == null || path.Length != PathPoints || cumulative.Length != PathPoints || !Finite(a) || !Finite(b) || !Finite(c) || !Finite(rounding)) return false;
            float ab = Vector3.Distance(a,b), bc = Vector3.Distance(b,c);
            if (ab < 1e-4f || bc < 1e-4f) return false;
            Vector3 u = (b-a)/ab, v = (c-b)/bc;
            if (Vector3.Dot(u,v) < -.97f) return false;
            float cut = Mathf.Min(ab,bc) * Mathf.Clamp(rounding,.05f,.45f);
            Vector3 p = b-u*cut, q = b+v*cut;
            path[0]=a;
            for (int i=0;i<=BendSamples;i++)
            {
                float t=(float)i/BendSamples, s=1f-t;
                path[i+1]=s*s*p+2f*s*t*b+t*t*q;
                // Exact local curvature of quadratic at each sampled parameter.
                Vector3 d=2f*(s*(b-p)+t*(q-b)), dd=2f*(q-2f*b+p);
                float cross=Vector3.Cross(d,dd).magnitude;
                if(cross>1e-10f) minRadius=Mathf.Min(minRadius,d.magnitude*d.sqrMagnitude/cross);
            }
            path[PathPoints-1]=c;
            cumulative[0]=0f;
            for(int i=1;i<PathPoints;i++) { length+=Vector3.Distance(path[i-1],path[i]); cumulative[i]=length; }
            return Finite(length) && length>1e-4f;
        }

        // Circular elbow: constant bend radius, tangent joins to both straight segments.
        public static bool TryCircularPath(Vector3 a,Vector3 b,Vector3 c,float rounding,Vector3[] path,float[] cumulative,out float length,out float minRadius)
        {
            length=0;minRadius=float.PositiveInfinity;
            if(!TryPath(a,b,c,rounding,path,cumulative,out length,out minRadius))return false;
            float ab=Vector3.Distance(a,b),bc=Vector3.Distance(b,c);
            Vector3 u=(b-a)/ab,v=(c-b)/bc;
            float dot=Mathf.Clamp(Vector3.Dot(u,v),-1f,1f),theta=Mathf.Acos(dot);
            if(theta<.005f)return true;
            float cut=Mathf.Min(ab,bc)*Mathf.Clamp(rounding,.05f,.45f);
            float radius=cut/Mathf.Tan(theta*.5f);
            Vector3 n=(v-u*dot).normalized,p=b-u*cut,q=b+v*cut,center=p+n*radius;
            if(!Finite(radius)||radius<=0||n.sqrMagnitude<.5f)return false;
            path[0]=a;path[1]=p;path[BendSamples+1]=q;path[PathPoints-1]=c;
            for(int i=1;i<BendSamples;i++){float angle=theta*i/BendSamples;path[i+1]=center+radius*(u*Mathf.Sin(angle)-n*Mathf.Cos(angle));}
            length=0;cumulative[0]=0;minRadius=radius;
            for(int i=1;i<PathPoints;i++){length+=Vector3.Distance(path[i-1],path[i]);cumulative[i]=length;}
            return Finite(length)&&length>1e-4f;
        }

        public static Vector3 Sample(Vector3[] path, float[] cumulative, float distance, int pointCount = 0)
        {
            int lo=0,hi=(pointCount == 0 ? path.Length : pointCount)-1;
            distance=Mathf.Clamp(distance,0f,cumulative[hi]);
            while(hi-lo>1) { int mid=(hi+lo)/2; if(cumulative[mid]<distance) lo=mid; else hi=mid; }
            float delta=cumulative[hi]-cumulative[lo];
            return Vector3.LerpUnclamped(path[lo],path[hi],delta>1e-8f?(distance-cumulative[lo])/delta:0f);
        }

        // Fillet the already solved native points. Adjacent fillets use less than one complete link.
        internal static bool TryNativePath(Vector3[] joints, int count, Vector3[] path, float[] cumulative,
            out int points, out float length, out float minimumRadius, float[] deploymentLengths = null, float payoutRadius = 0f)
        {
            points = 0;
            length = 0f;
            minimumRadius = float.PositiveInfinity;
            const int arcSegments = 5;
            if (count < 2 || count > joints.Length || path.Length < (count - 2) * (arcSegments + 1) + 2)
                return false;
            for (int i = 0; i < count; i++)
                if (!Finite(joints[i])) return false;
            if (deploymentLengths != null && deploymentLengths.Length != path.Length) return false;
            path[points++] = joints[0];
            if (deploymentLengths != null) deploymentLengths[0] = 0f;
            for (int i = 1; i < count - 1; i++)
            {
                Vector3 incoming = joints[i] - joints[i - 1];
                Vector3 outgoing = joints[i + 1] - joints[i];
                float firstLength = incoming.magnitude, secondLength = outgoing.magnitude;
                if (firstLength < .0001f || secondLength < .0001f) return false;
                var first = incoming / firstLength;
                var second = outgoing / secondLength;
                float cosine = Mathf.Clamp(Vector3.Dot(first, second), -1f, 1f);
                if (cosine > .9999f)
                {
                    if (deploymentLengths != null) deploymentLengths[points] = 0f;
                    path[points++] = joints[i];
                    continue;
                }
                if (cosine < -.97f) return false;
                float angle = Mathf.Acos(cosine);
                float cut = Mathf.Min(firstLength, secondLength) * .46f;
                float radius = cut / Mathf.Tan(angle * .5f);
                var normal = (second - first * cosine).normalized;
                var center = joints[i] - first * cut + normal * radius;
                minimumRadius = Mathf.Min(minimumRadius, radius);
                for (int step = 0; step <= arcSegments; step++)
                {
                    float t = angle * step / arcSegments;
                    if (deploymentLengths != null)
                    {
                        // Let additional folds deploy into the arc where the outside contour needs them.
                        float reserve = Mathf.Clamp(payoutRadius / radius - .16f, 0f, MaximumBendPayout);
                        float ramp = step == 0 ? 0f : step == 1 || step == arcSegments ? .75f : 1f;
                        deploymentLengths[points] = reserve * ramp;
                    }
                    path[points++] = center + radius * (first * Mathf.Sin(t) - normal * Mathf.Cos(t));
                }
            }
            if (deploymentLengths != null) deploymentLengths[points] = 0f;
            path[points++] = joints[count - 1];
            cumulative[0] = 0f;
            float materialDistance = 0f;
            for (int i = 1; i < points; i++)
            {
                float segment = Vector3.Distance(path[i - 1], path[i]);
                cumulative[i] = length += segment;
                if (deploymentLengths != null)
                    deploymentLengths[i] = materialDistance += segment * (1f + deploymentLengths[i]);
            }
            return Finite(length) && length > .0001f;
        }
    }
}
