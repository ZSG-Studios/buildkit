"""Renders source/kestrel.png: the current turret meshes holding the engine base content's M4A1.

Read-only on the turret project and the engine. Run with Blender:
    blender -b --factory-startup -P kestrel_render.py -- <turret models> <m4a1 folder> <out.png> [size]
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

args = sys.argv[sys.argv.index("--") + 1:]
TURRET, GUN, OUT = args[0] + "/", args[1] + "/", args[2]
SAMPLES = int(args[3]) if len(args) > 3 else 96

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def vmat(path):
    """The quoted values of a .vmat, enough for colour, roughness and metalness."""
    values = {}
    for line in open(path, encoding="utf-8", errors="ignore"):
        parts = line.strip().split(None, 1)
        if len(parts) == 2 and parts[0].startswith(("Texture", "g_", "F_")):
            values[parts[0]] = parts[1].strip('"')
    return values


def material(name, values, root):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    shader = nodes["Principled BSDF"]

    def texture(key, data=False):
        file = values.get(key, "")
        if not file or "default" in file:
            return None
        node = nodes.new("ShaderNodeTexImage")
        node.image = bpy.data.images.load(root + file.split("/")[-1], check_existing=True)
        if data:
            node.image.colorspace_settings.name = "Non-Color"
        return node

    colour = texture("TextureColor")
    if colour:
        tint = [float(v) for v in values.get("g_vColorTint", "[1 1 1 0]").strip("[]").split()][:3]
        mix = nodes.new("ShaderNodeMix")
        mix.data_type, mix.blend_type = "RGBA", "MULTIPLY"
        mix.inputs[0].default_value = 1
        links.new(colour.outputs["Color"], mix.inputs[6])
        mix.inputs[7].default_value = (*tint, 1)
        links.new(mix.outputs[2], shader.inputs["Base Color"])
    rough = texture("TextureRoughness", True)
    if rough:
        links.new(rough.outputs["Color"], shader.inputs["Roughness"])
    metal = texture("TextureMetalness", True) if values.get("F_METALNESS_TEXTURE") == "1" else None
    if metal:
        links.new(metal.outputs["Color"], shader.inputs["Metallic"])
    else:
        shader.inputs["Metallic"].default_value = float(values.get("g_flMetalness", "0"))
    normal = texture("TextureNormal", True)
    if normal:
        bump = nodes.new("ShaderNodeNormalMap")
        links.new(normal.outputs["Color"], bump.inputs["Color"])
        links.new(bump.outputs["Normal"], shader.inputs["Normal"])
    return mat


def load(path, keep=None):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    meshes = []
    for o in new:
        if o.type == "MESH" and (keep is None or o.name in keep):
            world = o.matrix_world.copy()
            o.parent = None
            o.data.transform(world)
            o.matrix_world = Matrix()
            meshes.append(o)
    for o in new:
        if o not in meshes:
            bpy.data.objects.remove(o)
    return meshes


cache = {}


def part(name, at=(0, 0, 0), yaw=0, size=(1, 1, 1)):
    """A turret mesh placed in game axes: x forward, y left, z up. Blender's front is -y."""
    if name not in cache:
        cache[name] = load(TURRET + name + ".fbx")
        for o in cache[name]:
            for slot in o.material_slots:
                base = slot.material.name.split(".")[0]
                slot.material = material(base, vmat(TURRET + base + ".vmat"), TURRET)
        sources = cache[name]
    else:
        sources = [o.copy() for o in cache[name]]
        for o in sources:
            scene.collection.objects.link(o)
    for o in sources:
        o.location = (at[1], -at[0], at[2])
        o.rotation_mode = "XYZ"
        o.rotation_euler = (0, 0, math.radians(yaw))
        # A half turn keeps the axes, so game x/y scale is Blender y/x.
        o.scale = (size[1], size[0], size[2])


# kestrel.prefab: base, Yaw +5, Cradle +11, Mount +2.
MOUNT = 18.0
part("base")
part("yaw", (0, 0, 5))
part("cradle", (0, 0, 16))

# KestrelGrip.ForGun / Show for the M4A1.
offset_x = -2.5 - -0.38
offset_z = 4.78 - 4.33
lift = 4.78
part("ct_shoe", (-2.5, 0, MOUNT), 0, (1.11, 2.8, lift))
panel_x = (0.51 + -1.44) * 0.5 + offset_x
for side, turn in ((0.865, 0), (-0.865, 180)):
    part("ct_actuator", (panel_x, side, MOUNT + lift), turn, (0.51 - -1.44, 0.63, 1.35))
body_x, body_z = 5.8 + offset_x, 6.188 + offset_z
half, length, height = 1.365, 1.35, 1.5
outer = max(1.4, half + 0.62)
part("ct_shoe", (body_x, 0, MOUNT), 0, (length, outer * 2, body_z))
for side, turn in ((half, 0), (-half, 180)):
    part("ct_jaw", (body_x, side, MOUNT + body_z), turn, (length / 3.2, outer - half, height / 1.6))

# The dropped M4A1 (w_m4a1.vmdl: centimetres to units) with its default body groups.
shown = {"M4A1_" + n + "lod0" for n in (
    "", "bolt_", "flashhider_", "handguard_", "stock_", "magazine_empty_",
    "handguard_covers_", "gasblock_high_", "carryhandle_")}
rifle = material("m4a1", vmat(GUN + "materials/w_m4a1.vmat"), GUN + "materials/")
for o in load(GUN + "w_m4a1.fbx", shown):
    o.data.transform(Matrix.Scale(39.37, 4))
    o.location = (0, -offset_x, MOUNT + offset_z)
    for slot in o.material_slots:
        slot.material = rifle

world = bpy.data.worlds.new("fill")
scene.world = world
world.use_nodes = True
background = world.node_tree.nodes["Background"]
background.inputs["Color"].default_value = (0.55, 0.6, 0.7, 1)
background.inputs["Strength"].default_value = 0.45


def sun(energy, colour, direction, angle):
    light = bpy.data.lights.new("sun", "SUN")
    light.energy, light.color, light.angle = energy, colour, math.radians(angle)
    node = bpy.data.objects.new("sun", light)
    node.rotation_euler = Vector(direction).to_track_quat("-Z", "Y").to_euler()
    scene.collection.objects.link(node)


sun(5.6, (1.0, 0.9, 0.76), (0.45, 0.55, -0.7), 6)     # key
sun(1.5, (0.7, 0.82, 1.0), (-0.9, 0.1, -0.35), 30)     # fill
sun(8.0, (0.75, 0.88, 1.0), (-0.3, -0.92, -0.25), 3)      # cool rim, behind left
sun(7.0, (1.0, 0.62, 0.25), (-0.92, -0.2, -0.35), 4)  # warm rim, behind right

camera = bpy.data.cameras.new("camera")
camera.lens = 85
eye = bpy.data.objects.new("camera", camera)
scene.collection.objects.link(eye)
look = Vector((0.74, 0.67, -0.36)).normalized()
eye.rotation_euler = look.to_track_quat("-Z", "Y").to_euler()
scene.camera = eye
scene.render.resolution_x, scene.render.resolution_y = 1536, 1280
scene.render.film_transparent = True
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.view_settings.view_transform = "Standard"
scene.view_settings.exposure = 0.3
scene.view_settings.look = "Medium High Contrast"
scene.render.engine = "CYCLES"
scene.cycles.samples = SAMPLES
scene.cycles.use_denoising = True

# Frame every mesh, then back off a little.
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "cover_scene.py"), encoding="utf-8").read())
shared_look(OUT)
