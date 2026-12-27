using System;
using System.Collections.Generic;
using UnityEngine;
using ProjectSpark.Circuit;
using ProjectSpark.Electrical;

namespace ProjectSpark.Gameplay
{
    /// <summary>
    /// One authoritative binding table per level layout.
    /// Fixed objects are serialized scene references; replaceable objects are
    /// declared as runtime IDs without fragile references to disposable prefabs.
    /// No search of unrelated scene bindings, no implicit hierarchy name binding.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SparkLevelSceneBindings : MonoBehaviour
    {
        [Serializable] private sealed class TerminalBinding
        {
            [SerializeField] private string id;
            [SerializeField] private SparkTerminal terminal;
            public string Id => id;
            public SparkTerminal Terminal => terminal;
        }
        [Serializable] private sealed class ComponentBinding
        {
            [SerializeField] private string id;
            [SerializeField] private SparkElectricalComponent component;
            public string Id => id;
            public SparkElectricalComponent Component => component;
        }
        [Serializable] private sealed class ElectronicObjectBinding
        {
            [SerializeField] private string id;
            [SerializeField] private SparkElectronicObject electronicObject;
            public string Id => id;
            public SparkElectronicObject ElectronicObject => electronicObject;
        }
        [Serializable] private sealed class GameObjectBinding
        {
            [SerializeField] private string id;
            [SerializeField] private GameObject target;
            public string Id => id;
            public GameObject Target => target;
        }

        // Serialized names unchanged: compatible with your existing custom Inspector.
        [Header("Terminal Bindings — Fixed Scene Objects")]
        [SerializeField] private TerminalBinding[] terminals = Array.Empty<TerminalBinding>();
        [Header("Electrical Component Bindings — Fixed Scene Objects")]
        [SerializeField] private ComponentBinding[] components = Array.Empty<ComponentBinding>();
        [Header("Electronic Object Bindings — Fixed Scene Objects")]
        [SerializeField] private ElectronicObjectBinding[] electronicObjects = Array.Empty<ElectronicObjectBinding>();
        [Header("GameObject Output Bindings")]
        [SerializeField] private GameObjectBinding[] outputs = Array.Empty<GameObjectBinding>();

        [Header("Runtime IDs — Replaceable Workstation Objects")]
        [Tooltip("Stable terminal IDs, declared without scene references (e.g. R2_Input, R2_Output).")]
        [SerializeField] private string[] runtimeTerminalIds = Array.Empty<string>();
        [Tooltip("Stable electrical component IDs (e.g. R2_Component).")]
        [SerializeField] private string[] runtimeComponentIds = Array.Empty<string>();
        [Tooltip("Optional stable electronic-object IDs for replaceable instruments.")]
        [SerializeField] private string[] runtimeElectronicObjectIds = Array.Empty<string>();

        public event Action RuntimeBindingsChanged;

        private Dictionary<string, SparkTerminal> terminalLookup;
        private Dictionary<string, SparkElectricalComponent> componentLookup;
        private Dictionary<string, SparkElectronicObject> electronicObjectLookup;
        private Dictionary<string, GameObject> outputLookup;
        private HashSet<string> declaredRuntimeTerminals;
        private HashSet<string> duplicateTerminalIds;
        private HashSet<string> declaredRuntimeComponents;
        private HashSet<string> declaredRuntimeElectronicObjects;
        private bool lookupCacheBuilt;

        private readonly Dictionary<string, SparkTerminal> runtimeTerminalOverrides =
            new Dictionary<string, SparkTerminal>(StringComparer.Ordinal);
        private readonly Dictionary<string, SparkElectricalComponent> runtimeComponentOverrides =
            new Dictionary<string, SparkElectricalComponent>(StringComparer.Ordinal);
        private readonly Dictionary<string, SparkElectronicObject> runtimeElectronicOverrides =
            new Dictionary<string, SparkElectronicObject>(StringComparer.Ordinal);
        private readonly HashSet<string> retiredTerminalIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> retiredComponentIds = new HashSet<string>(StringComparer.Ordinal);

        private void Awake() => BuildLookupCache();
        private void OnEnable() => BuildLookupCache();
#if UNITY_EDITOR
        private void OnValidate() { lookupCacheBuilt = false; }
#endif
        private void OnDestroy()
        {
            runtimeTerminalOverrides.Clear(); runtimeComponentOverrides.Clear();
            runtimeElectronicOverrides.Clear(); retiredTerminalIds.Clear(); retiredComponentIds.Clear();
        }

        private static HashSet<string> Collect(string[] source)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (source != null)
                foreach (string id in source)
                    if (!string.IsNullOrWhiteSpace(id)) set.Add(id);
            return set;
        }
        private void BuildLookupCache()
        {
            terminalLookup = new Dictionary<string, SparkTerminal>(StringComparer.Ordinal);
            componentLookup = new Dictionary<string, SparkElectricalComponent>(StringComparer.Ordinal);
            electronicObjectLookup = new Dictionary<string, SparkElectronicObject>(StringComparer.Ordinal);
            outputLookup = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            declaredRuntimeTerminals = Collect(runtimeTerminalIds);
            duplicateTerminalIds = new HashSet<string>(StringComparer.Ordinal);
            var terminalIds = new HashSet<string>(StringComparer.Ordinal);
            declaredRuntimeComponents = Collect(runtimeComponentIds);
            declaredRuntimeElectronicObjects = Collect(runtimeElectronicObjectIds);
            if (terminals != null) foreach (TerminalBinding binding in terminals)
            {
                if (binding == null || string.IsNullOrWhiteSpace(binding.Id)) continue;
                if (terminalIds.Add(binding.Id)) terminalLookup.Add(binding.Id, binding.Terminal);
                else duplicateTerminalIds.Add(binding.Id);
            }
            if (runtimeTerminalIds != null) foreach (string id in runtimeTerminalIds)
                if (!string.IsNullOrWhiteSpace(id) && !terminalIds.Add(id)) duplicateTerminalIds.Add(id);
            if (components != null) foreach (ComponentBinding binding in components)
                if (binding != null && !string.IsNullOrWhiteSpace(binding.Id) && !componentLookup.ContainsKey(binding.Id))
                    componentLookup.Add(binding.Id, binding.Component);
            if (electronicObjects != null) foreach (ElectronicObjectBinding binding in electronicObjects)
                if (binding != null && !string.IsNullOrWhiteSpace(binding.Id) && !electronicObjectLookup.ContainsKey(binding.Id))
                    electronicObjectLookup.Add(binding.Id, binding.ElectronicObject);
            if (outputs != null) foreach (GameObjectBinding binding in outputs)
                if (binding != null && !string.IsNullOrWhiteSpace(binding.Id) && !outputLookup.ContainsKey(binding.Id))
                    outputLookup.Add(binding.Id, binding.Target);
            lookupCacheBuilt = true;
        }
        private void EnsureLookupCache()
        {
            if (!lookupCacheBuilt || terminalLookup == null || componentLookup == null ||
                electronicObjectLookup == null || outputLookup == null || declaredRuntimeTerminals == null)
                BuildLookupCache();
        }

