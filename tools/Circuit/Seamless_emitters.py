"""Lamp, indicator, data plug and data socket for Seamless.py.

The lamp and indicator domes keep their own 'lens' material: the components tint only that one.
The plug's pins fit the socket's holes when the two rims touch.
"""
from math import cos, pi, sin

import bmesh
import bpy
from mathutils import Vector

import Seamless
from Seamless import (ACCENT, EDGE, INSERT, RUBBER, SCREEN, SHELL, STEEL, TRIM, body_outline, bolt, casing, cut, fuse,
                      inset, lathe, loft, move, nameplate, outline, rounded, turn)

LENS = 15  # A free atlas tile, used only to find the dome again after the shared finish.
PIN_CIRCLE, PIN_RADIUS, HOLE_RADIUS = .9, .24, .26
PINS = ((0, PIN_CIRCLE), (-PIN_CIRCLE, 0), (0, -PIN_CIRCLE), (PIN_CIRCLE, 0))


def slot(w, h, n=8):
    """A slot with exact half-round ends."""
    r = h / 2
    return [(side * (w / 2 - r) + side * r * cos(a), side * r * sin(a))
            for side in (1, -1) for a in [-pi / 2 + pi * i / n for i in range(n + 1)]]


def pocket(points, depth, face, tile, wall=RUBBER):
    """A recess cutter that brings its own rounded lip, so the body needs no bevel pass afterwards."""
    lip = [(inset(points, -g), face + d) for g, d in ((0, -.03), (.004, -.016), (.013, -.006), (.028, 0), (.128, .02), (.128, 1))]
    return loft([(points, face - depth)] + lip, [tile, wall] + [SHELL] * 4 + [SHELL, SHELL])


def ornaments(body, style, u, face, span, mid=0):
    """The district's side trim: light strips, brass inlays or hazard marks."""
    for side in (-1, 1):
        if style in ('commercial', 'residential'):
            cut(body, pocket(move(turn(slot(span, .1), pi / 2), side * u, mid), .07, face,
                             TRIM if style == 'residential' else ACCENT, INSERT))
        if style == 'underground':
            for j in (-1, 0, 1):
                cut(body, pocket(move(turn(slot(.29, .1), .6), side * u, mid + j * .24),
                                 .07, face, ACCENT, INSERT))


def bolts(body, style, u, enamel_v, underground_v, face):
    if style in ('enamel', 'underground'):
        for su in (-1, 1):
            for v in enamel_v if style == 'enamel' else underground_v:
                fuse(body, bolt(su * u, v, face, style, .17 if style == 'enamel' else .14))


def light(style, size, half, face, edge, rim, lens, seat, vents, vent_w, side_u, corner, span):
    """A square housing with vents above, one smooth dome at the centre and the name plate below."""
    body = casing(body_outline(style, size, size, corner), -half, face, edge)
    for v in vents:
        cut(body, pocket(move(slot(vent_w, .15, 12), 0, v), .14, face, RUBBER))
    ornaments(body, style, side_u, face, span)
    nameplate(body, 0, round(-size / 2 + edge + .08 + .57, 4), face)
    top, base = face + seat, face + seat - .14
    height, steps = half - base, 16
    dome = [(lens * cos(j / steps * pi / 2), base + height * sin(j / steps * pi / 2), LENS) for j in range(steps)] + [(.02, half, LENS)]
    fuse(body, lathe(0, 0, [(rim, face - .05, STEEL)] + rounded(rim, top, .05, STEEL)
                     + [(lens + .09, top, STEEL), (lens + .065, top - .01, STEEL), (lens + .05, top - .04, RUBBER), (lens + .05, base, RUBBER)] + dome, 72))
    k = side_u + .04
    bolts(body, style, k, (k, -k), (size * .3, -size * .3), face)
    # Close the crown in a single point.
    bm = bmesh.new()
    bm.from_mesh(body.data)
    crown = [v for v in bm.verts if v.co.xz.length < .03 and -v.co.y > half - .001]
    bmesh.ops.pointmerge(bm, verts=crown, merge_co=Vector((0, -half, 0)))
    bm.to_mesh(body.data)
    bm.free()
    body['dome'] = (lens, height, base)
    return body


def lamp(style):
    return light(style, 8.28, 1.7973, -.55, .2, 2.62, 2.40, .42, (3.12, 3.40, 3.68), 3.2, 3.56, .7, 3.4)


