
using System;
using UnityEngine;
using ProjectSpark.Circuit;
using ProjectSpark.Gameplay.Shelf;

namespace ProjectSpark.Gameplay
{
    [DisallowMultipleComponent]
    public sealed class SparkLevelLayoutLoader : MonoBehaviour
    {
        // =========================================================
        // CONFIGURATION
        // =========================================================

        [Header("Catalog")]
        [SerializeField]
        private SparkLevelLayoutCatalog catalog;

        [Header("Hierarchy")]
        [SerializeField]
        private Transform layoutRoot;

        [Header("Circuit Cleanup")]
        [SerializeField]
        private SparkCircuitSystem circuitSystem;      

        [Header("Debug")]
        [SerializeField]
        private bool debugLogging;

        // =========================================================
        // RUNTIME STATE
        // =========================================================

        private SparkLevelLayout activeLayout;
        private SparkLevelLayout activeSourcePrefab;
        private bool transitionInProgress;

        // =========================================================
        // PUBLIC STATE
        // =========================================================

        public bool HasActiveLayout =>
            activeLayout != null;

        public SparkLevelLayout ActiveLayout =>
            activeLayout;

        public SparkLevelLayout ActiveSourcePrefab => activeLayout ? activeSourcePrefab : null;

        // V2B: only the gate reads this when its native destination is ready.
        internal bool CanReclaimUnusedAssets =>
            Application.isPlaying && !transitionInProgress && activeLayout && activeSourcePrefab &&
            objectShelf && objectShelf.isActiveAndEnabled && objectShelf.IsIdleForMemoryMaintenance;

        public SparkLevelLayout GetAuthoredPrefab(SparkLevelDefinition definition) =>
            catalog ? catalog.GetPrefab(definition) : null;

        public SparkLevelSceneBindings ActiveBindings =>
            activeLayout != null
                ? activeLayout.SceneBindings
                : null;

        // =========================================================
        // EVENTS
        // =========================================================

        public event Action<SparkLevelLayout> LayoutLoaded;

        public event Action LayoutUnloaded;

        // =========================================================
        // VALIDATION
        // =========================================================

        public bool CanLoadLevel(
            SparkLevelDefinition level,
            out string error)
        {
            return TryResolvePrefab(level, out _, out error);
        }

        private bool TryResolvePrefab(
            SparkLevelDefinition level,
            out SparkLevelLayout prefab,
            out string error)
        {
            prefab = null;
            error = string.Empty;

            if (level == null)
            {
                error = "Level definition is null.";
                return false;
            }

            if (catalog == null)
            {
                error = "Layout catalog is missing.";
                return false;
            }

            if (circuitSystem == null)
            {
                error = "Circuit system is not assigned.";
                return false;
            }

            prefab = catalog.GetPrefab(level);

            if (prefab == null)
            {
                error =
                    "No layout prefab registered for '" +
                    level.LevelId + "'.";

                return false;
            }

            if (prefab.LevelDefinition != level)
            {
                error =
                    "Layout prefab '" +
                    prefab.name +
                    "' has a different level definition.";

                return false;
            }

            return true;
        }

        // =========================================================
        // LOAD LEVEL
        // =========================================================

        public bool LoadLevel(
            SparkLevelDefinition level)
        {
            if (transitionInProgress)
            {
                Debug.LogWarning("[Spark Adaptive V2] Reentrant layout load rejected.", this);
                return false;
            }

            transitionInProgress = true;
            if (!activeLayout) activeSourcePrefab = null;
            bool loaded = false;
            try
            {
                BeginAdaptiveSample("load.begin");
                loaded = LoadLevelCore(level);
                return loaded;
            }
            finally
            {
                transitionInProgress = false;
                RecordAdaptiveSample(loaded ? "load.ok" : "load.failed");
            }
        }

