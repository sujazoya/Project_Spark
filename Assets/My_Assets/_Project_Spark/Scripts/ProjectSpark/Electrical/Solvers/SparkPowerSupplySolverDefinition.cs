using System;
using UnityEngine;
using ProjectSpark.Gameplay;

namespace ProjectSpark.Electrical
{
    [CreateAssetMenu(
        fileName = "SparkPowerSupplySolverDefinition",
        menuName = "Project Spark/Electrical/Solver Definitions/Power Supply")]
    public sealed class SparkPowerSupplySolverDefinition :
        SparkElectricalSolverDefinition
    {
        public override Type SupportedComponentType =>
            typeof(SparkPowerSupply);

        // ---------------------------------------------------------------------
        // COMPONENT
        // ---------------------------------------------------------------------

        public override bool CanHandle(
            SparkElectricalComponent component)
        {
            return component is SparkPowerSupply;
        }

        // ---------------------------------------------------------------------
        // TERMINALS
        // ---------------------------------------------------------------------

        public override bool TryGetTerminals(
            SparkElectricalComponent component,
            SparkElectricalNetworkGraph graph,
            out SparkTerminal terminalA,
            out SparkTerminal terminalB)
        {
            terminalA = null;
            terminalB = null;

            if (!(component is SparkPowerSupply supply))
                return false;

            if (supply.PositiveTerminal == null ||
                supply.NegativeTerminal == null)
            {
                return false;
            }

            terminalA =
                supply.PositiveTerminal;

            terminalB =
                supply.NegativeTerminal;

            return true;
        }

        // ---------------------------------------------------------------------
        // TOPOLOGY
        // ---------------------------------------------------------------------

        /// <summary>
        /// Registers this power supply as a generic MNA voltage source.
        ///
        /// Registration must happen before the solver initializes
        /// its matrix because the voltage source adds an auxiliary
        /// MNA equation/current variable.
        /// </summary>
        public override void RegisterTopology(
            SparkElectricalComponent component,
            SparkElectricalSolveContext context)
        {

            
            if (!(component is SparkPowerSupply supply))
                return;

            if (context == null)
                return;

            if (!supply.ElectricalEnabled ||
                !supply.IsOutputActive)
            {
                return;
            }

            context.RegisterMappedVoltageSource(supply,
                supply.PositiveTerminal, supply.NegativeTerminal);
        }

        // ---------------------------------------------------------------------
        // SOURCE INFORMATION
        // ---------------------------------------------------------------------

        public override bool TryGetSourceVoltage(
            SparkElectricalComponent component,
            out float voltage)
        {
            voltage = 0f;

            if (!(component is SparkPowerSupply supply))
                return false;

            if (!supply.ElectricalEnabled ||
                !supply.IsOutputActive)
            {
                return false;
            }

            voltage =
                supply.OutputVoltage;

            return true;
        }

        public override bool TryGetReferenceTerminal(
            SparkElectricalComponent component,
            out SparkTerminal terminal)
        {
            terminal = null;

            if (!(component is SparkPowerSupply supply))
                return false;

            if (!supply.ElectricalEnabled ||
                !supply.IsOutputActive)
            {
                return false;
            }

            if (supply.NegativeTerminal == null)
                return false;

            terminal =
                supply.NegativeTerminal;

            return true;
        }

        // ---------------------------------------------------------------------
        // STAMP
        // ---------------------------------------------------------------------

        /// <summary>
        /// Stamps the power supply as:
        ///
        ///     V(+) - V(-) = OutputVoltage
        ///
        /// using a generic MNA voltage-source equation.
        /// </summary>
        
public override void Stamp(
    SparkElectricalComponent component,
    SparkElectricalSolveContext context)
{
    if (!(component is SparkPowerSupply supply))
        return;

    if (context == null)
        return;

    if (!supply.ElectricalEnabled ||
        !supply.IsOutputActive)
    {
        Debug.Log(
            $"[POWER SUPPLY STAMP SKIPPED] {supply.name} | " +
            $"Enabled={supply.ElectricalEnabled} | " +
            $"Active={supply.IsOutputActive} | " +
            $"State={supply.State}",
            supply);

        return;
    }

    if (context.IsExcludedUnmappedSource(supply))
        return;

    if (!context.TryGetVoltageSourceIndex(
            supply,
            out int sourceIndex))
    {
        Debug.LogWarning(
            $"[POWER SUPPLY STAMP FAILED] {supply.name} | " +
            "No registered voltage-source index.",
            supply);

        return;
    }

    if (!TryGetTerminals(
            supply,
            context.Graph,
            out SparkTerminal positiveTerminal,
            out SparkTerminal negativeTerminal))
    {
        Debug.LogWarning(
            $"[POWER SUPPLY STAMP FAILED] {supply.name} | " +
            "Positive or negative terminal is missing.",
            supply);

        return;
    }

    /*Debug.Log(
        $"[POWER SUPPLY STAMP] {supply.name} | " +
        $"ConfiguredV={supply.OutputVoltage:F6} | " +
        $"Active={supply.IsOutputActive} | " +
        $"SourceIndex={sourceIndex}",
        supply);*/

    context.AddFixedVoltageSource(
        positiveTerminal,
        negativeTerminal,
        sourceIndex,
        supply.OutputVoltage);
}


        // ---------------------------------------------------------------------
        // APPLY SOLVED STATE
        // ---------------------------------------------------------------------

        public override void ApplySolvedState(
            SparkElectricalComponent component,
            SparkElectricalSolveResult result)
        {
            if (!(component is SparkPowerSupply supply))
                return;

            if (result == null)
                return;

            if (!supply.ElectricalEnabled ||
                !supply.IsOutputActive ||
                result.Context.IsExcludedUnmappedSource(supply))
            {
                supply.SetCurrentLimited(false);
                supply.ApplyElectricalState(
                    new SparkElectricalState());

                return;
            }

            if (!TryGetTerminals(
                    supply,
                    result.Context.Graph,
                    out SparkTerminal positiveTerminal,
                    out SparkTerminal negativeTerminal))
            {
                supply.SetCurrentLimited(false);
                supply.ApplyElectricalState(
                    new SparkElectricalState());

                return;
            }

            if (!result.TryGetVoltage(
                    positiveTerminal,
                    negativeTerminal,
                    out float voltage) ||
                !result.TryGetVoltageSourceCurrent(supply, out float current) ||
                float.IsNaN(voltage) || float.IsInfinity(voltage) ||
                float.IsNaN(current) || float.IsInfinity(current))
            {
                supply.SetCurrentLimited(false);
                supply.ApplyElectricalState(new SparkElectricalState());
                return;
            }

            // Diagnostic only: the existing ideal-voltage source does NOT
            // implement constant-current regulation in its matrix stamp.
            supply.SetCurrentLimited(
                Mathf.Abs(current) > supply.CurrentLimit +
                Mathf.Max(0.000001f, supply.CurrentLimit * 0.0001f));

            float power =
                voltage * current;

            SparkConductionState conduction =
                Mathf.Abs(current) > 0.000001f
                    ? SparkConductionState.Conducting
                    : SparkConductionState.NonConducting;

            SparkElectricalState state =
                new SparkElectricalState(
                    voltage,
                    current,
                    power,
                    conduction);

            supply.ApplyElectricalState(
                state);
        }

        // ---------------------------------------------------------------------
        // CURRENT
        // ---------------------------------------------------------------------

        public override bool TryCalculateCurrent(
            SparkElectricalComponent component,
            SparkElectricalSolveResult result,
            out float current)
        {
            current = 0f;

            if (!(component is SparkPowerSupply))
                return false;

            if (result == null)
                return false;

            if (!result.TryGetVoltageSourceCurrent(
                    component,
                    out current))
            {
                return false;
            }

            return true;
        }

        // ---------------------------------------------------------------------
        // CONTINUOUS SOLVE
        // ---------------------------------------------------------------------

        public override bool RequiresContinuousSolve(
            SparkElectricalComponent component)
        {
            if (!(component is SparkPowerSupply supply))
                return false;

            return supply.ElectricalEnabled &&
                   supply.IsOutputActive;
        }
    }
}