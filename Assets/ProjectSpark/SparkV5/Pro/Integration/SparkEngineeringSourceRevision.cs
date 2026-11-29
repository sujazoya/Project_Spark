#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using ProjectSpark.Gameplay;
using UnityEditor;

namespace ProjectSpark.SparkV5.Pro
{
    internal static class SparkEngineeringSourceRevision
    {
        internal static string Capture(SparkLevelDefinition definition, SparkLevelLayout layout, IEnumerable<string> evidence,
            Dictionary<string, string> scanCache = null)
        {
            if (!definition || !layout || layout.LevelDefinition != definition) return null;
            string definitionPath = AssetDatabase.GetAssetPath(definition), layoutPath = AssetDatabase.GetAssetPath(layout);
            if (string.IsNullOrEmpty(definitionPath) || string.IsNullOrEmpty(layoutPath)) return null;

            var paths = new SortedSet<string>(StringComparer.Ordinal) { definitionPath, layoutPath };
            foreach (string dependency in AssetDatabase.GetDependencies(new[] { definitionPath, layoutPath }, true))
            {
                string ext = Path.GetExtension(dependency).ToLowerInvariant();
                if (ext is ".prefab" or ".asset" or ".fbx" or ".obj" or ".glb" or ".dae") paths.Add(dependency);
            }
            foreach (string reference in evidence.Where(value => !string.IsNullOrWhiteSpace(value)))
            {
                int end = reference.IndexOfAny(new[] { '#', '!' });
                string path = (end < 0 ? reference : reference.Substring(0, end)).Trim();
                if (File.Exists(path)) paths.Add(path);
                else if (Path.HasExtension(path) && (path.StartsWith("Assets/", StringComparison.Ordinal) ||
                    path.StartsWith("Game-Creations/", StringComparison.Ordinal))) return null;
            }

            var records = new StringBuilder("spark-engineering-sources-v1\n");
            foreach (string path in paths)
            {
                if (!File.Exists(path)) return null;
                string ext = Path.GetExtension(path).ToLowerInvariant();
                bool text = ext is ".prefab" or ".asset" or ".cs" or ".csv" or ".json" or ".md";
                records.Append(path).Append('\t').Append(Hash(path, text, ext == ".prefab", scanCache)).Append('\n');
                // Import settings can rescale or otherwise change physical mesh geometry.
                if (ext is ".fbx" or ".obj" or ".glb" or ".dae")
                {
                    if (!File.Exists(path + ".meta")) return null;
                    records.Append(path).Append(".meta\t").Append(Hash(path + ".meta", true, false, scanCache)).Append('\n');
                }
            }
            return records.ToString();
        }

        private static string Hash(string path, bool text, bool prefab, Dictionary<string, string> scanCache)
        {
            if (scanCache != null && scanCache.TryGetValue(path, out string cached)) return cached;
            using var hash = SHA256.Create();
            byte[] digest;
            if (text) digest = hash.ComputeHash(TextOrBinary(path, prefab));
            else
            {
                using var stream = File.OpenRead(path);
                digest = hash.ComputeHash(stream);
            }
            string value = BitConverter.ToString(digest).Replace("-", "");
            if (scanCache != null) scanCache[path] = value;
            return value;
        }

        private static byte[] TextOrBinary(string path, bool prefab)
        {
            byte[] bytes = File.ReadAllBytes(path);
            if (Array.IndexOf(bytes, (byte)0) >= 0) return bytes;
            string content = File.ReadAllText(path);
            return Encoding.UTF8.GetBytes(CanonicalText(content, prefab));
        }

        internal static string CanonicalText(string content, bool prefab)
        {
            content = content.Replace("\r\n", "\n");
            if (!prefab) return content;
            var canonical = new StringBuilder(content.Length);
            bool renderer = false, materials = false;
            for (int start = 0; start < content.Length;)
            {
                int end = content.IndexOf('\n', start);
                if (end < 0) end = content.Length;
                int next = Math.Min(end + 1, content.Length);
                var line = content.AsSpan(start, end - start);
                if (line.StartsWith("--- !u!".AsSpan(), StringComparison.Ordinal))
                    renderer = line.StartsWith("--- !u!23 &".AsSpan(), StringComparison.Ordinal) ||
                        line.StartsWith("--- !u!137 &".AsSpan(), StringComparison.Ordinal);
                if (!(materials && line.StartsWith("  - ".AsSpan(), StringComparison.Ordinal)))
                {
                    materials = renderer && line.StartsWith("  m_Materials:".AsSpan(), StringComparison.Ordinal);
                    if (!materials && (!renderer || !IsRendererAppearance(line))) canonical.Append(content, start, next - start);
                }
                start = next;
            }
            return canonical.ToString();
        }

        private static bool IsRendererAppearance(ReadOnlySpan<char> line) =>
            line.StartsWith("  m_CastShadows:".AsSpan(), StringComparison.Ordinal) ||
            line.StartsWith("  m_ReceiveShadows:".AsSpan(), StringComparison.Ordinal) ||
            line.StartsWith("  m_MotionVectors:".AsSpan(), StringComparison.Ordinal) ||
            line.StartsWith("  m_LightProbeUsage:".AsSpan(), StringComparison.Ordinal) ||
            line.StartsWith("  m_ReflectionProbeUsage:".AsSpan(), StringComparison.Ordinal);

        internal static string DescribeChanges(string reviewed, string current)
        {
            if (string.IsNullOrEmpty(current)) return "Current engineering inputs could not be resolved.";
            var before = ReadRecords(reviewed);
            var after = ReadRecords(current);
            return string.Join(" | ", before.Keys.Union(after.Keys).OrderBy(path => path, StringComparer.Ordinal)
                .Where(path => !before.TryGetValue(path, out string a) || !after.TryGetValue(path, out string b) || a != b)
                .Select(path => !before.ContainsKey(path) ? "Added " + path : !after.ContainsKey(path) ? "Removed " + path : "Changed " + path));
        }

        private static Dictionary<string, string> ReadRecords(string record) => (record ?? "").Split('\n')
            .Select(line => line.Split('\t')).Where(fields => fields.Length == 2)
            .ToDictionary(fields => fields[0], fields => fields[1], StringComparer.Ordinal);
    }
}
#endif
