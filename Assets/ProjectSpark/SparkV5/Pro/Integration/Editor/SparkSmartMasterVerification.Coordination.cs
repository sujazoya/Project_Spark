#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Mode = ProjectSpark.SparkV5.Pro.SparkEngineeringControlHub.OperatingMode;

namespace ProjectSpark.SparkV5.Pro.Editor
{
    internal static partial class SparkSmartMasterVerification
    {
        private const string CoordinationFixture = "Editor/SparkSmartMasterVerification.Coordination.cs";
        private const string AbsoluteSource = "SparkSuperAbilityDirector.Absolute.cs";
        private const string OverlordSource = "SparkSuperAbilityDirector.Overlord.cs";

        private static IEnumerable<Batch> CoordinationBatches()
        {
            yield return new Batch("absolute-scheduler", "ABSOLUTE typed goal scheduler", Mode.Assisted, "isolated",
                "absolute_manual absolute_assisted absolute_add absolute_plan absolute_remove absolute_next absolute_pause absolute_resume absolute_forget absolute_clear absolute_cancel",
                VerifyAbsoluteScheduler, CoordinationFixture, AbsoluteSource, "SparkSuperAbilityDirector.Prime.cs");
            yield return new Batch("absolute-auto", "ABSOLUTE priority execution", Mode.Auto, "isolated",
                "absolute_automatic absolute_run", VerifyAbsoluteAuto, CoordinationFixture, AbsoluteSource, "SparkSuperAbilityDirector.Prime.cs");
            yield return new Batch("overlord-survey", "OVERLORD manual visual survey", Mode.Manual, "visual",
                "overlord_plan overlord_add overlord_status overlord_remove overlord_run overlord_recall overlord_report overlord_clear",
                VerifyOverlord, CoordinationFixture, OverlordSource);
            yield return new Batch("overlord-auto", "OVERLORD automatic survey and recall", Mode.Auto, "visual",
                "overlord_auto", VerifyOverlordAuto, CoordinationFixture, OverlordSource);
        }

        private sealed class AbsoluteFixture
        {
            private readonly Session session;
            internal AbsoluteFixture(Session session) => this.session = session;
            private SparkSuperAbilityDirector Director => session.Director;
            internal IList Queue => Field<IList>(Director, "absoluteJobs");
            internal Queue<string> History => Field<Queue<string>>(Director, "absoluteHistory");
            internal string Profile => Field<object>(Director, "absoluteProfile").ToString();
            internal bool Busy => Field<Coroutine>(Director, "absoluteRoutine") != null;
            internal bool Paused => Field<bool>(Director, "absolutePaused");
            internal bool ChildPaused => Field<bool>(Director, "primePaused");
            internal int Done => Field<int>(Director, "absoluteDone");
            internal int Child => Field<int>(Director, "absoluteChild");
            internal int ChildStep => Field<int>(Director, "primeIndex");

            internal Task<bool> Complete(int count) => Until(() => !Busy && Done == count, 25);
            internal string Add(string parameters) => session.Send("omega.absolute_add", " " + parameters);
            internal void Clean()
            {
                session.Send("omega.absolute_cancel");
                session.Send("omega.absolute_assisted");
                session.Send("omega.absolute_forget");
            }
        }

