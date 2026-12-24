"""Renders source/surface.png for Surface's cover: a wooden crate, an arrow, the same crate in another material
in the middle of the change, in the shared look of cover_scene.py.

    blender -b --factory-startup -P Docs/Icons/surface_render.py -- <repo>/Docs/Icons/source
"""
import math
import os
import sys

exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "cover_scene.py"), encoding="utf-8").read())
out = sys.argv[sys.argv.index("--") + 1]
SIZE = (2250, 1375)                                 # the shared shape, wide enough for 2048 and up
setup()


def solid(points, depth, mat, at, bevel=0.06):
    """A flat shape in x (right) and z (up) with thickness."""
    bm = bmesh.new()
    face = bm.faces.new([bm.verts.new((x, -depth / 2, z)) for x, z in points])
    moved = bmesh.ops.extrude_face_region(bm, geom=[face])["geom"]
    bmesh.ops.translate(bm, vec=(0, depth, 0), verts=[v for v in moved if isinstance(v, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    data = bpy.data.meshes.new("shape")
    bm.to_mesh(data)
    bm.free()
    data.materials.append(mat)
    o = bpy.data.objects.new("shape", data)
    bpy.context.scene.collection.objects.link(o)
    o.location = at
    if bevel:
        soft = o.modifiers.new("bevel", "BEVEL")
        soft.width, soft.segments = bevel, 3
    return o


def smooth(o):
    for face in o.data.polygons:
        face.use_smooth = True
    return o


def ball(centre, radius, mat):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=64, ring_count=32, radius=radius, location=centre)
    o = smooth(bpy.context.object)
    o.data.materials.append(mat)
    ring = paint((0.74, 0.76, 0.80), 0.4, 0.5)
    bpy.ops.mesh.primitive_torus_add(major_radius=radius * 0.78, minor_radius=radius * 0.2, major_segments=64,
                                     minor_segments=16, location=(centre[0], centre[1], centre[2] - radius * 0.82))
    smooth(bpy.context.object).data.materials.append(ring)


# Before: the plain wooden crate. After: the same crate as blue metal.
crate((-4.3, 0.6, 0.9), 4.0, 8)
made = crate((2.5, 0.0, -1.0), 5.2, 8,
      wood=paint((0.22, 0.46, 0.72), 0.42, 0.35, 0.0, grain=0.28),
      frame=paint((0.52, 0.72, 0.90), 0.34, 0.6, 0.03, grain=0.18),
      iron=paint((0.30, 0.42, 0.62), 0.3, 0.7))
made[5].data.materials[0] = paint((0.30, 0.52, 0.76), 0.95, grain=0.25)    # the lid: the back light would glare flat white on metal

# The arrow: a band along an arc from the first crate down to the second, with a head.
centre, middle, half = (0.0, -1.0), 3.0, 0.34
start, end = math.radians(148), math.radians(38)
steps = [start + (end - start) * i / 32 for i in range(33)]
point = lambda a, r: (centre[0] + r * math.cos(a), centre[1] + r * math.sin(a))
tip = point(end - math.radians(24), middle)
shape = [point(a, middle + half) for a in steps] + [point(end, middle + 0.95), tip, point(end, middle - 0.95)]
shape += [point(a, middle - half) for a in reversed(steps)]
solid([(x * 1.05, z * 0.8 + 1.55) for x, z in shape], 0.55, paint((1.0, 0.80, 0.10), 0.35, glow=0.08), (-0.75, -4.2, 1.35), 0.1)


# Glints on the new material.
glint = paint((1.0, 1.0, 1.0), 0.5, glow=1.5)
star = [(math.sin(i * math.pi / 4) * (0.55 if i % 2 == 0 else 0.09), math.cos(i * math.pi / 4) * (0.55 if i % 2 == 0 else 0.09)) for i in range(8)]
for at, scale in (((0.1, -3.4, 0.3), 1.0), ((5.5, -3.0, 0.85), 0.8), ((4.3, -3.6, -3.4), 0.9)):
    solid([(x * scale, z * scale) for x, z in star], 0.04, glint, at, 0)

render(out + "/surface.png")
