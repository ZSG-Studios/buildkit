"""Seamless movers: forcer, vector thruster, hydraulic and hoverball.

Each is a base plate (or ball) with turned parts on its axis. The name label always lies clear of the
turned parts when seen from the front, so their largest radius is set by the label's frame.
"""
from math import cos, hypot, pi, sin

from Seamless import (ACCENT, EDGE, FRAME, INSERT, RED, RUBBER, SCREEN, SHELL, STEEL, TRIM, body_outline, bolt, casing,
                      cut, fuse, lathe, move, nameplate, outline, recess, soften, solid, turn)

GLOW = 7


def turned(u, v, corners, n=56):
    """Lathe a polyline of (radius, d, fillet, tile of the stretch that starts here), rounding each corner
    whose fillet is large enough to see. Smaller fillets only mark a crisp corner."""
    profile = []
    for i, (r, d, fillet, tile) in enumerate(corners):
        if fillet < .05 or i in (0, len(corners) - 1):
            profile.append((r, d, tile))
            continue
        (ar, ad), (br, bd) = corners[i - 1][:2], corners[i + 1][:2]
        a, b = hypot(ar - r, ad - d), hypot(br - r, bd - d)
        s, t = min(fillet, a * .48) / a, min(fillet, b * .48) / b
        p, q = (r + (ar - r) * s, d + (ad - d) * s), (r + (br - r) * t, d + (bd - d) * t)
        steps = 4 if fillet > .09 else 3
        for j in range(steps + 1):
            # A conic with this weight is a true quarter circle at a square corner.
            x, w = j / steps, .7071
            k0, k1, k2 = (1 - x) ** 2, 2 * w * x * (1 - x), x * x
            total = k0 + k1 + k2
            profile.append(((k0 * p[0] + k1 * r + k2 * q[0]) / total, (k0 * p[1] + k1 * d + k2 * q[1]) / total,
                            tile if j == steps else corners[i - 1][3]))
    return lathe(u, v, profile, n)


def trim(style):
    return ACCENT if style == 'commercial' else TRIM


def slot(u, v, angle, radius, middle, length, width, tile, depth=.06, tilt=0):
    """A cutter for a round-ended slot in the side of a turned part, with a small chamfer at its rim."""
    ring = lambda grow: turn(outline(width + 2 * grow, length + 2 * grow, ('round', (width + 2 * grow) * .49), 3), tilt)
    verts, faces, slots = [], [], []
    rings = [(ring(0), -depth), (ring(0), -.03), (ring(.06), .04)]
    n = len(rings[0][0])
    for points, lift in rings:
        for a, d in points:
            r = radius + lift
            verts.append((u + r * cos(angle) - a * sin(angle), v + r * sin(angle) + a * cos(angle), middle + d))
    faces.append(tuple(range(n)))
    slots.append(tile)
    for k in range(2):
        for i in range(n):
            j = (i + 1) % n
            faces.append((k * n + i, k * n + j, (k + 1) * n + j, (k + 1) * n + i))
            slots.append((INSERT, STEEL)[k])
    faces.append(tuple(range(2 * n, 3 * n)))
    slots.append(STEEL)
    return solid(verts, faces, slots)


def barrel_slots(style, part, u, v, radius, middle, length, width=.16, vents=2):
    """Four trim inlays on the axes and a group of cooling slots on each diagonal."""
    for q in range(4):
        cut(part, slot(u, v, q * pi / 2, radius, middle, length, width, trim(style)))
        for j in range(vents):
            a = pi / 4 + q * pi / 2 + (j - (vents - 1) / 2) * 2.3 * width / radius
            cut(part, slot(u, v, a, radius, middle, length * .8, width, RUBBER, .1))


def base(style, size, corner, back, face, label, side, middle, bolts, reach):
    """The mounting plate with its label. side is the u of the trims, middle and reach their v and length."""
    round_corner = dict(residential=corner * 1.15 if size < 5 else corner * 1.9).get(style)
    points = outline(size, size, ('round', round_corner), 12) if round_corner else body_outline(style, size, size, corner)
    body = casing(points, back, face, min(.2, EDGE[style]))
    for s in (-1, 1):
        if style in ('commercial', 'residential'):
            cut(body, recess(move(outline(.11, reach, ('round', .054), 6), s * side, middle), face - .04, face + 1,
                             TRIM if style == 'residential' else ACCENT, INSERT))
        if style == 'underground':
            for j in (-1, 0, 1):
                cut(body, recess(move(turn(outline(.28, .09, ('round', .044), 4), .6), s * side, middle + j * .24),
                                 face - .035, face + 1, ACCENT, INSERT))
    soften(body)
    nameplate(body, 0, label, face)
    if style in ('enamel', 'underground'):
        for s in (-1, 1):
            for u, v in bolts[style]:
                fuse(body, bolt(s * u, v, face, style, .17 if size > 5 and style == 'enamel' else .14))
    return body


