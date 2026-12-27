using System;
using System.Collections.Generic;
using System.Linq;
using ProjectSpark.Gameplay.Shelf;
using ProjectSpark.AI.Tutorial;
using ProjectSpark.Gameplay;
using ProjectSpark.Circuit;
using ProjectSpark.SparkV5.Pro;
using UnityEngine;

namespace ProjectSpark.UI.VisualTeaching
{
    /// <summary>Read-only current-level whiteboard. Never creates or completes native circuit actions.</summary>
    [DisallowMultipleComponent]
    public sealed class SparkDrawCurrentLevel : MonoBehaviour
    {
        [SerializeField] private LevelGamePlayManager levelGameplayManager;
        [Tooltip("Prefer the loaded layout in our single-scene system; gameplay manager is fallback.")]
        [SerializeField] private SparkLevelLayoutLoader levelLoader;
        [SerializeField] private SparkVisualTeachingManager teachingManager;
        [SerializeField] private SparkLevelDrawingAsset[] drawings = Array.Empty<SparkLevelDrawingAsset>();
        [SerializeField] private bool openWhiteboard = true;
        [SerializeField] private bool logMissingDrawing = true;
        [Header("Level Switching")]
        [SerializeField] private bool redrawOnActiveLevelChange = true;
        [Tooltip("If enabled, starts drawing when a level becomes available, even before the button is pressed.")]
        [SerializeField] private bool drawOnFirstLevel = false;
        [SerializeField, Min(0.05f)] private float checkIntervalSeconds = 0.25f;
        [SerializeField] private int currentPage;

        private string lastDisplayedLevelId = "";
        private bool hasDrawn, generatedPage, objectivesOnly, wiring, firstDrawAttempted;
        private SparkLevelLayout lastDisplayedLayout;
        private SparkTeachingView currentView;
        private int displayedEvidence, boardPage, displayedPageCount;
        private float nextCheckTime, nextWarningTime;
        private SparkProExecutive activeOwner;
        private SparkNativeTeachingV5 nativeMap;
        private SparkLevelLayout nativeMapLayout;
        private SparkLevelSceneBindings nativeBindings;
        private bool nativeMapDirty, nativeRefreshPending;
        private SparkNativeTeachingV5 liveMap;
        private SparkLevelLayout liveLayout;
        private int liveTopology=-1;
        private int livePage;
        private SparkCircuitSystem observedCircuit;
        private bool liveTopologyPending, liveWaiting;
        private void MarkLiveTopologyV12(){liveTopologyPending=true;if(!wiring)MarkNativeDirty();}
        private void ObserveLiveCircuitV12(SparkCircuitSystem circuit)
        {
            if(observedCircuit==circuit)return;
            if(observedCircuit)observedCircuit.TopologyChanged-=MarkLiveTopologyV12;
            observedCircuit=circuit;
            if(observedCircuit)observedCircuit.TopologyChanged+=MarkLiveTopologyV12;
            liveTopologyPending=true;
        }
        private bool LiveEvaluationReadyV12(SparkAILevelContext context)
        {
            var circuit=context.Manager?context.Manager.CircuitSystem:null;
            return context.Definition && context.Layout && context.Layout.LevelDefinition==context.Definition &&
                context.HasEvaluation && circuit && !circuit.IsTopologyDirty;
        }
        private bool WaitForLiveV12(SparkAILevelContext context)
        {
            // Retain live selection and page, but clear stale geometry and sampled voltages.
            if(!liveWaiting || teachingManager.LevelDrawing!=this)
            {
                PresentationSource="LivePendingV12";
                if(!teachingManager.HoldLiveDrawingV12(this))return false;
                liveWaiting=true;
            }
            hasDrawn=true; firstDrawAttempted=true; PresentationSource="LivePendingV12";
            liveMap=null;liveTopologyPending=true;displayedPageCount=0;currentPage=0;
            if(context.Layout && context.Definition && context.Layout.LevelDefinition==context.Definition)
            {
                if(lastDisplayedLayout!=context.Layout)livePage=0;
                lastDisplayedLayout=context.Layout;lastDisplayedLevelId=NormalizeId(context.Definition.LevelId);
            }
            return true;
        }
        private void MarkNativeDirty(){nativeMapDirty=true;nativeRefreshPending=true;liveMap=null;}
        private void UnbindNative()
        {
            if(nativeBindings)nativeBindings.RuntimeBindingsChanged-=MarkNativeDirty;
            nativeBindings=null;
        }
        private SparkNativeTeachingV5 Map(SparkAILevelContext context)
        {
            if (nativeMapLayout != context.Layout || nativeMapDirty)
            {
                UnbindNative();
                nativeMapDirty=false;
                nativeMapLayout = context.Layout;
                nativeMap = null;
                nativeBindings=context.Layout?context.Layout.SceneBindings:null;
                if(nativeBindings)nativeBindings.RuntimeBindingsChanged+=MarkNativeDirty;
                try { nativeMap = SparkNativeTeachingV5.Capture(context.Layout, levelLoader ? levelLoader.ActiveSourcePrefab : null, context.Manager ? context.Manager.CircuitSystem : null); }
                catch (Exception error) { Warn("Native map unavailable: " + error.Message); }
            }
            return nativeMap;
        }
        private int NativeCount(SparkAILevelContext context) => objectivesOnly || !AuthorizationStillValid ? 0 : (Map(context)?.Count ?? 0);
        // Explicit source-proven V3 aliases only. No broad suffix stripping.
        private static string RegistryKey(string id)
        {
            switch (NormalizeId(id).ToLowerInvariant())
            {
                case "level_101_hidden_layers": return "level_101";
                case "level_102_signal_phantom": return "level_102";
                case "level_103_power_core": return "level_103";
                case "level_104_memory_matrix": return "level_104";
                default: return NormalizeId(id);
            }
        }
        public static string AuditSemanticRoleTopology(SparkLevelDefinition definition,SparkLevelLayout authored)
            =>SparkNativeBindingTopology.AuditRoleContract(definition,authored);
        public static string[] RunUniversalDrawStructuralChecks()
            =>new[]{SparkNativeBindingTopology.TestGraph(),SparkNativeBindingTopology.TestRoleContracts(),SparkNativeCircuitIntelligence.SelfTest()};
        public static string TeachingRegistryKey(string id) => RegistryKey(id);

