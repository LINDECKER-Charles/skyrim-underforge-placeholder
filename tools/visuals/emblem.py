"""The mark of the mod: three claws, one for each totem, in gold once it is brought back. No files of the game are needed.

    blender -b --factory-startup --python-exit-code 3 --python tools/visuals/emblem.py -- docs/images [--device cpu|gpu]
"""
# SPDX-License-Identifier: GPL-3.0-or-later
# Studio, gold and claws of tools/visuals/emblem.py, skyrim-placeholder v1.1.0, by Charles Lindecker.
import argparse
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

SIZE, SAMPLES = 900, 128
YAW, LIFT, SPAN = 20, 7, 3.85  # turn of the emblem and height of the camera, in degrees, then the width it sees
LENS, SENSOR = 85, 36
FOUND = (0, 1, 3)  # the counts of totems that the pictures show
# Place, size, power and colour of the lamps: key, cold edge, warm edge, fill.
LAMPS = [((-4, -5, 4.5), (3, 3), 620, (1.0, 0.86, 0.66)), ((5, 1.5, 2), (1.2, 5), 520, (0.60, 0.80, 1.0)),
         ((-3.5, 4, 3), (1.5, 4), 380, (1.0, 0.92, 0.8)), ((1.5, -6, -1.5), (4, 1), 70, (1.0, 0.8, 0.6))]


# ----------------------------------------------------------------------------------------------------------- material
def add(tree, kind, inputs=None, **props):
    """A node; `inputs` holds values or sockets to link."""
    node = tree.nodes.new(kind)
    for key, value in props.items():
        setattr(node, key, value)
    for key, value in (inputs or {}).items():
        if isinstance(value, bpy.types.NodeSocket):
            tree.links.new(value, node.inputs[key])
        else:
            node.inputs[key].default_value = value
    return node


def ramp(tree, value, low, high):
    return add(tree, "ShaderNodeMapRange", {"Value": value, "From Min": low, "From Max": high}).outputs[0]


def blend(tree, factor, a, b):
    a, b = ((*c, 1) if isinstance(c, tuple) else c for c in (a, b))
    return add(tree, "ShaderNodeMix", {0: factor, 6: a, 7: b}, data_type="RGBA").outputs[2]


def metal(name, colour, patina, edge, roughness):
    """Worn metal: patina in patches and in the hollows, bare on the edges."""
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    tree = material.node_tree
    surface = tree.nodes["Principled BSDF"]
    where = add(tree, "ShaderNodeTexCoord").outputs["Object"]
    patches = add(tree, "ShaderNodeTexNoise", {"Vector": where, "Scale": 5.5, "Detail": 12.0, "Roughness": 0.78}).outputs[0]
    grain = add(tree, "ShaderNodeTexNoise", {"Vector": where, "Scale": 26.0, "Detail": 6.0, "Roughness": 0.7}).outputs[0]
    hollow = add(tree, "ShaderNodeAmbientOcclusion", {"Distance": 0.22}, samples=8).outputs["AO"]
    rounded = add(tree, "ShaderNodeBevel", {"Radius": 0.035}, samples=6).outputs[0]
    facing = add(tree, "ShaderNodeVectorMath", {0: add(tree, "ShaderNodeNewGeometry").outputs["Normal"], 1: rounded},
                 operation="DOT_PRODUCT").outputs["Value"]

    stained = tuple(c * 0.34 + p * 0.66 for c, p in zip(colour, patina))
    base = blend(tree, ramp(tree, patches, 0.62, 0.36), colour, stained)
    base = blend(tree, ramp(tree, hollow, 0.75, 0.25), base, patina)
    base = blend(tree, ramp(tree, facing, 0.995, 0.90), base, edge)
    tree.links.new(base, surface.inputs["Base Color"])
    rough = add(tree, "ShaderNodeMapRange", {"Value": grain, "From Min": 0.3, "From Max": 0.7,
                                             "To Min": roughness, "To Max": roughness + 0.26}).outputs[0]
    tree.links.new(rough, surface.inputs["Roughness"])
    bump = add(tree, "ShaderNodeBump", {"Height": grain, "Strength": 0.16, "Distance": 0.03}).outputs[0]
    tree.links.new(bump, surface.inputs["Normal"])
    surface.inputs["Metallic"].default_value = 1.0
    return material


def ghost():
    """The glass of the casts: clear in its middle, pale blue where it turns away from the eye."""
    material = bpy.data.materials.new("glass")
    material.use_nodes = True
    tree = material.node_tree
    rim = add(tree, "ShaderNodeLayerWeight", {"Blend": 0.42}).outputs["Facing"]
    shine = add(tree, "ShaderNodeBsdfPrincipled", {"Base Color": (0.16, 0.50, 0.80, 1), "Roughness": 0.08,
                                                   "Emission Color": (0.30, 0.66, 0.95, 1), "Emission Strength": 0.16})
    clear = add(tree, "ShaderNodeBsdfTransparent", {"Color": (0.8, 0.93, 1, 1)})
    body = add(tree, "ShaderNodeMapRange", {"Value": rim, "To Min": 0.22, "To Max": 1.0}).outputs[0]
    mixed = add(tree, "ShaderNodeMixShader", {0: body, 1: clear.outputs[0], 2: shine.outputs[0]})
    tree.links.new(mixed.outputs[0], tree.nodes["Material Output"].inputs["Surface"])
    return material