def ridge(outer, inner, floor, top, tile, valley=FRAME):
    return [(outer, floor, .03, tile), (outer, top, .06, tile), (inner, top, .06, tile), (inner, floor, .03, valley)]


def band(radius, lift, start, end, after=FRAME, tile=STEEL):
    """A raised rounded band around a barrel."""
    return [(radius, start, .03, tile), (radius + lift, start, .05, tile), (radius + lift, end, .05, tile), (radius, end, .03, after)]


def forcer(style):
    """A field emitter: ringed front, with the live force reading on the glass in its middle."""
    back, face, front = -2.575, -1.62, 2.575
    body = base(style, 8, .62, back, face, -3.12, 3.3, 0, dict(enamel=((3.4, 3.4), (3.4, -3.4)), underground=((3.3, 2.5), (3.3, -2.5))), 3.4)
    r, d = 2.28, 2.38
    part = turned(0, 0, [(2.43, face - .05, 0, STEEL), (2.43, face + .30, .08, STEEL), (r, face + .30, .04, FRAME)]
                  + band(r, .13, 1.58, 1.86)
                  + [(r, d, .13, FRAME)] + ridge(2.08, 1.84, d, d + .13, trim(style)) + ridge(1.72, 1.56, d, d + .13, STEEL)
                  + ridge(1.46, 1.34, d, d + .13, trim(style), GLOW)
                  + [(1.14, d, .02, STEEL), (1.14, front, .05, STEEL), (1.04, front, .02, STEEL), (1.02, front - .03, 0, SCREEN)], 64)
    barrel_slots(style, part, 0, 0, r, .13, 2.3, .17)
    fuse(body, part)
    return body


def vector_thruster(style):
    """A motor barrel, a flexible neck and a flared nozzle, with the reading on the nozzle's centre body."""
    back, face, front = -5.25, -4.30, 5.25
    body = base(style, 6, .5, back, face, -2.13, 2.38, .3, dict(enamel=((2.5, 2.5), (2.5, -2.5)), underground=((2.38, 1.75), (2.38, -1.15))), 2.6)
    r = 1.30
    profile = [(1.45, face - .05, 0, STEEL), (1.45, face + .32, .08, STEEL), (r, face + .32, .04, FRAME)]
    profile += band(r, .11, -3.35, -3.10) + band(r, .11, .55, .80) + [(r, 1.35, .14, FRAME), (1.06, 1.35, .02, RUBBER)]
    for k in range(3):
        d = 1.42 + k * .27
        profile += [(.98, d, 0, RUBBER), (1.10, d + .04, 0, RUBBER), (1.14, d + .11, 0, RUBBER), (1.10, d + .18, 0, RUBBER), (.98, d + .22, 0, RUBBER)]
    profile += [(.98, 2.28, 0, STEEL), (1.18, 2.28, .05, STEEL), (1.18, 2.52, .05, STEEL), (.98, 2.52, .02, STEEL)]
    profile += [(.98 + .48 * (j / 5) ** .8, 2.62 + (front - .28 - 2.62) * j / 5, 0, STEEL) for j in range(0, 6)]
    profile += [(1.46, front, .05, STEEL), (1.36, front, .05, STEEL), (1.27, 4.72, .02, RED), (1.03, 4.72, .02, STEEL),
                (1.03, front, .04, STEEL), (.965, front, .01, STEEL), (.95, front - .03, 0, SCREEN)]
    part = turned(0, 0, profile, 48)
    barrel_slots(style, part, 0, 0, r, -1.275, 3.2, .13)
    fuse(body, part)
    return body


