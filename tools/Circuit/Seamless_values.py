"""Zone, Player Info, Object Info and Prop Control (item 103). See Seamless.py.

One casing each: a flat face with the part's own emblem above the standard name plate.
"""
from math import cos, pi, sin

from Seamless import (ACCENT, EDGE, INSERT, RED, RUBBER, SCREEN, SHELL, STEEL, TRIM, body_outline, bolt, cut, fuse,
                      inset, lathe, loft, move, nameplate, outline, recess, rounded, soften, turn)

GREEN, GLOW = 8, 10
BACK, FACE = -1.0, .8


def corners(style, r):
    return ('cut', r) if style in ('commercial', 'underground') else ('round', r)


def block(points, low, high, edge, tile):
    """A raised fitting with a softened top."""
    return loft([(points, low), (points, high - edge), (inset(points, edge * .3), high - edge * .3), (inset(points, edge), high)],
                [tile] * 5)


def housing(style, w, h, corner):
    """A casing with a gasket line round its side."""
    shape, e = body_outline(style, w, h, corner), min(.2, EDGE[style])
    rings = [(inset(shape, .05), BACK), (inset(shape, .015), BACK + .015), (shape, BACK + .05),
             (shape, -.45), (inset(shape, .03), -.42), (inset(shape, .07), -.42), (inset(shape, .07), -.28),
             (inset(shape, .03), -.28), (shape, -.25)]
    tiles = [SHELL] * 4 + [SHELL, RUBBER, RUBBER, RUBBER, SHELL]
    rings += [(inset(shape, e * (1 - cos(j / 6 * pi / 2))), FACE - e * (1 - sin(j / 6 * pi / 2))) for j in range(7)]
    return loft(rings, tiles + [SHELL] * 8)


def trims(body, style, u, v, h):
    """District accents either side: inlaid strips, or hazard marks underground."""
    for side in (-1, 1):
        if style in ('commercial', 'residential'):
            cut(body, recess(move(outline(.1, h, ('round', .049), 6), side * u, v), FACE - .035, FACE + 1,
                             TRIM if style == 'residential' else ACCENT, INSERT))
        elif style == 'underground':
            for j in (-1, 0, 1):
                cut(body, recess(move(turn(outline(.28, .09, ('round', .044), 4), .6), side * u, v + j * .24),
                                 FACE - .035, FACE + 1, ACCENT, INSERT))


def corner_bolts(body, style, u, low, high, face=FACE):
    if style in ('enamel', 'underground'):
        for su in (-1, 1):
            for v in (low, high):
                fuse(body, bolt(su * u, v, face, style, .17 if style == 'enamel' else .14))


def window(body, style, w, h, v, tile=SCREEN):
    cut(body, recess(move(outline(w, h, corners(style, .3), 8), 0, v), FACE - .12, FACE + 1, tile, RUBBER))
    return FACE - .12


def zone(style):
    """A field emitter: a low dome inside two rings, and a post in each corner that marks out the area."""
    body = housing(style, 8, 8.6, .7)
    soften(body)
    trims(body, style, 3.5, .75, 2.2)
    nameplate(body, 0, -3.1, FACE)
    mid = .75
    # Two sunk rings, the inner one lit.
    for r, tile in ((2.75, ACCENT), (1.95, GLOW)):
        ring = lathe(0, mid, [(r, FACE - .09, tile), (r, FACE + 1, RUBBER)], 72)
        cut(ring, lathe(0, mid, [(r - .28, FACE - 1, RUBBER), (r - .28, FACE + 2, RUBBER)], 72))
        cut(body, ring)
    fuse(body, lathe(0, mid, [(1.25, FACE - .05, STEEL)] + rounded(1.25, FACE + .12, .05, STEEL)
                     + [(1.1, FACE + .12, RUBBER), (1.02, FACE + .12, GLOW)]
                     + [(1.02 * cos(a), FACE + .12 + .5 * sin(a), GLOW) for a in (.25, .5, .75, 1.0, 1.25, 1.45)], 64))
    for su in (-1, 1):
        for sv in (-1, 1):
            fuse(body, lathe(su * 2.75, mid + sv * 2.75, [(.42, FACE - .05, STEEL)] + rounded(.42, FACE + .14, .05, STEEL)
                             + [(.24, FACE + .14, RUBBER), (.2, FACE + .14, RED)]
                             + [(.2 * cos(a), FACE + .14 + .2 * sin(a), RED) for a in (.35, .7, 1.05, 1.4)], 40))
    return body


