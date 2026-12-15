# Knockout King — obstacle props (own work).
# Run headless:  Blender -b -P Blender/build_obstacles.py
# Output: Assets/Art/Textures/KK_Palette.png and Assets/Art/Props/Obstacles/*.fbx, Blender/obstacles.blend
# Style: flat-colour low poly, one shared 8x8 palette atlas (each face UV'd to a colour cell).
import bpy, bmesh, os, math

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
TEX = os.path.join(ROOT, "Assets/Art/Textures/KK_Palette.png")
OUT = os.path.join(ROOT, "Assets/Art/Props/Obstacles")
ENV = os.path.join(ROOT, "Assets/Art/Environments/SkyIslands")

PALETTE = [  # index -> hex (row-major, 8 per row, rows from top)
    "E8453C", "F4F1EA", "A0642D", "6B3F1F", "8C96A0", "4A5058", "F7C531", "F28C28",
    "5DBB46", "3A8A3A", "3FA9F5", "2A6FB0", "F27BB0", "8E5BD9", "3FD6D0", "2B2B2B",
]
RED, WHITE, WOOD, DWOOD, METAL, DMETAL, YELLOW, ORANGE, GREEN, DGREEN, BLUE, DBLUE, PINK, PURPLE, CYAN, BLACK = range(16)
GRID = 8

def srgb_to_lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

def make_palette():
    size = 256
    img = bpy.data.images.new("KK_Palette", size, size, alpha=False)
    px = [0.0] * (size * size * 4)
    cell = size // GRID
    for i in range(GRID * GRID):
        hexc = PALETTE[i] if i < len(PALETTE) else "FF00FF"
        r, g, b = (int(hexc[k:k + 2], 16) / 255 for k in (0, 2, 4))
        cx, cy = i % GRID, i // GRID
        for y in range(cell):
            for x in range(cell):
                X, Y = cx * cell + x, size - 1 - (cy * cell + y)  # image origin is bottom-left
                o = (Y * size + X) * 4
                px[o:o + 4] = [r, g, b, 1.0]  # image is sRGB; store display values
    img.pixels = px
    img.filepath_raw = TEX
    img.file_format = "PNG"
    img.save()
    return img

def cell_uv(i):
    cx, cy = i % GRID, i // GRID
    return ((cx + 0.5) / GRID, 1.0 - (cy + 0.5) / GRID)

def material(img):
    m = bpy.data.materials.new("KK_Palette")
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = img; t.interpolation = "Closest"
    nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.8
    return m

def colour(obj, idx):
    me = obj.data
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    uv = me.uv_layers.active.data
    u, v = cell_uv(idx)
    for l in range(len(me.loops)):
        uv[l].uv = (u, v)

def prim(kind, idx, loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1), bevel=0.0, **kw):
    ops = {
        "cube": bpy.ops.mesh.primitive_cube_add,
        "cyl": bpy.ops.mesh.primitive_cylinder_add,
        "sphere": bpy.ops.mesh.primitive_uv_sphere_add,
        "cone": bpy.ops.mesh.primitive_cone_add,
        "torus": bpy.ops.mesh.primitive_torus_add,
    }
    ops[kind](location=loc, rotation=rot, **kw)
    o = bpy.context.active_object
    o.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel > 0:
        mod = o.modifiers.new("b", "BEVEL"); mod.width = bevel; mod.segments = 1; mod.limit_method = "ANGLE"
        bpy.ops.object.modifier_apply(modifier=mod.name)
    colour(o, idx)
    return o

def join(parts, name, origin, mat, parent=None):
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = name; o.data.name = name
    # set origin (pivot)
    bpy.context.scene.cursor.location = origin
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    o.data.materials.clear(); o.data.materials.append(mat)
    bpy.ops.object.shade_flat()
    if parent:
        o.parent = parent
        o.matrix_parent_inverse = parent.matrix_world.inverted()
    return o

