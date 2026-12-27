using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ProjectSpark.Circuit;

namespace ProjectSpark.Gameplay.Shelf
{
    /// <summary>
    /// Shelf storage/workstation controller with safe runtime registration
    /// and unregistration for purchased and recycled components.
    ///
    /// Electrical topology is owned by SparkCircuitSystem.
    /// Items must be disconnected before moving or unregistering.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SparkObjectShelf : MonoBehaviour
    {
        [Header("Registration")]
        [SerializeField] private SparkShelfSlot[] slots;
        [SerializeField] private SparkShelfItem[] items;
        [SerializeField] private bool autoFindChildren = true;
        // Tracks items by the level instance they belong to.
        // Important because shelf items may be reparented to slot anchors.
        private readonly Dictionary<Transform, HashSet<SparkShelfItem>>
            levelItems = new Dictionary<Transform, HashSet<SparkShelfItem>>();

        public event Action<SparkShelfItem, SparkShelfSlot> ItemRecycled;


        [SerializeField]
        private SparkShelfSlot[] additionalStorageSlots;

        [Header("Placement")]
        [SerializeField, Min(0f)] private float travelSeconds = .35f;
        [SerializeField] private AnimationCurve motion = AnimationCurve.EaseInOut(0, 0, 1, 1);
        [SerializeField] private bool parentToSlot = true;

        [SerializeField] private bool disablePhysicsWhileStored = true;
        [SerializeField] private bool logTransitions;

        [Header("Circuit Safety")]
        [SerializeField] private SparkCircuitSystem circuitSystem;
        [SerializeField] private bool preventMovementWhileConnected = true;

        [Header("Manual Placement")]
        [SerializeField] private SparkManualShelfPlacement manualPlacement;

        private readonly List<SparkCircuitConnection> connectionBuffer =
            new List<SparkCircuitConnection>(8);
        private readonly Dictionary<SparkShelfItem, Coroutine> motions =
            new Dictionary<SparkShelfItem, Coroutine>();
        private readonly Dictionary<SparkShelfItem, SparkShelfSlot> destinations =
            new Dictionary<SparkShelfItem, SparkShelfSlot>();
        private readonly Dictionary<SparkShelfItem, Transform> originalParents =
            new Dictionary<SparkShelfItem, Transform>();
        private readonly Dictionary<SparkShelfItem, RigidbodyState> physics =
            new Dictionary<SparkShelfItem, RigidbodyState>();

        private bool initialized;

        private struct RigidbodyState
        {
            public Rigidbody body;
            public bool wasKinematic;
            public bool usedGravity;
        }

        public Func<SparkShelfItem, bool> CanMoveItem;
        public event Action<SparkShelfItem, SparkShelfSlot> ItemPlaced;

        public IReadOnlyList<SparkShelfItem> RegisteredItems => items;
        public IReadOnlyList<SparkShelfSlot> RegisteredSlots => slots;

        // A global asset sweep is deferred when shelf motion/reservations are active.
        // This is a read-only native safety query; no movement or ownership changes.
        internal bool IsIdleForMemoryMaintenance
        {
            get
            {
                if (motions.Count != 0 || destinations.Count != 0 || items == null) return false;
                foreach (var item in items)
                    if (item && item.IsMoving) return false;
                return true;
            }
        }

        private void Awake()
        {
            Initialize();
        }

        private void Initialize()
        {
            if (initialized) return;
            initialized = true;

            if (autoFindChildren)
            {
                if (slots == null || slots.Length == 0)
                    slots = GetComponentsInChildren<SparkShelfSlot>(true);
                if (items == null || items.Length == 0)
                    items = GetComponentsInChildren<SparkShelfItem>(true);
            }

            if (items == null) items = Array.Empty<SparkShelfItem>();
            if (slots == null) slots = Array.Empty<SparkShelfSlot>();
            RegisterAdditionalStorageSlots();

            // Snapshot because Snap() can reparent objects during initialization.
            SparkShelfItem[] initialItems = (SparkShelfItem[])items.Clone();
            foreach (SparkShelfItem item in initialItems)
            {
                if (item == null) continue;
                CacheItemState(item);

                // Respect existing scene placement when slot and occupant agree.
                SparkShelfSlot current = item.CurrentSlot;
                if (current != null && current.Occupant == item)
                    continue;

                SparkShelfSlot start = FindStorageSlot(item);
                if (start != null && start.TryReserve(item))
                {
                    item.CurrentSlot = start;
                    Snap(item, start);
                }
                else
                {
                    Debug.LogWarning(
                        "[SparkShelf] No free starting storage slot for " + item.ItemId,
                        item);
                }
            }
        }

        


/// <summary>
/// Register every SparkShelfItem carrying SparkSceneBinding
/// inside an instantiated level layout.
/// Call after RegisterRuntimeSlots(levelRoot).
/// </summary>


public void RegisterLevelItems(Transform levelRoot)
{
    Initialize();

    if (levelRoot == null)
        return;

    if (!levelItems.TryGetValue(
        levelRoot, out HashSet<SparkShelfItem> tracked))
    {
        tracked = new HashSet<SparkShelfItem>();
        levelItems.Add(levelRoot, tracked);
    }

    SparkShelfItem[] found =
        levelRoot.GetComponentsInChildren<SparkShelfItem>(true);

    int registered = 0;
    int repaired = 0;
    int failed = 0;

    foreach (SparkShelfItem item in found)
    {
        if (item == null)
            continue;

        if (item.IsMoving)
        {
            failed++;
            Debug.LogWarning(
                "[Shelf] Level item is moving: " +
                item.ItemId, item);
            continue;
        }

        // Determine actual level workstation ownership.
        SparkShelfSlot target =
            item.GetComponentInParent<SparkShelfSlot>();

        if (target == null ||
            !IsKnownSlot(target) ||
            target.Kind != SparkShelfSlotKind.Workstation)
        {
            target = item.PreferredWorkstationSlot;
        }

        if (target == null ||
            !IsKnownSlot(target) ||
            !target.isActiveAndEnabled ||
            target.Kind != SparkShelfSlotKind.Workstation)
        {
            failed++;
            Debug.LogWarning(
                "[Shelf] No registered workstation for " +
                item.ItemId, item);
            continue;
        }

        if (!target.CanAccept(item))
        {
            failed++;
            Debug.LogWarning(
                "[Shelf] Workstation unavailable: " +
                target.SlotId + " for " + item.ItemId,
                item);
            continue;
        }

        SparkShelfSlot previous = item.CurrentSlot;
        bool needsRepair =
            previous != target ||
            target.Occupant != item;

        if (needsRepair)
        {
            // Establish destination occupancy first.
            if (!target.TryReserve(item))
            {
                failed++;
                continue;
            }

            // Remove the old reservation only if
            // it actually belongs to this item.
            if (previous != null &&
                previous != target &&
                previous.Occupant == item)
            {
                previous.Release(item);
            }

            item.CurrentSlot = target;
            item.IsMoving = false;

            repaired++;
        }

        CacheItemState(item);

        if (!IsRegistered(item))
        {
            int count = items.Length;
            Array.Resize(ref items, count + 1);
            items[count] = item;
            registered++;
        }

        tracked.Add(item);

        // No Snap(): preserve the authored level position.
        // The bridge can now read target.InstalledItem.
        target.RefreshSmartBinding();

        Debug.Log(
            "[Shelf] Level item ready: " + item.ItemId +
            " | Slot=" + target.SlotId +
            " | Installed=" +
            (target.InstalledItem == item),
            item);
    }

    Debug.Log(
        "[Shelf] Level registration finished. " +
        "New=" + registered +
        " | Repaired=" + repaired +
        " | Failed=" + failed,
        this);
}


/// <summary>
/// Unregister every item owned by this level instance.
/// Run after circuit connections have been cleared,
/// before destroying the level layout.
/// </summary>

    
public void UnregisterLevelItems(Transform levelRoot)
{
    if (levelRoot == null)
        return;

    if (!levelItems.TryGetValue(
        levelRoot, out HashSet<SparkShelfItem> tracked))
        return;

    int removed = 0;

    List<SparkShelfItem> remaining =
        new List<SparkShelfItem>(items);

    foreach (SparkShelfItem item in tracked)
    {
        if (item == null)
            continue;

        // Stop movement before releasing occupied slots.
        if (motions.TryGetValue(
            item, out Coroutine motion))
        {
            if (motion != null)
                StopCoroutine(motion);
        }

        motions.Remove(item);

        if (destinations.TryGetValue(
            item, out SparkShelfSlot destination))
        {
            if (destination != null &&
                destination.Occupant == item)
            {
                destination.Release(item);
                destination.RefreshSmartBinding();
            }
        }

        destinations.Remove(item);

        SparkShelfSlot current = item.CurrentSlot;

        if (current != null &&
            current.Occupant == item)
        {
            current.Release(item);
            current.RefreshSmartBinding();
        }

        item.CurrentSlot = null;
        item.IsMoving = false;

        physics.Remove(item);
        originalParents.Remove(item);

        if (remaining.Remove(item))
            removed++;

        // If this level item was reparented outside
        // the layout, the loader would otherwise leave
        // it alive after destroying the level root.
        bool outsideLayout =
            item.transform != levelRoot &&
            !item.transform.IsChildOf(levelRoot);

        if (outsideLayout)
        {
            if (Application.isPlaying)
                Destroy(item.gameObject);
            else
                DestroyImmediate(item.gameObject);
        }
    }

    items = remaining.ToArray();

    tracked.Clear();
    levelItems.Remove(levelRoot);

    Debug.Log(
        "[SparkShelf] Level unregistered. Removed=" +
        removed + " | RemainingShelfItems=" +
        items.Length,
        this);
}



public bool TryPrepareLevelUnload(
    Transform levelRoot,
    out string reason)
{
    return TryPrepareLevelUnloadCore(levelRoot, null, out reason);
}

// Called only after the native loader has validated the inactive replacement.
// Standalone unload keeps the original strict behavior.
public bool TryPrepareLevelReplacement(Transform levelRoot,
    SparkCircuitSystem outgoingCircuit, out string reason)
{
    if (!Application.isPlaying || !outgoingCircuit)
        return TryPrepareLevelUnload(levelRoot, out reason);
    return TryPrepareLevelUnloadCore(levelRoot, outgoingCircuit, out reason);
}

private bool TryPrepareLevelUnloadCore(Transform levelRoot,
    SparkCircuitSystem outgoingCircuit, out string reason)
{
    Initialize();
    reason = string.Empty;

    if (levelRoot == null)
    {
        reason = "Level root is missing.";
        return false;
    }

    // Only items registered from this level are level-owned.
    levelItems.TryGetValue(
        levelRoot,
        out HashSet<SparkShelfItem> ownedByLevel);

    // Map each persistent item to its new storage slot.
    var transfers =
        new List<KeyValuePair<SparkShelfItem, SparkShelfSlot>>();

    // Prevent multiple items choosing the same destination.
    var reservedTargets = new HashSet<SparkShelfSlot>();
    var outgoingConnections = new Dictionary<ulong, SparkCircuitConnection>();

    // =====================================================
    // PHASE 1: VALIDATE EVERY PURCHASED/PERSISTENT ITEM
    // =====================================================

    foreach (SparkShelfItem item in items)
    {
        if (item == null)
            continue;

        if (ownedByLevel != null &&
            ownedByLevel.Contains(item))
            continue;

        SparkShelfSlot current = item.CurrentSlot;

        bool currentSlotBelongsToLevel =
            current != null &&
            (current.transform == levelRoot ||
             current.transform.IsChildOf(levelRoot));

        bool itemInsideLevel =
            item.transform == levelRoot ||
            item.transform.IsChildOf(levelRoot);

        if (!currentSlotBelongsToLevel &&
            !itemInsideLevel)
            continue;

        if (item.IsMoving ||
            motions.ContainsKey(item) ||
            destinations.ContainsKey(item))
        {
            reason = "Item is moving: " + item.ItemId;
            return false;
        }

        if (outgoingCircuit != null)
        {
            if (!TryCollectReplacementConnections(item, levelRoot,
                    outgoingCircuit, outgoingConnections, out reason))
                return false;
        }
        else if (!IsElectricallyDisconnected(item))
        {
            reason = "Disconnect purchased item: " + item.ItemId;
            return false;
        }

        if (current != null &&
            current.Occupant != item)
        {
            reason = "Invalid slot occupancy for " +
                     item.ItemId;
            return false;
        }

        SparkShelfSlot target = null;

        // Find a compatible persistent STORAGE slot.
        foreach (SparkShelfSlot slot in slots)
        {
            if (slot == null ||
                !slot.isActiveAndEnabled ||
                slot.Kind != SparkShelfSlotKind.Storage)
                continue;

            // Never move into a slot being destroyed.
            if (slot.transform == levelRoot ||
                slot.transform.IsChildOf(levelRoot))
                continue;

            if (reservedTargets.Contains(slot))
                continue;

            if (!slot.CanAccept(item))
                continue;
            // A replacement must not reuse a stale second occupancy.
            if (outgoingCircuit != null && (slot.Occupant != null ||
                !slot.Anchor || slot.Anchor == levelRoot || slot.Anchor.IsChildOf(levelRoot)))
                continue;

            target = slot;
            break;
        }

        if (target == null)
        {
            reason =
                "No free persistent storage for " +
                item.ItemId;
            return false;
        }

        reservedTargets.Add(target);

        transfers.Add(
            new KeyValuePair<SparkShelfItem, SparkShelfSlot>(
                item, target));
    }

    // =====================================================
    // PHASE 2: RESERVE ALL DESTINATIONS FIRST
    // =====================================================

    var successfullyReserved =
        new List<KeyValuePair<SparkShelfItem, SparkShelfSlot>>();

    foreach (var transfer in transfers)
    {
        SparkShelfItem item = transfer.Key;
        SparkShelfSlot target = transfer.Value;

        if (!target.TryReserve(item))
        {
            // Roll back reservations made by this operation.
            foreach (var previous in successfullyReserved)
            {
                previous.Value.Release(previous.Key);
            }

            reason =
                "Storage reservation failed for " +
                item.ItemId;

            return false;
        }

        successfullyReserved.Add(transfer);
    }

    // PHASE 2B: Detach wires incident to stock that must leave the outgoing layout.
    // A persistent stock item may be parented outside its current workstation.
    // Reserve ALL destinations before touching any native connection.
    if (outgoingCircuit != null)
    {
        bool committed = false;
        int removed = 0;
        bool removalAttempted = false;
        try
        {
            // Recheck all items and reservations before the first circuit mutation.
            outgoingConnections.Clear();
            foreach (var transfer in successfullyReserved)
            {
                if (!ReplacementTransferStillValid(transfer.Key, transfer.Value, levelRoot))
                { reason = "Replacement reservation changed before cleanup."; return false; }
                if (!TryCollectReplacementConnections(transfer.Key, levelRoot,
                        outgoingCircuit, outgoingConnections, out reason))
                    return false;
            }
            foreach (var entry in outgoingConnections)
            {
                // Callbacks can change reservations or the circuit. Recheck before each removal.
                foreach (var transfer in successfullyReserved)
                    if (!ReplacementTransferStillValid(transfer.Key, transfer.Value, levelRoot))
                    { reason = "Replacement reservation changed during cleanup."; return false; }
                if (!outgoingCircuit.TryGetConnection(entry.Key, out var connection)) continue;
                if (!connection.IsValid || connection.A != entry.Value.A || connection.B != entry.Value.B ||
                    connection.Kind != entry.Value.Kind || connection.Direction != entry.Value.Direction ||
                    !ReplacementConnectionTouchesTransfer(connection, successfullyReserved))
                { reason = "Connection changed ownership during cleanup: " + entry.Key; return false; }
                removalAttempted = true;
                if (!outgoingCircuit.TryRemoveConnection(entry.Key, out _))
                { reason = "Native connection removal rejected: " + entry.Key; return false; }
                removed++;
            }
            // No item may move until its native disconnection check passes.
            foreach (var transfer in successfullyReserved)
            {
                if (!ReplacementTransferStillValid(transfer.Key, transfer.Value, levelRoot) ||
                    !IsElectricallyDisconnected(transfer.Key))
                { reason = "Native post-cleanup safety check rejected: " + transfer.Key; return false; }
            }
            committed = true;
            if (removed > 0)
                Debug.Log("[SparkLevelTransitionV2] Detached " + removed +
                    " connections incident to relocating stock after storage preflight.", this);
        }
        catch (Exception ex)
        {
            reason = "Native cleanup exception: " + ex.Message;
            Debug.LogException(ex, this);
            return false;
        }
        finally
        {
            if (!committed)
            {
                foreach (var transfer in successfullyReserved)
                    if (transfer.Key && transfer.Value && transfer.Key.CurrentSlot != transfer.Value)
                        transfer.Value.Release(transfer.Key);
                if (removalAttempted)
                    Debug.LogWarning("[SparkLevelTransitionV2] Replacement stopped after some old wires were disconnected. Review the circuit; no forced stock move.", this);
            }
        }
    }

    // =====================================================
    // PHASE 3: IMMEDIATE COMMIT
    // =====================================================

    foreach (var transfer in successfullyReserved)
    {
        SparkShelfItem item = transfer.Key;
        SparkShelfSlot target = transfer.Value;

        SparkShelfSlot previous = item.CurrentSlot;

        CacheItemState(item);

        // Release old workstation/level slot.
        if (previous != null && previous != target)
        {
            previous.Release(item);
        }

        item.CurrentSlot = target;
        item.IsMoving = false;

        // No coroutine: old level is about to be destroyed.
        Freeze(item);

        item.transform.SetPositionAndRotation(
            target.Anchor.position,
            target.Anchor.rotation);

        // Always use a persistent parent during unload.
        // Even when parentToSlot == false.
        item.transform.SetParent(target.Anchor, true);

        // Prevent future Snap() calls from restoring
        // a parent belonging to a destroyed level.
        originalParents[item] = target.Anchor;

        if (previous != null && previous != target)
            previous.RefreshSmartBinding();

        target.RefreshSmartBinding();

        item.NotifyPlaced(target);
        ItemPlaced?.Invoke(item, target);

        if (logTransitions)
        {
            Debug.Log(
                "[SparkShelf] Preserved " +
                item.ItemId +
                " -> " + target.SlotId,
                item);
        }
    }

    if (logTransitions)
    {
        Debug.Log(
            "[SparkShelf] Level unload prepared. " +
            "Purchased items relocated: " +
            successfullyReserved.Count,
            this);
    }

    return true;
}




        private static bool ReplacementTerminalBelongsToLayout(SparkTerminal terminal, Transform root)
        {
            return terminal && root &&
                (terminal.transform == root || terminal.transform.IsChildOf(root));
        }

        private static bool ReplacementConnectionTouchesTransfer(SparkCircuitConnection connection,
            List<KeyValuePair<SparkShelfItem, SparkShelfSlot>> transfers)
        {
            if (!connection.IsValid) return false;
            foreach (var transfer in transfers)
            {
                if (!transfer.Key) continue;
                Transform itemRoot = transfer.Key.transform;
                if (ReplacementTerminalBelongsToLayout(connection.A, itemRoot) ||
                    ReplacementTerminalBelongsToLayout(connection.B, itemRoot)) return true;
            }
            return false;
        }

        private bool TryCollectReplacementConnections(SparkShelfItem item, Transform root,
            SparkCircuitSystem outgoingCircuit, Dictionary<ulong, SparkCircuitConnection> snapshot, out string reason)
        {
            reason = string.Empty;
            if (!item || !root || !outgoingCircuit)
            { reason = "Replacement item, root or circuit missing."; return false; }
            ResolveCircuitSystem();
            if (circuitSystem != outgoingCircuit)
            { reason = "Shelf and layout circuit managers differ."; return false; }
            foreach (var terminal in item.GetComponentsInChildren<SparkTerminal>(true))
            {
                if (!terminal) continue;
                outgoingCircuit.GetConnections(terminal, connectionBuffer);
                foreach (var connection in connectionBuffer)
                {
                    if (!connection.IsValid) continue;
                    if (!connection.Contains(terminal))
                    { reason = "Native terminal index mismatch: " + item.ItemId; return false; }
                    // This terminal belongs to the actual stock item being transferred,
                    // even if neither endpoint is a child of the outgoing layout.
                    if (snapshot.TryGetValue(connection.Id, out var recorded) &&
                        (recorded.A != connection.A || recorded.B != connection.B ||
                         recorded.Kind != connection.Kind || recorded.Direction != connection.Direction))
                    { reason = "Conflicting native connection snapshot: " + connection.Id; return false; }
                    snapshot[connection.Id] = connection;
                }
            }
            return true;
        }

        private bool ReplacementTransferStillValid(SparkShelfItem item, SparkShelfSlot target, Transform root)
        {
            if (!item || !target || !root || !IsRegistered(item) || !IsKnownSlot(target) ||
                item.IsMoving || motions.ContainsKey(item) || destinations.ContainsKey(item) ||
                !target.isActiveAndEnabled || target.Kind != SparkShelfSlotKind.Storage ||
                target.transform == root || target.transform.IsChildOf(root) ||
                !target.Anchor || target.Anchor == root || target.Anchor.IsChildOf(root) ||
                target.Occupant != item || !target.CanAccept(item)) return false;
            var current = item.CurrentSlot;
            if (current && current.Occupant != item) return false;
            return (current && (current.transform == root || current.transform.IsChildOf(root))) ||
                item.transform == root || item.transform.IsChildOf(root);
        }

        private void CacheItemState(SparkShelfItem item)
        {
            if (item == null) return;
            if (!originalParents.ContainsKey(item))
                originalParents.Add(item, item.transform.parent);

            if (!physics.ContainsKey(item))
            {
                Rigidbody rb = item.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    physics.Add(item, new RigidbodyState
                    {
                        body = rb,
                        wasKinematic = rb.isKinematic,
                        usedGravity = rb.useGravity
                    });
                }
            }
        }

