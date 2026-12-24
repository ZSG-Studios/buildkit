"""Wide readout parts: Constant, GPS, Gyroscope, Speedometer, Radio, Numpad and Seat Controller.

One layout for all: a mark and vents above the screen, the live readout in the middle, the name plate
below it. Accent colour, mark and controls give each part its own identity.
"""
from Seamless import *

BLUE, GREEN, AMBER, CREAM = 7, 8, 11, 5


def shell(style, w, h, corner, back, face, edge):
    """The casing with one shadow groove around its side, so the wall frame and cover read as two parts."""
    points = body_outline(style, w, h, corner)
    rings, tiles = [], [FRAME]

    def add(amount, d, tile):
        rings.append((inset(points, amount), d))
        tiles.append(tile)
    for a in (0, pi / 4, pi / 2):
        add(.05 * (1 - sin(a)), back + .05 * (1 - cos(a)), FRAME)
    add(0, -.36, FRAME)
    add(.02, -.34, RUBBER)
    add(.07, -.34, RUBBER)
    add(.07, -.24, RUBBER)
    add(.02, -.24, SHELL)
    add(0, -.22, SHELL)
    for j in range(7):
        a = j / 6 * pi / 2
        add(edge * (1 - cos(a)), face - edge * (1 - sin(a)), SHELL)
    return loft(rings, tiles)


def corners(style, r):
    return ('cut', r) if style in ('commercial', 'underground') else ('round', r)


def pill(u, v, w, h, angle=0):
    return move(turn(outline(w, h, ('round', min(w, h) * .49), 6), angle), u, v)


def pocket(points, floor, face, tile, wall=RUBBER, lip=SHELL):
    """A cutter which leaves a coloured floor and a small rounded lip in the casing."""
    grow = lambda g: inset(points, -g)
    return loft([(points, floor), (points, face - .022), (grow(.007), face - .007), (grow(.022), face), (grow(.03), face + .05)],
                [tile, wall, lip, lip, lip, lip])


def disc(u, v, r, n=32):
    return [(u + r * cos(2 * pi * i / n), v + r * sin(2 * pi * i / n)) for i in range(n)]


def ring(u, v, r, width, floor, face, tile, lip, n=56):
    """A cutter for a round groove with the same lip."""
    verts, faces, k = [], [], width / 2
    section = [(-k, floor), (k, floor), (k, face - .022), (k + .007, face - .007), (k + .022, face), (k + .03, face + .05),
               (-k - .03, face + .05), (-k - .022, face), (-k - .007, face - .007), (-k, face - .022)]
    m = len(section)
    for i in range(n):
        a = 2 * pi * i / n
        verts += [(u + (r + q) * cos(a), v + (r + q) * sin(a), d) for q, d in section]
    for i in range(n):
        j = (i + 1) % n
        faces += [(i * m + q, j * m + q, j * m + (q + 1) % m, i * m + (q + 1) % m) for q in range(m)]
    return solid(verts, faces, ([tile, RUBBER] + [lip] * 7 + [RUBBER]) * n)


def arc(u, v, r, width, start, stop, n=9):
    """Outline of a curved bar with round ends."""
    at = lambda q, a: (q * cos(a), q * sin(a))

    def cap(angle, first):
        cu, cv = at(r, angle)
        return [(cu + width / 2 * cos(first + pi * j / 6), cv + width / 2 * sin(first + pi * j / 6)) for j in range(1, 6)]
    angles = [start + (stop - start) * i / n for i in range(n + 1)]
    points = [at(r + width / 2, a) for a in angles] + cap(stop, stop)
    points += [at(r - width / 2, a) for a in reversed(angles)] + cap(start, start + pi)
    return move(points, u, v)


