"""Renders Circuit's parts for the Workshop sheets: one transparent tile per part and style, as the game dresses it.

    blender -b --factory-startup -P PartSheets.py -- <repo> <out folder> [part,part,...]

Naming parts shoots only those again; the other tiles stay. Writes the tiles and sheets.json; PartSheets.ps1 lays them out.
"""
import json
import math
import os
import re
import sys

import bpy
from mathutils import Matrix, Vector

args = sys.argv[sys.argv.index("--") + 1:]
REPO, OUT = args[0], args[1]
ONLY = args[2].split(",") if len(args) > 2 and args[2] else []
# Mesh units a tile shows at least, so small parts keep their real size beside each other.
SCALE = 7.5
ADDON = REPO + "/circuit/Assets/circuit/"
FIELD = ADDON + "field/"
STYLES = ["", "_residential", "_commercial", "_underground"]
INK = [0xEDE9D0, 0xFFF5D7, 0xEFFBFF, 0xFFE4AB]
ACCENT = [0xE3A22F, 0xE6AA59, 0x54CEDE, 0xEDA32E]
TV_UP = None


def read(path):
    return open(path, encoding="utf-8-sig").read()


# The catalogue, the names and the nameplates, from the sources the game itself reads.
catalog = re.findall(r'^\s*new\( "([a-z0-9._]+)", "[^"]+", (\w+),', read(ADDON + "Shared/CircuitCatalog.csx"), re.M)
looks = {}
for line in read(ADDON + "Shared/CircuitLooks.csx").splitlines():
    found = re.search(r'\["([a-z0-9._]+)"\] = new CircuitLookEntry \{.*?Name = "([^"]+)"(.*)', line)
    if found:
        face = re.search(r'CircuitLookFace\.(\w+), FaceColor = "(#\w+)"', found.group(3))
        looks[found.group(1)] = (found.group(2), face.groups() if face else None)
plates = {name: [float(v.rstrip("f")) for v in values.split(",")] for name, values in re.findall(
    r'\["(\w+)"\] = new\[\] \{ ([^}]+?) \}', read(ADDON + "Client/CircuitLabelScreens.csx"))}
glass = {k: float(v) for k, v in re.findall(r'const float (Glass\w+) = (-?[\d.]+)f', "".join(
    read(os.path.join(root, f)) for root, _, files in os.walk(ADDON) for f in files if f.endswith(".csx")))}

SCREENS = {i for i, (_, face) in looks.items() if face}


def mesh_of(part):
    if part.startswith("gate."):
        return "gate"
    if part in SCREENS:
        return "monitor"
    return {"display.camera": "cctv", "output.voice_speaker": "sound_emitter", "input.numpad_output": "numpad",
            "chip": "chip"}.get(part, part.split(".")[-1])


SHEETS = [
    ("Buttons & Sensors", ["Inputs", "Sensors"]),
    ("Screens, Sound & Links", ["Displays", "Comms"]),
    ("Movement & Doors", ["Physics", "Doors"]),
    ("Maths", ["Arithmetic"]),
    ("Comparison & Logic", ["Comparison", "Logic"]),
    ("Trig, Memory, Time & Chips", ["Trig", "Memory", "Timing", "Selection", "Chips"]),
    ("Vectors", ["Vectors"]),
    ("Text", ["Strings"]),
]
# The door fittings are not catalogue entries: the door tool places them.
catalog += [("door.handle", "Doors"), ("door.key", "Doors"), ("door.keypad", "Doors"), ("door.smart", "Doors")]
looks.update({"door.handle": ("Door handle", None), "door.key": ("Key lock", None),
              "door.keypad": ("Keypad", None), "door.smart": ("Smart lock", None)})

sheets, missing = [], []
for title, groups in SHEETS:
    parts = []
    for part, category in catalog:
        if category not in groups:
            continue
        mesh = "door_" + part[5:] if part.startswith("door.") else mesh_of(part)
        if part not in looks or not os.path.exists(FIELD + mesh + ".vmdl"):
            missing.append(part)
            continue
        parts.append({"id": part, "name": looks[part][0], "mesh": mesh, "face": looks[part][1]})
    sheets.append({"title": title, "parts": parts})