        // Editor-driven runtime inspection of the same reference map used by LEVEL DRAW.
        // No player wire, slot, native registration, solver or objective commands.
        [Serializable]
        public sealed class RuntimeDrawAudit
        {
            public int level, nativePages, validPages, invalidPages, worldPages, strokeCount, guideCount, routeCount,
                livePages, liveValidPages, liveInvalidPages, conflicts=-1, mergedAliases, pendingPorts=-1, pendingDevices=-1,
                proposedConnections, nativePairs, pendingNativePairs, stagedNativePairs, nativeSocketPairs, emptySlots, wireCount, satisfiedObjectives, totalObjectives;
            public bool presented, electricalReady, unchanged;
            public string levelId, kind, presentation, outcome, detail;
            public string manualPair,manualEvidence,manualInputStyle;
            public int manualCandidates,manualPickable;
            public bool manualPreview,manualCancel,manualInvalidRelease,manualCommit,manualDuplicateGuard,manualRemoval,manualRegistryRestored,manualSlotsRestored,manualBuilderIdle;
            public bool manualCleanupUnsafe,manualElectricalReady;
        }
#if UNITY_EDITOR
        // Only exposes source-backed candidates to the separate Editor QA runner.
        // This whiteboard still never creates or removes a wire.
        public void CopyManualAuditPairs(List<(SparkTerminal a,SparkTerminal b,string evidence)> output)
        {
            if(output==null)throw new ArgumentNullException(nameof(output));
            output.Clear();
            var context=ResolveContext();
            if(!Application.isPlaying||!context.Layout||!context.Definition||!context.Manager||
                !levelLoader||!levelLoader.ActiveSourcePrefab)return;
            var map=SparkNativeTeachingV5.Capture(context.Layout,levelLoader.ActiveSourcePrefab,context.Manager.CircuitSystem);
            map?.CopyManualAuditPairs(output);
        }
#endif
        public RuntimeDrawAudit AuditCurrentRuntime()
        {
            var result=new RuntimeDrawAudit{outcome="FAIL",detail=""};
            var context=ResolveContext();
            if(!Application.isPlaying||!context.Definition||!context.Layout||!context.Manager||!levelLoader||
                !levelLoader.ActiveSourcePrefab||!context.Manager.CircuitSystem)
            {result.detail="No unique ready native level context";return result;}
            var l=context.Layout;var circuit=context.Manager.CircuitSystem;
            result.level=context.Definition.LevelNumber;result.levelId=context.Definition.LevelId;
            var issues=new List<string>();
            var slots=l.GetComponentsInChildren<SparkShelfSlot>(true).Where(x=>x&&x.Kind==SparkShelfSlotKind.Workstation).ToArray();
            result.emptySlots=slots.Count(x=>!x.Occupant);
            string Snapshot()
            {
                var edges=new List<SparkCircuitConnection>();circuit.CopyConnections(edges);
                return circuit.TopologyVersion+"|"+string.Join(";",edges.Where(x=>x.Kind==SparkConnectionKind.Wire)
                    .Select(x=>x.Id+":"+(x.A?x.A.GetInstanceID():0)+":"+(x.B?x.B.GetInstanceID():0)).OrderBy(x=>x,StringComparer.Ordinal))+
                    "|"+string.Join(";",slots.Select(x=>x.GetInstanceID()+":"+(x.Occupant?x.Occupant.GetInstanceID():0)+":"+
                    (x.InstalledItem?x.InstalledItem.GetInstanceID():0)));
            }
            var wires=new List<SparkCircuitConnection>();circuit.CopyConnections(wires);
            result.wireCount=wires.Count(x=>x.Kind==SparkConnectionKind.Wire);
            string before=Snapshot();
            result.presented=TryShowActiveLevel()&&PresentedLevelId==NormalizeId(context.Definition.LevelId);
            result.presentation=PresentationSource;
            var map=Map(context);
            if(map!=null)
            {
                result.kind=map.AuditKind;result.conflicts=map.AuditConflicts;result.mergedAliases=map.AuditMergedAliases;
                result.pendingPorts=map.AuditPendingPorts;result.pendingDevices=map.AuditPendingDevices;
                result.nativePairs=map.AuditNativePairs;result.pendingNativePairs=map.AuditPendingNativePairs;result.stagedNativePairs=map.AuditStagedNativePairs;result.nativeSocketPairs=map.AuditSocketPairs;
                result.proposedConnections=map.AuditProposedConnections;
                result.nativePages=map.Count;
                InspectPages(map,false);
            }
            else issues.Add("No native reference map");
            // A live snapshot is audited as data, including the fresh empty-wire case.
            var live=SparkNativeTeachingV5.CaptureLive(l,circuit,levelLoader.ActiveSourcePrefab);
            if(live!=null){result.livePages=live.Count;InspectPages(live,true);}
            else issues.Add("Live registry map unavailable");
            result.unchanged=before==Snapshot()&&context.Manager.ActiveLevel==context.Definition&&levelLoader.ActiveLayout==l;
            result.electricalReady=context.Manager.HasCurrentElectricalEvaluation;
            result.satisfiedObjectives=context.Manager.SatisfiedTargetCount;result.totalObjectives=context.Definition.TargetCount;
            if(!result.presented)issues.Add("Default LEVEL DRAW presentation unavailable");
            if(map!=null&&result.presentation!="NativeV7")issues.Add("Default presentation did not use native reference");
            if(!teachingManager||!teachingManager.NativeWorldReady)issues.Add("Native 3D presenter not ready");
            if((result.proposedConnections>0||result.nativePairs>0||result.stagedNativePairs>0)&&result.routeCount==0)issues.Add("No connection route guides");
            if(!result.unchanged)issues.Add("Native topology or slot snapshot changed during audit");
            if(!result.electricalReady)issues.Add("No current native electrical evaluation");
            if(result.conflicts>0)issues.Add("Unresolved binding conflicts");
            if(result.pendingPorts>0||result.pendingDevices>0||result.pendingNativePairs>0)issues.Add("Pending physical endpoints or devices");
            if(result.stagedNativePairs>0)issues.Add("Exact authored stage reference; inactive electrical state not exercised");
            if(result.kind=="INVENTORY_ONLY")issues.Add("Inventory only; full circuit absent");
            if(result.worldPages==0)issues.Add("No native world guides");
            if(result.kind=="SEMANTIC_PROPOSAL"||result.kind=="PASSIVE_PROPOSAL")issues.Add("Proposed topology; electrical acceptance not run");
            result.outcome=!result.presented||!result.unchanged||result.invalidPages>0||result.liveInvalidPages>0?"FAIL":
                issues.Count>0?"PARTIAL":"PASS_DRAW_STRUCTURE";
            result.detail=string.Join(" | ",issues);
            return result;

            void InspectPages(SparkNativeTeachingV5 source,bool isLive)
            {
                for(int i=0;i<source.Count;i++)
                {
                    try
                    {
                        var plan=source.Build(i);
                        if(!SparkTeachingValidator.Validate(plan,out string error))throw new InvalidOperationException(error);
                        var v=plan.schematic?.engineering;
                        if(v==null||v.layout!=l||v.strokes.Count==0)throw new InvalidOperationException("Missing or foreign native geometry");
                        bool Own(Transform t)=>t&&(t==l.transform||t.IsChildOf(l.transform));
                        foreach(var stroke in v.strokes)
                            if(stroke.points==null||stroke.points.Length<2||stroke.group<0||stroke.group>=v.groups||
                                stroke.points.Any(p=>!SparkEngineeringVisualV6.Finite(new Vector3(p.x,p.y,0))||p.x<0||p.x>1||p.y<0||p.y>1))
                                throw new InvalidOperationException("Invalid stroke");
                        foreach(var guide in v.guides)
                            if(guide.group<0||guide.group>=v.groups||(!guide.a&&!guide.path)||
                                (guide.a&&!Own(guide.a))||(guide.b&&!Own(guide.b))||(guide.anchor&&!Own(guide.anchor))||
                                (guide.path&&!Own(guide.path.transform))||!SparkEngineeringVisualV6.Finite(guide.localOffsetA)||!SparkEngineeringVisualV6.Finite(guide.localOffsetB))
                                throw new InvalidOperationException("Invalid or foreign world guide");
                        if(isLive){result.liveValidPages++;continue;}
                        result.validPages++;result.strokeCount+=v.strokes.Count;result.guideCount+=v.guides.Count;
                        result.routeCount+=v.guides.Count(g=>g.path||(g.b&&!g.footprint));
                        if(v.HasWorld)result.worldPages++;
                    }
                    catch(Exception e)
                    {
                        if(isLive)result.liveInvalidPages++;else result.invalidPages++;
                        if(issues.Count<12)issues.Add((isLive?"Live":"Reference")+" page "+(i+1)+": "+e.Message);
                    }
                }
            }
        }

