using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using AAAUI.VFX;
using ProjectSpark.Circuit;
using ProjectSpark.CircuitGate;
using ProjectSpark.Gameplay;
using ProjectSpark.SparkV5.Pro;
using ProjectSpark.UIManagement;

namespace ProjectSpark.SmartSwitchControl
{
    /// <summary>One scene-owned shared HUD. No native circuit mutations except the guarded
    /// switch command on a user tap; no runtime Canvas/GameObject creation or global per-frame search.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Project Spark/Smart Switch/Smart Switch HUD")]
    public sealed class SparkSmartSwitchHud : MonoBehaviour
    {
        [Header("Scene ownership (assign in Inspector if automatic unique resolution is ambiguous)")]
        [SerializeField] private Canvas canvas;
        [SerializeField] private LevelGamePlayManager levelManager;
        [SerializeField] private SparkGameplayController gameplay;
        [SerializeField] private Camera worldCameraOverride;
        [Header("Baked views (direct children)")]
        [SerializeField] private SparkSmartSwitchView[] views;
        [SerializeField, Min(0)] private float screenOffsetPixels = 86;
        [SerializeField, Min(0)] private float safeMarginPixels = 12;
        [SerializeField, Min(0)] private float controlGap = 10;
        [SerializeField, Min(32)] private float minimumTouchHeightPixels = 56;
        [SerializeField, Min(.05f)] private float minimumToggleInterval = .18f;
        [SerializeField] private bool verboseLogging;

        private sealed class Candidate
        {
            public SparkSwitch Source;
            public int InstanceId;
            public SwitchLeverController Lever;
            public SparkInteractable Interaction;
            public SparkSmartSwitchBinding Binding;
            public Transform Anchor;
            public string Label;
            public float NextToggle;
            public bool Compact;
            public bool Pinned, Adjusting, Resizing;
            public Vector2 NormalizedPosition, StartPointer, StartCenter, StartSize;
            public float Scale = 1f, StartScale, GoalScale=1f;
            public bool BodySmoothing;
            public Vector2 GoalPosition;
            public int AdjustmentPointer, AdjustmentRevision, PlacementPriority;
            public SparkSmartSwitchView View;
        }

        private readonly List<Candidate> candidates = new List<Candidate>(24);
        private readonly Dictionary<int, Candidate> byId = new Dictionary<int, Candidate>(24);
        private readonly List<SwitchLeverController> levers = new List<SwitchLeverController>(24);
        private readonly List<SparkSmartSwitchBinding> overrides = new List<SparkSmartSwitchBinding>(24);
        private LevelGamePlayManager levels;
        private SparkGameplayController controls;
        private SparkLevelLayoutLoader loader;
        private SparkCircuitSystem circuit;
        private SparkLevelLayout layout;
        private RectTransform root;
        private Rect[] occupied = Array.Empty<Rect>();
        private SparkEngineeringControlHub[] hubs = Array.Empty<SparkEngineeringControlHub>();
        private SparkNativeWireDirector[] directors = Array.Empty<SparkNativeWireDirector>();
        private SparkNativeWireCinematic[] performers = Array.Empty<SparkNativeWireCinematic>();
        private SparkEngineeringDeviceOperator[] deviceOperators = Array.Empty<SparkEngineeringDeviceOperator>();
        private int serviceAttempts, nextOrdinal;
        private float nextServiceProbe;
        private bool bound, mounting, configurationReady;