def hydraulic(style):
    """The ram sits above the label, off the plate's centre, so both keep a useful size."""
    back, face, front, v = -5.83, -4.88, 5.83, .72
    corner = dict(enamel=.44, residential=.44, commercial=.34, underground=.32)[style]
    body = base(style, 4, corner, back, face, -1.14, 1.58, v, dict(enamel=((1.6, 1.6), (1.6, -.24)), underground=((1.58, 1.36), (1.58, .08))), 1.7)
    r = 1.0
    part = turned(0, v, [(1.10, face - .05, 0, STEEL), (1.10, face + .26, .07, STEEL), (r, face + .26, .03, FRAME)]
                  + band(r, .08, -4.05, -3.80) + band(r, .08, .10, .35)
                  + [(r, 1.05, .13, FRAME), (.76, 1.05, .03, RUBBER), (.76, 1.25, .08, RUBBER), (.52, 1.25, .02, STEEL),
                     (.52, 4.45, .10, STEEL), (.80, 4.62, .06, STEEL), (.80, 4.76, .02, ACCENT),
                     (1.18, 4.76, .12, ACCENT), (1.18, 5.50, .12, ACCENT), (1.07, 5.62, .02, FRAME),
                     (1.07, front, .06, FRAME), (.97, front, .02, FRAME), (.95, front - .03, 0, SCREEN)], 48)
    barrel_slots(style, part, 0, v, r, -1.85, 3.4, .11)
    fuse(body, part)
    return body


def hoverball(style):
    """A floating ball on a sprung foot. Its flat face holds the label above the live height reading."""
    front, flat = 3.43, 2.93
    foot = [(3.22, -3.43, 0, FRAME), (3.34, -3.40, .05, FRAME), (3.34, -2.97, .10, FRAME), (3.0, -2.97, .02, TRIM)]
    for k, r in enumerate((3.12, 2.95)):
        d = -2.95 + k * .27
        foot += [(r - .16, d, .03, TRIM), (r, d + .05, .06, TRIM), (r, d + .19, .06, TRIM), (r - .16, d + .24, .03, TRIM)]
    foot += [(2.74, -2.40, 0, SHELL)]
    shell = RED if style == 'enamel' else SHELL
    belt = dict(enamel=RUBBER, residential=TRIM, commercial=ACCENT, underground=ACCENT)[style]
    if style in ('enamel', 'residential'):
        # A superellipse from the neck to the face, broken by a belt at its widest part.
        back = [(2.8 + 1.16 * sin(j / 7 * pi / 2) ** .9, .02 - 2.40 * cos(j / 7 * pi / 2), 0, shell) for j in range(1, 8)]
        fore = [(flat + 1.03 * cos(j / 10 * pi / 2) ** .92, .52 + (front - .62) * sin(j / 10 * pi / 2) ** 1.0, 0,
                 FRAME if style == 'residential' and j >= 8 else shell) for j in range(0, 10)]
        ball = back + [(3.96, .04, .02, belt), (4.04, .07, .05, belt), (4.04, .47, .05, belt), (3.96, .50, .02, shell)] + fore
    else:
        ball = [(3.55, -1.55, .15, shell), (3.92, -.42, .06, RUBBER), (3.80, -.38, .02, RUBBER), (3.80, -.20, .02, belt),
                (4.04, -.16, .07, belt), (4.04, .44, .07, belt), (3.80, .48, .02, RUBBER), (3.80, .62, .02, shell),
                (3.92, .66, .06, shell), (3.60, 2.15, .15, shell), (3.07, 3.14, .10, FRAME if style == 'underground' else INSERT)]
    body = turned(0, 0, foot + ball + [(flat, front, .10, FRAME), (.5, front, 0, FRAME)], 64 if style == 'underground' else 72)
    if style == 'underground':
        for q in range(4):
            for j in (-1, 0, 1):
                cut(body, slot(0, 0, pi / 4 + q * pi / 2 + j * .085, 4.04, .14, .36, .13, RUBBER, .05, .6))
    corner = ('cut', .2) if style in ('commercial', 'underground') else ('round', .2)
    cut(body, recess(outline(3.62, 1.87, corner, 6), front - .05, front + 1, SCREEN, STEEL))
    # Lift vents balance the label below the glass.
    for w, v in ((2.6, -1.35), (2.0, -1.68), (1.4, -2.01)):
        cut(body, recess(move(outline(w, .15, ('round', .073), 6), 0, v), front - .10, front + 1, RUBBER, INSERT))
    nameplate(body, 0, 1.64, front)
    return body


FAMILIES = {'forcer': forcer, 'vector_thruster': vector_thruster, 'hydraulic': hydraulic, 'hoverball': hoverball}
