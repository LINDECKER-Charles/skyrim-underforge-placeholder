"""Blender side of the film: assembles the Underforge, then computes the pictures of the shots.

    blender -b --factory-startup --python scene.py -- WORK OUT [--draft] [--samples N] [--shots a,b] [--check]

The room is the one of tools/visuals/underforge.py, the shots are those of film.py. One file for each picture of the film: a
picture that is already there is not computed again, so that a stopped run goes on where it was. --check goes through every
picture and computes none. The exit code is PAUSED when the game starts: it needs the whole machine.
"""
import argparse
import os
import subprocess
import sys
import time
from math import cos, pi, sin
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE), str(HERE.parent / "visuals")]

import bpy  # noqa: E402
from bpy_extras.object_utils import world_to_camera_view  # noqa: E402
from mathutils import Vector  # noqa: E402

import film  # noqa: E402
import underforge  # noqa: E402
from underforge import UNIT  # noqa: E402

GAP = 1000  # Blender frames between two shots: the motion blur of one never meets the camera of the other
EDGE = 0.07  # part of a totem that shines while it appears
APART = 0.0003  # metres between a glass and its totem
PAUSED = 4
ICE, GOLD = (0.45, 0.78, 1.0), (1.0, 0.62, 0.2)
# Left out: what fills the basin, which a render shows as foam.
POOL = "wrufcistern01basinblood01"
STAND = "wrcampionstotemstand01"

# How far the game moves the mist of the beams of light in one second (u, v), as the controller of their mesh says.
FLOWS = {"cloudtilelight.dds": (0.0, -1 / 36.667)}


def adder(mat):
    """A function that adds a node to a material: (kind, inputs by position or name, properties) -> node."""
    def add(kind, *values, inputs=None, **properties):
        node = mat.node_tree.nodes.new(f"ShaderNode{kind}")
        for key, value in properties.items():
            setattr(node, key, value)
        for socket, value in [*zip(node.inputs, values), *((node.inputs[k], v) for k, v in (inputs or {}).items())]:
            if isinstance(value, bpy.types.NodeSocket):
                mat.node_tree.links.new(value, socket)
            else:
                socket.default_value = value
        return node
    return add


def rising(mat):
    """A copy of a material that shows only between two places along its object, with a bright edge at the further one.

    The object says which: the way it goes, where it starts and its length in metres, then "low" and "high", from 0 to 1, and
    the colour of the edge.
    """
    mat = mat.copy()
    mat.cycles.emission_sampling = "NONE"
    add = adder(mat)

    def maths(operation, *values):
        return add("Math", *values, operation=operation).outputs[0]

    def told(name, output=2):  # 0: colour, 1: vector, 2: number
        return add("Attribute", attribute_type="OBJECT", attribute_name=f"uftp_{name}").outputs[output]

    out = next(n for n in mat.node_tree.nodes if n.bl_idname == "ShaderNodeOutputMaterial").inputs["Surface"]
    surface, place, length, high = out.links[0].from_socket, add("NewGeometry").outputs["Position"], told("length"), told("high")
    grain = add("TexNoise", inputs={"Vector": place, "Scale": maths("DIVIDE", 6.0, length), "Detail": 3.0}).outputs[0]
    along = add("VectorMath", place, told("way", 1), operation="DOT_PRODUCT").outputs["Value"]
    along = maths("DIVIDE", maths("SUBTRACT", along, told("start")), length)
    at = maths("ADD", maths("MULTIPLY", along, 0.8), maths("MULTIPLY", grain, 0.2))
    shown = maths("MULTIPLY", maths("LESS_THAN", at, high), maths("GREATER_THAN", at, told("low")))
    near = maths("MAXIMUM", 0.0, maths("SUBTRACT", 1.0, maths("DIVIDE", maths("SUBTRACT", high, at), EDGE)))
    shine = add("Emission", told("edge", 0), maths("MULTIPLY", maths("POWER", near, 2.0), 4.0)).outputs[0]
    mix = add("MixShader", shown, add("BsdfTransparent").outputs[0], add("AddShader", surface, shine).outputs[0])
    mat.node_tree.links.new(mix.outputs[0], out)
    return mat