        public int CandidateCount => candidates.Count;
        public int VisibleCount { get; private set; }
        public int WiredCount { get; private set; }
        public int OverflowCount { get; private set; }
        public int NativeToggleCount { get; private set; }
        public string LastStatus { get; private set; } = "Not bound";
        public SparkSmartSwitchView[] Views => views;
        public bool IsBound => bound;
        public bool ValidateConfiguration(out string reason)
        {
            Canvas c = canvas ? canvas : GetComponentInParent<Canvas>();
            if (!(transform is RectTransform))
            { reason = "HUD requires a RectTransform."; return false; }
            if (!c || c.rootCanvas.renderMode == RenderMode.WorldSpace)
            { reason = "Use an existing screen-space gameplay Canvas."; return false; }
            if (c.rootCanvas.renderMode == RenderMode.ScreenSpaceCamera && !c.rootCanvas.worldCamera)
            { reason = "Screen-space camera Canvas must have its UI camera assigned."; return false; }
            if (!c.GetComponent<UnityEngine.UI.GraphicRaycaster>())
            { reason = "The selected Canvas needs an enabled GraphicRaycaster."; return false; }
            if (views == null || views.Length == 0)
            { reason = "Build a baked button pool first."; return false; }
            var seen = new HashSet<SparkSmartSwitchView>();
            foreach (var view in views)
                if (!view || view.transform.parent != transform || !view.IsConfigured || !seen.Add(view))
                { reason = "Every pooled view must be a unique, configured direct child."; return false; }
            reason = null;
            return true;
        }

        public void Configure(Canvas ownerCanvas, LevelGamePlayManager manager,
            SparkGameplayController controller, SparkSmartSwitchView[] pool)
        { canvas = ownerCanvas; levelManager = manager; gameplay = controller; views = pool; }

        private void Awake()
        {
            root = transform as RectTransform;
            if (!canvas) canvas = GetComponentInParent<Canvas>();
            // Exactly one allocation for placement, sized to the baked pool.
            occupied = new Rect[views == null ? 0 : views.Length];
            ReleaseAll();
        }

        private void OnEnable()
        {
            if (!Application.isPlaying) return;
            configurationReady = ValidateConfiguration(out var reason);
            if (!configurationReady)
            { LastStatus = reason; Debug.LogWarning("[SmartSwitch] " + reason, this); return; }
            SceneManager.sceneLoaded += OnSceneLoaded;
            serviceAttempts = 0;
            TryMount();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            configurationReady = false;
            Unmount();
        }

        /// <summary>Optional Bootstrap-ready hook when the native game services are constructed unusually late.</summary>
        public void RebindFromNative()
        {
            if (!Application.isPlaying || !isActiveAndEnabled) return;
            configurationReady = ValidateConfiguration(out var reason);
            if (!configurationReady) { LastStatus = reason; Unmount(); return; }
            Unmount(); serviceAttempts = 0; nextServiceProbe = 0; TryMount();
        }

        private void OnSceneLoaded(Scene newScene, LoadSceneMode mode)
        {
            // One resolve per loaded scene; supports Bootstrap-owned services.
            serviceAttempts = 0;
            nextServiceProbe = 0;
            if (bound) RefreshAuthorityReferences();
            else TryMount();
        }

        private static T UniqueActive<T>() where T : MonoBehaviour
        {
            T chosen = null;
            foreach (T item in UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None))
            {
                if (!item || !item.isActiveAndEnabled) continue;
                if (chosen) return null;  // Do not guess among multiple gameplay managers.
                chosen = item;
            }
            return chosen;
        }

        private void TryMount()
        {
            if (!configurationReady || bound || mounting || serviceAttempts >= 16 || !isActiveAndEnabled) return;
            mounting = true;
            try
            {
                serviceAttempts++;
                nextServiceProbe = Time.unscaledTime + (serviceAttempts <= 4 ? .5f : 2f);
                levels = levelManager ? levelManager : UniqueActive<LevelGamePlayManager>();
                controls = gameplay ? gameplay : UniqueActive<SparkGameplayController>();
                if (!levels || !controls || !levels.LayoutLoader || !levels.CircuitSystem)
                { LastStatus = "Waiting for unique gameplay services / Inspector references"; return; }
                loader = levels.LayoutLoader;
                circuit = levels.CircuitSystem;
                loader.LayoutLoaded += OnLayoutLoaded;
                loader.LayoutUnloaded += OnLayoutUnloaded;
                circuit.TopologyChanged += OnTopologyChanged;
                circuit.ConnectionCreated += OnConnectionCreated;
                bound = true;
                OnLayoutLoaded(loader.ActiveLayout);
                LastStatus = "Native layout and circuit bound";
            }
            finally { mounting = false; }
        }

