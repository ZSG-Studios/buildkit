"""Seamless sound and motion parts: microphone, sound emitter, notifier and wheel. Built by Seamless.py."""
from math import asin, cos, hypot, pi, sin

from Seamless import (ACCENT, EDGE, FRAME, INSERT, PLATE_DEPTH, PLATE_H, PLATE_W, RUBBER, SCREEN, SHELL, STEEL, TRIM,
                      body_outline, bolt, casing, cut, fuse, inset, lathe, loft, move, nameplate, outline, plate,
                      recess, rounded, soften, solid, turn)

CONE, LENS = 7, 11
ANGULAR = ('commercial', 'underground')


def pill(w, h, n=5):
    """A slot outline with true half-round ends and no slivers, counterclockwise."""
    k, reach = min(w, h) / 2, abs(w - h) / 2
    ends = [(reach, -pi / 2), (-reach, pi / 2)] if w > h else [(reach, 0), (-reach, pi)]
    points = []
    for shift, start in ends:
        for j in range(2 * n + 1):
            a = start + pi * j / (2 * n)
            points.append((k * cos(a) + (shift if w > h else 0), k * sin(a) + (0 if w > h else shift)))
    return points


def dome(points, base, height, reach, tile, steps=6):
    """Rings of an outline that curve in to a gently crowned front."""
    return [(inset(points, reach * (1 - cos(j / steps * pi / 2))), base + height * sin(j / steps * pi / 2), tile)
            for j in range(steps + 1)]


def bulge(rings):
    """A solid from (points, d, tile of the band that starts here)."""
    return loft([(p, d) for p, d, _ in rings], [rings[0][2]] + [t for _, _, t in rings])


def band(r, half, a0, a1, n=20, cap=6):
    """An arc-shaped slot with round ends, counterclockwise."""
    points = [((r + half) * cos(a0 + (a1 - a0) * i / n), (r + half) * sin(a0 + (a1 - a0) * i / n)) for i in range(n + 1)]
    for a, way, arc in ((a1, 1, None), (a0, -1, 'inner')):
        if arc:
            points += [((r - half) * cos(a1 + (a0 - a1) * i / n), (r - half) * sin(a1 + (a0 - a1) * i / n)) for i in range(n + 1)]
        start = a if way > 0 else a + pi
        points += [(r * cos(a) + half * cos(start + pi * j / cap), r * sin(a) + half * sin(start + pi * j / cap)) for j in range(1, cap)]
    return points


def side_marks(body, style, u, v, length, face):
    """The Button's district trim on both sides of the main feature."""
    for side in (-1, 1):
        if style in ('commercial', 'residential'):
            cut(body, recess(move(pill(.1, length, 4), side * u, v), face - .035, face + 1,
                             TRIM if style == 'residential' else ACCENT, INSERT))
        if style == 'underground':
            for j in (-1, 0, 1):
                cut(body, recess(move(turn(pill(.28, .09, 3), .6), side * u, v + j * .24),
                                 face - .035, face + 1, ACCENT, INSERT))


def corner_bolts(body, style, u, low, high, face):
    if style in ('enamel', 'underground'):
        for su in (-1, 1):
            for v in (low, high):
                fuse(body, bolt(su * u, v, face, style, .17 if style == 'enamel' else .14))


def seated(body, u, v, d, style, r):
    """A bolt in a dark counterbore, for steel faces where a bare head would vanish."""
    cut(body, lathe(u, v, [(r + .06, d - .05, RUBBER), (r + .06, d + .5, RUBBER)], 20))
    fuse(body, bolt(u, v, d - .03, style, r))


def rivet(u, v, d, r):
    return lathe(u, v, [(r, d - .06, STEEL), (r, d + .02, STEEL), (r * .8, d + .07, STEEL), (r * .4, d + .1, STEEL)], 20, .07)