        // Recover only already registered, disconnected authored stock under the audited rack.
        // Invoked once when the player opens the digital inventory, never from a frame loop.
        internal bool TryRepairDigitalStorage(SparkShelfItem item, out string reason)
        {
            reason = "";
            if (!Application.isPlaying || !isActiveAndEnabled || !initialized || !IsRegistered(item) ||
                !item || !item.isActiveAndEnabled || !item.AllowTouch || item.CurrentSlot || item.IsMoving ||
                motions.ContainsKey(item) || destinations.ContainsKey(item))
            { reason = "Not eligible for orphan storage repair"; return false; }
            var rack = item.GetComponentInParent<SparkDigitalShelfV4Presentation>(true);
            if (!rack || rack.gameObject.scene != gameObject.scene)
            { reason = "Not under audited native rack"; return false; }
            foreach (var pair in levelItems)
                if (pair.Value.Contains(item)) { reason = "Level-owned object"; return false; }
            if (manualPlacement && manualPlacement.HasSelection)
            { reason = "Clear native selection first"; return false; }
            if (!IsElectricallyDisconnected(item) || !CanMoveSafely(item))
            { reason = "Native movement/electrical check rejected"; return false; }

            SparkShelfSlot held = null;
            foreach (var s in slots)
            {
                if (!s || s.Occupant != item) continue;
                if (held && held != s) { reason = "Multiple slot reservations"; return false; }
                held = s;
            }
            var parent = item.GetComponentInParent<SparkShelfSlot>(true);
            var preferred = item.PreferredStorageSlot;
            // Never displace an occupant or invent a new preferred slot.
            var target = held ? held : preferred ? preferred : parent;
            if (!target || !IsKnownSlot(target) || !target.transform.IsChildOf(rack.transform) ||
                target.Kind != SparkShelfSlotKind.Storage || !target.isActiveAndEnabled || !target.CanAccept(item))
            { reason = "Intended storage unavailable: " + (target ? target.SlotId : "none"); return false; }
            if (parent && parent.Kind != SparkShelfSlotKind.Storage)
            { reason = "Item belongs to workstation hierarchy"; return false; }
            if (held && preferred && held != preferred)
            { reason = "Reservation conflicts with preferred storage"; return false; }
            if (parent && parent != target)
            { reason = "Authored parent conflicts with intended storage"; return false; }
            // Same reservation / occupancy / snap contract used by native initialization.
            // No stock count or electrical identity changes.
            CacheItemState(item);
            bool wasReserved = target.Occupant == item;
            var oldParent = item.transform.parent;
            var oldPosition = item.transform.position;
            var oldRotation = item.transform.rotation;
            try
            {
                if (!wasReserved && !target.TryReserve(item))
                { reason = "Native reserve rejected"; return false; }
                item.CurrentSlot = target;
                Snap(item, target);
                if (target.InstalledItem != item) throw new InvalidOperationException("Occupancy verification failed");
                reason = "Restored " + target.SlotId;
                return true;
            }
            catch (Exception ex)
            {
                item.CurrentSlot = null;
                item.transform.SetParent(oldParent, true);
                item.transform.SetPositionAndRotation(oldPosition, oldRotation);
                if (!wasReserved && target.Occupant == item) target.Release(item);
                reason = "Native storage repair exception: " + ex.Message;
                Debug.LogError("[DigitalShelfV5.3] " + reason, item);
                return false;
            }
        }