covered = {c for _, groups in SHEETS for c in groups}
missing += [p for p, c in catalog if c not in covered]

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
materials, models = {}, {}


def linear(value):
    return tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in value)


def rgb(number):
    return ((number >> 16) / 255, ((number >> 8) & 255) / 255, (number & 255) / 255)


def flat(colour, glow=0.0):
    key = ("flat", tuple(colour), glow)
    if key not in materials:
        mat = materials[key] = bpy.data.materials.new("flat")
        mat.use_nodes = True
        shader = mat.node_tree.nodes["Principled BSDF"]
        shader.inputs["Base Color"].default_value = (*linear(colour), 1) if not glow else (0, 0, 0, 1)
        shader.inputs["Roughness"].default_value = 0.6
        shader.inputs["Emission Color"].default_value = (*linear(colour), 1)
        shader.inputs["Emission Strength"].default_value = glow
    return materials[key]


def vmat(path):
    if path in materials:
        return materials[path]
    values = {}
    for line in read(ADDON + "../" + path).splitlines():
        pair = line.strip().split(None, 1)
        if len(pair) == 2 and pair[0].startswith(("Texture", "g_", "F_")):
            values[pair[0]] = pair[1].strip('"')
    mat = materials[path] = bpy.data.materials.new(path)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    shader = nodes["Principled BSDF"]

    def texture(key, data):
        file = values.get(key, "")
        if not file or "default" in file:
            return None
        node = nodes.new("ShaderNodeTexImage")
        node.image = bpy.data.images.load(ADDON + "../" + file, check_existing=True)
        if data:
            node.image.colorspace_settings.name = "Non-Color"
        return node.outputs["Color"]

    for key, socket, data in (("TextureColor", "Base Color", False), ("TextureRoughness", "Roughness", True),
                              ("TextureMetalness", "Metallic", True)):
        out = texture(key, data)
        if out:
            links.new(out, shader.inputs[socket])
    return mat


def model(name, group=None):
    """The meshes of a .vmdl with its material remaps, and a material group on top."""
    key = (name, group)
    if key not in models:
        text = read(FIELD + name + ".vmdl")
        pairs = r'from\s*=\s*"([^"]+)"\s*,?\s*to\s*=\s*"([^"]+)"'
        default = text.split('"DefaultMaterialGroup"')[1].split('"MaterialGroup"')[0].split("RenderMesh")[0] \
            if '"DefaultMaterialGroup"' in text else ""
        remap = dict(re.findall(pairs, default))
        if group:
            found = re.search(r'name\s*=\s*"%s"\s*,?\s*remaps\s*=\s*\[(.*?)\]' % group, text, re.S)
            swap = dict(re.findall(pairs, found.group(1)))
            remap = {k: swap.get(v, v) for k, v in remap.items()}
        meshes = []
        for file in re.findall(r'filename\s*=\s*"([^"]+\.fbx)"', text):
            before = set(bpy.data.objects)
            bpy.ops.import_scene.fbx(filepath=ADDON + "../" + file)
            new = [o for o in bpy.data.objects if o not in before]
            for o in [o for o in new if o.type == "MESH"]:
                data = o.data.copy()
                data.transform(o.matrix_world)
                for i, slot in enumerate(o.material_slots):
                    source = re.sub(r"(\.vmat)?(\.\d{3})?$", "", slot.material.name) + ".vmat"
                    target = remap.get(source, "circuit/field/" + source)
                    data.materials[i] = vmat(target)
                meshes.append(data)
            for o in new:
                bpy.data.objects.remove(o)
        models[key] = meshes
    return models[key]


shown = []


def add(data, matrix=Matrix()):
    o = bpy.data.objects.new("part", data)
    scene.collection.objects.link(o)
    o.matrix_world = matrix
    shown.append(o)
    return o


def at(point):
    """Engine (forward, side, up) in mesh units; a mesh faces -Y here."""
    return Vector((point[1], -point[0], point[2]))


cube = None


