"""
The four rifles for sale on the gun rack (owner's import "Best Sniper Rifles Ready", 2026-12-25), made fit for the game.

Each file holds one closed piece with everything painted on: a bolt that cannot move, its handle on both sides, other
paint on the left than on the right, and smears on top, where the hunter looks. This script, for each of them:

  1. cuts the painted bolt off behind the receiver, with a channel for a moving one, and both handles off the stock;
  2. keeps the side with the better paint and mirrors it, so both sides match;
  3. paints what was wrong (tops, undersides, the places where the handles were, odd colours) from that good side;
  4. lays the texture out anew, most of it for the part the hunter sees up close;
  5. sizes it for the hunting rifle's rig and puts it where the hands and the bolt rifle's own bolt are.

The result is a mesh in the frame of the rig's gun (metres; x right, y up, z to the muzzle, from the weapon bone) and
three maps. GrayboxR01Builder.NewGuns.cs gives it the bolt.

Run:  blender -b --factory-startup --python Tools/Blender/repair_rifles.py -- [OakClassic ...]   (about 25 s each)
"""
import bpy, bmesh, math, os, struct, sys, time, zlib
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = os.path.join(ROOT, "Assets", "Best Sniper Rifles Ready")
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "Weapons")

# where the bolt rifle's bolt lies in the rig's gun frame (cm): its axis over the weapon bone, and the place just before
# its handle, where a receiver ends; and the notch that the handle's arm lies in when the bolt is shut (its outline
# across the gun, and from where it begins)
AXIS_Y, BREECH_Z = 3.37, 11.75
NOTCH, NOTCH_Z = [(0.75, 2.62), (2.5, -0.03), (3.4, -0.03), (3.4, 4.8), (0.75, 4.8)], 10.3
BOLT_R = 0.95          # the channel for it: its shroud is 0.87 thick at most
SIZE, FINE = 1024, 2   # the maps' size, and how much finer they are painted first
TILE = 40 * FINE       # a spare corner of them, dark wood for the notch

# All in cm on the gun as it comes: z from the butt (the guns are 120 long), y from the bore, x to the kept side.
#   keep: the better side (-1 left, 1 right). rise: degrees the bore climbs toward the breech. thick, long: the scale.
#   breech: where the receiver is cut. tang: the wood's top behind it. over: the cut's top, under the scope.
#   handle: the box of the painted handle. edge: the line between steel (above) and wood in front of the breech.
#   ends: from where to where the hunter sees it close by. under: how far up from the lower edge the good wood begins.
#   over_edge: the same at the upper edge, and fold: how fast the side's paint goes on over the top. hole: a box round a
#   thumb hole. olive: the bright green tape is toned down. scope: its axis over the bore (none: no scope). lens: the eyepiece's glass lies
#   before this place, and its radius. steel, wood: clean pieces of the barrel and the stock.
#   paint: what to do on the good side, see Side.paint().
GUNS = {
    "OakClassic": dict(
        folder="Oak Classic", keep=-1, rise=0.0, thick=0.86, long=0.86, breech=41.55, over=2.05, scope=5.2, lens=(34.5, 1.5),
        tang=[(34.6, -1.50), (35.5, -1.24), (36.25, -1.02), (37, -0.84), (37.75, -0.69), (38.5, -0.54), (39.25, -0.42), (40, -0.30), (41.6, -0.14)],
        handle=(38.55, 42.5, -5.35, 1.3),
        edge=[(41.5, -0.33), (46.2, -0.33), (46.8, -0.85), (53.2, -0.85), (53.9, -0.33), (87, -0.25)],
        ends=(19.0, 70.0), under=0.25, over_edge=0.15, steel=(89.0, 117.0, -0.6, 0.45), wood=(44.0, 57.0, -4.6, -1.3),
        paint=[("rim", (1, 29.5, 1.9, 0.75)), ("copy", (28.2, 32.2, -3.45, -1.6), (43.6, 47.6, -3.25, -1.4)),
               ("copy", (34.2, 38.9, -1.95, -0.2), (46.8, 51.5, -3.0, -1.25)), ("copy", (37.4, 43.6, -5.75, -0.2), (46.8, 53.0, -5.0, -1.0)),
               ("edge", (28.5, 38.6, 1.3, 0.42, 43.2, -1.6)), ("copy", (45.3, 46.75, -0.95, 0.15), (43.8, 45.25, -0.95, 0.15)),
               ("steel", (41.4, 88.5, None, 1.98), 0.95), ("steel", (31, 72, 1.98, 12), 0.72), ("steel", (36.0, 44.2, -9.8, -5.95), 0.8),
               ("brass", (67.2, 67.9, 1.8, 9))]),
    "AmmoStock": dict(
        folder="Hunter Ammo Stock", keep=-1, rise=0.0, thick=0.72, long=0.86, breech=48.0, over=3.8, scope=6.95, lens=(39.0, 1.75),
        tang=[(36.4, -1.62), (37.2, -1.3), (38, -1.04), (38.75, -0.78), (39.5, -0.54), (40.25, -0.32), (41, -0.14), (41.75, 0.0), (42.5, 0.10), (43.25, 0.17), (44, 0.2), (48.1, 0.2)],
        handle=(42.9, 49.2, -5.5, 2.3),
        edge=[(48, 0.25), (50.5, 0.2), (51.5, -0.1), (59, -0.05), (60, 0.05), (95, 0.0)],
        ends=(26.0, 76.0), under=1.1, over_edge=0.2, steel=(97.0, 104.0, -0.8, 0.8), wood=(43.6, 49.6, -4.8, -0.8),
        paint=[("copy", (41.5, 50.0, -5.9, 0.25), (50.6, 59.1, -5.5, -0.3)),
               ("copy", (39.5, 42.4, 6.9, 8.3), (39.5, 42.4, 5.2, 6.6)),
               ("steel", (40.4, 51.5, -11, -6.4), 0.85), ("brass", (38.3, 39.1, 3, 12)), ("brass", (77.2, 78.1, 2.9, 12))]),
    "CamoSilencer": dict(
        folder="Camo Silencer", keep=1, rise=0.65, thick=0.86, long=0.86, breech=42.75, over=3.6, scope=None,
        tang=[(35.0, -2.3), (35.75, -1.98), (36.5, -1.70), (37.25, -1.42), (38, -1.14), (38.75, -0.95), (39.5, -0.80), (40.25, -0.69), (42.8, -0.50)],
        handle=(39.2, 43.35, -5.75, 1.3),
        edge=[(42.75, -0.45), (47, -0.5), (48, -0.85), (55.5, -0.85), (57.5, -0.3), (89, -0.1)],
        ends=(20.0, 71.0), under=0.7, over_edge=0.35, fold=1.0, steel=(89.0, 96.0, -0.6, 0.6), olive=True,
        paint=[("copy", (38.2, 44.2, -6.3, -0.55), (50.6, 44.6, -5.7, -1.0)),
               ("rim", (1, 34, 1.9, 0.4))]),
    "StagHunter": dict(
        folder="Stag Hunter", keep=-1, rise=0.46, thick=0.86, long=0.86, breech=41.5, over=2.1, scope=5.3, lens=(34.5, 1.5),
        tang=[(33.8, -1.42), (34.6, -1.22), (35.5, -1.0), (36.25, -0.84), (37, -0.72), (37.75, -0.65), (38.5, -0.58), (39.25, -0.52), (40, -0.46), (41.6, -0.36)],
        handle=(38.5, 42.6, -4.9, 1.6),
        edge=[(41.5, -0.36), (45.4, -0.36), (46, -0.95), (54, -0.95), (54.6, -0.36), (58.6, -0.3), (59.5, -0.5), (83, -0.45), (88, -0.3)],
        ends=(19.0, 70.0), under=0.25, over_edge=0.35, steel=(90.0, 116.0, -0.6, 0.6), wood=(43.8, 54.8, -4.6, -1.4),
        hole=(24.4, 30.6, -7.2, -2.4),
        paint=[("copy", (37.0, 43.4, -5.8, -0.4), (47.0, 53.4, -5.2, -1.2)), ("copy", (40.2, 42.0, -0.9, -0.02), (46.5, 48.3, -2.1, -1.25)),
               ("steel", (36.0, 44.4, -9.8, -6.05), 0.8),
               ("steel", (30, 72, 2.2, 12), 0.72), ("steel", (41.3, 59.4, 0.85, 2.4), 0.8), ("steel", (57, 63, 0.8, 2.0)),
               ("brass", (65.5, 66.2, 2, 9))]),
}