        private bool IsRegistered(SparkShelfItem item)
        {
            return item != null && Array.IndexOf(items, item) >= 0;
        }

        private void ResolveCircuitSystem()
        {
            if (circuitSystem != null) return;
            circuitSystem = GetComponentInParent<SparkCircuitSystem>();
            if (circuitSystem == null)
                circuitSystem = FindFirstObjectByType<SparkCircuitSystem>();
        }

        /// <summary>
        /// True only when none of this item's terminals has a valid
        /// registered connection. Refuses electrical items when the
        /// circuit manager is unavailable (fail-safe).
        /// </summary>
        private bool IsElectricallyDisconnected(SparkShelfItem item)
        {
            if (item == null) return false;

            SparkTerminal[] terminals =
                item.GetComponentsInChildren<SparkTerminal>(true);
            if (terminals.Length == 0) return true;

            ResolveCircuitSystem();
            if (circuitSystem == null)
            {
                Debug.LogWarning(
                    "[SparkShelf] Circuit system missing: cannot verify connections for " +
                    item.ItemId, item);
                return false;
            }

            foreach (SparkTerminal terminal in terminals)
            {
                if (terminal == null) continue;
                connectionBuffer.Clear();
                circuitSystem.GetConnections(terminal, connectionBuffer);
                foreach (SparkCircuitConnection connection in connectionBuffer)
                {
                    if (connection != null && connection.IsValid)
                    {
                        Debug.LogWarning(
                            "[SparkShelf] Disconnect wires before moving/removing " +
                            item.ItemId, item);
                        return false;
                    }
                }
            }
            return true;
        }

