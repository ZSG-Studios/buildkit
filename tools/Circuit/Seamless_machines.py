"""Servo, Servo rotor, Magnet, Weight and Weld Latch for Seamless.py, in all four district styles."""
from math import cos, pi, sin

import bmesh
import bpy

from Seamless import (ACCENT, EDGE, INSERT, RUBBER, SCREEN, SHELL, STEEL, TRIM, apply, body_outline, bolt, cut, fuse, inset,
                      lathe, loft, move, nameplate, outline, recess, rounded, soften, solid, turn)

INK, AMBER, RED = 5, 11, 3


def housing(style, w, h, corner, back, face):
    """The Button's casing with one fine shadow line round its side, which sets off the wall base."""
    points, front, foot, steps = body_outline(style, w, h, corner), min(.2, EDGE[style]), .05, 6
    line, low, deep = RUBBER if style == 'enamel' else TRIM if style == 'residential' else ACCENT, back + .42, .05
    rings = [(inset(points, foot * (1 - sin(a))), back + foot * (1 - cos(a))) for a in (0, pi / 4, pi / 2)]
    rings += [(points, low), (inset(points, deep), low), (inset(points, deep), low + .1), (points, low + .1)]
    rings += [(inset(points, front * (1 - cos(j / steps * pi / 2))), face - front * (1 - sin(j / steps * pi / 2)))
              for j in range(steps + 1)]
    return loft(rings, [SHELL] * 5 + [line] + [SHELL] * (len(rings) - 5))


def flat(style, w, h, r):
    return outline(w, h, ('cut', r) if style in ('commercial', 'underground') else ('round', r), 8)


def marks(ob, style, u, v, length, face):
    """The Button's side trim: a brass or cyan line, or three hazard dashes."""
    for side in (-1, 1):
        if style in ('commercial', 'residential'):
            cut(ob, recess(move(outline(.1, length, ('round', .049), 6), side * u, v), face - .035, face + 1,
                           TRIM if style == 'residential' else ACCENT, INSERT))
        elif style == 'underground':
            for j in (-1, 0, 1):
                cut(ob, recess(move(turn(outline(.36, .11, ('round', .054), 4), .6), side * u, v + j * .3),
                               face - .035, face + 1, ACCENT, INSERT))


def ease(ob):
    """soften() with one bevel step in the casing colour, for the part with the most detail."""
    apply(ob, 'BEVEL', width=.03, segments=1, limit_method='ANGLE', angle_limit=pi * 50 / 180, use_clamp_overlap=True,
          miter_outer='MITER_ARC', harden_normals=False, material=SHELL)


def corners(ob, style, enamel, underground, face, r=.2):
    if style in ('enamel', 'underground'):
        u, v = enamel if style == 'enamel' else underground
        for su in (-1, 1):
            for sv in (-1, 1):
                fuse(ob, bolt(su * u, sv * v, face, style, r))


def skin(rings, tiles):
    """A closed solid through rings of (u, v, d) points."""
    n = len(rings[0])
    faces, slots = [tuple(reversed(range(n)))], [tiles[0]]
    for r in range(len(rings) - 1):
        for i in range(n):
            j = (i + 1) % n
            faces.append((r * n + i, r * n + j, (r + 1) * n + j, (r + 1) * n + i))
            slots.append(tiles[r])
    faces.append(tuple(range((len(rings) - 1) * n, len(rings) * n)))
    slots.append(tiles[-1])
    return solid([p for ring in rings for p in ring], faces, slots)


def rod(v, d, profile, n=32):
    """A turned bar across the part. Profile is (radius, u, tile)."""
    return skin([[(u, v + r * cos(2 * pi * i / n), d + r * sin(2 * pi * i / n)) for i in range(n)] for r, u, _ in profile],
                [t for _, _, t in profile])


def letter(text, u, v, size, floor, tile=RUBBER):
    """A cutter for one engraved letter, centred on its own outline."""
    curve = bpy.data.curves.new('letter', 'FONT')
    curve.body, curve.size, curve.extrude, curve.resolution_u, curve.offset = text, size, .5, 9, .02
    word = bpy.data.objects.new('letter', curve)
    bpy.context.scene.collection.objects.link(word)
    bpy.context.view_layer.update()
    mesh = bpy.data.meshes.new_from_object(word.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(word)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.0005)
    bm.verts.index_update()
    middle = [(min(p.co[a] for p in bm.verts) + max(p.co[a] for p in bm.verts)) / 2 for a in (0, 1)]
    ob = solid([(p.co.x - middle[0] + u, p.co.y - middle[1] + v, p.co.z + .5 + floor) for p in bm.verts],
               [[p.index for p in f.verts] for f in bm.faces], [tile] * len(bm.faces))
    bm.free()
    return ob