# ---------- pictures ----------

def read_png(path):
    im = bpy.data.images.load(path)
    im.alpha_mode = 'CHANNEL_PACKED'
    w, h = im.size
    px = np.empty(w * h * 4, np.float32)
    im.pixels.foreach_get(px)
    bpy.data.images.remove(im)
    return px.reshape(h, w, 4)[::-1]          # first row on top


def write_png(path, a):
    a = np.clip(np.rint(a * 255), 0, 255).astype(np.uint8)
    h, w, n = a.shape
    chunk = lambda t, d: struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d))
    rows = np.concatenate([np.zeros((h, 1), np.uint8), a.reshape(h, -1)], 1).tobytes()
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, {3: 2, 4: 6}[n], 0, 0, 0)) + chunk(b"IDAT", zlib.compress(rows, 6)) + chunk(b"IEND", b""))


def sample(img, x, y):
    """Between the pixels' middles; x and y in pixels."""
    h, w = img.shape[:2]
    x, y = np.clip(x - 0.5, 0, w - 1.001), np.clip(y - 0.5, 0, h - 1.001)
    x0, y0 = x.astype(int), y.astype(int)
    fx, fy = (x - x0)[..., None].astype(np.float32), (y - y0)[..., None].astype(np.float32)
    return (img[y0, x0] * (1 - fx) + img[y0, x0 + 1] * fx) * (1 - fy) + (img[y0 + 1, x0] * (1 - fx) + img[y0 + 1, x0 + 1] * fx) * fy


def raster(P, w, h, depth=None):
    """Triangles P (n, 3, 2, in pixels) on a picture: which one covers each pixel (-1: none) and the weights of its corners.
    With a depth for each corner the greatest wins."""
    face = np.full((h, w), -1, np.int32)
    bary = np.zeros((h, w, 3), np.float32)
    top = np.full((h, w), -1e9, np.float32)
    lo = np.maximum(np.floor(P.min(1) - 0.5).astype(int), 0)
    hi = np.minimum(np.ceil(P.max(1) + 0.5).astype(int), [w - 1, h - 1])
    a, b, c = P[:, 0], P[:, 1], P[:, 2]
    det = (b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (c[:, 0] - a[:, 0]) * (b[:, 1] - a[:, 1])
    for i in np.nonzero((np.abs(det) > 1e-9) & (hi >= lo).all(1))[0]:
        x = np.arange(lo[i, 0], hi[i, 0] + 1) + 0.5
        y = (np.arange(lo[i, 1], hi[i, 1] + 1) + 0.5)[:, None]
        w1 = ((x - a[i, 0]) * (c[i, 1] - a[i, 1]) - (c[i, 0] - a[i, 0]) * (y - a[i, 1])) / det[i]
        w2 = ((b[i, 0] - a[i, 0]) * (y - a[i, 1]) - (x - a[i, 0]) * (b[i, 1] - a[i, 1])) / det[i]
        w0 = 1 - w1 - w2
        k = (w0 >= -1e-4) & (w1 >= -1e-4) & (w2 >= -1e-4)
        if not k.any():
            continue
        s = np.s_[lo[i, 1]:hi[i, 1] + 1, lo[i, 0]:hi[i, 0] + 1]
        if depth is not None:
            z = w0 * depth[i, 0] + w1 * depth[i, 1] + w2 * depth[i, 2]
            k &= z > top[s]
            top[s][k] = z[k]
        face[s][k] = i
        bary[s][k] = np.stack([w0, w1, w2], -1)[k]
    return face, bary, top


def spread(known, reach):
    """For every pixel the row and column of the nearest known one, up to about that many pixels away (itself if none)."""
    h, w = known.shape
    ys, xs = np.mgrid[0:h, 0:w].astype(np.int32)
    near = np.where(known, 0, 1 << 28).astype(np.int32)
    ny, nx = ys.copy(), xs.copy()
    step = reach
    while step:
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0), (1, 1), (-1, -1), (1, -1), (-1, 1)):
            a = np.s_[max(0, dy * step):h + min(0, dy * step), max(0, dx * step):w + min(0, dx * step)]
            b = np.s_[max(0, -dy * step):h + min(0, -dy * step), max(0, -dx * step):w + min(0, -dx * step)]
            has = near[b] < 1 << 28
            d = np.where(has, (ny[b] - ys[a]) ** 2 + (nx[b] - xs[a]) ** 2, 1 << 28)
            k = d < near[a]
            near[a] = np.where(k, d, near[a])
            ny[a], nx[a] = np.where(k, ny[b], ny[a]), np.where(k, nx[b], nx[a])
        step //= 2
    return ny, nx, near < 1 << 28


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


# ---------- the gun as it comes ----------

