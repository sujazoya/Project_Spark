"""Refresh V3.1 evidence from closed, fingerprinted Sentinel sessions."""
import csv
import hashlib
import json
import re
import shutil
import statistics
from difflib import unified_diff
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

from SparkCertificationCompare import compare, read_capture


PROJECT = Path(__file__).resolve().parent.parent
REPORTS = PROJECT / "Reports/Spark_Master_Certification"
OUTPUT = REPORTS / "Continuation_V3_1"
BACKUP = PROJECT / "SparkLocalBackups/SentinelCertification-V3_1-20261212"
METRICS = (
    ("Level21_NativeSelectionProbe", "GC Allocated In Frame", "P95"),
    ("Level120_Idle", "Main Thread", "P95"),
    ("Level120_Idle", "FrameDeltaMs", "P95"),
    ("Level120_NativeSelectionProbe", "FrameDeltaMs", "P50"),
)


def records(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(stream))


def save_table(path, columns, rows):
    with path.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(columns)
        writer.writerows(rows)


def benchmarks():
    benchmark_root = OUTPUT / "Benchmarks"
    runs = {}
    for marker in sorted(benchmark_root.glob("*/Completed.json")):
        run = marker.parent
        runs[run.name] = read_capture(run)
    if not runs:
        return {}
    controls = [capture for name, capture in runs.items() if name.endswith("-clean")]
    candidates = [capture for name, capture in runs.items() if name.endswith("-candidate")]
    reference = next(iter(runs.values()))
    for capture in runs.values():
        list(compare(reference, capture, "validation", True))
    captured = []
    for workload, metric, percentile in METRICS:
        def samples(group):
            return [float(run[2][workload, metric][percentile]) for run in group]

        control_values, candidate_values = samples(controls), samples(candidates)
        control = statistics.median(control_values) if control_values else None
        candidate = statistics.median(candidate_values) if candidate_values else None
        for name, run in runs.items():
            value = samples([run])[0]
            captured.append((workload, metric, percentile, name, value,
                             control, candidate, (value / control - 1) * 100 if control else None,
                             (value / candidate - 1) * 100 if candidate else None,
                             len(controls), len(candidates)))
    save_table(OUTPUT / "Repeated_Threshold_Comparisons.csv",
               ("Workload", "Metric", "Statistic", "Run", "Value", "Median of clean runs",
                "Median of candidate runs", "Percent vs clean median", "Percent vs candidate median",
                "Clean repeats", "Candidate repeats"), captured)
    return runs


def verification():
    results = {}
    for receipt in sorted((OUTPUT / "Verification").glob("*/Latest.json")):
        item = json.loads(receipt.read_text(encoding="utf-8-sig"))
        job = item["Job"]
        root = receipt.parent / item["Evidence"]
        session = json.loads((root / "SparkSentinelSession.json").read_text(encoding="utf-8-sig"))
        preflight_blocked = (session["phase"] == "BLOCKED" and not session.get("startedUtc")
                             and not session.get("originalBefore"))
        if not preflight_blocked and (not session["originalDataUnchanged"]
                or session["originalBefore"] != session["originalAfter"]
                or session["mainMenuBefore"] != session["mainMenuAfter"]):
            raise ValueError(f"Unverified save or scene integrity: {job}")
        results[job] = item, root
    return results


def ledgers(results):
    direct, closed = {}, set()
    for job, (item, root) in results.items():
        trace = root / "Checker/Native/V31_Replay.txt"
        if not trace.exists():
            continue
        for match in re.finditer(r"(?m)^PASS (?:DEVICE FIXTURE \| )?([\w.]+)(?: \+ device.approve)? \| (.+)$",
                                 trace.read_text(encoding="utf-8-sig")):
            command, evidence = match.groups()
            direct.setdefault(command, []).append(f"{job} [{item['Result']}]: {evidence}")
            if item["Result"] == "PASS":
                closed.add(command)
    v2 = records(REPORTS / "V2SmartBatchEvidence.csv")
    save_table(OUTPUT / "Command_Verification_516.csv",
               ("Command ID", "Category", "Current V2 Smart assertions", "V3.1 scoped assertions", "State"), (
                   (r["Command ID"], r["Category"], cached := r["Current replay batch assertions"],
                    fresh := " | ".join(direct.get(r["Command ID"], ())),
                    "V3.1_SCOPED_PASS" if r["Command ID"] in closed else "RETAINED_V2_SCOPED" if cached
                    else "INCOMPLETE_FIXTURE" if fresh else "UNRESOLVED")
                   for r in v2
               ))
    original = records(REPORTS / "V2CampaignEvidence.csv")
    authorized = {}
    if "campaign-authorized" in results:
        path = results["campaign-authorized"][1] / "Checker/Native/CampaignAuthorization.csv"
        if path.is_file():
            authorized = {p["Level"]: p for p in records(path)}
    fixture = {}
    for job, (item, root) in results.items():
        path = root / "Checker/Native/V31_Replay.txt"
        if item["Result"] != "PASS" or not path.is_file():
            continue
        for number, score in re.findall(r"PASS Level (\d+) native workstation: .* official (\d+/\d+)",
                                       path.read_text(encoding="utf-8-sig")):
            fixture[number] = score + " via " + job + " (isolated review)"
    save_table(OUTPUT / "Campaign_Objective_Replay_130.csv",
               ("Level", "Level ID", "V2 transition", "V2 current evaluator", "V2 full replay",
                "Saved plan authorization", "V3.1 authorized replay", "V3.1 isolated recipe evidence"), (
                    (r["CatalogLevel"], r["LevelId"], r["LayoutTransition"], r["CurrentEvaluator"],
                     r["FullObjectiveReplay"], review.get("Authorization", "PROTECTED" if r["CatalogLevel"] == "20" else "PENDING"),
                     review.get("OfficialReplay", "NOT_RUN"), fixture.get(r["CatalogLevel"], ""))
                    for r in original if (review := authorized.get(r["CatalogLevel"], {})) is not None
               ))
    return len(v2), len(original), closed


