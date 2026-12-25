"""
The veteran's rifle: the hunting rifle in another finish, and the brass medallion in its stock.

  python Tools/Textures/veteran_rifle.py             both, into Assets/_Game/Art/Weapons/VeteranRifle/Textures
  python Tools/Textures/veteran_rifle.py <folder>    into another folder, to look at first

The rifle (about half a minute): the hunting rifle's own maps, painted over part by part. Which finish a part gets
follows from where it sits on the gun: polished walnut with its figure running along the barrel, a silver receiver
with an engraving, brass bands, butt plate and screws, a steel bolt, blued metal for the rest. The figure and the
engraving are laid on in the rifle's own space, so they run on across the seams of the map. Worked out at 2048,
saved at 1024. The normal map stays the hunting rifle's.

The medallion: its picture cut to the disc, with a normal map from its light and dark.

SourceAssets/Generated/Models/HuntingRifle_points.npz is the first-person model's mesh in weapon space (x along the
barrel, + toward the butt; + y is the left side; z up): a place, a map position and a bone for each point, and the
triangles of the gun itself (the scope's are left out).
"""
import os
import sys
import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OLD = os.path.join(ROOT, "Assets/_Game/Art/Weapons/HuntingRifle/Textures")
PROPS = os.path.join(ROOT, "SourceAssets/Generated/Images/Props")
MESH = os.path.join(ROOT, "SourceAssets/Generated/Models/HuntingRifle_points.npz")
OUT = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "Assets/_Game/Art/Weapons/VeteranRifle/Textures")

N, SIZE = 2048, 1024                    # worked out at, saved at
GREY = np.array([0.3, 0.59, 0.11], np.float32)
WOOD, BLUED, SILVER, BRASS, STEEL, ROUND = 1, 2, 3, 4, 5, 6


def finish(lo, hi, bone, metal):
    """the finish of one loose part, from its place on the gun"""
    x0, x1, z0, z1 = lo[0], hi[0], lo[2], hi[2]
    inside = lambda a, b: x0 >= a and x1 <= b
    if bone.startswith("Bullet"): return ROUND
    if metal < 0.05: return WOOD
    if bone == "Bolt1": return STEEL
    if bone in ("Trigger", "Rope"): return BRASS
    if inside(-0.359, -0.337) or inside(-0.484, -0.462) or inside(-0.564, -0.520): return BRASS   # the bands and the nose cap
    if x0 > 0.13: return BRASS                                                                    # the butt plate, the rear sling ring
    if inside(-0.220, -0.200) and z1 < 0.004: return BRASS                                        # the cross bolts in the stock
    if inside(-0.315, -0.02) and z0 > 0.005: return SILVER                                        # the receiver
    return BLUED


def loose_parts(count, triangles):
    """for each point the number of the loose part it belongs to"""
    parent = np.arange(count)

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    for a, b, c in triangles:
        parent[find(b)] = find(a)
        parent[find(c)] = find(a)
    return np.array([find(i) for i in range(count)])