class Source:
    """The imported gun: closed, in its own frame (see GUNS), as triangles with their normals and texture places."""

    def __init__(self, name, g):
        self.g = g
        base = os.path.join(SRC, g["folder"], g["folder"])
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=base + ".fbx")
        ob = next(o for o in bpy.context.scene.objects if o.type == 'MESH')
        me = ob.data
        m = np.array(ob.matrix_world)
        me.calc_loop_triangles()

        def get(items, what, n, kind=np.float64):
            a = np.empty(len(items) * n, kind)
            items.foreach_get(what, a)
            return a.reshape(-1, n)
        v = get(me.vertices, "co", 3) @ m[:3, :3].T + m[:3, 3]
        nr = get(me.corner_normals, "vector", 3) @ m[:3, :3].T
        t = get(me.loop_triangles, "vertices", 3, np.int64)
        l = get(me.loop_triangles, "loops", 3, np.int64)
        uv = get(me.uv_layers.active.data, "uv", 2)
        # the muzzle is the thin end; up is Blender's z
        lo, hi = v[v[:, 1] < v[:, 1].min() + 0.01], v[v[:, 1] > v[:, 1].max() - 0.01]
        f = 1 if np.ptp(hi[:, 2]) < np.ptp(lo[:, 2]) else -1
        turn = np.array([[f * g["keep"], 0, 0], [0, 0, 1], [0, f, 0]], float)   # the kept side to +x
        v, nr = v @ turn.T * 100, nr @ turn.T
        end = v[v[:, 2] > v[:, 2].max() - 0.5]
        v[:, 1] -= (end[:, 1].min() + end[:, 1].max()) / 2
        v[:, 2] -= v[:, 2].min()
        rise = math.tan(math.radians(g["rise"]))
        v[:, 1] -= rise * (v[:, 2].max() - v[:, 2])
        nr[:, 2] -= rise * nr[:, 1]
        nr /= np.linalg.norm(nr, axis=1)[:, None]
        if np.einsum('ij,ij->i', v[t[:, 0]], np.cross(v[t[:, 1]], v[t[:, 2]])).sum() < 0:
            t, l = t[:, ::-1], l[:, ::-1]
        self.v, self.t, self.n, self.uv = v, t, nr[l], uv[l]          # normals and places by corner
        self.albedo = read_png(base + " Texture.png")[..., :3]
        self.normal = read_png(base + " Normal.png")[..., :3]
        self.mask = read_png(base + " Mask.png")
        print(f"{name}: {len(t)} triangles, {v[:, 2].max():.1f} cm")

    def section(self, z):
        """The gun cut across at z: pieces of its outline, (x, y) by (x, y)."""
        a = self.v[self.t]
        s = a[:, :, 2] - (z + 1e-5)
        out = []
        for tri, h in zip(*(q[((s > 0).any(1)) & ((s <= 0).any(1))] for q in (a, s))):
            p = [tri[i, :2] + (tri[j, :2] - tri[i, :2]) * h[i] / (h[i] - h[j]) for i, j in ((0, 1), (1, 2), (2, 0)) if (h[i] > 0) != (h[j] > 0)]
            out.append(p[:2])
        return np.array(out)

    def side_at(self, z, ys):
        """How far the kept side reaches out at each height."""
        s = self.section(z)
        out = np.full(len(ys), np.nan)
        for i, y in enumerate(ys):
            a, b = s[:, 0], s[:, 1]
            k = (a[:, 1] > y) != (b[:, 1] > y)
            if k.any():
                a, b = a[k], b[k]
                out[i] = (a[:, 0] + (b[:, 0] - a[:, 0]) * (y - a[:, 1]) / (b[:, 1] - a[:, 1])).max()
        return out


# ---------- cutting ----------

PATCHES = ("gun", "tang", "breech", "channel", "side", "notch")


def new_object(name, verts, faces, slot):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(p) for p in verts], [], [tuple(int(i) for i in f) for f in faces])
    for p in PATCHES:
        me.materials.append(bpy.data.materials.get(p) or bpy.data.materials.new(p))
    me.polygons.foreach_set("material_index", np.full(len(me.polygons), PATCHES.index(slot), np.int32))
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    return ob


def prism(points, axis, a, b, slot, name="cutter"):
    """A flat outline drawn out along an axis from a to b."""
    n = len(points)
    put = {'x': lambda p, h: (h, p[1], p[0]), 'z': lambda p, h: (p[0], p[1], h)}[axis]   # outline (z, y) or (x, y)
    verts = [put(p, a) for p in points] + [put(p, b) for p in points]
    faces = [list(range(n))[::-1], list(range(n, 2 * n))] + [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
    return new_object(name, verts, faces, slot)


def subtract(ob, cutter):
    before = len(ob.data.polygons)
    m = ob.modifiers.new("cut", 'BOOLEAN')
    m.operation, m.solver, m.object = 'DIFFERENCE', 'EXACT', cutter
    m.material_mode = 'INDEX'
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier=m.name)
    bpy.data.objects.remove(cutter)
    bm = bmesh.new(); bm.from_mesh(ob.data)
    open_edges = sum(1 for e in bm.edges if len(e.link_faces) != 2)
    bm.free()
    print(f"  cut: {before} -> {len(ob.data.polygons)} faces, {open_edges} open edges")
    if len(ob.data.polygons) < before * 0.8:       # (what becomes of a gun that is not closed)
        raise SystemExit("the cut took the gun with it")


def cut_gun(src, g):
    """The closed gun without its painted bolt and without the handle on the kept side."""
    ob = new_object("gun", src.v, src.t, "gun")
    layer = ob.data.uv_layers.new(name="old")
    # new_object may have turned faces round; they came in turned outward, so the corners are in order
    layer.data.foreach_set("uv", src.uv.reshape(-1).astype(np.float32))

    # the painted bolt behind the receiver, down to the wood
    tang = g["tang"]
    subtract(ob, prism(tang[:-1] + [(g["breech"], np.interp(g["breech"], *zip(*tang))), (g["breech"], g["over"]), (tang[0][0], g["over"])], 'x', -5, 5, "tang"))
    # a channel for the new one, and a little way into the receiver
    r = BOLT_R / g["thick"]
    half = [(r * math.sin(a), -r * math.cos(a)) for a in np.linspace(-math.pi / 2, math.pi / 2, 13)]
    subtract(ob, prism(half + [(r, g["over"]), (-r, g["over"])], 'z', tang[0][0] - 3, g["breech"], "channel"))
    ring = [(r * math.sin(a), -r * math.cos(a)) for a in np.linspace(0, 2 * math.pi, 25)[:-1]]
    subtract(ob, prism(ring, 'z', g["breech"] - 0.3, g["breech"] + 0.6, "channel"))

    # the handle: everything beyond the stock's side as it is just behind it and just before it. The wood's top falls away
    # to the back and the cut goes down with it: at fixed heights it met the top at a hair's angle and left thin steps
    # there, right before the hunter's eye (seen in the hunt, 2026-12-26)
    z0, z1, y0, y1 = g["handle"]
    top = lambda z: float(np.interp(min(z, g["breech"]), *zip(*tang)))
    down, up = np.linspace(0, 1, 28) ** 1.5, np.linspace(0, 1, 9)
    back, front = (filled(src.side_at(z, top(z) - 0.01 + (y0 - top(z) + 0.01) * down)) for z in (z0, z1))
    rows, n = [], len(down) + len(up)
    for z in [z0] + [q for q, _ in tang if z0 + 0.2 < q < g["breech"] - 0.2] + [g["breech"], z1]:
        s = min((z - z0) / (g["breech"] - z0), 1)
        over = top(z) + 0.05 + (y1 - top(z) - 0.05) * up[::-1]          # (behind the receiver there is only air up there)
        x = np.concatenate([filled(src.side_at(z1, over)[::-1])[::-1], back + (front - back) * s]) + 0.02
        x[len(up) - 1] = x[len(up)]                                    # straight up through the wood's top
        rows.append((z, x, np.concatenate([over, top(z) + (y0 - top(z)) * down])))
    verts, faces = [], []
    for z, x, y in rows:
        verts += [(a, b, z) for a, b in zip(x, y)] + [(9.0, b, z) for b in y]
    at = lambda end, far, i: end * 2 * n + far * n + i
    quad = lambda a, b, c, d: faces.extend([[a, b, c], [a, c, d]])
    for i in range(n - 1):
        for e in range(len(rows) - 1):
            quad(at(e, 0, i), at(e, 0, i + 1), at(e + 1, 0, i + 1), at(e + 1, 0, i))
            quad(at(e, 1, i), at(e + 1, 1, i), at(e + 1, 1, i + 1), at(e, 1, i + 1))
        for e in (0, len(rows) - 1):
            quad(at(e, 0, i), at(e, 0, i + 1), at(e, 1, i + 1), at(e, 1, i))
    for i in (0, n - 1):
        for e in range(len(rows) - 1):
            quad(at(e, 0, i), at(e + 1, 0, i), at(e + 1, 1, i), at(e, 1, i))
    subtract(ob, new_object("cutter", verts, faces, "side"))
    return ob