        private bool LoadLevelCore(SparkLevelDefinition level)
        {
            if (!TryResolvePrefab(level, out SparkLevelLayout prefab, out string error))
            {
                Debug.LogError(
                    "[SparkLevelLayoutLoader] " + error,
                    this);

                return false;
            }

            RecordAdaptiveSample("prefab.resolved");

            ResolveShelf();
            if (!objectShelf)
            {
                Debug.LogError("[LayoutLoader] SparkObjectShelf is missing.", this);
                return false;
            }

            Transform parent =
                layoutRoot != null
                    ? layoutRoot
                    : transform;

            SparkLevelLayout candidate = null;

            // Stage under an inactive parent; preserve the authored activeSelf
            // flag and do not mutate the prefab asset.
            bool prefabWasActive =
                prefab.gameObject.activeSelf;

            try
            {
                // Use an inactive staging parent without changing the asset.

                GameObject stagingRoot =
                    new GameObject(
                        "SparkLayout_Staging");

                stagingRoot.transform.SetParent(
                    parent,
                    false);

                stagingRoot.SetActive(false);

                try
                {
                    candidate = Instantiate(
                        prefab,
                        stagingRoot.transform);

                    candidate.gameObject.SetActive(false);
                    RecordAdaptiveSample("candidate.staged");

                    if (!candidate.Validate(
                            out string validationError))
                    {
                        Debug.LogError(
                            "[SparkLevelLayoutLoader] " +
                            "Invalid layout: " +
                            validationError,
                            this);

                        DestroyLayoutSafely(candidate);

                        return false;
                    }
                    RecordAdaptiveSample("candidate.validated");

                    SparkLevelLayout previous = activeLayout;

                    if (previous != null)
                    {
                        // Re-check after instantiation/validation before touching the old layout.
                        ResolveShelf();
                        if (!objectShelf)
                        {
                            Debug.LogError("[LayoutLoader] SparkObjectShelf disappeared.", this);
                            DestroyLayoutSafely(candidate);
                            return false;
                        }

                        // Preserve purchased items before destroying
                        // workstation and storage slots in the old layout.
                        if (!objectShelf.TryPrepareLevelReplacement(
                                previous.transform,
                                circuitSystem,
                                out string unloadReason))
                        {
                            Debug.LogWarning(
                                "[LayoutLoader] Level replacement blocked: " +
                                unloadReason,
                                this);

                            // This candidate was never activated or registered.
                            // Destroying it leaves the old level untouched.
                            DestroyLayoutSafely(candidate);
                            return false;
                        }

                        // Old electrical connections, shelf registrations
                        // and level-owned objects are cleaned up here.
                        DestroyLayoutSafely(previous);
                        activeLayout = null;
                        activeSourcePrefab = null;
                        RecordAdaptiveSample("previous.released");
                        ProjectSpark.CircuitGate.SparkGateCoordinator.NoteLayoutReleased();
                    }

                    // Move the validated candidate into
                    // the permanent layout hierarchy.
                    candidate.transform.SetParent(
                        parent,
                        false);

                  
                    activeLayout = candidate;
                    activeSourcePrefab = prefab;

                    candidate.gameObject.SetActive(prefabWasActive);

                    if (!RegisterLayoutShelfContent(candidate))
                    {
                        Debug.LogError(
                            "[SparkLevelLayoutLoader] Shelf registration failed: " +
                            level.LevelId,
                            this);

                        activeLayout = null;
                        activeSourcePrefab = null;
                        DestroyLayoutSafely(candidate);
                        return false;
                    }

                    if (Application.isPlaying) SparkSelectionController.RegisterLayoutTargets(candidate);
                    RecordAdaptiveSample("candidate.registered");
                    LayoutLoaded?.Invoke(candidate);

                    if (debugLogging)
                    {
                        Debug.Log(
                            "[SparkLevelLayoutLoader] Loaded " +
                            level.LevelId,
                            this);
                    }

                    return true;

                }
                finally
                {
                    if (Application.isPlaying)
                    {
                        Destroy(stagingRoot);
                    }
                    else
                    {
                        DestroyImmediate(stagingRoot);
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(
                    exception,
                    this);

                // Do not destroy a successfully committed
                // active layout.
                if (candidate != null &&
                    candidate != activeLayout)
                {
                    DestroyLayoutSafely(candidate);
                }

                return false;
            }
        }

        // =========================================================
        // UNLOAD LEVEL
        // =========================================================

        
public void UnloadLevel()
{
    if (transitionInProgress)
    {
        Debug.LogWarning("[Spark Adaptive V2] Reentrant layout unload rejected.", this);
        return;
    }

    transitionInProgress = true;
    try
    {
        BeginAdaptiveSample("unload.begin");
        UnloadLevelCore();
    }
    finally
    {
        transitionInProgress = false;
        RecordAdaptiveSample(activeLayout ? "unload.retained" : "unload.released");
    }
}

private void UnloadLevelCore()
{
    if (activeLayout == null)
    {
        activeSourcePrefab = null;
        return;
    }

    ResolveShelf();

    if (objectShelf == null)
    {
        Debug.LogError(
            "[LayoutLoader] Cannot unload: " +
            "SparkObjectShelf is missing.",
            this);
        return;
    }

    SparkLevelLayout previous = activeLayout;

    if (!objectShelf.TryPrepareLevelUnload(
            previous.transform,
            out string reason))
    {
        Debug.LogWarning(
            "[LayoutLoader] Unload blocked: " + reason,
            this);
        return;
    }

    activeLayout = null;
    activeSourcePrefab = null;

    DestroyLayoutSafely(previous);
    ProjectSpark.CircuitGate.SparkGateCoordinator.NoteLayoutReleased();

    LayoutUnloaded?.Invoke();

    if (debugLogging)
    {
        Debug.Log(
            "[LayoutLoader] Active level unloaded safely.",
            this);
    }
}


        // =========================================================
        // SAFE LAYOUT DESTRUCTION
        // =========================================================

       
       

private void DestroyLayoutSafely(SparkLevelLayout layout)
{
    if (layout == null)
        return;

    // 1. Remove electrical connections belonging
    // to the layout before deleting terminals.
    if (circuitSystem != null)
    {
        circuitSystem.RemoveConnectionsForLayout(
            layout.transform);
    }

    // 2. Release level-owned items and slots.
    // This is safe to call for an unregistered candidate:
    // the shelf checks its tracked level ownership.
    UnregisterLayoutShelfContent(layout);

    // 3. Deactivate layout.
    layout.gameObject.SetActive(false);

#if UNITY_EDITOR
    ClearSelectionBeforeDestroy(layout.gameObject);
#endif

    // 4. Destroy GameObject.
    if (Application.isPlaying)
    {
        Destroy(layout.gameObject);
    }
    else
    {
        DestroyImmediate(layout.gameObject);
    }
}



        // =========================================================
        // EDITOR SELECTION SAFETY
        // =========================================================

#if UNITY_EDITOR
        private static void ClearSelectionBeforeDestroy(
            GameObject root)
        {
            if (root == null)
            {
                return;
            }

            UnityEngine.Object[] selectedObjects =
                UnityEditor.Selection.objects;

            if (selectedObjects == null ||
                selectedObjects.Length == 0)
            {
                return;
            }

            foreach (UnityEngine.Object selected
                in selectedObjects)
            {
                GameObject selectedGameObject = null;

                if (selected is GameObject gameObject)
                {
                    selectedGameObject = gameObject;
                }
                else if (selected is Component component)
                {
                    selectedGameObject =
                        component.gameObject;
                }

                if (selectedGameObject == null)
                {
                    continue;
                }

                Transform selectedTransform =
                    selectedGameObject.transform;

                if (selectedTransform == root.transform ||
                    selectedTransform.IsChildOf(
                        root.transform))
                {
                    UnityEditor.Selection.activeGameObject =
                        root.transform.parent != null
                            ? root.transform.parent.gameObject
                            : null;

                    return;
                }
            }
        }
#endif
[Header("Shelf Registration")]
[SerializeField]
private SparkObjectShelf objectShelf;

private void ResolveShelf()
{
    if (objectShelf == null)
        objectShelf = FindFirstObjectByType<SparkObjectShelf>();
}



private bool RegisterLayoutShelfContent(
    SparkLevelLayout layout)
{
    if (layout == null)
        return false;

    ResolveShelf();

    if (objectShelf == null)
    {
        Debug.LogError(
            "[LayoutLoader] SparkObjectShelf is missing.",
            this);

        return false;
    }

    Transform root = layout.transform;

    objectShelf.RegisterRuntimeSlots(root);
    objectShelf.RegisterLevelItems(root);

    if (debugLogging)
    {
        Debug.Log(
            "[LayoutLoader] Registered shelf content: " +
            layout.name,
            this);
    }

    return true;
}


private void UnregisterLayoutShelfContent(SparkLevelLayout layout)
{
    if (layout == null)
        return;

    ResolveShelf();

    if (objectShelf == null)
        return;

    Transform root = layout.transform;

    // Remove items first because their current slots
    // must still be available for releasing occupancy.
    objectShelf.UnregisterLevelItems(root);

    // Remove the level's runtime slots afterward.
    objectShelf.UnregisterRuntimeSlots(root);

    if (debugLogging)
    {
        Debug.Log(
            "[LayoutLoader] Unregistered shelf content: " +
            layout.name,
            this);
    }
}


        // =========================================================
        // ADAPTIVE RUNTIME V2 - TRANSITION-ONLY TELEMETRY
        // =========================================================
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private struct AdaptiveSample
        {
            public long sequence;
            public string phase;
            public int frame;
            public double elapsedMs;
            public bool layout;
            public bool source;
            public long allocatedBytes;
        }

        private readonly AdaptiveSample[] adaptiveSamples = new AdaptiveSample[64];
        private long adaptiveSequence;
        private double adaptiveStarted;
#endif

        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        private void BeginAdaptiveSample(string phase)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!Application.isPlaying) return;
            adaptiveStarted = Time.realtimeSinceStartupAsDouble;
            RecordAdaptiveSample(phase);
#endif
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        private void RecordAdaptiveSample(string phase)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!Application.isPlaying) return;
            long sequence = adaptiveSequence++;
            adaptiveSamples[(int)(sequence % adaptiveSamples.Length)] = new AdaptiveSample
            {
                sequence = sequence + 1,
                phase = phase,
                frame = Time.frameCount,
                elapsedMs = (Time.realtimeSinceStartupAsDouble - adaptiveStarted) * 1000.0,
                layout = activeLayout != null,
                source = activeSourcePrefab != null,
                allocatedBytes = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()
            };
#endif
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Project Spark/Adaptive Runtime/V2 - Capture Transition Report")]
        private static void CaptureAdaptiveRuntimeV2()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[Spark Adaptive V2] Enter Play Mode and complete level navigation first.");
                return;
            }