        /// <summary>Read-only discovery of all declared terminal identities, including empty runtime slots.
        /// Consumers must still use ResolveLiveTerminal for electrical ownership and duplicate checks.</summary>
        public void CopyDeclaredTerminalIds(List<string> destination)
        {
            if (destination == null) throw new ArgumentNullException(nameof(destination));
            EnsureLookupCache();
            destination.Clear();
            foreach (var id in terminalLookup.Keys) destination.Add(id);
            foreach (var id in declaredRuntimeTerminals)
                if (!terminalLookup.ContainsKey(id)) destination.Add(id);
            destination.Sort(StringComparer.Ordinal);
        }

        /// <summary>Fixed authored identity for visual footprints only, including inactive or retired references.
        /// This is deliberately not a live binding and must never be used to register a wire.</summary>
        public bool TryGetAuthoredTerminalForTeaching(string id, out SparkTerminal terminal)
        {
            EnsureLookupCache();
            terminal=null;
            return !string.IsNullOrWhiteSpace(id) && !duplicateTerminalIds.Contains(id) &&
                terminalLookup.TryGetValue(id,out terminal) && terminal!=null;
        }

        /// <summary>Exact fixed physical reference for teaching only. Electrically disabled
        /// owners are allowed, but retired, runtime-slot, overridden and duplicate IDs are not.
        /// Never use this method for wiring, registration or electrical acceptance.</summary>
        public bool TryGetFixedStageReference(SparkLevelLayout activeLayout, string id, out SparkTerminal terminal)
        {
            terminal=null;
            if(!activeLayout || !activeLayout.isActiveAndEnabled || activeLayout.SceneBindings!=this ||
                string.IsNullOrWhiteSpace(id))return false;
            EnsureLookupCache();
            if(duplicateTerminalIds.Contains(id)||declaredRuntimeTerminals.Contains(id)||
                retiredTerminalIds.Contains(id)||runtimeTerminalOverrides.ContainsKey(id)||
                !terminalLookup.TryGetValue(id,out var candidate)||!candidate||!candidate.Owner||
                !candidate.isActiveAndEnabled||!candidate.IsOwnerActive||
                !candidate.transform.IsChildOf(activeLayout.transform)||
                !candidate.Owner.transform.IsChildOf(activeLayout.transform))return false;
            terminal=candidate;
            return true;
        }

