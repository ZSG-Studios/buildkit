"""Build the six Access handhelds as one continuous, watertight mesh each.

    blender -b --factory-startup --python tools/Access/SeamlessHandhelds.py -- [--only hackpad,...]

Run from the Buildkit root. Uses the Circuit builder's solids, shading and export. Output goes to
Exports/AccessSeamless. Names, pivots, scale and outer size stay those of the first models.
Face coordinates are u across, v up, d toward the viewer.
"""
import json, sys
from math import acos, ceil, cos, pi, radians, sin, sqrt, tan
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'Circuit'))
import Seamless
from Seamless import bolt, cut, finish, fuse, inset, lathe, loft, move, outline, recess, rounded, soften, solid, sweep, turn
from Seamless_panels import bar, block, housing, merge, sunk_bolts

FIELD = Path('access/Assets/access/field')
OUT = Path('Exports/AccessSeamless')
Seamless.FIELD = FIELD


def checked(ob, other, operation, combine=Seamless.combine):
    """The solver can return an empty or open mesh without an error. Try again with the tool moved by
    less than can be seen, and stop if that does not help."""
    before, tool = ob.data.copy(), other.data.copy()
    for nudge in (0, .0004, -.0005, .0007, -.0009):
        if nudge:
            ob.data = before.copy()
            other = bpy.data.objects.new('tool', tool.copy())
            other.data.transform(Matrix.Translation((nudge, nudge * .6, nudge * .8)))
            bpy.context.scene.collection.objects.link(other)
        combine(ob, other, operation)
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        whole = bm.faces and all(len(e.link_faces) == 2 for e in bm.edges)
        bm.free()
        if whole:
            return
        print('RETRY', operation, 'after', nudge)
    raise RuntimeError(f'{operation} broke the mesh')


Seamless.combine = checked


def fillet(points, radius, n=8):
    """Round every corner of an outline, as far as its edges allow."""
    result, count = [], len(points)
    for i, p in enumerate(points):
        p, a, b = Vector(p), Vector(points[i - 1]), Vector(points[(i + 1) % count])
        da, db = (p - a).normalized(), (b - p).normalized()
        angle = acos(max(-1, min(1, da.dot(db))))
        if angle < .02:
            result.append(tuple(p))
            continue
        t = min(radius * tan(angle / 2), .46 * (p - a).length, .46 * (b - p).length)
        r = t / tan(angle / 2)
        sign = 1 if da.x * db.y - da.y * db.x > 0 else -1
        start = p - da * t
        centre = start + Vector((-da.y, da.x)) * r * sign
        steps = max(2, ceil(angle / (pi / 2) * n))
        for j in range(steps + 1):
            x, y = turn([tuple(start - centre)], sign * angle * j / steps)[0]
            result.append((centre.x + x, centre.y + y))
    return result


def pad(points, low, high, tile, below=.04, above=.04, side=None, steps=3):
    """A plate with rounded edges on both faces."""
    side = tile if side is None else side
    curve = [j / steps * pi / 2 for j in range(steps + 1)]
    rings = [(inset(points, below * (1 - sin(a))), low + below * (1 - cos(a))) for a in curve]
    rings += [(inset(points, above * (1 - cos(a))), high - above * (1 - sin(a))) for a in curve]
    return loft(rings, [tile] + [side] * (len(rings) - 1) + [tile])


def flip(ob):
    """Turn a part round, to work on its back as if it were the front."""
    ob.data.transform(Matrix.Rotation(pi, 4, 'Z'))
    return ob


def channel(outer, inner, floor, top, tile):
    """A closed groove between two outlines with the same number of points."""
    n = len(outer)
    verts = [(u, v, d) for points, d in ((outer, floor), (outer, top), (inner, top), (inner, floor)) for u, v in points]
    faces = [(r * n + i, r * n + (i + 1) % n, (r + 1) % 4 * n + (i + 1) % n, (r + 1) % 4 * n + i) for r in range(4) for i in range(n)]
    return solid(verts, faces, [tile] * len(faces))


