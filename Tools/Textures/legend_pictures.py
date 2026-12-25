"""
The legend's pictures for the screens, from the generated ones in SourceAssets/Generated/Images/UI:
  T_PineForest.png       1024 x 512, the hunt board's page about the pine forest (the trail's first print loses a toe,
                         as the track in the story has three)
  T_PineForest_Pin.png   256, round, the forest's place on the board's map
  T_ThreeToes_Track.png  768, the farmer's drawing: ink on nothing, so any paper shows through

Run from the project folder:  python Tools/Textures/legend_pictures.py
"""
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

RAW = "SourceAssets/Generated/Images/UI/"
OUT = "Assets/_Game/Art/UI/Legend/"


def blurred(a, radius):
    return np.asarray(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius))).astype(np.float32)


# ---- the forest: the toe at (457, 866) is filled with snow ----
a = np.asarray(Image.open(RAW + "PineForest_raw.png").convert("RGB")).astype(np.float32)
cx, cy, rx, ry = 457, 866, 48, 50
x0, y0, x1, y1 = cx - 90, cy - 90, cx + 90, cy + 90
yy, xx = np.mgrid[y0:y1, x0:x1]
hole = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2 < 1
part = a[y0:y1, x0:x1].copy()
fill = part.copy()
fill[hole] = part[~hole].mean(0)
for _ in range(1500):                                   # a smooth skin over the hole, from its edge
    s = (np.roll(fill, 1, 0) + np.roll(fill, -1, 0) + np.roll(fill, 1, 1) + np.roll(fill, -1, 1)) / 4
    fill[hole] = s[hole]
sx, sy = cx + 230, cy - 6                               # with the grain of the open snow beside it
grain = a[sy - 90:sy + 90, sx - 90:sx + 90]
fill += (grain - blurred(grain, 6)) * hole[..., None]
soft = blurred(hole * 255.0, 3)[..., None] / 255
a[y0:y1, x0:x1] = part * (1 - soft) + fill * soft
forest = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
w = forest.width
forest.crop((0, 150, w, 150 + w // 2)).resize((1024, 512), Image.LANCZOS).save(OUT + "T_PineForest.png")

pin = forest.crop((560, 60, 1260, 760)).resize((1024, 1024), Image.LANCZOS).convert("RGBA")
disc = Image.new("L", pin.size, 0)
ImageDraw.Draw(disc).ellipse((8, 8, 1016, 1016), fill=255)
pin.putalpha(disc)
pin.resize((256, 256), Image.LANCZOS).save(OUT + "T_PineForest_Pin.png")

# ---- the track: the white page is taken out of the drawing ----
t = np.asarray(Image.open(RAW + "ThreeToes_Track_raw.png").convert("RGB")).astype(np.float32) / 255
alpha = np.clip((1 - t.min(2) - 0.035) * 1.12, 0, 1)
ink = np.where(alpha[..., None] > 0.004, 1 - (1 - t) / np.maximum(alpha[..., None], 0.004), 0.2)
rgba = np.concatenate([np.clip(ink, 0, 1), alpha[..., None]], -1)
Image.fromarray((rgba * 255 + 0.5).astype(np.uint8), "RGBA").resize((768, 768), Image.LANCZOS).save(OUT + "T_ThreeToes_Track.png")
print("wrote 3 pictures to", OUT)