def span(obj, low, high):
    """Shows the part of a totem between two levels; nothing changes in Blender when they are the same as before."""
    def bound(level):
        return -10.0 if level <= 0 else 10.0 if level >= 1 else level * (1 + 2 * EDGE) - EDGE

    wanted = (bound(low), bound(high))
    if (obj["uftp_low"], obj["uftp_high"]) != wanted or obj.hide_render != (high <= low):
        obj["uftp_low"], obj["uftp_high"] = wanted
        obj.hide_render = high <= low
        obj.update_tag()


def swell(obj, by):
    """Moves the skin of an object outwards. Two skins at the same place hide each other: a ray that crosses one misses the other."""
    by /= obj.matrix_world.median_scale
    places = [v.co + v.normal * by for v in obj.data.vertices]
    for vertex, place in zip(obj.data.vertices, places):
        vertex.co = place


def lamp(name, watts=0.0, colour=(1, 1, 1), size=0.05):
    data = bpy.data.lights.new(name, "POINT")
    data.energy, data.color, data.shadow_soft_size = watts, colour, size
    obj = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(obj)
    return obj


class Stage:
    """The Underforge and all that moves in it."""

    def __init__(self, work):
        self.totems, haze = underforge.build(work)
        self.scene = bpy.context.scene
        self.haze = [bpy.data.objects[name] for name in haze if name in bpy.data.objects]
        room = [o for o in self.scene.objects if o.type == "MESH"]
        self.pool = [o for o in room if o.data.name.startswith(POOL)]
        self.stands = [o for o in room if o.data.name.startswith(STAND)]
        for obj in self.pool:
            obj.hide_render = obj.hide_viewport = True
        self.middles, self.sparks, self.flows = {}, {}, []
        self.move_textures()
        self.prepare_totems()
        self.camera = bpy.data.objects.new("camera", bpy.data.cameras.new("camera"))
        self.camera.data.clip_start, self.camera.data.clip_end = 0.05, 1000
        self.camera.rotation_mode = "QUATERNION"
        self.scene.collection.objects.link(self.camera)
        self.scene.camera = self.camera

    def move_textures(self):
        """What the game never leaves still: the mist in the beams of light."""
        for mat in [m for m in bpy.data.materials if m.node_tree]:
            add, tree = adder(mat), mat.node_tree
            for picture in [n for n in tree.nodes if n.bl_idname == "ShaderNodeTexImage" and n.image]:
                flow = FLOWS.get(Path(picture.image.filepath).name.lower())
                if flow:
                    mapping = add("Mapping", add("UVMap", uv_map="UV").outputs[0])
                    tree.links.new(mapping.outputs[0], picture.inputs["Vector"])
                    self.flows.append((mapping.inputs["Location"], flow))

    def prepare_totems(self):
        """Lets each totem appear from one end to the other. Glass and totem share the same way: one replaces the other."""
        made = {}
        for name, pair in self.totems.items():
            points = [pair[0].matrix_world @ v.co for v in pair[0].data.vertices]
            way = Vector(film.ALONG.get(name, (0, 0, 1))).normalized()
            along = [p.dot(way) for p in points]
            self.middles[name] = (sum(points, Vector()) / len(points), max(p.z for p in points) - min(p.z for p in points))
            for obj, edge in zip(pair, (ICE, GOLD)):
                obj.data = obj.data.copy()
                for i, mat in enumerate(obj.data.materials):
                    if mat.name not in made:
                        made[mat.name] = rising(mat)
                    obj.data.materials[i] = made[mat.name]
                obj["uftp_way"], obj["uftp_start"], obj["uftp_length"] = tuple(way), min(along), max(along) - min(along)
                obj["uftp_edge"], obj["uftp_low"], obj["uftp_high"] = (*edge, 1.0), -10.0, 10.0
            swell(pair[0], APART)
            self.sparks[name] = lamp(f"spark {name}")

    def film_camera(self, shots):
        """One key for each picture, and one on each side: the motion blur needs to know where the camera goes."""
        before = None
        for index, shot in shots:
            for i in range(-1, shot.drawn + 1):
                eye, target, lens = film.camera(shot, i / film.FPS)
                eye, target = Vector(eye) * UNIT, Vector(target) * UNIT
                turn = (target - eye).to_track_quat("-Z", "Y")
                if before:
                    turn.make_compatible(before)
                before = turn
                self.camera.location, self.camera.rotation_quaternion, self.camera.data.lens = eye, turn, lens
                self.camera.data.dof.focus_distance = film.distance(shot, i / film.FPS) * UNIT if shot.focus else 10.0
                frame = GAP * index + i
                self.camera.keyframe_insert("location", frame=frame)
                self.camera.keyframe_insert("rotation_quaternion", frame=frame)
                self.camera.data.keyframe_insert("lens", frame=frame)
                self.camera.data.dof.keyframe_insert("focus_distance", frame=frame)
        for owner in (self.camera, self.camera.data):
            bags = (b for layer in owner.animation_data.action.layers for strip in layer.strips for b in strip.channelbags)
            for key in (k for bag in bags for curve in bag.fcurves for k in curve.keyframe_points):
                key.interpolation = "LINEAR"

    def open(self, shot):
        """What stays the same during a shot."""
        underforge.light(self.scene, shot.lamps, shot.ambient, shot.exposure)
        for obj in self.haze:
            obj.hide_render = not shot.beams
        self.camera.data.dof.use_dof, self.camera.data.dof.aperture_fstop = shot.focus is not None, shot.stop

    def pose(self, index, shot, i):
        """Puts the room in the state of a picture of the shot."""
        second = i / film.FPS
        clock = shot.start + second
        self.scene.frame_set(GAP * index + i)
        eye = Vector(film.camera(shot, second)[0]) * UNIT
        for name, (glass, real) in film.totems(shot, second).items():
            pair, (middle, tall), spark = self.totems[name], self.middles[name], self.sparks[name]
            span(pair[0], real, glass)
            span(pair[1], 0.0, real)
            rise, colour, force = (real, GOLD, 9.0) if 0 < real < 1 else (glass, ICE, 3.0)
            away = 0.12 + 0.6 * tall
            spark.location = middle + (eye - middle).normalized() * away
            spark.data.color, spark.data.energy = colour, force * away ** 2 * sin(pi * rise) if 0 < rise < 1 else 0.0
        for socket, (u, v) in self.flows:
            socket.default_value = (u * clock % 1, -v * clock % 1, 0)


