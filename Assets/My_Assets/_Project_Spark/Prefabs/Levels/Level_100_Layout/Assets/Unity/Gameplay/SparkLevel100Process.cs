using System;
using System.Collections.Generic;
using AAAUI.VFX;
using ProjectSpark.Circuit;
using ProjectSpark.SparkV5.Pro;
using UnityEngine;

namespace ProjectSpark.Gameplay
{
    public sealed partial class SparkLevel100Process : MonoBehaviour, ISparkBoardCopperRoute
    {
        public const string Design = "DNX8-EDU-1";
        public const int PartCount = 70, RouteCount = 92, ViaCount = 20;
        public static string Proof(int index) => $"L100_Proof_{index + 1}";

        internal enum ConstructionAction { FitPart, SolderPart, PlateVia, PrepareCopper }

        internal bool TryExecuteConstructionAction(ConstructionAction action, string targetId, string routeId,
            out SparkTerminal from, out SparkTerminal to, out string reason)
        {
            from = to = null;
            if (action == ConstructionAction.PrepareCopper)
                return TryPrepareConstructionRoute(targetId, false, out from, out to, out reason);
            if (action == ConstructionAction.PlateVia)
            {
                var route = routes != null ? Array.Find(routes, row => row != null && row.id == routeId) : null;
                if (route == null || string.IsNullOrWhiteSpace(targetId) || route.viaId != targetId)
                { reason = "The authored via does not belong to the requested board route."; return false; }
                return TryPrepareConstructionRoute(routeId, true, out from, out to, out reason);
            }
            if (!CheckConstructionContext(0, out reason)) return false;
            if (action != ConstructionAction.FitPart && action != ConstructionAction.SolderPart)
            { reason = "This construction action has no native board operation."; return false; }

            int index = -1;
            for (int i = 0; parts != null && i < parts.Length; i++)
            {
                if (parts[i] == null || string.IsNullOrWhiteSpace(targetId) ||
                    !string.Equals(parts[i].label, targetId, StringComparison.Ordinal)) continue;
                if (index >= 0) { reason = "Multiple authored footprints match this part ID."; return false; }
                index = i;
            }
            if (index < 0)
            { reason = "No authored footprint matches this part ID."; return false; }
            var part = parts[index];
            if (!part.footprint || !part.model || !part.contact ||
                !part.footprint.IsChildOf(layout.transform) || !part.model.transform.IsChildOf(layout.transform) ||
                !part.contact.transform.IsChildOf(layout.transform))
            { reason = "The part, footprint and assembly contact must belong to this active board."; return false; }

            if (action == ConstructionAction.FitPart)
            {
                if (part.contact.IsClosed)
                { reason = "The selected footprint is already soldered."; return false; }
                SelectFootprint(index);
                SelectPart(index);
                if (FitPart() && seated && footprint == index && !part.contact.IsClosed) return true;
                reason = message;
                return false;
            }

            if (footprint != index || selectedPart != index || !seated)
            { reason = "Solder requires the matching native part to be fitted first."; return false; }
            if (Solder() && part.contact.IsClosed) return true;
            reason = message;
            return false;
        }

        [Serializable]
        public sealed class Part
        {
            public string label;
            public GameObject model;
            public Transform footprint;
            public SparkSwitch contact;
        }

        [Serializable]
        public sealed class Route
        {
            public string id, group, net, viaId;
            public int layer, exitLayer;
            public SparkTerminal from, to;
            public SparkSwitch barrel;
            public LineRenderer copper;
        }

        public SparkLevelLayout layout;
        public SparkLevelSceneBindings bindings;
        public Transform fixture, boardArt, referenceLayers;
        public Part[] parts;
        public Route[] routes;
        public Route jumper;
        public SparkTerminal[] witnesses;
        public SparkPowerSupply source;
        public SparkTerminal input, ground, standby, vdd, clockSense, resetSense, swdSense, protectedFeed;
        public BusPort[] ports;
        public SparkSwitch bench, regulator, clockDrive, clockDischarge, resetRelease, heartbeat, workload;
        public SparkResistor i2cPullup;
        public int jumperPart, pullupPart, uartPart, spiRoute;
        public Renderer locationMarker, startMarker, endMarker, statusLamp;
        public GameObject[] faultOverlays;