        private bool CanMoveSafely(SparkShelfItem item)
        {
            if (!IsRegistered(item) || !item.isActiveAndEnabled || item.IsMoving)
                return false;
            if (preventMovementWhileConnected && !IsElectricallyDisconnected(item))
                return false;
            return CanMoveItem == null || CanMoveItem(item);
        }

        public bool CanMoveItemSafely(SparkShelfItem item)
        {
            Initialize();
            return CanMoveSafely(item);
        }

        public bool Touch(SparkShelfItem item)
        {
            Initialize();
            if (!IsRegistered(item) || item == null || !item.AllowTouch || item.IsMoving)
                return false;

            if (manualPlacement != null && manualPlacement.isActiveAndEnabled)
                return manualPlacement.SelectItem(item);

            SparkShelfSlotKind kind = item.IsAtWorkbench
                ? SparkShelfSlotKind.Storage
                : SparkShelfSlotKind.Workstation;
            bool moved = MoveToCategorySlot(item, kind);
            if (moved) item.NotifySelected();
            return moved;
        }

        private SparkShelfSlot FindStorageSlot(SparkShelfItem item)
        {
            if (item == null) return null;
            SparkShelfSlot preferred = item.PreferredStorageSlot;
            if (preferred != null && preferred.isActiveAndEnabled &&
                preferred.Kind == SparkShelfSlotKind.Storage &&
                IsKnownSlot(preferred) && preferred.CanAccept(item))
                return preferred;

            foreach (SparkShelfSlot slot in slots)
            {
                if (slot != null && slot.isActiveAndEnabled &&
                    slot.Kind == SparkShelfSlotKind.Storage &&
                    slot.CanAccept(item))
                    return slot;
            }
            return null;
        }