def quality(scene, draft, samples):
    underforge.set_up(scene, draft)
    scene.render.resolution_x, scene.render.resolution_y = film.SIZE
    scene.render.resolution_percentage = 50 if draft else 100
    scene.render.fps = film.FPS
    scene.render.use_motion_blur, scene.render.motion_blur_shutter = True, 0.5
    scene.render.image_settings.file_format, scene.render.image_settings.color_mode = "PNG", "RGB"
    scene.render.image_settings.compression, scene.render.dither_intensity = 30, 1.0
    cycles = scene.cycles
    cycles.samples, cycles.use_adaptive_sampling, cycles.adaptive_threshold = samples, True, 0.1 if draft else 0.02
    cycles.use_animated_seed = True
    cycles.transparent_max_bounces = 64  # twice the usual: a glass and its totem are both there while one replaces the other
    cycles.denoiser, cycles.denoising_use_gpu = "OPENIMAGEDENOISE", True
    cycles.denoising_prefilter = "FAST" if draft else "ACCURATE"


def game_runs():
    return b"skyrimse" in subprocess.run(["tasklist", "/fi", "imagename eq SkyrimSE.exe", "/nh"], capture_output=True).stdout.lower()


def leave_to_game():
    if game_runs():
        print("Skyrim tourne : la machine est à lui", flush=True)
        sys.exit(PAUSED)