def servo(style):
    """A graduated dial round the seat that the separate rotor turns in, with the name plate below."""
    face, v = .27, .65
    body = housing(style, 9, 11, .8, -1.88, face)
    marks(body, style, 3.86, v, 4.6, face)
    soften(body)
    nameplate(body, 0, -4.05, face)
    dial = lathe(0, v, [(3.3, face - .06, STEEL)] + rounded(3.3, .86, .09, STEEL)
                 + [(3.1, .86, STEEL), (3.06, .80, INSERT), (2.52, .80, STEEL), (2.52, 1.0, STEEL), (2.48, 1.04, STEEL),
                    (2.33, 1.04, STEEL), (2.29, 1.0, RUBBER), (2.29, .76, RUBBER)], 72)
    for k in range(-9, 10):
        major = k % 3 == 0
        tick = move(outline(.1 if major else .07, .38 if major else .22, ('round', .049 if major else .034), 4), 0, 2.79)
        cut(dial, recess(move(turn(tick, k * pi / 12), 0, v), .77, 1.5, ACCENT if k == 0 else INK, ACCENT if k == 0 else INK))
    fuse(body, dial)
    corners(body, style, (3.9, 4.9), (3.86, 3.9), face)
    return body


def servo_rotor(style):
    """The turning output disc: copper ring with a pointer, dark hub and a hexagonal drive."""
    rotor = lathe(0, 0, [(2.08, .99, STEEL), (2.13, 1.04, STEEL)] + rounded(2.13, 1.47, .09, STEEL)
                  + [(1.93, 1.47, STEEL), (1.90, 1.43, TRIM), (1.40, 1.43, STEEL), (1.37, 1.47, STEEL), (1.30, 1.47, INSERT)]
                  + rounded(1.30, 1.61, .06, INSERT), 72)
    cut(rotor, recess(move(outline(.15, .40, ('round', .074), 6), 0, 1.65), 1.39, 2, INK, INK))
    nut = lathe(0, 0, [(.81, 1.5, STEEL), (.81, 1.83, STEEL), (.76, 1.88, STEEL)], 6, pi / 6)
    cut(nut, lathe(0, 0, [(.34, 1.68, RUBBER), (.34, 2.2, RUBBER)], 6, pi / 6))
    fuse(rotor, nut)
    return rotor


def pole(u, v, name, style):
    """One pole: a wound coil round the core, a dark insulator and a steel pole face."""
    copper = AMBER if style == 'commercial' else TRIM
    shape, top = move(outline(3.35, 7.0, ('round', .9), 10), u, v), 1.94 - (.03 if style == 'underground' else .01)
    rings, tiles = [(inset(shape, .07), -.22)], [RUBBER, RUBBER]
    turns, pitch, wire, start = 4, .34, .23, -.1
    for t in range(turns):
        for grow, along in ((.07, 0), (.015, .03), (0, .115), (.015, .20)):
            rings.append((inset(shape, grow), start + pitch * t + along))
            tiles.append(copper)
        rings.append((inset(shape, .07), start + pitch * t + wire))
        tiles.append(RUBBER)
    end = start + pitch * turns
    rings += [(inset(shape, .22), end), (inset(shape, .22), end + .1), (inset(shape, .30), end + .1)]
    tiles += [RUBBER, STEEL, STEEL]
    for j in range(5):
        a = j / 4 * pi / 2
        rings.append((inset(shape, .30 + .1 * (1 - cos(a))), top - .1 * (1 - sin(a))))
        tiles.append(STEEL)
    ob = loft(rings, tiles)
    for side in (-1, 1):
        cut(ob, recess(move(outline(1.8, .13, ('round', .064), 5), u, v + side * 1.4), top - .04, top + 1, *[RUBBER if style == 'residential' else ACCENT] * 2))
    cut(ob, letter(name, u, v, 2.0, top - .06))
    for side in (-1, 1):
        cut(ob, lathe(u, v + side * 2.35, [(.42, top - .1, RUBBER), (.42, top + 1, RUBBER)], 40))
        fuse(ob, bolt(u, v + side * 2.35, top - .04, style, .30))
    return ob


def magnet(style):
    """Two wound poles, N and S, standing in one dark well above the name plate."""
    face, v = -.06, .95
    body = housing(style, 10, 12, .9, -1.945, face)
    cut(body, recess(move(flat(style, 7.95, 7.8, .5), 0, v), face - .07, face + 1, INSERT, INSERT))
    marks(body, style, 4.4, v, 4.6, face)
    ease(body)
    nameplate(body, 0, -4.2, face)
    fuse(body, pole(-1.95, v, 'N', style), pole(1.95, v, 'S', style))
    corners(body, style, (4.4, 5.4), (4.4, 4.0), face)
    return body


