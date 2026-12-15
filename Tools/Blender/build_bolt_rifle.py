"""
The bolt-action rifle's first-person model (login ladder day 7, owner 2026-12-15).

Takes the HQ FPS Weapons hunting rifle's rig (arms, skeleton and all its clips: draw, idle, fire with the bolt
cycle, reloads) and puts a new rifle on it: the Sketchfab "Remington Model 700 BDL" by haoliu95 (CC BY 4.0),
with its maker marks painted out and no maker named in the game. The new rifle is lined up on the old one so the
clips drive it: its bolt rides the old bolt's bone (same axis, handle where the hand grabs it), its trigger the
trigger bone, everything else the weapon bone. The old rifle's stripper clip and cartridges stay (the reloads
move them). The result is an FBX with the skeleton and the new meshes; the Unity builder binds them onto the original rig.

Run:  blender -b --factory-startup --python Tools/Blender/build_bolt_rifle.py -- [--check out.png]
"""
import bpy, bmesh, sys, math, os
from mathutils import Vector, Matrix

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
FP = os.path.join(ROOT, "Assets/_Game/Art/Weapons/HuntingRifle/Model/FP_HuntingRifle.fbx")
SRC = os.path.join(ROOT, "SourceAssets/Downloads/Sketchfab/BoltRifle")
OBJ = os.path.join(SRC, "source/r700_bdl.obj")
OUT_DIR = os.path.join(ROOT, "Assets/_Game/Art/Weapons/BoltRifle/Model")
OUT = os.path.join(OUT_DIR, "FP_BoltRifle.fbx")

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
CHECK = args[args.index("--check") + 1] if "--check" in args else None
# the login ladder's day 7 picture: the new rifle rendered with its textures (the image generator will not draw guns)
ICON = os.path.join(ROOT, "SourceAssets/Generated/Images/UI/Icons/I_Rifle_render.png")
TEX = os.path.join(ROOT, "Assets/_Game/Art/Weapons/BoltRifle/Textures")

# the source model's units to metres: 9.64 units long, a 24-inch-barrel rifle of about 1.06 m
SCALE = 0.11


def bbox(pts):
    return (Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))),
            Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts))))


def loose_parts(bm):
    bm.verts.ensure_lookup_table()
    seen, parts = set(), []
    for v in bm.verts:
        if v.index in seen:
            continue
        stack, comp = [v], []
        seen.add(v.index)
        while stack:
            x = stack.pop()
            comp.append(x)
            for e in x.link_edges:
                y = e.other_vert(x)
                if y.index not in seen:
                    seen.add(y.index)
                    stack.append(y)
        parts.append(comp)
    return parts


def old_groups(obj):
    out = {}
    for v in obj.data.vertices:
        if v.groups:
            g = max(v.groups, key=lambda g: g.weight)
            out.setdefault(obj.vertex_groups[g.group].name, []).append(obj.matrix_world @ v.co)
    return out


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FP)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
old = bpy.data.objects["HuntingRifle"]
og = old_groups(old)

# ---- the old rifle's landmarks (rest pose, metres) ----
bolt_bone = arm.data.bones["Bolt1"]
axis_rear = arm.matrix_world @ bolt_bone.head_local          # the bolt bone's head: the rear of the bolt, on its axis
old_bolt = og["Bolt1"]
knob_x = min(p.x for p in old_bolt)                          # the handle sticks out to -x (the right of a rifle aiming at -y)
knob = sum((p for p in old_bolt if p.x < knob_x + 0.012), Vector()) / len([p for p in old_bolt if p.x < knob_x + 0.012])
old_trigger = sum(og["Trigger"], Vector()) / len(og["Trigger"])
print("OLD axis rear", tuple(round(c, 4) for c in axis_rear), "knob", tuple(round(c, 4) for c in knob), "trigger", tuple(round(c, 4) for c in old_trigger))

# ---- the new rifle, in its own units, turned to aim at -y like the old one ----
before = set(bpy.data.objects)
bpy.ops.wm.obj_import(filepath=OBJ)
new_objs = [o for o in bpy.data.objects if o not in before]
for o in new_objs:
    o.select_set(True)
bpy.context.view_layer.objects.active = new_objs[0]
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
turn = Matrix.Rotation(math.pi, 4, 'Z') @ Matrix.Scale(SCALE, 4)
for o in new_objs:
    o.data.transform(turn)
body = next(o for o in new_objs if o.name.startswith("remington"))
scope = next(o for o in new_objs if o.name.startswith("simmons"))
mag = next(o for o in new_objs if o.name.startswith("5rnd"))
bullets = next(o for o in new_objs if o.name.startswith("308"))