        public int CurrentPage => currentPage;
        public string PresentedLevelId => hasDrawn && teachingManager && teachingManager.LevelDrawing == this ? lastDisplayedLevelId : "";
        public string PresentationSource { get; private set; } = "None";

        public int PageCount
        {
            get
            {
                var context = ResolveContext();
                if (!context.Definition) return 0;
                if (hasDrawn && !ChangedLevel(context) && teachingManager && teachingManager.LevelDrawing == this &&
                    currentView != SparkTeachingView.WorldOnly) return displayedPageCount;
                var drawing = FindCompatibleDrawing(context.Definition);
                return NativeCount(context) + (!objectivesOnly && drawing && drawing.PageCount > 0 ? drawing.PageCount :
                    SparkAILevelVisuals.ObjectivePageCount(context.Definition));
            }
        }
        public string CurrentLevelId
        {
            get
            {
                var level = ResolveContext().Definition;
                return level ? (level.LevelId ?? "").Trim() : "";
            }
        }

        // Only the native level_N convention is canonicalized (01 == 1).
        // Other stable identifiers stay literal; ambiguous normalized IDs never pick a winner.
        public static string NormalizeId(string value)
        {
            string id = (value ?? "").Trim();
            if (!id.StartsWith("level_", StringComparison.OrdinalIgnoreCase) || id.Length <= 6) return id;
            for (int i = 6; i < id.Length; i++) if (id[i] < '0' || id[i] > '9') return id;
            if (int.TryParse(id.Substring(6), out int n) && n > 0) return "level_" + n;
            return id;
        }

        private SparkAILevelContext ResolveContext()
        {
            Resolve();
            return SparkAILevelContext.Capture(levelGameplayManager, levelLoader);
        }

        private static T Unique<T>() where T : MonoBehaviour
        {
            var all = FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            T match = null;
            foreach (var item in all)
            {
                if (!item || !item.gameObject.scene.IsValid() || !item.gameObject.scene.isLoaded) continue;
                if (match) return null;
                match = item;
            }
            return match;
        }

        private void Awake() => Resolve();
        private void OnEnable() { nextCheckTime = 0f; Resolve(); }
        private void OnDisable(){ObserveLiveCircuitV12(null);liveWaiting=false;UnbindNative();nativeMap=null;nativeMapLayout=null;nativeMapDirty=true;nativeRefreshPending=true;liveMap=null;}

        private void Resolve()
        {
            if (!levelGameplayManager) levelGameplayManager = Unique<LevelGamePlayManager>();
            if (levelGameplayManager && levelGameplayManager.LayoutLoader) levelLoader = levelGameplayManager.LayoutLoader;
            else if (!levelLoader) levelLoader = Unique<SparkLevelLayoutLoader>();
            if (!teachingManager) teachingManager = Unique<SparkVisualTeachingManager>();
        }

        internal bool Matches(SparkVisualTeachingManager teacher, LevelGamePlayManager manager)
        {
            Resolve();
            return isActiveAndEnabled && teachingManager == teacher && levelGameplayManager == manager;
        }

        internal bool AuthorizationStillValid => activeOwner && activeOwner.isActiveAndEnabled &&
            !activeOwner.ExamMode && activeOwner.ActiveLevelManager == levelGameplayManager;