        private bool IsKnownSlot(SparkShelfSlot slot)
        {
            return slot != null && Array.IndexOf(slots, slot) >= 0;
        }

        public bool MoveToCategorySlot(SparkShelfItem item, SparkShelfSlotKind kind)
        {
            Initialize();
            if (!CanMoveSafely(item)) return false;

            SparkShelfSlot preferred = kind == SparkShelfSlotKind.Storage
                ? item.PreferredStorageSlot
                : item.PreferredWorkstationSlot;

            if (preferred != null && IsKnownSlot(preferred) &&
                preferred.isActiveAndEnabled && preferred.Kind == kind &&
                preferred.CanAccept(item))
                return MoveToSlot(item, preferred);

            foreach (SparkShelfSlot slot in slots)
            {
                if (slot != null && slot.isActiveAndEnabled &&
                    slot.Kind == kind && slot.CanAccept(item))
                    return MoveToSlot(item, slot);
            }
            Debug.LogWarning("[SparkShelf] No free " + kind + " slot for " + item.ItemId, item);
            return false;
        }

        public bool MoveToSlot(SparkShelfItem item, SparkShelfSlot target)
        {
            Initialize();
            if (item == null || target == null)
{
    Debug.LogWarning("[Shelf DEBUG] Item or target is NULL", this);
    return false;
}

Debug.Log(
    $"[Shelf DEBUG] Item={item.name} | " +
    $"ItemRegistered={IsRegistered(item)} | " +
    $"Slot={target.name} | " +
    $"SlotRegistered={IsKnownSlot(target)} | " +
    $"SlotActive={target.isActiveAndEnabled} | " +
    $"Compatible={target.CanAccept(item)} | " +
    $"Occupant={(target.Occupant != null ? target.Occupant.name : "NONE")} | " +
    $"ItemActive={item.isActiveAndEnabled} | " +
    $"ItemMoving={item.IsMoving} | " +
    $"CanMoveSafely={CanMoveSafely(item)}",
    this
);
            if (target == null || !IsKnownSlot(target) ||
                !target.isActiveAndEnabled || !target.CanAccept(item) ||
                !CanMoveSafely(item))
                return false;

            if (item.CurrentSlot == target)
                return target.Occupant == item;

            if (!target.TryReserve(item)) return false;

            item.IsMoving = true;
            destinations[item] = target;
            motions[item] = StartCoroutine(AnimateMove(item, item.CurrentSlot, target));
            return true;
        }

