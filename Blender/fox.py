"""Fox for the Crystals game: one fused body, baked fur textures, skeleton, Idle / Run / Win.
blender -b --factory-startup -P fox.py -- <output folder>
Front is -Y, up is Z, metres."""
import math
import sys
from pathlib import Path

import bpy
import numpy as np
import openvdb
from mathutils import Matrix, Quaternion, Vector, noise

OUT = Path(sys.argv[sys.argv.index("--") + 1])
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 30

# ---------- shape: distance fields melted together ----------
VOX = 0.0105
LO, HI = np.array([-0.46, -1.10, -0.04]), np.array([0.46, 1.50, 1.74])
axes = [np.arange(LO[i], HI[i], VOX, dtype=np.float32) for i in range(3)]
X, Y, Z = np.meshgrid(*axes, indexing="ij")
AX = np.abs(X)          # the fox is mirrored


def ellipsoid(c, r, tilt=0.0):
    x, y, z = AX - c[0], Y - c[1], Z - c[2]
    if tilt:
        s, k = math.sin(tilt), math.cos(tilt)
        y, z = y * k + z * s, -y * s + z * k
    a = np.sqrt((x / r[0]) ** 2 + (y / r[1]) ** 2 + (z / r[2]) ** 2)
    b = np.sqrt((x / r[0] ** 2) ** 2 + (y / r[1] ** 2) ** 2 + (z / r[2] ** 2) ** 2)
    return a * (a - 1) / np.maximum(b, 1e-6)


def limb(a, b, ra, rb, flat=1.0):
    """Cone with round ends; flat > 1 squeezes it front to back."""
    p = np.stack([AX - a[0], (Y - a[1]) * flat, Z - a[2]])
    d = np.array([b[0] - a[0], (b[1] - a[1]) * flat, b[2] - a[2]], dtype=np.float32)
    t = np.clip(np.tensordot(d, p, 1) / d.dot(d), 0, 1)
    return np.sqrt(((p - d[:, None, None, None] * t) ** 2).sum(0)) - (ra + (rb - ra) * t)


def melt(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)


body = limb((0, -0.27, 0.72), (0, 0.30, 0.72), 0.235, 0.205)
body = melt(body, ellipsoid((0, -0.40, 0.68), (0.19, 0.17, 0.25), 0.25), 0.08)          # chest fluff
body = melt(body, limb((0, -0.36, 0.84), (0, -0.50, 1.04), 0.185, 0.17), 0.09)          # neck
head = ellipsoid((0, -0.57, 1.16), (0.275, 0.245, 0.215))
head = melt(head, limb((0.15, -0.60, 1.08), (0.335, -0.50, 1.00), 0.115, 0.018), 0.07)  # cheek fluff
head = melt(head, limb((0, -0.72, 1.085), (0, -0.955, 1.045), 0.125, 0.048), 0.09)      # muzzle
head = melt(head, limb((0.10, -0.74, 1.20), (0.12, -0.66, 1.24), 0.05, 0.05), 0.07)     # brow
ear = limb((0.155, -0.535, 1.30), (0.235, -0.50, 1.63), 0.115, 0.012, 1.7)
bowl = limb((0.160, -0.625, 1.32), (0.228, -0.560, 1.57), 0.068, 0.010, 1.0)
ear = -melt(-ear, bowl, 0.02)                                                           # hollow inside
body = melt(body, melt(head, ear, 0.035), 0.06)
for part, k in [
    (limb((0.125, -0.31, 0.62), (0.125, -0.335, 0.11), 0.112, 0.056), 0.06),
    (ellipsoid((0.125, -0.385, 0.062), (0.076, 0.112, 0.062)), 0.04),
    (ellipsoid((0.130, 0.29, 0.60), (0.125, 0.20, 0.225), -0.3), 0.06),
    (limb((0.140, 0.23, 0.44), (0.140, 0.43, 0.275), 0.092, 0.054), 0.05),
    (limb((0.140, 0.43, 0.275), (0.140, 0.385, 0.09), 0.054, 0.052), 0.03),
    (ellipsoid((0.140, 0.325, 0.060), (0.076, 0.115, 0.060)), 0.04),
]:
    body = melt(body, part, k)
TAIL = [((0, 0.44, 0.76), 0.065), ((0, 0.66, 0.74), 0.125), ((0, 0.90, 0.82), 0.185), ((0, 1.12, 1.00), 0.17), ((0, 1.27, 1.22), 0.085), ((0, 1.33, 1.38), 0.012)]
tail = None
for (a, ra), (b, rb) in zip(TAIL, TAIL[1:]):
    piece = limb(a, b, ra, rb)
    tail = piece if tail is None else melt(tail, piece, 0.05)