        internal bool TeachingPinReadyV12(SparkTerminal pin)=>AuthorizationStillValid&&NativeLayoutStillCurrent&&
            levelGameplayManager.HasCurrentElectricalEvaluation&&pin&&pin.isActiveAndEnabled&&pin.IsElectricalEnabled&&
            pin.Owner&&pin.IsOwnerActive&&pin.transform.IsChildOf(lastDisplayedLayout.transform)&&
            (pin.Owner.transform==lastDisplayedLayout.transform||pin.Owner.transform.IsChildOf(lastDisplayedLayout.transform));
        internal bool TryReadTeachingPin(SparkTerminal pin,out float voltage,out float current)
        {
            voltage=current=0f;
            if(!TeachingPinReadyV12(pin))return false;
            voltage=pin.Voltage;current=pin.Current;
            return SparkEngineeringVisualV6.Finite(new Vector3(voltage,current,0f));
        }

        internal bool NativeLayoutStillCurrent => !liveWaiting && (!wiring || !liveTopologyPending) && !nativeRefreshPending && levelLoader && lastDisplayedLayout &&
            levelLoader.ActiveLayout == lastDisplayedLayout && levelGameplayManager &&
            lastDisplayedLayout.LevelDefinition == levelGameplayManager.ActiveLevel &&
            (!wiring||(levelGameplayManager.HasCurrentElectricalEvaluation && levelGameplayManager.CircuitSystem &&
                !levelGameplayManager.CircuitSystem.IsTopologyDirty&&liveTopology==levelGameplayManager.CircuitSystem.TopologyVersion));
        private bool ChangedLevel(SparkAILevelContext context) =>
            lastDisplayedLayout != context.Layout || !context.Definition || !context.Layout ||
            context.Layout.LevelDefinition != context.Definition || !string.Equals(lastDisplayedLevelId, NormalizeId(context.Definition.LevelId), StringComparison.OrdinalIgnoreCase);

        private void LateUpdate()
        {
            try{RefreshNativeFinal();}
            catch(Exception error){RecoverTeachingFinal(error);}
        }

        private bool RecoverTeachingFinal(Exception error)
        {
            Warn("Optional teaching interrupted: "+error.Message);
            hasDrawn=false;firstDrawAttempted=true;PresentationSource="None";liveMap=null;nativeMap=null;nativeMapDirty=true;nativeRefreshPending=true;
            ObserveLiveCircuitV12(null);UnbindNative();
            if(teachingManager)
            {
                try{teachingManager.ShowLevelUnavailable("Teaching unavailable. Continue with native controls.",false,teachingManager.PanelOpen);}
                catch(Exception cleanup){Debug.LogException(cleanup,this);teachingManager.ClosePanel();}
            }
            return false;
        }

        private void RefreshNativeFinal()
        {
            if (Time.unscaledTime < nextCheckTime) return;
            // Only optional teaching refresh cadence changes; native solver and input remain untouched.
            float minimum=Application.isMobilePlatform ? .25f : .10f;
            nextCheckTime = Time.unscaledTime + Mathf.Max(minimum, checkIntervalSeconds);
            if (hasDrawn && (!teachingManager || teachingManager.LevelDrawing != this))
            {
                hasDrawn = false; PresentationSource = "None";liveMap=null;ObserveLiveCircuitV12(null);UnbindNative();nativeMapDirty=true;liveWaiting=false;
                return; // Explicit Clear or a different teaching lesson owns the canvas now.
            }
            if (!hasDrawn)
            {
                ObserveLiveCircuitV12(null);
                // An opt-in first draw must not replace another lesson or an examination message.
                if (redrawOnActiveLevelChange && drawOnFirstLevel && !firstDrawAttempted && teachingManager &&
                    teachingManager.CanAutoStartLevel)
                    TryShowActiveLevel();
                return;
            }
            if (!AuthorizationStillValid)
            {
                bool exam = activeOwner && activeOwner.ExamMode;
                teachingManager.ShowLevelUnavailable(exam ?
                    "Independent examination: teaching guidance is unavailable." : "Native teaching context ended. Reopen on the active level.",
                    false, teachingManager.PanelOpen);
                hasDrawn = false; PresentationSource = "None";liveMap=null;ObserveLiveCircuitV12(null);UnbindNative();nativeMapDirty=true;liveWaiting=false; return;
            }

            var context = ResolveContext();
            bool changed = ChangedLevel(context);
            // Disabled smart-binding slots cannot raise a binding refresh. Compare cached occupancy
            // at the existing visible teaching cadence; never scan the scene each frame.
            if(!changed && teachingManager.PanelOpen && ((wiring?liveMap:nativeMap)?.SlotStateChanged??false))
                MarkNativeDirty();
            if(wiring)
            {
                ObserveLiveCircuitV12(context.Manager?context.Manager.CircuitSystem:null);
                if(changed && !redrawOnActiveLevelChange)
                {teachingManager.ClearLevelPresentation();hasDrawn=false;ObserveLiveCircuitV12(null);return;}
                // Hidden panels do no snapshot work. Invalid geometry is cleared on reopen.
                if(!teachingManager.PanelOpen)return;
                if(!LiveEvaluationReadyV12(context))
                {
                    if(context.Definition && context.Layout && context.Layout.LevelDefinition==context.Definition)
                        WaitForLiveV12(context);
                    else {teachingManager.ClearLevelPresentation();hasDrawn=false;ObserveLiveCircuitV12(null);}
                    return;
                }
                if(teachingManager.Paused)
                {
                    if(changed||liveTopologyPending||nativeRefreshPending||liveTopology!=observedCircuit.TopologyVersion||displayedEvidence!=Evidence(context))
                        WaitForLiveV12(context);
                    return;
                }
                if(changed||liveWaiting||liveTopologyPending||nativeRefreshPending||liveTopology!=observedCircuit.TopologyVersion||displayedEvidence!=Evidence(context))
                {
                    try{ShowWiring(context,true);}
                    catch(Exception error)
                    {
                        Debug.LogException(error,this);
                        teachingManager.ShowLevelUnavailable("Live drawing interrupted. Continue with native controls.",false);
                        hasDrawn=false;ObserveLiveCircuitV12(null);
                    }
                }
                return;
            }
            ObserveLiveCircuitV12(context.Manager?context.Manager.CircuitSystem:null);
            if (!changed)
            {
                bool refreshNative=nativeRefreshPending && (PresentationSource=="NativeV7" || PresentationSource=="Authored") && teachingManager.PanelOpen && !teachingManager.Paused;
                if (!refreshNative && (!redrawOnActiveLevelChange || !teachingManager.PanelOpen || teachingManager.Paused ||
                    (PresentationSource == "NativeV7" && currentView != SparkTeachingView.WorldOnly) ||
                    (!(generatedPage || wiring) && currentView == SparkTeachingView.WhiteboardOnly) ||
                    displayedEvidence == Evidence(context))) return;
            }
            else if (!redrawOnActiveLevelChange)
            {
                teachingManager.ClearLevelPresentation();
                hasDrawn = false; PresentationSource = "None";liveMap=null; return;
            }

            bool panelOpen = teachingManager.PanelOpen;
            if (changed && wiring && !context.HasEvaluation)
            {
                // Preserve the original stale-world/live-wire safety contract.
                teachingManager.ClearLevelPresentation(); hasDrawn = false; PresentationSource = "None";liveMap=null; return;
            }
            bool shown = currentView == SparkTeachingView.WorldOnly ? ShowWorld(context, changed, true) :
                wiring ? ShowWiring(context) : TryShowLevel(context, changed);
            if (!shown && teachingManager.LevelDrawing == this)
            {
                teachingManager.ClearLevelPresentation(); hasDrawn = false; PresentationSource = "None";
            }
            if (!panelOpen) teachingManager.ClosePanel();
        }