# the body's loose parts, sorted out by where they are (after the turn: muzzle at -y, handle at -x)
bm = bmesh.new(); bm.from_mesh(body.data)
parts = loose_parts(bm)
info = []
for c in parts:
    mn, mx = bbox([v.co for v in c])
    info.append((c, mn, mx))
bm.free()

# ---- the bolt, closed ----
# The model shows the bolt open: lifted 90 degrees (the handle up and to the right) and drawn back 10.9 cm. Closed, its
# face sits at the front of the receiver and the handle points down and to the right, as on the old rifle.
AXIS_X, AXIS_Z = 0.0, 0.0673          # the bolt body's axis (it spans z 0.0588..0.0758)
BOLT_FORWARD = -0.109                 # bolt face from y 0.151 to the receiver's front at 0.042
AXIS_R = 0.0135                       # parts wholly within this of the axis (and behind y 0.148) are the bolt's


def is_bolt(mn, mx, c):
    if mn.y < 0.148:
        return False
    if mn.x < -0.03 and mn.y > 0.25:  # the handle
        return True
    return all(math.hypot(v.co.x - AXIS_X, v.co.z - AXIS_Z) <= AXIS_R for v in c)


def split(obj, test, name):
    """Moves the loose parts that pass test into a new object."""
    bm = bmesh.new(); bm.from_mesh(obj.data)
    picked = set()
    for c in loose_parts(bm):
        mn, mx = bbox([v.co for v in c])
        if test(mn, mx, c):
            picked.update(v.index for v in c)
    bm.free()
    for v in obj.data.vertices:
        v.select = v.index in picked
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True); bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_mode(type='VERT')
    bpy.ops.object.mode_set(mode='OBJECT')
    for v in obj.data.vertices:
        v.select = v.index in picked
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.separate(type='SELECTED'); bpy.ops.object.mode_set(mode='OBJECT')
    out = next(o for o in bpy.context.selected_objects if o is not obj)
    out.name = name
    print("split", name, len(picked), "verts")
    return out


bolt = split(body, is_bolt, "NewBolt")
close = (Matrix.Translation((AXIS_X, BOLT_FORWARD, AXIS_Z)) @ Matrix.Rotation(math.radians(-90), 4, 'Y')
         @ Matrix.Translation((-AXIS_X, 0, -AXIS_Z)))
bolt.data.transform(close)

# ---- lined up on the old rifle: the same bolt axis, the handle's knob where the hand takes it ----
hx = min(v.co.x for v in bolt.data.vertices)
knob_pts = [v.co for v in bolt.data.vertices if v.co.x < hx + 0.012]
new_knob = sum(knob_pts, Vector()) / len(knob_pts)
move = Matrix.Translation((axis_rear.x - AXIS_X, knob.y - new_knob.y, axis_rear.z - AXIS_Z))
for o in (body, bolt, scope, mag):
    o.data.transform(move)
print("NEW knob", tuple(round(c, 4) for c in (move @ new_knob)))
bpy.data.objects.remove(bullets)

if CHECK:
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.light = 'STUDIO'; scene.display.shading.color_type = 'OBJECT'
    scene.render.resolution_x, scene.render.resolution_y = 1600, 900
    for o in bpy.data.objects:
        if o.type == 'MESH':
            o.hide_render = o.name.startswith("Arm") or o.name == "HuntingRifle_Clip"
    arm.data.pose_position = 'REST'
    old.color = (0.9, 0.2, 0.2, 1); bolt.color = (0.2, 0.5, 1, 1)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scene.collection.objects.link(cam); scene.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = 0.6
    cam.location = (-1, -0.3, 1.33); cam.rotation_euler = (math.radians(90), 0, math.radians(-90))
    scene.render.filepath = CHECK
    bpy.ops.render.render(write_still=True)
    sys.exit(0)

# ---- the old rifle's body goes; its stripper clip and cartridges stay for the reloads ----
keep = {"Magazine", "Bullet1", "Bullet2"}
bm = bmesh.new(); bm.from_mesh(old.data)
deform = bm.verts.layers.deform.verify()
names = {g.index: g.name for g in old.vertex_groups}
drop = [v for v in bm.verts if not v[deform] or names[max(v[deform].items(), key=lambda kv: kv[1])[0]] not in keep]
bmesh.ops.delete(bm, geom=drop, context='VERTS')
bm.to_mesh(old.data); bm.free()
old.name = "RifleClip"
print("old rifle kept", len(old.data.vertices), "verts (clip and cartridges)")

# ---- fewer triangles: the gun is small on screen (budget with arms 12k to 20k; Unity also trims what is never seen) ----
def decimate(o, ratio):
    before = sum(len(p.vertices) - 2 for p in o.data.polygons)
    m = o.modifiers.new("dec", 'DECIMATE'); m.ratio = ratio; m.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.modifier_apply(modifier=m.name)
    print("decimate", o.name, before, "->", sum(len(p.vertices) - 2 for p in o.data.polygons))
