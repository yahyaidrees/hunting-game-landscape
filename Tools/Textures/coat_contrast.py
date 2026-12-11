"""Makes an animal's coat texture read more strongly: local contrast (the fur strands and markings), deeper dark
guard hairs, a little more colour. The raw texture is left as it is; the result goes to a new file.

Usage: python Tools/Textures/coat_contrast.py <in.png> <out.png> [detail=0.7] [darks=1.3] [saturation=1.15]
  detail      local contrast strength (0 = none)
  darks       gamma on the darker half of the tones (>1 deepens the black-tipped hairs, whites stay)
  saturation  colour strength multiplier
Needs Pillow and numpy.
"""
import sys

import numpy as np
from PIL import Image, ImageFilter


def main():
    src, dst = sys.argv[1], sys.argv[2]
    detail = float(sys.argv[3]) if len(sys.argv) > 3 else 0.7
    darks = float(sys.argv[4]) if len(sys.argv) > 4 else 1.3
    sat = float(sys.argv[5]) if len(sys.argv) > 5 else 1.15

    im = Image.open(src).convert("RGB")
    a = np.asarray(im).astype(np.float32) / 255.0

    # local contrast: the difference from a blur a few strands wide, added back
    radius = max(2, im.width // 340)
    blur = np.asarray(im.filter(ImageFilter.GaussianBlur(radius))).astype(np.float32) / 255.0
    a = a + detail * (a - blur)

    # tones: the darker half pushed down by a gamma, blended out toward the light tones so whites stay white
    lum = np.clip(0.2126 * a[..., 0] + 0.7152 * a[..., 1] + 0.0722 * a[..., 2], 1e-4, 1.0)
    curved = np.power(lum, darks)
    w = np.clip((0.75 - lum) / 0.75, 0.0, 1.0) ** 0.7   # 1 in the darks, 0 from 0.75 up
    target = lum * (1.0 - w) + curved * w
    a = a * (target / lum)[..., None]

    # colour: away from grey by the saturation factor
    grey = (0.2126 * a[..., 0] + 0.7152 * a[..., 1] + 0.0722 * a[..., 2])[..., None]
    a = grey + (a - grey) * sat

    out = Image.fromarray((np.clip(a, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8), "RGB")
    out.save(dst, optimize=True)
    m0 = np.asarray(im).astype(np.float32).mean(axis=(0, 1))
    m1 = np.asarray(out).astype(np.float32).mean(axis=(0, 1))
    s0 = np.asarray(im.convert("L")).astype(np.float32).std()
    s1 = np.asarray(out.convert("L")).astype(np.float32).std()
    print(f"{dst}: mean RGB {m0.round(1)} -> {m1.round(1)}, tonal spread {s0:.1f} -> {s1:.1f}")


if __name__ == "__main__":
    main()
