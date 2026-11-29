using System;
using System.Collections.Generic;
using ProjectSpark.Gameplay;

namespace ProjectSpark.SparkV5.Pro
{
    internal interface ISparkPanelBoardProcedure : ISparkBoardCopperRoute
    {
        SparkLevelLayout Layout { get; }
        bool CanStart { get; }
        bool CanContinue { get; }
        bool Isolated { get; }
        int IsolatedObjectiveCount { get; }
        int FinalObjectiveCount { get; }
        string Readback { get; }
        void Isolate();
        IEnumerable<SparkPanelBoardAction> Assembly();
        IEnumerable<SparkPanelBoardAction> Commission(LevelGamePlayManager manager);
    }

    internal sealed class SparkPanelBoardAction
    {
        private SparkPanelBoardAction(string label, Func<bool> perform, Func<bool> verified, bool reconcile,
            string route = null)
        {
            Label = label;
            Perform = perform;
            Verified = verified;
            Reconcile = reconcile;
            Route = route;
        }

        internal string Label { get; }
        internal Func<bool> Perform { get; }
        internal Func<bool> Verified { get; }
        internal bool Reconcile { get; }
        internal string Route { get; }

        internal static SparkPanelBoardAction Panel(string label, Func<bool> perform, Func<bool> verified,
            bool reconcile = false) => new(label, perform, verified, reconcile);

        internal static SparkPanelBoardAction Await(string label, Func<bool> verified) =>
            new(label, null, verified, true);

        internal static SparkPanelBoardAction Copper(string route, Func<bool> registered) =>
            new("Route " + route + " with the original hand", null, registered, true, route);
    }
}