def on_the_map(mesh, metal):
    """for each texel its finish and its place on the gun"""
    points, uv, triangles = mesh["points"], mesh["uv"], mesh["triangles"].astype(int)
    bones = mesh["names"][mesh["bone"]]
    part = loose_parts(len(points), triangles)
    group = np.zeros((N, N), np.uint8)
    place = np.zeros((N, N, 3), np.float32)
    parts = []
    for r in np.unique(part[triangles[:, 0]]):
        t = triangles[part[triangles[:, 0]] == r]
        own = np.unique(t)
        middle = uv[t].mean(1)
        m = metal[np.clip(((1 - middle[:, 1]) * N).astype(int), 0, N - 1), np.clip((middle[:, 0] * N).astype(int), 0, N - 1)].mean()
        names, counts = np.unique(bones[own], return_counts=True)
        parts.append((t, finish(points[own].min(0), points[own].max(0), str(names[counts.argmax()]), m)))
    for t, g in parts:
        for tri in t:
            q = points[tri]
            ux, uy = uv[tri][:, 0] * N - 0.5, (1 - uv[tri][:, 1]) * N - 0.5
            x0, x1 = max(int(np.floor(ux.min())) - 1, 0), min(int(np.ceil(ux.max())) + 1, N - 1)
            y0, y1 = max(int(np.floor(uy.min())) - 1, 0), min(int(np.ceil(uy.max())) + 1, N - 1)
            if x1 < x0 or y1 < y0: continue
            gx, gy = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
            d = (uy[1] - uy[2]) * (ux[0] - ux[2]) + (ux[2] - ux[1]) * (uy[0] - uy[2])
            if abs(d) < 1e-9: continue
            a = ((uy[1] - uy[2]) * (gx - ux[2]) + (ux[2] - ux[1]) * (gy - uy[2])) / d
            b = ((uy[2] - uy[0]) * (gx - ux[2]) + (ux[0] - ux[2]) * (gy - uy[2])) / d
            c = 1 - a - b
            hit = (a >= -0.02) & (b >= -0.02) & (c >= -0.02)
            if not hit.any(): continue
            yy, xx = gy[hit], gx[hit]
            group[yy, xx] = g
            place[yy, xx] = a[hit][:, None] * q[0] + b[hit][:, None] * q[1] + c[hit][:, None] * q[2]

    # the margin round each patch takes its nearest patch's finish and place, so nothing bleeds in at a distance
    known = group > 0
    for _ in range(24 * N // 2048):
        for step in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            near, g2, p2 = np.roll(known, step, (0, 1)), np.roll(group, step, (0, 1)), np.roll(place, step, (0, 1))
            take = ~known & near
            group[take], place[take] = g2[take], p2[take]
            known = known | take
    group[~known] = np.where(metal[~known] > 0.3, BLUED, WOOD)
    return group, place


# ---- noise in the rifle's own space ----
LATTICE = np.random.default_rng(7).random((64, 64, 64)).astype(np.float32)


def noise(p):
    i = np.floor(p).astype(np.int32)
    f = p - i
    f = f * f * (3 - 2 * f)
    i &= 63
    j = (i + 1) & 63
    x0, y0, z0 = i.T
    x1, y1, z1 = j.T
    fx, fy, fz = f.T
    L = lambda a, b, c: LATTICE[a, b, c]
    c00 = L(x0, y0, z0) * (1 - fx) + L(x1, y0, z0) * fx
    c10 = L(x0, y1, z0) * (1 - fx) + L(x1, y1, z0) * fx
    c01 = L(x0, y0, z1) * (1 - fx) + L(x1, y0, z1) * fx
    c11 = L(x0, y1, z1) * (1 - fx) + L(x1, y1, z1) * fx
    return (c00 * (1 - fy) + c10 * fy) * (1 - fz) + (c01 * (1 - fy) + c11 * fy) * fz


def cloudy(p, octaves=4):
    s, a, w = 0, 0.5, 0
    for k in range(octaves):
        s = s + a * noise(p * (2.0 ** k) + 17.3 * k)
        w += a
        a *= 0.5
    return s / w


FY, FX = np.fft.fftfreq(N)[:, None], np.fft.rfftfreq(N)[None, :]


def blur(a, radius):
    return np.fft.irfft2(np.fft.rfft2(a) * np.exp(-2 * (np.pi * radius) ** 2 * (FX ** 2 + FY ** 2)), (N, N)).astype(np.float32)


def ramp(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def srgb(*c): return np.array(c, np.float32) / 255
def picture(a, mode=None): return Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8), mode)
def grey(a): return Image.fromarray((a * 255).astype(np.uint8))
def numbers(im): return np.asarray(im).astype(np.float32) / 255


