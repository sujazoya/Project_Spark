using System.Collections.Generic;
using AAAUI.VFX;
using ProjectSpark.Circuit;
using ProjectSpark.Gameplay;
using UnityEngine;

namespace ProjectSpark.SparkV5.Pro
{
    internal interface ISparkBoardMotionPlanning
    {
        bool PlanPickupDetour(string routeId);
        bool PlanWithdrawal(string routeId);
        bool PlanShortLeadStance(string routeId) => false;
        bool PlanWidePickupTurns(string routeId) => false;
    }

    internal interface ISparkBoardCopperRoute
    {
        bool TryPreparePhysicalRoute(string routeId, out SparkTerminal from, out SparkTerminal to, out string reason);
        bool OwnsPhysicalRoute(string routeId, SparkTerminal from, SparkTerminal to,
            SignalWireBuilder builder, bool routeMayBeConnected);
    }

    /// <summary>
    /// Real native-wire adapter for Project Spark's existing PLAYER SignalWireBuilder.
    /// There is NO LineRenderer, second cable prefab, or direct TryCreateConnection call here.
    /// SignalWireBuilder owns the same SignalPathMesh and SparkCircuitSystem registration
    /// that player input uses. SparkNativeWireDirector controls the staged motion.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SparkAINativeSignalWirePort : SparkAINativeWirePort
    {
        [Header("Existing PLAYER wire tool (optional scene reference)")]
        [SerializeField] private SignalWireBuilder playerBuilder;
        [SerializeField] private SparkProExecutive executive;
        [SerializeField] private bool findActiveBuilderAutomatically = true;
        [SerializeField] private bool verbose;

        private readonly List<SparkCircuitConnection> connections = new List<SparkCircuitConnection>(8);
        private SignalWireBuilder engagedBuilder;
        private SparkTerminal source;
        private SparkTerminal destination;
        private SparkCircuitSystem authoritativeCircuit;
        private SignalPath realCablePath;
        private WireDrawingMode priorMode;
        private TerminalCableRouting priorRoute;
        private TerminalWireInputStyle priorInput;
        private bool priorExternalInput;
        private bool configurationCaptured;
        private bool active;
        private bool sourceAttached;
        private bool usePlayerPointer;
        private ulong lastAIConnectionId;
        private SparkCircuitSystem lastCircuit;
        private SignalWireBuilder lastBuilder;
        private Withdrawal withdrawal;
        private string lastError = "Not initialized";
        private ISparkBoardCopperRoute routeBoard;
        private string routeId;
        private SparkTerminal routeFrom, routeTo;
        internal bool HasBoardRoute => routeId != null;

        internal bool ReserveBoardRoute(ISparkBoardCopperRoute board, string id, SparkTerminal from, SparkTerminal to)
        {
            if (active || HasBoardRoute || board == null || !TryFindPlayerBuilder(out var builder, out _) ||
                !board.OwnsPhysicalRoute(id, from, to, builder, routeMayBeConnected: false)) return false;
            routeBoard = board;
            routeId = id;
            routeFrom = from;
            routeTo = to;
            return true;
        }

        internal void ReleaseBoardRoute()
        {
            routeBoard = null;
            routeId = null;
            routeFrom = routeTo = null;
        }

        internal bool BoardRouteStillValid(bool connected)
        {
            var builder = engagedBuilder;
            if (!builder && !TryFindPlayerBuilder(out builder, out _)) return false;
            return routeBoard != null && routeBoard.OwnsPhysicalRoute(routeId, routeFrom, routeTo, builder, connected);
        }

        public string LastError => lastError;
        public SignalWireBuilder ResolvedPlayerBuilder => engagedBuilder != null ? engagedBuilder : playerBuilder;
        public bool IsWiring => active;
        public SparkTerminal ActiveDestination => active ? destination : null;
        public bool UsesPlayerPointer => active && usePlayerPointer;
        public ulong LastAIConnectionId => lastAIConnectionId;
        internal float ActiveCableEndDiameter =>
            realCablePath && realCablePath.TryGetComponent<SignalPathMesh>(out var mesh) ? mesh.SimulatedEndDiameter : 0f;
        public override bool IsConfigured
        {
            get
            {
                SignalWireBuilder candidate;
                string error;
                return TryFindPlayerBuilder(out candidate, out error);
            }
        }

        private void Awake()
        {
            if (!executive) executive = GetComponent<SparkProExecutive>();
        }

        private void OnDisable()
        {
            if (active) Abort();
            ReleaseBoardRoute();
        }

        internal bool TryFindPlayerBuilder(out SignalWireBuilder resolved, out string error)
        {
            resolved = null;
            error = null;
            SparkCircuitSystem expected = executive && executive.ActiveLevelManager
                ? executive.ActiveLevelManager.CircuitSystem : null;

            if (playerBuilder && playerBuilder.isActiveAndEnabled &&
                playerBuilder.gameObject.activeInHierarchy)
            {
                if (expected == null || playerBuilder.Circuit == null ||
                    playerBuilder.Circuit == expected)
                {
                    resolved = playerBuilder;
                    return true;
                }
            }

            if (!findActiveBuilderAutomatically)
            {
                error = "Assign the active player's SignalWireBuilder in the Inspector.";
                return false;
            }

            SignalWireBuilder[] all = FindObjectsByType<SignalWireBuilder>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            SignalWireBuilder only = null;
            SignalWireBuilder exact = null;
            int count = 0, exactCount = 0;
            for (int i = 0; i < all.Length; i++)
            {
                SignalWireBuilder candidate = all[i];
                if (!candidate || !candidate.isActiveAndEnabled || !candidate.gameObject.activeInHierarchy)
                    continue;
                if (expected != null && candidate.Circuit == expected)
                {
                    exact = candidate;
                    exactCount++;
                    continue;
                }
                if (expected != null && candidate.Circuit != null && candidate.Circuit != expected)
                    continue;
                count++;
                only = candidate;
            }
            if (exactCount == 1)
            {
                resolved = exact;
                return true;
            }
            if (exactCount == 0 && count == 1)
            {
                resolved = only;
                return true;
            }
            error = exactCount + count == 0
                ? "No active player SignalWireBuilder was found in this laboratory."
                : "Multiple player wire builders are active; assign the correct builder explicitly.";
            return false;
        }

        public override bool Begin(SparkTerminal a, SparkTerminal b, out string error) =>
            Begin(a, b, false, out error);

        internal bool Begin(SparkTerminal a, SparkTerminal b, bool playerPointer, out string error)
        {
            error = null;
            if (active || withdrawal != null)
            {
                error = "Spark already holds a native wire.";
                return false;
            }
            if (!a || !b || a == b)
            {
                error = "Two different valid terminals are required.";
                return false;
            }
            if (!a.gameObject.activeInHierarchy || !b.gameObject.activeInHierarchy)
            {
                error = "One or both terminals are inactive.";
                return false;
            }
            if (!TryFindPlayerBuilder(out SignalWireBuilder candidate, out error))
            {
                lastError = error;
                return false;
            }
            if (candidate.IsDrawing || SignalWireBuilder.AnyWireDrawing)
            {
                error = "The player is already drawing a wire. Finish or cancel it first.";
                return false;
            }
            SparkCircuitSystem circuit = executive && executive.ActiveLevelManager
                ? executive.ActiveLevelManager.CircuitSystem : candidate.Circuit;
            if (!circuit)
            {
                error = "No authoritative circuit system is available for this level.";
                return false;
            }
            if (candidate.Circuit != null && candidate.Circuit != circuit)
            {
                error = "Player wire builder belongs to a different circuit.";
                return false;
            }
            if (circuit.HasConnectionBetween(a, b))
            {
                error = "These terminals are already connected.";
                return false;
            }
            if (routeId != null && (playerPointer || a != routeFrom || b != routeTo || !BoardRouteStillValid(false)))
            { error = "The exact isolated board route is no longer available for the physical tool."; return false; }
            if (a.SharesElectricalOwnerWith(b) && routeId == null)
            {
                error = "Refusing a direct short across the same component.";
                return false;
            }
            if (!a.CanConnectTo(b, SparkConnectionKind.Wire,
                SparkConnectionDirection.Bidirectional, out error))
            {
                lastError = error;
                return false;
            }
            engagedBuilder = candidate;
            authoritativeCircuit = circuit;
            source = a;
            destination = b;
            priorMode = candidate.DrawingMode;
            priorRoute = candidate.CableRouting;
            priorInput = candidate.TerminalInputStyle;
            priorExternalInput = candidate.ExternalInputControl;
            configurationCaptured = true;
            active = true;
            sourceAttached = false;
            usePlayerPointer = playerPointer;
            // Configure the SAME builder the player uses. No electrical change yet.
            candidate.SetWireDrawingMode(WireDrawingMode.TerminalToTerminal);
            if (!playerPointer)
            {
                candidate.SetTerminalCableRouting(TerminalCableRouting.Straight);
                candidate.SetTerminalInputStyle(TerminalWireInputStyle.ClickToConnect);
            }
            candidate.SetExternalInputControl(true);
            if (verbose) Debug.Log("[Spark Native v10] Player wire builder reserved: " + candidate.name, this);
            return true;
        }

        public override bool AttachSource(SparkTerminal a, out string error)
        {
            error = null;
            if (!active || !engagedBuilder || a != source || sourceAttached)
            {
                error = "Invalid native wire source stage.";
                return false;
            }
            if (routeId != null && !BoardRouteStillValid(false))
            { error = "The selected board route changed before pickup."; return false; }
            if (engagedBuilder.IsDrawing)
            {
                error = "Player wire builder was taken by another action.";
                return false;
            }
            if (!engagedBuilder.BeginWire(a, DeterminePolarity(a)))
            {
                error = "The real player's SignalWireBuilder refused to begin the cable. Check SignalPath_Manager and terminal capacity.";
                return false;
            }
            if (engagedBuilder.Circuit != authoritativeCircuit)
            {
                engagedBuilder.CancelWire();
                error = "The wire builder resolved a different circuit after starting; cable cancelled.";
                return false;
            }
            realCablePath = engagedBuilder.CurrentPath;
            if (!realCablePath)
            {
                engagedBuilder.CancelWire();
                error = "Player wire builder started but did not create a real SignalPath cable.";
                sourceAttached = false;
                return false;
            }
            sourceAttached = true;
            if (verbose) Debug.Log("[Spark Native v10] Real player cable started: " + a.name, this);
            return true;
        }

        public override bool MoveLooseEnd(Vector3 worldPosition, out string error)
        {
            error = null;
            if (!active || !engagedBuilder || !sourceAttached || !engagedBuilder.IsDrawing)
            {
                error = "No active player cable to move.";
                return false;
            }
            if (!IsFinite(worldPosition))
            {
                error = "Invalid wire endpoint coordinates.";
                return false;
            }
            if (!usePlayerPointer && engagedBuilder.TryUpdateExternalTerminalEndpoint(worldPosition)) return true;
            error = "This cable session does not accept a physical endpoint update.";
            return false;
        }

        internal bool MovePlayerPointer(Vector3 position) =>
            active && sourceAttached && usePlayerPointer && engagedBuilder &&
            engagedBuilder.TryUpdateExternalTerminalPointer(position);

        internal bool ShowCableShape(SparkCableSimulation cable, float extensionLimit)
        {
            if (!active || !sourceAttached || usePlayerPointer || !engagedBuilder || !source)
            { lastError = "The active native preview is unavailable."; return false; }
            if (routeId != null && !BoardRouteStillValid(false))
            { lastError = "The selected board route changed during cable handling."; return false; }
            if (!TryValidateCableGeometry(cable.Points, source.transform.position, cable.Length, extensionLimit,
                    out _, out _, out lastError))
                return false;
            if (engagedBuilder.TrySetExternalCableShape(cable.Points)) return true;
            lastError = "SignalWireBuilder rejected the active cable shape.";
            return false;
        }

        public static bool TryValidateCableGeometry(Vector3[] points, Vector3 sourcePosition,
            float restLength, float extensionLimit, out float route, out float maximumSegmentRatio, out string reason)
        {
            route = maximumSegmentRatio = 0f;
            reason = null;
            const float positionPrecision = .001f;
            if (points == null || points.Length < 2 || !IsFinite(sourcePosition) ||
                !float.IsFinite(restLength) || restLength <= 0f ||
                !float.IsFinite(extensionLimit) || extensionLimit < 0f ||
                !IsFinite(points[0]) || !IsFinite(points[points.Length - 1]) ||
                (points[0] - sourcePosition).sqrMagnitude > positionPrecision * positionPrecision)
            { reason = "Cable endpoints, rest length or source position are invalid."; return false; }
            Vector3 chord = points[points.Length - 1] - points[0];
            float span = chord.magnitude;
            float step = span / (points.Length - 1);
            Vector3 axis = span > positionPrecision ? chord / span : Vector3.zero;
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 delta = points[i] - points[i - 1];
                if (!IsFinite(delta) || Vector3.Dot(delta, axis) < -positionPrecision)
                { reason = "Cable has a non-finite or backward segment."; return false; }
                float segment = delta.magnitude;
                route += segment;
                maximumSegmentRatio = Mathf.Max(maximumSegmentRatio, segment / Mathf.Max(positionPrecision, step));
            }
            float visibleLimit = SparkCableSimulation.MaximumVisibleRatio;
            if (route > Mathf.Min(span * visibleLimit, restLength * (1f + extensionLimit)) + positionPrecision ||
                maximumSegmentRatio > visibleLimit + positionPrecision / Mathf.Max(positionPrecision, step))
            { reason = $"Cable geometry exceeds the span or lead budget (route {route:F3}, span {span:F3}, peak segment ratio {maximumSegmentRatio:F3})."; return false; }
            return true;
        }