def annulus(u, v, r, width, floor, top, tile, n=72):
    circle = lambda s: [(u + s * cos(2 * pi * i / n), v + s * sin(2 * pi * i / n)) for i in range(n)]
    return channel(circle(r + width / 2), circle(r - width / 2), floor, top, tile)


def lettering(label, u, v, height, floor, top, tile):
    """Text as a cutter."""
    curve = bpy.data.curves.new('word', 'FONT')
    curve.body, curve.dimensions, curve.fill_mode, curve.resolution_u = label, '2D', 'FRONT', 3
    curve.font = bpy.data.fonts.load('C:/Windows/Fonts/bahnschrift.ttf', check_existing=True)
    word = bpy.data.objects.new('word', curve)
    bpy.context.scene.collection.objects.link(word)
    bpy.context.view_layer.update()
    mesh = bpy.data.meshes.new_from_object(word.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(word)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.001)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=.001)
    bm.verts.index_update()
    x, y, n = [w.co.x for w in bm.verts], [w.co.y for w in bm.verts], len(bm.verts)
    s = height / (max(y) - min(y))
    flat = [(u + (w.co.x - (max(x) + min(x)) / 2) * s, v + (w.co.y - (max(y) + min(y)) / 2) * s) for w in bm.verts]
    # Fill below and above, with walls along the open border of the fill.
    faces = [[w.index for w in f.verts] for f in bm.faces]
    faces += [[i + n for i in reversed(f)] for f in faces]
    faces += [[e.verts[0].index, e.verts[1].index, e.verts[1].index + n, e.verts[0].index + n] for e in bm.edges if len(e.link_faces) == 1]
    ob = solid([(*p, d) for d in (floor, top) for p in flat], faces, [tile] * len(faces))
    bm.free()
    return ob


def tube(points, radius, tile, closed=False, n=16):
    """A round wire through 3D points given in Blender axes."""
    count, verts, faces = len(points), [], []
    normal = None
    for i, p in enumerate(points):
        a = points[i - 1] if closed or i else p
        b = points[(i + 1) % count] if closed or i < count - 1 else p
        t = (b - a).normalized()
        normal = (normal - t * normal.dot(t)).normalized() if normal else t.orthogonal().normalized()
        r = radius[i] if isinstance(radius, list) else radius
        verts += [p + (normal * cos(2 * pi * k / n) + t.cross(normal) * sin(2 * pi * k / n)) * r for k in range(n)]
    for i in range(count if closed else count - 1):
        j = (i + 1) % count
        faces += [(i * n + k, i * n + (k + 1) % n, j * n + (k + 1) % n, j * n + k) for k in range(n)]
    if not closed:
        faces += [tuple(range(n)), tuple(range((count - 1) * n, count * n))]
    return solid([(p.x, p.z, -p.y) for p in verts], faces, [tile] * len(faces))


def torus(r, thick, tile, matrix, n=56):
    # One flat circle keeps its section frame, so the closed tube has no twist at the join.
    points = [matrix @ Vector((r * cos(2 * pi * i / n), r * sin(2 * pi * i / n), 0)) for i in range(n)]
    return tube(points, thick, tile, True)


def spine(sections, n=40):
    """A fitting around the u axis from (u, half height, half depth, tile) sections."""
    def ring(a, b):
        points = []
        for k in range(n):
            c, s = cos(2 * pi * k / n), sin(2 * pi * k / n)
            points.append((a * abs(c) ** .6 * (1 if c > 0 else -1), b * abs(s) ** .6 * (1 if s > 0 else -1)))
        return points
    verts = [(u, p, q) for u, a, b, _ in sections for p, q in ring(a, b)]
    faces, tiles = [tuple(range(n))], [sections[0][3]]
    for i in range(len(sections) - 1):
        faces += [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for k in range(n)]
        tiles += [sections[i][3]] * n
    faces.append(tuple(range((len(sections) - 1) * n, len(sections) * n)))
    return solid(verts, faces, tiles + [sections[-1][3]])


def mirrored(points):
    return [(-u, v) for u, v in reversed(points)]