def microphone(style):
    """A pill-shaped grille capsule in a U yoke on the coloured panel, then the name plate."""
    back, face, cv = -1.5, .14, .78
    body = casing(body_outline(style, 6, 9, .5), back, face, min(.2, EDGE[style]))
    panel = outline(4.7, 6.3, ('cut', 1.3)) if style in ANGULAR else pill(4.7, 6.3, 24)
    cut(body, recess(move(panel, 0, cv), face - .07, face + 1, ACCENT, ACCENT))
    side_marks(body, style, 2.61, cv, 2.6, face)
    soften(body)
    nameplate(body, 0, -3.5, face)
    corner_bolts(body, style, 2.36, -3.95, 3.9, face)
    floor = face - .07

    # The yoke: one bent band with round ends, and a thumb screw on each arm.
    arm, half, low = 1.91, .15, cv - .95
    yoke = [(arm + half, low), (arm + half, cv)] + [(arm + half * cos(a), cv + half * sin(a)) for a in [pi * j / 8 for j in range(1, 8)]]
    yoke += [(arm - half, cv), (arm - half, low)] + [((arm - half) * cos(a), low + (arm - half) * sin(a)) for a in [-pi * j / 26 for j in range(1, 26)]]
    yoke += [(half - arm, low), (half - arm, cv)] + [(-arm + half * cos(a), cv + half * sin(a)) for a in [pi * j / 8 for j in range(1, 8)]]
    yoke += [(-arm - half, cv), (-arm - half, low)] + [((arm + half) * cos(a), low + (arm + half) * sin(a)) for a in [pi + pi * j / 26 for j in range(1, 26)]]
    fuse(body, loft([(yoke, floor - .05), (yoke, .62), (inset(yoke, .02), .67), (inset(yoke, .06), .69)], [STEEL] * 5))

    # The capsule: dark shell, steel rim and a crowned grille with slots cut right through to the dark.
    shape = lambda grow: move(pill(3.1 + 2 * grow, 5.0 + 2 * grow, 14), 0, cv)
    rings = [(shape(0), floor - .05, INSERT), (shape(0), .72, INSERT), (shape(-.03), .75, STEEL), (shape(-.03), .92, STEEL)]
    rings += [(shape(-.03 - .1 * (1 - cos(a))), .92 + .1 * sin(a), STEEL) for a in (pi / 6, pi / 3, pi / 2)]
    rings += [(shape(-.19), 1.02, RUBBER), (shape(-.22), .95, RUBBER), (shape(-.27), .95, STEEL)]
    rings += [(p, d, STEEL) for p, d, _ in dome(shape(-.27), 1.0, .42, .95, STEEL)]
    capsule = bulge(rings)
    pitch, tall = .34, .18
    for k in range(-5, 6):
        v = k * pitch
        reach = max(0, abs(v) + tall / 2 - .95)
        wide = (1.1 ** 2 - reach ** 2) ** .5
        for side in (-1, 1):
            start = {0: .5, 1: .4}.get(abs(k), .12)
            slot = move(pill(wide - start, tall, 3), side * (wide + start) / 2, cv + v)
            cut(capsule, recess(slot, .86, 2, RUBBER))
    soften(capsule, .018, 1)
    fuse(capsule, lathe(0, cv, [(.36, 1.3, STEEL)] + rounded(.36, 1.47, .04, STEEL, 3)
                        + [(.27, 1.47, ACCENT), (.255, 1.45, ACCENT), (.2, 1.475, ACCENT), (.1, 1.495, ACCENT), (.03, 1.5, ACCENT)], 32))
    fuse(body, capsule)
    for side in (-1, 1):
        fuse(body, lathe(side * arm, cv, [(.29, floor - .05, INSERT), (.29, .84, INSERT)] + rounded(.29, .92, .07, INSERT, 3)
                         + [(.13, .92, STEEL), (.12, .95, STEEL)], 32))
    return body


def sound_emitter(style):
    """A driver whose centre plug carries the live readout; vents above and the name plate below."""
    back, face, front = -1.6, .24, 1.6
    body = casing(body_outline(style, 10, 10, .62), back, face, min(.2, EDGE[style]))
    for v in (3.75, 4.02, 4.29):
        cut(body, recess(move(pill(3.34, .13, 4), 0, v), face - .18, face + 1, RUBBER))
    side_marks(body, style, 4.2, 0, 4.4, face)
    soften(body)
    nameplate(body, 0, -4.03, face)
    corner_bolts(body, style, 4.3, -4.3, 4.3, face)
    # One turned piece: flange, trim ring, rolled rubber surround, paper cone and a wide dust cap.
    # The cap rises in one curve to the flat round display, which sits at the front bound.
    cut(body, lathe(0, 0, [(2.6, -.3, RUBBER), (2.6, 2, RUBBER)], 72))
    profile = [(3.14, -.4, STEEL), (3.14, .36, STEEL)] + rounded(3.14, .42, .06, STEEL, 3)
    profile += [(2.78, .42, STEEL), (2.74, .9, STEEL)] + rounded(2.74, 1.04, .12, STEEL, 4)[1:]
    profile += [(2.55, 1.04, STEEL), (2.53, 1.0, ACCENT), (2.44, .96, ACCENT), (2.42, .9, RUBBER)]
    profile += [(2.29 + .13 * cos(a), .82 + .16 * sin(a), RUBBER) for a in [pi * j / 6 for j in range(6)]]
    profile += [(2.15, .76, CONE), (2.0, .56, CONE), (1.86, .42, RUBBER), (1.8, .42, FRAME)]
    profile += [(1.38 + .42 * cos(a), .46 + 1.08 * sin(a), FRAME) for a in (0, .3, .6, .85, 1.08, 1.28)]
    profile += [(1.47, 1.53, STEEL), (1.47, front - .04, STEEL), (1.455, front - .01, STEEL), (1.42, front, STEEL),
                (1.36, front, STEEL), (1.345, front - .02, SCREEN), (1.345, front - .05, SCREEN)]
    fuse(body, lathe(0, 0, profile, 72))
    for j in range(6):
        a = (j + .5) * pi / 3
        seated(body, 2.95 * cos(a), 2.95 * sin(a), .42, style, .09)
    return body


