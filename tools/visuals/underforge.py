"""Blender side of the pictures: assembles the Underforge that export.cs wrote, then renders views of its stands.

    blender -b --factory-startup --python underforge.py -- WORK SHOTS.json OUT_DIR [--draft] [--only a,b]

PYNIFLY names the folder that holds io_scene_nifly. Each totem is there twice, in glass and for real: a shot says which
ones are found. Next to each picture, a JSON file tells where its totems stand on it: [left, top, right, bottom], from 0
to 1. Units: 1 Blender metre = 100 game units.
"""
import json
import math
import os
import sys
from pathlib import Path

import bpy
import numpy as np
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Euler, Matrix, Vector

UNIT = 0.01

# The game fades its beams of light where they meet a wall and near the eye. A renderer does not: they are drawn thinner, and
# the sheets of mist, which would cut the room with straight lines, are left out.
HAZE, LEFT_OUT = 0.3, ("fxmist",)

# Flags of the shaders of the game.
F1_VERTEX_ALPHA, F1_ENVMAP, F1_MODEL_NORMALS, F1_REFRACTION = 1 << 3, 1 << 7, 1 << 12, 1 << 15 | 1 << 16
F1_OWN_EMIT, F1_DECAL = 1 << 22, 1 << 26 | 1 << 27
F2_VERTEX_COLOURS, F2_GLOW, F2_TREE = 1 << 5, 1 << 6, 1 << 29


def linear(colour):
    """8-bit sRGB components to linear."""
    return [(v / 255 / 12.92) if v <= 10 else ((v / 255 + 0.055) / 1.055) ** 2.4 for v in colour]


def matrix(buffer):
    r, t, s = buffer.rotation, buffer.translation, buffer.scale
    return Matrix.Translation((t[0], t[1], t[2])) @ Matrix([[r[i][j] * s for j in range(3)] for i in range(3)]).to_4x4()


def placement(thing):
    """World matrix of a reference: clockwise angles, applied Z then Y then X."""
    turn = Euler([-a for a in thing["rotation"]], "ZYX").to_matrix().to_4x4()
    return Matrix.Translation(Vector(thing["position"]) * UNIT) @ turn @ Matrix.Scale(thing["scale"] * UNIT, 4)


def texture_file(path):
    path = (path or "").replace("\\", "/").lower().strip()
    at = path.rfind("textures/")
    return None if not path else path[at:] if at >= 0 else "textures/" + path.lstrip("/")