        private IEnumerator AnimateMove(
            SparkShelfItem item, SparkShelfSlot previous, SparkShelfSlot target)
        {
            Transform tr = item.transform;
            Vector3 startPos = tr.position;
            Quaternion startRot = tr.rotation;
            Freeze(item);
            float elapsed = 0f;

            while (elapsed < travelSeconds)
            {
                elapsed += Time.deltaTime;
                float t = travelSeconds <= 0f ? 1f :
                    Mathf.Clamp01(elapsed / travelSeconds);
                float eased = motion == null ? t :
                    Mathf.Clamp01(motion.Evaluate(t));
                tr.SetPositionAndRotation(
                    Vector3.Lerp(startPos, target.Anchor.position, eased),
                    Quaternion.Slerp(startRot, target.Anchor.rotation, eased));
                yield return null;
            }

            CompleteMove(item, previous, target);
        }

        internal bool MoveHeldToSlot(SparkShelfItem item, SparkShelfSlot target, Func<Pose?> handPose)
        {
            Initialize();
            if (handPose == null || !CanMoveSafely(item) || !IsElectricallyDisconnected(item) ||
                !item.CurrentSlot || item.CurrentSlot.InstalledItem != item ||
                !IsKnownSlot(target) || !target.isActiveAndEnabled || item.CurrentSlot == target ||
                !target.TryReserve(item)) return false;

            item.IsMoving = true;
            destinations[item] = target;
            motions[item] = StartCoroutine(FollowHeldTransfer(item, item.CurrentSlot, target, handPose));
            return true;
        }

        private IEnumerator FollowHeldTransfer(SparkShelfItem item, SparkShelfSlot previous,
            SparkShelfSlot target, Func<Pose?> handPose)
        {
            Freeze(item);
            Transform part = item.transform;
            Pose source = new Pose(part.position, part.rotation);
            float deadline = Time.realtimeSinceStartup + 55f;
            yield return null;
            while (item && previous && previous.Occupant == item && target && target.isActiveAndEnabled && IsKnownSlot(target) &&
                target.Occupant == item && IsElectricallyDisconnected(item) && Time.realtimeSinceStartup < deadline)
            {
                Pose? sample = handPose();
                if (!sample.HasValue) break;
                Pose pose = sample.Value;
                part.SetPositionAndRotation(pose.position, pose.rotation);
                if (Vector3.Distance(pose.position, target.Anchor.position) <= .007f &&
                    Quaternion.Angle(pose.rotation, target.Anchor.rotation) <= 2f)
                {
                    CompleteMove(item, previous, target);
                    yield break;
                }
                yield return null;
            }

            destinations.Remove(item);
            motions.Remove(item);
            if (!item) yield break;
            if (target) target.Release(item);
            item.IsMoving = false;
            if (previous && previous.Occupant == item)
            {
                part.SetPositionAndRotation(source.position, source.rotation);
                previous.RefreshSmartBinding();
            }
        }

