using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectSpark.AutoDrawFactory
{
    // Asset catalog is only a lookup accelerator. It grants no approval or review.
    public static class SparkFactoryPlanIndex
    {
        public const string ResourceName = "SparkFactoryPlanIndex";
        public const int Schema = 1;
        [Serializable] public sealed class Entry
        {
            public int level;
            public string layout;
            public string path;
        }
        [Serializable] public sealed class Document
        {
            public int schema;
            public Entry[] entries;
        }
        private static Dictionary<(int, string), List<string>> paths;
        private static ResourceRequest indexRequest, planRequest;
        private static string indexError, candidateError;
        private static (int, string) key;
        private static bool hasKey;
        private static List<string> candidates;
        private static readonly List<SparkAutoDrawPlan> loaded = new();
        private static SparkAutoDrawPlan[] result;
        private const string Preparing = "Spark is preparing the reviewed plan catalog. Continue playing and retry shortly.";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            paths = null; indexRequest = null; planRequest = null; indexError = null;
            candidateError = null; hasKey = false; candidates = null;
            loaded.Clear(); result = null;
        }

        // Main-thread poll only; never wait on an AsyncOperation or call Unity from a worker.
        private static bool EnsureIndex(out string reason)
        {
            reason = indexError;
            if (reason != null) return false;
            if (paths != null) return true;
            if (indexRequest == null) indexRequest = Resources.LoadAsync<TextAsset>(ResourceName);
            if (!indexRequest.isDone) { reason = Preparing; return false; }
            try
            {
                var asset = indexRequest.asset as TextAsset;
                var document = asset ? JsonUtility.FromJson<Document>(asset.text) : null;
                if (document == null || document.schema != Schema || document.entries == null)
                    throw new InvalidOperationException("Catalog is absent or invalid.");
                var next = new Dictionary<(int, string), List<string>>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in document.entries)
                {
                    if (entry == null || entry.level <= 0 || string.IsNullOrEmpty(entry.layout) ||
                        string.IsNullOrEmpty(entry.path) ||
                        !entry.path.StartsWith("SparkAutoDrawFactory/", StringComparison.Ordinal) ||
                        !seen.Add(entry.path))
                        throw new InvalidOperationException("Invalid or duplicate catalog path.");
                    if (!next.TryGetValue((entry.level, entry.layout), out var group))
                        next[(entry.level, entry.layout)] = group = new List<string>();
                    group.Add(entry.path);
                }
                paths = next;
            }
            catch (Exception ex)
            {
                indexError = "Auto Draw catalog unavailable. Rebuild the catalog in the Unity Editor; manual play remains available.";
                Debug.LogWarning("[SparkFactoryIndex] " + ex.Message);
            }
            finally { indexRequest = null; }
            reason = indexError;
            return paths != null;
        }

        public static bool TryGet(int level, string layout, out SparkAutoDrawPlan[] plans, out string reason)
        {
            try { return TryGetCore(level, layout, out plans, out reason); }
            catch (Exception ex)
            {
                plans = null;
                reason = indexError = "Auto Draw plan loading failed. Continue manually and inspect the Unity log.";
                Debug.LogWarning("[SparkFactoryIndex] " + ex);
                return false;
            }
        }

        private static bool TryGetCore(int level, string layout, out SparkAutoDrawPlan[] plans, out string reason)
        {
            plans = null;
            if (!EnsureIndex(out reason)) return false;
            var requested = (level, layout);
            if (!hasKey || key != requested)
            {
                // Unity resource requests are not cancellable; let one existing request finish
                // before dropping its reference. Never accumulate a queue of old levels.
                if (planRequest != null && !planRequest.isDone) { reason = Preparing; return false; }
                planRequest = null;
                key = requested; hasKey = true; result = null; candidateError = null; loaded.Clear();
                paths.TryGetValue(key, out candidates);
            }
            if (candidateError != null) { reason = candidateError; return false; }
            if (result != null) { plans = result; return true; }
            if (candidates == null || candidates.Count == 0)
            {
                plans = result = Array.Empty<SparkAutoDrawPlan>();
                return true;
            }
            if (planRequest == null)
            {
                planRequest = Resources.LoadAsync<SparkAutoDrawPlan>(candidates[loaded.Count]);
                reason = Preparing;
                return false;
            }
            if (!planRequest.isDone) { reason = Preparing; return false; }
            var plan = planRequest.asset as SparkAutoDrawPlan;
            planRequest = null;
            if (!plan || plan.LevelNumber != level || !string.Equals(plan.LayoutName, layout, StringComparison.Ordinal))
            {
                candidateError = "Auto Draw catalog no longer matches its authored asset. Rebuild it in the Editor.";
                reason = candidateError;
                return false;
            }
            loaded.Add(plan);
            if (loaded.Count != candidates.Count) { reason = Preparing; return false; }
            plans = result = loaded.ToArray();
            return true;
        }
    }
}