def indicator(style):
    return light(style, 5.376, 1.4282, -.22, .13, 1.25, 1.10, .32, (1.72, 1.98, 2.24), 2.0, 2.14, .48, 2.2)


shared_finish = Seamless.finish


def finish(ob, path, style):
    """The shared finish, then the dome gets its own material and exact normals."""
    dome = ob.get('dome')
    report = shared_finish(ob, path, style)
    if dome is None:
        return report
    lens, height, base = dome
    mesh = ob.data
    mesh.materials.append(bpy.data.materials.new('lens'))
    layer = mesh.uv_layers[0].data
    normals = [Vector(n.vector) for n in mesh.corner_normals]
    for f in mesh.polygons:
        if min(min(layer[i].uv) for i in f.loop_indices) < .75:
            continue
        f.material_index = 1
        for i in f.loop_indices:
            x, y, z = mesh.vertices[mesh.loops[i].vertex_index].co
            normals[i] = Vector((x / lens ** 2, (y + base) / height ** 2, z / lens ** 2)).normalized()
    mesh.normals_split_custom_set(normals)
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, axis_forward='-Y', axis_up='Z',
                             bake_anim=False, use_custom_props=False, mesh_smooth_type='OFF')
    report['lens_tris'] = sum(f.material_index for f in mesh.polygons)
    return report


Seamless.finish = finish


def connector_body(style, half, face):
    """The Button's layout: a coloured panel for the connector, then the name plate."""
    body = casing(body_outline(style, 6, 6, .5), -half, face, min(.15, EDGE[style]))
    kind = 'cut' if style in ('commercial', 'underground') else 'round'
    cut(body, pocket(move(outline(3.34, 3.82, (kind, .3), 8), 0, .39), .07, face, ACCENT, ACCENT))
    ornaments(body, style, 2.24, face, 2.5, .38)
    nameplate(body, 0, -2.2, face)
    bolts(body, style, 2.38 if style == 'enamel' else 2.24, (2.38, -2.38), (1.85, -1.09), face)
    return body


def mouth(rim, floor):
    """The coloured rim and the dark well behind it, which also holds the live reading."""
    return rounded(1.44, rim, .06, TRIM, 4) + [(1.36, rim, TRIM), (1.33, rim - .012, TRIM), (1.31, rim - .04, RUBBER), (1.31, floor, SCREEN)]


def plug(style):
    half, face, rim, floor = 2.325, -.75, 1.58, 1.25
    body = connector_body(style, half, face)
    # Turned grip grooves with rounded lands between them.
    grip = [(1.33, face + .28, RUBBER)]
    for k in range(3):
        low = face + .38 + k * .49
        high = low + .39
        grip += [(1.33, low, STEEL), (1.38, low, STEEL), (1.41, low + .03, STEEL),
                 (1.41, high - .03, STEEL), (1.38, high, STEEL), (1.33, high, RUBBER)]
    fuse(body, lathe(0, 0, [(1.45, face - .12, STEEL)] + rounded(1.45, face + .28, .06, STEEL, 4) + grip
                     + [(1.33, 1.12, TRIM), (1.41, 1.12, TRIM), (1.44, 1.15, TRIM)] + mouth(rim, floor), 72))
    for u, v in PINS:
        fuse(body, lathe(u, v, [(PIN_RADIUS, floor - .1, TRIM)] + rounded(PIN_RADIUS, half, .09, TRIM, 4), 28))
    return body


def socket(style):
    half, face, floor = 1.355, -.08, 1.03
    body = connector_body(style, half, face)
    fuse(body, lathe(0, 0, [(1.45, face - .12, STEEL)] + rounded(1.45, .72, .06, STEEL, 4)
                     + [(1.34, .72, RUBBER), (1.34, .84, TRIM), (1.41, .84, TRIM), (1.44, .87, TRIM)] + mouth(half, floor), 72))
    for u, v in PINS:
        fuse(body, lathe(u, v, [(.34, floor - .1, TRIM)] + rounded(.34, floor + .13, .03, TRIM, 3), 32))
    # Real holes, deep enough for the plug's pins when the rims touch.
    for u, v in PINS:
        cut(body, lathe(u, v, [(HOLE_RADIUS, .55, RUBBER), (HOLE_RADIUS, floor + .11, TRIM), (HOLE_RADIUS + .03, floor + .14, TRIM), (HOLE_RADIUS + .03, 2, TRIM)], 32))
    return body


FAMILIES = {'lamp': lamp, 'indicator': indicator, 'plug': plug, 'socket': socket}