        private readonly List<SparkCircuitConnection> edges = new();
        private LevelGamePlayManager manager;
        private SignalWireBuilder wire;
        private SparkWireRegistry registry;
        private int footprint, selectedPart, rotation, selectedRoute, layer = 1;
        private int installed, routed, plated, stage;
        private bool seated, dirty = true, linked, unauthorized, powered;
        private string message = "Select the matching part, fit it to the footprint, then solder.";

        public int Installed => installed;
        public int Routed => routed;
        public int Plated => plated;
        public int Stage => stage;
        public bool Powered => powered;
        public bool JumperPresent => linked;
        public bool Inhibited => !workload.IsConducting;
        internal bool IsConstructionReady => isActiveAndEnabled && manager && manager.LayoutLoader &&
            layout && manager.LayoutLoader.ActiveLayout == layout && wire;
        private Route Selected => selectedRoute == routes.Length ? jumper : routes[selectedRoute];
        private bool Construction => installed == PartCount && routed == RouteCount && plated == ViaCount && !unauthorized;
        internal bool CanRunIsolatedConstruction => IsConstructionReady && stage is >= 0 and <= 2 &&
            !powered && bench && !bench.IsClosed && !bench.IsConducting && !unauthorized;
        internal bool IsIsolatedConstructionVerified => CanRunIsolatedConstruction && stage == 2 && Construction && HasWire(jumper);
        private bool TrialTopology => !unauthorized && installed == PartCount && (Construction ||
            stage == 4 && activeFault == 1 && !reworked && plated == ViaCount - 1 && routed == RouteCount - 1 &&
            !routes[spiRoute].barrel.IsClosed && HasWire(routes[spiRoute]));
        private bool HasWire(Route route) => manager.CircuitSystem.HasConnectionBetween(route.from, route.to);
        private static bool Matches(SparkCircuitConnection connection, Route route) =>
            connection.A == route.from && connection.B == route.to || connection.A == route.to && connection.B == route.from;

        private void Start()
        {
            manager = FindFirstObjectByType<LevelGamePlayManager>();
            var loader = FindFirstObjectByType<SparkLevelLayoutLoader>();
            if (!manager || !loader || loader.ActiveLayout != layout) { enabled = false; return; }
            boardCamera = Camera.main;
            wire = FindFirstObjectByType<SignalWireBuilder>();
            registry = FindFirstObjectByType<SparkWireRegistry>();
            manager.CircuitSystem.TopologyChanged += MarkTopology;
            if (wire)
            {
                wire.TerminalPickerOverride = PickTerminal;
                wire.TerminalWireConnected += OnWireConnected;
            }
            FitTable();
            BuildControls();
            BoardView();
        }

        private void OnDisable()
        {
            if (manager && manager.CircuitSystem) manager.CircuitSystem.TopologyChanged -= MarkTopology;
            if (wire)
            {
                wire.TerminalWireConnected -= OnWireConnected;
                if (wire.TerminalPickerOverride == PickTerminal)
                {
                    if (wire.IsDrawing) wire.CancelWire();
                    wire.TerminalPickerOverride = null;
                }
            }
            if (Application.isPlaying) SavePendingCheckpoint();
            RestoreView();
        }

        private void MarkTopology() => dirty = true;
        private void OnWireConnected(SparkTerminal a, SparkTerminal b, SignalPath path)
        {
            ReadGraph();
            if (stage == 1 && HasWire(Selected)) ConfirmCopper(Selected);
        }

        private void ConfirmCopper(Route completed)
        {
            message = Construction && linked ? "All copper is connected. Checking board continuity." :
                $"{completed.id} connected. Continue with the highlighted route.";
            SelectNextRoute();
        }