# Atlas tiles of the handheld paint.
CASE, RUBBER, SILVER, POLISH, WHITE, KEY, GREY, TEAL, GLASS, CYAN, PALE, STEEL, BRUSHED = 0, 1, 2, 4, 5, 6, 7, 8, 9, 10, 11, 13, 14


def screen(w, h, r, base, rim, glass, grows):
    """Bezel, gasket and glass in one piece."""
    ring = lambda g: outline(w + 2 * g, h + 2 * g, ('round', r + g), 8)
    a, b, c, d = grows
    return loft([(ring(a), base), (ring(a), rim - .025), (ring(a - (a - b) * .4), rim - .007), (ring(b), rim), (ring(c), rim),
                 (ring(d), rim - .012), (ring(d), glass - .012), (ring(0), glass - .012), (ring(0), glass)],
                [BRUSHED] * 6 + [RUBBER, RUBBER, RUBBER, GLASS])


def hackpad():
    face = .46
    half = [(1.52, -3.49), (1.98, -3.03), (1.98, -.98), (2.20, -.50), (2.20, 2.77), (1.55, 3.49)]
    body = housing(inset(fillet(half + mirrored(half), .35), .025), -.6, face, .12, -.15, BRUSHED)
    deck = face - .05
    cut(body, merge([recess(move(outline(3.5, 1.772, ('round', .2), 8), 0, -1.684), deck, 2, RUBBER),
                     recess(move(outline(1.833, .3, ('round', .1), 8), 0, 3.1), face - .04, 2, RUBBER)]
                    + [bar((i - 4) * .24, -2.968, .12, .36, face - .08, 2, RUBBER, angle=-.343) for i in range(9)]))
    flip(body)
    cut(body, recess(outline(2.7, 3.6, ('round', .25), 8), .56, 2, KEY))
    cut(body, merge([bar(0, 2.35 + j * .16, 2.2, .07, .54, 2, RUBBER) for j in range(3)]))
    flip(body)
    soften(body)
    upper = [(2.03, 1.97), (2.208, 1.97), (2.208, 2.811), (1.576, 3.5), (1.012, 3.5), (1.012, 3.0), (1.55, 2.92), (2.03, 2.70)]
    lower = [(1.12, -3.5), (1.55, -3.5), (2.03, -3.02), (2.03, -2.62), (1.62, -2.62), (1.62, -2.86), (1.12, -3.13)]
    guards = [pad(p, -.47, .5, RUBBER, .05, .04) for q in (fillet(upper, .14, 5), fillet(lower, .14, 5)) for p in (q, mirrored(q))]
    ribs = [pad(move(outline(.22, .15, ('round', .07), 4), s * 1.946, -1.043 - i * .258), -.353, .297, KEY, .05, .05)
            for s in (-1, 1) for i in range(5)]
    fuse(body, merge(ribs))
    fuse(body, merge(guards))
    fuse(body, merge([bolt(s * u, v, .5, 'enamel', r) for s in (-1, 1) for u, v, r in ((1.423, 3.18, .127), (1.79, -2.93, .11))]))
    fuse(body, merge([block(-.641 + .255 * j, 3.1, .167, .115, .03, face - .07, face - .01, .012, CYAN if j < 3 else KEY) for j in range(6)]))
    # Antenna: a stepped collar, four cooling rings, the whip and its steel tip band.
    steps = [(3.30, .25, RUBBER), (3.62, .25, RUBBER), (3.655, .221, STEEL), (3.76, .221, STEEL), (3.782, .205, RUBBER)]
    for j in range(4):
        v = 3.80 + j * .087
        steps += [(v, .15, KEY), (v + .012, .178, KEY), (v + .048, .178, KEY), (v + .06, .15, RUBBER)]
    steps += [(4.2, .145, RUBBER), (4.67, .145, SILVER), (4.68, .15, SILVER), (4.735, .15, SILVER), (4.745, .145, RUBBER)]
    steps += [(4.745 + .08 * sin(a), .065 + .08 * cos(a), RUBBER) for a in (.3, .6, .9, 1.2, pi / 2)]
    fuse(body, sweep([(-.627, v, -.06) for v, _, _ in steps], [r for _, r, _ in steps], [t for _, _, t in steps], 24))
    # The charge and scan strips are drawn from d .594 up, so the glass keeps its place at .566.
    glass = .566
    fuse(body, move_v(screen(3.53, 2.987, .12, face - .06, .588, glass, (.2, .15, .05, .03)), 1.05))
    # Directional pad, dial and the two soft keys.
    x, y = -.851, -1.67
    fuse(body, lathe(x, y, [(.76, deck - .05, BRUSHED)] + rounded(.76, .52, .035, BRUSHED) + [(.67, .52, BRUSHED), (.65, .49, RUBBER)], 64))
    a, b = .19, .6
    plus = fillet([(a, -b), (a, -a), (b, -a), (b, a), (a, a), (a, b), (-a, b), (-a, a), (-b, a), (-b, -a), (-a, -a), (-a, -b)], .08)
    fuse(body, pad(move(plus, x, y), .46, .646, KEY, .01, .04))
    arrows = [recess(move(turn([(.40, -.085), (.51, 0), (.40, .085)], k * pi / 2), x, y), .634, 1, WHITE, WHITE) for k in range(4)]
    cut(body, merge(arrows + [lathe(x, y, [(.13, .625, SILVER), (.15, .66, SILVER), (.15, 1, SILVER)], 40)]))
    x, y = .454, -1.622
    fuse(body, lathe(x, y, [(.44, deck - .05, BRUSHED)] + rounded(.44, .515, .035, BRUSHED) + [(.357, .515, KEY)] + rounded(.35, .61, .04, KEY)
                     + [(.27, .61, KEY), (.255, .595, RUBBER)], 56))
    cut(body, bar(x, y + .13, .06, .19, .583, 1, SILVER, SILVER))
    for k, (tile, mark) in enumerate(((SILVER, RUBBER), (GREY, WHITE))):
        fuse(body, block(1.331, -1.34 - k * .68, .525, .53, .09, deck - .05, .59, .045, tile, 6))
        cut(body, lettering('AB'[k], 1.331, -1.34 - k * .68, .206, .578, 1, mark))
    # Picture: every sign is let into the glass by the same small depth.
    low = glass - .012
    shape = lambda points, tile: recess(points, low, 1, tile, tile)
    square = lambda u, v, w, h, tile: shape([(u + a * w / 2, v + b * h / 2) for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))], tile)
    cut(body, lettering('HACKPAD', -.824, 2.204, .215, low, 1, CYAN))
    cut(body, lettering('RF', .343, 1.477, .175, low, 1, PALE))
    cut(body, lettering('02', 1.17, 1.416, .296, low, 1, CYAN))
    marks = [square(1.017 + .16 * j, 2.13 + .032 * j, .104, .094 + .066 * j, CYAN) for j in range(4)]
    marks += [square(0, 1.91, 3.171, .026, TEAL)]
    marks += [square(.134 + j * .12, .237 + .066 * n, .078, .132 * n, CYAN if j < 9 else TEAL)
              for j, n in enumerate((2, 3, 5, 4, 2, 1, 3, 6, 7, 5, 3, 2))]
    marks += [square((i - 7.5) * .193, -.153, .148, .112, PALE if i < 9 else KEY) for i in range(16)]
    cut(body, merge(marks))
    x = -.796
    cut(body, merge([annulus(x, .832, .591 + .085 * i, .024, low, 1, TEAL, 56) for i in range(3)]))
    arch = [(.262 * cos(t), .262 * sin(t)) for t in [j / 20 * pi for j in range(21)]]
    arch = [(.262, -.2)] + arch + [(-.262, -.2), (-.17, -.2)] + [(.17 * cos(t), .17 * sin(t)) for t in [pi - j / 20 * pi for j in range(21)]] + [(.17, -.2)]
    cut(body, shape(move(arch, x, 1.01), CYAN))
    cut(body, shape(move(outline(.66, .53, ('round', .07), 5), x, .667), CYAN))
    hole = [(.078 * cos(t), .078 * sin(t)) for t in [radians(-68 + j * 14.75) for j in range(22)][:21]]
    hole = [p for p in hole] + [(-.029, -.19), (.029, -.19)]
    fuse(body, loft([(move(hole, x, .726), low - .02), (move(hole, x, .726), glass)], [GLASS] * 3))
    return body, Matrix.Rotation(pi, 4, 'Z')