        private int Evidence(SparkAILevelContext context)
        {
            if (!context.HasEvaluation) return -1;
            if (wiring && currentView != SparkTeachingView.WorldOnly)
                {
                    var circuit=context.Manager.CircuitSystem;
                    if(!circuit)return -1;
                    unchecked{return (circuit.TopologyVersion*31+(circuit.IsTopologyDirty?1:0))*31+(liveMap?.LiveSwitchStamp??0);}
                }
            unchecked
            {
                int value = (int)context.Manager.RuntimeState;
                if (context.Manager.TargetResults != null)
                    foreach (var result in context.Manager.TargetResults)
                        value = value * 31 + (result.satisfied ? 1 : 0);
                return value;
            }
        }

        private SparkLevelDrawingAsset FindDrawing(string levelId)
        {
            levelId = RegistryKey(levelId);
            if (string.IsNullOrEmpty(levelId) || drawings == null) return null;
            SparkLevelDrawingAsset match = null;
            foreach (var drawing in drawings)
            {
                if (!drawing || !string.Equals(RegistryKey(drawing.levelId), levelId, StringComparison.OrdinalIgnoreCase)) continue;
                if (match) return null;
                match = drawing;
            }
            return match;
        }

        // Semantic families use their role-based native proposals. Legacy illustrative
        // assets are never allowed to override those contracts, even via last-page navigation.
        private SparkLevelDrawingAsset FindCompatibleDrawing(SparkLevelDefinition definition)
        {
            if(!definition||SparkNativeBindingTopology.RecognizesRoleMission(definition))return null;
            return FindDrawing(definition.LevelId);
        }

        private bool Prepare(SparkAILevelContext context)
        {
            if (!teachingManager || !teachingManager.isActiveAndEnabled) return false;
            if (!levelGameplayManager)
            {
                teachingManager.ShowLevelUnavailable("Waiting for the native level manager.", true);
                return false;
            }
            if (!SparkVisualTeachingManager.TryGetLevelOwner(levelGameplayManager, out var owner, out string reason, out bool retry))
            {
                teachingManager.ShowLevelUnavailable(reason, retry);
                return false;
            }
            if (!context.Definition || !context.Layout || context.Layout.LevelDefinition != context.Definition ||
                levelGameplayManager.ActiveLevel != context.Definition)
            {
                teachingManager.ShowLevelUnavailable("Waiting for the matching active level layout.", true);
                return false;
            }
            activeOwner = owner;
            return true;
        }

        [ContextMenu("Visual Teaching / Draw Current Level")]
        public void DrawCurrentLevel() => TryShowActiveLevel();
        public void DrawCurrentLevelFromAI() => DrawCurrentLevel();
        public void ShowOverview()
        {
            try
            {
                if(wiring){ShowPage(0);return;}
                if(currentView==SparkTeachingView.WorldOnly)currentView=SparkTeachingView.WhiteboardOnly;
                var context=ResolveContext();
                if(!Prepare(context))return;
                TryShowPage(context, DefaultReferencePage(context, FindCompatibleDrawing(context.Definition)));
            }
            catch(Exception error){RecoverTeachingFinal(error);}
        }
        public void NextPage() => ShowPage(currentPage + 1);
        public void PreviousPage() => ShowPage(currentPage - 1);
        public void ShowSolution() => ShowPage(PageCount - 1);
        [ContextMenu("Visual Teaching / V6 - Open original authored reference")]
        public void ShowAuthoredReference()
        {
            var context = ResolveContext();
            if (!Prepare(context)) return;
            var drawing = FindCompatibleDrawing(context.Definition);
            if (!drawing || drawing.PageCount == 0)
            {
                if(SparkNativeBindingTopology.RecognizesRoleMission(context.Definition))
                {
                    TryShowActiveLevel(); // Never reopen a superseded semantic-family illustration.
                    return;
                }
                teachingManager.SetDrawingStatus("No unique original reference."); return;
            }
            ObserveLiveCircuitV12(null);liveWaiting=false;currentView = SparkTeachingView.Both; wiring = objectivesOnly = false;
            TryShowPage(context, NativeCount(context) + Mathf.Clamp(drawing.initialPage, 0, drawing.PageCount - 1));
        }
        [ContextMenu("Visual Teaching / V6 - Open native visual")]
        public void ShowNativeReference() => TryShowActiveLevel();

        internal bool TryShowActiveLevel()
        {try{return TryShowActiveLevelFinal();}catch(Exception error){return RecoverTeachingFinal(error);}}
        private bool TryShowActiveLevelFinal()
        {
            firstDrawAttempted = true;
            UnbindNative();nativeMapLayout = null; nativeMap = null; nativeMapDirty=true; nativeRefreshPending=false;
            currentView = SparkTeachingView.Both;
            ObserveLiveCircuitV12(null);liveWaiting=false;liveMap=null;wiring = objectivesOnly = false;
            return TryShowLevel(ResolveContext(), true);
        }