def surroundings(file):
    """A cube map of the game (square DXT1 faces) as a panorama that the renderer can look up by direction."""
    if file.name in bpy.data.images:
        return bpy.data.images[file.name]
    raw = file.read_bytes()
    side, blocks = int.from_bytes(raw[16:20], "little"), int.from_bytes(raw[16:20], "little") // 4
    if raw[84:88] != b"DXT1":
        raise ValueError(f"{file.name}: DXT1 expected")
    stride = (len(raw) - 128) // 6
    faces = np.zeros((6, side, side, 3))
    for f in range(6):
        for b in range(blocks * blocks):
            at = 128 + f * stride + b * 8
            ends = [int.from_bytes(raw[at + i:at + i + 2], "little") for i in (0, 2)]
            c0, c1 = (np.array([(c >> 11) / 31, (c >> 5 & 63) / 63, (c & 31) / 31]) for c in ends)
            ramp = [c0, c1, (2 * c0 + c1) / 3, (c0 + 2 * c1) / 3] if ends[0] > ends[1] else [c0, c1, (c0 + c1) / 2, c0 * 0]
            bits = int.from_bytes(raw[at + 4:at + 8], "little")
            for i in range(16):
                faces[f, b // blocks * 4 + i // 4, b % blocks * 4 + i % 4] = ramp[bits >> 2 * i & 3]
    around, up = np.meshgrid((np.arange(256) + 0.5) / 256 * 2 * np.pi - np.pi, (np.arange(128) + 0.5) / 128 * np.pi - np.pi / 2)
    ray = np.stack([np.cos(up) * np.cos(around), np.cos(up) * np.sin(around), np.sin(up)], -1)
    axis = np.abs(ray).argmax(-1)
    main = np.take_along_axis(ray, axis[..., None], -1)[..., 0]
    across = np.where(axis == 0, ray[..., 1], ray[..., 0]) / np.abs(main)
    along = np.where(axis == 2, ray[..., 1], ray[..., 2]) / np.abs(main)
    column, row = (np.clip(((v + 1) / 2 * side).astype(int), 0, side - 1) for v in (across, along))
    seen = faces[axis * 2 + (main < 0), row, column]
    image = bpy.data.images.new(file.name, 256, 128)
    image.pixels.foreach_set(np.concatenate([seen, np.ones((128, 256, 1))], -1).astype(np.float32).ravel())
    image.pack()
    return image


class Materials:
    """One material for each distinct surface."""

    def __init__(self, data):
        self.data, self.cache = data, {}

    def get(self, surface):
        key = json.dumps(surface, sort_keys=True)
        if key not in self.cache:
            self.cache[key] = self.make(**surface)
        return self.cache[key]

    def make(self, effect, diffuse, normal, glow, env_scale, env_map, env_mask, colours, vertex_alpha, own_emit, emissive, strength, gloss, specular, alpha, blend, cut):
        mat = bpy.data.materials.new("surface")
        mat.use_nodes = True
        nodes, links = mat.node_tree.nodes, mat.node_tree.links
        nodes.clear()
        out, bsdf = nodes.new("ShaderNodeOutputMaterial"), nodes.new("ShaderNodeBsdfPrincipled")
        links.new(bsdf.outputs[0], out.inputs["Surface"])

        def node(kind, operation, *values):
            n = nodes.new(kind)
            n.operation = operation
            for socket, value in zip(n.inputs, values):
                if isinstance(value, bpy.types.NodeSocket):
                    links.new(value, socket)
                else:
                    socket.default_value = value
            return n.outputs[0]

        def picture(path, colour):
            if not path or not (self.data / path).is_file():
                return None
            n = nodes.new("ShaderNodeTexImage")
            n.image = bpy.data.images.load(str(self.data / path), check_existing=True)
            n.image.colorspace_settings.name = "sRGB" if colour else "Non-Color"
            n.image.alpha_mode = "CHANNEL_PACKED"
            return n

        base = picture(diffuse, True)
        paint = base.outputs["Color"] if base else (0.5, 0.5, 0.5)
        opacity = base.outputs["Alpha"] if base else 1.0
        if colours:
            attribute = nodes.new("ShaderNodeVertexColor")
            attribute.layer_name = "Col"
            tint = attribute.outputs["Color"]
            if blend and env_scale and own_emit:  # the game tints the glass before any conversion to linear light
                tint = node("ShaderNodeVectorMath", "POWER", tint, (2.2,) * 3)
            paint = node("ShaderNodeVectorMath", "MULTIPLY", paint, tint)
            if vertex_alpha:
                opacity = node("ShaderNodeMath", "MULTIPLY", opacity, attribute.outputs["Alpha"])
        if effect:  # flames, glows, mist: seen, but the lamps of the cell give the light
            bsdf.inputs["Base Color"].default_value = (0, 0, 0, 1)
            links.new(node("ShaderNodeVectorMath", "MULTIPLY", paint, emissive), bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = min(strength, 2.0)
            bsdf.inputs["Specular IOR Level"].default_value = 0
            mat.cycles.emission_sampling = "NONE"
            links.new(node("ShaderNodeMath", "MULTIPLY", opacity, alpha * HAZE), bsdf.inputs["Alpha"])
            return mat

        if not diffuse:  # the water of the basin
            bsdf.inputs["Base Color"].default_value, bsdf.inputs["Roughness"].default_value = (0.006, 0.012, 0.011, 1), 0.08
            return mat
        if isinstance(paint, bpy.types.NodeSocket):
            links.new(paint, bsdf.inputs["Base Color"])
        relief = picture(normal, False)
        shine = None
        if relief:
            split, join, bump = nodes.new("ShaderNodeSeparateColor"), nodes.new("ShaderNodeCombineColor"), nodes.new("ShaderNodeNormalMap")
            links.new(relief.outputs["Color"], split.inputs[0])
            links.new(split.outputs[0], join.inputs[0])
            links.new(node("ShaderNodeMath", "SUBTRACT", 1.0, split.outputs[1]), join.inputs[1])  # green points down in the game
            links.new(split.outputs[2], join.inputs[2])
            links.new(join.outputs[0], bump.inputs["Color"])
            links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
            shine = relief.outputs["Alpha"]
        rough = max(0.25, 1.0 - math.sqrt(max(gloss, 1.0) / 1000) * 1.6)
        level = min(1.0, specular) * 0.5
        glass = blend and env_scale and own_emit
        if glass:
            # The game draws no back face. Seen here, they would make the glass look almost solid.
            opacity = node("ShaderNodeMath", "MULTIPLY", opacity, node("ShaderNodeMath", "SUBTRACT", 1.0, nodes.new("ShaderNodeNewGeometry").outputs["Backfacing"]))
            bsdf.inputs["Roughness"].default_value = 0.12
            bsdf.inputs["Specular IOR Level"].default_value = 0.5
            # The game adds its picture of the surroundings to the colour, by the light that the shape gets.
            around = nodes.new("ShaderNodeTexEnvironment")
            around.image = surroundings(self.data / env_map)
            links.new(nodes.new("ShaderNodeTexCoord").outputs["Reflection"], around.inputs["Vector"])
            reflected = node("ShaderNodeVectorMath", "MULTIPLY", around.outputs["Color"], (env_scale,) * 3)
            links.new(node("ShaderNodeVectorMath", "ADD", paint, reflected), bsdf.inputs["Base Color"])
            links.new(node("ShaderNodeVectorMath", "MULTIPLY", paint, emissive), bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = strength
        else:
            bsdf.inputs["Roughness"].default_value = min(rough, 0.4) if env_scale else rough
            if shine is not None:
                links.new(node("ShaderNodeMath", "MULTIPLY", shine, level), bsdf.inputs["Specular IOR Level"])
            else:
                bsdf.inputs["Specular IOR Level"].default_value = level * 0.4
            if env_scale:
                mask = picture(env_mask, False)
                source = mask.outputs["Color"] if mask else shine
                if source is not None:
                    links.new(node("ShaderNodeMath", "MULTIPLY", source, min(0.85, env_scale * 0.6)), bsdf.inputs["Metallic"])
            lit = picture(glow, True)
            if lit:
                links.new(node("ShaderNodeVectorMath", "MULTIPLY", lit.outputs["Color"], emissive), bsdf.inputs["Emission Color"])
                bsdf.inputs["Emission Strength"].default_value = min(strength, 6.0)
        if blend and cut is not None:  # the game compares the opacity of the whole material
            kept = node("ShaderNodeMath", "GREATER_THAN", node("ShaderNodeMath", "MULTIPLY", opacity, alpha), cut)
            links.new(node("ShaderNodeMath", "MULTIPLY", kept, node("ShaderNodeMath", "MULTIPLY", opacity, alpha)), bsdf.inputs["Alpha"])
        elif cut is not None:
            links.new(node("ShaderNodeMath", "GREATER_THAN", opacity, max(cut, 0.02)), bsdf.inputs["Alpha"])
        elif blend:
            links.new(node("ShaderNodeMath", "MULTIPLY", opacity, alpha), bsdf.inputs["Alpha"])
        return mat


class Meshes:
    def __init__(self, data):
        sys.path.insert(0, os.environ["PYNIFLY"])
        from io_scene_nifly.pyn.pynifly import NifFile
        self.open, self.data, self.materials = NifFile, data, Materials(data)
        self.cache, self.unread = {}, {}

    def get(self, model, swaps=None):
        key = (model, json.dumps(swaps))
        if key not in self.cache:
            try:
                nif = self.open(str(self.data / model))
                maps = {s["shape"]: s["maps"] for s in swaps or []}
                parts = [p for p in (self.part(nif, s, maps.get(s.name) or []) for s in nif.shapes) if p]
                self.cache[key] = self.join(Path(model).stem, parts) if parts else None
            except Exception as e:  # noqa: BLE001 - one unreadable mesh must not stop the scene; it is reported
                self.cache[key], self.unread[model] = None, f"{type(e).__name__}: {e}"
        return self.cache[key]

    def part(self, nif, shape, swap):
        node, place = shape, matrix(shape.transform)
        while node is not None:
            if node.flags & 1 or "editormarker" in (node.name or "").lower() or node.blockname == "NiBillboardNode":
                return None
            node = node.parent
            if node is not None and node.name != nif.rootName:
                place = matrix(node.transform) @ place
        surface = self.surface(shape, swap)
        if surface is None or not shape.verts or not shape.tris:
            return None
        p = shape.shader.properties
        turned = place.to_3x3()
        normals = [(turned @ Vector(n)).normalized() for n in shape.normals or []] if not p.Shader_Flags_1 & F1_MODEL_NORMALS else []
        verts = [place @ Vector(v) for v in shape.verts]
        if p.Shader_Flags_1 & F1_DECAL and len(normals) == len(verts):
            verts = [v + n * 0.4 for v, n in zip(verts, normals)]
        uvs = [(u * p.UV_Scale_U + p.UV_Offset_U, 1 - (v * p.UV_Scale_V + p.UV_Offset_V)) for u, v in shape.uvs]
        return verts, normals, uvs, shape.colors, shape.tris, self.materials.get(surface)

    @staticmethod
    def surface(shape, swap):
        """What the shader of the game does with the shape, reduced to what the renderer uses."""
        if not shape.shader_block_name:
            return None
        p = shape.shader.properties
        f1, f2 = p.Shader_Flags_1, p.Shader_Flags_2
        if f1 & F1_REFRACTION:
            return None
        maps = {k: texture_file(v) for k, v in shape.shader.textures.items()}
        effect = shape.shader_block_name == "BSEffectShaderProperty"
        alpha = shape.alpha_property.properties if shape.has_alpha_property else None
        swap = swap + [None] * 2
        return {
            "effect": effect,
            "diffuse": swap[0] or maps.get("Diffuse"),
            "normal": None if f1 & F1_MODEL_NORMALS else swap[1] or maps.get("Normal"),
            "glow": maps.get("Glow") if f2 & F2_GLOW else None,
            "env_scale": round(p.Env_Map_Scale, 2) if f1 & F1_ENVMAP and not effect else 0,
            "env_map": maps.get("EnvMap"),
            "env_mask": maps.get("EnvMask"),
            "colours": bool(f2 & F2_VERTEX_COLOURS and shape.properties.hasVertexColors),
            "vertex_alpha": bool(f1 & F1_VERTEX_ALPHA) and not f2 & F2_TREE,
            "own_emit": bool(f1 & F1_OWN_EMIT),
            "emissive": [round(p.Emissive_Color[i], 3) for i in range(3)],
            "strength": round(p.Emissive_Mult, 3),
            "gloss": 0 if effect else round(p.Glossiness, 1),
            "specular": 0 if effect else round(p.Spec_Str, 2),
            "alpha": round(p.Emissive_Color[3], 3) if effect else round(min(1.0, p.Alpha), 3),
            "blend": bool(alpha and alpha.flags & 1),
            "cut": round(alpha.threshold / 255, 3) if alpha and alpha.flags & 1 << 9 and not effect else None,
        }

    @staticmethod
    def join(name, parts):
        verts, faces, materials, index = [], [], [], []
        for v, _, _, _, tris, mat in parts:
            base = len(verts)
            verts.extend(v)
            if mat not in materials:
                materials.append(mat)
            faces.extend((a + base, b + base, c + base) for a, b, c in tris)
            index.extend([materials.index(mat)] * len(tris))
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(verts, [], faces)
        for mat in materials:
            mesh.materials.append(mat)
        mesh.polygons.foreach_set("material_index", index)
        mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
        uvs = [uv for p in parts for uv in p[2]]
        mesh.uv_layers.new(name="UV").uv.foreach_set("vector", [c for loop in mesh.loops for c in uvs[loop.vertex_index]])
        colours = [c for p in parts for c in (p[3] or [(1, 1, 1, 1)] * len(p[0]))]
        mesh.color_attributes.new("Col", "FLOAT_COLOR", "POINT").data.foreach_set("color", [v for c in colours for v in c])
        mesh.normals_split_custom_set_from_vertices(
            [n for p in parts for n in (p[1] if len(p[1]) == len(p[0]) else [Vector((0, 0, 0))] * len(p[0]))])
        return mesh


def build(work):
    """The room and its lamps. Returns both states of each totem, {name: (glass, real)}, and the names of the beams and glows."""
    data = json.loads((work / "underforge.json").read_text(encoding="utf-8"))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    meshes, scene = Meshes((work / "data").resolve()), bpy.context.scene

    def add(thing, name, model, swaps=None):
        mesh = meshes.get(model, swaps)
        if mesh is None:
            return None
        obj = bpy.data.objects.new(name, mesh)
        obj.matrix_world = placement(thing)
        scene.collection.objects.link(obj)
        return obj

    haze = set()
    for thing in data["objects"]:
        if thing["model"] and not Path(thing["model"]).name.startswith(LEFT_OUT):
            add(thing, thing["id"], thing["model"], thing["swaps"])
            if "/effects/" in thing["model"]:
                haze.add(thing["id"])
        if thing["light"]:
            lamp = bpy.data.lights.new(thing["id"], "POINT")
            lamp.color, lamp.shadow_soft_size = linear(thing["light"]["color"]), 0.12
            lamp.energy = 12.0 * max(thing["light"]["fade"], 0.1) * (thing["light"]["radius"] * UNIT) ** 2
            obj = bpy.data.objects.new(thing["id"], lamp)
            obj.location = Vector(thing["position"]) * UNIT
            scene.collection.objects.link(obj)
    totems = {t["name"]: (add(t, f"glass {t['name']}", t["glass"]), add(t, f"real {t['name']}", t["real"])) for t in data["totems"]}
    scene.world = bpy.data.worlds.new("world")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (*linear(data["ambient"]), 1)
    print(f"built: {len(bpy.data.objects)} objects, {len(meshes.materials.cache)} materials")
    for model, why in meshes.unread.items():
        print(f"  unread {model}: {why}")
    return totems, haze


def set_up(scene, draft):
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "OPTIX"
    prefs.get_devices()
    for device in prefs.devices:
        device.use = device.type == "OPTIX"
    scene.render.engine, scene.cycles.device = "CYCLES", "GPU"
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces, scene.cycles.transparent_max_bounces = 6, 32
    scene.cycles.sample_clamp_indirect = 4.0
    scene.cycles.use_fast_gi, scene.cycles.fast_gi_method = True, "ADD"  # ambient light of the cell, which its walls would stop
    scene.world.light_settings.distance = 4.0
    scene.render.use_persistent_data = scene.render.use_simplify = True
    scene.cycles.texture_limit_render = "1024" if draft else "2048"
    scene.view_settings.view_transform = "AgX"


def seen_at(camera, obj):
    points = [world_to_camera_view(bpy.context.scene, camera, obj.matrix_world @ v.co) for v in obj.data.vertices]
    across, down = [p.x for p in points], [1 - p.y for p in points]
    return [round(v, 4) for v in (min(across), min(down), max(across), max(down))]


def light(scene, fill, ambient, exposure):
    """Lamps added to those of the room, share of its ambient light, and exposure of the picture."""
    for lamp in [o for o in scene.objects if o.name.startswith("fill")]:
        bpy.data.objects.remove(lamp)
    for position, watts, colour in fill:
        data = bpy.data.lights.new("fill", "POINT")
        data.energy, data.color, data.shadow_soft_size = watts, colour, 0.4
        lamp = bpy.data.objects.new("fill", data)
        lamp.location = Vector(position) * UNIT
        scene.collection.objects.link(lamp)
    scene.world.node_tree.nodes["Background"].inputs[1].default_value = scene.world.light_settings.ao_factor = ambient
    scene.view_settings.exposure = exposure
    scene.view_settings.look = "AgX - Medium High Contrast"


def shoot(shot, totems, haze, camera, out, draft):
    scene = bpy.context.scene
    width, height = shot.get("size", [1920, 1080])
    scale = 0.5 if draft else 1.0
    scene.render.resolution_x, scene.render.resolution_y = round(width * scale), round(height * scale)
    scene.cycles.samples = 64 if draft else shot.get("samples", 384)
    for obj in scene.objects:
        if obj.name in haze:
            obj.hide_render = shot.get("clear", False)
    found = shot.get("found", [])
    for name, (glass, real) in totems.items():
        glass.hide_render, real.hide_render = name in found, name not in found

    eye, look = Vector(shot["camera"]) * UNIT, Vector(shot["target"]) * UNIT
    camera.location, camera.rotation_euler = eye, (look - eye).to_track_quat("-Z", "Y").to_euler()
    camera.data.lens = shot.get("lens", 28)
    camera.data.clip_start = shot.get("near", 10) * UNIT  # what stands closer is not drawn
    camera.data.shift_x, camera.data.shift_y = shot.get("shift", (0, 0))
    light(scene, shot.get("fill", []), shot.get("ambient", 1.0), shot.get("exposure", 0.0))
    scene.render.filepath = str((out / f"{shot['name']}.png").resolve())
    bpy.ops.render.render(write_still=True)
    places = {name: seen_at(camera, glass) for name, (glass, _) in totems.items()}
    (out / f"{shot['name']}.json").write_text(json.dumps(places, indent=1), encoding="utf-8")
    print(f"rendered {shot['name']}")


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    work, out, draft = Path(args[0]), Path(args[2]), "--draft" in args
    only = args[args.index("--only") + 1].split(",") if "--only" in args else None
    shots = [s for s in json.loads(Path(args[1]).read_text(encoding="utf-8")) if not only or s["name"] in only]
    totems, haze = build(work)
    scene = bpy.context.scene
    set_up(scene, draft)
    camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
    camera.data.clip_end = 1000
    scene.collection.objects.link(camera)
    scene.camera = camera
    for shot in shots:
        shoot(shot, totems, haze, camera, out, draft)


if __name__ == "__main__":
    main()
