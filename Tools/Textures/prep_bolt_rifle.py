"""
The bolt-action rifle's textures for Unity (URP Lit), from the Sketchfab model's 4K maps:

- The maker marks are covered with a plain patch of the same surface from next to them, in every map (colour,
  normal, roughness, ambient occlusion, metal), so no maker is named or shown in the game: "Remington MODEL 700"
  on the receiver, the maker's line on the barrel, the scope's badge.
- Packed for URP Lit: colour; normal (OpenGL, as Unity wants); a mask with metal in red, ambient occlusion in
  green and smoothness (1 - roughness) in alpha.
- Sized for a gun that is always on screen but small: the rifle 2048, the scope and the magazine 1024.

Run:  python Tools/Textures/prep_bolt_rifle.py
"""
import os
from PIL import Image, ImageChops

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = os.path.join(ROOT, "SourceAssets/Downloads/Sketchfab/BoltRifle/textures")
OUT = os.path.join(ROOT, "Assets/_Game/Art/Weapons/BoltRifle/Textures")

# (box to cover, where to copy the patch from: dx, dy), in the 4096 maps
MARKS = {
    "r700": [((475, 1310, 700, 1395), (230, 0)),      # "Remington" over "MODEL 700" on the receiver
             ((1505, 500, 2060, 545), (0, 50))],      # the maker's line on the barrel
    "scope": [((280, 3070, 620, 3172), (0, -108))],   # the badge on the scope
    "mag": [],
}
FILES = {
    "r700": ("r700_BaseColor_forest_green", 2048, "T_BoltRifle"),
    "scope": ("scope_BaseColor", 1024, "T_BoltRifleScope"),
    "mag": ("mag_BaseColor", 1024, "T_BoltRifleMag"),
}


def cover(img, marks):
    for (x0, y0, x1, y1), (dx, dy) in marks:
        patch = img.crop((x0 + dx, y0 + dy, x1 + dx, y1 + dy))
        img.paste(patch, (x0, y0))
    return img


def load(name, mode, marks):
    return cover(Image.open(os.path.join(SRC, name + ".png")).convert(mode), marks)


os.makedirs(OUT, exist_ok=True)
for key, (colour, size, out) in FILES.items():
    m = MARKS[key]
    albedo = load(colour, "RGB", m).resize((size, size), Image.LANCZOS)
    albedo.save(os.path.join(OUT, out + "_Albedo.png"))
    normal = load(key + "_Normal_opengl", "RGB", m).resize((size, size), Image.LANCZOS)
    normal.save(os.path.join(OUT, out + "_Normal.png"))
    metal = load(key + "_Metallic", "L", m).resize((size, size), Image.LANCZOS)
    ao = load(key + "_AO", "L", m).resize((size, size), Image.LANCZOS)
    smooth = ImageChops.invert(load(key + "_Roughness", "L", m)).resize((size, size), Image.LANCZOS)
    blue = Image.new("L", (size, size), 0)
    Image.merge("RGBA", (metal, ao, blue, smooth)).save(os.path.join(OUT, out + "_Mask.png"))
    print("wrote", out, size)