        public bool IsTerminalIdDeclared(string id)
        {
            EnsureLookupCache();
            return !string.IsNullOrWhiteSpace(id) &&
                (declaredRuntimeTerminals.Contains(id) || terminalLookup.ContainsKey(id));
        }
        public bool IsComponentIdDeclared(string id)
        {
            EnsureLookupCache();
            return !string.IsNullOrWhiteSpace(id) &&
                (declaredRuntimeComponents.Contains(id) || componentLookup.ContainsKey(id));
        }
        public bool IsElectronicObjectIdDeclared(string id)
        {
            EnsureLookupCache();
            return !string.IsNullOrWhiteSpace(id) &&
                (declaredRuntimeElectronicObjects.Contains(id) || electronicObjectLookup.ContainsKey(id));
        }

        public bool TryGetTerminal(string id, out SparkTerminal terminal)
        {
            EnsureLookupCache(); terminal = null;
            if (string.IsNullOrWhiteSpace(id)) return false;
            if (runtimeTerminalOverrides.TryGetValue(id, out terminal)) return terminal != null;
            // A declared runtime ID is intentionally empty until a slot is populated.
            if (declaredRuntimeTerminals.Contains(id) || retiredTerminalIds.Contains(id)) return false;
            return terminalLookup.TryGetValue(id, out terminal) && terminal != null;
        }

        public enum TerminalResolution
        {
            Resolved, ID_NOT_DECLARED, RUNTIME_SLOT_UNPOPULATED, FIXED_REFERENCE_MISSING,
            TERMINAL_RETIRED, TERMINAL_INACTIVE, WRONG_ACTIVE_LAYOUT, DUPLICATE_TERMINAL_ID, STALE_REGISTRATION
        }