def weight(style):
    """A solid ballast block: lifting handle, live readout and name plate between two slotted side plates."""
    face = 2.40
    body = housing(style, 10, 7, .8, -2.55, face)
    cut(body, recess(move(outline(3.34, 1.14, ('round', .5), 12), 0, 2.05), face - .75, face + 1, RUBBER, INSERT))
    cut(body, recess(flat(style, 4.7, 1.9, .16), face - .09, face + 1, SCREEN, STEEL))
    marks(body, style, 4.42, 0, 2.6, face)
    soften(body)
    nameplate(body, 0, -2.05, face)
    for side in (-1, 1):
        shape = move(flat(style, 1.0, 5.7, .2), side * 3.3, 0)
        bar = loft([(shape, face - .1), (shape, face + .1)]
                   + [(inset(shape, .1 * (1 - cos(a))), 2.602 - .1 * (1 - sin(a))) for a in (0, pi / 8, pi / 4, pi * 3 / 8, pi / 2)],
                   [STEEL] * 8)
        for j in range(-4, 5):
            cut(bar, recess(move(outline(.56, .2, ('round', .098), 6), side * 3.3, j * .52), 2.51, 3, RUBBER, RUBBER))
        fuse(body, bar)
    fuse(body, rod(2.05, face - .27, [(.23, -1.8, STEEL), (.23, 1.8, STEEL)]))
    corners(body, style, (4.42, 2.92), (4.42, 1.9), face, .17)
    if style == 'residential':
        body['strips'] = 16
    return body


def latch(style):
    """A barrel bolt sliding through two keepers, between the name plate and the live readout."""
    face, v, axis = .87, .33, 1.17
    panel, iron = (INSERT, TRIM) if style == 'residential' else (ACCENT, INSERT)
    body = housing(style, 7, 7, .7, -1.69, face)
    cut(body, recess(move(flat(style, 5.9, 2.5, .3), 0, v), face - .17, face + 1, panel, panel))
    cut(body, recess(move(flat(style, 4.24, 1.14, .14), 0, -1.89), face - .09, face + 1, SCREEN, STEEL))
    marks(body, style, 2.62, -1.66 if style == 'underground' else -1.89, 1.0, face)
    soften(body)
    nameplate(body, 0, 2.5, face)
    floor = face - .17
    assembly = rod(v, axis, [(.24, -2.75, STEEL), (.32, -2.72, STEEL), (.36, -2.64, STEEL), (.36, 2.45, STEEL), (.33, 2.62, STEEL),
                             (.25, 2.73, STEEL), (.14, 2.75, STEEL)], 40)
    # The lever hangs from the middle of the bolt and ends in a ball.
    ball = [(.27 * sin(a), v - .72 - .27 * cos(a)) for a in [pi * j / 12 for j in range(1, 11)]]
    lever = [(r, w, RED) for r, w in ball] + [(.13, v - .45, STEEL), (.13, v - .1, STEEL)]
    n = 28
    fuse(assembly, skin([[(r * cos(2 * pi * i / n), w, axis + r * sin(2 * pi * i / n)) for i in range(n)] for r, w, _ in lever],
                        [t for _, _, t in lever]))
    for side in (-1, 1):
        # Keeper: a rounded saddle over the bolt, on a foot held by two screws.
        def saddle(shrink):
            r = .52 - shrink
            return [(v + r * cos(pi * i / 24), axis + r * sin(pi * i / 24)) for i in range(25)] + [(v - r, floor - .06), (v + r, floor - .06)]
        rings = [(-.45, .06), (-.432, .018), (-.39, 0), (.39, 0), (.432, .018), (.45, .06)]
        fuse(assembly, skin([[(side * 1.75 + u, a, d) for a, d in saddle(s)] for u, s in rings], [iron] * 6))
        foot = move(outline(1.1, 2.1, ('round', .2), 8), side * 1.75, v)
        plate = loft([(foot, floor - .05), (foot, floor + .1), (inset(foot, .02), floor + .14), (inset(foot, .06), floor + .16)], [iron] * 5)
        fuse(assembly, plate)
        for sv in (-1, 1):
            fuse(assembly, bolt(side * 1.75, v + sv * .78, floor + .16, style, .14))
    fuse(body, assembly)
    corners(body, style, (2.9, 2.9), (2.62, 2.5), face, .17)
    return body


FAMILIES = {'servo': servo, 'servo_rotor': servo_rotor, 'magnet': magnet, 'weight': weight, 'latch': latch}
