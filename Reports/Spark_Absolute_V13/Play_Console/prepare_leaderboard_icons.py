"""Render Play Games leaderboard icons using the approved SPARK mark."""
from pathlib import Path

from PIL import Image, ImageDraw, ImageOps


ROOT = Path(__file__).resolve().parent
OUT = ROOT / "Finalization" / "Leaderboard_Icons"
OUT.mkdir(parents=True, exist_ok=True)
logo = Image.open(ROOT.parents[2] / "LegalWebsite/public/spark-logo.png").convert("RGBA")
mark = ImageOps.contain(logo.crop((0, 0, 230, 250)), (155, 155), Image.Resampling.LANCZOS)
glyphs = {
    "campaign_verified": ("#63e4ff", [(107, 330), (107, 295), (155, 295), (155, 257), (208, 257), (208, 220), (248, 220)]),
    "circuit_accuracy": ("#86f7c3", [(110, 320), (138, 320), (138, 266), (182, 266), (182, 302), (210, 302), (210, 243), (248, 243)]),
    "verified_time": ("#ffbd79", [(179, 239), (179, 286), (213, 311)]),
    "measurement_precision": ("#b1a7ff", [(105, 320), (248, 320), (248, 254), (105, 254), (105, 320), (128, 320), (128, 286), (156, 286), (156, 320), (184, 320), (184, 286), (213, 286), (213, 320)]),
    "motherboard": ("#f69fff", [(124, 237), (230, 237), (230, 337), (124, 337), (124, 237), (150, 237), (150, 213), (201, 213), (201, 237)]),
    "independent_engineer": ("#ffcf6f", [(177, 219), (240, 248), (229, 316), (177, 350), (125, 316), (114, 248), (177, 219), (177, 325)]),
    "weekly_challenge": ("#78adff", [(130, 227), (130, 247), (232, 247), (232, 334), (121, 334), (121, 247), (224, 247), (224, 227)]),
}
for i, (key, (color, points)) in enumerate(glyphs.items()):
    image = Image.new("RGBA", (512, 512), "#081524")
    pen = ImageDraw.Draw(image)
    pen.ellipse((35, 35, 477, 477), fill="#102539", outline=color, width=6)
    pen.ellipse((49, 49, 463, 463), outline="#385269", width=2)
    pen.rounded_rectangle((85, 200, 272, 368), radius=28, fill="#0a1829", outline=color, width=3)
    if key == "verified_time":
        pen.ellipse((111, 219, 244, 352), outline=color, width=8)
    pen.line(points, fill=color, width=8, joint="curve")
    for x, y in (points[0], points[-1]):
        pen.ellipse((x - 7, y - 7, x + 7, y + 7), fill=color)
    image.alpha_composite(mark, (275, 20 + 136))
    pen.line((103, 391, 403, 391), fill="#385269", width=2)
    for dot in range(7):
        x = 156 + dot * 33
        pen.ellipse((x - 5, 413, x + 5, 423), fill=color if dot == i else "#385269")
    path = OUT / f"{key}.png"
    image.save(path, optimize=True)
    assert path.stat().st_size < 1_000_000 and Image.open(path).size == (512, 512)