        /// <summary>Strict lookup for operations on the live electrical layout.</summary>
        public TerminalResolution ResolveLiveTerminal(SparkLevelLayout activeLayout, string id, out SparkTerminal terminal)
        {
            terminal = null;
            if (!activeLayout || !activeLayout.isActiveAndEnabled || activeLayout.SceneBindings != this)
                return TerminalResolution.WRONG_ACTIVE_LAYOUT;
            EnsureLookupCache();
            if (string.IsNullOrWhiteSpace(id) || !IsTerminalIdDeclared(id))
                return TerminalResolution.ID_NOT_DECLARED;
            if (duplicateTerminalIds.Contains(id)) return TerminalResolution.DUPLICATE_TERMINAL_ID;

            bool overridden = runtimeTerminalOverrides.TryGetValue(id, out var candidate);
            if (!overridden) terminalLookup.TryGetValue(id, out candidate);
            if (!candidate)
            {
                if (retiredTerminalIds.Contains(id)) return TerminalResolution.TERMINAL_RETIRED;
                if (!ReferenceEquals(candidate, null)) return TerminalResolution.STALE_REGISTRATION;
                if (declaredRuntimeTerminals.Contains(id)) return TerminalResolution.RUNTIME_SLOT_UNPOPULATED;
                return overridden ? TerminalResolution.TERMINAL_RETIRED : TerminalResolution.FIXED_REFERENCE_MISSING;
            }
            var owner = candidate.Owner;
            if (!owner) return TerminalResolution.STALE_REGISTRATION;
            bool installedAtWorkstation = false;
            if (overridden && activeLayout.TryGetComponent<SparkLevelWorkstationBindingBridge>(out var workstation) &&
                workstation.TryValidateTerminalRegistration(activeLayout, this, id, candidate, out installedAtWorkstation) &&
                !installedAtWorkstation)
                return TerminalResolution.STALE_REGISTRATION;
            if (!installedAtWorkstation &&
                (!candidate.transform.IsChildOf(activeLayout.transform) || !owner.transform.IsChildOf(activeLayout.transform)))
                return TerminalResolution.WRONG_ACTIVE_LAYOUT;
            if (!candidate.isActiveAndEnabled || !candidate.IsOwnerActive)
                return TerminalResolution.TERMINAL_INACTIVE;
            terminal = candidate;
            return TerminalResolution.Resolved;
        }

        public bool TryResolveLivePair(SparkLevelLayout activeLayout, string fromId, string toId,
            out SparkTerminal from, out SparkTerminal to, out string error)
        {
            var source = ResolveLiveTerminal(activeLayout, fromId, out from);
            var destination = ResolveLiveTerminal(activeLayout, toId, out to);
            error = source != TerminalResolution.Resolved ? ExplainResolution(fromId, source) :
                destination != TerminalResolution.Resolved ? ExplainResolution(toId, destination) :
                from == to ? "Both IDs resolve to the same terminal." :
                from.SharesElectricalOwnerWith(to) ? "Refusing a same-component terminal bypass." : null;
            return error == null;
        }

        private static string ExplainResolution(string id, TerminalResolution resolution)
        {
            string detail = resolution == TerminalResolution.RUNTIME_SLOT_UNPOPULATED
                ? " Install the required component in its authored workstation slot, then suggest the wire again." : "";
            return resolution + ": " + id + "." + detail;
        }
        /// <summary>Reverse lookup of a unique LIVE stable terminal binding; never guesses from GameObject names.</summary>
        public bool TryGetTerminalId(SparkTerminal target, out string id)
        {
            id = null;
            if (!target) return false;
            EnsureLookupCache();
            string found = null;
            int matches = 0;
            foreach (KeyValuePair<string, SparkTerminal> pair in terminalLookup)
            {
                if (pair.Value != target) continue;
                if (!TryGetTerminal(pair.Key, out SparkTerminal current) || current != target) continue;
                matches++;
                found = pair.Key;
            }
            foreach (KeyValuePair<string, SparkTerminal> pair in runtimeTerminalOverrides)
            {
                if (pair.Value != target || terminalLookup.ContainsKey(pair.Key)) continue;
                if (!TryGetTerminal(pair.Key, out SparkTerminal current) || current != target) continue;
                matches++;
                found = pair.Key;
            }
            if (matches != 1) return false;
            id = found;
            return true;
        }
        public bool HasTerminal(string id) => TryGetTerminal(id, out _);

        public bool TryGetComponent(string id, out SparkElectricalComponent component)
        {
            EnsureLookupCache(); component = null;
            if (string.IsNullOrWhiteSpace(id)) return false;
            if (runtimeComponentOverrides.TryGetValue(id, out component)) return component != null;
            if (declaredRuntimeComponents.Contains(id) || retiredComponentIds.Contains(id)) return false;
            return componentLookup.TryGetValue(id, out component) && component != null;
        }
        public bool HasComponent(string id) => TryGetComponent(id, out _);

