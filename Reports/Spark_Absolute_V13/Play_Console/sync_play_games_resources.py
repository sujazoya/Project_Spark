"""Validate the Console export against the authored catalogs before copying resource IDs."""
import argparse
import csv
import io
import json
import re
from pathlib import Path
from xml.etree import ElementTree as ET
from zipfile import ZipFile


ROOT = Path(__file__).resolve().parent
OUT = ROOT / "Finalization"
PROJECT = ROOT.parents[2]
HANDLER = PROJECT.parent / "Master_Project_Handler/Spark_ABSOLUTE_V13"
APP_ID = "477003972291"
PACKAGE = "com.sarabix.spark"
ID = re.compile(r"Cgk[A-Za-z0-9_-]{9,90}\Z")
MILESTONES = (1, 5, 10, 25, 50, 75, 100, 130)
LEVELS = {f"level_{level:03}" for level in range(1, 131)}
ELIGIBLE = LEVELS | {f"milestone_{level:03}" for level in MILESTONES}


def read(path):
    with path.open(encoding="utf-8-sig", newline="") as f:
        return list(csv.DictReader(f))


def index(rows):
    keyed = {row["InternalId"]: row for row in rows}
    if len(keyed) != len(rows):
        raise ValueError("Duplicate internal IDs")
    return keyed


def write(path, rows):
    with path.open("w", encoding="utf-8", newline="") as f:
        output = csv.DictWriter(f, fieldnames=list(rows[0]))
        output.writeheader()
        output.writerows(rows)


