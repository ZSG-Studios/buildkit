"""The one look of every addon cover: camera, lights, materials, the crate and the transparent render.

A cover script does this and nothing else of its own about camera or light:
    exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "cover_scene.py"), encoding="utf-8").read())
    setup()                      # empty file, the shared lights
    crate((0, 0, 0), 4)          # and/or its own models, standing in x (right), z (up), front towards -y
    render(out_folder + "/name.png")
Covers.cs crops the picture to what is drawn, fits it in the cover and adds the drop shadow, so only the
angle and the light decide the style. Do not add a floor, a backdrop or a shadow in the scene.
"""
import math
import os

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

LOOK = Vector((-0.30, 0.92, -0.24)).normalized()   # the camera's direction: slightly from the right and above
SIZE = (1800, 1100)
# Hard light: one warm key, little fill, and two strong edge lights from behind.
SUNS = ((4.6, (1.0, 0.92, 0.80), (0.38, 0.60, -0.70), 4),
        (0.5, (0.65, 0.78, 1.0), (-0.9, 0.2, -0.3), 40),
        (9.0, (0.78, 0.90, 1.0), (0.80, -0.52, -0.30), 2),
        (7.0, (1.0, 0.96, 0.90), (-0.82, -0.50, -0.28), 2))
FILL = ((0.40, 0.48, 0.66, 1), 0.38)               # world colour and strength


def setup():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    lights()


def lights():
    """The shared lights and fill. Replaces whatever lamps and world the file already had."""
    scene = bpy.context.scene
    for o in [o for o in scene.objects if o.type in ("LIGHT", "CAMERA")]:
        bpy.data.objects.remove(o)
    scene.view_settings.exposure = 0.0
    scene.view_settings.look = "None"
    world = bpy.data.worlds.new("fill")
    scene.world = world
    world.use_nodes = True
    background = world.node_tree.nodes["Background"]
    background.inputs["Color"].default_value = FILL[0]
    background.inputs["Strength"].default_value = FILL[1]
    for energy, colour, direction, angle in SUNS:
        light = bpy.data.lights.new("sun", "SUN")
        light.energy, light.color, light.angle = energy, colour, math.radians(angle)
        o = bpy.data.objects.new("sun", light)
        o.rotation_euler = Vector(direction).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(o)


def linear(value):
    return tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in value)


def lit(mat):
    """Marks a material as a light source: Covers.cs blooms it (see render)."""
    mat["glow"] = 1
    return mat


def paint(colour, rough=0.6, metal=0.0, glow=0.0, grain=0.0):
    """An sRGB colour as a material; grain darkens it in soft streaks, for wood and worn paint."""
    mat = bpy.data.materials.new("paint")
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    shader = nodes["Principled BSDF"]
    base = (*linear(colour), 1)
    shader.inputs["Base Color"].default_value = base
    shader.inputs["Roughness"].default_value = rough
    shader.inputs["Metallic"].default_value = metal
    if glow:
        shader.inputs["Emission Color"].default_value = base
        shader.inputs["Emission Strength"].default_value = glow
        if glow >= 0.3:
            lit(mat)
    if grain:
        coords = nodes.new("ShaderNodeTexCoord")
        stretch = nodes.new("ShaderNodeMapping")
        stretch.inputs["Scale"].default_value = (1.2, 1.2, 14.0)
        noise = nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = 1.4
        noise.inputs["Detail"].default_value = 6
        ramp = nodes.new("ShaderNodeValToRGB")
        ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[1].position = 0.35, 0.68
        ramp.color_ramp.elements[0].color = (*linear(tuple(v * (1 - grain) for v in colour)), 1)
        ramp.color_ramp.elements[1].color = base
        links.new(coords.outputs["Object"], stretch.inputs["Vector"])
        links.new(stretch.outputs["Vector"], noise.inputs["Vector"])
        links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
        links.new(ramp.outputs["Color"], shader.inputs["Base Color"])
    return mat