        public bool TryGetElectronicObject(string id, out SparkElectronicObject electronicObject)
        {
            EnsureLookupCache(); electronicObject = null;
            if (string.IsNullOrWhiteSpace(id)) return false;
            if (runtimeElectronicOverrides.TryGetValue(id, out electronicObject)) return electronicObject != null;
            if (declaredRuntimeElectronicObjects.Contains(id)) return false;
            return electronicObjectLookup.TryGetValue(id, out electronicObject) && electronicObject != null;
        }
        public bool HasElectronicObject(string id) => TryGetElectronicObject(id, out _);

        public bool TryGetObject(string id, out GameObject target)
        {
            EnsureLookupCache(); target = null;
            return !string.IsNullOrWhiteSpace(id) && outputLookup.TryGetValue(id, out target) && target != null;
        }
        public bool HasObject(string id) => TryGetObject(id, out _);

        // Compatibility with older SparkLevelLayout builds that call this method.
        // Deliberately does NOT merge lookups: the primary layout remains authoritative.
        public void SetAdditionalBindingSources(IReadOnlyList<SparkLevelSceneBindings> sources)
        {
            // Scene-wide bindings may be displayed for discovery, not used by level targets.
        }

        // Generic future-proof runtime binding API. Null masks a removed item.
        public bool SetRuntimeTerminal(string id, SparkTerminal terminal)
        {
            if (!IsTerminalIdDeclared(id)) return false;
            runtimeTerminalOverrides[id] = terminal; RuntimeBindingsChanged?.Invoke(); return true;
        }
        public bool SetRuntimeComponentBinding(string id, SparkElectricalComponent component)
        {
            if (!IsComponentIdDeclared(id)) return false;
            runtimeComponentOverrides[id] = component; RuntimeBindingsChanged?.Invoke(); return true;
        }
        public bool SetRuntimeElectronicObject(string id, SparkElectronicObject electronicObject)
        {
            if (!IsElectronicObjectIdDeclared(id)) return false;
            runtimeElectronicOverrides[id] = electronicObject; RuntimeBindingsChanged?.Invoke(); return true;
        }
        public bool RegisterRuntimeComponent(string id, SparkElectricalComponent component) =>
            component != null && SetRuntimeComponentBinding(id, component);
        public bool ClearRuntimeComponentBinding(string id) => SetRuntimeComponentBinding(id, null);
        public bool ClearRuntimeElectronicObjectBinding(string id) => SetRuntimeElectronicObject(id, null);
        public bool UnregisterRuntimeComponent(string id, SparkElectricalComponent expectedComponent)
        {
            if (string.IsNullOrWhiteSpace(id) ||
                !runtimeComponentOverrides.TryGetValue(id, out SparkElectricalComponent actual) ||
                actual != expectedComponent) return false;
            runtimeComponentOverrides[id] = null; RuntimeBindingsChanged?.Invoke(); return true;
        }
        public void ClearRuntimeComponentOverrides()
        {
            if (runtimeComponentOverrides.Count == 0) return;
            runtimeComponentOverrides.Clear();
            RuntimeBindingsChanged?.Invoke();
        }

        /// <summary>Compatibility for the existing recycle flow. Only runtime instance refs are retired.</summary>
        public void RetireRuntimeBindingsOwnedBy(Transform objectRoot)
        {
            if (objectRoot == null) return;
            EnsureLookupCache();
            bool retired = false;
            if (terminals != null) foreach (TerminalBinding entry in terminals)
                if (entry != null && !string.IsNullOrWhiteSpace(entry.Id) && entry.Terminal != null &&
                    (entry.Terminal.transform == objectRoot || entry.Terminal.transform.IsChildOf(objectRoot)))
                { retiredTerminalIds.Add(entry.Id); runtimeTerminalOverrides[entry.Id] = null; retired = true; }
            if (components != null) foreach (ComponentBinding entry in components)
                if (entry != null && !string.IsNullOrWhiteSpace(entry.Id) && entry.Component != null &&
                    (entry.Component.transform == objectRoot || entry.Component.transform.IsChildOf(objectRoot)))
                { retiredComponentIds.Add(entry.Id); runtimeComponentOverrides[entry.Id] = null; retired = true; }
            if (retired) RuntimeBindingsChanged?.Invoke();
        }

