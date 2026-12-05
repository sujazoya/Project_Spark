using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ProjectSpark.FlyingRoboReplacement;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectSpark.VisualV5.Editor
{
    public static partial class SparkHandRefinementV5Editor
    {
        private const string Cinematic = Root + "/Generated/Cinematic";
        internal const string CinematicReport = "Reports/Spark_Robot_AAA_V6";
        private const string RobotPrefab = "Assets/ProjectSpark/SparkV5/Pro/Generated/Spark AI.prefab";
        private const string V4 = "Assets/ProjectSpark/SparkVisualV4/Generated/";

        [MenuItem("Project Spark/Robot Visual V6/Bake cinematic visuals on Spark prefab")]
        private static void BakeFromMenu() => Debug.Log(BakeCinematicPrefab());

        internal static string BakeCinematicPrefab()
        {
            ProjectSpark.FinalCharacter.Editor.SparkFinalReleaseGate.RequireLegacyVisualBuilder();
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake the robot in Edit Mode.");
            string evidence = CinematicReport + "/Evidence";
            Directory.CreateDirectory(evidence);
            string backup = evidence + "/Spark AI.before-v6.prefab";
            if (!File.Exists(backup)) File.Copy(RobotPrefab, backup);

            var root = PrefabUtility.LoadPrefabContents(RobotPrefab);
            try
            {
                var rig = root.GetComponentsInChildren<SparkRobotVisualRig>(true).Single();
                if (!rig.HasCompleteModel) throw new InvalidOperationException("Missing original visual pivots.");
                var rr = rig.GetComponentsInChildren<MeshRenderer>(true).GroupBy(r => r.name)
                    .Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single());
                var oldParts = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/Geometry/HandRefinement.json");
                var data = JsonUtility.FromJson<Data>(oldParts.text);
                if (data.parts.Length != 64) throw new InvalidOperationException("The original hand mesh manifest changed.");
                if (!AssetDatabase.IsValidFolder(Cinematic)) AssetDatabase.CreateFolder(Root + "/Generated", "Cinematic");

                var pearl = Finish("Pearl", new Color32(227, 231, 235, 255), .31f, .59f);
                var titanium = Finish("Titanium", new Color32(148, 162, 178, 255), .74f, .66f);
                var graphite = Finish("Graphite", new Color32(32, 39, 50, 255), .48f, .54f);
                var core = Finish("Core", new Color32(52, 63, 77, 255), .62f, .49f);
                var grip = Finish("Grip", new Color32(47, 52, 59, 255), .08f, .33f);
                var cyan = Finish("Cyan", new Color32(18, 118, 163, 255), .36f, .68f, new Color(.032f, .56f, 1f) * 1.67f);

                foreach (var part in data.parts)
                {
                    var renderer = Get(rr, part.name);
                    var filter = renderer.GetComponent<MeshFilter>();
                    var material = pearl;
                    Mesh mesh;
                    if (part.kind == "joint")
                    {
                        string prefix = part.name.Substring(0, part.name.Length - "_Joint_0".Length);
                        var reference = data.parts.Single(p => p.name == prefix + "_Phalanx_0");
                        Frame finger = GetFrame(reference, rr, rig.transform);
                        var o = Center(rr, part.name);
                        int joint = part.name[^1] - '0';
                        float width = finger.length * (joint == 0 ? .39f : joint == 1 ? .29f : .17f);
                        Frame hinge = Basis(o, finger.y * finger.length, finger.x);
                        mesh = Loft(filter, hinge, width, new[] { -.72f, -.62f, -.41f, .41f, .62f, .72f },
                            new[] { .12f, .69f, .91f, .91f, .69f, .12f }, .90f);
                        material = joint == 1 ? graphite : titanium;
                    }
                    else if (part.kind == "finger")
                    {
                        Frame finger = GetFrame(part, rr, rig.transform);
                        mesh = Loft(filter, finger, finger.length,
                            new[] { .08f, .15f, .24f, .43f, .68f, .82f, .94f },
                            new[] { .11f, .251f, .288f, .291f, .263f, .217f, .11f }, .76f);
                    }
                    else if (part.name.EndsWith("_Hand_Palm_Core", StringComparison.Ordinal))
                        mesh = PalmShell(filter, GetFrame(part, rr, rig.transform));
                    else if (part.name.EndsWith("_Hand_Palm_Pad", StringComparison.Ordinal))
                    {
                        mesh = GripInsert(filter, GetFrame(part, rr, rig.transform));
                        material = grip;
                    }
                    else
                    {
                        Frame frame = GetFrame(part, rr, rig.transform);
                        var baseline = AssetDatabase.LoadAssetAtPath<Mesh>(Root + "/Generated/SparkV5_" + part.name + ".asset");
                        if (part.name.EndsWith("_Wrist_Cuff", StringComparison.Ordinal))
                        {
                            mesh = Warp(baseline, filter.transform, frame.origin, frame.x, .86f, .91f, 0);
                            material = titanium;
                        }
                        else if (part.name.EndsWith("_Trim", StringComparison.Ordinal))
                        {
                            mesh = Warp(baseline, filter.transform, frame.origin, frame.x, 1f, .992f, -frame.length * .0032f);
                            material = cyan;
                        }
                        else
                        {
                            mesh = Warp(baseline, filter.transform, frame.origin, frame.x, .94f, 1f, 0);
                            material = part.name.EndsWith("_Outer", StringComparison.Ordinal) ? pearl : graphite;
                        }
                    }
                    Bind(filter, renderer, mesh, material);
                }

                foreach (var part in data.parts.Where(p => p.kind == "finger" && p.name.EndsWith("_1", StringComparison.Ordinal)))
                {
                    string prefix = part.name.Substring(0, part.name.Length - "_Phalanx_1".Length);
                    var renderer = Get(rr, prefix + "_Tip");
                    var filter = renderer.GetComponent<MeshFilter>();
                    var from = Center(rr, prefix + "_Joint_2");
                    var to = Center(rr, prefix + "_Tip");
                    var finger = GetFrame(part, rr, rig.transform);
                    Frame tip = Basis(to, to - from, finger.y);
                    var mesh = Loft(filter, tip, finger.length,
                        new[] { -.51f, -.42f, -.29f, -.04f, .22f, .44f, .57f },
                        new[] { .11f, .24f, .31f, .34f, .29f, .195f, .01f }, .79f);
                    Bind(filter, renderer, mesh, pearl);
                }

                var shell = rig.transform.Find("Spark_V4_ReferenceShell");
                var armor = Get(rr, "V4_Shell_Pearl");
                Bind(armor.GetComponent<MeshFilter>(), armor, TightenPanelSeams(), pearl);
                var body = Get(rr, "Body_Core"); body.sharedMaterial = graphite;
                var trim = Get(rr, "V4_Shell_Cyan");
                var inset = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Mesh>(V4 + "V4_Shell_Cyan.asset"));
                var stripVertices = inset.vertices;
                var stripNormals = inset.normals;
                for (int i = 0; i < stripVertices.Length; i++)
                    stripVertices[i] += .0012f * stripNormals[i];
                inset.vertices = stripVertices;
                inset.RecalculateBounds();
                Bind(trim.GetComponent<MeshFilter>(), trim, inset, cyan);

                var bezel = Get(rr, "Face_Visor_Gasket");
                Bind(bezel.GetComponent<MeshFilter>(), bezel,
                    VisorBezel(bezel.transform, Get(rr, "Face_Visor_Neutral").transform, shell), graphite);

                foreach (string name in new[] { "Thruster_Mount", "Thruster_Armor", "Thruster_Alloy" })
                {
                    var renderer = Get(rr, name);
                    var source = Original(name);
                    Vector3 center = renderer.transform.TransformPoint(source.bounds.center);
                    Bind(renderer.GetComponent<MeshFilter>(), renderer,
                        Warp(source, renderer.transform, center, shell.up, name.EndsWith("Alloy", StringComparison.Ordinal) ? .76f : .94f,
                            name.EndsWith("Mount", StringComparison.Ordinal) ? 1.02f : .94f, 0),
                        name.EndsWith("Mount", StringComparison.Ordinal) ? graphite : titanium);
                }
                foreach (var name in new[] { "V4_Left_ArmSkin", "V4_Right_ArmSkin" })
                    Get(rr, name).sharedMaterials = new[] { core, pearl, cyan, titanium };

                if (!PrefabUtility.SaveAsPrefabAsset(root, RobotPrefab, out bool saved) || !saved)
                    throw new InvalidOperationException("Unable to save the bound Spark prefab.");
                AssetDatabase.SaveAssets();
                return "Saved V6 on the existing robot. 64 shoulder, palm and finger meshes, ten new tips, one animated visor, two existing arm renderers.";
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static Material Finish(string role, Color color, float metallic, float smoothness, Color emission = default)
        {
            string path = Cinematic + "/V6_" + role + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Spark V6 " + role };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void Bind(MeshFilter filter, MeshRenderer renderer, Mesh mesh, Material material)
        {
            string path = Cinematic + "/SparkV6_" + renderer.name + ".asset";
            mesh.name = "SparkV6_" + renderer.name;
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (asset)
            {
                EditorUtility.CopySerialized(mesh, asset);
                EditorUtility.SetDirty(asset);
                Object.DestroyImmediate(mesh);
            }
            else { AssetDatabase.CreateAsset(mesh, path); asset = mesh; }
            filter.sharedMesh = asset;
            renderer.sharedMaterial = material;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        private static Mesh Loft(MeshFilter filter, Frame frame, float scale, float[] axis, float[] width, float thickness) =>
            RingsMesh(filter, frame, scale, axis.Length, 32, (ring, angle) =>
                new Vector3(axis[ring], Mathf.Cos(angle) * width[ring], Mathf.Sin(angle) * width[ring] * thickness));

        private static Mesh PalmShell(MeshFilter filter, Frame frame)
        {
            float[] axis = { -.224f, -.196f, -.122f, .02f, .23f, .44f, .65f, .84f, .965f, 1.035f, 1.085f };
            float[] width = { .05f, .21f, .33f, .44f, .54f, .61f, .66f, .66f, .60f, .47f, .08f };
            float[] height = { .04f, .15f, .23f, .245f, .25f, .255f, .245f, .22f, .19f, .14f, .045f };
            return RingsMesh(filter, frame, frame.length, axis.Length, 48, (ring, angle) =>
            {
                float x = axis[ring], sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
                float y = .065f * Mathf.SmoothStep(0f, 1f, x) + width[ring] * cos;
                float z = height[ring] * SignedPower(sin, .78f);
                if (sin < 0f)
                {
                    float recess = Mathf.Exp(-Mathf.Pow((x - .43f) / .29f, 4) - Mathf.Pow(y / .255f, 4));
                    z += .075f * recess * -sin;
                }
                return new Vector3(x, y, z);
            });
        }

        private static Mesh GripInsert(MeshFilter filter, Frame frame)
        {
            var pad = RingsMesh(filter, frame, frame.length, 8, 40, (ring, angle) =>
            {
                float factor = ring < 4 ? Mathf.Lerp(.04f, .94f, ring / 3f) : Mathf.Lerp(1f, .04f, (ring - 4) / 3f);
                float x = .43f + factor * .235f * SignedPower(Mathf.Cos(angle), .60f);
                float y = factor * .210f * SignedPower(Mathf.Sin(angle), .60f);
                float depth = ring < 4 ? -.210f : ring == 4 ? -.193f : -.173f;
                // Concentric levels are written with negative-z face first.
                return new Vector3(x, y, depth);
            });
            var combined = new CombineInstance[4];
            combined[0] = new CombineInstance { mesh = pad, transform = Matrix4x4.identity };
            for (int stripe = 1; stripe <= 3; stripe++)
            {
                float center = .43f + (stripe - 2) * .105f;
                var tread = RingsMesh(filter, frame, frame.length, 6, 24, (ring, angle) =>
                {
                    float scale = ring < 3 ? Mathf.Lerp(.04f, .92f, ring * .5f) : Mathf.Lerp(1f, .04f, (ring - 3) * .5f);
                    return new Vector3(center + .027f * scale * SignedPower(Mathf.Cos(angle), .62f),
                        .157f * scale * SignedPower(Mathf.Sin(angle), .62f), ring < 3 ? -.246f : -.205f);
                });
                combined[stripe] = new CombineInstance { mesh = tread, transform = Matrix4x4.identity };
            }
            var result = new Mesh();
            result.CombineMeshes(combined);
            foreach (var data in combined) Object.DestroyImmediate(data.mesh);
            return result;
        }

        private static float SignedPower(float v, float power) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), power);

        private static Mesh VisorBezel(Transform target, Transform display, Transform shell)
        {
            // The original gasket is a closed lens and can cover the active
            // display when lit as metal. Use the actual visor silhouette to
            // derive a narrow open frame, including depth at every edge point.
            var source = Original(display.name);
            Vector3 center = display.TransformPoint(source.bounds.center);
            var cloud = new Vector3[source.vertexCount];
            using (var data = MeshUtility.AcquireReadOnlyMeshData(source))
            using (var points = new Unity.Collections.NativeArray<Vector3>(source.vertexCount, Unity.Collections.Allocator.Temp))
            { data[0].GetVertices(points); points.CopyTo(cloud); }
            Vector3 Project(Vector3 p)
            {
                Vector3 v = display.TransformPoint(p) - center;
                return new Vector3(Vector3.Dot(v, shell.right), Vector3.Dot(v, shell.up), Vector3.Dot(v, shell.forward));
            }
            var sorted = cloud.Select(Project).GroupBy(v => new Vector2(Mathf.Round(v.x * 100000f), Mathf.Round(v.y * 100000f)))
                .Select(group => group.OrderByDescending(v => v.z).First()).OrderBy(v => v.x).ThenBy(v => v.y).ToArray();
            var outline = new List<Vector3>();
            float Turn(Vector3 a, Vector3 b, Vector3 c) => (b.x - a.x) * (c.y - b.y) - (b.y - a.y) * (c.x - b.x);
            void Push(Vector3 v, int minimum)
            {
                while (outline.Count > minimum && Turn(outline[^2], outline[^1], v) <= 0f) outline.RemoveAt(outline.Count - 1);
                outline.Add(v);
            }
            foreach (var v in sorted) Push(v, 1);
            int lower = outline.Count;
            for (int i = sorted.Length - 2; i >= 0; i--) Push(sorted[i], lower);
            outline.RemoveAt(outline.Count - 1);
            if (outline.Count < 24) throw new InvalidOperationException("The original visor contour did not resolve.");

            int n = outline.Count;
            float[] width = { .0007f, .0014f, .0031f, .0044f, .0047f, .0024f };
            float[] depth = { -.0104f, -.0083f, -.0081f, -.0090f, -.0118f, -.0121f };
            var vertices = new Vector3[n * width.Length];
            var indices = new List<int>(vertices.Length * 6);
            bool mirrored = target.localToWorldMatrix.determinant < 0f;
            void Face(int a, int b, int c) { indices.Add(a); indices.Add(mirrored ? c : b); indices.Add(mirrored ? b : c); }
            for (int i = 0; i < n; i++)
            {
                Vector3 p = outline[i];
                Vector3 tangent = outline[(i + 1) % n] - outline[(i + n - 1) % n];
                Vector2 normal = new Vector2(tangent.y, -tangent.x).normalized;
                for (int row = 0; row < width.Length; row++)
                {
                    Vector3 v = center + shell.right * (p.x + normal.x * width[row]) + shell.up * (p.y + normal.y * width[row]) +
                        shell.forward * (p.z + depth[row]);
                    vertices[row * n + i] = target.InverseTransformPoint(v);
                    int next = (i + 1) % n;
                    int inner = row * n, outer = ((row + 1) % width.Length) * n;
                    Face(inner + i, outer + i, outer + next);
                    Face(inner + i, outer + next, inner + next);
                }
            }
            var mesh = new Mesh { vertices = vertices, triangles = indices.ToArray() };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh RingsMesh(MeshFilter filter, Frame frame, float scale, int rings, int sides,
            Func<int, float, Vector3> position)
        {
            var vertices = new Vector3[rings * sides + 2];
            var indices = new List<int>((rings - 1) * sides * 6 + sides * 6);
            var tr = filter.transform;
            bool reverse = frame.parity * tr.localToWorldMatrix.determinant < 0f;
            void Triangle(int a, int b, int c)
            { indices.Add(a); indices.Add(reverse ? c : b); indices.Add(reverse ? b : c); }
            for (int ring = 0; ring < rings; ring++)
            for (int i = 0; i < sides; i++)
            {
                var v = position(ring, i * Mathf.PI * 2f / sides);
                vertices[ring * sides + i] = tr.InverseTransformPoint(frame.origin + scale * (v.x * frame.x + v.y * frame.y + v.z * frame.z));
                if (ring >= rings - 1) continue;
                int a = ring * sides + i, b = ring * sides + (i + 1) % sides;
                Triangle(a, b, b + sides); Triangle(a, b + sides, a + sides);
            }
            int end = (rings - 1) * sides;
            for (int i = 0; i < sides; i++)
            {
                vertices[^2] += vertices[i] / sides;
                vertices[^1] += vertices[end + i] / sides;
                int next = (i + 1) % sides;
                Triangle(vertices.Length - 2, next, i);
                Triangle(vertices.Length - 1, end + i, end + next);
            }
            var mesh = new Mesh { vertices = vertices, triangles = indices.ToArray() };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh Warp(Mesh source, Transform tr, Vector3 origin, Vector3 axis, float axial, float radial, float offset)
        {
            if (!source) throw new InvalidOperationException("Missing geometry for " + tr.name);
            var mesh = Object.Instantiate(source);
            var vertices = new Vector3[source.vertexCount];
            using (var data = MeshUtility.AcquireReadOnlyMeshData(source))
            using (var positions = new Unity.Collections.NativeArray<Vector3>(source.vertexCount, Unity.Collections.Allocator.Temp))
            { data[0].GetVertices(positions); positions.CopyTo(vertices); }
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 v = tr.TransformPoint(vertices[i]) - origin;
                Vector3 projected = Vector3.Project(v, axis);
                vertices[i] = tr.InverseTransformPoint(origin + (v - projected) * radial + projected * axial + axis * offset);
            }
            mesh.vertices = vertices;
            if (axial != radial)
            {
                var normals = new Vector3[source.vertexCount];
                using (var data = MeshUtility.AcquireReadOnlyMeshData(source))
                using (var original = new Unity.Collections.NativeArray<Vector3>(source.vertexCount, Unity.Collections.Allocator.Temp))
                { data[0].GetNormals(original); original.CopyTo(normals); }
                var normalToWorld = tr.worldToLocalMatrix.transpose;
                var normalToLocal = tr.localToWorldMatrix.transpose;
                for (int i = 0; i < normals.Length; i++)
                {
                    Vector3 n = normalToWorld.MultiplyVector(normals[i]);
                    Vector3 projected = Vector3.Project(n, axis);
                    normals[i] = normalToLocal.MultiplyVector((n - projected) / radial + projected / axial).normalized;
                }
                mesh.normals = normals;
            }
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh TightenPanelSeams()
        {
            // The authored V4 pearl shell has 24 independent 33 by 21 panel grids.
            const int row = 33, panel = row * 21;
            var mesh = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Mesh>(V4 + "V4_Shell_Pearl.asset"));
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            if (vertices.Length != 24 * panel) throw new InvalidOperationException("Unexpected reference shell panel topology.");
            float Angle(Vector3 v) => Mathf.Atan2(v.y / .184f, v.x / .190f) * Mathf.Rad2Deg;
            for (int first = 0; first < vertices.Length; first += panel)
            {
                float a = Angle(vertices[first]), b = Angle(vertices[first + row - 1]);
                float width = Mathf.DeltaAngle(a, b), center = a + width * .5f;
                for (int i = first; i < first + panel; i++)
                {
                    Vector3 v = vertices[i];
                    float theta = Angle(v);
                    float turn = Mathf.DeltaAngle(center, theta) * .84f / Mathf.Abs(width);
                    var rotation = Quaternion.AngleAxis(turn, Vector3.forward);
                    Vector3 expanded = rotation * new Vector3(v.x / .190f, v.y / .184f, 0f);
                    vertices[i] = new Vector3(expanded.x * .190f, expanded.y * .184f, v.z);
                    normals[i] = (rotation * normals[i]).normalized;
                }
            }
            mesh.vertices = vertices; mesh.normals = normals; mesh.RecalculateBounds();
            return mesh;
        }
    }
}