def filled(x):
    """The places without a side take that of the next one (then of the one before)."""
    x = x.copy()
    for i in range(len(x) - 2, -1, -1):
        if np.isnan(x[i]):
            x[i] = x[i + 1]
    for i in range(1, len(x)):
        if np.isnan(x[i]):
            x[i] = x[i - 1]
    return x


def halve(ob, planes):
    """Only the kept side, cut across at some places as well (seams for the texture)."""
    bm = bmesh.new(); bm.from_mesh(ob.data)
    geom = lambda: bm.verts[:] + bm.edges[:] + bm.faces[:]
    bmesh.ops.bisect_plane(bm, geom=geom(), dist=1e-5, plane_co=(0, 0, 0), plane_no=(1, 0, 0), clear_inner=True)
    for z in planes:
        bmesh.ops.bisect_plane(bm, geom=geom(), dist=1e-5, plane_co=(0, 0, z), plane_no=(0, 0, 1))
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-4, edges=bm.edges)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    # loose crumbs of the cuts
    seen, crumbs = set(), []
    for f in bm.faces:
        if f in seen:
            continue
        part, todo = [], [f]
        seen.add(f)
        while todo:
            x = todo.pop(); part.append(x)
            for e in x.edges:
                for y in e.link_faces:
                    if y not in seen:
                        seen.add(y); todo.append(y)
        area = sum(x.calc_area() for x in part)
        print(f"  piece: {len(part)} faces, {area:.1f} cm2")
        if area < 3:
            crumbs += part
    bmesh.ops.delete(bm, geom=crumbs, context='FACES')
    bm.to_mesh(ob.data); bm.free()


# ---------- the new texture ----------

def grab(ob, *layers):
    me = ob.data
    n = len(me.polygons)

    def get(items, what, w, kind):
        a = np.empty(len(items) * w, kind)
        items.foreach_get(what, a)
        return a
    v = get(me.vertices, "co", 3, np.float32).reshape(-1, 3).astype(float)
    t = get(me.loops, "vertex_index", 1, np.int32).reshape(n, 3)
    slot = get(me.polygons, "material_index", 1, np.int32)
    return (v, t, slot) + tuple(get(me.uv_layers[l].data, "uv", 2, np.float32).reshape(n, 3, 2).astype(float) for l in layers)