        public override bool AttachDestination(SparkTerminal b, out string error)
        {
            error = null;
            if (!active || !sourceAttached || !engagedBuilder || b != destination ||
                !engagedBuilder.IsDrawing || !source || !authoritativeCircuit)
            {
                error = "Native destination is invalid or no cable is being drawn.";
                return false;
            }
            SignalWireBuilder builder = engagedBuilder;
            if (routeId != null && !BoardRouteStillValid(false))
            { error = "The selected board route changed before insertion."; return false; }
            SparkCircuitSystem circuit = authoritativeCircuit;
            SparkTerminal a = source;
            // Finishes the real player cable mesh AND commits its electrical link.
            bool connected = builder.TryFinishTerminalWire(b);
            if (!connected)
            {
                error = "The player's Wire Tool rejected the destination. The preview was discarded.";
                RestoreBuilderSettings();
                ClearSession();
                return false;
            }
            circuit.GetConnections(a, connections);
            ulong createdId = 0;
            for (int i = 0; i < connections.Count; i++)
            {
                if (connections[i].Connects(a, b))
                {
                    createdId = connections[i].Id;
                    break;
                }
            }
            connections.Clear();
            if (createdId == 0 || !circuit.HasConnection(createdId))
            {
                error = "The real cable finished but the authoritative circuit could not verify its connection.";
                RestoreBuilderSettings();
                ClearSession();
                return false;
            }
            if (!realCablePath || !realCablePath.gameObject.activeInHierarchy)
            {
                // Never accept a graph-only result from the supposedly native player tool.
                builder.RemoveConnectedWire(createdId);
                error = "Electrical connection exists, but the native SignalPath cable is missing; rolled back.";
                RestoreBuilderSettings();
                ClearSession();
                return false;
            }
            lastAIConnectionId = createdId;
            lastCircuit = circuit;
            lastBuilder = builder;
            if (verbose) Debug.Log("[Spark Native v10] Real player wire complete, connection " + createdId, this);
            RestoreBuilderSettings();
            ClearSession();
            return true;
        }