def block(centre, size, mat, bevel=0.012, turn=(0, 0, 0)):
    """A box with soft edges. turn is in degrees."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    data = bpy.data.meshes.new("block")
    bm.to_mesh(data)
    bm.free()
    data.materials.append(mat)
    o = bpy.data.objects.new("block", data)
    bpy.context.scene.collection.objects.link(o)
    o.matrix_world = Matrix.LocRotScale(centre, Euler([math.radians(a) for a in turn]), None)
    if bevel:
        soft = o.modifiers.new("bevel", "BEVEL")
        soft.width, soft.segments = bevel, 3
    return o


def crate(centre=(0, 0, 0), size=4.0, turn=0.0, wood=None, frame=None, iron=None):
    """The shared wooden crate: planks, a frame on the edges, one brace on each side and iron corners.

    Pass materials to recolour it (Surface's chrome crate). turn is around the upright axis, in degrees.
    Returns its objects.
    """
    wood = wood or paint((0.64, 0.40, 0.20), 0.7, grain=0.34)
    frame = frame or paint((0.50, 0.29, 0.13), 0.65, grain=0.30)
    iron = iron or paint((0.36, 0.38, 0.41), 0.6, 0.35)
    made = []
    half, beam = 0.5, 0.13
    for i in range(6):                              # plank body: six boards with a dark gap
        z = -0.5 + (i + 0.5) / 6
        made.append(block((0, 0, z), (0.93, 0.93, 1 / 6 - 0.008), wood, 0.008))
    inset = half - beam / 2
    for a in (-inset, inset):
        for b in (-inset, inset):
            made.append(block((a, b, 0), (beam, beam, 1.0), frame))
            made.append(block((a, 0, b), (beam, 1.0 - 2 * beam, beam), frame))
            made.append(block((0, a, b), (1.0 - 2 * beam, beam, beam), frame))
    diagonal = (1.0 - 2 * beam) * math.sqrt(2) - 0.06
    for side in (-1, 1):                            # the braces, just proud of the planks
        made.append(block((0, side * (half - 0.055), 0), (diagonal, 0.05, 0.11), frame, turn=(0, -45 * side, 0)))
        made.append(block((side * (half - 0.055), 0, 0), (0.05, diagonal, 0.11), frame, turn=(45 * side, 0, 0)))
    for x in (-1, 1):
        for y in (-1, 1):
            for z in (-1, 1):                       # three iron plates and a bolt on every corner
                corner = Vector((x, y, z)) * half
                for axis in range(3):
                    spot, plate = corner.copy(), [0.17, 0.17, 0.17]
                    for other in range(3):
                        if other != axis:
                            spot[other] -= (x, y, z)[other] * 0.075
                    plate[axis] = 0.025
                    made.append(block(spot, plate, iron, 0.006))
                    bolt = spot.copy()
                    bolt[axis] += (x, y, z)[axis] * 0.018
                    made.append(block(bolt, (0.045, 0.045, 0.045), iron, 0.02))
    place = Matrix.LocRotScale(centre, Euler((0, 0, math.radians(turn))), (size, size, size))
    for o in made:
        o.matrix_world = place @ o.matrix_world
        for m in o.modifiers:
            m.width *= size
    return made


def shared_look(path, turn=66.0):
    """For a scene built for another camera: turns it to face this one, then lights and renders it."""
    lights()
    bpy.context.view_layer.update()
    spin = Matrix.Rotation(math.radians(turn), 4, "Z")
    for o in bpy.context.scene.objects:
        if o.parent is None:
            o.matrix_world = spin @ o.matrix_world
    render(path)


def render(path):
    """Frames everything in the scene from the shared angle and writes a transparent PNG."""
    scene = bpy.context.scene
    camera = bpy.data.cameras.new("camera")
    camera.type = "ORTHO"
    eye = bpy.data.objects.new("camera", camera)
    scene.collection.objects.link(eye)
    scene.camera = eye
    eye.rotation_euler = LOOK.to_track_quat("-Z", "Y").to_euler()
    turn = eye.rotation_euler.to_matrix()
    right, up = turn @ Vector((1, 0, 0)), turn @ Vector((0, 1, 0))
    bpy.context.view_layer.update()
    corners = [o.matrix_world @ Vector(c) for o in scene.objects if o.type in ("MESH", "FONT", "CURVE") for c in o.bound_box]
    xs, ys = [p.dot(right) for p in corners], [p.dot(up) for p in corners]
    camera.ortho_scale = 1.04 * max(max(xs) - min(xs), (max(ys) - min(ys)) * SIZE[0] / SIZE[1])
    eye.location = right * ((max(xs) + min(xs)) / 2) + up * ((max(ys) + min(ys)) / 2) - LOOK * 500
    camera.clip_end = 2000
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.film_transparent = True
    scene.render.resolution_x, scene.render.resolution_y = SIZE
    scene.view_settings.view_transform = "Standard"
    scene.render.filepath = os.path.abspath(path)
    bpy.ops.render.render(write_still=True)
    bloom(scene.render.filepath)
    print("RENDERED", path)


def bloom(path):
    """<name>_glow.png beside the picture: only what is marked lit, everything else black, for Covers.cs to bloom."""
    glow = path[:-4] + "_glow.png"
    if os.path.exists(glow):
        os.remove(glow)
    if not any(m.get("glow") for m in bpy.data.materials):
        return
    black = bpy.data.materials.new("unlit")
    black.use_nodes = True
    shader = black.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = (0, 0, 0, 1)
    shader.inputs["Specular IOR Level"].default_value = 0.0
    for o in bpy.context.scene.objects:
        for slot in o.material_slots:
            if not (slot.material and slot.material.get("glow")):
                slot.material = black
    bpy.context.scene.render.filepath = glow
    bpy.ops.render.render(write_still=True)
