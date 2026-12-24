"""Renders source/access.png for Access's cover: the Hackpad and Lockpick at Circuit's smart lock, all from the addons' meshes.

The loading, materials, lights and the lock's name tag come from tools/Circuit/PartSheets.py.
    blender -b --factory-startup -P Docs/Icons/access_render.py -- <repo> <repo>/Docs/Icons/source
"""
import math
import os
import sys

repo, out = [a.replace("\\", "/") for a in sys.argv[sys.argv.index("--") + 1:][:2]]
sheets_py = repo + "/tools/Circuit/PartSheets.py"
sys.argv = sys.argv[:sys.argv.index("--") + 1] + [repo, out]
__file__ = sheets_py
exec(compile(open(sheets_py, encoding="utf-8").read().split("# Their nozzles hide")[0], sheets_py, "exec"), globals())

parts = {p["id"]: p for sheet in sheets for p in sheet["parts"]}


def bounds(added):
    bpy.context.view_layer.update()
    corners = [o.matrix_world @ Vector(c) for o in added for c in o.bound_box]
    return Vector(map(min, zip(*corners))), Vector(map(max, zip(*corners)))


def place(added, x, y, z, height, turn=(0, 0, 0)):
    """Scales a model to a height, turns it about its own middle and puts that middle at (x, y, z)."""
    low, high = bounds(added)
    scale = height / max(high - low)
    rotate = Euler([math.radians(a) for a in turn]).to_matrix().to_4x4()
    move = Matrix.Translation((x, y, z)) @ rotate @ Matrix.Scale(scale, 4) @ Matrix.Translation(-(low + high) / 2)
    for o in added:
        o.matrix_world = move @ o.matrix_world


from mathutils import Euler

exec(open(os.path.join(repo, "Docs", "Icons", "cover_scene.py"), encoding="utf-8").read())

# Two big things: the smart lock and the Hackpad in front of it with its screen lit.
start = len(shown)
build(parts["door.smart"], 0)
place(shown[start:], -3.6, 0, 0, 14.0)

FIELD, ADDON = repo + "/access/Assets/access/field/", repo + "/access/Assets/access/"
start = len(shown)
for data in model("hackpad"):
    add(data)
pad = shown[start:]
place(pad, 4.6, -3.0, -0.6, 13.0, (0, 9, 168))
for o in pad:
    for slot in o.material_slots:
        print("PAD", slot.material.name)
        if any(n in slot.material.name.lower() for n in ("screen", "led", "glow", "light")):
            lit(slot.material)

lights()
render(out + "/access.png")