def move_v(ob, v):
    ob.data.transform(Matrix.Translation((0, 0, v)))
    return ob


def tablet():
    face = .36
    body = housing(outline(11.9, 6.86, ('round', .5), 12), -.41, face, .11, 0, BRUSHED)
    cut(body, merge([bar(s * 3.76 + .144 * k, 3.165, .069, .17, face - .06, 2, RUBBER, n=2) for s in (-1, 1) for k in range(-4, 5)]))
    guard = fillet([(5.27, 2.53), (6.1, 2.53), (6.1, 3.5), (4.75, 3.5), (4.75, 3.085), (5.27, 3.085)], .3, 5)
    guards = [pad(q, -.44, .44, RUBBER, .1, .07) for p in (guard, mirrored(guard)) for q in (p, [(u, -v) for u, v in reversed(p)])]
    fuse(body, merge(guards))
    fuse(body, merge([pad(move(outline(.52, 4.94, ('round', .12), 6), s * 5.71, 0), -.40, .40, RUBBER, .06, .06) for s in (-1, 1)]))
    fuse(body, merge([pad(move(outline(.47, .15, ('round', .07), 3), s * 5.76, k * .33), -.428, .428, KEY, .05, .05, steps=2)
                      for s in (-1, 1) for k in range(-6, 7)]))
    fuse(body, merge([bolt(a * 5.69, b * 3.06, .44, 'enamel', .148) for a in (-1, 1) for b in (-1, 1)]))
    # The live picture is 10 x 5.625 and drawn at d .42, just in front of this glass.
    fuse(body, screen(10.23, 5.85, .1, face - .06, .412, .40, (.09, .065, .03, .015)))
    small = [lathe(0, 3.165, [(.098, face - .05, BRUSHED), (.098, face + .02, BRUSHED), (.085, face + .03, BRUSHED), (.07, face + .03, BRUSHED),
                              (.062, face + .012, GLASS)], 40),
             lathe(-.305, 3.165, [(.047, face - .05, CYAN), (.047, face + .012, CYAN), (.034, face + .024, CYAN)], 28)]
    small += [block(s * .22, -3.165, .33, .09, .04, face - .05, face + .03, .02, BRUSHED) for s in (-1, 1)]
    small += [block(-4.16 + .16 * k, -3.165, .112, .086, .025, face - .05, face + .018, .012, CYAN if k < 3 else KEY) for k in range(6)]
    fuse(body, merge(small))
    # Back: service plate with four sunk screws, vents and the four-tile camera sign.
    flip(body)
    back = .49
    plate = pad(outline(8.3, 4.5, ('round', .3), 10), .36, back, KEY, .01, .04)
    cut(plate, merge([bar(s * 3.0, (k - 3) * .32, .83, .105, back - .05, 2, RUBBER, angle=s * .19, n=2) for s in (-1, 1) for k in range(7)]
                     + [recess(move(outline(.635, .403, ('round', .05), 5), s * .36, e * .242), back - .015, 2,
                               CYAN if s == e else BRUSHED, RUBBER) for s in (-1, 1) for e in (-1, 1)]))
    sunk_bolts(plate, [(s * 3.8, e * 1.9) for s in (-1, 1) for e in (-1, 1)], back, 'enamel', .1)
    fuse(body, plate)
    flip(body)
    return body, Matrix.Rotation(pi, 4, 'Z')


