#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ProjectSpark.Gameplay;
using ProjectSpark.Gameplay.Shelf;
using ProjectSpark.SparkV5.Pro;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace ProjectSpark.FinalCharacter.Editor
{
    internal static class SparkProductionProfile
    {
        private const int WarmupFrames = 150;
        private const int SustainedFrames = 240;
        private const int AttributionFrames = 36;

        internal static async Task RunFramePacing(SparkProExecutive executive, string directory, Action<string> log, int level = 21)
        {
            var manager = executive.ActiveLevelManager;
            if (manager.LevelProgression) manager.LevelProgression.enabled = false;
            using (var config = new SerializedObject(manager))
            {
                config.FindProperty("enforceProgressionAccess").boolValue = false;
                config.FindProperty("autoAdvanceOnCompletion").boolValue = false;
                config.ApplyModifiedPropertiesWithoutUndo();
            }
            int slot = manager.GetCampaignLevelIndices().Single(index => manager.GetLevel(index).LevelNumber == level);
            var load = Stopwatch.StartNew();
            long heap = Profiler.GetTotalAllocatedMemoryLong();
            if (!manager.StartLevel(slot)) throw new InvalidOperationException($"Cannot load Level {level} for profiling.");
            await Wait(() => manager.ActiveLevel && manager.ActiveLevel.LevelNumber == level && manager.HasCurrentElectricalEvaluation &&
                executive.GetComponent<SparkFinalRig>().HasStableRestPose);
            log($"Level {level} load to current evaluation and settled rig: {load.Elapsed.TotalMilliseconds:F0} ms. " +
                $"Unity allocated-memory delta {(Profiler.GetTotalAllocatedMemoryLong() - heap) / 1048576d:F1} MiB in this Editor process.");
            if (Time.captureDeltaTime != 0f) throw new InvalidOperationException("Recording overrides the real frame clock.");
            bool profiler = ProfilerDriver.enabled, editor = ProfilerDriver.profileEditor, deep = ProfilerDriver.deepProfiling;
            var samples = new double[720];
            try
            {
                ProfilerDriver.deepProfiling = false;
                ProfilerDriver.enabled = false;
                await Frames(WarmupFrames);
                var circuit = manager.CircuitSystem;
                int topology = circuit.TopologyVersion, solve = manager.ElectricalSolver.CompletedSolveRevision;
                var camera = Camera.main;
                log($"Level {level}, settled grounded idle, {Screen.width}x{Screen.height} Game View, " +
                    $"{QualitySettings.names[QualitySettings.GetQualityLevel()]}, vSync {QualitySettings.vSyncCount}, target {Application.targetFrameRate} FPS, " +
                    $"{SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName}; captures disabled.");
                for (int i = 0; i < samples.Length; i++)
                {
                    int frame = Time.frameCount;
                    while (Time.frameCount == frame)
                    {
                        if (!Application.isPlaying) throw new InvalidOperationException("Frame pacing interrupted.");
                        await Task.Yield();
                    }
                    samples[i] = Time.unscaledDeltaTime * 1000.0;
                }
                if (circuit.TopologyVersion != topology || manager.ElectricalSolver.CompletedSolveRevision - solve > 1 ||
                    Camera.main != camera)
                    throw new InvalidOperationException("The warmed-up workload changed during capture.");
                File.WriteAllLines(Path.Combine(directory, "Frame-Pacing.csv"), samples.Select((ms, i) =>
                    FormattableString.Invariant($"{i},{ms:F4}")).Prepend("Frame,Wall milliseconds"));
                var ordered = samples.OrderBy(ms => ms).ToArray();
                log($"PASS {samples.Length} unrecorded frames, {samples.Sum() / 1000:F1} s. " +
                    $"Median {ordered[ordered.Length / 2]:F2} ms; p95 {ordered[(ordered.Length - 1) * 95 / 100]:F2} ms; " +
                    $"p99 {ordered[(ordered.Length - 1) * 99 / 100]:F2} ms; max {ordered[^1]:F2} ms; mean {1000 / samples.Average():F2} FPS. " +
                    $"Frames over 33 ms {samples.Count(ms => ms > 33.33)}. Topology preserved.");

                await CaptureCpu("Player", false);
                await CaptureCpu("Editor", true);
            }
            finally
            {
                ProfilerDriver.enabled = profiler;
                ProfilerDriver.profileEditor = editor;
                ProfilerDriver.deepProfiling = deep;
            }

            async Task CaptureCpu(string label, bool includeEditor)
            {
                ProfilerDriver.profileEditor = includeEditor;
                ProfilerDriver.enabled = true;
                await Frames(30);
                int first = ProfilerDriver.lastFrameIndex + 1;
                await Frames(235);
                int last = ProfilerDriver.lastFrameIndex;
                ProfilerDriver.enabled = false;
                first = Math.Max(first, ProfilerDriver.firstFrameIndex);
                var frameTimes = new List<(int Frame, float Time)>();
                for (int f = first; f <= last; f++)
                {
                    using var sample = ProfilerDriver.GetRawFrameDataView(f, 0);
                    if (sample.valid) frameTimes.Add((f, sample.frameTimeMs));
                }
                if (frameTimes.Count < 60) throw new InvalidOperationException("Insufficient raw profiler frames for " + label);
                var peaks = frameTimes.OrderByDescending(f => f.Time).Take(24).ToArray();
                var normal = frameTimes.OrderBy(f => f.Time).Skip(frameTimes.Count / 2 - 12).Take(24);
                File.WriteAllLines(Path.Combine(directory, label + "-CPU-Peaks.tsv"), TraceCpu(peaks));
                File.WriteAllLines(Path.Combine(directory, label + "-CPU-Typical.tsv"), TraceCpu(normal));
                log($"PASS {label} CPU sample paths retained for {frameTimes.Count} profiled frames. " +
                    $"Highest reported frame {peaks[0].Time:F2} ms.");
            }
        }

        private static IEnumerable<string> TraceCpu(IEnumerable<(int Frame, float Time)> frames)
        {
            yield return "Frame\tFrame ms\tInclusive ms\tExclusive ms\tCalls\tMain thread sample path";
            foreach (var frame in frames)
            {
                using var view = ProfilerDriver.GetRawFrameDataView(frame.Frame, 0);
                if (!view.valid) continue;
                var costs = new Dictionary<string, (double Total, double Self, int Calls)>(StringComparer.Ordinal);
                var parents = new Stack<(int End, string Path)>();
                for (int index = 0; index < view.sampleCount; index++)
                {
                    while (parents.Count > 0 && parents.Peek().End <= index) parents.Pop();
                    double duration = view.GetSampleTimeMs(index);
                    string name = view.GetSampleName(index);
                    if (duration < .01 && view.GetSampleChildrenCount(index) == 0) continue;
                    string path = parents.Count == 0 ? name : parents.Peek().Path + "/" + name;
                    int end = index + view.GetSampleChildrenCountRecursive(index) + 1;
                    if (end > index + 1) parents.Push((end, path));
                    double self = duration;
                    for (int child = index + 1; child < end; child += view.GetSampleChildrenCountRecursive(child) + 1)
                        self -= view.GetSampleTimeMs(child);
                    costs.TryGetValue(path, out var cost);
                    costs[path] = (cost.Total + duration, cost.Self + Math.Max(0, self), cost.Calls + 1);
                }
                foreach (var entry in costs.OrderByDescending(site => site.Value.Self).Take(28))
                    yield return string.Format(CultureInfo.InvariantCulture, "{0}\t{1:F3}\t{2:F3}\t{3:F3}\t{4}\t{5}",
                        frame.Frame, frame.Time, entry.Value.Total, entry.Value.Self, entry.Value.Calls, entry.Key);
            }
        }

        internal static async Task Run(SparkProExecutive executive, string directory, Action<string> log, bool repaired)
        {
            string scenePath = SceneManager.GetActiveScene().path;
            var reload = EditorSceneManager.LoadSceneAsyncInPlayMode(scenePath, new LoadSceneParameters(LoadSceneMode.Single));
            await Wait(() => reload.isDone);
            await Wait(() =>
            {
                executive = UnityEngine.Object.FindFirstObjectByType<SparkProExecutive>();
                return executive && executive.ActiveLevelManager;
            });
            var manager = executive.ActiveLevelManager;
            if (manager.LevelProgression) manager.LevelProgression.enabled = false;
            var configuration = new SerializedObject(manager);
            configuration.FindProperty("enforceProgressionAccess").boolValue = false;
            configuration.FindProperty("autoAdvanceOnCompletion").boolValue = false;
            configuration.ApplyModifiedPropertiesWithoutUndo();
            var missing = AuditReferences();
            File.WriteAllLines(Path.Combine(directory, "SceneReferences.tsv"), missing);
            log($"Saved scene missing script objects: {missing.Count - 1}.");
            if (repaired && missing.Count != 1)
                throw new InvalidOperationException("Saved scene still contains missing script slots. See SceneReferences.tsv.");
            if (repaired)
            {
                var controller = UnityEngine.Object.FindObjectsByType<SparkWireControllerPopup>(
                    FindObjectsInactive.Include, FindObjectsSortMode.None).SingleOrDefault();
                if (!controller || !controller.isActiveAndEnabled)
                    throw new InvalidOperationException("The native wire toolbar controller is missing or ambiguous.");
                using var bindings = new SerializedObject(controller);
                if (bindings.FindProperty("popupPanel").objectReferenceValue is not GameObject panel || panel.activeSelf ||
                    !bindings.FindProperty("pathManager").objectReferenceValue)
                    throw new InvalidOperationException("The native wire toolbar startup bindings are invalid.");
                log("PASS one active native wire toolbar controller with the authored panel and manager; panel hidden before wiring.");
                File.WriteAllLines(Path.Combine(directory, "CooperativeInventory.tsv"), AuditCooperativeInventory(manager));
            }

            foreach (int number in new[] { 1, 21 })
            {
                var slot = manager.GetCampaignLevelIndices().Single(index => manager.GetLevel(index).LevelNumber == number);
                if (!manager.StartLevel(slot))
                    throw new InvalidOperationException("Unable to load authored Level " + number);
                await Wait(() => manager.ActiveLevel && manager.ActiveLevel.LevelNumber == number &&
                    manager.LayoutLoader.ActiveBindings && manager.HasCurrentElectricalEvaluation);
                await Frames(WarmupFrames);
                int firstSolve = manager.ElectricalSolver.CompletedSolveRevision;
                File.WriteAllLines(Path.Combine(directory, $"Level-{number}-frames.csv"), await Sample(log, number));
                int solveDelta = manager.ElectricalSolver.CompletedSolveRevision - firstSolve;
                log($"Level {number} idle completed solver revisions: {solveDelta}.");
                if (repaired && number == 21 && solveDelta > 1)
                    throw new InvalidOperationException("Level 21 still schedules repeated idle transient solves.");
                var player = await Attribute(false);
                File.WriteAllLines(Path.Combine(directory, $"Level-{number}-allocation-sites.tsv"), player.Sites);
                File.WriteAllLines(Path.Combine(directory, $"Level-{number}-allocation-peaks.tsv"), player.Peaks);
                if (number == 21)
                {
                    var editor = await Attribute(true);
                    File.WriteAllLines(Path.Combine(directory, "Level-21-editor-allocation-sites.tsv"), editor.Sites);
                    File.WriteAllLines(Path.Combine(directory, "Level-21-editor-allocation-peaks.tsv"), editor.Peaks);
                }
            }
        }

        private static IEnumerable<string> AuditCooperativeInventory(LevelGamePlayManager manager)
        {
            yield return "Level or scene\tAsset\tStock identity\tEligibility";
            var scene = SceneManager.GetActiveScene();
            foreach (var root in scene.GetRootGameObjects())
            foreach (var item in root.GetComponentsInChildren<SparkShelfItem>(true))
                yield return $"MainMenu\t{scene.path}\t{item.ItemId}\t{Inspect(item)}";

            foreach (var definition in manager.Campaign.Chapters.Where(chapter => chapter && chapter.Levels != null)
                         .SelectMany(chapter => chapter.Levels).Where(level => level && level.LevelNumber != 20).Distinct())
            {
                var prefab = manager.LayoutLoader.GetAuthoredPrefab(definition);
                if (!prefab) continue;
                var path = AssetDatabase.GetAssetPath(prefab);
                foreach (var item in prefab.GetComponentsInChildren<SparkShelfItem>(true))
                    yield return $"{definition.LevelNumber}\t{path}\t{item.ItemId}\t{Inspect(item)}";
            }

            static string Inspect(SparkShelfItem item)
            {
                if (item.GetComponentInChildren<SparkTerminal>(true))
                    return "Electrical terminals present. Native shelf placement required";
                if (!item.TryGetComponent<SparkSmartMove>(out _) ||
                    !item.TryGetComponent<Rigidbody>(out var body) ||
                    !item.TryGetComponent<BoxCollider>(out var bodyShape))
                    return "No native motion owner and collision body";
                if (item.GetComponentsInChildren<BoxCollider>(true)
                        .Count(collider => collider != bodyShape && collider.isTrigger &&
                            collider.GetComponentInParent<Rigidbody>() == body) < 2)
                    return "No pair of authored candidate grip colliders";
                return item.PreferredWorkstationSlot
                    ? "Candidate geometry and station found. Physical grip and support validation required"
                    : "No authored placement station";
            }
        }

        private static List<string> AuditReferences()
        {
            var rows = new List<string> { "Active\tSlots\tGameObject\tScene object ID\tSource asset\tSource object ID" };
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                var target = transform.gameObject;
                int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(target);
                if (missing == 0) continue;
                var source = PrefabUtility.GetCorrespondingObjectFromSource(target);
                string sourceId = source ? GlobalObjectId.GetGlobalObjectIdSlow(source).ToString() : "";
                string sourceAsset = source ? AssetDatabase.GetAssetPath(source) : "";
                rows.Add($"{target.activeInHierarchy}\t{missing}\t{PathOf(transform)}\t" +
                    $"{GlobalObjectId.GetGlobalObjectIdSlow(target)}\t{sourceAsset}\t{sourceId}");
            }
            return rows;

            static string PathOf(Transform transform) =>
                transform.parent ? PathOf(transform.parent) + "/" + transform.name : transform.name;
        }

        private static async Task<IEnumerable<string>> Sample(Action<string> log, int level)
        {
            bool previous = ProfilerDriver.enabled;
            bool previousEditor = ProfilerDriver.profileEditor;
            ProfilerDriver.profileEditor = false;
            ProfilerDriver.enabled = true;
            try { return await SampleFrames(log, level); }
            finally
            {
                ProfilerDriver.enabled = previous;
                ProfilerDriver.profileEditor = previousEditor;
            }
        }

        private static async Task<IEnumerable<string>> SampleFrames(Action<string> log, int level)
        {
            using var allocated = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", SustainedFrames);
            using var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", SustainedFrames);
            var collections = Enumerable.Range(0, GC.MaxGeneration + 1).Select(GC.CollectionCount).ToArray();
            var heap = Profiler.GetMonoUsedSizeLong();
            var time = Stopwatch.StartNew();
            await Frames(SustainedFrames);
            var gc = collections.Select((start, generation) => GC.CollectionCount(generation) - start).ToArray();
            long heapDelta = Profiler.GetMonoUsedSizeLong() - heap;
            var bytes = allocated.ToArray();
            var cpu = main.ToArray();
            if (bytes.Length == 0)
                throw new InvalidOperationException("The Editor allocation recorder did not capture frames.");
            var ordered = bytes.Select(sample => sample.Value).OrderBy(value => value).ToArray();
            double mainMs = cpu.Length > 0 ? cpu.Average(sample => sample.Value) / 1e6 : double.NaN;
            log($"Level {level} idle after {WarmupFrames} warm-up frames: {bytes.Length} frames, {time.Elapsed.TotalSeconds:F1} s, " +
                $"global Editor {ordered.Average():F0} B/frame mean, {ordered[ordered.Length / 2]} median, " +
                $"{ordered[(ordered.Length - 1) * 95 / 100]} p95, {ordered[^1]} max; " +
                $"main thread {mainMs:F2} ms/frame; GC {string.Join("/", gc)}; heap delta {heapDelta} B.");
            return bytes.Select((sample, i) => $"{i},{sample.Value},{(i < cpu.Length ? cpu[i].Value : 0)}")
                .Prepend("Sample,Global managed bytes,Main thread nanoseconds");
        }

        private static async Task<(IEnumerable<string> Sites, IEnumerable<string> Peaks)> Attribute(bool includeEditor)
        {
            bool previousEnabled = ProfilerDriver.enabled;
            bool previousEditor = ProfilerDriver.profileEditor;
            bool previousCallstacks = Profiler.enableAllocationCallstacks;
            int first;
            int last;
            try
            {
                ProfilerDriver.profileEditor = includeEditor;
                Profiler.enableAllocationCallstacks = true;
                ProfilerDriver.enabled = true;
                // Let the previous sample's decode and the profiler mode switch
                // finish before measuring allocations in the new window.
                await Frames(12);
                first = ProfilerDriver.lastFrameIndex + 2;
                await Frames(AttributionFrames);
                last = ProfilerDriver.lastFrameIndex;
            }
            finally
            {
                ProfilerDriver.enabled = previousEnabled;
                Profiler.enableAllocationCallstacks = previousCallstacks;
                ProfilerDriver.profileEditor = previousEditor;
            }

            var sites = new Dictionary<string, (long bytes, int calls)>(StringComparer.Ordinal);
            var stack = new List<(int end, string name)>();
            var peaks = new List<(int frame, float milliseconds, long bytes, long largest, string path)>();
            for (int frame = Math.Max(first, ProfilerDriver.firstFrameIndex); frame <= last; frame++)
            {
                using var view = ProfilerDriver.GetRawFrameDataView(frame, 0);
                if (!view.valid) continue;
                stack.Clear();
                long bytes = 0, largest = 0;
                string largestPath = "";
                for (int sample = 0; sample < view.sampleCount; sample++)
                {
                    while (stack.Count > 0 && stack[^1].end <= sample) stack.RemoveAt(stack.Count - 1);
                    string name = view.GetSampleName(sample);
                    int descendants = view.GetSampleChildrenCountRecursive(sample);
                    if (descendants > 0) stack.Add((sample + descendants + 1, name));
                    if (name != "GC.Alloc" || view.GetSampleMetadataCount(sample) == 0) continue;
                    string path = view.threadName + "/" + string.Join("/", stack.Select(node => node.name));
                    long allocation = view.GetSampleMetadataAsLong(sample, 0);
                    bytes += allocation;
                    if (allocation > largest)
                    {
                        largest = allocation;
                        largestPath = path;
                    }
                    sites.TryGetValue(path, out var total);
                    sites[path] = (total.bytes + allocation, total.calls + 1);
                }
                peaks.Add((frame, view.frameTimeMs, bytes, largest, largestPath));
            }
            var summary = sites.OrderByDescending(site => site.Value.bytes)
                .Select(site => $"{site.Value.bytes}\t{site.Value.calls}\t{site.Key}")
                .Prepend("Managed bytes\tCalls\tProfiler sample path");
            var frames = peaks.OrderByDescending(sample => sample.bytes).Take(10)
                .Select(sample => $"{sample.frame}\t{sample.milliseconds:F2}\t{sample.bytes}\t{sample.largest}\t{sample.path}")
                .Prepend("Frame\tMilliseconds\tManaged bytes on main thread\tLargest single allocation\tProfiler sample path");
            return (summary, frames);
        }

        private static Task Frames(int frames)
        {
            int last = Time.frameCount + frames;
            return Wait(() => Time.frameCount >= last);
        }

        private static async Task Wait(Func<bool> predicate)
        {
            var timer = Stopwatch.StartNew();
            while (!predicate())
            {
                if (!Application.isPlaying || timer.Elapsed.TotalSeconds > 120)
                    throw new TimeoutException("Production profiling was interrupted or failed to reach the required state.");
                await Task.Delay(120);
            }
        }
    }
}
#endif