        private void ReadGraph()
        {
            dirty = false;
            int previousRoutes = routed, previousVias = plated;
            bool wasLinked = linked, wasUnauthorized = unauthorized;
            routed = plated = 0;
            foreach (var route in routes)
            {
                bool completeVia = !route.barrel || route.barrel.IsConducting;
                bool connected = HasWire(route);
                if (route.barrel && completeVia) plated++;
                if (connected && completeVia) routed++;
            }
            linked = HasWire(jumper);
            edges.Clear();
            manager.CircuitSystem.CopyConnections(edges);
            unauthorized = edges.Exists(edge => edge.Kind == SparkConnectionKind.Wire &&
                (edge.A.transform.IsChildOf(transform) || edge.B.transform.IsChildOf(transform)) &&
                !Matches(edge, jumper) && Array.Find(routes, route => Matches(edge, route)) == null);
            RefreshCopper();
            if (previousRoutes == routed && previousVias == plated && wasLinked == linked && wasUnauthorized == unauthorized) return;
            if (stage >= 2)
            {
                if (stage == 5 && powered && !linked && wasLinked && armed && Construction)
                {
                    interrupted = true;
                    safetyReset = false;
                    message = "W093 opened. U9 isolated the protected output while U1 kept running.";
                }
                if (wasLinked != linked) ClearHeartbeat();
                InvalidateDiagnostics();
                if (!TrialTopology && powered) IsolatePower();
            }
            QueueCheckpoint();
        }

        private void Update()
        {
            if (!manager) return;
            if (dirty) ReadGraph();
            if (stage == 0 && installed == PartCount && Award())
            {
                SelectRoute(0);
                message = "Plate marked vias on their entry layer, then connect the highlighted contacts.";
            }
            if (stage == 1 && Construction && linked && Array.TrueForAll(witnesses, pin => Voltage(pin) > 4.7f) && Award())
            {
                routingView = false;
                RefreshCopper();
                message = "Apply bench power, then program the DNX-8 diagnostic image.";
            }

            TickController(Mathf.Min(Time.unscaledDeltaTime, .075f));
            if (saveAt <= time) SavePendingCheckpoint();
            RefreshPanel();
        }

        public float Voltage(SparkTerminal pin)
        {
            var result = manager.ElectricalSolver.LatestSolveResult;
            return result != null && result.TryGetVoltage(pin, ground, out float value) ? value : 0f;
        }

        private bool Award()
        {
            if (stage >= 6 || !bindings.SetRuntimeComponentBinding(Proof(stage), source)) return false;
            stage++;
            QueueCheckpoint();
            manager.QueueEvaluation();
            return true;
        }

        private static void SetContact(SparkSwitch contact, bool closed)
        {
            if (contact.IsClosed != closed) contact.SetState(closed ? SparkSwitchState.Closed : SparkSwitchState.Open);
        }

        public void SelectFootprint(int index)
        {
            if (index < 0 || index >= parts.Length) return;
            UnseatPart();
            footprint = index;
        }

        public void SelectPart(int index)
        {
            if (index < 0 || index >= parts.Length) return;
            selectedPart = index;
            rotation = 0;
            UnseatPart();
        }

        public void RotatePart()
        {
            rotation = (rotation + 90) % 360;
            UnseatPart();
        }

        private void UnseatPart()
        {
            if (seated && footprint != jumperPart) parts[footprint].model.SetActive(false);
            seated = false;
        }

        public bool FitPart()
        {
            if (stage != 0 || powered || parts[footprint].contact.IsClosed)
                return Reject("Select an unfinished footprint with bench power isolated.");
            if (footprint != selectedPart) return Reject("The selected part does not match this footprint.");
            if (rotation != 0) return Reject("Align the part’s pin-one mark to 0° before fitting.");
            seated = true;
            if (footprint != jumperPart) parts[footprint].model.SetActive(true);
            message = "Part aligned. Solder to close its assembly contact.";
            return true;
        }

