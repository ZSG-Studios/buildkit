"""Door fittings: one casing per lock, one lever, and both fused together for the complete models.

The spindle turns about u = 0, v = 0. `_base` is the casing without the lever, door_grip is the lever
alone, and the full models are exactly those two joined, so every version lines up.
"""
import sys
from math import cos, pi, radians, sin

import bpy

from Seamless import (ACCENT, EDGE, FRAME, INSERT, RUBBER, SCREEN, SHELL, STEEL, TRIM, bolt, body_outline, cut, fuse,
                      inset, lathe, loft, move, nameplate, outline, recess, rounded, soften, solid, turn)

INK, GREEN = 5, 8
LEVER_BACK, LEVER_FRONT, LEVER_REACH, SPINDLE = 2.421, 3.4, 4.8, 3.05
ANGULAR = ('commercial', 'underground')


def slab(points, back, front, across, deep, tile=SHELL, steps=6):
    """A casing whose front edge is an ellipse: a narrow part keeps room for the label and still looks soft."""
    rings = [(inset(points, .04 * (1 - sin(a))), back + .04 * (1 - cos(a))) for a in (0, pi / 4, pi / 2)]
    rings += [(inset(points, across * (1 - cos(j / steps * pi / 2))), front - deep * (1 - sin(j / steps * pi / 2)))
              for j in range(steps + 1)]
    return loft(rings, [tile] * (len(rings) + 1))


def plain(style, w, h, r):
    return outline(w, h, ('cut', r) if style in ANGULAR else ('round', r), 8)


def body(style, width, low, top, face, corner, across, deep):
    """The casing on a door, with a narrower block behind it that bridges an inset leaf panel."""
    middle, height = (low + top) / 2, top - low
    ob = slab(move(body_outline(style, width, height, corner), 0, middle), 0, face, across, deep)
    fuse(ob, slab(move(plain(style, width - .7, height - .7, .45), 0, middle), -.6, .1, .04, .04, RUBBER, 2))
    return ob


def rose(style, u, face, radius, end):
    """The round rose and the spindle that carries the lever, as one turned part."""
    neck, foot = .56, min(.84, radius - .2)
    profile = [(radius, face - .05, STEEL), (radius, face + .08, STEEL)] + rounded(radius, face + .16, .07, STEEL, 3)
    profile += [(foot + .09, face + .16, TRIM), (foot + .07, face + .19, TRIM), (foot, face + .19, STEEL)]
    curve = foot - neck
    profile += [(neck + curve * (1 - sin(a)), face + .19 + curve * (1 - cos(a)), STEEL) for a in (.4, .8, 1.2, pi / 2)]
    profile += [(neck, end - .06, STEEL), (neck - .02, end - .02, STEEL), (neck - .06, end, STEEL)]
    return lathe(u, 0, profile, 56)


def lever(style, back=LEVER_BACK, front=LEVER_FRONT, reach=LEVER_REACH):
    """The lever, pointing to -u from the spindle: a round hub, a neck, a collar and a gripped sleeve."""
    deep = front - back
    edge = dict(enamel=.13, residential=.2, commercial=.06, underground=.08)[style]
    hub = lathe(0, 0, [(.688 - edge * (1 - sin(a)), back + edge * (1 - cos(a)), STEEL) for a in (0, .52, 1.05, pi / 2)]
                + rounded(.688, front, edge, STEEL, 4)
                + [(.44, front, RUBBER), (.425, front - .03, RUBBER), (.37, front - .03, RUBBER), (.355, front - .005, TRIM)], 56)
    for v in hub.data.vertices:
        v.co.x *= .73 / .688
    size = dict(enamel=.22, residential=.31, commercial=.1, underground=.17)[style] * min(1, deep / .979)
    count = 2 if style == 'underground' else 8

    def section(half, low, high, shrink=0):
        points = outline(2 * half, high - low, ('cut' if style == 'underground' else 'round', size), count)
        return inset([(a, b + (low + high) / 2) for a, b in points], shrink) if shrink else [(a, b + (low + high) / 2) for a, b in points]

    neck = (.45, back + .13, front - .10)
    ring = (.545, back + .05, front - .04)
    sleeve = (.50, back + .09, front - .07)
    stop = (.54, back + .09, front - .07)
    rings, tiles = [], []

    def add(s, shape, tile, shrink=0):
        rings.append([(-s, a, b) for a, b in section(*shape, shrink)])
        tiles.append(tile)
    add(.12, neck, STEEL)
    add(1.24, neck, TRIM)
    add(1.24, ring, TRIM, .02)
    add(1.26, ring, TRIM)
    add(1.40, ring, TRIM)
    add(1.42, ring, TRIM, .02)
    add(1.42, sleeve, INSERT)
    end = size * .8
    add(reach - 1.2, stop, INSERT)
    for j in range(7):
        a = j / 6 * pi / 2
        add(reach - end * (1 - sin(a)), stop, INSERT, end * (1 - cos(a)))
    n = len(rings[0])
    faces, slots = [tuple(range(n))], [STEEL]
    for i in range(len(rings) - 1):
        for j in range(n):
            k = (j + 1) % n
            faces.append((i * n + j, i * n + k, (i + 1) * n + k, (i + 1) * n + j))
            slots.append(tiles[i])
    faces.append(tuple(range((len(rings) - 1) * n, len(rings) * n)))
    slots.append(INSERT)
    arm = solid([p for r in rings for p in r], faces, slots)
    top, middle = front - .07, -(1.42 + reach - end) / 2
    if style == 'commercial':
        cut(arm, recess(move(outline(2.3, .11, ('round', .05), 6), middle, 0), top - .03, top + 1, ACCENT, ACCENT))
    elif style == 'underground':
        for j in range(5):
            cut(arm, recess(move(turn(outline(.62, .12, ('round', .055), 5), .95), middle + (j - 2) * .3, 0), top - .03, top + 1, ACCENT, ACCENT))
    else:
        for j in range(6):
            cut(arm, recess(move(outline(.1, .56, ('round', .048), 3), middle + (j - 2.5) * .28, 0), top - .035, top + 1, RUBBER))
    fuse(hub, arm)
    return hub