def islands(t, uv):
    """For each triangle the number of its piece of the texture."""
    parent = list(range(len(t)))

    def root(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i
    seen = {}
    q = np.rint(uv * 1e5).astype(int)
    for f in range(len(t)):
        for a, b in ((0, 1), (1, 2), (2, 0)):
            i, j = (a, b) if t[f, a] < t[f, b] else (b, a)
            key = (t[f, i], t[f, j], *q[f, i], *q[f, j])
            if key in seen:
                parent[root(f)] = root(seen[key])
            else:
                seen[key] = f
    return np.unique([root(i) for i in range(len(t))], return_inverse=True)[1]


def seams(g):
    """Where the texture is cut across the gun: at the ends of what is seen close by, and in its middle."""
    a, b = g["ends"]
    return [a, (a + b) / 2, b]


def lay_out(ob, g):
    """The new texture's layout: most of it for the part the hunter sees up close, less for the butt and the barrel's front."""
    me = ob.data
    layer = me.uv_layers.new(name="new")
    me.uv_layers.active = layer
    bpy.ops.object.select_all(action='DESELECT')
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.002, area_weight=0.0, correct_aspect=False, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    v, t, slot, uv = grab(ob, "new")
    z = v[t][:, :, 2].mean(1)
    zone = np.searchsorted(seams(g), z)
    piece = np.unique(islands(t, uv) * 8 + zone, return_inverse=True)[1]
    area = np.linalg.norm(np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]]), axis=1)
    for i in range(piece.max() + 1):
        k = piece == i
        at = np.average(z[k], weights=area[k] + 1e-9)
        share = 0.5 if at < g["ends"][0] else 0.62 if at > g["ends"][1] else 1.0
        c = uv[k].reshape(-1, 2).mean(0)
        uv[k] = c + (uv[k] - c) * share
    me.uv_layers["new"].data.foreach_set("uv", uv.reshape(-1).astype(np.float32))
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bm = bmesh.from_edit_mesh(me)
    lay = bm.loops.layers.uv["new"]
    for f in bm.faces:
        for l in f.loops:
            l[lay].select = True
    bmesh.update_edit_mesh(me)
    bpy.ops.uv.pack_islands(rotate=True, rotate_method='ANY', scale=True, margin_method='FRACTION', margin=0.0035, shape_method='CONCAVE')
    bpy.ops.object.mode_set(mode='OBJECT')
    v, t, slot, uv = grab(ob, "new")
    a, b, c = uv[:, 0], uv[:, 1], uv[:, 2]
    used = np.abs((b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (c[:, 0] - a[:, 0]) * (b[:, 1] - a[:, 1])).sum() / 2
    mid = (z > g["ends"][0]) & (z < g["ends"][1]) & (slot == 0)
    fine = np.sqrt(np.abs((b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (c[:, 0] - a[:, 0]) * (b[:, 1] - a[:, 1]))[mid].sum() / area[mid].sum()) * SIZE
    print(f"  texture: {len(np.unique(islands(t, uv)))} pieces, {used:.0%} used, {fine:.0f} pixels a centimetre in the middle")


def places(v):
    """Points that lie on each other count as one."""
    return np.unique(np.rint(v * 2000).astype(int), axis=0, return_inverse=True)[1].reshape(-1)


def steps(v, t, slot):
    """Where the handle was, the side stands out by a hair: the little walls of that step. For each triangle the big one
    beside it that such a wall is dressed as (-1: it is no such wall)."""
    a = v[t]
    fn = np.cross(a[:, 1] - a[:, 0], a[:, 2] - a[:, 0])
    size, long = np.linalg.norm(fn, axis=1), np.linalg.norm(a - np.roll(a, -1, 1), axis=2).max(1)
    fn = fn / np.maximum(size, 1e-12)[:, None]
    thin = size < 0.035 * long
    place, beside = places(v), {}
    for f in np.nonzero(~thin)[0]:
        for c in range(3):
            beside.setdefault(place[t[f, c]], []).append(f)
    out = np.full(len(t), -1)
    for f in np.nonzero(thin & (slot == PATCHES.index("side")))[0]:
        near = [h for c in range(3) for h in beside.get(place[t[f, c]], [])]
        if near and max(fn[h] @ fn[f] for h in near) < math.cos(math.radians(40)):
            out[f] = max(near, key=lambda i: (near.count(i), size[i]))      # best one that shares an edge
    return out


def tuck(v, t, slot, uv):
    """Those walls are thinner than a pixel; each takes the texture's place of the side beside it."""
    uv = uv.copy()
    wall = steps(v, t, slot)
    for f in np.nonzero(wall >= 0)[0]:
        h = wall[f]
        a = v[t[h]]
        e = np.stack([a[1] - a[0], a[2] - a[0]], 1)
        w = np.clip(np.linalg.lstsq(e, (v[t[f]] - a[0]).T, rcond=None)[0], 0, 1)
        w /= np.maximum(w.sum(0), 1)
        uv[f] = uv[h, 0] + (uv[h, 1:] - uv[h, 0]).T.dot(w).T
    return uv


def corner_normals(src, v, t, slot):
    """The gun's own normals where it is still itself; on the cuts, smooth over gentle bends."""
    fn = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    size = np.linalg.norm(fn, axis=1)
    fn = fn / np.maximum(size, 1e-12)[:, None]
    # round the handle that is gone the gun's own normals still bend toward it; and the steps shade like what is beside them
    z0, z1, y0, y1 = src.g["handle"]
    mid = v[t].mean(1)
    anew = (slot != 0) | ((mid[:, 2] > z0 - 2.5) & (mid[:, 2] < z1 + 2.5) & (mid[:, 1] > y0 - 0.6) & (mid[:, 1] < y1) & (fn[:, 0] > 0.7))
    step = steps(v, t, slot)
    out = np.repeat(fn[:, None], 3, 1)
    tree = BVHTree.FromPolygons([tuple(p) for p in src.v], [tuple(int(i) for i in f) for f in src.t])
    a = src.v[src.t]
    sn = np.cross(a[:, 1] - a[:, 0], a[:, 2] - a[:, 0])
    sn /= np.maximum(np.linalg.norm(sn, axis=1), 1e-12)[:, None]
    for f in np.nonzero(~anew)[0]:
        for c in range(3):
            p = v[t[f, c]] * 0.98 + mid[f] * 0.02
            _, _, i, d = tree.find_nearest(Vector(p))
            if i is None or d > 0.05 or sn[i] @ fn[f] < 0.3:
                continue
            e0, e1, q = a[i, 1] - a[i, 0], a[i, 2] - a[i, 0], v[t[f, c]] - a[i, 0]
            d00, d01, d11, d20, d21 = e0 @ e0, e0 @ e1, e1 @ e1, q @ e0, q @ e1
            den = d00 * d11 - d01 * d01
            if den < 1e-14:
                continue
            w1, w2 = (d11 * d20 - d01 * d21) / den, (d00 * d21 - d01 * d20) / den
            w = np.clip([1 - w1 - w2, w1, w2], 0, 1)
            m = (src.n[i] * w[:, None]).sum(0)
            if np.linalg.norm(m) > 1e-6:
                out[f, c] = m / np.linalg.norm(m)
    at, place = {}, places(v)
    for f in range(len(t)):
        for c in range(3):
            at.setdefault(place[t[f, c]], []).append(f)
    edge = np.zeros(place.max() + 1, bool)
    edge[place[t[anew & (step < 0)]]] = True
    for f in range(len(t)):
        for c in range(3):
            if not (anew[f] or edge[place[t[f, c]]]):      # (the gun's own side runs into the new one without a break)
                continue
            near, like = np.array(at[place[t[f, c]]]), fn[step[f] if step[f] >= 0 else f]
            if not (anew[f] or any(anew[h] and step[h] < 0 and fn[h] @ like > math.cos(math.radians(40)) for h in near)):
                continue
            near = near[(step[near] < 0) & (fn[near] @ like > math.cos(math.radians(40)))]
            m = (fn[near] * size[near][:, None]).sum(0) if len(near) else like
            if np.linalg.norm(m) > 1e-12:
                out[f, c] = m / np.linalg.norm(m)
    return out


class Side:
    """The kept side seen from straight beside it, as a picture: colour and mask, and how far out the gun reaches there.
    Whatever has to be painted anew is taken from it."""
    K, LOW, HIGH = 36, -16.0, 13.0          # pixels a centimetre; the picture's heights

    def __init__(self, src, g, v, t):
        self.g = g
        self.w, self.h = int(121 * self.K), int((self.HIGH - self.LOW) * self.K)
        seen = lambda a: raster(np.stack([a[:, :, 2] * self.K, (self.HIGH - a[:, :, 1]) * self.K], -1), self.w, self.h, a[:, :, 0])
        face, bary, _ = seen(src.v[src.t])
        known = face >= 0
        uv = (src.uv[face[known]] * bary[known][:, :, None]).sum(1)
        img = np.zeros((self.h, self.w, 7), np.float32)
        for m, s in ((src.albedo, np.s_[0:3]), (src.mask, np.s_[3:7])):
            img[known, s] = sample(m, uv[:, 0] % 1 * m.shape[1], (1 - uv[:, 1] % 1) * m.shape[0])
        # the outermost rows of pixels are half background and smears: they are taken from further in
        inner = known.copy()
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            inner &= np.roll(known, (2 * dy, 2 * dx), (0, 1))
        # (and beyond the outline each column goes on with its nearest pixel)
        rows = np.arange(self.h)[:, None]

        def nearest(known):
            above = np.maximum.accumulate(np.where(known, rows, -10 ** 6), 0)
            below = np.minimum.accumulate(np.where(known, rows, 10 ** 6)[::-1], 0)[::-1]
            return np.clip(np.where(rows - above <= below - rows, above, below), 0, self.h - 1)
        self.known = inner
        self.img = np.take_along_axis(img, nearest(inner)[..., None], 0)
        far = seen(v[t])[2]                      # (of the gun as cut: behind the handle that is gone lies the stock)
        self.out = np.take_along_axis(far, nearest(far > -1e8), 0)
        self.changed = np.zeros((self.h, self.w), np.float32)      # how much of each pixel is new paint
        self.everywhere = np.zeros((self.h, self.w), np.float32)   # the same, for paint that holds for what lies behind too
        z, y = (np.arange(self.w) + 0.5) / self.K, self.HIGH - (np.arange(self.h) + 0.5) / self.K
        self.z, self.y = np.meshgrid(z, y)
        self.under_scope = 1.9 if (g["scope"] or 0) < 6 else 2.95     # over this it is the scope and its mount

    def at(self, z, y, img=None):
        return sample(self.img if img is None else img, np.asarray(z) * self.K, (self.HIGH - np.asarray(y)) * self.K)

    def piece(self, box, z, y):
        """A clean piece of the side, back and forth along the gun."""
        z0, z1, y0, y1 = box
        fold = lambda a, n: np.abs((np.asarray(a) % (2 * n)) - n)
        return self.at(z0 + fold(z, z1 - z0), y0 + fold(y, y1 - y0))

    def steel(self, z, y):
        """The barrel's steel, calmer than it is painted: along the scope its marks would look like rings."""
        a = self.piece(self.g["steel"], z, np.asarray(y) * 0.2)
        z0, z1, y0, y1 = self.g["steel"]
        k = (self.z > z0) & (self.z < z1) & (self.y > y0) & (self.y < y1)
        plain = self.img[k].mean(0)
        return plain + (a - plain) * 0.3

    def rim(self, z0, z1, under, deep):
        """Along the upper outline (the highest one below a height) that many centimetres are painted anew from just beneath."""
        known, rows = self.known, np.arange(self.h)
        first = np.searchsorted(-self.y[:, 0], -under)
        for c in range(int(z0 * self.K), min(int(z1 * self.K), self.w)):
            tops = np.nonzero(known[first:, c] & ~known[first - 1:-1, c])[0]
            if not len(tops):
                continue
            top = first + tops[0]
            n = int(deep * self.K)
            r = rows[top:top + n]
            if not known[top:top + 2 * n, c].all():
                continue
            w = 1 - smooth(0.7, 1.0, (r - top) / n)[:, None]
            self.img[r, c] = self.img[r, c] * (1 - w) + self.img[2 * (top + n) - r, c] * w
            self.img[max(0, top - 12):top, c] = self.img[top, c]
            self.changed[r, c] = np.maximum(self.changed[r, c], w[:, 0])

    def edge(self, z0, z1, under, deep, z2, y2):
        """The same strip painted anew from a clean piece of wood that begins at z2, its top row at y2."""
        first = np.searchsorted(-self.y[:, 0], -under)
        n, row = int(deep * self.K), int((self.HIGH - y2) * self.K)
        source = self.img[row:row + n, int(z2 * self.K):int((z2 + z1 - z0) * self.K) + 1].copy()
        for i, c in enumerate(range(int(z0 * self.K), int(z1 * self.K))):
            tops = np.nonzero(self.known[first:, c] & ~self.known[first - 1:-1, c])[0]
            if not len(tops):
                continue
            top = first + tops[0]
            z = self.z[0, c]
            w = (1 - smooth(0.65, 1.0, np.arange(n) / n)) * smooth(z0, z0 + 1, z) * (1 - smooth(z1 - 1, z1, z))
            r = np.arange(top, top + n)
            self.img[r, c] = self.img[r, c] * (1 - w)[:, None] + source[:, i] * w[:, None]
            self.img[max(0, top - 24):top, c] = self.img[top, c]
            self.changed[r, c] = np.maximum(self.changed[r, c], w)

    def paint(self):
        if self.g.get("olive"):
            self.img[..., :3] = olive(self.img[..., :3])
        for what, box, *more in self.g["paint"]:
            if what in ("rim", "edge"):
                getattr(self, what)(*box)
                continue
            z0, z1, y0, y1 = box
            if y0 is None:                       # all the steel above the wood
                y0 = np.interp(self.z, *zip(*self.g["edge"])) + 0.05
            soft_z, soft_y = (min(1.0, (z1 - z0) / 5), 0.25) if what == "copy" else (0.12, 0.12)
            w = smooth(z0, z0 + soft_z, self.z) * (1 - smooth(z1 - soft_z, z1, self.z)) * smooth(y0, y0 + soft_y, self.y) * (1 - smooth(y1 - soft_y, y1, self.y))
            k = w > 0
            if what == "copy":
                a0, a1, b0, b1 = more[0]
                new = self.at(a0 + (self.z[k] - z0) / (z1 - z0) * (a1 - a0), b0 + (self.y[k] - y0) / (y1 - y0) * (b1 - b0))
            else:
                new = self.steel(self.z[k], self.y[k])
                if more:
                    new[:, :3] *= more[0]
                if what == "brass":
                    light = new[:, :3].mean(1, keepdims=True) / new[:, :3].mean()
                    new[:, :3] = np.clip(np.array([0.50, 0.38, 0.19]) * (0.75 + 0.25 * light), 0, 1)
                    new[:, 3], new[:, 6] = 1.0, 0.62
                self.everywhere[k] = np.maximum(self.everywhere[k], w[k])
            self.img[k] = self.img[k] * (1 - w[k][:, None]) + new * w[k][:, None]
            self.changed[k] = np.maximum(self.changed[k], w[k])


def olive(a):
    """The bright green of the grip's tape as olive drab; other colours stay."""
    green = smooth(1.04, 1.16, a[..., 1] / np.maximum(np.maximum(a[..., 0], a[..., 2]), 0.02))[..., None]
    light = a.mean(-1, keepdims=True)
    return a * (1 - green) + light * np.array([1.02, 0.98, 0.62], np.float32) * 0.92 * green


def shoulders(src, g):
    """The upper and the lower edge of the stock's side all along it: where its outline has turned halfway to the top or
    to the underside. Returns z, upper x and y, lower x and y."""
    out = []
    tang = np.array(g["tang"])
    edge = np.array(g["edge"])
    for z in np.arange(0.4, 119, 0.4):
        s = src.section(z).reshape(-1, 2)
        top = np.interp(z, edge[:, 0], edge[:, 1]) + 0.1 if z > g["breech"] else np.interp(z, tang[:, 0], tang[:, 1]) + 0.1 if z > tang[1, 0] else g["over"]
        s = s[(s[:, 0] > 0) & (s[:, 1] < top)]
        if len(s) < 3:
            continue
        s = s[s[:, 0] > 0.5 * s[:, 0].max()]
        out.append((z, *s[np.argmax(s[:, 0] + s[:, 1])], *s[np.argmax(s[:, 0] - s[:, 1])]))
    out = np.array(out)
    for c in range(1, 5):          # a stud or a screw is no edge
        pad = np.pad(out[:, c], 3, mode='edge')
        out[:, c] = np.median(np.stack([pad[i:i + len(out)] for i in range(7)]), 0)
    return out.T


def frames(P, uv, n):
    """For triangles the directions in space of the texture's right and up."""
    e1, e2 = P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]
    d1, d2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
    det = d1[:, 0] * d2[:, 1] - d2[:, 0] * d1[:, 1]
    det = np.where(np.abs(det) < 1e-14, 1e-14, det)[:, None]
    return (e1 * d2[:, 1:2] - e2 * d1[:, 1:2]) / det, (e2 * d1[:, 0:1] - e1 * d2[:, 0:1]) / det


def square(t, b, n):
    """Right and up at right angles to the normal n and to each other."""
    unit = lambda a: a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-12)
    t = unit(t - n * (t * n).sum(-1, keepdims=True))
    b = b - n * (b * n).sum(-1, keepdims=True)
    return t, unit(b - t * (b * t).sum(-1, keepdims=True))