        public bool Solder()
        {
            if (stage != 0 || !seated || powered || parts[footprint].contact.IsClosed)
                return Reject("Fit the matching part before soldering.");
            var part = parts[footprint];
            SetContact(part.contact, true);
            part.model.SetActive(footprint != jumperPart);
            installed++;
            seated = false;
            QueueCheckpoint();
            int next = Array.FindIndex(parts, candidate => !candidate.contact.IsClosed);
            if (next >= 0) { SelectFootprint(next); SelectPart(next); }
            message = next >= 0 ? $"Seated {part.label}. The next footprint is selected." : "All assembly contacts are closed.";
            return true;
        }

        public void SelectRoute(int index)
        {
            if (index < 0 || index > routes.Length) return;
            if (wire && wire.IsDrawing) wire.CancelWire();
            selectedRoute = index;
            layer = Selected.layer;
            routingView = true;
            RefreshCopper();
            if (focused) PadView();
        }

        private void SelectNextRoute()
        {
            int count = routes.Length + 1;
            for (int step = 1; step < count; step++)
            {
                int next = (selectedRoute + step) % count;
                var candidate = next == routes.Length ? jumper : routes[next];
                if (!HasWire(candidate) || candidate.barrel && !candidate.barrel.IsConducting)
                { SelectRoute(next); return; }
            }
        }

        public void SetLayer(int number)
        {
            if (number < 1 || number > 4) return;
            if (wire && wire.IsDrawing) wire.CancelWire();
            layer = number;
            routingView = true;
            RefreshCopper();
        }

        public bool PlateVia()
        {
            var route = Selected;
            if (stage is < 1 or > 5 || powered || !route.barrel || route.barrel.IsClosed || layer != route.layer)
                return Reject("Select an open via on its entry layer with the bench isolated.");
            SetContact(route.barrel, true);
            ReadGraph();
            message = $"{route.viaId} now links L{route.layer:D2} to L{route.exitLayer:D2}.";
            return true;
        }

        private bool MayConnect(Route route) => stage >= 1 && (stage <= 5 && !powered || stage >= 5 && route == jumper) &&
            layer == route.layer && (!route.barrel || route.barrel.IsConducting) && !HasWire(route);

        internal bool TryPrepareConstructionRoute(string routeId, bool plateVia, out SparkTerminal from,
            out SparkTerminal to, out string reason)
        {
            from = to = null;
            if (!CheckConstructionContext(1, out reason)) return false;
            if (string.IsNullOrWhiteSpace(routeId))
            { reason = "An authored board route ID is required."; return false; }

            int index = -1;
            for (int i = 0; i <= routes.Length; i++)
            {
                var candidate = i == routes.Length ? jumper : routes[i];
                if (candidate == null || !string.Equals(candidate.id, routeId, StringComparison.Ordinal)) continue;
                if (index >= 0) { reason = "Multiple authored routes have this ID."; return false; }
                index = i;
            }
            if (index < 0)
            { reason = "The route ID is absent from the authored copper routes."; return false; }
            var route = index == routes.Length ? jumper : routes[index];
            if (route == jumper && (plateVia || !Construction))
            { reason = "The protected jumper follows verified part, via and copper assembly."; return false; }
            if (!route.from || !route.to || !route.from.isActiveAndEnabled || !route.to.isActiveAndEnabled ||
                !route.from.transform.IsChildOf(layout.transform) || !route.to.transform.IsChildOf(layout.transform))
            { reason = "The route endpoints do not belong to the active board."; return false; }
            if (HasWire(route))
            { reason = "The native circuit already has this route."; return false; }
            if (plateVia)
            {
                if (!route.barrel || route.barrel.IsClosed)
                { reason = "This route has no open via to plate."; return false; }
                SelectRoute(index);
                if (!PlateVia() || !route.barrel.IsConducting)
                { reason = "The board did not confirm its native via contact."; return false; }
                return true;
            }
            if (route.barrel && !route.barrel.IsConducting)
            { reason = "The authored via must conduct before preparing this cable."; return false; }
            SelectRoute(index);
            if (!MayConnect(route))
            { reason = "The board rejected the route in its current phase."; return false; }
            from = route.from;
            to = route.to;
            return true;
        }