body = melt(body, tail, 0.07)

grid = openvdb.FloatGrid(0.2)
grid.copyFromArray(np.clip(body, -0.2, 0.2).astype(np.float32))
points, tris, quads = grid.convertToPolygons(isovalue=0.0, adaptivity=0.0)
points = points * VOX + LO
high_mesh = bpy.data.meshes.new("FoxHigh")
high_mesh.from_pydata(points.tolist(), [], [list(map(int, f)) for f in [*quads, *tris]])
high = bpy.data.objects.new("FoxHigh", high_mesh)
scene.collection.objects.link(high)


def only(obj):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def modify(obj, kind, **values):
    only(obj)
    m = obj.modifiers.new(kind, kind)
    for key, value in values.items():
        setattr(m, key, value)
    assert bpy.ops.object.modifier_apply(modifier=m.name) == {"FINISHED"}


def outward(obj):
    only(obj)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")


modify(high, "SMOOTH", factor=0.5, iterations=4)
outward(high)

low = high.copy()
low.data = high.data.copy()
low.name = low.data.name = "Fox"
scene.collection.objects.link(low)
high_tris = sum(len(p.vertices) - 2 for p in low.data.polygons)
modify(low, "DECIMATE", ratio=9500 / high_tris, use_symmetry=True, symmetry_axis="X")
modify(high, "SUBSURF", levels=1)

# ---------- colour and fur on the dense copy ----------


def rgb(code):
    c = np.array([int(code[i:i + 2], 16) / 255 for i in (1, 3, 5)])
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


ORANGE, RUST, CREAM, DARK, PINK = map(rgb, ("#EE7A2C", "#BF4D16", "#FFEBD2", "#33211F", "#E7A48C"))