def bake(src, g, v, t, slot, old, new, normals):
    """The three maps on the new layout."""
    side = Side(src, g, v, t)
    side.paint()
    size = SIZE * FINE
    spot = np.stack([new[:, :, 0] * size, (1 - new[:, :, 1]) * size], -1)
    face, bary, _ = raster(spot, size, size)
    # slivers thinner than a pixel get the free ones along them, or they would show as dark hairs
    long = np.linalg.norm(spot - np.roll(spot, -1, 1), axis=2)
    for i in np.nonzero(np.bincount(face[face >= 0], minlength=len(t)) < long.max(1))[0]:
        j = long[i].argmax()
        for a in np.arange(0.5, long[i, j] + 1) / (int(long[i, j]) + 1):
            w = np.full(3, 0.1)
            w[j] += 0.7 * (1 - a); w[(j + 1) % 3] += 0.7 * a
            px, py = np.clip(w @ spot[i], 0, size - 1).astype(int)
            if face[py, px] < 0:
                face[py, px], bary[py, px] = i, w
    known = face >= 0
    f, w = face[known], bary[known][:, :, None].astype(float)
    p, n = (v[t][f] * w).sum(1), (normals[f] * w).sum(1)
    n /= np.maximum(np.linalg.norm(n, axis=1), 1e-9)[:, None]
    x, y, z = p.T
    kind = slot[f]
    is_gun, is_tang, is_channel, is_side = (kind == PATCHES.index(a) for a in ("gun", "tang", "channel", "side"))
    uv = (old[f] * w).sum(1)
    pick = lambda m: sample(m, uv[:, 0] % 1 * m.shape[1], (1 - uv[:, 1] % 1) * m.shape[0])
    paint = np.concatenate([pick(src.albedo), pick(src.mask)], 1)
    if g.get("olive"):
        paint[:, :3] = olive(paint[:, :3])
    own = np.ones(len(f))                    # how much of the gun's own relief stays

    def put(w, of):
        """New paint with that much weight; of gives it for some of the places."""
        w = np.broadcast_to(np.asarray(w, float), own.shape)
        k = np.nonzero(w > 0.004)[0]
        a = w[k][:, None]
        paint[k] = paint[k] * (1 - a) + of(k) * a
        own[k] *= 1 - w[k]

    # new paint on what is seen from the side
    one = lambda img: side.at(z, y, img[..., None])[:, 0]
    seen = smooth(0.2, 0.45, n[:, 0]) * (np.abs(one(side.out) - x) < 0.15)
    straight = lambda k: side.at(z[k], y[k])
    put(one(side.changed) * seen, straight)

    # tops and undersides: the side's paint folded over the edge
    edge = np.interp(z, *zip(*g["edge"]))
    up = n[:, 1] > 0
    turned = (1 - smooth(0.5, 0.78, n[:, 0])) * (np.abs(n[:, 1]) > np.abs(n[:, 2])) * is_gun
    is_scope = (y > side.under_scope) & (g["scope"] is not None)
    is_steel = ~is_scope & (z > g["breech"] - 0.1) & (y > edge)
    axis = np.where(is_scope, g["scope"] or 0, 0)
    round_y = axis + np.where(up, 1, -1) * np.minimum(np.abs(x), np.where(is_scope, 1.6, 0.75))
    round_y = np.where(is_steel, np.maximum(round_y, np.minimum(edge + 0.35, 0.2)), round_y)
    put(turned * (is_scope | is_steel), lambda k: side.at(z[k], round_y[k]))
    sz, ux, uy, lx, ly = shoulders(src, g)
    ux, uy, lx, ly = (np.interp(z, sz, a) for a in (ux, uy, lx, ly))
    in_up, in_down = np.maximum(ux - x, 0), np.maximum(lx - x, 0)

    def top(k):
        """The stock's top: its side's paint over the edge, and soon plain wood (there may be checkering just below it)."""
        d = in_up[k]
        near = side.at(z[k], uy[k] - g.get("fold", 0.4) * d - g["over_edge"] * smooth(0, 0.5, d))
        if "wood" not in g:
            return near
        a = smooth(0.1, 0.7, d)[:, None]
        return near * (1 - a) + side.piece(g["wood"], z[k], x[k]) * a
    put(turned * (~is_scope & ~is_steel & up & (y > uy - 1.2)), top)
    put(turned * (~is_scope & ~is_steel & ~up & (y < ly + 1.2) & (y > ly - 1.0) & (x < lx + 0.3) & (z < 88)),
        lambda k: side.at(z[k], ly[k] + 0.5 * in_down[k] + g["under"] * smooth(0, 0.5, in_down[k])))
    if "hole" in g:                          # inside it: wood, darker toward the middle
        z0, z1, y0, y1 = g["hole"]
        inside = is_gun & (z > z0) & (z < z1) & (y > y0) & (y < y1) & (y < uy - 0.9)
        put(inside * (1 - smooth(0.45, 0.7, n[:, 0])), lambda k: side.piece(g["wood"], z[k], x[k] * 1.3) * np.append(np.ones(3) * 0.8, np.ones(4)))
        paint[inside, :3] *= (0.62 + 0.38 * smooth(0.2, 1.8, x[inside]))[:, None]
    # paint that holds for a whole part, whichever way it faces
    put(one(side.everywhere) * is_gun, straight)

    # the maps' relief is coarse on steel: a third of it is enough. On top of the wrist it is that of the bolt that is gone.
    own *= 1 - 0.67 * ((is_scope | is_steel) & is_gun)
    own *= 1 - smooth(0.2, 0.5, n[:, 1]) * (is_gun & (z > g["tang"][0][0] - 6) & (z < g["breech"]) & (y < side.under_scope))
    # the glass of the eyepiece
    lens = np.zeros(len(f))
    if g["scope"] is not None:
        rear, r = g["lens"]
        ring = np.hypot(x, y - g["scope"]) / r

        def glass(k):
            shade = 1.5 - 1.1 * smooth(0.2, 1.0, ring[k]) + 0.5 * (y[k] - g["scope"]) / r
            return np.concatenate([np.array([0.045, 0.065, 0.085]) * shade[:, None], np.tile([0, 1, 0, 0.93], (len(k), 1))], 1)
        lens = (n[:, 2] < -0.6) * (z < rear) * (1 - smooth(0.93, 1.0, ring))
        put(lens, glass)

    # the cuts: the stock's side, its top behind the receiver with a steel rim round the channel (which runs on over the
    # gun's own faces where the channel ends), the receiver's end
    steel = lambda k: side.steel(z[k], x[k])
    rim = BOLT_R / g["thick"]
    put(is_side, straight)
    flat = is_tang & (n[:, 1] > 0.5)
    put(flat, top)
    low = lambda a: np.minimum(np.interp(a, *zip(*g["tang"])), 0)
    rimmed = flat | (is_gun & (n[:, 1] > 0.5) & (z < g["breech"]) & (np.abs(y - np.interp(z, *zip(*g["tang"]))) < 0.15))
    k = np.nonzero(rimmed)[0]
    off = np.full(len(f), 9.0)
    for d in np.linspace(-0.32, 0.32, 41):
        half = rim ** 2 - low(z[k] + d) ** 2
        off[k] = np.minimum(off[k], np.where(half > 0, np.hypot(np.maximum(x[k] - np.sqrt(np.maximum(half, 0)), 0), d), 9))
    put(rimmed * (1 - smooth(0.20, 0.27, off)), steel)
    end = is_tang & ~flat
    put(end, steel)
    paint[end, :3] *= (0.45 + 0.55 * smooth(1.0, 1.5, np.hypot(x, y)[end] / rim))[:, None]
    put(is_channel, steel)
    paint[is_channel, :3] *= np.where(z > g["breech"] - 0.02, 0.12, 0.6)[is_channel, None]

    # normals: the gun's own map, from its old layout's directions to the new one's
    P = v[t]
    unit = lambda a: a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-12)
    old_t, old_b = (a[f] for a in frames(P, old, n))
    new_t, new_b = (a[f] for a in frames(P, new, n))
    ot, ob_ = square(old_t, old_b, n)
    nt, nb = square(new_t, new_b, n)
    m = pick(src.normal) * 2 - 1
    s = unit(ot * m[:, 0:1] + ob_ * m[:, 1:2] + n * np.maximum(m[:, 2:3], 0.05))
    s = unit(s * own[:, None] + n * (1 - own[:, None]))
    # (the eyepiece's glass is one even lens, whatever the faces under it do)
    round_ = unit(np.stack([0.22 * x, 0.22 * (y - (g["scope"] or 0)), np.full(len(f), -1.5)], 1))
    s = unit(s * (1 - lens[:, None]) + round_ * lens[:, None])
    local = np.stack([(s * nt).sum(1), (s * nb).sum(1), np.maximum((s * n).sum(1), 0.05)], 1)

    # a tile of dark wood for the notch, where the sheet is empty: the first place with room for it
    room = TILE + 8 * FINE
    count = np.cumsum(np.cumsum(np.pad(known, ((1, 0), (1, 0))).astype(np.int32), 0), 1)
    free = np.argwhere(count[room:, room:] - count[:-room, room:] - count[room:, :-room] + count[:-room, :-room] == 0)
    if not len(free):
        raise SystemExit("no room for the notch's tile")
    row, col = free[0] + 4 * FINE
    ty, tx = np.mgrid[0:TILE, 0:TILE] / TILE
    tile = side.at(g["breech"] + 4 + tx * 2.4, -1.5 - ty * 2.4) * np.array([0.42, 0.42, 0.42, 0, 0.7, 0, 0.6])
    f0 = len(paint)
    paint = np.concatenate([paint, tile.reshape(-1, 7)])
    local = np.concatenate([local, np.tile([0, 0, 1.0], (TILE * TILE, 1))])
    order = np.zeros((size, size), np.int64)
    order[known] = np.arange(f0)
    order[row:row + TILE, col:col + TILE] = f0 + np.arange(TILE * TILE).reshape(TILE, TILE)
    known[row:row + TILE, col:col + TILE] = True

    maps = []
    ny, nx, filled = spread(known, 8)
    for a, back in ((paint[:, :3], None), (local * 0.5 + 0.5, (0.5, 0.5, 1.0)), (paint[:, 3:7], None)):
        img = np.zeros((size, size, a.shape[1]), np.float32)
        img[known] = a[order[known]]
        img = img[ny, nx]
        img[~filled] = back if back is not None else a.mean(0)
        maps.append(img.reshape(SIZE, FINE, SIZE, FINE, -1).mean((1, 3)))
    maps[1] = unit(maps[1] * 2 - 1) * 0.5 + 0.5
    return maps, side, (col / size, 1 - (row + TILE) / size, TILE / size)