        private void CompleteMove(SparkShelfItem item, SparkShelfSlot previous, SparkShelfSlot target)
        {
            Snap(item, target);
            previous?.Release(item);
            item.CurrentSlot = target;
            item.IsMoving = false;
            destinations.Remove(item);
            motions.Remove(item);
            target.RefreshSmartBinding();
            item.NotifyPlaced(target);
            ItemPlaced?.Invoke(item, target);
            if (logTransitions)
                Debug.Log("[SparkShelf] " + item.ItemId + " -> " + target.SlotId, item);
        }

        private void Freeze(SparkShelfItem item)
        {
            if (!disablePhysicsWhileStored || item == null) return;
            if (!physics.TryGetValue(item, out RigidbodyState state) ||
                state.body == null) return;

            state.body.linearVelocity = Vector3.zero;
            state.body.angularVelocity = Vector3.zero;
            state.body.isKinematic = true;
            state.body.useGravity = false;
        }

        private void Snap(SparkShelfItem item, SparkShelfSlot slot)
        {
            if (item == null || slot == null) return;
            Freeze(item);
            item.transform.SetPositionAndRotation(
                slot.Anchor.position, slot.Anchor.rotation);

            if (parentToSlot)
                item.transform.SetParent(slot.Anchor, true);
            else if (originalParents.TryGetValue(item, out Transform parent))
                item.transform.SetParent(parent, true);
        }

        public bool TryReturnToShelf(SparkShelfItem item) =>
            MoveToCategorySlot(item, SparkShelfSlotKind.Storage);

        public bool TryPlaceOnWorkbench(SparkShelfItem item) =>
            MoveToCategorySlot(item, SparkShelfSlotKind.Workstation);

        // ============================================================
        // PURCHASED ITEM REGISTRATION
        // ============================================================

        /// <summary>
        /// Advisory preflight for a purchased prefab, without reserving a slot.
        /// Registration still validates the actual instance and electrical state.
        /// </summary>
        public bool RuntimeOmegaHasStorageFor(SparkShelfItem prefabItem)
        {
            Initialize();
            return prefabItem != null && FindStorageSlot(prefabItem) != null;
        }

        /// <summary>
        /// Registers an already instantiated purchased component and
        /// assigns it a free compatible storage slot.
        /// No inventory is consumed here; the economy service owns that.
        /// If registration fails, caller still owns the GameObject.
        /// </summary>
        public bool TryRegisterPurchasedItem(SparkShelfItem item)
        {
            Initialize();
            if (item == null || !item.isActiveAndEnabled || item.IsMoving)
                return false;

            if (IsRegistered(item))
                return item.CurrentSlot != null &&
                       item.CurrentSlot.Occupant == item;

            // Reject items already reserved by any of this shelf's slots.
            foreach (SparkShelfSlot slot in slots)
            {
                if (slot != null && slot.Occupant == item)
                    return false;
            }

            // The prefab should enter the shelf disconnected.
            if (!IsElectricallyDisconnected(item)) return false;

            SparkShelfSlot storage = FindStorageSlot(item);
            if (storage == null || !storage.TryReserve(item))
            {
                Debug.LogWarning(
                    "[SparkShelf] No free compatible storage slot for purchase: " +
                    item.ItemId, item);
                return false;
            }

            CacheItemState(item);
            int count = items.Length;
            Array.Resize(ref items, count + 1);
            items[count] = item;

            item.CurrentSlot = storage;
            item.IsMoving = false;
            Snap(item, storage);
            item.NotifyPlaced(storage);
            ItemPlaced?.Invoke(item, storage);

            if (logTransitions)
                Debug.Log("[SparkShelf] Registered purchased item: " + item.ItemId, item);
            return true;
        }

        // ============================================================
        // SAFE ITEM UNREGISTRATION / RECYCLING
        // ============================================================

        /// <summary>
        /// Checks whether a registered item may be removed from the
        /// shelf's bookkeeping. Always demands electrical disconnection,
        /// even if ordinary shelf movement permits connected items.
        /// Does NOT require a burned resistor; the recycle bin checks that.
        /// </summary>
        public bool CanUnregisterItem(SparkShelfItem item)
        {
            Initialize();
            if (!IsRegistered(item) || item.IsMoving || motions.ContainsKey(item) ||
                destinations.ContainsKey(item))
                return false;

            SparkShelfSlot current = item.CurrentSlot;
            if (current != null)
            {
                if (current.Kind != SparkShelfSlotKind.Storage ||
                    current.Occupant != item)
                    return false;
            }

            return IsElectricallyDisconnected(item);
        }

        /// <summary>
        /// Releases the storage slot and removes runtime bookkeeping.
        /// Does NOT destroy the object or award currency.
        /// The recycle bin should call this before Destroy().
        /// </summary>
        public bool TryUnregisterItem(SparkShelfItem item)
        {
            if (!CanUnregisterItem(item)) return false;

            SparkShelfSlot previous = item.CurrentSlot;
            previous?.Release(item);
            item.CurrentSlot = null;

            List<SparkShelfItem> updated = new List<SparkShelfItem>(items);
            updated.Remove(item);
            items = updated.ToArray();

            motions.Remove(item);
            destinations.Remove(item);
            physics.Remove(item);
            originalParents.Remove(item);

            // Item can now be destroyed by the recycle bin.
            if (logTransitions)
                Debug.Log("[SparkShelf] Unregistered item: " + item.ItemId, item);
            return true;
        }
        // ADD THIS METHOD INSIDE your existing SparkObjectShelf class, near TryUnregisterItem().
// Do NOT import this .txt as a separate C# class.

/// <summary>
/// Removes a burned resistor from a registered workstation OR storage slot.
/// Requires that all its circuit wires are already disconnected.
/// The caller owns visual disposal and Destroy() after success.
/// </summary>
public bool TryUnregisterBurnedItemForRecycling(SparkShelfItem item)
{
    Initialize();
    if (!IsRegistered(item) || item == null || item.IsMoving ||
        motions.ContainsKey(item) || destinations.ContainsKey(item))
        return false;

    SparkResistor resistor = item.GetComponentInChildren<SparkResistor>(true);
    if (resistor == null || !resistor.IsBurned) return false;
    if (!IsElectricallyDisconnected(item)) return false;

    SparkShelfSlot current = item.CurrentSlot;
    if (current != null && current.Occupant != item) return false;

    // Release the workstation immediately so a new resistor can be installed.
    current?.Release(item);
    item.CurrentSlot = null;
    item.IsMoving = false;

    List<SparkShelfItem> updated = new List<SparkShelfItem>(items);
    updated.Remove(item);
    items = updated.ToArray();
    motions.Remove(item);
    destinations.Remove(item);
    physics.Remove(item);
    originalParents.Remove(item);
    if (logTransitions)
        Debug.Log("[SparkShelf] Burned resistor unregistered: " + item.ItemId, item);
    return true;
}

