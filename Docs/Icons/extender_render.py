"""Renders source/extender.png (parts, transparent) or the Extender loading picture (with ground and sky).

Uses the turret and rifle setup of kestrel_render.py and adds Circuit parts. Run with Blender:
    blender -b --factory-startup -P extender_render.py -- <turret models> <m4a1 folder> <out.png> <samples> <circuit field> parts|scene
"""
import os
import sys

here = os.path.dirname(os.path.abspath(__file__))
source = open(os.path.join(here, "kestrel_render.py"), encoding="utf-8").read()
exec(source.split("# Frame every mesh")[0])

FIELD, MODE = args[4] + "/", args[5]

# Neutral daylight of its own: the Kestrel cover's gold rims wash out this scene.
for o in [o for o in scene.objects if o.type == "LIGHT"]:
    bpy.data.objects.remove(o)
background.inputs["Strength"].default_value = 0.75
sun(4.0, (1.0, 0.93, 0.82), (0.2, 0.7, -0.68), 12)
sun(1.6, (0.75, 0.85, 1.0), (-0.9, 0.1, -0.35), 30)
sun(3.0, (1.0, 0.8, 0.55), (0.35, -0.8, -0.45), 6)
scene.view_settings.exposure = 0.0
scene.view_settings.look = "None"


def field(name, at, size=1.0, turn=0.0):
    """A Circuit part standing on the ground, at (Blender x, y)."""
    meshes = load(FIELD + name + ".fbx")
    for o in meshes:
        for slot in o.material_slots:
            base = slot.material.name.split(".")[0]
            path = FIELD + base + ".vmat"
            if os.path.exists(path):
                slot.material = material(base, vmat(path), FIELD)
    low = min(v.co.z for o in meshes for v in o.data.vertices)
    for o in meshes:
        o.scale = (size, size, size)
        o.location = (at[0], at[1], -low * size)
        o.rotation_mode = "XYZ"
        o.rotation_euler = (0, 0, math.radians(turn))
    return meshes


# What the game adds on top of the casings: key caps, legends and readout (CircuitKeypadFace/Layout),
# name tags (CircuitLabelScreens), the button's cap and the camera's lens. Points below are engine
# (forward, side, up) in the part's mesh units; a mesh faces -Y here.
INTER = bpy.data.fonts.load("C:/Windows/Fonts/arialbd.ttf")
for root in (args[1].split("/addons/")[0],):
    if os.path.exists(root + "/core/fonts/Inter-Bold.ttf"):
        INTER = bpy.data.fonts.load(root + "/core/fonts/Inter-Bold.ttf")


def linear(c):
    return tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c)


def flat_colour(rgb, glow=0.0):
    mat = bpy.data.materials.new("flat")
    mat.use_nodes = True
    shader = mat.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = (*linear(rgb), 1)
    shader.inputs["Roughness"].default_value = 0.6
    shader.inputs["Emission Color"].default_value = (*linear(rgb), 1)
    shader.inputs["Emission Strength"].default_value = glow
    return mat