def mark(ob, kind, u, v, face, tile):
    """A small coloured symbol cut into the casing. The deep colours are hard to see as thin lines, so
    they become a round badge with a light symbol."""
    if tile in (BLUE, GREEN):
        cut(ob, pocket(disc(u, v, dict(target=.72, dial=.68, wheel=.58)[kind], 56), face - .05, face, tile, tile))
        face, tile = face - .05, CREAM
    floor, lip = face - .045, SHELL if tile != CREAM else RUBBER
    slot = lambda points: cut(ob, pocket(points, floor, face, tile, RUBBER, lip))
    dot = lambda a, b, r: slot(disc(a, b, r, 20 if kind == 'pad' else 32))
    if kind == 'equals':
        for s in (-1, 1):
            slot(pill(u, v + s * .2, 1.0, .2))
    elif kind == 'target':
        cut(ob, ring(u, v, .34, .1, floor, face, tile, lip))
        dot(u, v, .13)
        for i in range(4):
            a = i * pi / 2
            slot(pill(u + .53 * cos(a), v + .53 * sin(a), .16, .1, a))
    elif kind == 'horizon':
        cut(ob, ring(u, v, .47, .1, floor, face, tile, lip))
        slot(pill(u, v, .58, .1, .42))
        dot(u - .09, v + .2, .055)
    elif kind == 'dial':
        for i in range(7):
            a = pi * (-.1 + 1.2 * i / 6)
            slot(pill(u + .47 * cos(a), v - .1 + .47 * sin(a), .2, .085, a))
        slot(pill(u + .07, v - .03, .32, .1, pi / 4))
    elif kind == 'waves':
        dot(u, v, .12)
        for s in (0, pi):
            for r in (.3, .52):
                slot(arc(u, v, r, .095, s - .75, s + .75))
    elif kind == 'pad':
        for i in range(3):
            for j in range(3):
                dot(u + (i - 1) * .3, v + (j - 1) * .3, .1)
    elif kind == 'wheel':
        cut(ob, ring(u, v, .43, .11, floor, face, tile, lip))
        dot(u, v, .11)
        for a in (0, pi, -pi / 2):
            slot(pill(u + .25 * cos(a), v + .25 * sin(a), .15, .1, a))


def bezel(w, h, face, top, floor, style):
    """A raised rounded frame with the dark glass inside it."""
    points = outline(w, h, corners(style, .2), 8)
    r, rim = .06, .15
    rings = [(points, face - .05), (points, top - r)]
    rings += [(inset(points, r * (1 - cos(a))), top - r * (1 - sin(a))) for a in (pi / 8, pi / 4, 3 * pi / 8, pi / 2)]
    rings += [(inset(points, rim - .02), top), (inset(points, rim), top - .015), (inset(points, rim), floor)]
    return loft(rings, [FRAME] * 7 + [STEEL, RUBBER, SCREEN])


def lamp(u, v, face, tile):
    """A small domed light in a steel collar."""
    return lathe(u, v, [(.2, face - .05, STEEL), (.2, face + .03, STEEL), (.185, face + .05, STEEL), (.145, face + .05, RUBBER),
                        (.14, face + .02, tile), (.135, face + .04, tile), (.105, face + .065, tile), (.055, face + .08, tile)], 32)


def side_marks(ob, style, u, length, face):
    """The Button's district trim, beside the screen."""
    for s in (-1, 1):
        if style in ('commercial', 'residential'):
            cut(ob, pocket(pill(s * u, 0, .1, length), face - .045, face, TRIM if style == 'residential' else ACCENT, INSERT))
        elif style == 'underground':
            for j in (-1, 0, 1):
                cut(ob, pocket(pill(s * u, j * .24, .28, .09, .6), face - .045, face, ACCENT, INSERT))


def bolts(ob, style, u, v, low, face):
    """Slotted bolts in the corners, or hexagonal ones further in where the corners are cut."""
    if style in ('enamel', 'underground'):
        for su in (-1, 1):
            for sv in (-1, 1):
                fuse(ob, bolt(su * u, sv * (v if style == 'enamel' else low), face, style, .17 if style == 'enamel' else .14))


def vents(ob, inner, outer, v, face):
    """Three slots on each side of the mark."""
    for s in (-1, 1):
        for j in (-1, 0, 1):
            cut(ob, pocket(pill(s * (inner + outer) / 2, v + j * .27, outer - inner, .12), face - .1, face, RUBBER))


def gauge(style, w, h, kind, tile, vent, knobs=False):
    """A casing w by h whose readout is w - 2.48 by 0.34 h."""
    back, face, top = -.795, .70, .787
    edge = min(.2, EDGE[style])
    body = shell(style, w, h, .55, back, face, edge)
    frame_w, frame_h = w - 2.48 + .6, h * .34 + .6
    if knobs:
        frame_h -= .06
    middle = (frame_h / 2 + h / 2 - min(.2, max(EDGE.values()))) / 2  # one label height for all districts
    side_marks(body, style, (frame_w + w) / 4 + .02, frame_h * .62, face)
    mark(body, kind, 0, middle, face, tile)
    vents(body, .95, vent, middle, face)
    nameplate(body, 0, -middle, face)
    fuse(body, bezel(frame_w, frame_h, face, top, .75, style))
    if knobs:
        for s in (-1, 1):
            fuse(body, knob(s * 2.42, -middle, face, .925, tile))
    else:
        for s in (-1, 1):
            fuse(body, lamp(s * 2.2, -middle, face, tile))
    bolts(body, style, w / 2 - .5, h / 2 - .5, frame_h / 2 - .1, face)
    return body