        public override void Abort()
        {
            EndWithdrawal();
            if (engagedBuilder && sourceAttached && engagedBuilder.IsDrawing)
                engagedBuilder.CancelWire(); // removes only the in-progress player cable.
            RestoreBuilderSettings();
            ClearSession();
        }

        internal bool TryReserveWithdrawal(SparkTerminal fixedTerminal, SparkTerminal plug, out string error)
        {
            error = null;
            if (active || withdrawal != null || SignalWireBuilder.AnyWireDrawing)
            { error = "The player Wire Tool is busy."; return false; }
            if (!lastBuilder || !lastCircuit || !lastCircuit.TryGetConnection(lastAIConnectionId, out var connection) ||
                !connection.Connects(fixedTerminal, plug) || connection.Kind != SparkConnectionKind.Wire)
            { error = "The last Spark-created wire could not be resolved in the native circuit."; return false; }
            var manager = lastBuilder.NativePathManager;
            if (!manager || manager.Circuit != lastCircuit || !manager.TryGetPath(connection.Id, out var path) ||
                !path.TryGetComponent(out SignalPathMesh mesh) || !mesh.UsesTerminalCable || mesh.HasManualRoute)
            { error = "The native path is missing, manually routed or no longer bound to this circuit."; return false; }
            var points = path.GetRenderPoints();
            float length = 0f;
            for (int i = 1; i < points.Length; i++) length += Vector3.Distance(points[i - 1], points[i]);
            if (points.Length < 2 || !float.IsFinite(length) || length <= .001f || !path.gameObject.activeInHierarchy ||
                Vector3.Distance(points[0], fixedTerminal.transform.position) > .02f ||
                Vector3.Distance(points[^1], plug.transform.position) > .02f)
            { error = "The native cable shape is no longer seated at both terminals."; return false; }
            withdrawal = new Withdrawal(lastBuilder, manager, path, mesh, connection, length, points, fixedTerminal, plug);
            lastBuilder.SetExternalInputControl(true);
            error = null;
            return true;
        }