def notifier(style):
    """A status lens, the alarm gong between its signal waves, then the name plate."""
    back, face, front, cv = -1.355, .085, 1.355, .25
    body = casing(body_outline(style, 7, 9, .55), back, face, min(.2, EDGE[style]))
    for side in (0, pi):
        for r, half, spread in ((2.38, .085, .60), (2.80, .07, .46)):
            cut(body, recess(move(band(r, half, side - spread, side + spread), 0, cv), face - .05, face + 1, ACCENT, ACCENT))
    soften(body)
    nameplate(body, 0, -3.35, face)
    corner_bolts(body, style, 2.85, -3.85, 3.85, face)
    gong = [(2.0, face - .1, STEEL), (2.0, .3, STEEL)] + rounded(2.0, .42, .12, STEEL, 4)
    gong += [(1.80, .42, STEEL), (1.77, .39, RUBBER), (1.77, .2, RUBBER), (1.64, .2, TRIM), (1.64, .36, TRIM), (1.62, .42, TRIM)]
    gong += [(1.6 * cos(a), .46 + .76 * sin(a), TRIM) for a in [pi / 2 * j / 11 for j in range(1, 9)]]
    gong += [(.37, 1.19, RUBBER), (.34, 1.19, STEEL), (.34, front - .05, STEEL)] + rounded(.34, front, .05, STEEL, 3)
    fuse(body, lathe(0, cv, gong, 72))
    lens = [(.5, face - .1, STEEL), (.5, .3, STEEL)] + rounded(.5, .37, .07, STEEL, 4)
    lens += [(.385, .37, RUBBER), (.37, .27, RUBBER), (.335, .27, LENS), (.335, .4, LENS)]
    lens += [(.335 * cos(a), .4 + .27 * sin(a), LENS) for a in [pi / 2 * j / 7 for j in range(1, 7)]] + [(.02, .67, LENS)]
    fuse(body, lathe(0, 3.35, lens, 40))
    return body


def window(style, a0, a1, w0, w1, r0, r1, corner):
    """The opening between two straight-sided spokes at angles a0 and a1, with rounded corners."""
    at = lambda r, a: (r * cos(a), r * sin(a))
    lo = lambda r: a0 + asin(w0 / 2 / r)
    hi = lambda r: a1 - asin(w1 / 2 / r)
    steps = 14
    edges = [[at(r1, lo(r1) + (hi(r1) - lo(r1)) * i / steps) for i in range(steps + 1)], [at(r1, hi(r1)), at(r0, hi(r0))],
             [at(r0, hi(r0) + (lo(r0) - hi(r0)) * i / steps) for i in range(steps + 1)], [at(r0, lo(r0)), at(r1, lo(r1))]]
    length = lambda e: sum(hypot(b[0] - a[0], b[1] - a[1]) for a, b in zip(e, e[1:]))

    def along(e, s):
        for a, b in zip(e, e[1:]):
            k = hypot(b[0] - a[0], b[1] - a[1])
            if s <= k:
                return (a[0] + (b[0] - a[0]) * s / k, a[1] + (b[1] - a[1]) * s / k)
            s -= k
        return e[-1]
    points = []
    for i, e in enumerate(edges):
        size, after = length(e), edges[(i + 1) % 4]
        trim, trim2 = min(corner, size * .46), min(corner, length(after) * .46)
        n = (3 if style == 'residential' else 5) if i % 2 == 0 else 1
        points += [along(e, trim + (size - 2 * trim) * j / n) for j in range(n + 1)]
        p, q, r = along(e, size - trim), e[-1], along(after, trim2)
        for j in range(1, 5):
            t = j / 5
            points.append(tuple((1 - t) ** 2 * p[k] + 2 * t * (1 - t) * q[k] + t * t * r[k] for k in (0, 1)))
    return points