def compute(stage, shots, out):
    """Computes the pictures that are not there yet. A picture gets its name once it is whole."""
    out.mkdir(parents=True, exist_ok=True)
    todo = [(index, shot, i) for index, shot in shots for i in range(shot.drawn) if not (out / f"{shot.first + i:04d}.png").exists()]
    print(f"{len(todo)} images à calculer", flush=True)
    opened, start, looked = None, time.time(), 0.0
    for n, (index, shot, i) in enumerate(todo, 1):
        if time.time() - looked > 10:
            looked = time.time()
            leave_to_game()
        if opened is not shot:
            stage.open(shot)
            opened = shot
        stage.pose(index, shot, i)
        partial = out / "partial.png"
        stage.scene.render.filepath = str(partial.resolve())
        bpy.ops.render.render(write_still=True)
        os.replace(partial, out / f"{shot.first + i:04d}.png")
        each = (time.time() - start) / n
        left = round(each * (len(todo) - n) / 60)
        print(f"[{n}/{len(todo)}] {shot.name}, image {shot.first + i:04d} : {each:.1f} s par image, reste {left // 60} h {left % 60:02d}", flush=True)


def stands_on(stage, name):
    """Metres between the foot of a totem and the top of its stand, below zero where it sinks in. None without a stand."""
    points = [stage.totems[name][1].matrix_world @ v.co for v in stage.totems[name][1].data.vertices]
    foot = min(points, key=lambda p: p.z)
    for stand in stage.stands:
        back = stand.matrix_world.inverted()
        hit, at, _, _ = stand.ray_cast(back @ (foot + Vector((0, 0, 0.1))), back.to_3x3() @ Vector((0, 0, -1)))
        if hit:
            return foot.z - (stand.matrix_world @ at).z


def leaves(shape, shot, box):
    """Whether a box of the picture, enlarged as the page does, leaves the part that the shot keeps for the totems."""
    grown = [0.5 + (v - 0.5) * (film.PUSH if shot.held else 1) for v in box]
    return grown[0] < shape[0] or grown[1] < shape[1] or grown[2] > shape[2] or grown[3] > shape[3]