class Part:
    def __init__(self, name, at, size=1.0, turn=0.0, lean=0.0):
        meshes = field(name, at, size, turn)
        self.size, self.turn, self.lean = size, math.radians(turn), math.radians(lean)
        # Leaning back turns the front up, towards the picture's high viewpoint.
        low = min(v.co.z * math.cos(self.lean) - v.co.y * math.sin(self.lean) for o in meshes for v in o.data.vertices)
        for o in meshes:
            o.rotation_euler = (-self.lean, 0, self.turn)
        self.base = Vector((at[0], at[1], -low * size))
        for o in meshes:
            o.location = self.base

    def place(self, o, point):
        x, y, z = point
        local = Vector((y, -x, z)) * self.size
        c, n = math.cos(self.lean), math.sin(self.lean)
        local = Vector((local.x, local.y * c + local.z * n, local.z * c - local.y * n))
        c, n = math.cos(self.turn), math.sin(self.turn)
        o.location = self.base + Vector((local.x * c - local.y * n, local.x * n + local.y * c, local.z))

    def box(self, centre, depth, width, height, mat):
        bpy.ops.mesh.primitive_cube_add(size=1)
        o = bpy.context.object
        o.scale = (width * self.size, depth * self.size, height * self.size)
        o.rotation_euler = (-self.lean, 0, self.turn)
        o.data.materials.append(mat)
        self.place(o, centre)

    def words(self, text, at, width, height, rgb, outline=False):
        def make(forward, grow, colour, glow):
            curve = bpy.data.curves.new("words", "FONT")
            curve.body, curve.font = text, INTER
            curve.align_x, curve.align_y = "CENTER", "CENTER"
            curve.offset = grow
            o = bpy.data.objects.new("words", curve)
            scene.collection.objects.link(o)
            bpy.context.view_layer.update()
            fit = min(width / max(o.dimensions.x, 0.01), height / 0.95)
            o.scale = (fit * self.size,) * 3
            o.rotation_euler = (math.radians(90) - self.lean, 0, self.turn)
            curve.materials.append(flat_colour(colour, glow))
            self.place(o, (at[0] + forward, at[1], at[2]))
        if outline:
            make(0.0, 0.035, (0, 0, 0), 0.0)
        make(0.012 if outline else 0.0, 0.0, rgb, 0.8)

    def tag(self, name, x, y, z):
        self.box((x + 0.01, y, z - 0.43), 0.02, 3.2, 0.14, flat_colour((0.89, 0.64, 0.18), 0.4))
        self.words(name, (x + 0.02, y, z + 0.07), 2.8, 0.82, (0.93, 0.91, 0.82))