        private void OnDisable()
        {
            foreach (KeyValuePair<SparkShelfItem, Coroutine> pair in motions)
                if (pair.Value != null) StopCoroutine(pair.Value);
            motions.Clear();

            foreach (KeyValuePair<SparkShelfItem, SparkShelfSlot> pair in destinations)
            {
                SparkShelfItem item = pair.Key;
                SparkShelfSlot destination = pair.Value;
                if (item == null) continue;
                if (destination != null) destination.Release(item);
                if (item.CurrentSlot != null) Snap(item, item.CurrentSlot);
                item.IsMoving = false;
            }
            destinations.Clear();
        }

                private void RegisterAdditionalStorageSlots()
        {
            if (additionalStorageSlots == null ||
                additionalStorageSlots.Length == 0)
                return;

            List<SparkShelfSlot> registered =
                new List<SparkShelfSlot>(slots);

            foreach (SparkShelfSlot slot in additionalStorageSlots)
            {
                if (slot == null ||
                    slot.Kind != SparkShelfSlotKind.Storage ||
                    registered.Contains(slot))
                    continue;

                registered.Add(slot);
            }

            slots = registered.ToArray();
        }

       public void RegisterRuntimeSlots(Transform levelRoot)
{
    Initialize();

    if (levelRoot == null)
        return;

    List<SparkShelfSlot> registered =
        new List<SparkShelfSlot>();

    // Preserve existing valid slot references.
    foreach (SparkShelfSlot slot in slots)
    {
        if (slot != null && !registered.Contains(slot))
            registered.Add(slot);
    }

    SparkShelfSlot[] runtimeSlots =
        levelRoot.GetComponentsInChildren<SparkShelfSlot>(true);

    int added = 0;

    foreach (SparkShelfSlot slot in runtimeSlots)
    {
        if (slot == null || registered.Contains(slot))
            continue;

        registered.Add(slot);
        added++;
    }

    slots = registered.ToArray();

    Debug.Log(
        $"[SparkShelf] Registered {added} runtime slots. " +
        $"Total: {slots.Length}",
        this);
}

        
public void UnregisterRuntimeSlots(Transform levelRoot)
{
    if (levelRoot == null || slots == null)
        return;

    SparkShelfSlot[] runtimeSlots =
        levelRoot.GetComponentsInChildren<SparkShelfSlot>(true);

    HashSet<SparkShelfSlot> removing =
        new HashSet<SparkShelfSlot>(runtimeSlots);

    List<SparkShelfSlot> remaining =
        new List<SparkShelfSlot>();

    foreach (SparkShelfSlot slot in slots)
    {
        if (slot != null && !removing.Contains(slot))
            remaining.Add(slot);
    }

    slots = remaining.ToArray();
}
public bool TryRecycleItem(SparkShelfItem item, out string reason)
{
    Initialize();
    reason = null;

    if (item == null || !IsRegistered(item))
    {
        reason = "Item is not registered with this shelf.";
        return false;
    }
    if (!item.isActiveAndEnabled || !item.gameObject.activeInHierarchy ||
        !item.AllowTouch || item.IsMoving || motions.ContainsKey(item) ||
        destinations.ContainsKey(item))
    {
        reason = "Item is unavailable, locked, or still moving.";
        return false;
    }
    if (CanMoveItem != null && !CanMoveItem(item))
    {
        reason = "Level rules currently prevent moving this item.";
        return false;
    }

    SparkShelfSlot previous = item.CurrentSlot;
    if (previous == null || previous.Occupant != item)
    {
        reason = "Item/slot occupancy does not agree. Check initial registration.";
        return false;
    }
    if (previous.Kind != SparkShelfSlotKind.Workstation &&
        previous.Kind != SparkShelfSlotKind.Storage)
    {
        reason = "This slot cannot be recycled from.";
        return false;
    }

    // Mandatory even when preventMovementWhileConnected == false.
    if (!IsElectricallyDisconnected(item))
    {
        reason = "Disconnect ALL wires from the item before recycling.";
        return false;
    }

    previous.Release(item);
    item.CurrentSlot = null;
    item.IsMoving = false;

    List<SparkShelfItem> remaining = new List<SparkShelfItem>(items);
    remaining.Remove(item);
    items = remaining.ToArray();
    motions.Remove(item);
    destinations.Remove(item);
    physics.Remove(item);
    originalParents.Remove(item);

    // Notify smart-slot listeners; old binding points must be masked.
    previous.RefreshSmartBinding();
    ItemRecycled?.Invoke(item, previous);

    if (logTransitions)
        Debug.Log("[SparkShelf] Recycled " + item.ItemId +
                  " from " + previous.SlotId, this);
    return true;
}




    }
}