        public bool ShowCurrentOnWhiteboard(bool liveWiring = false, bool objectives = false)
        {try{return ShowCurrentOnWhiteboardFinal(liveWiring,objectives);}catch(Exception error){return RecoverTeachingFinal(error);}}
        private bool ShowCurrentOnWhiteboardFinal(bool liveWiring = false, bool objectives = false)
        {
            currentView = SparkTeachingView.WhiteboardOnly;
            wiring = liveWiring;
            if(wiring){liveMap=null;livePage=0;liveWaiting=false;liveTopologyPending=true;}
            else{ObserveLiveCircuitV12(null);liveWaiting=false;}
            objectivesOnly = objectives;
            var context = ResolveContext();
            return wiring ? ShowWiring(context) : TryShowLevel(context, true);
        }

        internal void RefreshLiveOnOpenV12()
        {
            try{RefreshOnOpenFinal();}
            catch(Exception error){RecoverTeachingFinal(error);}
        }
        private void RefreshOnOpenFinal()
        {
            if(!AuthorizationStillValid)return;
            if((wiring?liveMap:nativeMap)?.SlotStateChanged??false)MarkNativeDirty();
            if(!wiring)
            {
                var reference=ResolveContext();
                if(ChangedLevel(reference))TryShowLevel(reference,true);
                else if(nativeRefreshPending&&!teachingManager.Paused)TryShowPage(reference,DefaultReferencePage(reference,reference.Definition?FindCompatibleDrawing(reference.Definition):null));
                return;
            }
            var context=ResolveContext();
            ObserveLiveCircuitV12(context.Manager?context.Manager.CircuitSystem:null);
            if(!LiveEvaluationReadyV12(context) || ChangedLevel(context) || liveTopologyPending || liveTopology!=observedCircuit.TopologyVersion ||
                nativeRefreshPending || displayedEvidence!=Evidence(context))
            {
                if(teachingManager.Paused || !LiveEvaluationReadyV12(context))WaitForLiveV12(context);
                else ShowWiring(context,true);
            }
        }

        public bool ShowCurrentInWorld() => SwitchView(SparkTeachingView.WorldOnly);

        [ContextMenu("Visual Teaching / V12 RC2-RC4 - Test native net equivalence")]
        private void TestNativeNetEquivalenceV12()=>Debug.Log(SparkNativeTeachingV5.TestNetIdsV12(),this);

        [ContextMenu("Visual Teaching / Test binding-driven topology")]
        private void TestBindingDrivenTopology()
        {
            Debug.Log(SparkNativeBindingTopology.TestGraph(),this);
            Debug.Log(SparkNativeBindingTopology.TestRoleContracts(),this);
            Debug.Log(SparkNativeCircuitIntelligence.SelfTest(),this);
        }

        [ContextMenu("Visual Teaching / V10 - Open live native topology")]
        public void ShowLiveTopologyV10()=>ShowCurrentOnWhiteboard(true,false);

        private bool ShowWiring(SparkAILevelContext context,bool automatic=false)
        {
            if (!Prepare(context)) return false;
            // Live Both uses terminal/component markers only, never duplicate player cables.
            if(currentView==SparkTeachingView.WorldOnly)currentView=SparkTeachingView.WhiteboardOnly;
            var circuit=context.Manager?context.Manager.CircuitSystem:null;
            ObserveLiveCircuitV12(circuit);
            if(!LiveEvaluationReadyV12(context)){bool waiting=WaitForLiveV12(context);if(waiting&&openWhiteboard)teachingManager.OpenPanel();return waiting;}
            if(context.HasEvaluation && circuit && !circuit.IsTopologyDirty && context.Layout)
            {
                if(liveMap==null||liveLayout!=context.Layout||liveTopology!=circuit.TopologyVersion||nativeRefreshPending||liveTopologyPending)
                {
                    if(liveLayout!=context.Layout)livePage=0;
                    UnbindNative();nativeBindings=context.Layout.SceneBindings;
                    if(nativeBindings)nativeBindings.RuntimeBindingsChanged+=MarkNativeDirty;
                    liveLayout=context.Layout;liveTopology=circuit.TopologyVersion;
                    try{liveMap=SparkNativeTeachingV5.CaptureLive(context.Layout,circuit,levelLoader?levelLoader.ActiveSourcePrefab:null);}
                    catch(Exception error){liveMap=null;Warn("Live topology unavailable: "+error.Message);}
                }
                if(liveMap!=null&&liveMap.Count>0)
                {
                    livePage=Mathf.Clamp(livePage,0,liveMap.Count-1);
                    SparkVisualTeachingPlan snapshot=null;
                    try{snapshot=liveMap.Build(livePage);}catch(Exception error){Warn("Live page unavailable: "+error.Message);}
                    if(snapshot!=null)
                    {
                        if(!Present(context,snapshot,livePage,liveMap.Count,"LiveNativeV10",true,!automatic))return false;
                        liveWaiting=false;liveTopologyPending=false;return true;
                    }
                }
            }
            else liveMap=null;
            if(context.Definition.LevelNumber>=94)
            {
                teachingManager.ShowLevelUnavailable("No current board registry snapshot. Continue with native board controls.",false);
                return false;
            }
            var plan = SparkAILevelVisuals.LiveWiring(context);
            if (plan == null)
            {
                teachingManager.ShowLevelUnavailable("Live wiring is unavailable until the matching circuit has been evaluated. Use LEVEL DRAW for the authored reference.", false);
                return false;
            }
            currentView=SparkTeachingView.WhiteboardOnly; // No physical marker for generic fallback.
            bool presented=Present(context, plan, 0, 0, "LiveWiring", true);
            if(presented){liveWaiting=false;liveTopologyPending=false;}
            return presented;
        }

        internal bool SwitchView(SparkTeachingView view)
        {try{return SwitchViewFinal(view);}catch(Exception error){return RecoverTeachingFinal(error);}}
        private bool SwitchViewFinal(SparkTeachingView view)
        {
            var context = ResolveContext();
            bool changed = ChangedLevel(context);
            // Disabled smart-binding slots cannot raise a binding refresh. Compare cached occupancy
            // at the existing visible teaching cadence; never scan the scene each frame.
            if(!changed && teachingManager.PanelOpen && ((wiring?liveMap:nativeMap)?.SlotStateChanged??false))
                MarkNativeDirty();
            if(wiring)
            {
                // Live Both is supported; World-only keeps existing reference behavior.
                if(view==SparkTeachingView.WorldOnly)
                {
                    wiring=false;liveMap=null;
                    if(!TryShowActiveLevel())return false;
                    return ShowWorld(ResolveContext(),false);
                }
                currentView=view;
                return ShowWiring(context);
            }
            if (view == SparkTeachingView.WorldOnly) return ShowWorld(context, changed);
            currentView = view;
            return wiring ? ShowWiring(context) : changed ? TryShowLevel(context, true) : TryShowPage(context, boardPage);
        }