def step(a, b, x):
    t = min(1, max(0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def paint(p, n):
    x, y, z = abs(p.x), p.y, p.z
    fur = noise.noise(Vector((p.x * 26, p.y * 9, p.z * 12))) * 0.6 + noise.noise(Vector((p.x * 70, p.y * 22, p.z * 30))) * 0.4
    edge = fur * 0.045                       # ragged colour borders, like fur
    c = ORANGE + (RUST - ORANGE) * step(0.15, 0.95, n.z) * 0.55
    on_tail = y > 0.50 and z > 0.50
    on_head = z > 0.93 and y < -0.30
    ear = z > 1.335 and on_head
    cream = 0.0
    if on_tail:
        along = (y - 0.66) * 0.55 + (z - 0.74) * 0.85
        cream = step(0.50, 0.58, along + edge * 1.4)
    elif on_head and not ear:
        lower = 1.085 + 0.11 * step(0.06, 0.20, x) - 0.02 * step(-0.80, -0.95, y)
        front = step(-0.44, -0.54, y)
        cream = step(0.022, -0.022, z - lower + edge) * front
    elif not on_tail and not on_head and y < -0.30 and z > 0.40:
        cream = step(0.17, 0.11, x + edge) * step(-0.36, -0.44, y)      # bib
    elif 0.40 < z < 0.66 and n.z < 0:
        cream = step(-0.45, -0.75, n.z + edge)                          # belly
    c = c + (CREAM - c) * cream
    if z < 0.5 and not on_tail:
        c = c + (DARK - c) * step(0.36, 0.28, z + edge * 1.6)           # stockings
    if ear:
        inside = step(-0.25, -0.65, n.y) * step(0.085, 0.045, abs(x - (0.16 + (z - 1.32) * 0.26))) * step(1.60, 1.54, z)
        c = c + (PINK - c) * inside * 0.85
        c = c + (DARK - c) * step(1.47, 1.54, z + edge) * (1 - inside)
    return np.clip(c * (1 + fur * 0.22), 0, 1), fur


me = high.data
colors = np.ones((len(me.vertices), 4), dtype=np.float32)
moved = np.empty((len(me.vertices), 3), dtype=np.float32)
for v in me.vertices:
    colors[v.index, :3], fur = paint(v.co, v.normal)
    calm = 0.25 if v.co.y < -0.70 or v.co.z < 0.14 else 1.0              # short fur on nose and paws
    moved[v.index] = v.co + v.normal * fur * 0.0075 * calm
me.vertices.foreach_set("co", moved.ravel())
me.color_attributes.new("Col", "FLOAT_COLOR", "POINT").data.foreach_set("color", colors.ravel())
me.update()
for m in (high.data, low.data):
    m.polygons.foreach_set("use_smooth", [True] * len(m.polygons))

# ---------- textures ----------
only(low)
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.006)
bpy.ops.object.mode_set(mode="OBJECT")

SIZE = 2048


def node(tree, kind):
    return tree.nodes.new(kind)


glow = bpy.data.materials.new("HighColor")
glow.use_nodes = True
t = glow.node_tree
t.nodes.clear()
attr, emit, out = node(t, "ShaderNodeVertexColor"), node(t, "ShaderNodeEmission"), node(t, "ShaderNodeOutputMaterial")
attr.layer_name = "Col"
t.links.new(attr.outputs["Color"], emit.inputs["Color"])
t.links.new(emit.outputs[0], out.inputs["Surface"])
high.data.materials.append(glow)

fur_mat = bpy.data.materials.new("Fur")
fur_mat.use_nodes = True
t = fur_mat.node_tree
bsdf = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")
bsdf.inputs["Roughness"].default_value = 0.82
images = {}
for name, space in (("Fox_Color", "sRGB"), ("Fox_Normal", "Non-Color"), ("Fox_AO", "Non-Color")):
    image = bpy.data.images.new(name, SIZE, SIZE)
    image.colorspace_settings.name = space
    tex = node(t, "ShaderNodeTexImage")
    tex.image = image
    images[name] = tex
low.data.materials.append(fur_mat)

scene.render.engine = "CYCLES"
scene.cycles.device = "CPU"


def bake(kind, name, samples, from_high):
    scene.cycles.samples = samples
    t.nodes.active = images[name]
    only(low)
    if from_high:
        high.select_set(True)
    bpy.ops.object.bake(type=kind, use_selected_to_active=from_high, cage_extrusion=0.03, max_ray_distance=0.06, margin=12)


bake("EMIT", "Fox_Color", 1, True)
bake("NORMAL", "Fox_Normal", 1, True)
high.hide_render = True
bake("AO", "Fox_AO", 48, False)
color = np.empty(SIZE * SIZE * 4, dtype=np.float32)
shade = np.empty_like(color)
images["Fox_Color"].image.pixels.foreach_get(color)
images["Fox_AO"].image.pixels.foreach_get(shade)
color, shade = color.reshape(-1, 4), shade.reshape(-1, 4)
color[:, :3] *= 0.55 + 0.45 * shade[:, :3]
color[:, 3] = 1
images["Fox_Color"].image.pixels.foreach_set(color.ravel())
for name in ("Fox_Color", "Fox_Normal"):
    image = images[name].image
    image.filepath_raw = str(OUT / f"{name}.png")
    image.file_format = "PNG"
    image.save()
t.links.new(images["Fox_Color"].outputs["Color"], bsdf.inputs["Base Color"])
bump = node(t, "ShaderNodeNormalMap")
t.links.new(images["Fox_Normal"].outputs["Color"], bump.inputs["Color"])
t.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
t.nodes.remove(images["Fox_AO"])

# ---------- eyes and nose ----------


def plain(name, code, rough, glowing=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*rgb(code), 1)
    b.inputs["Roughness"].default_value = rough
    if glowing:
        b.inputs["Emission Color"].default_value = (*rgb(code), 1)
        b.inputs["Emission Strength"].default_value = glowing
    return m


ink, shine = plain("Ink", "#15100F", 0.12), plain("Shine", "#FFFFFF", 0.3, 1.0)
bpy.context.view_layer.update()
deps = bpy.context.evaluated_depsgraph_get()


def surface(x, z):
    hit, at, normal, _ = low.ray_cast(Vector((x, -3, z)), Vector((0, 1, 0)), depsgraph=deps)
    assert hit, (x, z)
    return at, normal


extra = []


def bead(at, size, material, normal=None):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=12, radius=1, location=at)
    o = bpy.context.object
    if normal is not None:
        o.rotation_mode = "QUATERNION"
        o.rotation_quaternion = normal.to_track_quat("Z", "Y")
    o.scale = size
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.shade_smooth()
    o.data.materials.append(material)
    extra.append(o)


for side in (-1, 1):
    at, normal = surface(side * 0.128, 1.172)
    bead(at - normal * 0.006, (0.041, 0.054, 0.024), ink, normal)
    bead(at + normal * 0.0135 + Vector((0.013, 0, 0.020)), (0.011, 0.011, 0.007), shine, normal)