# Weapon models run forward along u, so the face axes turn onto (forward, up).
FORWARD = Matrix(((0, 0, 1, 0), (-1, 0, 0, 0), (0, -1, 0, 0), (0, 0, 0, 1)))


def lockpick():
    face = .30
    grip_line = [(-2.30, -.22), (-2.05, -.54), (-1.55, -.602), (-1.08, -.535), (-.28, -.49), (.5, -.51), (.92, -.6), (1.13, -.58),
                 (1.43, -.42), (1.95, -.412), (2.24, -.23), (2.24, .24), (2.02, .46), (1.25, .47), (.93, .58), (.2, .605),
                 (-1.54, .56), (-2.07, .47), (-2.30, .24)]
    body = housing(fillet(grip_line, .9, 10), -face, face, .09, 0, POLISH)
    scale = fillet([(-1.59, -.24), (-1.38, -.426), (-.15, -.339), (.67, -.39), (.95, -.42), (1.23, .29), (.67, .421), (-1.188, .406)], .12)
    cut(body, recess(scale, .255, 1, KEY))
    soften(body, .015)
    line = lambda x, y, u, v, w: move(turn(outline(sqrt((u - x) ** 2 + (v - y) ** 2), w, ('round', w * .45), 4),
                                           Vector((1, 0)).angle_signed(Vector((u - x, y - v)))), (x + u) / 2, (y + v) / 2)
    ribs = [pad(line(x, -.27, x + .262, .305, .078), .21, .345, RUBBER, .002, .025, steps=2) for x in [-1.236 + i * .144 for i in range(10)]]
    ribs += [pad(line(x, -.27, x + .209, .275, .068), .21, .33, SILVER if i == 0 else BRUSHED, .005, .02, steps=2) for i, x in enumerate((.835, .705, .575))]
    fuse(body, merge(ribs))
    fuse(body, lathe(-1.85, 0, [(.25, .2, STEEL)] + rounded(.25, .345, .03, STEEL) + [(.17, .345, STEEL), (.15, .31, RUBBER)], 48))
    fuse(body, lathe(1.795, 0, [(.335, .15, RUBBER), (.335, .325, RUBBER), (.32, .34, RUBBER), (.295, .34, STEEL)] + rounded(.285, .391, .03, STEEL)
                     + [(.21, .391, STEEL), (.195, .365, POLISH)], 56))
    cut(body, bar(1.795, 0, .26, .05, .345, 1, RUBBER, angle=.6))
    fuse(body, merge([pad(move(outline(.06, .16, ('round', .028), 4), 1.28 + i * .1, .45), -.13, .13, BRUSHED, .02, .02, steps=2) for i in range(7)]))
    flip(body)
    fuse(body, pad(move(outline(2.92, .397, ('round', .15), 8), .36, .05), .25, .342, BRUSHED, .005, .03))
    flip(body)
    ferrule = [(2.0, .24, .12, BRUSHED), (2.16, .26, .135, BRUSHED), (2.18, .29, .15, RUBBER)]
    for i in range(4):
        x = 2.20 + i * .1
        ferrule += [(x, .29, .152, RUBBER), (x + .05, .29, .152, RUBBER), (x + .06, .27, .135, BRUSHED), (x + .09, .27, .135, BRUSHED)]
    ferrule += [(2.60, .265, .147, STEEL), (2.67, .265, .147, STEEL), (2.688, .245, .13, STEEL)]
    fuse(body, spine(ferrule))
    blade = [(2.5, -.177), (2.75, -.17), (2.98, -.145), (3.27, -.079), (4.88, -.065), (5.10, -.043), (5.28, .004), (5.403, .075), (5.526, .204),
             (5.616, .383), (5.611, .422), (5.569, .443), (5.523, .415), (5.397, .278), (5.285, .208), (5.127, .164), (4.912, .113),
             (3.29, .123), (3.02, .162), (2.75, .175), (2.5, .177)]
    pick = pad(fillet(blade, .5, 10), -.058, .058, POLISH, .025, .025)
    cut(pick, bar(3.62, .024, 1.5, .04, .046, 1, BRUSHED, BRUSHED))
    fuse(body, pick)
    return body, FORWARD