decimate(body, 0.32)
decimate(scope, 0.22)
decimate(mag, 0.3)
decimate(bolt, 0.5)

# ---- one skinned mesh on the old rig: the bolt on Bolt1, everything else on the weapon bone ----
for o, bone in ((body, "Weapon"), (scope, "Weapon"), (mag, "Weapon"), (bolt, "Bolt1")):
    g = o.vertex_groups.new(name=bone)
    g.add([v.index for v in o.data.vertices], 1.0, 'REPLACE')
from collections import Counter
bpy.ops.object.select_all(action='DESELECT')
for o in (body, scope, mag, bolt):
    o.select_set(True)
bpy.context.view_layer.objects.active = body
bpy.ops.object.join()
rifle = body
rifle.name = rifle.data.name = "BoltRifle"
# material slots by name, in a fixed order: the rifle, the scope, the magazine
order = ["r700", "scope", "mag"]
mats = {m.name.split(".")[0]: m for m in rifle.data.materials}
remap = {i: order.index(m.name.split(".")[0]) for i, m in enumerate(rifle.data.materials)}
slots = [remap[p.material_index] for p in rifle.data.polygons]
rifle.data.materials.clear()   # this puts every face back on slot 0: set them again after
for n in order:
    m = mats[n]; m.name = "BoltRifle_" + n
    rifle.data.materials.append(m)
rifle.data.polygons.foreach_set("material_index", slots)
rifle.data.update()
print("SLOTS rifle", dict(Counter(p.material_index for p in rifle.data.polygons)))
rifle.parent = arm
mod = rifle.modifiers.new("Armature", 'ARMATURE'); mod.object = arm
bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))
print("rifle", sum(len(p.vertices) - 2 for p in rifle.data.polygons), "triangles")

# the old file's stray "HuntingRifle_Clip" (a mesh left at the rig's feet, never seen) is not carried over
if "HuntingRifle_Clip" in bpy.data.objects:
    bpy.data.objects.remove(bpy.data.objects["HuntingRifle_Clip"])


def render_icon():
    """The rifle alone, three-quarter view from its right, flat-lit colour maps on a clear background."""
    scene = bpy.context.scene
    arm.data.pose_position = 'REST'
    for o in bpy.data.objects:
        if o.type == 'MESH':
            o.hide_render = o is not rifle
    for m in rifle.data.materials:
        key = m.name.split("_", 1)[1]
        tex = {"r700": "T_BoltRifle", "scope": "T_BoltRifleScope", "mag": "T_BoltRifleMag"}[key]
        m.use_nodes = True
        nt = m.node_tree; nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial"); bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        img = nt.nodes.new("ShaderNodeTexImage"); img.image = bpy.data.images.load(os.path.join(TEX, tex + "_Albedo.png"))
        nt.links.new(img.outputs["Color"], bsdf.inputs["Base Color"]); nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.display.shading.light = 'STUDIO'; scene.display.shading.color_type = 'TEXTURE'
    scene.display.shading.show_cavity = True; scene.display.shading.cavity_type = 'BOTH'
    scene.render.film_transparent = True
    scene.render.resolution_x, scene.render.resolution_y = 1600, 900
    scene.view_settings.view_transform = 'Standard'
    cam = bpy.data.objects.new("icon_cam", bpy.data.cameras.new("icon_cam")); scene.collection.objects.link(cam); scene.camera = cam
    cam.data.lens = 120
    centre = Vector((0.0, -0.33, 1.33))
    eye = centre + Vector((-2.6, 0.9, 0.75))       # from the right, a little behind and above
    cam.location = eye
    cam.rotation_euler = (centre - eye).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = ICON
    bpy.ops.render.render(write_still=True)
    print("ICON", ICON)


if "--icon" in args:
    render_icon()
    sys.exit(0)

# ---- export: the skeleton and the two new meshes only ----
# No clips: Blender's FBX round trip changes some of them (fire, reloads, draw). Unity binds these meshes onto the
# original rig (FP_HuntingRifle.fbx), bone by bone, and its untouched clips drive them.
os.makedirs(OUT_DIR, exist_ok=True)
for a in bpy.data.actions:
    bpy.data.actions.remove(a)
arm.animation_data_clear()
arm.data.pose_position = 'REST'
bpy.ops.object.select_all(action='DESELECT')
for o in (arm, rifle, old):
    o.select_set(True)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False,
                         bake_anim=False, use_armature_deform_only=False, mesh_smooth_type='FACE',
                         path_mode='STRIP', embed_textures=False)
print("WROTE", OUT)