            var loader = UnityEngine.Object.FindFirstObjectByType<SparkLevelLayoutLoader>();
            if (!loader)
            {
                Debug.LogWarning("[Spark Adaptive V2] No active layout loader found.");
                return;
            }

            var report = new System.Text.StringBuilder();
            report.AppendLine("SPARK Adaptive Runtime V2 - transition-only diagnostic");
            report.AppendLine("Unity: " + Application.unityVersion);
            report.AppendLine("Active level: " + (loader.activeLayout && loader.activeLayout.LevelDefinition
                ? loader.activeLayout.LevelDefinition.LevelId : "(none)"));
            report.AppendLine("Active layout: " + (loader.activeLayout != null));
            report.AppendLine("Source prefab held: " + (loader.activeSourcePrefab != null));
            report.AppendLine("Transition busy: " + loader.transitionInProgress);
            report.AppendLine("Unity allocated bytes now: " + UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong());
            report.AppendLine("NOTE: Unity allocator bytes, not Android process PSS; no forced collection.");
            report.AppendLine("sequence,phase,frame,elapsed_ms,active_layout,source_prefab,unity_allocated_bytes");
            long end = loader.adaptiveSequence;
            long start = Math.Max(0L, end - loader.adaptiveSamples.Length);
            for (long i = start; i < end; i++)
            {
                var sample = loader.adaptiveSamples[(int)(i % loader.adaptiveSamples.Length)];
                report.Append(sample.sequence).Append(',').Append(sample.phase).Append(',')
                    .Append(sample.frame).Append(',')
                    .Append(sample.elapsedMs.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)).Append(',')
                    .Append(sample.layout).Append(',').Append(sample.source).Append(',')
                    .Append(sample.allocatedBytes).AppendLine();
            }

            string directory = System.IO.Path.Combine(
                System.IO.Path.GetDirectoryName(Application.dataPath), "Reports", "SparkAdaptiveRuntimeV2");
            System.IO.Directory.CreateDirectory(directory);
            string path = System.IO.Path.Combine(directory, "Transition_Report.txt");
            System.IO.File.WriteAllText(path, report.ToString());
            Debug.Log("[Spark Adaptive V2] Captured " + (end - start) + " samples: " + path);
        }

        [UnityEditor.MenuItem("Project Spark/Adaptive Runtime/V2 - Capture Transition Report", true)]
        private static bool CanCaptureAdaptiveRuntimeV2() => Application.isPlaying;
#endif

        // =========================================================
        // UNITY LIFECYCLE
        // =========================================================

        private void OnDestroy()
        {
            activeSourcePrefab = null;
            if (activeLayout == null)
                return;

            SparkLevelLayout previous = activeLayout;
            activeLayout = null;

            // Application/scene teardown cannot always be blocked.
            // Clean up the level-owned registrations even if
            // purchased-item relocation is no longer possible.
            DestroyLayoutSafely(previous);
        }

    }
}