# ----------------------------------------------------------------------------------------------------------- geometry
def ridge(half, depth):
    """Section of a bar whose two faces rise to a ridge: (offset across the bar, depth) points."""
    lip = depth * 0.35
    return [(-half, -lip), (0, -depth), (half, -lip), (half, lip), (0, depth), (-half, lip)]


def sweep(loops, material, place):
    """A faceted bar through loops, capped at both ends."""
    steps, count = len(loops), len(loops[0])
    faces = [(i * count + j, (i + 1) * count + j, (i + 1) * count + (j + 1) % count, i * count + (j + 1) % count)
             for i in range(steps - 1) for j in range(count)]
    faces.extend([tuple(range(count)), tuple(range((steps - 1) * count, steps * count))])
    mesh = bpy.data.meshes.new("bar")
    mesh.from_pydata([point for loop in loops for point in loop], [], faces)
    work = bmesh.new()
    work.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(work, faces=work.faces)
    work.to_mesh(mesh)
    work.free()
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    mesh.materials.append(material)
    bar = bpy.data.objects.new("bar", mesh)
    bar.matrix_world = place
    bpy.context.scene.collection.objects.link(bar)
    edges = bar.modifiers.new("bevel", "BEVEL")
    edges.width, edges.segments, edges.limit_method, edges.angle_limit = 0.014, 3, "ANGLE", math.radians(32)
    bar.modifiers.new("normals", "WEIGHTED_NORMAL").keep_sharp = True


def claws(materials, place):
    """Three curved blades, one per material, each tapering from a central ridge to two sharp tips."""
    for i, material in enumerate(materials):
        loops = []
        for step in range(65):
            t = step / 64
            x = (i - 1) * 0.25 + 0.16 - 0.32 * t + 0.1 * math.sin(math.pi * t)
            z = (0.5 - abs(i - 1)) * 0.12 + (0.5 - t) * 0.92
            width = max(0.008, 0.21 * math.sin(math.pi * t) ** 0.8)
            loops.append([(x * 3.2 + d, y, z * 3.2) for d, y in ridge(width, 1.12 * width)])
        sweep(loops, material, place)


# ------------------------------------------------------------------------------------------------------------- studio
def aim(thing, at):
    thing.location = at
    thing.rotation_euler = (-Vector(at)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(thing)


def studio():
    scene = bpy.context.scene
    lift = math.radians(LIFT)
    scene.camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    scene.camera.data.lens, scene.camera.data.sensor_width = LENS, SENSOR
    aim(scene.camera, Vector((0, -math.cos(lift), math.sin(lift))) * SPAN * LENS / SENSOR)
    for at, size, power, colour in LAMPS:
        lamp = bpy.data.lights.new("lamp", "AREA")
        lamp.shape, lamp.size, lamp.size_y, lamp.energy, lamp.color = "RECTANGLE", *size, power, colour
        aim(bpy.data.objects.new("lamp", lamp), at)
    scene.world = bpy.data.worlds.new("world")
    scene.world.use_nodes = True
    tree = scene.world.node_tree
    up = add(tree, "ShaderNodeSeparateXYZ", {"Vector": add(tree, "ShaderNodeTexCoord").outputs["Generated"]}).outputs[2]
    sky = blend(tree, ramp(tree, up, -0.25, 0.55), (0.030, 0.020, 0.012), (0.42, 0.46, 0.52))
    tree.links.new(sky, tree.nodes["Background"].inputs["Color"])
    tree.nodes["Background"].inputs["Strength"].default_value = 0.7


def settings(device):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    if device == "gpu":
        cycles = bpy.context.preferences.addons["cycles"].preferences
        cycles.compute_device_type = "OPTIX"
        cycles.get_devices()
        for found in cycles.devices:
            found.use = found.type == "OPTIX"
    scene.cycles.device = device.upper()
    scene.cycles.samples, scene.cycles.use_denoising, scene.cycles.max_bounces = SAMPLES, True, 6
    scene.render.film_transparent = True
    scene.render.resolution_x = scene.render.resolution_y = SIZE
    scene.render.image_settings.file_format, scene.render.image_settings.color_mode = "PNG", "RGBA"
    scene.view_settings.look, scene.view_settings.exposure = "AgX - Medium High Contrast", 0.35


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("out", type=Path)
    parser.add_argument("--device", choices=("cpu", "gpu"), default="cpu")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    args.out.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    settings(args.device)
    studio()
    gold = metal("gold", (0.95, 0.62, 0.20), (0.32, 0.17, 0.05), (1.0, 0.86, 0.50), 0.20)
    glass = ghost()
    place = Matrix.Rotation(math.radians(-YAW), 4, "Z")
    for found in FOUND:
        claws([gold] * found + [glass] * (3 - found), place)
        bpy.context.scene.render.filepath = str((args.out / f"emblem-claws-{found}.png").resolve())
        bpy.ops.render.render(write_still=True)
        for obj in list(bpy.context.scene.objects):
            if obj.type == "MESH":
                bpy.data.objects.remove(obj, do_unlink=True)


main()
