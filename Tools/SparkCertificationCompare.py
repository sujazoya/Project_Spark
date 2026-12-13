"""Compare closed R6.1.4 capture sessions without treating historical timings as causal."""
import argparse
import csv
import json
from pathlib import Path


WORKLOADS = {
    "MainMenu_Idle",
    "Level21_Idle",
    "Level21_NativeSelectionProbe",
    "Level120_Idle",
    "Level120_NativeSelectionProbe",
}
CONTEXT = (
    "Unity", "GraphicsAPI", "Screen", "Quality", "Scene", "Campaign",
    "ApprovedMap", "InitialNativeIndex", "InitialLevelId", "WarmupSeconds",
    "CaptureSeconds", "FrameClock", "ProbePolicy",
)


def values(path):
    return dict(line.split("=", 1) for line in path.read_text().splitlines() if "=" in line)


def csv_rows(path):
    with path.open(encoding="utf-8-sig", newline="") as source:
        return list(csv.DictReader(source))


def read_capture(root):
    capture = root / "Checker" if (root / "Checker").is_dir() else root
    if (capture / "Performance").is_dir():
        capture /= "Performance"
    completion = values(capture / "Completion.txt")
    if any(completion.get(key) != expected for key, expected in {
        "Reason": "SUITE_FINISHED", "CompletedCaptures": "5", "RequestedCaptures": "5",
        "CleanupOK": "True", "EnvironmentLocked": "True", "RuntimeErrorMentions": "0",
        "FrameHookRemoved": "True",
    }.items()):
        raise ValueError(f"Incomplete or contaminated R6.1.4 capture: {capture}")
    workloads = csv_rows(capture / "Workloads.csv")
    if {row["Workload"] for row in workloads} != WORKLOADS or len(workloads) != 5:
        raise ValueError(f"Unexpected workload list: {capture}")
    if any(row["Status"] != "CAPTURE_COMPLETE" or int(row["Samples"]) < 30 for row in workloads):
        raise ValueError(f"Workload capture did not meet requirements: {capture}")
    if any(int(row["ProbeHits"]) < 1 for row in workloads if row["Workload"].endswith("Probe")):
        raise ValueError(f"Missing native selection hits: {capture}")
    stats = {(row["Workload"], row["Metric"]): row for row in csv_rows(capture / "Statistics.csv")
             if int(row["SampleCount"]) >= 30}
    context = values(capture / "Session.txt")
    journal = root / "SparkSentinelSession.json"
    proof = json.loads(journal.read_text(encoding="utf-8-sig")) if journal.exists() else {}
    return context, workloads, stats, proof


def compare(reference, current, comparison, matched):
    before, before_workloads, before_stats, before_proof = reference
    after, after_workloads, after_stats, after_proof = current
    mismatch = [key for key in CONTEXT if not before.get(key) or before.get(key) != after.get(key)]
    targets = lambda rows: sorted((r["Workload"], r["NativeIndex"], r["LevelId"],
                                   r["VerifiedProbeTargets"]) for r in rows)
    if targets(before_workloads) != targets(after_workloads):
        mismatch.append("native identities or probe target counts")
    if matched:
        for proof in (before_proof, after_proof):
            if (proof.get("phase") != "FINISHED" or not proof.get("originalDataUnchanged")
                    or not proof.get("playerPrefsIsolated") or not proof.get("persistentPathIsolated")
                    or not proof.get("mainMenuBefore")
                    or proof["mainMenuBefore"] != proof.get("mainMenuAfter")):
                mismatch.append("save and scene integrity")
        if before_proof.get("mainMenuBefore") != after_proof.get("mainMenuBefore"):
            mismatch.append("saved MainMenu content")
        if mismatch:
            raise ValueError("Before/after comparison rejected: " + ", ".join(dict.fromkeys(mismatch)))
    evidence = "MATCHED_EDITOR_RUNS" if matched else "HISTORICAL_CONTEXT"
    for workload, metric in sorted(before_stats.keys() & after_stats.keys()):
        for stat in ("P50", "P95"):
            a = float(before_stats[workload, metric][stat])
            b = float(after_stats[workload, metric][stat])
            if a > 0:
                yield (comparison, evidence, workload, metric, stat, a, b, (b / a - 1) * 100,
                       " | ".join(dict.fromkeys(mismatch)))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--clean", type=Path, required=True)
    parser.add_argument("--candidate", type=Path)
    parser.add_argument("--historic-r614", type=Path, required=True)
    parser.add_argument("--historic-r653", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    clean = read_capture(args.clean)
    rows = list(compare(read_capture(args.historic_r614), clean, "Original R6.1.4 to clean", False))
    rows.extend(compare(read_capture(args.historic_r653), clean, "Previous R6.5.3 to clean", False))
    if args.candidate:
        rows.extend(compare(clean, read_capture(args.candidate), "Clean to optimization candidate", True))
    with args.output.open("w", encoding="utf-8", newline="") as output:
        writer = csv.writer(output)
        writer.writerow(("Comparison", "EvidenceScope", "Workload", "Metric", "Statistic",
                         "Before", "After", "PercentChange", "ContextDifferences"))
        writer.writerows(rows)
    print(f"Wrote {len(rows)} comparisons to {args.output}")


if __name__ == "__main__":
    main()
