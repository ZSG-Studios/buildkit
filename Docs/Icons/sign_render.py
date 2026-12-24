"""Renders source/sign.png for Sign's cover: a screen as the addon draws it (flat panel, border, outlined Poppins
lines) with the shared crate behind it, in the shared look of cover_scene.py.

    blender -b --factory-startup -P Docs/Icons/sign_render.py -- <repo>/Docs/Icons/source <engine game folder>
"""
import os
import sys

exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "cover_scene.py"), encoding="utf-8").read())
out, game = sys.argv[sys.argv.index("--") + 1:][:2]
SIZE = (2250, 1375)                                 # the shared shape, wide enough for 2048 and up
setup()
bold = bpy.data.fonts.load(os.path.join(game, "core", "fonts", "Poppins-Bold.ttf"))


def text(line, size, z, mat, y, width, offset=0.0):
    curve = bpy.data.curves.new("line", "FONT")
    curve.body, curve.font, curve.size = line, bold, size
    curve.align_x, curve.align_y = "CENTER", "CENTER"
    curve.offset, curve.extrude = offset, 0.03
    curve.materials.append(mat)
    o = bpy.data.objects.new("line", curve)
    bpy.context.scene.collection.objects.link(o)
    o.location, o.rotation_euler = (0, y, z), (math.radians(90), 0, 0)
    bpy.context.view_layer.update()
    if o.dimensions.x > width:                      # the addon shrinks what does not fit; so does this
        curve.size *= width / o.dimensions.x
    return curve


width, height, border, deep = 10.6, 6.2, 0.22, 0.45
block((0, 0, 0), (width, deep, height), paint((0.07, 0.10, 0.17), 0.8), 0.04)
edge = paint((0.30, 0.79, 0.94), 0.45, glow=0.12)
for z in (-1, 1):
    block((0, -0.04, z * (height - border) / 2), (width + 0.02, deep + 0.08, border), edge, 0.03)
for x in (-1, 1):
    block((x * (width - border) / 2, -0.04, 0), (border, deep + 0.08, height - 2 * border), edge, 0.03)

outline = paint((0.02, 0.03, 0.05), 0.9)
front = -deep / 2
for line, size, z, colour in (("WELCOME", 2.6, 1.5, (1.0, 1.0, 1.0)),
                              ("BUILD ZONE", 1.8, -0.5, (0.36, 0.95, 0.96)),
                              ("12 PLAYERS ONLINE", 1.05, -2.1, (1.0, 0.83, 0.24))):
    top = text(line, size, z, paint(colour, 0.6, glow=0.35), front - 0.09, width - 1.1)
    text(line, top.size, z, outline, front - 0.035, 100, offset=top.size * 0.035)

crate((5.4, 3.8, -3.0), 4.6, 14)

render(out + "/sign.png")
