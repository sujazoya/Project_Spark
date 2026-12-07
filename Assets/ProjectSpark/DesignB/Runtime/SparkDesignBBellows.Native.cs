using Unity.Profiling;
using UnityEngine;

namespace ProjectSpark.DesignB
{
    public sealed partial class SparkDesignBBellows
    {
        private const int MaximumJoints = 65;
        private const int MaximumDeployedFolds = 192;
        private const float DeploymentPitchRatio = .71f;
        private static readonly ProfilerMarker NativeMeshUpdate = new ProfilerMarker("Spark.DesignB.MeshUpdate");
        private readonly SparkDesignBFoldCalibration foldCalibration = new SparkDesignBFoldCalibration();
        private Vector3[] solvedPath, lastJoints;
        private float[] solvedLengths, deploymentLengths;
        private bool usesSolvedChain;
        private int previousJointCount, previousRingCount;

        public SparkDesignBMeridianChange MeridianChange { get; private set; }
        public float ShoulderSeamError { get; private set; }
        public float WristSeamError { get; private set; }
        public float MinimumBendRadius { get; private set; }
        public Renderer SleeveRenderer => visual;
        public bool UsesSolvedChain => usesSolvedChain;

        public void UseSolvedChain(Renderer[] armLinks)
        {
            RestoreLegacy();
            usesSolvedChain = true;
            legacyArmOnlyRenderers = armLinks;
            replaceLegacyVisuals = true;
            solvedPath = new Vector3[MaximumJoints * 6];
            solvedLengths = new float[solvedPath.Length];
            deploymentLengths = new float[solvedPath.Length];
            lastJoints = new Vector3[MaximumJoints];
            dirty = true;
        }

        public void RejectNativePose(string reason) => Fail(reason);

