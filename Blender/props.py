"""Trees, stones and other things for the Crystals game.
blender -b --factory-startup -P props.py -- <output folder> [names, to remake only these]
Every prop: painted points -> baked colour (with soft shading) and, for stone, a normal map. Z up, metres."""
import math
import random
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector, noise

OUT, *ONLY = sys.argv[sys.argv.index("--") + 1:]
OUT = Path(OUT)
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.device = "CPU"
random.seed(5)


def rgb(code):
    c = [int(code[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return Vector([x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c])


def mix(a, b, t):
    return a.lerp(b, min(1, max(0, t)))


class Shape:
    def __init__(self):
        self.v, self.f, self.c = [], [], []

    def add(self, verts, faces, colors):
        n = len(self.v)
        self.v += [Vector(v) for v in verts]
        self.f += [tuple(i + n for i in f) for f in faces]
        self.c += colors

    def build(self, name, smooth=True):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        me.color_attributes.new("Col", "FLOAT_COLOR", "POINT").data.foreach_set("color", [x for c in self.c for x in (*c, 1)])
        me.polygons.foreach_set("use_smooth", [smooth] * len(me.polygons))
        ob = bpy.data.objects.new(name, me)
        scene.collection.objects.link(ob)
        return ob


# ---------- building blocks ----------
def tube(s, path, sides, paint):
    """path: [(centre, radius)]. Closed at both ends."""
    v, c, f = [], [], []
    for k, (p, r) in enumerate(path):
        for i in range(sides):
            a = i / sides * math.tau
            q = Vector(p) + Vector((math.cos(a) * r, math.sin(a) * r, 0))
            v.append(q)
            c.append(paint(q, k / (len(path) - 1)))
    for k in range(len(path) - 1):
        for i in range(sides):
            j = (i + 1) % sides
            f.append((k * sides + i, k * sides + j, (k + 1) * sides + j, (k + 1) * sides + i))
    f += [tuple(range(sides))[::-1], tuple(range((len(path) - 1) * sides, len(path) * sides))]
    s.add(v, f, c)


def block(s, centre, half, radius, wobble, paint, turn=0.0, cuts=3):
    """Worn stone block: a cube with round edges and uneven faces."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=2)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges, cuts=cuts, use_grid_fill=True)
    seed = Vector((random.random() * 50, random.random() * 50, 0))
    v, c = [], []
    spin = Matrix.Rotation(turn, 3, "Z")
    for q in bm.verts:
        p = Vector([q.co[i] * half[i] for i in range(3)])
        inner = Vector([max(-(half[i] - radius), min(half[i] - radius, p[i])) for i in range(3)])
        d = p - inner
        if d.length > 1e-6:
            p = inner + d.normalized() * min(d.length, radius)
        p += p.normalized() * noise.noise(p * 2.2 + seed) * wobble
        w = spin @ p + Vector(centre)
        v.append(w)
        c.append(paint(w, p))
    s.add(v, [[q.index for q in f.verts] for f in bm.faces], c)
    bm.free()


STONES = [rgb(c) for c in ("#6E7BA6", "#7C88B2", "#5F6C98", "#747FA0")]
MOSS, GOLD = rgb("#4F8A6B"), rgb("#FFB45E")


def stone_paint(low, high):
    base = random.choice(STONES) * random.uniform(0.88, 1.1)

    def paint(w, p):
        c = base * (1 + 0.16 * noise.noise(w * 5))
        c = mix(c * 0.72, c, (w.z - low) / max(0.01, high - low) * 2 + 0.2)
        damp = noise.noise(w * 1.7 + Vector((9, 3, 1))) + 0.35 * (0.45 - (w.z - low))
        return mix(c, MOSS, (damp - 0.22) * 4 * 0.8)
    return paint


# ---------- props ----------
def pine(name, tall, wide, tiers):
    s = Shape()
    bark, bark2 = rgb("#4A3540"), rgb("#6B4C4A")
    lean = Vector((random.uniform(-1, 1), random.uniform(-1, 1), 0)) * 0.12
    tube(s, [(lean * (t * t), (0.34 if t == 0 else 0.20) * (1 - 0.8 * t) * (1.25 if t < 0.05 else 1)) for t in ()] or
         [(lean * t * t + Vector((0, 0, tall * 0.9 * t)), r) for t, r in ((0, 0.30), (0.06, 0.19), (0.3, 0.15), (0.7, 0.09), (1, 0.03))],
         9, lambda q, t: mix(bark, bark2, 0.5 + noise.noise(q * 6)))
    deep, leaf, tip = rgb("#17403F"), rgb("#2F7263"), rgb("#79BE95")
    for k in range(tiers):
        t = k / (tiers - 1)
        base = tall * (0.20 + 0.66 * t)
        r = wide * (1 - t) ** 0.85 + 0.20
        h = tall * 0.30 * (1 - 0.35 * t)
        n = max(9, int(17 - 7 * t))                            # branches in this tier
        off = random.random() * math.tau
        centre = lean * (base / tall) ** 2
        rings = []                                             # top surface: from the trunk down to the tips
        for part in (0.0, 0.35, 0.7, 1.0):
            ring = []
            for i in range(n * 2):
                point = i % 2 == 0
                a = off + i / (n * 2) * math.tau
                rnd = noise.noise(Vector((i * 1.7, k * 3.1, tall)))
                reach = r * part * (1 if part < 0.5 else (1 + 0.12 * rnd if point else 1 - 0.42 * part * (0.8 + 0.4 * rnd)))
                drop = h * (1 - part) - (0.16 * r * part ** 2 if point else -0.02) + 0.07 * rnd * part
                ring.append(centre + Vector((math.cos(a) * reach, math.sin(a) * reach, base + drop)))
            rings.append(ring)
        under = [centre + (p - centre) * 0.45 for p in rings[3]]
        for p in under:
            p.z = base + h * 0.12
        v, c, f = [], [], []
        for j, ring in enumerate([*rings, under]):
            for i, p in enumerate(ring):
                v.append(p)
                if j == 4:
                    c.append(deep)
                else:
                    shade = mix(deep, leaf, j / 2 + 0.25)
                    c.append(mix(shade, tip, (j - 1.6) * 0.62 * (1 if i % 2 == 0 else 0.15)) * (1 + 0.2 * noise.noise(p * 4)))
        m = n * 2
        for j in range(4):
            for i in range(m):
                q = (i + 1) % m
                f.append((j * m + i, (j + 1) * m + i, (j + 1) * m + q, j * m + q))
        s.add(v, f, c)
    return s.build(name)


def rock():
    s = Shape()
    for at, half in (((0, 0, 0.30), (0.62, 0.48, 0.40)), ((0.62, 0.25, 0.16), (0.30, 0.26, 0.24)), ((-0.5, 0.42, 0.12), (0.24, 0.2, 0.18))):
        block(s, at, half, min(half) * 0.8, 0.16, stone_paint(0, 0.7), random.random() * 3, 5)
    return s.build("Rock")


def wall():
    """Five metres of dry stone wall with cap stones."""
    s = Shape()
    for row, (z, h) in enumerate(((0.0, 0.46), (0.44, 0.40))):
        x = -2.5
        widths = [random.uniform(0.75, 1.2) for _ in range(5)]
        k = 5 / sum(widths)
        widths = [w * k for w in widths]
        if row:
            widths = widths[2:] + widths[:2]
        for w in widths:
            block(s, (x + w / 2, random.uniform(-0.02, 0.02), z + h / 2), (w / 2 - 0.012, 0.38, h / 2), 0.07, 0.035, stone_paint(0, 0.9), 0)
            x += w
    for i in range(4):
        block(s, (-1.875 + i * 1.25, 0, 0.94), (0.612, 0.50, 0.10), 0.05, 0.03, stone_paint(0.3, 1.0), random.uniform(-0.015, 0.015))
    return s.build("Wall")


def post():
    s = Shape()
    for i, (half, h, z) in enumerate(((0.66, 0.20, 0.2), (0.54, 0.34, 0.72), (0.52, 0.34, 1.38), (0.66, 0.12, 1.82))):
        block(s, (0, 0, z), (half, half, h), 0.07, 0.04, stone_paint(0, 1.9), 0, 4)
    iron, worn = rgb("#2A2C40"), rgb("#5A5C78")

    def metal(w, p):
        return mix(iron, worn, 0.4 + noise.noise(w * 9))
    block(s, (0, 0, 2.0), (0.30, 0.30, 0.06), 0.03, 0.0, metal)
    for x in (-0.24, 0.24):
        for y in (-0.24, 0.24):
            block(s, (x, y, 2.36), (0.035, 0.035, 0.32), 0.015, 0.0, metal, 0, 1)
    tube(s, [((0, 0, 2.66), 0.43), ((0, 0, 2.72), 0.43), ((0, 0, 2.94), 0.12), ((0, 0, 3.02), 0.07), ((0, 0, 3.10), 0.09), ((0, 0, 3.16), 0.02)], 8, lambda q, t: mix(iron, worn, t))
    return s.build("Post")


def flame():
    s = Shape()
    core, edge = rgb("#FFE9B0"), rgb("#FF8A2E")
    tube(s, [((0, 0, z), r) for z, r in ((0, 0.04), (0.06, 0.15), (0.17, 0.18), (0.30, 0.13), (0.42, 0.05), (0.50, 0.01))], 10, lambda q, t: mix(core, edge, t * 1.2))
    return s.build("Flame")


def crystal():
    """Six-sided points growing from one root, every face its own tone."""
    s = Shape()
    deep, main, pale = rgb("#12907F"), rgb("#3FE0BB"), rgb("#C6FFEF")
    for at, tilt, turn, tall, r in (((0, 0, 0), 0.0, 0, 1.15, 0.235), ((0.15, 0.04, 0.10), 0.42, 0.3, 0.66, 0.13), ((-0.14, 0.08, 0.08), 0.48, 2.6, 0.58, 0.12), ((0.0, -0.16, 0.12), 0.40, 4.5, 0.50, 0.105)):
        m = Matrix.Translation(at) @ Matrix.Rotation(turn, 4, "Z") @ Matrix.Rotation(tilt, 4, "Y")
        ring = [[m @ Vector((math.cos(i / 6 * math.tau) * rr, math.sin(i / 6 * math.tau) * rr, z)) for i in range(6)] for z, rr in ((tall * 0.16, r * 0.86), (tall * 0.68, r))]
        top, low = m @ Vector((r * 0.15, 0, tall)), m @ Vector((0, 0, 0))
        for i in range(6):
            j = (i + 1) % 6
            tone = (0.35, 0.75, 0.5, 1.0, 0.6, 0.85)[i]
            a, b = mix(deep, main, tone), mix(main, pale, tone)
            s.add([ring[0][i], ring[0][j], ring[1][j], ring[1][i]], [(0, 1, 2, 3)], [a * 0.75, a * 0.75, b * 0.9, b * 0.9])
            s.add([ring[1][i], ring[1][j], top], [(0, 1, 2)], [b, b, pale])
            s.add([ring[0][j], ring[0][i], low], [(0, 1, 2)], [a * 0.6, a * 0.6, deep * 0.6])
    ob = s.build("Crystal", smooth=False)
    return ob


def spiker(name="Spiker", colors=("#E2304F", "#7A1230", "#FFE7C8")):
    """Rolls in every direction, so it is the same from all sides."""
    s = Shape()
    shell, dark, bone_c = map(rgb, colors)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=4, radius=0.5)
    v, c = [], []
    for q in bm.verts:
        n = q.co.normalized()
        d = noise.voronoi(n * 2.1)[0]
        crack = min(1, (d[1] - d[0]) * 5)                      # plates with dark seams
        v.append(n * (0.5 + 0.035 * crack))
        c.append(mix(dark, shell, crack) * (0.92 + 0.12 * noise.noise(n * 6)))
    s.add(v, [[q.index for q in f.verts] for f in bm.faces], c)
    bm.free()
    for k in range(22):                                        # even spread over a ball
        z = 1 - 2 * (k + 0.5) / 22
        a = k * math.pi * (3 - math.sqrt(5))
        n = Vector((math.cos(a) * math.sqrt(1 - z * z), math.sin(a) * math.sqrt(1 - z * z), z))
        turn = n.to_track_quat("Z", "Y")
        part = Shape()
        tube(part, [((0, 0, h), r) for h, r in ((0.46, 0.17), (0.53, 0.115), (0.62, 0.075), (0.74, 0.036), (0.85, 0.006))], 8, lambda q, t: mix(dark, bone_c, t * 2.2 - 0.15))
        s.add([turn @ p for p in part.v], part.f, part.c)
    return s.build(name)


def grass():
    s = Shape()
    low, high = rgb("#1F5149"), rgb("#6FB58A")
    for _ in range(15):
        a, far = random.random() * math.tau, random.uniform(0, 0.22)
        root = Vector((math.cos(a) * far, math.sin(a) * far, 0))
        out = Vector((math.cos(a), math.sin(a), 0))
        side = Vector((-out.y, out.x, 0)) * 0.028
        tall, bend = random.uniform(0.28, 0.55), random.uniform(0.08, 0.28)
        v, c = [], []
        for t in (0, 0.5, 1):
            p = root + out * bend * t * t + Vector((0, 0, tall * t))
            v += [p - side * (1 - t * 0.95), p + side * (1 - t * 0.95), p - out * 0.018 * (1 - t)]
            c += [mix(low, high, t)] * 3
        f = [(k * 3 + i, k * 3 + (i + 1) % 3, k * 3 + 3 + (i + 1) % 3, k * 3 + 3 + i) for k in range(2) for i in range(3)]
        s.add(v, f, c)
    return s.build("Grass")


def mushroom():
    s = Shape()
    stem, cap, dot = rgb("#F3E3CF"), rgb("#5BC7D8"), rgb("#E9FFFF")
    for x, y, k in ((0, 0, 1.0), (0.22, 0.08, 0.65), (-0.1, 0.2, 0.5)):
        tube(s, [((x, y, z * k), r * k) for z, r in ((0, 0.06), (0.12, 0.045), (0.30, 0.04))], 8, lambda q, t: stem)
        tube(s, [((x, y, z * k), r * k) for z, r in ((0.27, 0.05), (0.25, 0.17), (0.28, 0.19), (0.35, 0.16), (0.41, 0.09), (0.43, 0.01))], 12,
             lambda q, t: dot if t > 0.3 and noise.noise(q * 22) > 0.22 else mix(stem, cap, t * 3))
    return s.build("Mushroom")


THORNS = [(0, 0, 1.0)] + [(math.cos(a) * 0.5, math.sin(a) * 0.5, 0.8) for a in [i / 6 * math.tau for i in range(6)]]


def plate():
    """Round stone with dark holes where the thorns come out."""
    s = Shape()
    paint = stone_paint(-0.3, 0.06)
    tube(s, [((0, 0, z), r) for z, r in ((-0.05, 1.0), (0.04, 1.0), (0.06, 0.96), (0.06, 0.88), (0.045, 0.85), (0.045, 0.84))], 40, lambda q, t: paint(q, q) * (0.55 if t > 0.5 else 1.15))
    for x, y, k in THORNS:
        tube(s, [((x, y, z), r) for z, r in ((0.02, 0.19), (0.052, 0.19), (0.053, 0.15))], 14, lambda q, t: rgb("#151226") if t > 0.6 else rgb("#8A2E4C"))
    return s.build("Plate")


def thorns():
    s = Shape()
    dark, tip = rgb("#7A1230"), rgb("#FFD9C0")
    for x, y, k in THORNS:
        tube(s, [((x, y, z * k), r) for z, r in ((-0.1, 0.13), (0.1, 0.125), (0.35, 0.08), (0.6, 0.035), (0.72, 0.005))], 10, lambda q, t: mix(dark, tip, t * 1.5 - 0.2))
    return s.build("Thorns")


# ---------- baking ----------
def only(*obs):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]


painted = bpy.data.materials.new("Painted")
painted.use_nodes = True
t = painted.node_tree
t.nodes.clear()
attr, emit, end = t.nodes.new("ShaderNodeVertexColor"), t.nodes.new("ShaderNodeEmission"), t.nodes.new("ShaderNodeOutputMaterial")
attr.layer_name = "Col"
t.links.new(attr.outputs["Color"], emit.inputs["Color"])
t.links.new(emit.outputs[0], end.inputs["Surface"])


def finish(ob, size=1024, rough=0.0, shading=0.5):
    name = ob.name
    only(ob)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.004)
    bpy.ops.object.mode_set(mode="OBJECT")
    high = ob.copy()
    high.data = ob.data.copy()
    scene.collection.objects.link(high)
    high.data.materials.append(painted)
    if rough:
        only(high)
        m = high.modifiers.new("fine", "SUBSURF")
        m.subdivision_type, m.levels = "SIMPLE", 3
        bpy.ops.object.modifier_apply(modifier="fine")
        col = high.data.color_attributes["Col"].data
        moves = []
        for v in high.data.vertices:
            n = noise.fractal(v.co * 9, 0.6, 2.0, 4)
            moves.append(v.co + v.normal * n * rough)
            k = 1 + 0.16 * n
            c = col[v.index].color
            col[v.index].color = (c[0] * k, c[1] * k, c[2] * k, 1)
        for v, p in zip(high.data.vertices, moves):
            v.co = p
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    ob.data.materials.append(mat)
    nt = mat.node_tree
    slots = {}
    for kind, space in (("Color", "sRGB"), ("AO", "Non-Color"), ("Normal", "Non-Color")):
        im = bpy.data.images.new(f"{name}_{kind}", size, size)
        im.colorspace_settings.name = space
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = im
        slots[kind] = n

    def bake(kind, slot, samples, from_high):
        scene.cycles.samples = samples
        nt.nodes.active = slots[slot]
        only(ob, high) if from_high else only(ob)
        bpy.ops.object.bake(type=kind, use_selected_to_active=from_high, cage_extrusion=0.015 if rough else 0.002, max_ray_distance=0.04 if rough else 0.006, margin=8)

    others = [o for o in scene.objects if o not in (ob, high)]
    for o in others:
        o.hide_render = True
    bake("EMIT", "Color", 1, True)
    if rough:
        bake("NORMAL", "Normal", 1, True)
    high.hide_render = True
    bake("AO", "AO", 40, False)
    a, b = np.empty(size * size * 4, np.float32), np.empty(size * size * 4, np.float32)
    slots["Color"].image.pixels.foreach_get(a)
    slots["AO"].image.pixels.foreach_get(b)
    a, b = a.reshape(-1, 4), b.reshape(-1, 4)
    a[:, :3] *= 1 - shading + shading * b[:, :3]
    a[:, 3] = 1
    slots["Color"].image.pixels.foreach_set(a.ravel())
    for kind in ("Color", "Normal") if rough else ("Color",):
        im = slots[kind].image
        im.filepath_raw, im.file_format = str(OUT / f"{name}_{kind}.png"), "PNG"
        im.save()
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Roughness"].default_value = 0.8
    nt.links.new(slots["Color"].outputs["Color"], bsdf.inputs["Base Color"])
    if rough:
        bump = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(slots["Normal"].outputs["Color"], bump.inputs["Color"])
        nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    bpy.data.objects.remove(high)
    for o in others:
        o.hide_render = False
    only(ob)
    ob.data.calc_loop_triangles()
    bpy.ops.export_scene.fbx(filepath=str(OUT / f"{name}.fbx"), use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE", use_tspace=False, bake_anim=False)
    print("PROP_OK", name, len(ob.data.loop_triangles), [round(x, 2) for x in ob.dimensions], flush=True)


made = [(pine("PineA", 4.4, 1.35, 6), {}), (pine("PineB", 3.3, 1.2, 5), {}), (rock(), {"rough": 0.016}), (wall(), {"rough": 0.012, "size": 2048}),
        (post(), {"rough": 0.012}), (flame(), {"size": 256, "shading": 0}), (crystal(), {"size": 512, "shading": 0}), (spiker(), {"shading": 0.35}),
        (grass(), {"size": 256}), (mushroom(), {"size": 512}), (plate(), {}), (thorns(), {"size": 512, "shading": 0}),
        (spiker("Hunter", ("#8A4DFF", "#2E1466", "#FFE38A")), {"shading": 0.35})]
for ob, how in made:
    if not ONLY or ob.name in ONLY:
        finish(ob, **how)
x = 0
for ob, _ in made:                                             # a row for the preview picture
    ob.location.x = x + ob.dimensions.x / 2
    x += ob.dimensions.x + 0.5
if not ONLY:
    bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=str(OUT / ("part.blend" if ONLY else "props.blend")))
print("ALL_PROPS_OK")