# ---------- the whole gun ----------

def assemble(name, g, v, t, uv, normals, tile):
    """Both halves, sized for the rig and in its place, with the notch on the right; saved as FP_<name>.fbx."""
    scale = np.array([g["thick"], g["thick"], g["long"]])
    v = v * scale + [0, AXIS_Y, BREECH_Z - g["breech"] * g["long"]]
    n = normals / scale
    middle = np.abs(v[:, 0]) < 0.004
    v[middle, 0] = 0
    n[middle[t]] *= [0, 1, 1]
    n /= np.maximum(np.linalg.norm(n, axis=2), 1e-9)[..., None]
    whole = ~middle[t].all(1)                      # (slivers that now lie flat in the middle would be there twice)
    t, uv, n = t[whole], uv[whole], n[whole]
    # the other half has the points of the middle in common with this one, so the gun is closed
    flip = np.array([-1.0, 1, 1])
    twin = np.where(middle, np.arange(len(v)), np.arange(len(v)) + len(v))
    v = np.concatenate([v, v * flip])
    t = np.concatenate([t, twin[t][:, ::-1]])
    uv = np.concatenate([uv, uv[:, ::-1]])
    n = np.concatenate([n, (n * flip)[:, ::-1]])

    used, t = np.unique(t, return_inverse=True)
    v, t = v[used], t.reshape(-1, 3)
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(p) for p in v], [], [tuple(int(i) for i in f) for f in t])
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    for p in PATCHES:
        me.materials.append(bpy.data.materials.get(p) or bpy.data.materials.new(p))
    # the normals ride along as texture places while the notch is cut
    for layer, a in (("new", uv), ("nxy", n[:, :, :2]), ("nz", np.stack([n[:, :, 2]] * 2, -1))):
        me.uv_layers.new(name=layer).data.foreach_set("uv", a.reshape(-1).astype(np.float32))
    before = len(t)
    subtract(ob, prism(NOTCH, 'z', NOTCH_Z, BREECH_Z - 0.001, "notch"))
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    v, t, slot, uv, nxy, nz = grab(ob, "new", "nxy", "nz")
    fn = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    fn /= np.maximum(np.linalg.norm(fn, axis=1), 1e-12)[:, None]
    n = np.concatenate([nxy, nz[:, :, :1]], 2)
    n /= np.maximum(np.linalg.norm(n, axis=2), 1e-9)[..., None]
    k = slot == PATCHES.index("notch")
    n[k] = fn[k][:, None]
    slope = np.abs(fn[k][:, 2]) < 0.7                       # its floor and its inner side; the others are walls across the gun
    at = v[t[k]]
    flat = np.where(slope[:, None, None], np.stack([at[:, :, 2] - NOTCH_Z, at[:, :, 1] + 0.1], -1), np.stack([at[:, :, 0] - 0.7, at[:, :, 1] + 0.1], -1))
    uv[k] = np.array(tile[:2]) + np.clip(flat / 4.0, 0.03, 0.97) * tile[2]
    print(f"  whole: {before} triangles, {len(t)} with the notch, box {v.min(0).round(1)} to {v.max(0).round(1)} cm")

    # out: from the rig's frame (x right, y up, z ahead, left-handed) to Blender's, so that Unity brings it back to the same
    out = bpy.data.meshes.new(name)
    out.from_pydata([(-p[0] / 100, -p[2] / 100, p[1] / 100) for p in v], [], [tuple(int(i) for i in f[::-1]) for f in t])
    out.uv_layers.new(name="UVMap").data.foreach_set("uv", uv[:, ::-1].reshape(-1).astype(np.float32))
    out.materials.append(bpy.data.materials.new(name))
    out.shade_smooth()
    m = n[:, ::-1].reshape(-1, 3)
    out.normals_split_custom_set([(-a[0], -a[2], a[1]) for a in m])
    whole = bpy.data.objects.new(name, out)
    bpy.context.scene.collection.objects.link(whole)
    bpy.ops.object.select_all(action='DESELECT')
    whole.select_set(True)
    bpy.context.view_layer.objects.active = whole
    path = os.path.join(OUT, name, "Model", f"FP_{name}.fbx")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, use_mesh_modifiers=False, mesh_smooth_type='OFF',
                             bake_anim=False, add_leaf_bones=False, path_mode='STRIP', embed_textures=False)
    print("  wrote", os.path.basename(path))
    return v, t, uv, n


def main():
    names = [a for a in (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []) if a in GUNS] or list(GUNS)
    for name in names:
        start, g = time.time(), GUNS[name]
        src = Source(name, g)
        ob = cut_gun(src, g)
        halve(ob, seams(g))
        lay_out(ob, g)
        v, t, slot, old, new = grab(ob, "old", "new")
        normals = corner_normals(src, v, t, slot)
        maps, _, tile = bake(src, g, v, t, slot, old, new, normals)
        for a, what in zip(maps, ("Albedo", "Normal", "Mask")):
            write_png(os.path.join(OUT, name, "Textures", f"T_{name}_{what}.png"), a)
        assemble(name, g, v, t, tuck(v, t, slot, new), normals, tile)
        print(f"  {time.time() - start:.0f} s")


if __name__ == "__main__":
    main()