        private SparkVisualTeachingPlan TryWorldFocus(SparkAILevelContext context)
        {
            if (!teachingManager || !teachingManager.NativeWorldReady) return null;
            try { return SparkAILevelVisuals.WorldFocus(context); }
            catch (Exception error)
            {
                Warn("Optional world focus failed: " + error.Message);
                return null; // A locator failure must never block the authored whiteboard.
            }
        }

        private bool ShowWorld(SparkAILevelContext context, bool changed, bool refresh = false)
        {
            if (!Prepare(context)) return false;
            SparkVisualTeachingPlan plan = null;
            if (!objectivesOnly && !wiring && (changed?0:boardPage) < NativeCount(context))
                try { plan = Map(context)?.Build(changed?(Map(context)?.DefaultNativePage??0):boardPage); } catch (Exception error) { Warn("Native world map unavailable: " + error.Message); }
            if ((plan?.schematic?.engineering?.HasWorld != true) && (plan?.annotations == null || plan.annotations.Length == 0))
            {
                if (!changed && PresentationSource == "NativeV7")
                {
                    teachingManager.SetDrawingStatus("No active world landmark on this page. Whiteboard retained.");
                    return false;
                }
                plan = TryWorldFocus(context);
            }
            if (plan == null)
            {
                // Never show a guessed world marker or leave the previous level's world overlay active.
                bool fallbackShown = false;
                if (changed || currentView == SparkTeachingView.WorldOnly || !hasDrawn)
                {
                    currentView = SparkTeachingView.WhiteboardOnly;
                    wiring = false;
                    fallbackShown = TryShowLevel(context, changed || !hasDrawn);
                }
                teachingManager.SetDrawingStatus("No verified physical teaching target is available. The whiteboard remains available.");
                return refresh && fallbackShown;
            }
            if (changed)
            {
                var drawing = FindCompatibleDrawing(context.Definition);
                boardPage = plan.schematic?.engineering!=null ? 0 : !objectivesOnly && drawing && drawing.PageCount > 0 ?
                    Mathf.Clamp(drawing.initialPage, 0, drawing.PageCount - 1) : 0;
            }
            currentView = SparkTeachingView.WorldOnly;
            return Present(context, plan, boardPage, 0, plan.schematic?.engineering!=null?"NativeV7":"WorldFocus", plan.schematic?.engineering==null);
        }

        internal void ReplayDrawing() => SwitchView(currentView);

        public bool ShowPage(int page)
        {try{return ShowPageFinal(page);}catch(Exception error){return RecoverTeachingFinal(error);}}
        private bool ShowPageFinal(int page)
        {
            if(wiring){livePage=page;return ShowWiring(ResolveContext());}
            if (currentView == SparkTeachingView.WorldOnly) currentView = SparkTeachingView.WhiteboardOnly;
            wiring = false;
            var context = ResolveContext();
            return ChangedLevel(context) ? TryShowLevel(context, true) : TryShowPage(context, page);
        }

        private bool TryShowLevel(SparkAILevelContext context, bool resetPage)
        {
            if (!Prepare(context)) return false;
            var drawing = context.Definition ? FindCompatibleDrawing(context.Definition) : null;
            return TryShowPage(context, resetPage || (nativeRefreshPending && SparkNativeBindingTopology.RecognizesRoleMission(context.Definition)) ? DefaultReferencePage(context,drawing) : boardPage);
        }

        private static bool HasExplicitAuthoredGeometry(SparkVisualTeachingPlan plan)
        {
            var data=plan?.schematic;
            return data!=null && data.parts!=null && data.parts.Length>0 &&
                data.wires!=null && data.wires.Length>0 && SparkTeachingValidator.Validate(plan,out _);
        }

        private bool IsAuthoredCircuitPage(SparkLevelDrawingAsset drawing,int page)
        {
            try{return HasExplicitAuthoredGeometry(drawing.BuildPlan(page));}
            catch(Exception error){Warn("Authored page unavailable: "+error.Message);return false;}
        }

        private int DefaultReferencePage(SparkAILevelContext context, SparkLevelDrawingAsset drawing)
        {
            int nativeCount=NativeCount(context);
            if(objectivesOnly)return 0;
            // Do not displace a connected native reference or a native PCB/motherboard map.
            if(nativeCount>0 && (Map(context)?.HasDrawableReference==true || Map(context)?.HasIntelligentCandidate==true))
                return Map(context).DefaultNativePage;
            // If no verified reference or candidate exists, prefer the real binding inventory.
            // Old illustrations remain explicitly accessible on unsupported families.
            if(nativeCount>0&&context.Definition.LevelNumber!=1)return Map(context).DefaultNativePage;
            if(!drawing || drawing.PageCount==0)return 0;
            int initial=Mathf.Clamp(drawing.initialPage,0,drawing.PageCount-1);
            // Only choose existing level-specific geometry, never invent electrical pairs.
            if(IsAuthoredCircuitPage(drawing,initial))return nativeCount+initial;
            for(int i=0;i<drawing.PageCount;i++)
                if(i!=initial && IsAuthoredCircuitPage(drawing,i))return nativeCount+i;
            return nativeCount>0?0:initial;
        }

        private static bool HasContent(SparkVisualTeachingPlan plan)
        {
            var data = plan?.schematic;
            return data != null && ((data.parts != null && data.parts.Length > 0) ||
                (data.wires != null && data.wires.Length > 0) ||
                (data.objectiveCards != null && data.objectiveCards.Length > 0));
        }