# Atlas tiles of the key paint.
BRASS, OLD, GOLD, NICKEL, SHINE, IRON, GREEN, NAVY, DARK_LEATHER, LEATHER, THREAD = 0, 1, 2, 4, 5, 6, 7, 8, 9, 10, 11


def key(brass):
    # The brass key's bow is narrower, to swing inside the ring.
    wide = .67 if brass else 1
    metal, polish, dark, enamel = (BRASS, GOLD, OLD, GREEN) if brass else (NICKEL, SHINE, IRON, NAVY)
    fine = 1 if brass else 2
    body = pad(move(outline(1.0, .72, ('round', .35), 14 * fine), .13, 0), -.094, .094, metal, .05, .05)
    fuse(body, pad(move(outline(1.385, 1.49 * wide, ('round', .24), 10 * fine), 1.0525, 0), -.185, .185, metal, .06, .06))
    fuse(body, pad(move(outline(.5, .95 * wide, ('round', .08), 5), 1.75, 0), -.113, .113, metal, .03, .03))
    # The brass key hangs on the split ring, so the ring touches the end of its eye.
    x, r = (.14, .17) if brass else (0, .184)
    cut(body, lathe(x, 0, [(r, -1, metal), (r, 1, metal)], 48 if brass else 96))
    teeth = [(1.8, -.295), (3.97, -.295), (4.09, -.19), (5.26, -.19), (5.53, .014), (5.34, .29)]
    for j, h in enumerate((.057, .188, .012, .112, .034, .168) if brass else (.17, .025, .158, .062, .19, .009)):
        t = 5.23 - j * .441
        teeth += [(t, .29), (t - .151, h), (t - .237, h), (t - .377, .29)]
    blade = pad(fillet(teeth + [(1.8, .29)], .05, 5), -.082, .082, metal, .02, .02)
    for back in (False, True):
        cut(blade, bar(-3.6 if back else 3.6, -.095, 3.0, .09, .055, 1, dark, dark))
        flip(blade)
    fuse(body, blade)
    fuse(body, pad(move(outline(.222, .8, ('round', .09), 5), 1.96, 0), -.135, .135, polish, .035, .035))
    for side in (1, -1):
        cut(body, recess(move(outline(1.08, 1.49 * wide - .28, ('round', .15), 8 * fine), side * 1.0525, 0), .165, 1, enamel, polish))
        fuse(body, merge([pad(move(outline(.088, .46 if j == 1 else .28, ('round', .035), 4), side * (.8775 + j * .175), 0), .12, .198,
                              polish, .005, .015) for j in range(3)]))
        flip(body)
    return body