def keypad(part):
    front, origin = 0.824, -0.37  # the face the layout calls Surface: depth 0.34, housing 7 x 10
    enamel = vmat(FIELD + "enamel.vmat")
    for key in range(14):
        if key >= 12:
            y, z, width, mesh = (key - 12.5) * 3.03, -3.448, 2.81, "key_wide"
        else:
            cell = 10 if key == 0 else 9 if key == 10 else 11 if key == 11 else key - 1
            y, z, width, mesh = (cell % 3 - 1) * 2.02, 2.168 - (cell // 3) * 1.404, 1.8, "key"
        tint = ((0.05, 0.51, 0.40) if key == 11 else (0.56, 0.22, 0.18) if key in (10, 13)
                else (0.16, 0.34, 0.54) if key == 12 else (0.145, 0.19, 0.24))
        mat = flat_colour(tint)
        cap = load(FIELD + mesh + ".fbx")
        for o in cap:
            o.data.materials.clear()
            o.data.materials.append(mat)
            o.rotation_mode = "XYZ"
            o.rotation_euler = (0, 0, part.turn)
            o.scale = (part.size, part.size, part.size)
            part.place(o, (front - 0.34, y, origin + z))
        label = str(key) if key < 10 else ("<", "OK", "SET", "RESET")[key - 10]
        part.words(label, (front + 0.02, y, origin + z), width * 0.72, 1.0, (1, 1, 1), True)
    part.words("ENTER PIN", (0.80, 0, origin + 3.42), 3.4, 0.62, (1.0, 0.72, 0.29))


def extra(part, mesh, point):
    meshes = load(FIELD + mesh + ".fbx")
    for o in meshes:
        for slot in o.material_slots:
            base = slot.material.name.split(".")[0]
            if os.path.exists(FIELD + base + ".vmat"):
                slot.material = material(base, vmat(FIELD + base + ".vmat"), FIELD)
        o.rotation_mode = "XYZ"
        o.rotation_euler = (-part.lean, 0, part.turn)
        o.scale = (part.size,) * 3
        part.place(o, point)


if MODE == "parts":
    # The cover: the turret and three big parts that read small.
    pad = Part("keypad", (-20, -8), 1.55, -20)
    keypad(pad)
    pad.tag("Keypad", 0.744, 0, 4.15)
    glass = flat_colour((1.0, 0.90, 0.55), 1.0)
    glass["glow"] = 1
    lamp = Part("lamp", (6, -24), 1.45)
    for o in scene.objects:
        for slot in o.material_slots:
            if slot.material and "lens" in slot.material.name:
                slot.link, slot.material = "OBJECT", glass
    lamp.tag("Light", -0.63, 0, -3.29)
    button = Part("button", (31, -16), 1.55, -28)
    extra(button, "button_cap", (0.84, 0, 0))
    button.tag("Button", 0.33, 0, -2.235)
else:
    # A row of parts in front of and beside the turret, facing the camera.
    Part("hoverball", (-21, 6)).tag("Hoverball", 3.35, 0, 1.64)
    pad = Part("keypad", (-18, -5), 1.0, -20)
    keypad(pad)
    pad.tag("Keypad", 0.744, 0, 4.15)
    Part("lamp", (4, -19)).tag("Light", -0.63, 0, -3.29)
    button = Part("button", (8, -26), 1.0, -28)
    extra(button, "button_cap", (0.84, 0, 0))
    button.tag("Button", 0.33, 0, -2.235)
    # The loading scene looks from lower down, where the Light would hide the Radio.
    Part("radio", (41, -3) if MODE == "scene" else (26.5, -6.8), 1.0, -18).tag("Radio", 0.62, 0, -2.045)
    cctv = Part("cctv", (-24, 16), 1.0, -30)
    extra(cctv, "cctv_lens", (2.40, 0, 0.4))
    cctv.tag("Camera", 2.06, 0, -1.78)

bpy.context.view_layer.update()
points = [c for o in scene.objects if o.type == "MESH"
          for c in (o.matrix_world @ v.co for v in o.data.vertices)]
flat = [float(v) for p in points for v in p]

if MODE == "scene":
    scene.render.film_transparent = False
    scene.render.resolution_x, scene.render.resolution_y = 3840, 2160
    camera.lens = 50
    look = Vector((0.66, 0.74, -0.14)).normalized()
    eye.rotation_euler = look.to_track_quat("-Z", "Y").to_euler()

    nodes, links = world.node_tree.nodes, world.node_tree.links
    coord = nodes.new("ShaderNodeTexCoord")
    split = nodes.new("ShaderNodeSeparateXYZ")
    ramp = nodes.new("ShaderNodeValToRGB")
    links.new(coord.outputs["Generated"], split.inputs[0])
    links.new(split.outputs["Z"], ramp.inputs[0])
    stops = ramp.color_ramp.elements
    stops[0].position, stops[0].color = 0.0, (0.55, 0.66, 0.76, 1)
    stops[1].position, stops[1].color = 0.3, (0.045, 0.14, 0.34, 1)
    middle = ramp.color_ramp.elements.new(0.08)
    middle.color = (0.25, 0.45, 0.68, 1)
    links.new(ramp.outputs[0], background.inputs["Color"])
    background.inputs["Strength"].default_value = 0.85

    bpy.ops.mesh.primitive_plane_add(size=6000)
    ground = bpy.context.object
    grass = bpy.data.materials.new("grass")
    grass.use_nodes = True
    g_nodes, g_links = grass.node_tree.nodes, grass.node_tree.links
    where = g_nodes.new("ShaderNodeNewGeometry")
    noise = g_nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 0.11
    noise.inputs["Detail"].default_value = 12
    noise.inputs["Roughness"].default_value = 0.75
    g_links.new(where.outputs["Position"], noise.inputs["Vector"])
    colours = g_nodes.new("ShaderNodeValToRGB")
    colours.color_ramp.elements[0].position = 0.35
    colours.color_ramp.elements[0].color = (0.018, 0.028, 0.006, 1)
    colours.color_ramp.elements[1].position = 0.68
    colours.color_ramp.elements[1].color = (0.11, 0.13, 0.03, 1)
    g_links.new(noise.outputs["Fac"], colours.inputs[0])
    g_links.new(colours.outputs[0], g_nodes["Principled BSDF"].inputs["Base Color"])
    g_nodes["Principled BSDF"].inputs["Roughness"].default_value = 1
    ground.data.materials.append(grass)
    bpy.context.view_layer.update()

location, _ = eye.camera_fit_coords(bpy.context.evaluated_depsgraph_get(), flat)
if MODE == "scene":
    # Pull back and shift the lens up, leaving the sky for the name.
    centre = sum(points, Vector()) / len(points)
    eye.location = centre + (location - centre) * 1.85
    camera.shift_y = 0.087
    scene.render.filepath = OUT
    bpy.ops.render.render(write_still=True)
    print("RENDERED", OUT)
else:
    # The cover art: the shared cover camera and light (the loading picture above keeps its own sky).
    exec(open(os.path.join(here, "cover_scene.py"), encoding="utf-8").read())
    shared_look(OUT)