        internal float WithdrawalLength => withdrawal?.Length ?? 0f;
        internal float WithdrawalDiameter => withdrawal?.Mesh.SimulatedEndDiameter ?? 0f;
        internal bool OwnsWithdrawal => withdrawal != null && withdrawal.Builder && withdrawal.Builder.isActiveAndEnabled &&
            withdrawal.Builder.ExternalInputControl && !SignalWireBuilder.AnyWireDrawing && withdrawal.Path &&
            withdrawal.Path.gameObject.activeInHierarchy && (withdrawal.Detached ||
                withdrawal.Manager.TryGetPath(withdrawal.Connection.Id, out var path) && path == withdrawal.Path);

        internal bool CommitWithdrawal()
        {
            if (!OwnsWithdrawal || withdrawal.Detached ||
                !withdrawal.Manager.TryDetachForWithdrawal(withdrawal.Path, withdrawal.Connection)) return false;
            withdrawal.Detached = true;
            withdrawal.Mesh.BindTerminalAnchors(null, null, false);
            withdrawal.Mesh.UseSimulatedTerminalShape();
            lastAIConnectionId = 0;
            lastBuilder = null;
            lastCircuit = null;
            return true;
        }

        internal bool PreviewWithdrawal(Vector3 grip, float extension)
        {
            if (!OwnsWithdrawal || withdrawal.Detached) return false;
            var operation = withdrawal;
            var seated = operation.SeatedPoints;
            var adjusted = operation.AdjustedPoints;
            Vector3 displacement = grip - seated[^1];
            float length = 0f;
            for (int i = 0; i < seated.Length; i++)
            {
                float endWeight = i / (float)(seated.Length - 1);
                adjusted[i] = seated[i] + displacement * endWeight * endWeight * endWeight;
                if (i > 0) length += Vector3.Distance(adjusted[i - 1], adjusted[i]);
            }
            if (!float.IsFinite(length) || length > operation.Length * (1f + extension) + .001f) return false;
            if (!operation.Previewed)
            {
                operation.Previewed = true;
                operation.Mesh.BindTerminalAnchors(null, null, false);
                operation.Mesh.UseSimulatedTerminalShape();
            }
            WriteShape(operation, adjusted, true);
            return true;
        }