def info(style, bolts=FACE):
    """The casing both readers share: an emblem window with a status lamp each side, over the name plate."""
    body = housing(style, 7, 7.8, .6)
    floor = window(body, style, 4.4, 4.2, .8)
    soften(body)
    trims(body, style, 2.85, .8, 2.2)
    nameplate(body, 0, -2.75, FACE)
    for k, side in enumerate((-1, 1)):
        fuse(body, lathe(side * 1.7, 2.4, [(.17, floor - .05, STEEL), (.17, floor + .05, STEEL), (.11, floor + .05, RUBBER),
                                          (.09, floor + .05, GREEN if k else GLOW), (.06, floor + .09, GREEN if k else GLOW)], 32))
    corner_bolts(body, style, 3.0 if style == 'enamel' else 2.95, -2.0 if style == 'underground' else -3.4, 3.4 if style == 'enamel' else 3.2, bolts)
    return body, floor


def player_info(style):
    """A person: head and shoulders."""
    body, floor = info(style)
    head = lambda r: move([(r * cos(2 * pi * i / 48), r * sin(2 * pi * i / 48)) for i in range(48)], 0, 1.65)
    fuse(body, block(head(.72), floor - .05, floor + .2, .07, ACCENT))
    bust = [(1.45, -.85), (1.45, -.2)] + [(1.45 * cos(a), -.2 + .95 * sin(a)) for a in [pi * i / 16 for i in range(1, 16)]] \
        + [(-1.45, -.2), (-1.45, -.85)]
    fuse(body, block(bust, floor - .05, floor + .2, .07, ACCENT))
    return body


def object_info(style):
    """A thing: a crate seen from its corner, three faces with a groove between them."""
    # Underground's hex bolts stand prouder than the crate, so they sit a touch deeper to keep one depth.
    body, floor = info(style, FACE - .01 if style == 'underground' else FACE)
    mid, r = .7, 1.55
    at = lambda k: (r * cos(pi / 2 + k * pi / 3), mid + r * sin(pi / 2 + k * pi / 3))
    centre, gap = (0, mid), .07
    for start, tile in ((5, TRIM), (1, ACCENT), (3, STEEL)):
        face = [centre, at(start), at(start + 1), at(start + 2)]
        middle = (sum(p[0] for p in face) / 4, sum(p[1] for p in face) / 4)
        shrunk = [(p[0] + (middle[0] - p[0]) * gap, p[1] + (middle[1] - p[1]) * gap) for p in face]
        fuse(body, block(shrunk, floor - .05, floor + .18, .05, tile))
    return body


def prop_control(style):
    """The three things it sets on a prop, left to right: colour, visible, solid."""
    body = housing(style, 9, 6.6, .55)
    floor = window(body, style, 7.4, 2.9, .65)
    soften(body)
    trims(body, style, 4.08, .65, 2.2)
    nameplate(body, 0, -2.2, FACE)
    mid = .65
    # Colour: a wheel of three pads.
    for k, tile in enumerate((RED, GREEN, ACCENT)):
        a0 = pi / 2 + k * 2 * pi / 3 + .07
        a1 = a0 + 2 * pi / 3 - .14
        wedge = [(.1 * cos((a0 + a1) / 2), .1 * sin((a0 + a1) / 2))] \
            + [(.95 * cos(a0 + (a1 - a0) * i / 14), .95 * sin(a0 + (a1 - a0) * i / 14)) for i in range(15)]
        fuse(body, block(move(wedge, -2.35, mid), floor - .05, floor + .2, .05, tile))
    # Visible: an eye.
    lid = [(1.05 * cos(pi * i / 24), .62 * sin(pi * i / 24)) for i in range(25)]
    eye = lid + [(-u, -v) for u, v in lid[1:-1]]
    ball = lambda r: [(r * cos(2 * pi * i / 40), mid + r * sin(2 * pi * i / 40)) for i in range(40)]
    fuse(body, block(move(eye, 0, mid), floor - .05, floor + .14, .04, TRIM))
    fuse(body, block(ball(.4), floor + .1, floor + .24, .05, SCREEN))
    fuse(body, block(ball(.14), floor + .2, floor + .29, .03, GLOW))
    # Solid: a block with a smaller raised face.
    square = lambda s: move(outline(s, s, ('round', .12), 6), 2.35, mid)
    fuse(body, block(square(1.7), floor - .05, floor + .14, .05, STEEL))
    fuse(body, block(square(1.05), floor + .1, floor + .26, .05, ACCENT))
    corner_bolts(body, style, 3.95 if style == 'enamel' else 3.8, -1.2 if style == 'underground' else -2.75, 2.75 if style == 'enamel' else 2.5)
    return body


FAMILIES = {'zone': zone, 'player_info': player_info, 'object_info': object_info, 'prop_control': prop_control}