        private bool TryShowPage(SparkAILevelContext context, int page)
        {
            if (!Prepare(context)) return false;
            var drawing = FindCompatibleDrawing(context.Definition);
            bool authored = !objectivesOnly && drawing && drawing.PageCount > 0;
            int objectiveCount = SparkAILevelVisuals.ObjectivePageCount(context.Definition);
            int nativeCount = NativeCount(context);
            int count = nativeCount + (authored ? drawing.PageCount : objectiveCount);
            int selected = Mathf.Clamp(page, 0, Mathf.Max(0, count - 1));
            if (selected < nativeCount)
            {
                SparkVisualTeachingPlan native = null;
                try { native = Map(context)?.Build(selected); }
                catch (Exception error) { Warn("Native page unavailable: " + error.Message); }
                if (native != null)
                {
                    if (currentView != SparkTeachingView.Both || !teachingManager.NativeWorldReady) native.annotations = null;
                    else if (native.schematic?.engineering?.HasWorld != true && (native.annotations == null || native.annotations.Length == 0))
                        native.status += " No active physical marker on this page.";
                    if (!Present(context, native, selected, count, "NativeV7", false)) return false;
                    boardPage = selected;
                    return true;
                }
                // Retain navigation even when a physical reference has disappeared.
                var fallback = SparkAILevelVisuals.ObjectivePage(context, 0);
                if (fallback != null) fallback.status = "Native visual unavailable; objective reference shown.";
                if (!Present(context, fallback, selected, count, "ObjectiveFallback", true)) return false;
                boardPage = selected; return true;
            }
            int authoredIndex = selected - nativeCount;
            var plan = authored ? drawing.BuildPlan(authoredIndex) : SparkAILevelVisuals.ObjectivePage(context, authoredIndex);
            string source = authored ? "Authored" : objectivesOnly ? "Objectives" : "ObjectiveFallback";
            if (authored && (!HasContent(plan) || !SparkTeachingValidator.Validate(plan, out _)))
            {
                Warn("Invalid or empty authored page for " + context.Definition.LevelId + " page " + (selected + 1) + "; using the native objective map.");
                plan = SparkAILevelVisuals.ObjectivePage(context, Mathf.Clamp(authoredIndex, 0, Mathf.Max(0, objectiveCount - 1)));
                source = "ObjectiveFallback"; // Keep the authored page index so the next page remains reachable.
                if (plan != null) plan.status = "Authored page unavailable. Read-only native objective map.";
            }
            if (plan == null) return false;
            if (source == "ObjectiveFallback" && !authored)
                plan.status = SparkNativeBindingTopology.RecognizesRoleMission(context.Definition)?
                    "Legacy illustration withheld for semantic-role mission. Read-only native objectives.":
                    "No unique authored drawing. Read-only native objective map.";
            if (source == "Authored")
                plan.title = SparkLevelDrawingAsset.Clip("LEVEL " + context.Definition.LevelNumber + " | " + context.Definition.DisplayName, 100);

            bool authoredWithoutNativeRoute=source=="Authored" &&
                Map(context)?.HasDrawableReference!=true && HasExplicitAuthoredGeometry(plan);
            if(authoredWithoutNativeRoute)
            {
                // Authored visual geometry is not a terminal-ID map or an executable plan.
                // Suppress unrelated 3D annotations rather than simulate a matching circuit.
                plan.annotations=null;
                plan.status="Authored 2D reference; native route not verified. Manual gameplay remains enabled. "+
                    (Map(context)?.ReferenceDiagnostic ?? "No native map.");
            }
            else if (currentView == SparkTeachingView.Both)
            {
                var focus = TryWorldFocus(context);
                plan.annotations = focus?.annotations;
                if (focus == null && source == "Authored")
                    plan.status = "Authored reference. No verified world target on this objective.";
            }
            if (!Present(context, plan, selected, count, source, source != "Authored")) return false;
            boardPage = selected;
            return true;
        }

        private bool Present(SparkAILevelContext context, SparkVisualTeachingPlan plan, int page, int count, string source, bool dynamicPage,bool animate=true)
        {
            if (plan == null || !teachingManager || !AuthorizationStillValid) return false;
            if (currentView != SparkTeachingView.WorldOnly && !teachingManager.NativeRendererReady)
            {
                teachingManager.ShowLevelUnavailable("Whiteboard renderer references are missing. Check the V5 scene audit.", false);
                return false;
            }
            if (!hasDrawn || ChangedLevel(context)) teachingManager.ResetDrawingView();
            try
            {
                if (!teachingManager.PresentValidatedPlan(plan))
                {
                    Warn("Teaching manager rejected the current drawing.");
                    teachingManager.ShowLevelUnavailable("Drawing page could not be displayed. Continue manually.", false);
                    return false;
                }
            }
            catch (Exception error)
            {
                Debug.LogException(error, this);
                teachingManager.ShowLevelUnavailable("Drawing renderer reported an error. Continue manually and review the Console.", false);
                return false;
            }
            currentPage = page;
            displayedPageCount = count;
            generatedPage = dynamicPage;
            displayedEvidence = Evidence(context);
            hasDrawn = true;
            firstDrawAttempted = true;
            PresentationSource = source;
            lastDisplayedLevelId = NormalizeId(context.Definition.LevelId);
            lastDisplayedLayout = context.Layout;
            nativeRefreshPending=false;
            teachingManager.SetLevelDrawing(this, page, count);
            teachingManager.SetView(currentView);
            if (animate && (source == "NativeV7" || (currentView != SparkTeachingView.WorldOnly && source == "Authored") || source=="LiveNativeV10")) teachingManager.AnimateDrawing();
            if ((source=="NativeV7"||source=="LiveNativeV10") && plan.schematic?.engineering!=null) teachingManager.SetEngineeringPage(plan.schematic.engineering);
            if (openWhiteboard) teachingManager.OpenPanel();
            return true;
        }

        private void Warn(string message)
        {
            if (!logMissingDrawing || Time.unscaledTime < nextWarningTime) return;
            nextWarningTime = Time.unscaledTime + 3f;
            Debug.LogWarning("[Level Draw V7] " + message, this);
        }

        [ContextMenu("Visual Teaching / Diagnose Current Level")]
        public void DiagnoseCurrentLevel()
        {
            Resolve();
            string id = CurrentLevelId;
            var asset = FindDrawing(id);
            Debug.Log("[Level Draw V7] ActiveLevelId='" + id + "' | MatchedAsset=" + (asset ? asset.name : "NONE") +
                " | LastPresentedId='" + PresentedLevelId + "' | Source=" + PresentationSource + " | Pages=" + PageCount +
                " | RegisteredAssets=" + (drawings != null ? drawings.Length : 0), this);
        }
    }
}