        internal bool ShowWithdrawnCable(SparkCableSimulation cable, Vector3 anchor, float extension)
        {
            if (!OwnsWithdrawal || !withdrawal.Detached || !TryValidateCableGeometry(cable.Points, anchor,
                    cable.Length, extension, out _, out _, out _)) return false;
            WriteShape(withdrawal, cable.Points, true);
            return true;
        }

        private static void WriteShape(Withdrawal operation, Vector3[] points, bool preview)
        {
            operation.Path.Clear();
            int count = preview ? points.Length - 1 : points.Length;
            for (int i = 0; i < count; i++) operation.Path.AddPoint(points[i]);
            if (preview) operation.Path.SetPreviewPoint(points[^1]);
            operation.Mesh.Rebuild();
        }

        internal void EndWithdrawal()
        {
            var operation = withdrawal;
            withdrawal = null;
            if (operation == null) return;
            if (operation.Detached && operation.Manager && operation.Path) operation.Manager.RemoveWire(operation.Path);
            else if (operation.Previewed && operation.Path && operation.Mesh)
            {
                operation.Mesh.RestoreSimulatedTerminalShape(operation.WasSimulated);
                WriteShape(operation, operation.SeatedPoints, operation.HadPreview);
                operation.Mesh.BindTerminalAnchors(operation.Anchor ? operation.Anchor.transform : null,
                    operation.Plug ? operation.Plug.transform : null, operation.FollowedAnchors);
            }
            if (operation.Builder) operation.Builder.SetExternalInputControl(operation.PriorInput);
        }

