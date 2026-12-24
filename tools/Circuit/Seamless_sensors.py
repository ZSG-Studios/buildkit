"""Range Sensor, Target Finder and the security camera with its ball lens. See Seamless.py."""
from math import cos, pi, sin

import bmesh

from Seamless import (ACCENT, EDGE, INSERT, RED, RUBBER, SCREEN, SHELL, STEEL, TRIM, body_outline, bolt, cut, fuse,
                      inset, lathe, loft, move, nameplate, outline, recess, rounded, soften, solid, turn)

IRIS, GLOW, GLINT, GREEN = 7, 10, 15, 8


def corners(style, r):
    return ('cut', r) if style in ('commercial', 'underground') else ('round', r)


def across(points, u0, u1, tile, wall):
    """A bar along u from (d, v) points; the end at u0 is `tile`."""
    n = len(points)
    faces = [tuple(range(n)), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    return solid([(u, v, d) for u in (u0, u1) for d, v in points], faces, [tile, wall] + [wall] * n)


def tidy(ob):
    """Join the near-coincident points and flat strips a cut leaves, so the next bevel stays even."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.004)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=.002)
    bmesh.ops.dissolve_limit(bm, angle_limit=.004, verts=bm.verts, edges=bm.edges, delimit={'MATERIAL'})
    bm.to_mesh(ob.data)
    bm.free()


def trims(body, style, u, v, h, face):
    """District accents either side of the centre: inlaid strips, or hazard marks underground."""
    for side in (-1, 1):
        if style in ('commercial', 'residential'):
            cut(body, recess(move(outline(.1, h, ('round', .049), 6), side * u, v), face - .035, face + 1,
                             TRIM if style == 'residential' else ACCENT, INSERT))
        elif style == 'underground':
            for j in (-1, 0, 1):
                cut(body, recess(move(turn(outline(.28, .09, ('round', .044), 4), .6), side * u, v + j * .24),
                                 face - .035, face + 1, ACCENT, INSERT))


def optic(u, v, r, floor, top):
    """Steel bezel, dark cone, coloured iris and a glass dome, turned in one piece."""
    glass, rim = .44 * r, top - .09
    return lathe(u, v, [(r, floor - .05, STEEL)] + rounded(r, rim, .05, STEEL)
                 + [(r - .13, rim, STEEL), (r - .15, rim - .02, INSERT), (.78 * r, rim - .10, INSERT), (.72 * r, rim - .10, IRIS),
                    (glass + .08, rim - .13, STEEL), (glass + .08, rim - .06, STEEL), (glass + .06, rim - .04, STEEL),
                    (glass + .02, rim - .04, STEEL), (glass, rim - .06, SCREEN)]
                 + [(glass * cos(a), rim - .06 + (top - rim + .06) * sin(a), SCREEN) for a in (.3, .6, .9, 1.2, 1.5)], 56)


BACK, TOP = -1.2575, 1.2575     # The outer depth of both sensors.
FACE, MIDDLE = 1.02, .07        # Their flat front, and the height of the lens centres.


def sensor(style, width):
    """Name plate, coloured panel for the lenses, then the live readout. A gasket line runs round the case."""
    shape, e = body_outline(style, 7, 6, .5), min(.2, EDGE[style])
    rings = [(inset(shape, .05), BACK), (inset(shape, .015), BACK + .015), (shape, BACK + .05),
             (shape, -.72), (inset(shape, .03), -.69), (inset(shape, .07), -.69), (inset(shape, .07), -.55),
             (inset(shape, .03), -.55), (shape, -.52)]
    tiles = [SHELL] * 4 + [SHELL, RUBBER, RUBBER, RUBBER, SHELL]
    rings += [(inset(shape, e * (1 - cos(j / 6 * pi / 2))), FACE - e * (1 - sin(j / 6 * pi / 2))) for j in range(7)]
    body = loft(rings, tiles + [SHELL] * 8)
    cut(body, recess(move(outline(width, 2.6, corners(style, .3), 8), 0, MIDDLE), FACE - .07, FACE + 1, ACCENT, ACCENT))
    # The code draws the readout 4.15 x 0.72 at v -1.87, 0.035 in front of 0.9515.
    cut(body, recess(move(outline(4.39, .92, ('round', .12), 6), 0, -1.87), .945, FACE + 1, SCREEN, RUBBER))
    return body


def fittings(body, style):
    if style in ('enamel', 'underground'):
        for su in (-1, 1):
            for v in (2.52, -2.52) if style == 'enamel' else (2.2, -2.2):
                fuse(body, bolt(su * 3.02, v, FACE, style, .17 if style == 'enamel' else .14))


def ranger(style):
    body = sensor(style, 5.5)
    trims(body, style, 3.1, MIDDLE, 2.2, FACE)
    soften(body)
    nameplate(body, 0, 2.14, FACE)
    for side in (-1, 1):
        fuse(body, optic(side * 1.36, MIDDLE, 1.15, FACE - .07, TOP))
    fittings(body, style)
    return body


def target_finder(style):
    body = sensor(style, 4.4)
    trims(body, style, 2.72, MIDDLE, 2.2, FACE)
    soften(body)
    nameplate(body, 0, 2.14, FACE)
    # Viewfinder brackets round the lens, with rounded ends.
    a, b, arm, w = 1.8, .92, .5, .05
    end = lambda cu, cv, start: [(cu + w * cos(start + k * pi / 6), cv + w * sin(start + k * pi / 6)) for k in range(7)]
    hook = end(a, b - arm, pi) + [(a + w * cos(k * pi / 8), b + w * sin(k * pi / 8)) for k in range(5)] + end(a - arm, b, pi / 2) + [(a - w, b - w)]
    for su in (-1, 1):
        for sv in (-1, 1):
            cut(body, recess([(su * u, MIDDLE + sv * v) for u, v in (hook if su * sv > 0 else hook[::-1])],
                             FACE - .105, FACE + 1, INSERT, INSERT))
    fuse(body, optic(0, MIDDLE, 1.2, FACE - .07, TOP))
    fittings(body, style)
    return body


# The lens sits this far above the middle, so its underside stays clear of the name seen from above.
LENS_UP = .4


def cctv(style):
    """Wall plate, neck, housing and brow are one skin: the front rim of the housing reaches further
    out towards the top, so the brow and its cheeks grow out of the sides."""
    front, tip, w, high, low, brow, e = 2.14, 3.33, 5.7, 2.35, -2.5, .23, .065
    shape = body_outline(style, w, high - low, .5)
    if style == 'commercial':
        # The brow follows the outline inward, so its round corners must be larger than its thickness.
        shape = outline(w, high - low, [('cut', .625), ('round', .34)] * 2, 6)
    shell = move(shape, 0, (high + low) / 2)
    # Extra points up the sides carry the curve of the brow; tidy() removes them where they do nothing.
    parts = [max(1, round(abs(shell[i][1] - v) / .11)) if abs(shell[i][1] - v) > .3 else 1 for i, (_, v) in enumerate(shell[1:] + shell[:1])]
    fine = lambda ring: [(p[0] + (q[0] - p[0]) * k / n, p[1] + (q[1] - p[1]) * k / n)
                         for p, q, n in zip(ring, ring[1:] + ring[:1], parts) for k in range(n)]
    wall = body_outline(style, 6, 5, .5)
    neck = move(body_outline(style, 2.5, 2.3, .5), 0, -.04)
    foot = inset(neck, -.32)
    blend = lambda a, b, t: [(p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t) for p, q in zip(a, b)]
    r = min(.2, EDGE[style])
    rings = [(inset(wall, .05), -tip), (inset(wall, .015), -tip + .015), (wall, -tip + .05)]
    rings += [(inset(wall, r * (1 - cos(j / 5 * pi / 2))), -2.78 - r * (1 - sin(j / 5 * pi / 2))) for j in range(6)]
    # A concave fillet off the plate, then a flare that rounds over into the housing.
    rings += [(blend(foot, neck, sin(a)), -2.78 + .32 * (1 - cos(a))) for a in [j / 5 * pi / 2 for j in range(6)]]
    rings += [(blend(neck, shell, .5 - .5 * cos(t * pi)), -2.46 + 1.4 * t) for t in [j / 14 for j in range(1, 15)]]
    rings = [[(u, v, d) for u, v in fine(ring)] for ring, d in rings]

    def rim(v):
        t = min(1, max(0, v / 2.15)) ** 2.1
        rise = (tip - front) * t * t * (3 - 2 * t)
        return front + (rise if rise > .006 else 0)
    reach = [rim(v) for _, v in fine(shell)]
    for j in range(5):
        a = j / 4 * pi / 2
        rings.append([(u, v, d - e * (1 - sin(a))) for (u, v), d in zip(fine(inset(shell, e * (1 - cos(a)))), reach)])
    for grow, drop in ((brow - .04, 0), (brow - .012, .012), (brow, .04), (brow, 9)):
        rings.append([(u, v, max(front, d - drop)) for (u, v), d in zip(fine(inset(shell, grow)), reach)])
    n = len(rings[0])
    faces = [tuple(range(n)), tuple(range(len(rings) * n - n, len(rings) * n))]
    faces += [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for i in range(len(rings) - 1) for j in range(n)]
    body = solid([p for ring in rings for p in ring], faces, [SHELL] * len(faces))
    tidy(body)

    def pocket(grow):
        arch = [(u, v) for u, v in inset(shell, brow + .04 - grow) if v > -.5]
        side, base, k = w / 2 - brow - .04 + grow, -1.04 - grow, .15
        # The outline starts at the right side of the top and ends at the left.
        return arch + [(-side + k - k * cos(a), base + k - k * sin(a)) for a in [j / 6 * pi / 2 for j in range(7)]] \
            + [(side - k + k * sin(a), base + k - k * cos(a)) for a in [j / 6 * pi / 2 for j in range(7)]]
    cut(body, loft([(pocket(0), front - .07), (pocket(0), front - .02), (pocket(.04), front + .02)], [RUBBER] * 4))
    trims(body, style, 2.2, -1.78, .8, front)
    for side in (-1, 1):
        for j in range(6):
            slot = move(outline(.17, 2.0, ('round', .084), 5), -.62 + j * .4, -.1)
            cut(body, across(slot, side * (w / 2 - .08), side * 4, TRIM if style == 'residential' else RUBBER, RUBBER))
    # The code draws LIVE 1.2 x 0.45 here, 0.035 in front of 2.02.
    glass = lambda grow: move(outline(1.3 + 2 * grow, .55 + 2 * grow, ('round', .08 + grow), 5), -1.79, 1.39)
    cut(body, loft([(glass(0), 2.01), (glass(0), 2.03), (glass(.04), 2.072), (glass(.04), front - .01)], [SCREEN, STEEL, STEEL, STEEL, STEEL]))
    nameplate(body, 0, -1.78, front)
    # The seat: a thin steel collar and a dark cup, clear of the 0.98 ball which turns about d 2.40.
    fuse(body, lathe(0, LENS_UP, [(1.12, front - .2, STEEL)] + rounded(1.12, 2.31, .04, STEEL, 4) + [(.9, 2.31, STEEL)], 72, pi / 72))
    cut(body, lathe(0, LENS_UP, [(.60, 1.36, RUBBER), (1.005, 1.75, RUBBER), (1.005, 2.26, STEEL), (1.05, 2.32, STEEL), (1.05, 2.6, STEEL)], 72, pi / 72))
    fuse(body, lathe(1.96, 1.39, [(.17, front - .12, STEEL), (.17, front - .02, STEEL), (.15, front, STEEL), (.125, front, RED)]
                     + [(.125 * cos(a), front + .07 * sin(a), RED) for a in (.4, .8, 1.2, 1.5)], 32))
    if style in ('enamel', 'underground'):
        for su in (-1, 1):
            for v in (2.02, -2.02) if style == 'enamel' else (1.7, -1.7):
                fuse(body, bolt(su * 2.55, v, -2.78, style, .17 if style == 'enamel' else .14))
            if style == 'enamel':
                fuse(body, bolt(su * 2.25, -1.78, front, style, .17))
    return body


def cctv_lens(style):
    """A closed ball, so no aim shows an edge. The iris is painted on the ball inside a turned groove."""
    from math import asin
    ball, n = .98, 64
    bands = [(.05, SCREEN), (.11, SCREEN), (.17, SCREEN), (.23, SCREEN), (.29, IRIS), (.36, GLOW), (.40, GREEN), (.44, SCREEN),
             (.50, RUBBER), (.55, STEEL), (.65, RUBBER), (.69, INSERT)]
    rings = [(asin(r / ball), tile) for r, tile in bands] + [(pi * k / 32, INSERT) for k in range(9, 32)]
    rings.append((pi - .05, INSERT))
    profile = [(ball * sin(a), ball * cos(a), t) for a, t in rings][::-1]
    # Lathe bands run from the back, so each takes the tile of the ring in front of it.
    profile = [(r, d, profile[min(i + 1, len(profile) - 1)][2]) for i, (r, d, _) in enumerate(profile)]
    ob = lathe(0, 0, profile, n)
    # A soft window reflection and a small counter glint, part of the skin.
    count = len(profile)
    for i, polygon in enumerate(ob.data.polygons):
        if i == 0 or i == len(ob.data.polygons) - 1:
            continue
        band, step = count - 2 - (i - 1) // n, (i - 1) % n
        if (band in (1, 2) and 21 <= step <= 26) or (band == 2 and 51 <= step <= 53):
            polygon.material_index = GLINT if step < 40 else GLOW
    return ob


FAMILIES = {'ranger': ranger, 'target_finder': target_finder, 'cctv': cctv, 'cctv_lens': cctv_lens}