def stripes_cyl(r, h, z0, n, a, b, verts=24):
    """Stacked cylinder bands alternating colours a/b."""
    parts = []
    bh = h / n
    for i in range(n):
        parts.append(prim("cyl", a if i % 2 == 0 else b, loc=(0, 0, z0 + bh * (i + 0.5)), vertices=verts, radius=r, depth=bh))
    return parts

def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def export(name, objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(ENV if name.startswith(("KK_Island", "KK_Bridge")) else OUT, name + ".fbx"), use_selection=True, object_types={"MESH", "EMPTY"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
        axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", use_mesh_modifiers=True,
        path_mode="STRIP", embed_textures=False, add_leaf_bones=False)

def tri_count(objs):
    n = 0
    for o in objs:
        if o.type == "MESH":
            n += sum(len(p.vertices) - 2 for p in o.data.polygons)
    return n

clear()
os.makedirs(OUT, exist_ok=True); os.makedirs(ENV, exist_ok=True)
img = make_palette()
MAT = material(img)
report = {}

def root(name):
    bpy.ops.object.empty_add(location=(0, 0, 0)); e = bpy.context.active_object; e.name = name
    return e

# 1. Swinging hammer: frame (static) + Swing (pivot at hinge, swings around local X)
r = root("KK_SwingHammer")
frame = join([
    prim("cube", WOOD, loc=(-3, 0, 2.75), scale=(0.25, 0.25, 2.75), bevel=0.05),
    prim("cube", WOOD, loc=(3, 0, 2.75), scale=(0.25, 0.25, 2.75), bevel=0.05),
    prim("cube", DWOOD, loc=(0, 0, 5.6), scale=(3.4, 0.3, 0.3), bevel=0.05),
    prim("cube", DMETAL, loc=(-3, 0, 0.15), scale=(0.6, 0.6, 0.15)),
    prim("cube", DMETAL, loc=(3, 0, 0.15), scale=(0.6, 0.6, 0.15)),
], "Frame", (0, 0, 0), MAT, r)
swing = join([
    prim("cyl", METAL, loc=(0, 0, 3.6), vertices=8, radius=0.12, depth=3.6),
    prim("cyl", RED, loc=(0, 0, 1.2), rot=(math.pi / 2, 0, 0), vertices=12, radius=0.7, depth=1.0),
    prim("cyl", WHITE, loc=(0, -0.7, 1.2), rot=(math.pi / 2, 0, 0), vertices=12, radius=0.72, depth=0.4),
    prim("cyl", WHITE, loc=(0, 0.7, 1.2), rot=(math.pi / 2, 0, 0), vertices=12, radius=0.72, depth=0.4),
    prim("cyl", RED, loc=(0, -1.05, 1.2), rot=(math.pi / 2, 0, 0), vertices=12, radius=0.6, depth=0.3),
    prim("cyl", RED, loc=(0, 1.05, 1.2), rot=(math.pi / 2, 0, 0), vertices=12, radius=0.6, depth=0.3),
    prim("cyl", DMETAL, loc=(0, 0, 5.4), rot=(0, math.pi / 2, 0), vertices=8, radius=0.25, depth=0.6),
], "Swing", (0, 0, 5.4), MAT, r)
# Swing rotates around local X (the beam axis); its head faces along Y (Blender) = forward in Unity.
export("KK_SwingHammer", [r, frame, swing]); report["KK_SwingHammer"] = tri_count([frame, swing])

# 2. Spinner bar: base (static) + Arm (rotates around Y up)
clear(); img = make_palette(); MAT = material(img)
r = root("KK_Spinner")
base = join(stripes_cyl(0.6, 1.2, 0.0, 3, YELLOW, BLACK, 16) + [prim("cyl", DMETAL, loc=(0, 0, 0.1), vertices=16, radius=1.0, depth=0.2)],
            "Base", (0, 0, 0), MAT, r)
arm = join([
    prim("cyl", DMETAL, loc=(0, 0, 1.45), vertices=16, radius=0.45, depth=0.5),
    prim("cube", ORANGE, loc=(2.25, 0, 1.45), scale=(1.8, 0.22, 0.22), bevel=0.06),
    prim("cube", ORANGE, loc=(-2.25, 0, 1.45), scale=(1.8, 0.22, 0.22), bevel=0.06),
    prim("sphere", RED, loc=(4.15, 0, 1.45), segments=12, ring_count=6, radius=0.35),
    prim("sphere", RED, loc=(-4.15, 0, 1.45), segments=12, ring_count=6, radius=0.35),
], "Arm", (0, 0, 1.45), MAT, r)
export("KK_Spinner", [r, base, arm]); report["KK_Spinner"] = tri_count([base, arm])

# 3. Rotating disc platform: one object, pivot at centre top surface
clear(); img = make_palette(); MAT = material(img)
r = root("KK_RotatingDisc")
parts = [prim("cyl", BLUE, loc=(0, 0, -0.25), vertices=32, radius=3.0, depth=0.5),
         prim("cyl", DBLUE, loc=(0, 0, -0.65), vertices=32, radius=2.6, depth=0.3),
         prim("cyl", WHITE, loc=(0, 0, 0.01), vertices=16, radius=0.6, depth=0.04)]
for k in range(4):
    a = k * math.pi / 2
    parts.append(prim("cube", WHITE, loc=(math.cos(a) * 1.8, math.sin(a) * 1.8, 0.01), rot=(0, 0, a), scale=(0.9, 0.12, 0.02)))
disc = join(parts, "Disc", (0, 0, 0), MAT, r)
export("KK_RotatingDisc", [r, disc]); report["KK_RotatingDisc"] = tri_count([disc])

# 4. Bumper pillar: knocks players back
clear(); img = make_palette(); MAT = material(img)
r = root("KK_Bumper")
bump = join([
    prim("cyl", DMETAL, loc=(0, 0, 0.1), vertices=16, radius=0.75, depth=0.2),
    prim("cyl", PINK, loc=(0, 0, 0.8), vertices=16, radius=0.55, depth=1.2),
    prim("torus", WHITE, loc=(0, 0, 0.6), major_radius=0.6, minor_radius=0.12, major_segments=16, minor_segments=6),
    prim("torus", WHITE, loc=(0, 0, 1.05), major_radius=0.6, minor_radius=0.12, major_segments=16, minor_segments=6),
    prim("sphere", PINK, loc=(0, 0, 1.4), segments=16, ring_count=6, radius=0.55, scale=(1, 1, 0.5)),
], "Bumper", (0, 0, 0), MAT, r)
export("KK_Bumper", [r, bump]); report["KK_Bumper"] = tri_count([bump])

# 5. Bounce pad: Base + Pad (pad moves on Y when triggered)
clear(); img = make_palette(); MAT = material(img)
r = root("KK_BouncePad")
pbase = join([
    prim("cyl", DMETAL, loc=(0, 0, 0.15), vertices=16, radius=1.1, depth=0.3),
    prim("cyl", YELLOW, loc=(0, 0, 0.32), vertices=16, radius=1.15, depth=0.06),
    prim("torus", METAL, loc=(0, 0, 0.45), major_radius=0.55, minor_radius=0.06, major_segments=12, minor_segments=4),
    prim("torus", METAL, loc=(0, 0, 0.6), major_radius=0.55, minor_radius=0.06, major_segments=12, minor_segments=4),
], "Base", (0, 0, 0), MAT, r)
pad = join([
    prim("cyl", GREEN, loc=(0, 0, 0.78), vertices=16, radius=1.0, depth=0.16),
    prim("cyl", DGREEN, loc=(0, 0, 0.87), vertices=16, radius=0.55, depth=0.02),
], "Pad", (0, 0, 0.7), MAT, r)
export("KK_BouncePad", [r, pbase, pad]); report["KK_BouncePad"] = tri_count([pbase, pad])

# 6. Falling tile: 2x2 m tile, pivot at top centre
clear(); img = make_palette(); MAT = material(img)
r = root("KK_FallingTile")
tile = join([
    prim("cube", ORANGE, loc=(0, 0, -0.2), scale=(1.0, 1.0, 0.2), bevel=0.06),
    prim("cube", DWOOD, loc=(0, 0, -0.5), scale=(0.85, 0.85, 0.1)),
    prim("cube", YELLOW, loc=(0, 0, 0.005), scale=(0.8, 0.08, 0.01)),
    prim("cube", YELLOW, loc=(0, 0, 0.005), scale=(0.08, 0.8, 0.01)),
], "Tile", (0, 0, 0), MAT, r)
export("KK_FallingTile", [r, tile]); report["KK_FallingTile"] = tri_count([tile])

# 7. Floating islands (grass top at z=0, dirt band, rock underside) — arena ground pieces
import random
def island(name, r, seed):
    random.seed(seed)
    clear(); img = make_palette(); MAT = material(img)
    rt = root(name)
    parts = [prim("cyl", GREEN, loc=(0, 0, -0.25), vertices=12, radius=r, depth=0.5),
             prim("cyl", DGREEN, loc=(0, 0, -0.55), vertices=12, radius=r * 1.02, depth=0.12),
             prim("cyl", WOOD, loc=(0, 0, -1.0), vertices=12, radius=r * 0.98, depth=0.8),
             prim("cone", METAL, loc=(0, 0, -1.4 - r * 0.45), rot=(math.pi, 0, 0), vertices=12, radius1=r * 0.95, radius2=r * 0.15, depth=r * 0.9),
             prim("cone", DMETAL, loc=(r * 0.3, -r * 0.2, -1.6 - r * 0.6), rot=(math.pi, 0, 0), vertices=8, radius1=r * 0.4, radius2=0.1, depth=r * 0.7)]
    # rocky lumps on the rim so the silhouette isn't a perfect disc
    for k in range(6):
        a = k / 6 * 2 * math.pi + random.uniform(-0.3, 0.3)
        rr = r * random.uniform(0.95, 1.05)
        parts.append(prim("cube", random.choice([METAL, DMETAL]), loc=(math.cos(a) * rr, math.sin(a) * rr, -1.2),
                          rot=(random.uniform(0, 1), random.uniform(0, 1), a), scale=(0.7, 0.6, 0.6), bevel=0.08))
    o = join(parts, "Island", (0, 0, 0), MAT, rt)
    export(name, [rt, o]); report[name] = tri_count([o])

island("KK_Island_Large", 9.0, 1)
island("KK_Island_Small", 4.5, 2)

# 8. Plank bridge, 8 m long (along Y), pivot at centre of the walking surface
clear(); img = make_palette(); MAT = material(img)
r = root("KK_Bridge")
parts = []
for k in range(10):
    parts.append(prim("cube", WOOD if k % 2 == 0 else DWOOD, loc=(0, -3.6 + k * 0.8, -0.1), rot=(0, 0, random.uniform(-0.04, 0.04)), scale=(1.25, 0.37, 0.1), bevel=0.03))
for sx in (-1.15, 1.15):
    parts.append(prim("cube", DWOOD, loc=(sx, 0, -0.28), scale=(0.08, 4.0, 0.08)))
    for sy in (-4.0, 4.0):
        parts.append(prim("cyl", DWOOD, loc=(sx, sy, 0.2), vertices=6, radius=0.12, depth=1.0))
o = join(parts, "Bridge", (0, 0, 0), MAT, r)
export("KK_Bridge", [r, o]); report["KK_Bridge"] = tri_count([o])

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "Blender/obstacles_last.blend"))
print("KK_REPORT", report)