def half_turn(ob):
    """The live lever is turned 180 degrees for doors that open the other way, so do the same here."""
    for v in ob.data.vertices:
        v.co.x, v.co.z = -v.co.x, -v.co.z
    return ob


def corners(style, ob, places, face, r=.14):
    if style in ('enamel', 'underground'):
        for u, v in places:
            fuse(ob, bolt(u, v, face, style, r))


def vents(ob, style, u, v, face, count, gap=.3):
    """The row above a lock: vents, or hazard marks underground."""
    for j in range(count):
        at = u + (j - (count - 1) / 2) * gap
        if style == 'underground':
            cut(ob, recess(move(turn(outline(.44, .12, ('round', .055), 3), .95), at, v), face - .05, face + 1, ACCENT, INSERT))
        else:
            cut(ob, recess(move(outline(.11, .4, ('round', .052), 3), at, v), face - .06, face + 1, RUBBER))


def side_lines(ob, style, u, v, length, face):
    if style in ('commercial', 'residential'):
        for side in (-1, 1):
            cut(ob, recess(move(outline(.09, length, ('round', .043), 5), side * u, v), face - .05, face + 1,
                           TRIM if style == 'residential' else ACCENT, INSERT))


def key_base(style):
    face = .54
    ob = body(style, 3.6, -1.8, 6.3, face, .4, .05, dict(enamel=.13, residential=.2, commercial=.05, underground=.05)[style])
    cut(ob, recess(move(plain(style, 3.3, 2.56, .3), 0, 3.9), face - .07, face + 1, ACCENT, ACCENT))
    vents(ob, style, 0, 5.75, face, 5)
    side_lines(ob, style, 1.45, 0, 1.7, face)
    soften(ob, .02)
    nameplate(ob, 0, 1.92, face)
    floor = face - .07
    # Cylinder: a steel collar, a dark reveal and the brass plug with its keyhole.
    plug = lathe(0, 3.9, [(1.14, floor - .05, STEEL), (1.14, .74, STEEL)] + rounded(1.14, .86, .1, STEEL, 4)
                 + [(.96, .86, STEEL), (.93, .84, RUBBER), (.93, .76, RUBBER), (.88, .76, TRIM), (.88, 1.17, TRIM)]
                 + rounded(.88, 1.25, .08, TRIM, 3)[1:] + [(.66, 1.25, TRIM), (.645, 1.225, RUBBER), (.60, 1.225, RUBBER), (.585, 1.25, TRIM)], 56)
    hole = [(.20 * cos(a), .17 + .20 * sin(a)) for a in [radians(-62 + j * 304 / 24) for j in range(25)]]
    hole += [(-.085, -.40), (-.06, -.425), (.06, -.425), (.085, -.40)]
    cut(plug, recess(move(hole, 0, 3.9), 1.13, 2, RUBBER))
    fuse(ob, plug, rose(style, 0, face, 1.12, SPINDLE))
    corners(style, ob, [(su * 1.36, v) for su in (-1, 1) for v in (5.8, -1.36)], face)
    return ob