def knob(u, v, face, top, tile):
    """A smooth tuning knob on a steel collar, with a pointer line."""
    head = lathe(u, v, [(.52, face - .05, STEEL)] + rounded(.52, face + .05, .03, STEEL, 3)
                 + [(.445, face + .05, RUBBER), (.44, face + .03, RUBBER), (.41, face + .03, INSERT)]
                 + rounded(.40, top, .05, INSERT, 5) + [(.30, top, STEEL), (.27, top, INSERT), (.255, top - .015, INSERT)], 56)
    side = -1 if u < 0 else 1
    cut(head, recess(pill(u + side * .07, v + .1, .07, .24, -side * .6), top - .04, top + 1, tile))
    return head


def key(u, v, w, h, base, top, tile):
    points = move(outline(w, h, ('round', .1), 6), u, v)
    r = .05
    rings = [(points, base - .04)] + [(inset(points, r * (1 - cos(a))), top - r * (1 - sin(a))) for a in (0, pi / 8, pi / 4, 3 * pi / 8, pi / 2)]
    return loft(rings, [tile] * 7)


def arrow(u, v, angle, size=.26):
    """A triangle with round corners, pointing along angle."""
    r, points = .045, []
    for i in range(3):
        a = angle + i * 2 * pi / 3
        points += [(u + size * cos(a) + r * cos(a + b), v + size * sin(a) + r * sin(a + b)) for b in (-pi / 3, -pi / 6, 0, pi / 6, pi / 3)]
    return points


def console(style, kind, tile):
    """The Numpad and Seat Controller: a 6.65 by 1.9 readout between two banks of keys."""
    back, face, w, h = -.83, .76, 12, 5
    edge = min(.14, EDGE[style])
    body = shell(style, w, h, .5, back, face, edge)
    side_marks(body, style, 5.56, 1.9, face)
    middle = (1.06 + h / 2 - min(.14, max(EDGE.values()))) / 2
    mark(body, kind, 0, middle, face, tile)
    vents(body, .85, 3.0, middle, face)
    for s in (-1, 1):
        cut(body, pocket(move(outline(1.22, 2.78, corners(style, .16), 8), s * 4.55, 0), face - .08, face, INSERT))
    # The glass sits in the same thin flush frame as the name plate.
    grow = lambda g, r: outline(6.77 + 2 * g, 2.02 + 2 * g, ('round', r), 6)
    cut(body, loft([(grow(.035, .13), face - .02), (grow(.05, .145), face), (grow(1.05, 1), face + 1)], [STEEL] * 4))
    cut(body, loft([(grow(0, .1), face - .085), (grow(0, .1), face + 1)], [SCREEN, STEEL, STEEL]))
    nameplate(body, 0, -middle, face)
    for s in (-1, 1):
        if kind == 'pad':
            for i in range(4):
                fuse(body, key(s * 4.55, .96 - i * .64, .96, .48, face - .08, .83, tile if i == 0 else FRAME))
        else:
            for i in (1, -1):
                cap = key(s * 4.55, i * .64, .96, 1.12, face - .08, .83, tile if i > 0 else FRAME)
                angle = i * pi / 2 if s < 0 else (0 if i < 0 else pi)
                cut(cap, recess(arrow(s * 4.55, i * .64, angle, .2), .80, 2, RUBBER))
                fuse(body, cap)
    bolts(body, style, 5.56, 2.05, 1.0, face)
    return body


FAMILIES = {
    'constant': lambda s: gauge(s, 9, 7, 'equals', ACCENT, 3.0),
    'gps': lambda s: gauge(s, 7, 7, 'target', BLUE, 2.4),
    'gyroscope': lambda s: gauge(s, 8, 8, 'horizon', AMBER, 2.8),
    'speedometer': lambda s: gauge(s, 12, 8, 'dial', GREEN, 4.2),
    'radio': lambda s: gauge(s, 8, 6, 'waves', ACCENT, 2.8, knobs=True),
    'numpad': lambda s: console(s, 'pad', ACCENT),
    'pod': lambda s: console(s, 'wheel', BLUE),
}