at, _ = surface(0, 1.062)
bead(at + Vector((0, 0.004, 0.006)), (0.043, 0.032, 0.031), ink)

# ---------- skeleton ----------
rig_data = bpy.data.armatures.new("FoxRig")
rig = bpy.data.objects.new("FoxRig", rig_data)
scene.collection.objects.link(rig)
only(rig)
bpy.ops.object.mode_set(mode="EDIT")


def bone(name, a, b, parent=None, deform=True):
    e = rig_data.edit_bones.new(name)
    e.head, e.tail, e.use_deform = a, b, deform
    e.parent = rig_data.edit_bones.get(parent) if parent else None


bone("root", (0, 0, 0), (0, 0, 0.2), None, False)
bone("hips", (0, 0.34, 0.74), (0, 0.08, 0.75), "root")
bone("spine", (0, 0.08, 0.75), (0, -0.18, 0.76), "hips")
bone("chest", (0, -0.18, 0.76), (0, -0.36, 0.84), "spine")
bone("neck", (0, -0.36, 0.84), (0, -0.49, 1.04), "chest")
bone("head", (0, -0.49, 1.04), (0, -0.80, 1.12), "neck")
for i in range(5):
    bone(f"tail{i + 1}", TAIL[i][0], TAIL[i + 1][0], f"tail{i}" if i else "hips")
for side, s in (("L", 1), ("R", -1)):
    bone(f"ear.{side}", (s * 0.155, -0.52, 1.32), (s * 0.23, -0.50, 1.62), "head")
    bone(f"arm.{side}", (s * 0.125, -0.30, 0.66), (s * 0.125, -0.315, 0.36), "chest")
    bone(f"forearm.{side}", (s * 0.125, -0.315, 0.36), (s * 0.125, -0.335, 0.10), f"arm.{side}")
    bone(f"hand.{side}", (s * 0.125, -0.335, 0.10), (s * 0.125, -0.46, 0.04), f"forearm.{side}")
    bone(f"thigh.{side}", (s * 0.135, 0.30, 0.66), (s * 0.14, 0.23, 0.43), "hips")
    bone(f"shin.{side}", (s * 0.14, 0.23, 0.43), (s * 0.14, 0.43, 0.275), f"thigh.{side}")
    bone(f"foot.{side}", (s * 0.14, 0.43, 0.275), (s * 0.14, 0.385, 0.09), f"shin.{side}")
    bone(f"toes.{side}", (s * 0.14, 0.385, 0.09), (s * 0.14, 0.25, 0.04), f"foot.{side}")
bpy.ops.object.mode_set(mode="OBJECT")

only(low)
rig.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.parent_set(type="ARMATURE_AUTO")
loose = [v.index for v in low.data.vertices if sum(g.weight for g in v.groups) < 0.01]
assert not loose, f"{len(loose)} vertices without a bone"
for o in extra:                                     # eyes and nose ride on the head only
    o.vertex_groups.new(name="head").add(range(len(o.data.vertices)), 1.0, "REPLACE")
only(low)
for o in extra:
    o.select_set(True)
bpy.ops.object.join()
only(low)
bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
bpy.data.objects.remove(high)

# ---------- motion ----------
RAD = math.radians
SIDE, UP, ALONG = Vector((1, 0, 0)), Vector((0, 0, 1)), Vector((0, 1, 0))
rig.animation_data_create()
for pb in rig.pose.bones:
    pb.rotation_mode = "QUATERNION"


def turn(name, *moves):
    """Rotate a bone about axes of the whole fox, whatever way the bone itself is rolled."""
    pb = rig.pose.bones[name]
    rest = pb.bone.matrix_local.to_quaternion()
    q = Quaternion()
    for axis, degrees in moves:
        q = Quaternion(axis, RAD(degrees)) @ q
    pb.rotation_quaternion = rest.inverted() @ q @ rest


def shift(name, offset):
    pb = rig.pose.bones[name]
    pb.location = pb.bone.matrix_local.to_quaternion().inverted() @ Vector(offset)


def clip(name, frames, pose):
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    rig.animation_data.action = action
    before = {}
    for f in range(frames + 1):
        for pb in rig.pose.bones:
            pb.matrix_basis = Matrix()
        pose(f / frames * 2 * math.pi)              # a full circle, so the last frame equals the first
        for pb in rig.pose.bones:
            if pb.name in before:
                pb.rotation_quaternion.make_compatible(before[pb.name])
            before[pb.name] = pb.rotation_quaternion.copy()
            pb.keyframe_insert("rotation_quaternion", frame=f)
            if pb.name in ("hips", "root"):
                pb.keyframe_insert("location", frame=f)
    action.use_frame_range = True
    action.frame_start, action.frame_end = 0, frames