def rifle():
    albedo = numbers(Image.open(os.path.join(OLD, "T_HuntingRifle_Albedo.png")).convert("RGB").resize((N, N), Image.LANCZOS))
    old = numbers(Image.open(os.path.join(OLD, "T_HuntingRifle_Mask.png")).convert("RGBA").resize((N, N), Image.LANCZOS))
    group, place = on_the_map(np.load(MESH), old[:, :, 0])

    # the old maps without their specks of dirt
    clean = numbers(grey(albedo @ GREY).filter(ImageFilter.MedianFilter(9)))
    shadow = numbers(grey(old[:, :, 1]).filter(ImageFilter.MedianFilter(7)))
    out = np.zeros((N, N, 3), np.float32)
    smooth, metal = old[:, :, 3].copy(), np.zeros((N, N), np.float32)

    # walnut: chocolate with a near-black figure along the barrel, polished; the dark seams of the old map stay
    w = group == WOOD
    p = place[w]
    at = lambda x, y, z: p * np.array([x, y, z])
    grain = (blur(clean, 1.0) - blur(clean, 10))[w]
    shade = ramp(0.02, 0.30, blur(clean, 5))[w]
    warp = cloudy(at(7, 34, 34) + 3.1)
    rings = (p[:, 2] * 0.80 + p[:, 1] * 0.55) * 46 + 2.6 * warp + 0.9 * cloudy(at(22, 90, 90) + 9.7, 3)
    wave = 0.5 + 0.5 * np.sin(2 * np.pi * rings)
    streak = np.clip(wave, 0, 1) ** 2.2 * (0.45 + 0.55 * cloudy(at(5, 20, 20) + 40))
    fiddle = np.sin(p[:, 0] * 330 + 7 * cloudy(at(9, 24, 24) + 70, 2)) * ramp(0.42, 0.62, cloudy(at(6, 14, 14) + 55, 2))
    pores = cloudy(at(120, 900, 900) + 5, 2)
    tone = np.clip(0.60 - 0.52 * streak + 0.09 * fiddle + 1.6 * grain - 0.10 * ramp(0.60, 0.80, pores)
                   + 0.22 * (cloudy(at(3, 9, 9) + 90, 3) - 0.5), 0, 1)
    dark, middle, light = srgb(30, 14, 8), srgb(92, 48, 26), srgb(156, 94, 52)
    col = np.where(tone[:, None] < 0.5, dark + (middle - dark) * (tone[:, None] * 2), middle + (light - middle) * ((tone[:, None] - 0.5) * 2))
    out[w] = col * (0.28 + 0.72 * shade[:, None])
    smooth[w] = np.clip(1.02 + 0.10 * (tone - 0.5) - 0.25 * (1 - shade), 0, 1)

    # metal: where the old map had rust, a little patina
    detail = np.clip(clean / np.maximum(blur(clean, 14), 0.05), 0.55, 1.35)
    wear = np.clip(old[:, :, 0] * 1.25, 0, 1)

    def metalwork(g, colour, lowest, shine, patina):
        m = group == g
        k = np.clip(lowest + (1 - lowest) * (detail[m] * 0.9), 0, 1.15)[:, None]
        clear = wear[m][:, None]
        patina = np.array(patina)
        out[m] = np.clip(colour * k * (patina + (1 - patina) * clear), 0, 1)
        metal[m] = 1
        smooth[m] = np.clip(shine * (0.86 + 0.14 * clear[:, 0]) * (0.9 + 0.1 * detail[m]), 0, 1)

    metalwork(BLUED, srgb(46, 52, 68), 0.35, 1.0, [0.80, 0.78, 0.76])
    metalwork(SILVER, srgb(206, 200, 188), 0.45, 0.94, [0.74, 0.70, 0.62])
    metalwork(STEEL, srgb(178, 178, 180), 0.45, 1.0, [0.74, 0.72, 0.68])
    metalwork(BRASS, srgb(222, 170, 84), 0.40, 0.96, [0.66, 0.55, 0.42])
    r = group == ROUND                                              # the cartridges stay as they are
    out[r], metal[r] = albedo[r], old[r][:, 0]

    # the engraving on the receiver, laid on from the sides and from above, with bolder lines: the map is small
    e = Image.open(os.path.join(PROPS, "VeteranEngraving_raw.png")).convert("L")
    e = numbers(e.filter(ImageFilter.MinFilter(5)).filter(ImageFilter.GaussianBlur(1.5)))
    m = group == SILVER
    q = place[m]
    scale = 1 / 0.17                                                # the picture's width on the rifle, in metres
    u = (q[:, 0] * scale) % 1.0
    v = (np.where(np.abs(q[:, 1]) > 0.006, q[:, 2], q[:, 1] + 0.31) * scale * e.shape[1] / e.shape[0]) % 1.0
    line = 1 - e[(v * (e.shape[0] - 1)).astype(int), (u * (e.shape[1] - 1)).astype(int)]
    line = np.clip((line - 0.35) * 1.6, 0, 1)
    out[m] *= (1 - 0.72 * line)[:, None]
    smooth[m] *= 1 - 0.30 * line

    picture(out).resize((SIZE, SIZE), Image.LANCZOS).save(os.path.join(OUT, "T_VeteranRifle_Albedo.png"))
    mask = np.stack([metal, shadow, np.zeros_like(metal), smooth], -1)
    picture(mask, "RGBA").resize((SIZE, SIZE), Image.LANCZOS).save(os.path.join(OUT, "T_VeteranRifle_Mask.png"))


def medallion():
    im = Image.open(os.path.join(PROPS, "VeteranMedallion_raw.png")).convert("RGB")
    ys, xs = np.where(np.asarray(im).min(2) < 200)                  # the disc on its white ground
    rgb = numbers(im.crop((xs.min() + 2, ys.min() + 2, xs.max() - 1, ys.max() - 1)).resize((512, 512), Image.LANCZOS)).copy()
    yy, xx = np.mgrid[0:512, 0:512]
    edge = np.hypot(xx - 255.5, yy - 255.5) / 256 > 0.985           # past the rim: the rim's own brass, so no white shows
    rgb[edge] = np.array([0.55, 0.38, 0.15])
    soft = lambda a, r: numbers(grey(np.clip(a, 0, 1)).filter(ImageFilter.GaussianBlur(r)))
    raised = np.clip((soft(rgb @ GREY, 1.2) - 0.16) / 0.42, 0, 1)
    colour = np.clip(rgb * np.array([1.35, 1.30, 1.18]) * (0.75 + 0.45 * raised[..., None]), 0, 1)
    h = soft(raised, 1.0) * 0.6 + soft(raised, 4) * 0.9
    gx, gy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.5, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.5
    n = np.stack([-gx * 7, gy * 7, np.ones_like(h)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    n[edge] = (0, 0, 1)
    mask = np.stack([0.55 + 0.45 * raised, 0.45 + 0.55 * raised, np.zeros_like(h), 0.30 + 0.45 * raised], -1)
    for a, name, mode in ((colour, "Albedo", "RGB"), (n * 0.5 + 0.5, "Normal", "RGB"), (mask, "Mask", "RGBA")):
        picture(a, mode).resize((256, 256), Image.LANCZOS).save(os.path.join(OUT, f"T_VeteranMedallion_{name}.png"))


if __name__ == "__main__":
    rifle()
    medallion()
    print("wrote 5 pictures to", OUT)