        private bool CheckConstructionContext(int expectedStage, out string reason)
        {
            reason = null;
            if (!IsConstructionReady || stage != expectedStage || Powered || !bench || bench.IsClosed || bench.IsConducting)
            { reason = "The active board must be in the requested assembly phase with the bench isolated."; return false; }
            if (!wire || wire.IsDrawing || SignalWireBuilder.AnyWireDrawing)
            { reason = "Finish the current player wire before selecting a board action."; return false; }
            return true;
        }

        bool ISparkBoardCopperRoute.TryPreparePhysicalRoute(string routeId, out SparkTerminal from,
            out SparkTerminal to, out string reason)
        {
            if (this) return TryPrepareConstructionRoute(routeId, false, out from, out to, out reason);
            from = to = null;
            reason = "The board is no longer loaded.";
            return false;
        }

        bool ISparkBoardCopperRoute.OwnsPhysicalRoute(string routeId, SparkTerminal from, SparkTerminal to,
            SignalWireBuilder builder, bool routeMayBeConnected)
        {
            if (!this || !IsConstructionReady || (stage != 1 && !(routeMayBeConnected && stage == 2)) ||
                powered || !bench || bench.IsClosed || bench.IsConducting || wire != builder ||
                !from || !to || !from.isActiveAndEnabled || !to.isActiveAndEnabled ||
                !from.transform.IsChildOf(layout.transform) || !to.transform.IsChildOf(layout.transform))
                return false;
            var route = routeMayBeConnected
                ? (jumper != null && jumper.id == routeId ? jumper : Array.Find(routes, candidate => candidate != null && candidate.id == routeId))
                : Selected;
            return route != null && route.id == routeId && route.from == from && route.to == to &&
                (route == jumper ? Construction : route.barrel == null || route.barrel.IsConducting) &&
                (routeMayBeConnected ? HasWire(route) : layer == route.layer && MayConnect(route) && !HasWire(route));
        }

        public bool ConnectPads()
        {
            var route = Selected;
            if (!MayConnect(route)) return Reject("Use the route’s entry layer and close its via first.");
            if (!CreateWire(route)) return Reject("The circuit rejected this contact pair.");
            ReadGraph();
            if (stage == 1) ConfirmCopper(route);
            return true;
        }

        private bool CreateWire(Route route) => manager.CircuitSystem.TryCreateConnection(route.from, route.to,
            SparkConnectionKind.Wire, SparkConnectionDirection.Bidirectional, out _);

        public bool RemoveSelectedRoute() => stage is >= 1 and <= 5 && !powered && RemoveWire(Selected);

        private bool RemoveWire(Route route)
        {
            edges.Clear();
            manager.CircuitSystem.CopyConnections(edges);
            var connection = edges.Find(candidate => candidate.Kind == SparkConnectionKind.Wire && Matches(candidate, route));
            if (connection.Id == 0 || !(registry && registry.RemoveWire(connection.Id)) &&
                !manager.CircuitSystem.TryRemoveConnection(connection.Id, out _)) return false;
            ReadGraph();
            return true;
        }

        private SparkTerminal PickTerminal(Vector2 screen, SparkTerminal start)
        {
            if (!boardCamera || !routingView || !MayConnect(Selected)) return null;
            var a = Selected.from;
            var b = Selected.to;
            if (start && start != a && start != b) return null;
            float limit = Mathf.Clamp(boardCamera.pixelHeight * .024f, 14f, 34f);
            float Distance(SparkTerminal pin)
            {
                var point = boardCamera.WorldToScreenPoint(pin.transform.position);
                return pin != start && point.z > 0 ? Vector2.Distance(point, screen) : float.PositiveInfinity;
            }
            float da = Distance(a), db = Distance(b);
            return Mathf.Min(da, db) <= limit ? da <= db ? a : b : null;
        }

        private bool Reject(string text) { message = text; return false; }
    }
}