        private static async Task VerifyAbsoluteScheduler(Session session)
        {
            var absolute = new AbsoluteFixture(session);
            var director = session.Director;
            director.KeepPrimeExperienceInSession = true;
            try
            {
                session.Probe("omega.absolute_manual", "manual scheduler selected on an idle queue", _ =>
                    (absolute.Profile == "Manual" && !absolute.Busy, director.AbsoluteRibbon));
                session.Probe("omega.absolute_assisted", "scheduler changes to assisted without dispatching a native action", _ =>
                    (absolute.Profile == "Assisted" && !absolute.Busy, director.AbsoluteRibbon));
                session.Probe("omega.absolute_add", "a typed four-stage demonstration is enqueued with its exact priority", reply =>
                    (absolute.Queue.Count == 1 && Field<int>(absolute.Queue[0], "Priority") == 1 &&
                        Field<IList>(Field<object>(absolute.Queue[0], "Plan"), "Steps").Count == 4, reply), " 1 demonstrate");
                absolute.Add("3 design lowpass 1000");
                session.Probe("omega.absolute_plan", "preview orders higher priority first and performs no dispatch", reply =>
                    (absolute.Queue.Count == 2 && !absolute.Busy && Has(reply, "P3 | design lowpass 1000") && Has(reply, "P1 | demonstrate") &&
                        reply.IndexOf("P3 |", StringComparison.Ordinal) < reply.IndexOf("P1 |", StringComparison.Ordinal), reply));
                session.Probe("omega.absolute_remove", "removes only the most recently queued goal", reply =>
                    (absolute.Queue.Count == 1 && Field<string>(absolute.Queue[0], "Goal") == "demonstrate", reply));
                session.Probe("omega.absolute_next", "scheduler starts one bounded typed goal", reply =>
                    (absolute.Busy && Field<int>(director, "absoluteTotal") == 1, reply));
                if (!await Until(() => absolute.Child >= 0 && absolute.Busy, 4))
                    throw new InvalidOperationException("The assisted scheduler did not acquire its PRIME child.");
                int child = absolute.Child;
                int step = absolute.ChildStep;
                session.Probe("omega.absolute_pause", "scheduler and owned PRIME child both pause", _ =>
                    (absolute.Paused && absolute.ChildPaused && absolute.Child == child, director.AbsoluteRibbon));
                await Task.Delay(600);
                if (absolute.ChildStep != step) throw new InvalidOperationException("Paused child advanced a typed operation.");
                session.Probe("omega.absolute_resume", "same PRIME child and scheduler resume together", _ =>
                    (!absolute.Paused && !absolute.ChildPaused && absolute.Child == child, director.AbsoluteRibbon));
                if (!await absolute.Complete(1) || !absolute.History.Any(item => Has(item, "Completed P1 demonstrate")))
                    throw new InvalidOperationException("Resumed scheduler failed to complete and record the authored simulation steps.");
                session.Probe("omega.absolute_forget", "forgets recorded scheduler history after the completed demonstration", _ =>
                    (absolute.History.Count == 0 && absolute.Done == 1, director.AbsoluteRibbon));
                absolute.Add("2 demonstrate");
                session.Probe("omega.absolute_clear", "queued goal removed without starting it", _ =>
                    (absolute.Queue.Count == 0 && !absolute.Busy, director.AbsoluteRibbon));
                absolute.Add("1 demonstrate");
                session.Send("omega.absolute_next");
                if (!await Until(() => absolute.Child >= 0 && absolute.Busy, 4))
                    throw new InvalidOperationException("No active child to verify cancellation.");
                session.Probe("omega.absolute_cancel", "cancellation releases scheduler and its owned PRIME child", _ =>
                    (!absolute.Busy && absolute.Queue.Count == 0 && absolute.Child < 0 &&
                        Field<string>(director, "primeOutcome") == "cancelled", director.AbsoluteRibbon));
            }
            finally
            {
                absolute.Clean();
                director.KeepPrimeExperienceInSession = false;
            }
        }

        private static async Task VerifyAbsoluteAuto(Session session)
        {
            var absolute = new AbsoluteFixture(session);
            var director = session.Director;
            director.KeepPrimeExperienceInSession = true;
            try
            {
                session.Probe("omega.absolute_automatic", "automatic scheduling selected before dispatch", _ =>
                    (absolute.Profile == "Automatic" && !absolute.Busy, director.AbsoluteRibbon));
                absolute.Add("1 demonstrate");
                absolute.Add("3 design lowpass 1000");
                session.Probe("omega.absolute_run", "scheduler owns both typed goals in a single automatic run", _ =>
                    (absolute.Busy && Field<int>(director, "absoluteTotal") == 2, director.AbsoluteRibbon));
                if (!await absolute.Complete(2) || absolute.Queue.Count != 0 ||
                    absolute.History.Where(item => item.StartsWith("Completed P", StringComparison.Ordinal))
                        .Select(item => item.Substring(0, 12)).SequenceEqual(new[] { "Completed P3", "Completed P1" }) == false)
                    throw new InvalidOperationException("Automatic scheduler did not finish both isolated goals in their priority order.");
                session.Log("PASS Automatic scheduler independently verified both typed goals in priority order P3 then P1.");
            }
            finally
            {
                absolute.Clean();
                director.KeepPrimeExperienceInSession = false;
            }
        }

