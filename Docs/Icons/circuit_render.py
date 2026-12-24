"""Renders source/circuit.png for Circuit's cover: two Buttons, an AND gate and a Lamp from the addon's own meshes.

The models, materials, lights and what the game adds on top (button cap, name tags) come from tools/Circuit/PartSheets.py.
    blender -b --factory-startup -P Docs/Icons/circuit_render.py -- <repo> <repo>/Docs/Icons/source
"""
import os
import sys

repo, out = [a.replace("\\", "/") for a in sys.argv[sys.argv.index("--") + 1:][:2]]
sheets_py = repo + "/tools/Circuit/PartSheets.py"
sys.argv = sys.argv[:sys.argv.index("--") + 1] + [repo, out]
__file__ = sheets_py
exec(compile(open(sheets_py, encoding="utf-8").read().split("# Their nozzles hide")[0], sheets_py, "exec"), globals())

parts = {p["id"]: p for sheet in sheets for p in sheet["parts"]}


def place(ident, x, z):
    """A part in the Industrial style with its middle at (side, up)."""
    start = len(shown)
    build(parts[ident], 0)
    added = shown[start:]
    bpy.context.view_layer.update()
    corners = [o.matrix_world @ Vector(c) for o in added for c in o.bound_box]
    low, high = Vector(map(min, zip(*corners))), Vector(map(max, zip(*corners)))
    move = Matrix.Translation(Vector((x - (low.x + high.x) / 2, 0, z - (low.z + high.z) / 2)))
    for o in added:
        o.matrix_world = move @ o.matrix_world
    return high - low


exec(open(os.path.join(repo, "Docs", "Icons", "cover_scene.py"), encoding="utf-8").read())

# Two big parts and the wire between them: the button is pressed, the lamp is on.
button = place("input.button", -6.2, -1.6)
start = len(shown)
place("display.lamp", 5.6, 1.6)
lamp = shown[start:]
glass = paint((1.0, 0.90, 0.55), 0.35, glow=1.0)
for o in lamp:
    for slot in o.material_slots:
        if "lens" in slot.material.name:
            slot.link, slot.material = "OBJECT", glass

wire = bpy.data.curves.new("wire", "CURVE")
wire.dimensions, wire.bevel_depth, wire.bevel_resolution = "3D", 0.22, 8
spline = wire.splines.new("BEZIER")
spline.bezier_points.add(1)
for point, at, out_by, in_by in ((spline.bezier_points[0], (-3.9, -0.2, -2.6), (3.4, -1.0, -1.6), (-1, 0, 0)),
                                 (spline.bezier_points[1], (2.6, -0.2, 0.4), (1, 0, 0), (-3.4, -1.0, -1.6))):
    point.co = at
    point.handle_left_type = point.handle_right_type = "FREE"
    point.handle_right, point.handle_left = Vector(at) + Vector(out_by), Vector(at) + Vector(in_by)
wire.materials.append(paint((0.10, 1.0, 0.36), 0.4, glow=1.1))
cable = bpy.data.objects.new("wire", wire)
scene.collection.objects.link(cable)

lights()
render(out + "/circuit.png")