def wheel(style):
    """A treaded tyre on a spoked rim, with a flat hub cover that holds the name."""
    disc = dict(enamel=SHELL, residential=SHELL, commercial=STEEL, underground=INSERT)[style]
    top = 1.5
    profile = [(1.75, -3, STEEL), (1.92, -2.88, STEEL), (1.96, -2.0, FRAME), (2.3, .3, disc),
               (6.35, .3, disc), (6.6, .1, STEEL), (6.75, -2.45, STEEL), (7.2, -2.45, RUBBER)]
    side = [(7.65, 2.58), (8.75, 2.6), (9.3, 2.45), (9.72, 2.08), (9.985, .64), (9.78, .5), (10, .36)]
    profile += [(r, -d, RUBBER) for r, d in side] + [(r, d, RUBBER) for r, d in reversed(side)]
    profile += [(7.25, 2.4, STEEL), (7.12, 2.54, STEEL), (6.9, 2.54, STEEL), (6.75, 2.38, STEEL), (6.6, top + .12, STEEL),
                (6.5, top, disc), (2.75, top, SHELL), (2.6, top + .12, SHELL)]
    profile += rounded(2.55, 3, .2, SHELL, 4) + [(2.02, 3, STEEL), (2.0, 2.98, STEEL), (1.93, 2.98, STEEL), (1.915, 2.96, SCREEN), (1.915, 3 - PLATE_DEPTH, SCREEN)]
    body = lathe(0, 0, profile, 72)

    # Openings between the spokes, with a rolled front edge.
    count, width, corner = dict(enamel=(6, 1.76, .72), residential=(10, .72, .4), commercial=(5, 2.0, .5), underground=(4, 2.3, .55))[style]
    spokes = [pi / 2 + 2 * pi * i / count for i in range(count)]
    openings = [window(style, a, a + 2 * pi / count, width, width, 3.75 if style != 'residential' else 3.2, 6.14, corner) for a in spokes]
    if style == 'commercial':
        openings += [turn(move(pill(2.2, .43, 3), 4.93, 0), a) for a in spokes]
    for points in openings:
        rings = [(points, -.5), (points, top - .14)] + [(inset(points, -.14 * (1 - cos(a))), top - .14 + .14 * sin(a)) for a in (pi / 4,)]
        rings += [(inset(points, -.16), top + .01), (inset(points, -.16), top + .4)]
        cut(body, loft(rings, [disc] * (len(rings) + 1)))

    # Angled shoulder grooves: the crown stays unbroken, so the wheel is round and rolls smoothly.
    lugs = 24
    for side in (-1, 1):
        verts, faces = [], []
        for i in range(lugs):
            a = (i + (.25 if side > 0 else .75)) * 2 * pi / lugs
            k = len(verts)
            for d, r, half, skew in ((.85, 9.55, .26, 0), (3.2, 8.95, .42, .06)):
                for rr, t in ((r, -half * .75), (r, half * .75), (10.5, half * 1.1), (10.5, -half * 1.1)):
                    c, s = cos(a + skew), sin(a + skew)
                    verts.append((rr * c - t * s, rr * s + t * c, side * d))
            faces += [tuple(k + j for j in f) for f in ((0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7))]
        cut(body, solid(verts, faces, [RUBBER] * len(faces)))

    # A painted balance mark on the sidewall shows the spin from a distance.
    cut(body, recess(turn(move(pill(.8, .3, 6), 8.25, 0), .26), 2.52, 3.5, ACCENT, ACCENT))
    if style == 'underground':
        for a in spokes:
            for j in (-1, 0, 1):
                mark = move(turn(pill(.75, .2, 4), .6), 4.75, j * .42)
                cut(body, recess(turn(mark, a), top - .04, 3, ACCENT, INSERT))
    if style != 'residential':
        for a in spokes:
            seated(body, 3.25 * cos(a), 3.25 * sin(a), top, style, .24)
    for a in spokes if style in ('residential', 'underground') else ():
        fuse(body, rivet(6.31 * cos(a), 6.31 * sin(a), top, .13))
    plate.update(x=round(3 - PLATE_DEPTH, 4), y=0, z=0, width=PLATE_W, height=PLATE_H)
    return body


FAMILIES = {'microphone': microphone, 'sound_emitter': sound_emitter, 'notifier': notifier, 'wheel': wheel}