def smart_base(style):
    face = 1.36
    ob = body(style, 4.6, -1.8, 8, face, .46, min(.2, EDGE[style]), min(.2, EDGE[style]))
    cut(ob, recess(move(plain(style, 3.34, 4.5, .3), 0, 4.84), face - .07, face + 1, ACCENT, ACCENT))
    vents(ob, style, 0, 7.5, face, 5)
    side_lines(ob, style, 1.95, 4.84, 3, face)
    cut(ob, recess(move(outline(2.36, .4, ('round', .19), 8), 0, 3.13), face - .12, face + 1, RUBBER))
    cut(ob, recess(move(outline(2.14, .18, ('round', .085), 6), 0, 3.13), face - .16, face + 1, GREEN))
    soften(ob, .02)
    nameplate(ob, 0, 1.83, face)
    floor, u, v = face - .07, 0, 5.08
    disc = lathe(u, v, [(1.42, floor - .05, STEEL), (1.42, 1.52, STEEL)] + rounded(1.42, 1.64, .09, STEEL)
                 + [(1.26, 1.64, STEEL), (1.24, 1.63, SCREEN), (1.22, 1.58, SCREEN)], 72)
    # Contactless mark: a dot and three waves set just into the glass.
    cut(disc, recess(move([(.12 * cos(2 * pi * j / 24), .12 * sin(2 * pi * j / 24)) for j in range(24)], u - .6, v), 1.555, 2, INK, INK))
    for r in (.42, .78, 1.14):
        outer = [((r + .055) * cos(a), (r + .055) * sin(a)) for a in [radians(-42 + 84 * j / 16) for j in range(17)]]
        inner = [((r - .055) * cos(a), (r - .055) * sin(a)) for a in [radians(42 - 84 * j / 16) for j in range(17)]]
        cut(disc, recess(move(outer + inner, u - .6, v), 1.555, 2, INK, INK))
    fuse(ob, disc, rose(style, 0, face, 1.1, SPINDLE))
    corners(style, ob, [(su * 1.86, w) for su in (-1, 1) for w in (7.5, -1.36)], face, .16)
    return ob


def keypad_base(style):
    """Keys and display follow CircuitKeypadLayout, scaled by .68 about (0, 5.15) and .82 forward."""
    face, scale, middle = 1.4, .68, 5.15
    ob = body(style, 4.76, -1.8, 8.55, face, .42, min(.16, EDGE[style]), min(.2, EDGE[style]))
    vents(ob, style, 0, -1.33, face, 5)
    side_lines(ob, style, 1.95, 0, 1.8, face)
    soften(ob, .02)
    nameplate(ob, 0, 1.59, face)
    pad = slab(move(outline(4.22, 5.78, ('round', .14), 6), 0, 5.17), 1.2, 1.52, .05, .05, RUBBER, 4)
    wells = [((c - 1) * 2.02, 2.168 - r * 1.404, 1.88) for r in range(4) for c in range(3)] + [(s * 1.515, -3.448, 2.89) for s in (-1, 1)]
    fuse(ob, pad)
    for u, v, w in wells:
        cut(ob, recess(move(outline(w * scale, 1.264 * scale, ('round', .09), 4), u * scale, v * scale + middle), 1.23, 2, RUBBER))
    # The display text is drawn at 1.662, so its glass sits at 1.63 inside a low steel bezel.
    bezel = slab(move(outline(4.04, .68, ('round', .12), 6), 0, 7.652), 1.4, 1.70, .05, .05, STEEL, 4)
    cut(bezel, recess(move(outline(3.86, .5, ('round', .07), 6), 0, 7.652), 1.63, 2, SCREEN, SCREEN))
    fuse(ob, bezel, rose(style, 0, face, .90, SPINDLE))
    corners(style, ob, [(su * 1.98, w) for su in (-1, 1) for w in (-1.4,)], face, .13)
    return ob


def full(base, reverse=False):
    def build(style):
        ob, grip = base(style), lever(style)
        fuse(ob, half_turn(grip) if reverse else grip)
        return ob
    return build


def handle_base(style):
    """The plain handle: the key lock's casing without its cylinder, cut down to the name plate above the lever."""
    face = .54
    ob = body(style, 3.6, -1.8, 3.0, face, .4, .05, dict(enamel=.13, residential=.2, commercial=.05, underground=.05)[style])
    vents(ob, style, 0, 2.55, face, 5)
    side_lines(ob, style, 1.45, 0, 1.7, face)
    soften(ob, .02)
    nameplate(ob, 0, 1.6, face)
    fuse(ob, rose(style, 0, face, 1.02, SPINDLE))
    corners(style, ob, [(su * 1.36, v) for su in (-1, 1) for v in (2.5, -1.36)], face)
    return ob


FAMILIES = {'door_grip': lever}
for kind, base in (('handle', handle_base), ('key', key_base), ('smart', smart_base), ('keypad', keypad_base)):
    FAMILIES[f'door_{kind}_base'] = base
    FAMILIES[f'door_{kind}'] = full(base)
    FAMILIES[f'door_{kind}_reverse'] = full(base, True)