def tail_wave(phase, sway, lift, curl):
    for i in range(5):
        turn(f"tail{i + 1}", (SIDE, lift * (1 if i == 0 else 0.35) + curl * math.sin(phase - i * 0.7)), (UP, sway * math.sin(phase * 1.0 - i * 0.6)))


def idle(a):
    breath = math.sin(a * 2)
    shift("hips", (0, 0, 0.006 * breath - 0.006))
    turn("chest", (SIDE, 1.2 * breath))
    turn("neck", (SIDE, -1.5 * breath), (UP, 5 * math.sin(a)))
    turn("head", (UP, 9 * math.sin(a)), (ALONG, 5 * math.sin(a + 0.6)))
    twitch = max(0, math.sin(a * 3 + 1)) ** 8
    turn("ear.L", (ALONG, 14 * twitch))
    turn("ear.R", (ALONG, -10 * max(0, math.sin(a * 2 + 4)) ** 8))
    tail_wave(a * 2, 9, 0, 3)


def run(a):
    """Gallop: hind legs push, the body stretches, front legs land."""
    stretch = math.sin(a + 0.4)
    shift("hips", (0, 0, 0.065 * math.sin(a * 1 + 2.2) + 0.02))
    turn("hips", (SIDE, 8 * math.sin(a + 1.2)))
    turn("spine", (SIDE, -7 * stretch))
    turn("chest", (SIDE, -7 * stretch))
    turn("neck", (SIDE, 16 + 5 * stretch))
    turn("head", (SIDE, -12 + 5 * math.sin(a + 2.6)))
    for side, lag in (("L", 0.0), ("R", 0.55)):
        p = a + lag
        back, recover = math.sin(p), max(0, -math.cos(p))
        turn(f"arm.{side}", (SIDE, 46 * back - 6))
        turn(f"forearm.{side}", (SIDE, 62 * recover))
        turn(f"hand.{side}", (SIDE, 40 * recover))
        p += math.pi * 0.95
        back, recover = math.sin(p), max(0, -math.cos(p))
        turn(f"thigh.{side}", (SIDE, 42 * back - 4))
        turn(f"shin.{side}", (SIDE, 40 * recover - 12 * max(0, back)))
        turn(f"foot.{side}", (SIDE, -34 * recover + 16 * max(0, back)))
        turn(f"toes.{side}", (SIDE, 30 * recover + 20 * max(0, back)))
        turn(f"ear.{side}", (SIDE, -24 - 8 * math.sin(a + 1)))
    tail_wave(a, 7, -10, 11)


def win(a):
    """Happy hops, two per loop."""
    hop = abs(math.sin(a))
    shift("hips", (0, 0, 0.30 * hop - 0.03 * (1 - hop)))
    turn("hips", (SIDE, -7 * hop), (UP, 8 * math.sin(a)))
    turn("neck", (SIDE, -8 * hop))
    turn("head", (ALONG, 12 * math.sin(a)))
    for side in "LR":
        turn(f"arm.{side}", (SIDE, -34 * hop))
        turn(f"forearm.{side}", (SIDE, 58 * hop))
        turn(f"thigh.{side}", (SIDE, 24 * hop))
        turn(f"shin.{side}", (SIDE, 16 * hop))
        turn(f"toes.{side}", (SIDE, 26 * hop))
    tail_wave(a * 2, 22, 0, 5)


clip("Idle", 90, idle)
clip("Run", 13, run)
clip("Win", 30, win)
rig.animation_data.action = bpy.data.actions["Idle"]
scene.frame_set(0)

low.data.calc_loop_triangles()
print("FOX_OK", {"tris": len(low.data.loop_triangles), "verts": len(low.data.vertices), "bones": len(rig.data.bones),
                 "size": [round(v, 2) for v in low.dimensions], "materials": [m.name for m in low.data.materials]})
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=str(OUT / "fox.blend"))
only(low)
rig.select_set(True)
bpy.ops.export_scene.fbx(
    filepath=str(OUT / "Fox.fbx"), use_selection=True, object_types={"ARMATURE", "MESH"}, apply_scale_options="FBX_SCALE_ALL",
    axis_forward="-Z", axis_up="Y", add_leaf_bones=False, use_armature_deform_only=False, mesh_smooth_type="FACE", use_tspace=True,
    bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0)
print("EXPORT_OK", (OUT / "Fox.fbx").stat().st_size)
