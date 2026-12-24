"""Renders Access's four hand items for the Workshop overview picture: one transparent tile each, as the game dresses it.

    blender -b --factory-startup -P Overview.py -- <repo> <out folder>

Overview.ps1 lays the tiles out. The lights and camera are those of tools/Circuit/PartSheets.py.
"""
import math
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector

REPO, OUT = sys.argv[sys.argv.index("--") + 1:][:2]
FIELD = REPO + "/access/Assets/access/field/"

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def dress(name, textures):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    shader = nodes["Principled BSDF"]
    for file, socket, data in textures:
        node = nodes.new("ShaderNodeTexImage")
        node.image = bpy.data.images.load(FIELD + file, check_existing=True)
        if data:
            node.image.colorspace_settings.name = "Non-Color"
        links.new(node.outputs["Color"], shader.inputs[socket])
    return mat


def skin(prefix):
    return dress(prefix, [(prefix + "paint.png", "Base Color", False), (prefix + "rough.png", "Roughness", True),
                          (prefix + "metal.png", "Metallic", True)])


KEYS, HANDHELD = skin("keys."), skin("handheld_")
# The engine's (forward, side, up); the imported meshes face -Y.
TURN = Matrix(((0, 1, 0), (-1, 0, 0), (0, 0, 1)))
# The fob and the spare key hang where keys.prefab puts them: position, then rotation as x y z w.
HUNG = {"keys_fob": ((-2.61397, 0, -0.08629), (-0.04977452, 0.30859348, -0.01617272, 0.94975311)),
        "keys_spare": ((-1.61829, 0, -0.48857), (0.12140563, -0.08650609, -0.01062161, 0.98876923))}
ITEMS = {"keys": ["keys", "keys_fob", "keys_spare"], "lockpick": ["lockpick"], "hackpad": ["hackpad"], "tablet": ["tablet"]}

world = bpy.data.worlds.new("fill")
scene.world = world
world.use_nodes = True
background = world.node_tree.nodes["Background"]
background.inputs["Color"].default_value = (0.55, 0.6, 0.7, 1)
background.inputs["Strength"].default_value = 0.75


def sun(energy, colour, direction, angle):
    light = bpy.data.lights.new("sun", "SUN")
    light.energy, light.color, light.angle = energy, colour, math.radians(angle)
    o = bpy.data.objects.new("sun", light)
    o.rotation_euler = Vector(direction).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(o)


sun(3.6, (1.0, 0.93, 0.82), (0.2, 0.7, -0.68), 12)
sun(1.6, (0.75, 0.85, 1.0), (-0.9, 0.1, -0.35), 30)
sun(3.0, (0.9, 0.95, 1.0), (0.35, -0.8, -0.45), 6)

camera = bpy.data.cameras.new("camera")
camera.type = "ORTHO"
eye = bpy.data.objects.new("camera", camera)
scene.collection.objects.link(eye)
look = Vector((-0.30, 0.92, -0.25)).normalized()
eye.rotation_euler = look.to_track_quat("-Z", "Y").to_euler()
scene.camera = eye
turn = eye.rotation_euler.to_matrix()
right, above = turn @ Vector((1, 0, 0)), turn @ Vector((0, 1, 0))
scene.render.engine = "BLENDER_EEVEE"
scene.eevee.taa_render_samples = 64
scene.render.resolution_x, scene.render.resolution_y = 900, 420
scene.render.film_transparent = True
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.view_settings.view_transform = "Standard"

# The two devices have their screens on the far side of the mesh, so they are turned round.
TURNED = {"hackpad", "tablet"}

for item, meshes in ITEMS.items():
    shown = []
    for name in meshes:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=FIELD + name + ".fbx")
        new = [o for o in bpy.data.objects if o not in before]
        hang = Matrix()
        if name in HUNG:
            place, (x, y, z, w) = HUNG[name]
            spin = TURN @ Quaternion((w, x, y, z)).to_matrix() @ TURN.inverted()
            hang = Matrix.LocRotScale(TURN @ Vector(place), spin.to_quaternion(), None)
        bpy.context.view_layer.update()
        for o in [o for o in new if o.type == "MESH"]:
            data = o.data.copy()
            data.transform((Matrix.Rotation(math.pi, 4, "Z") if item in TURNED else Matrix()) @ hang @ o.matrix_world)
            data.materials.clear()
            data.materials.append(KEYS if name.startswith("keys") else HANDHELD)
            placed = bpy.data.objects.new(name, data)
            scene.collection.objects.link(placed)
            shown.append(placed)
        for o in new:
            bpy.data.objects.remove(o)
    across = [o.matrix_world @ v.co for o in shown for v in o.data.vertices]
    a, b = min(p.dot(right) for p in across), max(p.dot(right) for p in across)
    c, d = min(p.dot(above) for p in across), max(p.dot(above) for p in across)
    camera.ortho_scale = max(b - a, (d - c) * 900 / 420) * 1.08
    eye.location = right * ((a + b) / 2) + above * ((c + d) / 2) - look * 200
    scene.render.filepath = "%s/%s.png" % (OUT, item)
    bpy.ops.render.render(write_still=True)
    print("SIZE", item, round(b - a, 2), round(d - c, 2))
    for o in shown:
        bpy.data.objects.remove(o)
