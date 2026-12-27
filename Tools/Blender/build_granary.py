"""Builds the granary combat space and its props, exports FBX for Unity, renders previews.

Run from the repository root:
  blender --background --factory-startup --python Tools/Blender/build_granary.py -- --out <folder>

Conventions: 1 unit = 1 metre, origin on the floor, front of the building faces -Y in
Blender. Everything shares one palette texture, so the whole set is a single material.
"""
import argparse
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

SEED = 7
HALF_W, HALF_L = 6.0, 9.0   # interior is 12 x 18 m so a third-person camera fits
WALL_H, RIDGE_H = 4.2, 8.0
DOOR_W, DOOR_H = 3.2, 3.2
CELL = 8                    # palette cell size in pixels

PALETTE = {
    "wood": (0.36, 0.25, 0.19), "wood_light": (0.46, 0.33, 0.24),
    "wood_dark": (0.20, 0.16, 0.17),
    "plank": (0.35, 0.27, 0.23), "plank_light": (0.39, 0.31, 0.26),
    "plank_dark": (0.31, 0.235, 0.21), "roof": (0.24, 0.29, 0.42),
    "roof_light": (0.31, 0.37, 0.51), "roof_dark": (0.17, 0.21, 0.33),
    "stone": (0.45, 0.47, 0.52), "stone_dark": (0.33, 0.35, 0.42),
    "sack": (0.66, 0.56, 0.40), "sack_light": (0.75, 0.66, 0.49),
    "sack_dark": (0.54, 0.44, 0.32), "rope": (0.72, 0.60, 0.38),
    "brass": (0.78, 0.60, 0.28), "glow": (1.00, 0.80, 0.42),
    "ground": (0.30, 0.34, 0.33), "iron": (0.20, 0.21, 0.27),
}
COLORS = list(PALETTE)
rng = random.Random(SEED)