        private static bool ValidateIds(IEnumerable<string> values, HashSet<string> ids, string kind, out string error)
        {
            foreach (string id in values)
            {
                if (string.IsNullOrWhiteSpace(id)) { error = kind + " has an empty binding ID."; return false; }
                if (!ids.Add(id)) { error = kind + " has a duplicate ID '" + id + "'."; return false; }
            }
            error = string.Empty; return true;
        }
        public bool Validate(out string error)
        {
            if (!ValidateTerminalBindings(out error)) return false;
            if (!ValidateComponentBindings(out error)) return false;
            if (!ValidateElectronicObjectBindings(out error)) return false;
            if (!ValidateOutputBindings(out error)) return false;
            return true;
        }
        private bool ValidateTerminalBindings(out string error)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (terminals != null) foreach (TerminalBinding binding in terminals)
            {
                if (binding == null) { error = "Null terminal binding."; return false; }
                if (string.IsNullOrWhiteSpace(binding.Id) || !ids.Add(binding.Id))
                { error = "Invalid/duplicate terminal binding ID: '" + binding.Id + "'."; return false; }
                if (binding.Terminal == null && !retiredTerminalIds.Contains(binding.Id))
                { error = "Terminal binding '" + binding.Id + "' has no SparkTerminal assigned."; return false; }
            }
            return ValidateIds(runtimeTerminalIds ?? Array.Empty<string>(), ids, "Runtime terminal", out error);
        }
        private bool ValidateComponentBindings(out string error)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (components != null) foreach (ComponentBinding binding in components)
            {
                if (binding == null) { error = "Null electrical component binding."; return false; }
                if (string.IsNullOrWhiteSpace(binding.Id) || !ids.Add(binding.Id))
                { error = "Invalid/duplicate component binding ID: '" + binding.Id + "'."; return false; }
                if (binding.Component == null && !retiredComponentIds.Contains(binding.Id))
                { error = "Electrical component binding '" + binding.Id + "' has no SparkElectricalComponent assigned."; return false; }
            }
            return ValidateIds(runtimeComponentIds ?? Array.Empty<string>(), ids, "Runtime component", out error);
        }
        private bool ValidateElectronicObjectBindings(out string error)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (electronicObjects != null) foreach (ElectronicObjectBinding binding in electronicObjects)
            {
                if (binding == null) { error = "Null electronic object binding."; return false; }
                if (string.IsNullOrWhiteSpace(binding.Id) || !ids.Add(binding.Id))
                { error = "Invalid/duplicate electronic object binding ID: '" + binding.Id + "'."; return false; }
                if (binding.ElectronicObject == null)
                { error = "Electronic object binding '" + binding.Id + "' has no SparkElectronicObject assigned."; return false; }
            }
            return ValidateIds(runtimeElectronicObjectIds ?? Array.Empty<string>(), ids, "Runtime electronic object", out error);
        }
        private bool ValidateOutputBindings(out string error)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (outputs != null) foreach (GameObjectBinding binding in outputs)
            {
                if (binding == null) { error = "Null GameObject output binding."; return false; }
                if (string.IsNullOrWhiteSpace(binding.Id) || !ids.Add(binding.Id))
                { error = "Invalid/duplicate output binding ID: '" + binding.Id + "'."; return false; }
                if (binding.Target == null)
                { error = "GameObject output binding '" + binding.Id + "' has no GameObject assigned."; return false; }
            }
            error = string.Empty; return true;
        }
        [ContextMenu("Validate Scene Bindings")]
        private void ValidateSceneBindings()
        {
            if (Validate(out string error)) Debug.Log("[SceneBindings] Valid.", this);
            else Debug.LogError("[SceneBindings] " + error, this);
        }
        public int TerminalBindingCount => terminals != null ? terminals.Length : 0;
        public int ComponentBindingCount => components != null ? components.Length : 0;
        public int ElectronicObjectBindingCount => electronicObjects != null ? electronicObjects.Length : 0;
        public int OutputBindingCount => outputs != null ? outputs.Length : 0;
    }
}
