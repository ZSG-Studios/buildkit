"""Renders source/safeguard.png: a thrown crate smashing against a curved shield, a player safe behind it.

    blender -b --factory-startup -P Docs/Icons/safeguard_render.py -- <out.png>
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

OUT = sys.argv[sys.argv.index("--") + 1]
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "cover_scene.py"), encoding="utf-8").read())
setup()

def tube(points, radius, mat, taper=1.0, closed=False):
    """A round bar through the points, thinning to taper times its radius at the last one."""
    curve = bpy.data.curves.new("tube", "CURVE")
    curve.dimensions, curve.bevel_depth, curve.bevel_resolution, curve.use_fill_caps = "3D", radius, 8, True
    spline = curve.splines.new("POLY")
    spline.points.add(len(points) - 1)
    spline.use_cyclic_u = closed
    for i, (point, at) in enumerate(zip(spline.points, points)):
        point.co = (*at, 1)
        point.radius = 1 + (taper - 1) * i / (len(points) - 1)
    curve.materials.append(mat)
    o = bpy.data.objects.new("tube", curve)
    bpy.context.scene.collection.objects.link(o)
    return o


WIDE, TALL, BULGE = 4.0, 5.9, 0.9
CENTRE, TURN = Vector((0.0, -1.0, 0.0)), math.radians(-24)
PLACE = Matrix.Translation(CENTRE) @ Matrix.Rotation(TURN, 4, "Z")


def outline(shrink=0.0):
    """The shield's edge, seen from the front."""
    half, top, waist = WIDE / 2 - shrink, TALL / 2 - shrink, TALL * 0.04
    right = [(half * i / 6, top - 0.16 * top * (i / 6) ** 2) for i in range(1, 7)]
    right.append((half * 0.98, waist))
    for i in range(1, 17):
        t = i / 16
        right.append((half * 0.98 * math.cos(t * math.pi / 2) ** 0.75,
                      waist - (TALL / 2 + waist - shrink * 1.3) * math.sin(t * math.pi / 2) ** 1.15))
    return [(0, top)] + right + [(-x, z) for x, z in reversed(right[:-1])]


def on(x, z, lift=0.0):
    """A point of the curved face, in the scene."""
    s = min(1.0, (x / (WIDE / 2)) ** 2 + (z / (TALL / 2)) ** 2)
    return PLACE @ Vector((x, -BULGE * (1 - s) - lift, z))


# The barrier: a large curved shield, clear red, with a lit edge. The crate shows through it.
glass = paint((0.95, 0.10, 0.14), 0.2, 0.1, glow=0.25)
glass.node_tree.nodes["Principled BSDF"].inputs["Alpha"].default_value = 0.42
glass.surface_render_method = "BLENDED"
edge = outline()
STEPS, around = 12, len(edge)
points = [on(x * k / STEPS, z * k / STEPS) for k in range(1, STEPS + 1) for x, z in edge] + [on(0, 0)]
faces = [(len(points) - 1, i, (i + 1) % around) for i in range(around)]
for k in range(STEPS - 1):
    a, b = k * around, (k + 1) * around
    faces += [(a + i, b + i, b + (i + 1) % around, a + (i + 1) % around) for i in range(around)]
mesh = bpy.data.meshes.new("barrier")
mesh.from_pydata(points, [], faces)
mesh.materials.append(glass)
for face in mesh.polygons:
    face.use_smooth = True
bpy.context.scene.collection.objects.link(bpy.data.objects.new("barrier", mesh))
tube([on(x, z) for x, z in edge], 0.15, paint((1.0, 0.82, 0.80), 0.4, glow=1.0), closed=True)