def source_archive():
    files = (BACKUP / "Targets.txt").read_text(encoding="utf-8-sig").splitlines()
    files.extend(("Tools/Invoke-SparkCertificationBenchmarks.ps1",
                  "Tools/Invoke-SparkCertificationContinuation.ps1", "Tools/SparkCertificationV31Evidence.py"))
    manifest, patches = [], []
    for name in dict.fromkeys(files):
        original = BACKUP / "V2" / Path(name).name
        if not original.is_file():
            original = BACKUP / "Before" / Path(name).name
        path = PROJECT / name
        if not path.is_file() or original.is_file() and original.read_bytes() == path.read_bytes():
            continue
        after = OUTPUT / "Source/After" / name
        after.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(path, after)
        before = None
        if original.is_file():
            before = OUTPUT / "Source/Before" / name
            before.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(original, before)
        manifest.append({"path": name, "before": digest(before) if before else None,
                         "after": digest(after), "meta": digest(Path(str(path) + ".meta"))
                         if Path(str(path) + ".meta").is_file() else None})
        patches.extend(unified_diff(before.read_text(encoding="utf-8-sig").splitlines(keepends=True) if before else [],
                                    after.read_text(encoding="utf-8-sig").splitlines(keepends=True),
                                    fromfile="a/" + name if before else "/dev/null", tofile="b/" + name))
    (OUTPUT / "SHA256_Change_Manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    (OUTPUT / "Source/Changes.diff").write_text("".join(patches), encoding="utf-8")


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    runs, jobs = benchmarks(), verification()
    n_commands, n_levels, direct = ledgers(jobs)
    source_archive()
    before = (REPORTS / "Sentinel-ad5fcaaa036241f3a709d78e9f4c515c/hotspots/Checker/GameView_Level120_Idle.png")
    if before.is_file():
        shutil.copyfile(before, OUTPUT / "Level120_Desktop_Before_V2.png")
    save_table(OUTPUT / "Save_Isolation.csv",
               ("Session", "Original data matches", "Saved MainMenu matches", "PlayerPrefs isolated", "Files isolated"), (
                   (name, session.get("originalDataUnchanged"),
                    bool(session.get("mainMenuBefore")) and session.get("mainMenuBefore") == session.get("mainMenuAfter"),
                    session.get("playerPrefsIsolated"), session.get("persistentPathIsolated"))
                   for name, session in (
                       [(key, capture[3]) for key, capture in runs.items()] +
                       [(key, json.loads((value[1] / "SparkSentinelSession.json").read_text(encoding="utf-8-sig")))
                        for key, value in jobs.items()]
                   )
               ))
    archive = REPORTS / "Certification_Continuation_V3_1.zip"
    pending = archive.with_suffix(".next")
    with ZipFile(pending, "w", ZIP_DEFLATED) as destination:
        for path in sorted(OUTPUT.rglob("*")):
            if path.is_file() and path.suffix.lower() in {".csv", ".txt", ".json", ".png", ".md", ".cs", ".py", ".ps1", ".diff"}:
                destination.write(path, path.relative_to(OUTPUT))
    with ZipFile(pending) as result:
        if result.testzip() is not None:
            raise ValueError("Certification evidence archive failed verification")
        print(f"{len(runs)} benchmark runs, {len(jobs)} verification jobs, {n_commands} commands, "
              f"{n_levels} levels, {len(direct)} command IDs with new assertions, {len(result.namelist())} archived files")
    pending.replace(archive)


if __name__ == "__main__":
    main()