        private sealed class OverlordFixture
        {
            private readonly Session session;
            internal OverlordFixture(Session session) => this.session = session;
            private SparkSuperAbilityDirector Director => session.Director;
            internal List<Transform> Targets => Field<List<Transform>>(Director, "overlordRoster");
            internal List<string> Evidence => Field<List<string>>(Director, "overlordEvidence");
            internal GameObject Fleet => Field<GameObject>(Director, "visual");
            internal bool Busy => Field<bool>(Director, "OverlordActive");
            internal string Stage => Field<string>(Director, "stage");
            internal string Result => Field<string>(Director, "overlordLast");

            internal Task<bool> WaitForFleet() => Until(() => Busy && Fleet && Fleet.name == "Spark OVERLORD visual fleet", 5);
            internal Task<bool> WaitForDock() => Until(() => !Busy && !Fleet, 35);
            internal async Task Clean()
            {
                if (Busy)
                {
                    session.Send("omega.overlord_recall");
                    await WaitForDock();
                }
                session.Send("omega.overlord_clear");
            }
        }

        private static async Task VerifyOverlord(Session session)
        {
            var survey = new OverlordFixture(session);
            var target = session.Executive.ActiveSelectionController.SelectedObject.transform;
            var pose = target.position;
            try
            {
                session.Probe("omega.overlord_plan", "eligibility preview remains read-only and leaves the fleet inactive", reply =>
                    (!survey.Busy && !survey.Fleet && survey.Targets.Count == 0 && Has(reply, "Drone 1"), reply));
                session.Probe("omega.overlord_add", "selected authored transform enters the prospective roster", reply =>
                    (survey.Targets.Count == 1 && survey.Targets[0] == target && !survey.Busy, reply));
                session.Probe("omega.overlord_status", "status matches the current assigned native transform", reply =>
                    (Has(reply, "Assigned 1/") && Has(reply, target.name) && !survey.Busy, reply));
                session.Probe("omega.overlord_remove", "selected transform released before deployment", reply =>
                    (survey.Targets.Count == 0 && !survey.Busy, reply));
                session.Send("omega.overlord_add");
                session.Probe("omega.overlord_run", "manual run owns the selected target's visual survey", reply =>
                    (survey.Busy && survey.Targets.Count == 1 && survey.Targets[0] == target, reply));
                if (!await survey.WaitForFleet()) throw new InvalidOperationException("Assigned visual survey never created its fleet.");
                session.Probe("omega.overlord_recall", "active survey records a recall request", reply =>
                    (Field<bool>(session.Director, "overlordRecall") && survey.Busy, reply));
                if (!await survey.WaitForDock() || !Has(survey.Result, "visual recall 1/1"))
                    throw new InvalidOperationException("Requested visual recall did not reach the dock: " + survey.Result);
                session.Send("omega.overlord_run");
                if (!await survey.WaitForDock() || survey.Stage != "COMPLETED" || survey.Evidence.Count != 1)
                    throw new InvalidOperationException("Manual visual survey did not collect evidence and dock: " + survey.Result);
                session.Probe("omega.overlord_report", "exact captured observation references selected geometry and its verified visual arrival", reply =>
                    (Has(survey.Evidence[0], target.name) && Has(survey.Evidence[0], "visual arrival confirmed") &&
                        Has(reply, survey.Evidence[0]) && target.position == pose, reply));
                session.Probe("omega.overlord_clear", "session roster and captured observations both cleared", reply =>
                    (survey.Targets.Count == 0 && survey.Evidence.Count == 0 && !survey.Busy && !survey.Fleet, reply));
            }
            finally { await survey.Clean(); }
        }

        private static async Task VerifyOverlordAuto(Session session)
        {
            var survey = new OverlordFixture(session);
            try
            {
                session.Probe("omega.overlord_auto", "automatic selector assigns multiple distinct eligible visual targets", reply =>
                    (survey.Busy && survey.Targets.Count >= 2 && survey.Targets.Distinct().Count() == survey.Targets.Count, reply));
                var poses = survey.Targets.ToDictionary(target => target, target => target.position);
                if (!await survey.WaitForFleet() || !await survey.WaitForDock() || survey.Stage != "COMPLETED" ||
                    poses.Count != survey.Evidence.Count || !poses.All(target => target.Key.position == target.Value))
                    throw new InvalidOperationException("Automatic visual survey or recall did not finish safely: " + survey.Result);
                session.Log("PASS Automatic survey observed and recalled all assignments: " + survey.Result);
            }
            finally { await survey.Clean(); }
        }
    }
}
#endif