def run(achievement_export, leaderboard_export, raw_xml):
    draft = index(read(ROOT / "Achievement_Draft_Mapping.csv"))
    external = index(read(achievement_export))
    board_map = index(read(ROOT / "Leaderboard_Draft_Mapping.csv"))
    boards = index(read(leaderboard_export))
    if not ELIGIBLE <= external.keys() <= draft.keys() or set(board_map) != set(boards):
        raise ValueError("Unexpected campaign, milestone or leaderboard coverage")
    with ZipFile(ROOT / "Achievements_Play_Console_Draft.zip") as archive:
        titles = {row[0] for row in csv.reader(io.StringIO(archive.read("AchievementsMetadata.csv").decode()))}
    if titles != {draft[key]["Name"] for key in ELIGIBLE}:
        raise ValueError("Achievement archive titles diverge from the authored mapping")
    mapped = {}
    for key in sorted(ELIGIBLE):
        row = external[key]
        for field in ("Name", "Description", "Criterion", "State", "Type", "Steps", "Points"):
            if row[field] != draft[key][field]:
                raise ValueError(f"Achievement source mismatch for {key} / {field}")
        mapped[key] = row["PlayGamesId"]
    held = "motherboard_master_120"
    if external.get(held, {}).get("PlayGamesId"):
        raise ValueError("Independent Level 120 certification is required for Motherboard Master")
    for key, row in boards.items():
        if row["Name"] != board_map[key]["Name"]:
            raise ValueError(f"Leaderboard name mismatch for {key}")
    board_ids = {key: row["PlayGamesId"] for key, row in boards.items() if row["PlayGamesId"]}
    ids = [*mapped.values(), *board_ids.values()]
    if len(set(ids)) != len(ids) or any(not ID.fullmatch(value) for value in ids):
        raise ValueError("Missing, duplicate or malformed Google resource ID")

    app_resources = {"app_id": APP_ID, "package_name": PACKAGE}
    app_resources.update({f"achievement_{k}": v for k, v in mapped.items()})
    app_resources.update({f"leaderboard_{k}": v for k, v in board_ids.items()})
    if raw_xml:
        xml = ET.parse(raw_xml, parser=ET.XMLParser(target=ET.TreeBuilder(insert_comments=True))).getroot()
        if xml.tag != "resources":
            raise ValueError("Expected Console Android resources XML")
        strings = {node.attrib["name"]: (node.text or "").strip() for node in xml.findall("string")}
        if len(strings) != len(xml.findall("string")) or any(strings.get(key) != val for key, val in {
            "app_id": APP_ID, "package_name": PACKAGE}.items()):
            raise ValueError("Duplicate resource names or wrong Google application identity")
        for prefix, values in (("achievement_", mapped), ("leaderboard_", board_ids)):
            actual = [value for name, value in strings.items() if name.startswith(prefix)]
            if sorted(actual) != sorted(values.values()):
                raise ValueError("Console XML disagrees with the exact CSV resource inventory")
        title_index = {}
        previous = None
        for child in xml:
            if child.tag is ET.Comment:
                previous = (child.text or "").strip()
            elif child.tag == "string":
                if previous is not None and previous.startswith(("achievement ", "leaderboard ")):
                    if previous in title_index:
                        raise ValueError("Duplicate Console resource title")
                    title_index[previous] = (child.text or "").strip()
                previous = None
        if any(title_index.get("achievement " + draft[key]["Name"]) != value for key, value in mapped.items()):
            raise ValueError("Console achievement title-to-ID mismatch")
        if any(title_index.get("leaderboard " + boards[key]["Name"]) != value for key, value in board_ids.items()):
            raise ValueError("Console leaderboard title-to-ID mismatch")

    catalog_updates = []
    for catalog, mapping, status_col, state in (
        ("Achievements.csv", mapped, "PublishStatus", "CONSOLE_DRAFT_ID_MAPPED"),
        ("Leaderboards.csv", board_ids, "Status", "DRAFT_SCORE_AUTHORITY_BLOCKED"),
    ):
        table = HANDLER / "data" / catalog
        rows = index(read(table))
        if not mapping.keys() <= rows.keys():
            raise ValueError(f"Master Handler catalog missing resource rows: {catalog}")
        for key, value in mapping.items():
            if rows[key]["PlayGamesId"] not in ("", value):
                raise ValueError(f"Master Handler catalog conflicts with Console ID for {key}")
            rows[key]["PlayGamesId"] = value
            rows[key][status_col] = state
        catalog_updates.append((table, list(rows.values())))

    OUT.mkdir(exist_ok=True)
    for key in ELIGIBLE:
        draft[key]["PlayGamesId"] = mapped[key]
        draft[key]["DraftStatus"] = "CONSOLE_DRAFT_ID_MAPPED"
    write(OUT / "Official_Achievement_Mapping.csv", list(draft.values()))
    write(OUT / "Official_Leaderboard_Mapping.csv", list(boards.values()))
    resources = ET.Element("resources")
    incomplete = len(board_ids) != len(boards)
    resources.append(ET.Comment("Local resource candidate from verified IDs. Missing leaderboards are omitted." if incomplete else
                                "SPARK Play Games Android resources. Catalog names are mapped to stable game IDs."))
    for key, value in app_resources.items():
        ET.SubElement(resources, "string", {"name": key, "translatable": "false"}).text = value
    ET.indent(resources, space="  ")
    target_xml = OUT / ("Google_Play_Resources_Partial.xml" if incomplete or not raw_xml else "Final_Google_Play_Resources.xml")
    if incomplete or not raw_xml:
        ET.ElementTree(resources).write(target_xml, encoding="utf-8", xml_declaration=True)
    else:
        target_xml.write_bytes(raw_xml.read_bytes())

    payload = {"appId": APP_ID, "productionPackage": PACKAGE,
               "achievements": mapped, "leaderboards": board_ids}
    registry = PROJECT / "Assets/ProjectSpark/GlobalServices/Resources/SparkPlayGamesResources.json"
    registry.write_text(json.dumps(payload, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    for table, rows in catalog_updates:
        write(table, rows)
    print(f"{len(mapped)} achievements and {len(board_ids)} leaderboards mapped. Console XML checked: {bool(raw_xml)}.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("achievement_export", type=Path)
    parser.add_argument("leaderboard_export", type=Path)
    parser.add_argument("--console-xml", type=Path)
    args = parser.parse_args()
    run(args.achievement_export, args.leaderboard_export, args.console_xml)
