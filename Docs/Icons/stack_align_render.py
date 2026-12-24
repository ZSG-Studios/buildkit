"""Stack's and Align's cover art, in the shared cover look.

blender -b --factory-startup -P Docs/Icons/stack_align_render.py -- <full path>/Docs/Icons/source
"""
import os
import sys

exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "cover_scene.py"), encoding="utf-8").read())

SIZE = (2200, 1345)
out = sys.argv[sys.argv.index("--") + 1]
S = 4.0


def outline(centre, size, mat, beam):
    """A crate's twelve edges, for a place a crate is going to be."""
    cx, cy, cz = centre
    half = size / 2 - beam / 2
    for a in (-half, half):
        for b in (-half, half):
            block((cx + a, cy + b, cz), (beam, beam, size), mat, beam * 0.3)
            block((cx + a, cy, cz + b), (beam, size, beam), mat, beam * 0.3)
            block((cx, cy + a, cz + b), (size, beam, beam), mat, beam * 0.3)


def round_piece(start, end, first, last, mat):
    """A cylinder or cone from start to end."""
    start, end = Vector(start), Vector(end)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=40, radius1=first, radius2=last, depth=(end - start).length)
    data = bpy.data.meshes.new("round")
    bm.to_mesh(data)
    bm.free()
    data.materials.append(mat)
    o = bpy.data.objects.new("round", data)
    bpy.context.scene.collection.objects.link(o)
    o.matrix_world = Matrix.LocRotScale((start + end) / 2, (end - start).to_track_quat("Z", "Y"), None)


def point(at, radius, mat, rim):
    for name, r, m in (("dot", radius, mat),):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=4, radius=r)
        data = bpy.data.meshes.new(name)
        bm.to_mesh(data)
        bm.free()
        data.materials.append(m)
        for face in data.polygons:
            face.use_smooth = True
        o = bpy.data.objects.new(name, data)
        bpy.context.scene.collection.objects.link(o)
        o.location = at
    for axis in (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))):   # the pick cross
        round_piece(Vector(at) - axis * radius * 2.1, Vector(at) + axis * radius * 2.1, radius * 0.16, radius * 0.16, rim)


# Stack: three crates climbing in steps, and the next one as an outline.
setup()
step = Vector((S * 1.04, 0, S * 0.52))
for i in range(3):
    crate(step * i, S)
outline(step * 3, S, paint((0.35, 0.92, 1.0), glow=1.1), S * 0.05)
render(os.path.join(out, "stack.png"))

# Align: a crate set on another by two points; where it will sit is an outline.
setup()
crate((0, 0, 0), S)
ghost = paint((0.35, 0.92, 1.0), glow=1.1)
outline((0, 0, S), S, ghost, S * 0.045)
moving = Vector((-S * 1.3, 0, S * 1.85))
crate(moving, S)
corner = Vector((-S / 2, -S / 2, 0))
start = moving + corner + Vector((0, 0, -S / 2))          # bottom front left of the crate being moved
end = corner + Vector((0, 0, S / 2))                      # top front left of the one below
yellow = paint((1.0, 0.82, 0.15), glow=0.7)
white = paint((1.0, 1.0, 1.0), glow=0.8)
for at in (start, end):
    point(at, S * 0.075, yellow, white)
way = (end - start).normalized()
tail, tip = start + way * S * 0.2, end - way * S * 0.17
neck = tip - way * S * 0.26
round_piece(tail, neck, S * 0.038, S * 0.038, yellow)
round_piece(neck, tip, S * 0.12, 0.0, yellow)
render(os.path.join(out, "align.png"))