        /// <summary>Optional native startup hook if a device operator is mounted after LayoutLoaded.
        /// Call only when owner topology changes, not on Update.</summary>
        public void RefreshNativeAuthority() { if (bound) RefreshAuthorityReferences(); }

        private void RefreshAuthorityReferences()
        {
            // Only during scene/layout ownership changes; never on each frame.
            hubs = UnityEngine.Object.FindObjectsByType<SparkEngineeringControlHub>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            directors = UnityEngine.Object.FindObjectsByType<SparkNativeWireDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            performers = UnityEngine.Object.FindObjectsByType<SparkNativeWireCinematic>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            deviceOperators = UnityEngine.Object.FindObjectsByType<SparkEngineeringDeviceOperator>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        private void Unmount()
        {
            if (loader) { loader.LayoutLoaded -= OnLayoutLoaded; loader.LayoutUnloaded -= OnLayoutUnloaded; }
            if (circuit) { circuit.TopologyChanged -= OnTopologyChanged; circuit.ConnectionCreated -= OnConnectionCreated; }
            bound = false;
            loader = null; circuit = null; levels = null; controls = null;
            hubs = Array.Empty<SparkEngineeringControlHub>();
            directors = Array.Empty<SparkNativeWireDirector>();
            performers = Array.Empty<SparkNativeWireCinematic>();
            deviceOperators = Array.Empty<SparkEngineeringDeviceOperator>();
            OnLayoutUnloaded();
        }

        private void OnLayoutLoaded(SparkLevelLayout newLayout)
        {
            OnLayoutUnloaded();
            layout = newLayout;
            RefreshAuthorityReferences();
            if (!layout) return;
            // A scoped scan of real physical lever components, NOT all SparkSwitch solver contacts.
            layout.GetComponentsInChildren(true, levers);
            for (int i = 0; i < levers.Count; i++)
                if (levers[i]) Register(levers[i].Switch);
            layout.GetComponentsInChildren(true, overrides);
            for (int i = 0; i < overrides.Count; i++)
                if (overrides[i] && overrides[i].TryGetComponent<SparkSwitch>(out var sw)) Register(sw);
            levers.Clear(); overrides.Clear();
            if (verboseLogging) Debug.Log("[SmartSwitch] Player latching candidates: " + CandidateCount, this);
        }

        private void OnLayoutUnloaded()
        {
            ReleaseAll();
            candidates.Clear(); byId.Clear(); levers.Clear(); overrides.Clear();
            nextOrdinal = 0;
            layout = null;
            WiredCount = VisibleCount = OverflowCount = 0;
        }

        private void Register(SparkSwitch source)
        {
            if (!layout || !source || !source.transform.IsChildOf(layout.transform)) return;
            int id = source.GetInstanceID();
            if (byId.TryGetValue(id, out var old))
            {
                if (old.Source == source) return;
                Release(old);
                byId.Remove(id);
                candidates.Remove(old);
            }
            // Runtime slot replacement can destroy a candidate without a separate unload event.
            for (int i = candidates.Count - 1; i >= 0; i--)
            {
                Candidate stale = candidates[i];
                if (stale.Source) continue;
                Release(stale);
                byId.Remove(stale.InstanceId);
                candidates.RemoveAt(i);
            }
            if (!SparkSmartSwitchBinding.TryResolve(source, out var lever, out var interaction, out var marker))
                return;
            int ordinal = ++nextOrdinal;
            string label = marker && !string.IsNullOrWhiteSpace(marker.DisplayLabel)
                ? marker.DisplayLabel : "SWITCH " + ordinal;
            Transform anchor = marker && marker.WorldAnchor ? marker.WorldAnchor :
                lever && lever.LeverTransform ? lever.LeverTransform : source.transform;
            // Do not track a transform from another layout.
            if (!anchor || !anchor.IsChildOf(layout.transform)) anchor = source.transform;
            var entry = new Candidate { Source = source, InstanceId = id, Lever = lever, Interaction = interaction,
                Binding = marker, Anchor = anchor, Label = label };
            candidates.Add(entry);
            byId.Add(id, entry);
        }

        /// <summary>Optional workstation-placement notification for a switch whose terminals are not
        /// parented beneath its switch object. Eligibility and current-layout ownership are still enforced.</summary>
        public bool RegisterPlacedSwitch(SparkSwitch source)
        {
            if (!bound || !layout || loader.ActiveLayout != layout || !source) return false;
            Register(source);
            return byId.ContainsKey(source.GetInstanceID());
        }

        // Handles runtime-placed switches once an actual graph edge is committed.
        private void OnConnectionCreated(SparkCircuitConnection connection)
        {
            if (!bound || !layout || loader.ActiveLayout != layout || !connection.IsValid) return;
            if (connection.A) Register(connection.A.GetComponentInParent<SparkSwitch>(true));
            if (connection.B) Register(connection.B.GetComponentInParent<SparkSwitch>(true));
        }

        private bool IsWired(SparkSwitch source) =>
            circuit && source && source.InputTerminal && source.OutputTerminal &&
            source.InputTerminal != source.OutputTerminal && source.HasBothConnections &&
            SparkSmartSwitchRules.IsWired(source.InputConnectionCount > 0,
                                        source.OutputConnectionCount > 0);

        private void OnTopologyChanged()
        {
            // Release disconnected widgets immediately (no stale click possible before LateUpdate).
            foreach (var entry in candidates)
                if (entry.View && !IsWired(entry.Source)) Release(entry);
        }

        private bool WorkbenchAllowed()
        {
            if (!bound || !layout || !levels || !controls || !loader || !circuit ||
                loader.ActiveLayout != layout || levels.LayoutLoader != loader ||
                levels.CircuitSystem != circuit ||
                !controls.isActiveAndEnabled || !levels.isActiveAndEnabled ||
                (!levels.IsPlaying && !(levels.IsCompleted && !levels.PreventInteractionAfterCompletion)))
                return false;
            return UnityEngine.EventSystems.EventSystem.current &&
                   UnityEngine.EventSystems.EventSystem.current.isActiveAndEnabled &&
                   !SparkCircuitGate.IsBlockingGameplayInput &&
                   !SparkUIManager.SuppressWorkbenchAnnotations &&
                   (!SparkUIManager.Instance || !SparkUIManager.Instance.IsGameplayInputBlocked);
        }

        private bool AIHasOwnership()
        {
            foreach (var h in hubs) if (h && h.IsExecuting) return true;
            foreach (var d in directors) if (d && d.IsBusy) return true;
            foreach (var p in performers) if (p && p.IsPerforming) return true;
            foreach (var d in deviceOperators) if (d && d.IsBusy) return true;
            return false;
        }

        private bool InputBusy() => SignalWireBuilder.AnyWireDrawing ||
            controls.HasActiveInteraction || AIHasOwnership();

        private bool PlayerPermission(Candidate e)
        {
            if (!e.Source || !e.Source.isActiveAndEnabled || !e.Source.InteractionsEnabled ||
                !e.Source.ElectricalEnabled || !e.Source.transform.IsChildOf(layout.transform)) return false;
            bool explicitLatching = e.Binding && e.Binding.ControlPermission ==
                SparkSmartSwitchBinding.Permission.IncludePlayerLatchingSwitch;
            if (!explicitLatching && (!e.Lever || !e.Interaction)) return false;
            if (e.Binding && (!e.Binding.isActiveAndEnabled ||
                e.Binding.ControlPermission == SparkSmartSwitchBinding.Permission.Exclude)) return false;
            if (e.Interaction && (!e.Interaction.isActiveAndEnabled || !e.Interaction.IsInteractable)) return false;
            if (e.Lever && (!e.Lever.isActiveAndEnabled || e.Lever.Switch != e.Source ||
                e.Lever.IndexedSwitch || e.Lever.PositionCount != 2)) return false;
            return true;
        }

        private void LateUpdate()
        {
            if (!configurationReady) return;
            if (!bound)
            {
                if (Time.unscaledTime >= nextServiceProbe) TryMount();
                return;
            }
            // Direct layout replacement need not emit LayoutUnloaded; identity check prevents stale views.
            if (!levels || !controls || !loader || !circuit ||
                levels.LayoutLoader != loader || levels.CircuitSystem != circuit)
            {
                Unmount(); serviceAttempts = 0; nextServiceProbe = 0; return;
            }
            if (loader.ActiveLayout != layout) OnLayoutLoaded(loader.ActiveLayout);
            if (candidates.Count == 0) return;
            if (!WorkbenchAllowed()) { ReleaseAll(); VisibleCount = WiredCount = OverflowCount = 0; return; }

            Camera worldCamera = worldCameraOverride ? worldCameraOverride : controls.InteractionCamera;
            if (!worldCamera || !worldCamera.isActiveAndEnabled || !canvas || !canvas.isActiveAndEnabled ||
                !TrySafeRect(out var safe, out var uiCamera, out float minLocalHeight))
            { ReleaseAll(); VisibleCount = WiredCount = OverflowCount = 0; return; }

            bool busy = InputBusy();
            int placed = 0, wired = 0, overflow = 0;

            // First pass frees views which no longer belong to a usable switch.
            foreach (var e in candidates)
            {
                if (e.View && (!PlayerPermission(e) || !IsWired(e.Source))) Release(e);
                else if (busy && e.Adjusting && e.View) e.View.Draw(e.Source.IsClosed, false);
                e.PlacementPriority = e.Adjusting ? 0 : e.Pinned ? 1 : 2;
            }

            // First priority: active adjustment, then pinned controls, then automatic projections.
            // No sorting allocations; drag stays under the finger while other controls avoid it.
            for (int priority = 0; priority < 3; priority++)
            for (int i = 0; i < candidates.Count; i++)
            {
                Candidate e = candidates[i];
                if (e.PlacementPriority != priority) continue;
                if (!PlayerPermission(e) || !IsWired(e.Source)) continue;
                wired++;
                if(e.BodySmoothing)
                {
                    float k=1f-Mathf.Exp(-Mathf.Max(0f,Time.unscaledDeltaTime)/.035f);
                    e.NormalizedPosition=Vector2.Lerp(e.NormalizedPosition,e.GoalPosition,k);
                    e.Scale=Mathf.Lerp(e.Scale,e.GoalScale,k);
                    if((e.NormalizedPosition-e.GoalPosition).sqrMagnitude<.0000001f && Mathf.Abs(e.Scale-e.GoalScale)<.0001f)
                    {e.NormalizedPosition=e.GoalPosition;e.Scale=e.GoalScale;e.BodySmoothing=false;}
                }
                Vector2 local;
                if (e.Pinned) local = SparkSmartSwitchRules.PositionFromNormalized(e.NormalizedPosition, safe);
                else
                {
                    if (!e.Anchor) { Release(e); continue; }
                    Vector3 point = worldCamera.WorldToScreenPoint(e.Anchor.position);
                    if (point.z <= 0 || !worldCamera.pixelRect.Contains(new Vector2(point.x, point.y)))
                    { Release(e); continue; }
                    Vector2 screen = new Vector2(point.x, point.y + screenOffsetPixels);
                    if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, uiCamera, out local))
                    { Release(e); continue; }
                }

                SparkSmartSwitchView view = e.View ? e.View : GetFreeView();
                if (!view) { overflow++; continue; }
                view.SetPresentation(e.Compact);
                Vector2 size = view.ApplyTouchScale(minLocalHeight, e.Scale, safe.size);
                if (!SparkSmartSwitchRules.TryPlace(local, size, safe, occupied, placed, controlGap, out var final))
                { Release(e); overflow++; continue; }
                if (!e.View) { e.View = view; view.Bind(this, e.Source, e.Label); }
                if ((view.Rect.anchoredPosition - final).sqrMagnitude > .01f)
                    view.Rect.anchoredPosition = final;
                occupied[placed++] = new Rect(final - size * .5f, size);
                view.Draw(e.Source.IsClosed, SparkSmartSwitchRules.IsInteractive(true, true, true, busy));
            }
            VisibleCount = placed; WiredCount = wired; OverflowCount = overflow;
        }

        private bool TrySafeRect(out Rect safe, out Camera uiCamera, out float minLocalHeight)
        {
            safe = default; minLocalHeight = 0;
            Canvas rootCanvas = canvas.rootCanvas;
            uiCamera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
            if (rootCanvas.renderMode == RenderMode.WorldSpace ||
                (rootCanvas.renderMode == RenderMode.ScreenSpaceCamera && !uiCamera)) return false;
            Rect s = Screen.safeArea;
            Vector2 p0 = s.min + Vector2.one * safeMarginPixels;
            Vector2 p1 = s.max - Vector2.one * safeMarginPixels;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, p0, uiCamera, out var a) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(root, p1, uiCamera, out var b) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(root, p0 + Vector2.up * minimumTouchHeightPixels,
                    uiCamera, out var touchPoint)) return false;
            minLocalHeight = Mathf.Abs(touchPoint.y - a.y);
            Rect r = root.rect;
            float x0 = Mathf.Max(r.xMin, Mathf.Min(a.x, b.x));
            float y0 = Mathf.Max(r.yMin, Mathf.Min(a.y, b.y));
            float x1 = Mathf.Min(r.xMax, Mathf.Max(a.x, b.x));
            float y1 = Mathf.Min(r.yMax, Mathf.Max(a.y, b.y));
            if (x1 <= x0 || y1 <= y0) return false;
            safe = Rect.MinMaxRect(x0, y0, x1, y1);
            return true;
        }

        private SparkSmartSwitchView GetFreeView()
        {
            if (views == null) return null;
            foreach (var v in views) if (v && !v.InUse) return v;
            return null;
        }

        private static void Release(Candidate e)
        { e.Adjusting = false; e.BodySmoothing=false; if (e.View) e.View.Release(); e.View = null; }

        private void ReleaseAll()
        {
            foreach (var e in candidates) Release(e);
            if (views != null) foreach (var v in views) if (v) v.Release();
            VisibleCount = 0;
        }

        // Move/resize are presentation only. Candidate state survives pooled view release/rebind.
        private bool TryAdjustmentCandidate(SparkSwitch source, SparkSmartSwitchView view, int revision,
            out Candidate e)
        {
            e = null;
            return source && view && view.HasAdjustment && view.BindingRevision == revision &&
                WorkbenchAllowed() && !InputBusy() && byId.TryGetValue(source.GetInstanceID(), out e) &&
                e.Source == source && e.View == view && PlayerPermission(e) && IsWired(source);
        }

        internal bool BeginAdjustment(SparkSwitch source, SparkSmartSwitchView view, int revision,
            int pointer, bool resize, Vector2 screen)
        {
            if (!TryAdjustmentCandidate(source, view, revision, out var e) || e.Adjusting ||
                (resize && view.IsCompact) || !canvas || !TrySafeRect(out _, out var camera, out _) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, camera, out var local))
                return false;
            e.Adjusting = true;
            e.BodySmoothing=false;
            e.Resizing = resize;
            e.AdjustmentPointer = pointer;
            e.AdjustmentRevision = revision;
            e.StartPointer = local;
            e.StartCenter = view.Rect.anchoredPosition;
            e.StartSize = view.Rect.rect.size * view.Rect.localScale.x;
            e.StartScale = e.Scale;
            return true;
        }

        internal bool UpdateAdjustment(SparkSwitch source, SparkSmartSwitchView view, int revision,
            int pointer, Vector2 screen)
        {
            if (!TryAdjustmentCandidate(source, view, revision, out var e) || !e.Adjusting ||
                e.AdjustmentPointer != pointer || e.AdjustmentRevision != revision ||
                !canvas || !TrySafeRect(out var safe, out var camera, out _) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, camera, out var local))
                return false;
            Vector2 delta = local - e.StartPointer;
            if (e.Resizing)
                e.Scale = SparkSmartSwitchRules.ClampUserScale(e.StartScale *
                    (1f + 2f * (delta.x - delta.y) / Mathf.Max(1f, e.StartSize.x + e.StartSize.y)));
            // Resizing also pins the center, so camera motion cannot displace the chosen position.
            e.Pinned = true;
            e.NormalizedPosition = SparkSmartSwitchRules.NormalizePosition(
                e.StartCenter + (e.Resizing ? Vector2.zero : delta), safe);
            return true;
        }

        internal bool RebaseBodyAdjustment(SparkSwitch source,SparkSmartSwitchView view,int revision,int oldPointer,int newPointer,Vector2 screen)
        {
            if(!TryAdjustmentCandidate(source,view,revision,out var e) || !e.Adjusting ||
               e.AdjustmentPointer!=oldPointer || e.AdjustmentRevision!=revision ||
               !TrySafeRect(out var safe,out var cam,out _) ||
               !RectTransformUtility.ScreenPointToLocalPointInRectangle(root,screen,cam,out var local))return false;
            e.AdjustmentPointer=newPointer;e.StartPointer=local;e.StartCenter=view.Rect.anchoredPosition;
            e.StartScale=e.Scale;e.BodySmoothing=false;
            e.NormalizedPosition=SparkSmartSwitchRules.NormalizePosition(e.StartCenter,safe);e.Pinned=true;
            return true;
        }

        internal bool UpdateBodyAdjustment(SparkSwitch source,SparkSmartSwitchView view,int revision,int pointer,Vector2 screen,float ratio)
        {
            if(!TryAdjustmentCandidate(source,view,revision,out var e) || !e.Adjusting ||
               e.AdjustmentPointer!=pointer || e.AdjustmentRevision!=revision ||
               !TrySafeRect(out var safe,out var cam,out _) ||
               !RectTransformUtility.ScreenPointToLocalPointInRectangle(root,screen,cam,out var local) ||
               (float.IsNaN(ratio)||float.IsInfinity(ratio)) || ratio<=0f)return false;
            if(!e.Pinned){e.NormalizedPosition=SparkSmartSwitchRules.NormalizePosition(view.Rect.anchoredPosition,safe);e.Pinned=true;}
            e.GoalScale=SparkSmartSwitchRules.ClampUserScale(e.StartScale*ratio);
            e.GoalPosition=SparkSmartSwitchRules.NormalizePosition(e.StartCenter+local-e.StartPointer,safe);
            e.BodySmoothing=true;return true;
        }

        internal bool BodyWheel(SparkSwitch source,SparkSmartSwitchView view,int revision,float factor)
        {
            if(!TryAdjustmentCandidate(source,view,revision,out var e) || e.Adjusting ||
               !TrySafeRect(out var safe,out _,out _) || (float.IsNaN(factor)||float.IsInfinity(factor)) || factor<=0f)return false;
            if(!e.Pinned){e.NormalizedPosition=SparkSmartSwitchRules.NormalizePosition(view.Rect.anchoredPosition,safe);e.Pinned=true;}
            e.GoalPosition=e.NormalizedPosition;
            e.GoalScale=SparkSmartSwitchRules.ClampUserScale((e.BodySmoothing?e.GoalScale:e.Scale)*factor);
            e.BodySmoothing=true;return true;
        }

        internal void EndAdjustment(SparkSwitch source, SparkSmartSwitchView view, int revision, int pointer)
        {
            if (source && byId.TryGetValue(source.GetInstanceID(), out var e) && e.Source == source &&
                e.View == view && e.Adjusting && e.AdjustmentRevision == revision && e.AdjustmentPointer == pointer)
                e.Adjusting = false;
        }

        internal bool ResetAdjustment(SparkSwitch source, SparkSmartSwitchView view, int revision)
        {
            if (!TryAdjustmentCandidate(source, view, revision, out var e) || e.Adjusting) return false;
            e.Pinned = false;
            e.BodySmoothing=false;
            e.Scale = 1f;
            return true;
        }

        /// <summary>Pure UI presentation change. Preserves the native switch and topology.</summary>
        internal bool TryTogglePresentation(SparkSwitch source, SparkSmartSwitchView view)
        {
            if (!source || !view || !view.HasCorner || !WorkbenchAllowed() || InputBusy() ||
                !byId.TryGetValue(source.GetInstanceID(), out var e) || e.Source != source ||
                e.View != view || e.Adjusting || !PlayerPermission(e) || !IsWired(source))
                return false;
            e.Compact = !e.Compact;
            view.SetPresentation(e.Compact);
            view.Draw(source.IsClosed, true);
            return true;
        }

        /// <summary>Called only by a currently bound, pointer-armed native uGUI view.
        /// This does not call SetState, ToggleState, a solver, or a lever animator directly.</summary>
        internal bool TryToggle(SparkSwitch source, SparkSmartSwitchView view)
        {
            if (!source || !view || view.IsCompact || !WorkbenchAllowed() ||
                !byId.TryGetValue(source.GetInstanceID(), out var e) || e.Source != source ||
                e.View != view || e.Adjusting || !PlayerPermission(e) || !IsWired(source) ||
                !SparkSmartSwitchBinding.TryResolve(source, out _, out _, out _) ||
                Time.unscaledTime < e.NextToggle)
            { LastStatus = "Toggle rejected: stale, unavailable or incomplete connection"; return false; }

            // Scene/layout bound native ownership cache; no global scene scan during a tap.
            if (InputBusy()) { LastStatus = "Toggle rejected: active tool or AI operation"; return false; }

            SparkToolType tool = controls.ToolController ? controls.ToolController.ActiveToolType : SparkToolType.Select;
            Vector3 hit = e.Anchor ? e.Anchor.position : source.transform.position;
            var context = new SparkInteractionContext(controls, source, SparkInteractionType.Toggle,
                tool, hit, Vector3.up, controls.PointerPosition, source.gameObject);

            bool before = source.IsClosed;
            e.NextToggle = Time.unscaledTime + minimumToggleInterval;
            // Native guard, native switch state, native electrical configuration invalidation.
            SparkResult result = source.Toggle(in context);
            bool changed = source && source.IsClosed != before;
            if (result.Succeeded && changed)
            {
                NativeToggleCount++;
                LastStatus = source.IsClosed ? "Switch closed" : "Switch open";
                if (e.View == view) view.Draw(source.IsClosed, true);
                return true;
            }
            LastStatus = result.Succeeded ? "Native switch state unchanged" : result.Message;
            if (verboseLogging) Debug.Log("[SmartSwitch] " + LastStatus, this);
            return false;
        }
    }
}
