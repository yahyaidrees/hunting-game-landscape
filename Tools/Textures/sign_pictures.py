"""The pictures of the small signs on the trails, cut out of their black background.

python Tools/Textures/sign_pictures.py      (from the project folder; needs Pillow and numpy)

Reads  SourceAssets/Generated/Images/Props/Sign_Fur_raw.png       one tuft of pale fur, from above
       SourceAssets/Generated/Images/Props/Sign_Feathers_raw.png  three hen feathers side by side
Writes Assets/_Game/Art/Decals/Tracks/Sign_Fur.png       512 x 512, light grey: the material gives the animal's colour
       Assets/_Game/Art/Decals/Tracks/Sign_Feathers.png  512 x 512, one feather in each third, its quill at the bottom
"""
import numpy as np
from PIL import Image, ImageFilter

RAW = 'SourceAssets/Generated/Images/Props/'
OUT = 'Assets/_Game/Art/Decals/Tracks/'
N = 512


def smooth(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def blur(a, r):
    return np.asarray(Image.fromarray(np.clip(a * 255, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r)), np.float32) / 255


def cut(path, lo, hi, body, rim):
    """Colour and coverage of something light on black: thin hairs let the ground through, the thick of it does not."""
    rgb = np.asarray(Image.open(path).convert('RGB'), np.float32) / 255
    light = rgb.max(2)
    thin = smooth(light, lo, hi)
    # the thick of it, drawn in from the rim: out there the gaps between the hairs are ground, not shadow
    full = blur(thin, rgb.shape[0] / 120) > body
    inner = Image.fromarray((full * 255).astype(np.uint8)).resize((314, 314), Image.BILINEAR)
    for _ in range(rim):
        inner = inner.filter(ImageFilter.MinFilter(3))
    thick = blur(np.asarray(inner.resize(rgb.shape[1::-1], Image.BILINEAR), np.float32) / 255, rgb.shape[0] / 100)
    a = np.maximum(thin, thick)
    colour = np.clip(rgb / np.maximum(a, 0.02)[..., None], 0, 1)      # the black behind a hair taken out
    solid = a > 0.8
    mean = colour[solid].mean(0)
    k = smooth(a, 0.0, 0.25)[..., None]
    return colour * k + mean * (1 - k), a, mean     # nothing dark under the clear parts: it would show in the distance


def box(a, level=0.12):
    ys, xs = np.where(a > level)
    return xs.min(), ys.min(), xs.max() + 1, ys.max() + 1


def picture(colour, a):
    return Image.fromarray((np.dstack([colour, a]) * 255 + 0.5).astype(np.uint8), 'RGBA')


def place(sheet, im, cell, margin):
    """Fits a cut-out into a cell of the sheet, its shape kept."""
    x0, y0, w, h = cell
    k = min((w - 2 * margin) / im.width, (h - 2 * margin) / im.height)
    im = im.convert('RGBa').resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS).convert('RGBA')
    sheet.paste(im, (round(x0 + (w - im.width) / 2), round(y0 + (h - im.height) / 2)))


def fill_clear(im, mean):
    """The clear pixels get the mean colour."""
    p = np.asarray(im, np.float32).copy()
    clear = p[..., 3] < 1
    p[clear, :3] = np.asarray(mean) * 255
    return Image.fromarray(p.astype(np.uint8), 'RGBA')


def fur():
    colour, a, mean = cut(RAW + 'Sign_Fur_raw.png', 0.07, 0.42, 0.55, 12)
    grey = colour.mean(2, keepdims=True)                       # the colour comes from the material
    grey = np.clip((grey - 0.12) / (np.percentile(grey[a > 0.8], 97) - 0.12), 0, 1) ** 0.9
    colour = np.repeat(grey, 3, 2)
    x0, y0, x1, y1 = box(a)
    sheet = Image.new('RGBA', (N, N), (0, 0, 0, 0))
    place(sheet, picture(colour, a).crop((x0, y0, x1, y1)), (0, 0, N, N), 6)
    fill_clear(sheet, [grey[a > 0.8].mean()] * 3).save(OUT + 'Sign_Fur.png')
    print('fur', (x0, y0, x1, y1), 'mean', round(float(grey[a > 0.8].mean()), 2))


def feathers():
    colour, a, mean = cut(RAW + 'Sign_Feathers_raw.png', 0.05, 0.3, 0.6, 7)
    columns = a.max(0) > 0.25                                    # three feathers with clear space between them
    edges = np.flatnonzero(np.diff(np.concatenate([[0], columns.astype(int), [0]])))
    runs = sorted(((edges[i], edges[i + 1]) for i in range(0, len(edges), 2)), key=lambda r: r[0] - r[1])[:3]
    runs.sort()
    assert len(runs) == 3, runs
    sheet = Image.new('RGBA', (N, N), (0, 0, 0, 0))
    im = picture(colour, a)
    for i, (l, r) in enumerate(runs):
        l, r = max(0, l - 6), min(a.shape[1], r + 6)
        ys = np.flatnonzero(a[:, l:r].max(1) > 0.12)
        place(sheet, im.crop((l, ys[0], r, ys[-1] + 1)), (round(i * N / 3), 0, round(N / 3), N), 5)
        print('feather', i, (int(l), int(ys[0]), int(r), int(ys[-1] + 1)))
    fill_clear(sheet, mean).save(OUT + 'Sign_Feathers.png')


if __name__ == '__main__':
    fur()
    feathers()