def keys():
    body = key(True)
    body.data.transform(Matrix.Translation((-1.51, -.38, 0)))
    # Two windings of drawn wire, held where they pass through the eye.
    count, points = 144, []
    for j in range(count + 1):
        a = 2 * pi * 1.95 * j / count
        u, v, d = -2 + .62 * cos(a), .078 * (j / count * 2 - .975), .62 * sin(a)
        points.append(Vector((u, -d, v)))
    ends = [.022, .032] + [.036] * (count - 3) + [.032, .022]
    fuse(body, tube(points, ends, GOLD, n=12))
    return body, FORWARD


def keys_spare():
    body = key(False)
    # Two thirds size, flatter, and hanging down from its own eye.
    body.data.transform(Matrix.Diagonal((.66, .66 * .7, .66, 1)))
    hang = Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (-1, 0, 0, 0), (0, 0, 0, 1)))
    return body, hang


def keys_fob():
    face = .116
    shape = [(-.22, -2.55), (.22, -2.55), (.55, -2.26), (.55, -.865), (.194, -.48), (-.194, -.48), (-.55, -.865), (-.55, -2.26)]
    edge = fillet(shape, .2, 8)
    body = pad(edge, -face, face, LEATHER, .05, .05, DARK_LEATHER)
    seam, house = inset(edge, .105), [(-.198, -1.81), (.198, -1.81), (.198, -1.61), (0, -1.439), (-.198, -1.61)]
    corners = inset(shape, .105)
    for _ in range(2):
        cut(body, channel(inset(edge, .085), inset(edge, .125), face - .02, 1, DARK_LEATHER))
        cut(body, merge([annulus(0, -1.635, .306, .032, face - .014, 1, DARK_LEATHER), recess(house, face - .014, 1, DARK_LEATHER, DARK_LEATHER)]))
        length = [0]
        for i, p in enumerate(seam):
            length.append(length[-1] + (Vector(seam[(i + 1) % len(seam)]) - Vector(p)).length)
        count, stitches = 38, []
        for k in range(count):
            at = (k + .5) / count * length[-1]
            i = max(j for j in range(len(seam)) if length[j] <= at)
            p, q = Vector(seam[i]), Vector(seam[(i + 1) % len(seam)])
            m = p.lerp(q, (at - length[i]) / (length[i + 1] - length[i]))
            e = q - p
            stitches.append(pad(move(turn(outline(.082, .024, ('round', .011), 2), Vector((1, 0)).angle_signed(Vector((e.x, -e.y)))), m.x, m.y),
                                face - .035, face - .003, THREAD, .001, .006, steps=1))
        fuse(body, merge(stitches))
        fuse(body, merge([lathe(0, -.861, [(.122, face - .04, OLD), (.122, face + .02, OLD), (.11, face + .032, OLD), (.085, face + .032, GOLD),
                                           (.07, face + .042, GOLD)], 40),
                          pad(move(outline(.098, .15, ('round', .02), 4), 0, -1.725), face - .03, face - .002, GOLD, .003, .006)]))
        flip(body)
    fuse(body, pad(move(outline(.31, .42, ('round', .1), 8), -.055, -.35), -.078, .078, OLD, .03, .03))
    fuse(body, pad(move(outline(.42, .19, ('round', .05), 6), 0, -.46), -.0935, .0935, GOLD, .03, .03))
    fuse(body, torus(.21, .033, GOLD, Matrix.Rotation(radians(128), 4, 'Y')))
    return body, Matrix(((0, 1, 0, 0), (-1, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))


# Outer size of the first models, in Blender axes. Hands, hangers and drawn overlays rely on it.
SIZE = {
    'hackpad': ((-2.208, -.6, -3.5), (2.208, .646, 4.825)),
    'keys': ((-.4992, -4.0092, -.656), (.4992, 2.6559, .6555)),
    'keys_fob': ((-.243, -.55, -2.55), (.243, .55, .1982)),
    'keys_spare': ((-.4917, -.0915, -3.6427), (.4917, .0915, .2455)),
    'lockpick': ((-.602, -5.6135, -.342), (.605, 2.3, .391)),
    'tablet': ((-6.1, -.49, -3.5), (6.1, .49, 3.5)),
}
MODELS = dict(hackpad=hackpad, keys=keys, keys_fob=keys_fob, keys_spare=keys_spare, lockpick=lockpick, tablet=tablet)


def fit(ob, name):
    """Close the last hundredths to the exact outer size. Larger differences are a mistake in the shape."""
    for a, (low, high) in enumerate(zip(*SIZE[name])):
        values = [v.co[a] for v in ob.data.vertices]
        lo, hi = min(values), max(values)
        print('FIT', name, 'xyz'[a], round(lo - low, 4), round(hi - high, 4))
        if max(abs(lo - low), abs(hi - high)) > .03:
            print('SIZE OFF', name, 'xyz'[a], lo, hi, 'wanted', low, high)
        for v in ob.data.vertices:
            v.co[a] = low + (v.co[a] - lo) * (high - low) / (hi - lo)


def main():
    global OUT
    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    if '--out' in args:
        OUT = Path(args[args.index('--out') + 1])
    for name in args[args.index('--only') + 1].split(',') if '--only' in args else MODELS:
        Seamless.reset()
        body, axes = MODELS[name]()
        body.data.transform(axes)
        fit(body, name)
        report = finish(body, (OUT / f'{name}.fbx').resolve(), 'enamel', weld=.0001 if name == 'lockpick' else .0004)
        (OUT / f'{name}.json').write_text(json.dumps(report))
        print('BUILT', name, json.dumps(report))


if __name__ == '__main__':
    main()