class Builder:
    """Collects primitives into one mesh and paints them from the palette."""

    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def _paint(self, faces, color):
        u = (COLORS.index(color) + 0.5) / len(COLORS)
        for face in faces:
            for loop in face.loops:
                loop[self.uv].uv = (u, 0.5)

    def _absorb(self, part, color, matrix):
        part.transform(matrix)
        mesh = bpy.data.meshes.new("tmp")
        part.to_mesh(mesh)
        part.free()
        before = len(self.bm.faces)
        self.bm.from_mesh(mesh)
        bpy.data.meshes.remove(mesh)
        self.bm.faces.ensure_lookup_table()
        self._paint(self.bm.faces[before:], color)

    def box(self, size, center, color, rot=(0, 0, 0), bevel=0.02):
        part = bmesh.new()
        bmesh.ops.create_cube(part, size=1.0)
        part.transform(Matrix.Diagonal((*size, 1.0)))
        if bevel:
            bmesh.ops.bevel(part, geom=part.edges[:], offset=min(bevel, min(size) * 0.3),
                            segments=1, affect="EDGES")
        self._absorb(part, color, _place(center, rot))

    def cylinder(self, r1, r2, depth, center, color, rot=(0, 0, 0), sides=10):
        part = bmesh.new()
        bmesh.ops.create_cone(part, cap_ends=True, segments=sides,
                              radius1=r1, radius2=r2, depth=depth)
        self._absorb(part, color, _place(center, rot))

    def sack(self, center, color, rot_z=0.0, scale=1.0):
        part = bmesh.new()
        bmesh.ops.create_cube(part, size=1.0)
        bmesh.ops.subdivide_edges(part, edges=part.edges[:], cuts=3, use_grid_fill=True)
        for v in part.verts:
            sphere = v.co.normalized() * 0.62
            v.co = v.co.lerp(sphere, 0.55)
            v.co.z *= 1.0 - 0.25 * abs(v.co.x)   # pinch toward the tied ends
            v.co += Vector(rng.uniform(-0.012, 0.012) for _ in range(3))
        part.transform(Matrix.Diagonal((0.95 * scale, 0.60 * scale, 0.42 * scale, 1.0)))
        self._absorb(part, color, _place(center, (0, 0, rot_z)))

    def finish(self):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces[:])
        mesh = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        obj = bpy.data.objects.new(self.name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


def _place(center, rot):
    from mathutils import Euler
    return Matrix.Translation(center) @ Euler(rot).to_matrix().to_4x4()


def shade(base):
    return rng.choice([base, base, base, f"{base}_light", f"{base}_dark"])


def planks_x(b, x0, x1, y, z0, z1, step=0.3):
    count = max(1, round((x1 - x0) / step))
    w = (x1 - x0) / count
    for i in range(count):
        b.box((w * 0.97, 0.12, z1 - z0), (x0 + w * (i + 0.5), y, (z0 + z1) / 2), shade("plank"))


def build_shell():
    b = Builder("SM_Granary_Shell")
    # Stone footing and plank floor
    b.box((2 * HALF_W + 0.8, 2 * HALF_L + 0.8, 0.3), (0, 0, -0.2), "stone_dark")
    for i in range(40):
        w = 2 * HALF_W / 40
        b.box((w * 0.97, 2 * HALF_L, 0.06), (-HALF_W + w * (i + 0.5), 0, -0.03), shade("plank"), bevel=0)
    # Long walls
    for side in (-1, 1):
        count = 60
        w = 2 * HALF_L / count
        for i in range(count):
            b.box((0.12, w * 0.97, WALL_H), (side * HALF_W, -HALF_L + w * (i + 0.5), WALL_H / 2), shade("plank"))
        b.box((0.3, 2 * HALF_L + 0.3, 0.5), (side * HALF_W, 0, 0.2), "stone")
    # Back wall, and front wall around the doorway
    planks_x(b, -HALF_W, HALF_W, HALF_L, 0, WALL_H)
    planks_x(b, -HALF_W, -DOOR_W / 2, -HALF_L, 0, WALL_H)
    planks_x(b, DOOR_W / 2, HALF_W, -HALF_L, 0, WALL_H)
    planks_x(b, -DOOR_W / 2, DOOR_W / 2, -HALF_L, DOOR_H, WALL_H)
    # Gable ends follow the roof slope
    count = 40
    w = 2 * HALF_W / count
    for y in (-HALF_L, HALF_L):
        for i in range(count):
            x = -HALF_W + w * (i + 0.5)
            h = (RIDGE_H - WALL_H) * (1 - abs(x) / HALF_W)
            if h > 0.1:
                b.box((w * 0.97, 0.12, h), (x, y, WALL_H + h / 2), shade("plank"))
    # Door frame
    for side in (-1, 1):
        b.box((0.28, 0.36, DOOR_H + 0.2), (side * (DOOR_W / 2 + 0.1), -HALF_L, DOOR_H / 2), "wood_dark")
    b.box((DOOR_W + 0.9, 0.36, 0.3), (0, -HALF_L, DOOR_H + 0.12), "wood_dark")
    return b.finish()


def build_frame():
    b = Builder("SM_Granary_Frame")
    for y in range(-8, 9, 4):
        for side in (-1, 1):
            b.box((0.32, 0.32, WALL_H), (side * (HALF_W - 0.3), y, WALL_H / 2), "wood_dark", bevel=0.04)
            brace = math.radians(45) * side
            b.box((0.18, 0.18, 1.5), (side * (HALF_W - 0.85), y, WALL_H - 0.5), "wood_dark", rot=(0, -brace, 0))
        b.box((2 * HALF_W - 0.5, 0.34, 0.38), (0, y, WALL_H - 0.12), "wood_dark", bevel=0.04)
        b.box((0.26, 0.26, RIDGE_H - WALL_H), (0, y, (RIDGE_H + WALL_H) / 2 - 0.1), "wood_dark")
    b.box((0.3, 2 * HALF_L + 1, 0.3), (0, 0, RIDGE_H - 0.25), "wood_dark")
    return b.finish()


def build_roof():
    """Rows of tiles, with one opening near the back."""
    b = Builder("SM_Granary_Roof")
    run, rise = HALF_W + 0.7, (RIDGE_H - WALL_H) * (HALF_W + 0.7) / HALF_W
    slope = math.atan2(rise, run)
    length = math.hypot(run, rise)
    rows, cols = 14, 32
    for side in (-1, 1):
        for r in range(rows):
            d = length * (r + 0.5) / rows
            x = side * math.cos(slope) * d
            z = RIDGE_H + 0.12 - math.sin(slope) * d
            for c in range(cols):
                y = -HALF_L - 0.6 + (2 * HALF_L + 1.2) * (c + 0.5) / cols
                if side == 1 and 2 <= r <= 5 and 4.0 < y < 6.6:
                    continue
                b.box((length / rows * 1.12, (2 * HALF_L + 1.2) / cols * 0.96, 0.09), (x, y, z),
                      shade("roof"), rot=(0, side * (slope + 0.05), 0), bevel=0)
    b.box((0.5, 2 * HALF_L + 1.3, 0.22), (0, 0, RIDGE_H + 0.2), "roof_dark")
    return b.finish()


def build_sacks():
    single = Builder("SM_Sack")
    single.sack((0, 0, 0.2), "sack")
    pile = Builder("SM_SackPile")
    for layer, n in enumerate((4, 3, 2)):
        for i in range(n):
            for row in range(2):
                pile.sack(((i - (n - 1) / 2) * 0.85, (row - 0.5) * 0.58, 0.2 + layer * 0.36),
                          shade("sack"), rng.uniform(-0.12, 0.12))
    return single.finish(), pile.finish()


def build_lantern():
    b = Builder("SM_Lantern")
    b.box((0.26, 0.26, 0.05), (0, 0, 0.03), "iron")
    b.box((0.16, 0.16, 0.26), (0, 0, 0.19), "glow", bevel=0.03)
    for sx in (-1, 1):
        for sy in (-1, 1):
            b.box((0.025, 0.025, 0.3), (sx * 0.11, sy * 0.11, 0.19), "iron", bevel=0)
    b.cylinder(0.2, 0.03, 0.14, (0, 0, 0.41), "iron", sides=4, rot=(0, 0, math.radians(45)))
    return b.finish()


def build_handbell():
    b = Builder("SM_HandBell")
    b.cylinder(0.11, 0.06, 0.14, (0, 0, 0.09), "brass", sides=14)
    b.cylinder(0.13, 0.11, 0.03, (0, 0, 0.015), "brass", sides=14)
    b.cylinder(0.022, 0.022, 0.16, (0, 0, 0.24), "wood_dark", sides=8)
    b.cylinder(0.03, 0.03, 0.04, (0, 0, 0.18), "rope", sides=8)
    return b.finish()


def build_nametag():
    b = Builder("SM_NameTag")
    b.box((0.07, 0.012, 0.11), (0, 0, 0.055), "wood_light", bevel=0.004)
    b.cylinder(0.006, 0.006, 0.05, (0, 0, 0.13), "rope", sides=6)
    return b.finish()


def build_bench():
    b = Builder("SM_Bench")
    b.box((1.8, 0.42, 0.08), (0, 0, 0.46), "wood_light")
    for x in (-0.7, 0.7):
        b.box((0.1, 0.36, 0.42), (x, 0, 0.21), "wood_dark")
    return b.finish()


def make_material(path):
    width = CELL * len(COLORS)
    img = bpy.data.images.new("T_Palette", width, CELL)
    row = []
    for name in COLORS:
        row += [*PALETTE[name], 1.0] * CELL
    img.pixels = row * CELL
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    mat = bpy.data.materials.new("M_Palette")
    mat.use_nodes = True
    tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
    tex.image = img
    tex.interpolation = "Closest"
    bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    return mat, img


def export(obj, folder):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=os.path.join(folder, obj.name + ".fbx"), use_selection=True,
                             object_types={"MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             mesh_smooth_type="FACE", path_mode="STRIP")


def triangles(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def toon_material(img, shadow, mid, light):
    """Preview only: approximates the stepped shading planned for Unity."""
    mat = bpy.data.materials.new("Preview_Toon")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image, tex.interpolation = img, "Closest"
    diffuse = nt.nodes.new("ShaderNodeBsdfDiffuse")
    diffuse.inputs["Color"].default_value = (1, 1, 1, 1)
    to_rgb = nt.nodes.new("ShaderNodeShaderToRGB")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.interpolation = "CONSTANT"
    ramp.color_ramp.elements[0].color = (*shadow, 1)
    ramp.color_ramp.elements[1].position = 0.10
    ramp.color_ramp.elements[1].color = (*mid, 1)
    ramp.color_ramp.elements.new(0.42).color = (*light, 1)
    mix = nt.nodes.new("ShaderNodeVectorMath")
    mix.operation = "MULTIPLY"
    emit = nt.nodes.new("ShaderNodeEmission")
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(diffuse.outputs[0], to_rgb.inputs[0])
    nt.links.new(to_rgb.outputs[0], ramp.inputs[0])
    nt.links.new(ramp.outputs[0], mix.inputs[0])
    nt.links.new(tex.outputs[0], mix.inputs[1])
    nt.links.new(mix.outputs[0], emit.inputs[0])
    nt.links.new(emit.outputs[0], out.inputs[0])
    return mat


def glow_material():
    mat = bpy.data.materials.new("Preview_Glow")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    emit = nt.nodes.new("ShaderNodeEmission")
    emit.inputs[0].default_value = (1.0, 0.72, 0.32, 1)
    emit.inputs[1].default_value = 3.0
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(emit.outputs[0], out.inputs[0])
    return mat


def add_light(kind, location, energy, rot=(0, 0, 0), size=0.2):
    data = bpy.data.lights.new("Preview_Light", kind)
    data.energy = energy
    if kind == "POINT":
        data.shadow_soft_size = size
    obj = bpy.data.objects.new("Preview_Light", data)
    obj.location, obj.rotation_euler = location, rot
    bpy.context.scene.collection.objects.link(obj)
    return obj


def render(path, eye, target, lens):
    scene = bpy.context.scene
    cam = bpy.data.objects.new("Preview_Cam", bpy.data.cameras.new("Preview_Cam"))
    cam.data.lens = lens
    cam.location = eye
    cam.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(cam)
    scene.camera = cam
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def instance(src, location, rot_z=0.0, scale=1.0):
    obj = src.copy()
    obj.location, obj.rotation_euler, obj.scale = location, (0, 0, rot_z), (scale,) * 3
    bpy.context.scene.collection.objects.link(obj)
    return obj


def preview(assets, img, folder):
    scene = bpy.context.scene
    engines = bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items.keys()
    scene.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in engines else "BLENDER_EEVEE_NEXT"
    scene.render.resolution_x, scene.render.resolution_y = 1600, 900
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("Preview_World")
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    scene.world = world

    for key in ("SM_Sack", "SM_SackPile", "SM_Lantern", "SM_HandBell", "SM_NameTag", "SM_Bench"):
        assets[key].hide_render = True
    placed = []
    pile = assets["SM_SackPile"]
    for y in (-5.8, -2.0, 2.0, 6.0):
        placed.append(instance(pile, (-4.9, y, 0), math.radians(90)))
        placed.append(instance(pile, (4.9, y + 0.4, 0), math.radians(90)))
    placed += [instance(pile, (x, 8.2, 0)) for x in (-1.9, 1.9)]
    placed += [instance(assets["SM_Sack"], p, r) for p, r in
               (((-3.6, -4.1, 0), 0.4), ((3.7, 3.9, 0), 1.2), ((-3.5, 3.8, 0), 2.2))]
    placed.append(instance(assets["SM_Bench"], (3.9, -10.6, 0)))
    placed.append(instance(assets["SM_HandBell"], (4.3, -10.6, 0.5)))
    lamps = [(-2.3, -9.4, 2.4), (2.3, -9.4, 2.4), (-5.3, -4.0, 2.4), (5.3, 0.0, 2.4), (-5.3, 4.0, 2.4)]
    placed += [instance(assets["SM_Lantern"], p) for p in lamps]
    for p in placed:
        p.hide_render = False
    ground = Builder("Preview_Ground")
    ground.box((60, 60, 0.1), (0, 0, -0.3), "ground", bevel=0)
    placed.append(ground.finish())

    glow = glow_material()
    for p in lamps:
        bulb = bpy.data.objects.new("Preview_Bulb", bpy.data.meshes.new("Preview_Bulb"))
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=0.18)
        bm.to_mesh(bulb.data)
        bm.free()
        bulb.data.materials.append(glow)
        bulb.location = (p[0], p[1], p[2] + 0.19)
        scene.collection.objects.link(bulb)

    visible = [assets[k] for k in ("SM_Granary_Shell", "SM_Granary_Frame", "SM_Granary_Roof")] + placed

    def dress(mat):
        for obj in visible:
            obj.data.materials.clear()
            obj.data.materials.append(mat)

    dress(toon_material(img, (0.42, 0.36, 0.62), (0.95, 0.72, 0.66), (1.5, 1.15, 0.85)))
    bg.inputs[0].default_value = (0.86, 0.50, 0.38, 1)
    bg.inputs[1].default_value = 0.35
    sun = add_light("SUN", (0, 0, 20), 2.6, rot=(math.radians(62), 0, math.radians(-42)))
    render(os.path.join(folder, "preview_exterior_dusk.png"), (-9.5, -24, 4.2), (0.4, -5, 3.0), 32)

    bpy.data.objects.remove(sun)
    dress(toon_material(img, (0.20, 0.22, 0.46), (0.62, 0.52, 0.66), (1.5, 1.12, 0.74)))
    bg.inputs[0].default_value = (0.30, 0.36, 0.62, 1)
    bg.inputs[1].default_value = 0.12
    for p in lamps[2:]:
        add_light("POINT", (p[0] * 0.85, p[1], p[2] + 0.5), 420, size=0.3)
    add_light("SPOT", (3.2, 5.3, 9.5), 2500)
    render(os.path.join(folder, "preview_interior_night.png"), (0.8, -8.2, 2.5), (-0.2, 4.0, 2.2), 22)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    parser = argparse.ArgumentParser()
    parser.add_argument("--out", required=True)
    out = os.path.abspath(parser.parse_args(argv).out)
    os.makedirs(out, exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    assets = {o.name: o for o in (build_shell(), build_frame(), build_roof(), *build_sacks(),
                                  build_lantern(), build_handbell(), build_nametag(), build_bench())}
    mat, img = make_material(os.path.join(out, "T_Palette.png"))
    for obj in assets.values():
        obj.data.materials.append(mat)
        export(obj, out)
        print(f"ASSET {obj.name} tris={triangles(obj)} size={tuple(round(d, 2) for d in obj.dimensions)}")
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "granary.blend"))
    preview(assets, img, out)
    print("BUILD_OK")


main()