        public bool RefreshSolvedChain(Vector3[] joints, int count)
        {
            if (!usesSolvedChain || !isActiveAndEnabled) return false;
            using var measurement = NativeMeshUpdate.Auto();
            // The production presentation hides the original LOD bodies. Their real drivers still own motion.
            if (!rubberMaterial || !shoulder || !elbow || !wrist || joints == null ||
                count < 3 || count > MaximumJoints || count > joints.Length || legacyArmOnlyRenderers.Length == 0)
            {
                Fail("Original motion chain unavailable");
                return false;
            }

            Matrix4x4 matrix = transform.localToWorldMatrix;
            float determinant = matrix.determinant;
            if (!SparkDesignBGeometry.Finite(determinant) || determinant <= 1e-10f)
            {
                Fail("Visual parent has invalid scale");
                return false;
            }
            Vector3 up = shoulder.up, right = shoulder.right;
            activeRadialSegments = ChooseRadial((joints[0] + joints[count - 1]) * .5f);
            int settings = SettingsHash();
            bool same = !dirty && IsValid && mesh && visual && previousJointCount == count && settings == oldSettings &&
                allocatedRadial == activeRadialSegments && matrix.Equals(oldMatrix) && up.Equals(oldUp) && right.Equals(oldRight);
            for (int i = 0; same && i < count; i++) same = joints[i].Equals(lastJoints[i]);
            if (same) return CommitSolvedVisual();

            if (!SparkDesignBGeometry.TryNativePath(joints, count, solvedPath, solvedLengths,
                out int pathCount, out float length, out float minRadius, deploymentLengths, innerRadius))
            {
                Fail("Native chain cannot form a continuous sleeve");
                return false;
            }
            currentLength = length;
            MinimumBendRadius = minRadius;
            // The fixed contour pays out from the shoulder instead of stretching every fold over the full reach.
            float material = materialLengthPerFold;
            float pitch = material * DeploymentPitchRatio;
            if (!foldCalibration.Resolve(pitch, material, innerRadius, maximumFoldDepth, bendClearance) ||
                minRadius <= (innerRadius + maximumFoldDepth) * bendClearance)
            {
                Fail("Native bend is tighter than the sleeve clearance");
                return false;
            }
            float depth = foldCalibration.StraightDepth;
            currentDepth = depth;
            float deployedLength = deploymentLengths[pathCount - 1];
            bool bendPayout = deployedLength - length > .0001f && deployedLength <= pitch * MaximumDeployedFolds;
            int ringCount = Mathf.CeilToInt((bendPayout ? deployedLength : length) / pitch * SparkDesignBGeometry.SamplesPerFold - .001f) + 1;
            int maxRings = MaximumDeployedFolds * SparkDesignBGeometry.SamplesPerFold + 1;
            if (ringCount < 3 || ringCount > maxRings)
            {
                Fail("Native reach exceeds the visual sleeve deployment budget");
                return false;
            }

            EnsureNativeMesh(maxRings);
            int radial = activeRadialSegments;
            bool measureDeviation = measureMeridianDeviation || maximumMeridianDeviation > 0f;
            if (!SparkDesignBSurface.TryBuildMeasured(solvedPath, solvedLengths, length, innerRadius, depth, folds, radial,
                up, right, transform.worldToLocalMatrix, vertices, normals, tangents, material,
                out var change, out string reason, measureDeviation,
                pathCount, pitch, ringCount, maximumFoldDepth, foldCalibration, bendPayout ? deploymentLengths : null))
            {
                Fail(reason);
                return false;
            }
            MeridianChange = change;
            measuredMeridianDeviation = measureDeviation ? change.Peak : -1f;
            if (maximumMeridianDeviation > 0f && measuredMeridianDeviation > maximumMeridianDeviation)
            {
                Fail("Sleeve deformation exceeds its calibrated limit");
                return false;
            }

            int stride = radial + 1, vertexCount = ringCount * stride;
            bool contracting = ringCount < previousRingCount;
            int indexCount = (ringCount - 1) * radial * 6;
            // Unity validates each upload against the mesh's current buffers.
            // Shrink the index range first, and grow the vertex range first.
            if (contracting)
                mesh.SetIndices(indices, 0, indexCount, MeshTopology.Triangles, 0, false);
            mesh.SetVertices(vertices, 0, vertexCount);
            if (mesh.vertexCount != vertexCount)
            {
                Fail("Sleeve vertex upload failed");
                return false;
            }
            mesh.SetNormals(normals, 0, vertexCount);
            mesh.SetTangents(tangents, 0, vertexCount);
            if (ringCount != previousRingCount)
            {
                mesh.SetUVs(0, uv, 0, vertexCount);
                if (!contracting)
                    mesh.SetIndices(indices, 0, indexCount, MeshTopology.Triangles, 0, false);
                previousRingCount = ringCount;
            }
            mesh.RecalculateBounds();
            ShoulderSeamError = SeamError(0, joints[0]);
            WristSeamError = SeamError((ringCount - 1) * stride, joints[count - 1]);
            System.Array.Copy(joints, lastJoints, count);
            previousJointCount = count;
            oldMatrix = matrix;
            oldUp = up;
            oldRight = right;
            oldSettings = settings;
            dirty = false;
            return CommitSolvedVisual();

            float SeamError(int first, Vector3 anchor)
            {
                Vector3 midpoint = Vector3.zero;
                for (int i = 0; i < radial; i++) midpoint += vertices[first + i];
                return Vector3.Distance(matrix.MultiplyPoint3x4(midpoint / radial), anchor);
            }
        }

        private bool CommitSolvedVisual()
        {
            if (rendererConflict || !SyncLegacy())
            {
                rendererConflict = true;
                Fail("Native link renderer ownership changed");
                return false;
            }
            if (visual.sharedMaterial != rubberMaterial) visual.sharedMaterial = rubberMaterial;
            visual.enabled = true;
            IsValid = true;
            status = "Valid native sleeve";
            return true;
        }

        private void EnsureNativeMesh(int maxRings)
        {
            if (!generated)
            {
                EnsureMesh();
                allocatedFolds = 0;
            }
            if (allocatedFolds == MaximumDeployedFolds && allocatedRadial == activeRadialSegments) return;
            allocatedFolds = MaximumDeployedFolds;
            allocatedRadial = activeRadialSegments;
            int radial = activeRadialSegments, stride = radial + 1;
            vertices = new Vector3[maxRings * stride];
            normals = new Vector3[vertices.Length];
            tangents = new Vector4[vertices.Length];
            uv = new Vector2[vertices.Length];
            indices = new int[(maxRings - 1) * radial * 6];
            SparkDesignBSurface.FillTopology(MaximumDeployedFolds, radial, uv, indices);
            mesh.Clear();
            mesh.indexFormat = vertices.Length > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            previousRingCount = 0;
        }
    }
}
