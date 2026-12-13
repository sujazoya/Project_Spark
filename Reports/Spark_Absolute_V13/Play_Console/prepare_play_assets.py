"""Prepare draft Google Play assets from the existing Spark catalog and artwork."""
import csv
import re
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

from PIL import Image, ImageDraw, ImageFont, ImageOps


OUT = Path(__file__).resolve().parent
PROJECT = OUT.parents[2]
SOURCE = PROJECT / "Reports" / "SparkGlobalServices" / "PlayerUniverse"
NATIVE = PROJECT / "Reports" / "SparkGlobalServices" / "NativeProgressionV31"
STORE = OUT / "Store"
STORE.mkdir(exist_ok=True)

with (SOURCE / "AchievementMapping.csv").open(encoding="utf-8-sig", newline="") as f:
    definitions = list(csv.DictReader(f))
with (NATIVE / "NativeCampaignMapping.csv").open(encoding="utf-8-sig", newline="") as f:
    levels = {int(row["ProposedCatalogNumber"]): row for row in csv.DictReader(f)}

assert len(definitions) == 139 and set(levels) == set(range(1, 131))
assert len({row["InternalId"] for row in definitions}) == 139

logo = Image.open(PROJECT / "LegalWebsite" / "public" / "spark-logo.png").convert("RGBA")
mark = logo.crop((0, 0, 230, 250))
practice = PROJECT / "Reports" / "SparkSentinelR653" / "20261212_105028_145_ca9fc9e9"
production = PROJECT / "Reports" / "Spark_Final_Character" / "Final_Certification" / "Native_production_20261207_121828_219"
captures = [
    (practice / "GameView_Level21_Idle.png", "01-circuit-bench.png"),
    (production / "Production-level-100.png", "02-spark-companion.png"),
    (practice / "GameView_MainMenu_Idle.png", "03-workshop.png"),
]
for source, filename in captures:
    screen = Image.open(source).convert("RGB")
    assert 320 <= min(screen.size) and max(screen.size) <= 3840 and max(screen.size) / min(screen.size) <= 2
    screen.save(STORE / filename, optimize=True)