def box(centre, depth, width, height, mat):
    global cube
    if cube is None:
        bpy.ops.mesh.primitive_cube_add(size=1)
        cube = bpy.context.object.data
        bpy.data.objects.remove(bpy.context.object)
    data = cube.copy()
    data.materials.clear()
    data.materials.append(mat)
    add(data, Matrix.LocRotScale(at(centre), None, (width, depth, height)))


FONT = bpy.data.fonts.load("C:/Windows/Fonts/arialbd.ttf")


SYMBOLS = bpy.data.fonts.load("C:/Windows/Fonts/seguisym.ttf")


def words(text, point, width, height, colour, glow=1.0, font=None):
    curve = bpy.data.curves.new("words", "FONT")
    curve.body, curve.font = text, font or FONT
    curve.align_x, curve.align_y = "CENTER", "CENTER"
    o = add(curve)
    bpy.context.view_layer.update()
    fit = min(width / max(o.dimensions.x, 0.01), height / max(o.dimensions.y, 0.72))
    o.matrix_world = Matrix.LocRotScale(at(point), Matrix.Rotation(math.radians(90), 3, "X").to_quaternion(), (fit,) * 3)
    curve.materials.append(flat(colour, glow))


def keypad():
    front, origin = 0.824, -0.37
    for key in range(14):
        if key >= 12:
            y, z, width, mesh = (key - 12.5) * 3.03, -3.448, 2.81, "key_wide"
        else:
            cell = 10 if key == 0 else 9 if key == 10 else 11 if key == 11 else key - 1
            y, z, width, mesh = (cell % 3 - 1) * 2.02, 2.168 - (cell // 3) * 1.404, 1.8, "key"
        tint = ((0.05, 0.51, 0.40) if key == 11 else (0.56, 0.22, 0.18) if key in (10, 13)
                else (0.16, 0.34, 0.54) if key == 12 else (0.145, 0.19, 0.24))
        for data in model(mesh):
            data = data.copy()
            data.materials.clear()
            data.materials.append(flat(tint))
            add(data, Matrix.Translation(at((front - 0.34, y, origin + z))))
        label = str(key) if key < 10 else ("<", "OK", "SET", "RESET")[key - 10]
        words(label, (front + 0.02, y, origin + z), width * 0.72, 0.75, (1, 1, 1))
    words("ENTER PIN", (0.80, 0, origin + 3.42), 3.4, 0.5, (1.0, 0.72, 0.29))


# What a working part shows, in the formats the components write (CircuitMeterScreen, CircuitField.Reading).
SCREEN = {
    "display.text_screen": "WELCOME\nDoor is open",
    "display.gauge": "\u256d\u2500\u2500\u252c\u2500\u2500\u256e\n0   \u2197   100\n72 %",
    "display.progress": "65 %\n" + "\u2588" * 8 + "\u2591" * 4,
    "display.graph": "48 u/s",
    "display.console_screen": "Power on\nDoor 1 open\nVisitor: 3\nAlarm off",
}
TRACE = "".join("\u2581\u2582\u2583\u2584\u2585\u2586\u2587\u2588"[int(v)] for v in "112345676543223456776545")
PICTURE = [  # a player's drawing on the digital screen, sixteen by sixteen
    "................", ".....YYYYYY.....", "...YYYYYYYYYY...", "..YYYYYYYYYYYY..",
    ".YYY..YYYY..YYY.", ".YYY..YYYY..YYY.", "YYYYYYYYYYYYYYYY", "YYYYYYYYYYYYYYYY",
    "YYYYYYYYYYYYYYYY", "YY.YYYYYYYYYY.YY", ".YY.YYYYYYYY.YY.", ".YYY........YYY.",
    "..YYYYYYYYYYYY..", "...YYYYYYYYYY...", ".....YYYYYY.....", "................"]
# Text, then the rectangle CircuitLookPanels gives it: width, height, side, up, depth (None: the default).
READINGS = {
    "input.constant": ("42", None),
    "input.numpad": ("5   ON", (6.65, 1.9, 0, 0, 0.679)),
    "input.numpad_output": ("8   OFF", (6.65, 1.9, 0, 0, 0.679)),
    "input.pod": ("VACANT", (6.65, 1.9, 0, 0, 0.679)),
    "sensor.gps": ("128  -64  32", None),
    "sensor.gyroscope": ("0  90  0", None),
    "sensor.speedometer": ("12.5", None),
    "sensor.ranger": ("96.0", (4.15, 0.72, 0, -1.87, 0.9515)),
    "sensor.target_finder": ("1 @ 240", (4.15, 0.72, 0, -1.87, 0.9515)),
    "physics.latch": ("OPEN", (4, 0.92, 0, -1.89, 0.789)),
    "physics.weight": ("100", (4.45, 1.65, 0, 0, 2.319)),
    "physics.hoverball": ("Z 64", (3.48, 1.75, 0, 0, None)),
    "physics.hydraulic": ("IDLE", (1.52, 1.04, 0, 0.72, None)),
    "display.camera": ("LIVE", (1.2, 0.45, -1.79, 1.39, 2.02)),
    "comms.radio": ("001   LOCAL", (None, None, 0, 0, 0.774)),
}


def picture(path, centre, width, height):
    mat = bpy.data.materials.new("feed")
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    image = nodes.new("ShaderNodeTexImage")
    image.image = bpy.data.images.load(path, check_existing=True)
    shader = nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = (0, 0, 0, 1)
    links.new(image.outputs["Color"], shader.inputs["Emission Color"])
    shader.inputs["Emission Strength"].default_value = 1
    bpy.ops.mesh.primitive_plane_add(size=1)
    data = bpy.context.object.data
    bpy.data.objects.remove(bpy.context.object)
    data.materials.append(mat)
    add(data, Matrix.LocRotScale(at(centre), Matrix.Rotation(math.radians(90), 3, "X").to_quaternion(), (width, height, 1)))


def face(part, low, high):
    """What is on the glass or in the readout window."""
    ident = part["id"]
    size, front = high - low, -low.y
    middle = (low.z + high.z) / 2
    if ident in SCREENS or ident == "display.monitor":
        up = middle + glass["GlassUp"]
        width, height = size.x - 1.4, size.z - glass["GlassTrim"]
        if ident == "display.monitor":
            picture(REPO + "/tools/Circuit/PartSheets-feed.png", (front + 0.04, 0, up), width, height)
        elif ident == "display.digital_screen":
            side = min(48, height)
            box((front + 0.01, 0, up), 0.01, side, side, flat((0.002, 0.002, 0.002)))
            for row, line in enumerate(PICTURE):
                for column, dot in enumerate(line):
                    if dot == "Y":
                        box((front + 0.04, (column - 7.5) * side / 16, up + (7.5 - row) * side / 16),
                            0.01, side / 16, side / 16, flat((1.0, 0.7, 0.28), 1.0))
        else:
            colour = part["face"][1] if ident == "display.console_screen" else "#ffffff"
            colour = tuple(int(colour[i:i + 2], 16) / 255 for i in (1, 3, 5))
            symbols = ident in ("display.gauge", "display.progress")
            if ident == "display.graph":
                words(SCREEN[ident], (front + 0.04, 0, up + height * 0.22), width * 0.8, height * 0.32, colour)
                words(TRACE, (front + 0.04, 0, up - height * 0.22), width * 0.86, height * 0.4, colour, font=SYMBOLS)
            else:
                words(SCREEN[ident], (front + 0.04, 0, up), width * 0.9, height * 0.8, colour,
                      font=SYMBOLS if symbols else None)
    elif ident in READINGS:
        text, rect = READINGS[ident]
        width, height, side, up, depth = rect or (None, None, 0, 0, None)
        width, height = width or size.x - 2.48, height or size.z * 0.34
        colour = (0.86, 0.93, 1.0) if ident == "physics.hydraulic" else (0.52, 1.0, 0.71)
        words(text, ((depth if depth is not None else front) + 0.035, side, middle + up), width * 0.9, height * 0.72, colour)


def build(part, style):
    suffix = STYLES[style]
    name = part["mesh"] + suffix
    group = "gate_" + part["id"][5:] if part["id"].startswith("gate.") else None
    for data in model(name, group):
        add(data)
    bpy.context.view_layer.update()
    corners = [o.matrix_world @ Vector(c) for o in shown for c in o.bound_box]
    low, high = Vector(map(min, zip(*corners))), Vector(map(max, zip(*corners)))
    extra = {"input.button": ("button_cap", (0.84, 0, 0)), "display.camera": ("cctv_lens", (2.40, 0, 0.4)),
             "physics.servo": ("servo_rotor", (0, 0, 0))}.get(part["id"])
    if extra:
        for data in model(extra[0]):
            add(data, Matrix.Translation(at(extra[1])))
    if part["id"] == "input.keypad":
        keypad()
    if part["id"] == "door.keypad":
        # The keys are one mesh set on the casting (CircuitDoorMount.KeypadBody).
        for data in model("key_idle"):
            add(data, Matrix.LocRotScale(at((0.82, 0, 5.15)), None, (0.68, 1, 0.68)))
        words("ENTER PIN", (1.665, 0, 7.652), 3.6, 0.42, (1.0, 0.72, 0.29))
    face(part, low, high)
    # A door fitting's board carries the door's name, or what the door tool calls the fitting.
    plate = plates.get(part["mesh"])
    if plate:
        x, y, z, width, height = plate
        box((x + 0.01, y, z - height / 2 + 0.07), 0.02, width, 0.14, flat(rgb(ACCENT[style]), 1.0))
        words(part["name"], (x + 0.03, y, z + 0.07), width - 0.4, height - 0.3, rgb(INK[style]))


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
scene.camera = eye

# Their nozzles hide the name tag from above, so these are seen from just below.
BELOW = {"physics.forcer", "physics.vector_thruster", "physics.hydraulic", "comms.plug"}


def aim(part):
    global look, right, above
    look = Vector((-0.36, 0.90, 0.16 if part in BELOW else -0.25)).normalized()
    eye.rotation_euler = look.to_track_quat("-Z", "Y").to_euler()
    turn = eye.rotation_euler.to_matrix()
    right, above = turn @ Vector((1, 0, 0)), turn @ Vector((0, 1, 0))


scene.render.engine = "BLENDER_EEVEE"
scene.eevee.taa_render_samples = 32
scene.render.resolution_x = scene.render.resolution_y = 440
scene.render.film_transparent = True
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.view_settings.view_transform = "Standard"


def clear():
    for o in shown:
        bpy.data.objects.remove(o)
    shown.clear()


def extent():
    bpy.context.view_layer.update()
    graph = bpy.context.evaluated_depsgraph_get()
    across, upward = [], []
    for o in shown:
        if o.type == "MESH":
            for v in o.data.vertices:
                p = o.matrix_world @ v.co
                across.append(p.dot(right))
                upward.append(p.dot(above))
    return min(across), max(across), min(upward), max(upward)


os.makedirs(OUT, exist_ok=True)
for sheet in sheets:
    assert len(sheet["parts"]) <= 16, "a sheet has sixteen slots: " + sheet["title"]
    for part in sheet["parts"]:
        if ONLY and part["id"] not in ONLY:
            continue
        aim(part["id"])
        # One scale for the four styles of a part, so they compare.
        sizes, middles = [], []
        for style in range(4):
            build(part, style)
            a, b, c, d = extent()
            sizes.append(max(b - a, d - c))
            middles.append(((a + b) / 2, (c + d) / 2))
            clear()
        camera.ortho_scale = max(max(sizes) * 1.04, SCALE)
        for style in range(4):
            build(part, style)
            x, y = middles[style]
            eye.location = right * x + above * y - look * 200
            scene.render.filepath = "%s/%s_%d.png" % (OUT, part["id"], style)
            bpy.ops.render.render(write_still=True)
            clear()

json.dump({"sheets": sheets, "missing": missing}, open(OUT + "/sheets.json", "w"), indent=1)
print("DONE parts=%d missing=%s" % (sum(len(s["parts"]) for s in sheets), missing))
