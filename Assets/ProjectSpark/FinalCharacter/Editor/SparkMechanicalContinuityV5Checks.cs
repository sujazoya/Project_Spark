// Optional Unity Editor-only solver comparison. Copy to FinalCharacter/Editor on request.
// Does not open, change or save a scene. No native action or approval is issued.
using System;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using ProjectSpark.FinalCharacter;

namespace ProjectSpark.FinalCharacter.Editor
{
    public static class SparkMechanicalContinuityV5Checks
    {
        private struct Metrics
        {
            public int frames, blocked, topologyChanges, continued, spikeFrames;
            public float maxTurn, maxLengthError, maxEndpointError, maxBend;
        }

        [InitializeOnLoadMethod]
        private static void WatchRequestedProbe() => EditorApplication.update += RunRequestedProbe;

        private static void RunRequestedProbe()
        {
            const string request = "Logs/SparkWorkbench/mechanical-v5-solver-probe.request";
            if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(request)) return;
            File.Delete(request);
            Run();
        }

        [MenuItem("Project Spark/Final Character/Verification/V5 Solver Continuity A-B")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run the isolated geometry probe in Edit Mode.");
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Reports/Spark_Auto_QA/Ultimate_Certification/MechanicalContinuityV5",
                "V5_Solver_Probe_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")));
            Directory.CreateDirectory(folder);
            Metrics baseline, upgraded;
            using (var csv = new StreamWriter(Path.Combine(folder, "solver_frames.csv")))
            {
                csv.WriteLine("Variant,Frame,TargetDistance,RequestedLinks,DisplayedLinks,Blocked,EndpointError,LengthError,Bend,MaxContinuingSwing,ContinuingLinks,Candidate,HistorySwing");
                baseline = Probe(false, csv);
                upgraded = Probe(true, csv);
            }
            string summary = "V5 isolated solver A/B: synthetic trajectory only; world collision mask disabled.\n" +
                "Both variants use the same targets, pitch, turn limit and requested count policy.\n" +
                Describe("Baseline", baseline) + "\n" + Describe("V5", upgraded) + "\n" +
                "Do not treat fewer rotation spikes alone as a pass. Compare blocked frames, endpoint error, bend and length error.\n" +
                "Live collisions, actual hand contact, native operation success and visual quality require separate Play Mode evidence.";
            File.WriteAllText(Path.Combine(folder, "Summary.txt"), summary);
            Debug.Log(summary + "\n" + folder);
        }

        private static string Describe(string label, Metrics m) => FormattableString.Invariant(
            $"{label}: frames={m.frames}; blocked={m.blocked}; topology changes={m.topologyChanges}; continuing samples={m.continued}; >45 degree frames={m.spikeFrames}; peak swing={m.maxTurn:F3} deg; peak endpoint error={m.maxEndpointError:F6} m; peak length error={m.maxLengthError:F6} m; peak bend={m.maxBend:F3} deg");

        private static Metrics Probe(bool enabled, StreamWriter csv)
        {
            const float pitch = .16f, maxBend = 85f, dt = 1f / 60f;
            var workspace = new SparkFinalChainSolver.Workspace(64);
            var prior = new Vector3[64];
            int priorCount = 0, active = 0;
            Metrics metrics = default;
            for (int frame = 0; frame < 360; frame++)
            {
                float phase = frame / 359f;
                float extension = Mathf.Sin(phase * Mathf.PI);
                // Common deterministic 0.28 to 2.85 m reach; shoulder fixed, direction varies smoothly.
                float distance = Mathf.Lerp(.28f, 2.85f, extension * extension);
                Vector3 direction = new Vector3(Mathf.Cos(.30f * Mathf.Sin(phase * Mathf.PI * 2f)),
                    -.18f + .10f * extension, .30f * Mathf.Sin(phase * Mathf.PI * 2f)).normalized;
                Vector3 start = Vector3.zero, end = direction * distance;
                int needed = Mathf.Clamp(Mathf.CeilToInt(distance / pitch + .12f), 2, 64);
                int requested = active < 2 ? needed : active;
                if (needed > requested) requested = needed;
                else if (needed < requested && distance < (requested - 1) * pitch * .90f)
                    requested = Mathf.Max(needed, requested - 1);
                SparkFinalChainSolver.Result Solve(int count) => workspace.Solve(start, end, Vector3.down, Vector3.up,
                    pitch, count, maxBend, 16, (LayerMask)0, .20f, null, null,
                    Vector3.right, false, Vector3.zero, enabled, 480f * dt);
                var result = Solve(requested);
                if (result.blocked)
                {
                    if (requested > 2 && distance < (requested - 1) * pitch * .995f) result = Solve(requested - 1);
                    if (result.blocked && requested < 64) result = Solve(requested + 1);
                    for (int extra = 2; result.blocked && distance < pitch * 3f && extra <= 3 && requested + extra <= 64; extra++)
                        result = Solve(requested + extra);
                }
                active = workspace.Count;
                float maxSwing = 0f, lengthError = 0f;
                int continued = Mathf.Min(priorCount, active);
                for (int i = 0; i < active; i++)
                {
                    int segment = active - 1 - i;
                    Vector3 v = workspace.Best[segment + 1] - workspace.Best[segment];
                    lengthError = Mathf.Max(lengthError, Mathf.Abs(v.magnitude - pitch));
                    if (i < continued) maxSwing = Mathf.Max(maxSwing, Vector3.Angle(prior[i], v));
                    prior[i] = v;
                }
                float endpoint = Vector3.Distance(workspace.Best[active], end);
                metrics.frames++; if (result.blocked) metrics.blocked++;
                if (priorCount > 0 && active != priorCount) metrics.topologyChanges++;
                metrics.continued += continued; if (maxSwing > 45f) metrics.spikeFrames++;
                metrics.maxTurn = Mathf.Max(metrics.maxTurn, maxSwing);
                metrics.maxLengthError = Mathf.Max(metrics.maxLengthError, lengthError);
                metrics.maxEndpointError = Mathf.Max(metrics.maxEndpointError, endpoint);
                metrics.maxBend = Mathf.Max(metrics.maxBend, result.bend);
                csv.WriteLine(FormattableString.Invariant($"{(enabled ? "V5" : "Baseline")},{frame},{distance:F6},{requested},{active},{result.blocked},{endpoint:F6},{lengthError:F6},{result.bend:F3},{maxSwing:F3},{continued},{result.selectedCandidate},{result.historySwingDegrees:F3}"));
                priorCount = active;
            }
            return metrics;
        }
    }
}