icon = Image.new("RGBA", (512, 512), "#0a1725")
badge_mark = ImageOps.contain(mark, (405, 415), Image.Resampling.LANCZOS)
icon.alpha_composite(badge_mark, ((512 - badge_mark.width) // 2, (512 - badge_mark.height) // 2))
icon.save(STORE / "App_Icon_512.png", optimize=True)

scene = Image.open(captures[0][0]).convert("RGB")
scene = scene.crop((445, 150, 1585, 820))
graphic = ImageOps.fit(scene, (1024, 500), Image.Resampling.LANCZOS).convert("RGBA")
mask = Image.new("RGBA", graphic.size)
draw = ImageDraw.Draw(mask)
for x in range(graphic.width):
    alpha = max(0, int(245 * (1 - x / 740)))
    draw.line((x, 0, x, graphic.height), fill=(5, 17, 31, alpha))
graphic = Image.alpha_composite(graphic, mask)
title = ImageOps.contain(logo, (440, 175), Image.Resampling.LANCZOS)
graphic.alpha_composite(title, (46, 140))
ImageDraw.Draw(graphic).text((60, 324), "BEYOND THE CIRCUIT", fill="#d6f4ff",
                            font=ImageFont.truetype("C:/Windows/Fonts/bahnschrift.ttf", 28))
graphic.convert("RGB").save(STORE / "Feature_Graphic_1024x500.png", optimize=True)

chapter_ends = (20, 29, 42, 50, 56, 64, 70, 82, 93, 105, 117, 127, 130)
colors = ("#5ee9ff", "#50aaff", "#8cefd0", "#ffbb79", "#f5db85", "#e38aff", "#ff9f91")


def rows_to_bytes(rows):
    import io
    stream = io.StringIO(newline="")
    csv.writer(stream, lineterminator="\n").writerows(rows)
    return stream.getvalue().encode("utf-8")


def achievement_icon(number, color, family):
    import io
    plate = Image.new("RGBA", (512, 512), "#0b1827")
    canvas = ImageDraw.Draw(plate)
    canvas.ellipse((47, 47, 465, 465), fill="#102439", outline=color, width=5)
    canvas.ellipse((76, 76, 436, 436), outline="#36516a", width=2)
    scaled = ImageOps.contain(mark, (228, 238), Image.Resampling.LANCZOS)
    plate.alpha_composite(scaled, ((512 - scaled.width) // 2, (512 - scaled.height) // 2 - 25))
    for offset in range(family + 1):
        x = 256 + (offset - family / 2) * 22
        canvas.line((x - 6, 116, x + 6, 116), fill=color, width=4)
    for digit in range(8):
        x = 151 + digit * 30
        canvas.rounded_rectangle((x - 9, 352, x + 9, 372), radius=4,
                                 fill=color if number & (1 << digit) else "#203c53")
    stream = io.BytesIO()
    plate.convert("RGB").save(stream, format="PNG", optimize=True)
    return stream.getvalue()


labels = []
icons = []
mappings = [("InternalId", "Name", "Description", "Criterion", "State", "Type",
             "Steps", "Points", "PlayGamesId", "DraftStatus")]
payloads = {}
for order, item in enumerate(definitions, 1):
    identifier, name = item["InternalId"], item["Name"]
    incremental, steps, state = False, "", "Revealed"
    draft_status = "READY_FOR_DRAFT_IMPORT"
    if match := re.fullmatch(r"level_(\d{3})", identifier):
        level = int(match[1])
        chapter = next(i for i, highest in enumerate(chapter_ends) if level <= highest)
        board_name = " ".join(levels[level]["DisplayName"].replace(",", "").split())
        name = f"Level {level:03d} · {board_name}"
        description = f"Complete the objectives for campaign level {level}."
        criterion = f"Evaluator-confirmed completion for {levels[level]['StableLevelId']}"
        points = 5 if level <= 82 else 10
        color, family = colors[chapter % len(colors)], chapter // len(colors)
    elif match := re.fullmatch(r"milestone_(\d{3})", identifier):
        count = int(match[1])
        name = f"Engineer Milestone · {count}"
        description = "Complete your first campaign level." if count == 1 else f"Complete {count} distinct campaign levels."
        criterion = f"{count} distinct evaluator-confirmed campaign completions"
        # The verified end state stays a binary unlock. Milestone progress is a separate native read.
        points, color, family = 10 + 5 * (count >= 25) + 5 * (count >= 75), "#ffd178", 2
    else:
        assert identifier == "motherboard_master_120"
        description = "Earn the official Motherboard Master certification in Level 120."
        criterion = "Independent Level 120 qualification evidence"
        points, state, color, family = 35, "Hidden", "#f3a1ff", 3
        draft_status = "HOLD_CERTIFICATION_BINDING"
    assert len(name) <= 100 and len(description) <= 500 and "," not in name + description
    assert not any(c in name + description for c in "\r\n")
    filename = f"{identifier}.png"
    payloads[filename] = achievement_icon(order, color, family)
    labels.append((name, description, str(incremental), steps, state, points, order))
    icons.append((name, filename))
    mappings.append((identifier, name, description, criterion, state, "STANDARD",
                     steps, points, item["PlayGamesId"], draft_status))

assert len({r[0] for r in labels}) == len(labels)
assert len({r[1] for r in labels}) == len(labels)
assert 0 < sum(r[5] for r in labels) <= 2000
assert all(5 <= r[5] <= 200 and r[5] % 5 == 0 for r in labels)
assert len(set(payloads.values())) == len(payloads)


def write_archive(filename, selected):
    selected_labels = [labels[i] for i in selected]
    selected_icons = [icons[i] for i in selected]
    files = {"AchievementsMetadata.csv": rows_to_bytes(selected_labels),
             "AchievementsIconsMappings.csv": rows_to_bytes(selected_icons)}
    files.update({filename: payloads[filename] for _, filename in selected_icons})
    assert len(files) <= 403 and all("/" not in name and len(body) < 1_000_000 for name, body in files.items())
    with ZipFile(OUT / filename, "w", ZIP_DEFLATED) as archive:
        for name, data in files.items():
            archive.writestr(name, data)
    with ZipFile(OUT / filename) as archive:
        assert archive.testzip() is None
    print(f"{filename}: {len(selected)} achievements, {sum(row[5] for row in selected_labels)} points, {len(files)} entries")


(OUT / "Achievement_Draft_Mapping.csv").write_bytes(rows_to_bytes(mappings))
write_archive("Achievements_Play_Console_Draft.zip",
              [i for i, mapping in enumerate(mappings[1:]) if mapping[-1] == "READY_FOR_DRAFT_IMPORT"])
write_archive("Achievements_All_139_Review_Only.zip", list(range(len(definitions))))