def check(stage, shots):
    """Goes through every picture without computing it. Returns what is wrong."""
    wrong = []
    for mat in bpy.data.materials:
        for link in mat.node_tree.links if mat.node_tree else ():
            if not link.is_valid:
                wrong.append(f"{mat.name} : lien refusé entre {link.from_node.name} et {link.to_node.name}")
    wrong += [f"texture illisible : {i.filepath}" for i in bpy.data.images if i.source == "FILE" and not i.size[0]]
    for what, found, expected in (("totems", stage.totems, 3), ("socles", stage.stands, 3), ("textures mobiles", stage.flows, 1), ("nappe de la vasque", stage.pool, 1)):
        if len(found) != expected:
            wrong.append(f"{what} : {len(found)} au lieu de {expected}")
    bpy.context.view_layer.update()
    for name in stage.totems:
        gap = stands_on(stage, name)
        print(f"{name} : {'pas de socle dessous' if gap is None else f'{gap * 1000:+.1f} mm au-dessus du socle'}", flush=True)
        if gap is None or abs(gap) > 0.01:
            wrong.append(f"{name} ne repose pas sur son socle")

    camera, scene = stage.camera, stage.scene
    for obj in stage.haze:
        obj.hide_viewport = True  # the eye goes through mist
    names = {obj.name: name for name, pair in stage.totems.items() for obj in pair}
    grid = [(x / 8 - 0.5, (y / 4 - 0.5) * 9 / 16) for x in range(9) for y in range(5)]
    around = [Vector((cos(a) * cos(b), sin(a) * cos(b), sin(b))) for a in (i * pi / 6 for i in range(12)) for b in (-1.2, -0.6, 0, 0.6, 1.2)]
    for index, shot in shots:
        stage.open(shot)
        leave_to_game()
        nearest, outside = (1e9, "", 0), 0
        for i in range(shot.drawn):
            stage.pose(index, shot, i)
            graph = bpy.context.evaluated_depsgraph_get()
            eye, turn = camera.matrix_world.translation, camera.matrix_world.to_3x3()
            expected = Vector(film.camera(shot, i / film.FPS)[0]) * UNIT
            if (eye - expected).length > 1e-4:
                wrong.append(f"{shot.name} image {i} : caméra à {(eye - expected).length:.4f} m de sa place")
            if i % 5 and i != shot.drawn - 1:
                continue
            for x, y in grid:
                way = (turn @ Vector((x, y, -camera.data.lens / camera.data.sensor_width))).normalized()
                hit, at, _, _, obj, _ = scene.ray_cast(graph, eye, way)
                if hit and (at - eye).length < nearest[0]:
                    nearest = ((at - eye).length, obj.name, i)
            seen = [(hit, normal.dot(way)) for way in around for hit, _, normal, *_ in (scene.ray_cast(graph, eye, way),)]
            outside = max(outside, sum(not hit or slope > 0 for hit, slope in seen))
        if nearest[0] < 0.3:
            wrong.append(f"{shot.name} : {nearest[1]} à {nearest[0]:.2f} m de la caméra, image {nearest[2]}")
        if outside > len(around) // 10:
            wrong.append(f"{shot.name} : la caméra voit l'envers des murs ({outside} directions sur {len(around)})")

        boxes = {}
        for name, start in [*shot.cast.items(), *shot.earned.items()]:
            if start + film.RISE > shot.count / film.FPS:
                wrong.append(f"{shot.name} : {name} n'a pas fini d'apparaître à la coupe")
        for i in sorted({0, shot.drawn // 2, shot.drawn - 1}) if shot.shown else ():
            stage.pose(index, shot, i)
            graph, eye = bpy.context.evaluated_depsgraph_get(), camera.matrix_world.translation
            for name in shot.shown if shot.beams else shot.shown[:1]:  # a close shot is about one totem
                box = boxes[name, i] = underforge.seen_at(camera, stage.totems[name][0])
                if leaves(shot.within if i == shot.drawn - 1 or not shot.held else (0, 0, 1, 1), shot, box):
                    wrong.append(f"{shot.name} image {i} : {name} sort de la place prévue {box}")
                glass = stage.totems[name][0]
                points = [glass.matrix_world @ v.co for v in list(glass.data.vertices)[::max(1, len(glass.data.vertices) // 60)]]
                hidden = []
                for p in points:
                    hit, at, _, _, obj, _ = scene.ray_cast(graph, eye, (p - eye).normalized())
                    if hit and names.get(obj.name) != name and (at - eye).length < (p - eye).length - 0.01:
                        hidden.append(obj.name)
                if len(hidden) > len(points) // 4:  # the rim of a stand hides the foot of what lies on it
                    wrong.append(f"{shot.name} image {i} : {name} est caché à {len(hidden)}/{len(points)} par {', '.join(sorted(set(hidden)))}")
            if shot.focus:
                p = world_to_camera_view(scene, camera, Vector(shot.focus) * UNIT)
                boxes["net", i] = (round(p.x, 3), round(1 - p.y, 3), round(p.z, 2))
        if shot.name == "hint":  # the crosshair of the page is in the middle: the player aims at the glass when the key goes down
            stage.pose(index, shot, round((film.PROMPT[1] - shot.start) * film.FPS))
            aim = camera.matrix_world.to_3x3() @ Vector((0, 0, -1))
            hit, _, _, _, obj, _ = scene.ray_cast(bpy.context.evaluated_depsgraph_get(), camera.matrix_world.translation, aim)
            if not hit or names.get(obj.name) != shot.glass[0]:
                wrong.append(f"{shot.name} : le viseur est sur {obj.name if hit else 'rien'}")
        print(f"{shot.name} : {shot.drawn} images, au plus près {nearest[1]} à {nearest[0]:.2f} m, envers {outside}/{len(around)} ; {boxes}", flush=True)
    return wrong


def main():
    parser = argparse.ArgumentParser(prog="scene.py")
    parser.add_argument("work", type=Path)
    parser.add_argument("out", type=Path)
    parser.add_argument("--shots", type=lambda v: v.split(","))
    parser.add_argument("--samples", type=int)
    parser.add_argument("--draft", action="store_true")
    parser.add_argument("--check", action="store_true")
    options = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
    shots = [(n, s) for n, s in enumerate(film.SHOTS, 1) if not options.shots or s.name in options.shots]
    stage = Stage(options.work.resolve())
    quality(stage.scene, options.draft, options.samples or (16 if options.draft else 96))
    stage.film_camera(shots)
    if options.check:
        wrong = check(stage, shots)
        print("\n".join(f"ERREUR {w}" for w in wrong) or "rien à signaler", flush=True)
        sys.exit(1 if wrong else 0)
    compute(stage, shots, options.out.resolve())


if __name__ == "__main__":
    main()