        private sealed class Withdrawal
        {
            internal readonly SignalWireBuilder Builder;
            internal readonly SignalPath_Manager Manager;
            internal readonly SignalPath Path;
            internal readonly SignalPathMesh Mesh;
            internal readonly SparkCircuitConnection Connection;
            internal readonly float Length;
            internal readonly Vector3[] SeatedPoints, AdjustedPoints;
            internal readonly SparkTerminal Anchor, Plug;
            internal readonly bool FollowedAnchors, HadPreview, WasSimulated, PriorInput;
            internal bool Detached, Previewed;

            internal Withdrawal(SignalWireBuilder builder, SignalPath_Manager manager, SignalPath path,
                SignalPathMesh mesh, SparkCircuitConnection connection, float length, Vector3[] points,
                SparkTerminal anchor, SparkTerminal plug)
            {
                Builder = builder;
                Manager = manager;
                Path = path;
                Mesh = mesh;
                Connection = connection;
                Length = length;
                SeatedPoints = points;
                AdjustedPoints = new Vector3[points.Length];
                Anchor = anchor;
                Plug = plug;
                FollowedAnchors = mesh.FollowsTerminalAnchors;
                HadPreview = path.HasPreview;
                WasSimulated = mesh.HasSimulatedTerminalShape;
                PriorInput = builder.ExternalInputControl;
            }
        }

        public override bool UndoLastCompletedWire(out string error)
        {
            error = null;
            if (active)
            {
                error = "Cancel the active wire before undoing.";
                return false;
            }
            if (lastAIConnectionId == 0 || !lastCircuit || !lastBuilder)
            {
                error = "No confirmed Spark-created native wire is available to undo.";
                return false;
            }
            if (!lastCircuit.HasConnection(lastAIConnectionId))
            {
                error = "The last Spark-created wire has already been removed.";
                lastAIConnectionId = 0;
                return false;
            }
            // Removes both real cable mesh and registered topology via player's manager.
            bool removed = lastBuilder.RemoveConnectedWire(lastAIConnectionId);
            if (!removed)
            {
                SparkWireRegistry[] registries = FindObjectsByType<SparkWireRegistry>(
                    FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < registries.Length && !removed; i++)
                {
                    if (!registries[i] || !registries[i].PathManager ||
                        registries[i].PathManager.Circuit != lastCircuit) continue;
                    removed = registries[i].RemoveWire(lastAIConnectionId);
                }
            }
            if (!removed || lastCircuit.HasConnection(lastAIConnectionId))
            {
                error = "Player wire manager did not confirm removal of the exact Spark-created cable.";
                return false;
            }
            lastAIConnectionId = 0;
            lastBuilder = null;
            lastCircuit = null;
            return true;
        }

        private void RestoreBuilderSettings()
        {
            if (!configurationCaptured || !engagedBuilder) return;
            // Complete or cancel the temporary path before restoring player settings.
            if (engagedBuilder.IsDrawing) engagedBuilder.CancelWire();
            engagedBuilder.SetTerminalInputStyle(priorInput);
            engagedBuilder.SetTerminalCableRouting(priorRoute);
            engagedBuilder.SetWireDrawingMode(priorMode);
            engagedBuilder.SetExternalInputControl(priorExternalInput);
            configurationCaptured = false;
        }

        private void ClearSession()
        {
            active = false;
            sourceAttached = false;
            source = null;
            destination = null;
            authoritativeCircuit = null;
            realCablePath = null;
            engagedBuilder = null;
            configurationCaptured = false;
        }

        private static bool IsFinite(Vector3 p)
        {
            return !float.IsNaN(p.x) && !float.IsNaN(p.y) && !float.IsNaN(p.z) &&
                !float.IsInfinity(p.x) && !float.IsInfinity(p.y) && !float.IsInfinity(p.z);
        }

        private static WirePolarity DeterminePolarity(SparkTerminal terminal)
        {
            SparkElectricalComponent component = terminal.GetComponentInParent<SparkElectricalComponent>();
            if (component is SparkPowerSupply)
            {
                SparkTerminal[] terminals = component.GetComponentsInChildren<SparkTerminal>(true);
                if (terminals.Length > 0 && terminals[0] == terminal) return WirePolarity.Positive;
                if (terminals.Length > 1 && terminals[1] == terminal) return WirePolarity.Negative;
            }
            if (terminal.Polarity == SparkTerminalPolarity.Positive) return WirePolarity.Positive;
            if (terminal.Polarity == SparkTerminalPolarity.Negative) return WirePolarity.Negative;
            return WirePolarity.Positive;
        }
    }
}