# The player behind the barrier: our own figure, a dark shape with a lit edge, at ease with a hand on one hip.
def figure(feet, height, turn):
    import bmesh
    unit = height / 7.6                             # heads
    place = Matrix.LocRotScale(feet, Matrix.Rotation(math.radians(turn), 3, "Z").to_quaternion(), (unit, unit, unit))
    shape = bmesh.new()

    def blob(at, radius):
        bmesh.ops.create_icosphere(shape, subdivisions=2, radius=radius, matrix=Matrix.Translation(at))

    def limb(points):
        """A rounded, tapering run through (x, y, z, radius) points."""
        for a, b in zip(points, points[1:]):
            start, end = Vector(a[:3]), Vector(b[:3])
            count = max(2, int((end - start).length / (min(a[3], b[3]) * 0.35)) + 1)
            for i in range(count + 1):
                t = i / count
                blob(start.lerp(end, t), a[3] + (b[3] - a[3]) * t)

    # x: the figure's own left and right; z: heads above the ground. Weight on the left leg, the right knee easy.
    limb([(-0.36, 0.0, 3.9, 0.42), (-0.39, 0.0, 2.1, 0.29), (-0.43, 0.02, 0.28, 0.20)])
    limb([(-0.40, 0.02, 0.18, 0.17), (-0.44, -0.42, 0.14, 0.14)])
    limb([(0.36, 0.0, 3.9, 0.42), (0.62, -0.20, 2.15, 0.29), (0.80, 0.08, 0.34, 0.20)])
    limb([(0.74, 0.08, 0.24, 0.17), (0.92, -0.34, 0.14, 0.14)])
    limb([(-0.20, 0.0, 3.95, 0.44), (0.20, 0.0, 3.95, 0.44)])
    limb([(0.0, 0.0, 4.0, 0.50), (-0.02, 0.0, 4.7, 0.55), (-0.03, 0.0, 5.5, 0.70)])
    limb([(-0.74, 0.0, 5.90, 0.33), (0.68, 0.0, 5.98, 0.33)])
    limb([(-0.03, 0.0, 6.0, 0.24), (-0.03, -0.02, 6.55, 0.21)])
    blob((-0.02, -0.04, 7.02), 0.47)
    blob((-0.02, -0.02, 6.86), 0.40)
    limb([(-0.92, 0.0, 5.88, 0.30), (-1.16, 0.02, 4.75, 0.22), (-1.13, -0.12, 3.6, 0.15), (-1.12, -0.14, 3.34, 0.18)])
    limb([(0.90, 0.0, 5.94, 0.30), (1.66, 0.05, 4.95, 0.22), (0.72, -0.05, 4.45, 0.15), (0.54, -0.08, 4.38, 0.16)])

    data = bpy.data.meshes.new("player")
    shape.to_mesh(data)
    shape.free()
    o = bpy.data.objects.new("player", data)
    bpy.context.scene.collection.objects.link(o)
    o.matrix_world = place
    join = o.modifiers.new("join", "REMESH")
    join.mode, join.voxel_size, join.use_smooth_shade = "VOXEL", 0.06, True
    soft = o.modifiers.new("soft", "SMOOTH")
    soft.factor, soft.iterations = 0.6, 8

    skin = paint((0.05, 0.055, 0.09), 0.9, 0.0, glow=0.02)
    skin.node_tree.nodes["Principled BSDF"].inputs["Specular IOR Level"].default_value = 0.1
    nodes, links = skin.node_tree.nodes, skin.node_tree.links
    shader = nodes["Principled BSDF"]
    weight = nodes.new("ShaderNodeLayerWeight")
    weight.inputs["Blend"].default_value = 0.5
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position, ramp.color_ramp.elements[1].position = 0.72, 0.92
    links.new(weight.outputs["Facing"], ramp.inputs["Fac"])
    shader.inputs["Emission Color"].default_value = (0.80, 0.90, 1.0, 1)
    times = nodes.new("ShaderNodeMath")
    times.operation, times.inputs[1].default_value = "MULTIPLY", 1.1
    links.new(ramp.outputs["Color"], times.inputs[0])
    links.new(times.outputs["Value"], shader.inputs["Emission Strength"])
    lit(skin)
    data.materials.append(skin)


figure(Vector((2.45, 0.35, -3.15)), 6.1, -18)

# The crate thrown at the player: flying in from the upper left, its corner just striking the face.
HX, HZ = -0.95, 0.35
hit = on(HX, HZ, 0.1)
flight = Vector((0.86, 0.14, -0.34)).normalized()
amber = paint((1.0, 0.46, 0.03), 0.45, glow=0.32)
parts = crate((0, 0, 0), 2.5, 0, frame=amber)
tumble = Matrix.Rotation(math.radians(24), 4, "Y") @ Matrix.Rotation(math.radians(20), 4, "Z")
bpy.context.view_layer.update()
for o in parts:
    o.matrix_world = tumble @ o.matrix_world
bpy.context.view_layer.update()
corner = max((o.matrix_world @ Vector(c) for o in parts for c in o.bound_box), key=lambda p: p.dot(flight))
move = Matrix.Translation(hit - corner)
for o in parts:
    o.matrix_world = move @ o.matrix_world

# Three streaks behind it, for speed.
middle = hit - corner
upright = flight.cross(Vector((0, 1, 0))).normalized()
streak = paint((1.0, 0.72, 0.24), 0.5, glow=1.6)
for offset, reach, length in ((-1.05, 1.35, 1.8), (0.0, 1.8, 2.3), (1.05, 1.35, 1.8)):
    start = middle + upright * offset - flight * reach
    tube([start - flight * length * t for t in (0, 0.5, 1)], 0.12, streak, 0.05)

# One bright point of impact.
white = paint((1.0, 0.98, 0.90), 0.5, glow=3.0)
normal, across, up = PLACE.to_3x3() @ Vector((0, -1, 0)), PLACE.to_3x3() @ Vector((1, 0, 0)), Vector((0, 0, 1))
spot = hit + normal * 0.35
bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=0.36, location=spot)
bpy.context.object.data.materials.append(white)
for i in range(8):
    a = math.radians(i * 45 + 10)
    ray = across * math.cos(a) + up * math.sin(a)
    tube([spot, spot + ray * (1.55 if i % 2 == 0 else 0.85)], 0.2, white, 0.03)
render(OUT)
