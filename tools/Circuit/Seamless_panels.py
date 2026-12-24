"""Flat-fronted Circuit parts for Seamless.py: gate, chip, keypad, monitor and the keypad's key caps."""
from math import cos, pi, sin
from pathlib import Path

import bpy

import Seamless
from Seamless import (ACCENT, EDGE, FRAME, INSERT, RED, RUBBER, SCREEN, SHELL, STEEL, TRIM, apply, body_outline, bolt,
                      cut, fuse, inset, lathe, loft, move, nameplate, outline, recess, soften, solid, sweep, turn)

LETTER, SET, OK = 5, 7, 8


def housing(points, back, front, edge, seam, tile):
    """A casing with a shallow coloured seam around its side. The seam's 42 degree walls stay clean."""
    rings, tiles = [(inset(points, .05), back), (inset(points, .015), back + .015), (points, back + .05)], [SHELL] * 3
    for d, amount, t in ((seam - .11, 0, SHELL), (seam - .05, .054, tile), (seam + .05, .054, tile), (seam + .11, 0, tile)):
        rings.append((inset(points, amount) if amount else points, d))
        tiles.append(t)
    for j in range(7):
        a = j / 6 * pi / 2
        rings.append((inset(points, edge * (1 - cos(a))) if j else points, front - edge * (1 - sin(a))))
        tiles.append(SHELL)
    return loft(rings, tiles + [SHELL])


def merge(parts):
    """Several separate solids as one object, so one boolean handles them all."""
    if len(parts) > 1:
        with bpy.context.temp_override(active_object=parts[0], object=parts[0], selected_objects=parts, selected_editable_objects=parts):
            bpy.ops.object.join()
    return parts[0]


def corners(style, r):
    return ('cut', r) if style in ('commercial', 'underground') else ('round', r)


def bar(u, v, w, h, floor, top, tile, wall=RUBBER, angle=0, n=4):
    """A cutter with fully rounded ends."""
    r = min(w, h) * .49
    return recess(move(turn(outline(w, h, ('round', r), n), angle), u, v), floor, top, tile, wall)


def block(u, v, w, h, r, low, high, edge, tile, n=4):
    """A small raised fitting with a softened top."""
    p = move(outline(w, h, ('round', r), n), u, v)
    rings = [(p, low), (p, high - edge), (inset(p, edge * .3), high - edge * .3), (inset(p, edge), high)]
    if n < 3:
        del rings[2]
    return loft(rings, [tile] * (len(rings) + 1))


def flank(style, v, face, inner, outer):
    """District trim on both sides of the name plate: a brass or cyan line, or hazard strokes."""
    if style in ('residential', 'commercial'):
        return [bar(s * (inner + outer) / 2, v, outer - inner, .1, face - .035, face + 1,
                    TRIM if style == 'residential' else ACCENT, INSERT, n=6) for s in (-1, 1)]
    if style == 'underground':
        return [bar(s * (inner + outer) / 2 + j * .24, v, .3, .1, face - .035, face + 1, ACCENT, INSERT, 1, 4)
                for s in (-1, 1) for j in (-1, 0, 1)]
    return []


def seam_tile(style):
    return dict(enamel=RUBBER, residential=TRIM, commercial=ACCENT, underground=RUBBER)[style]


def sunk_bolts(body, places, face, style, r):
    """Bolts whose heads stay below the face, for parts whose front face is their outer limit."""
    cut(body, merge([lathe(u, v, [(r + .05, face - .085, RUBBER), (r + .05, face - .02, RUBBER), (r + .07, face, SHELL),
                                  (r + .07, face + 1, SHELL)], 40) for u, v in places]))
    fuse(body, merge([bolt(u, v, face - .085, style, r) for u, v in places]))


def gate(style):
    """The gate's symbol screen between two terminal strips, vents above and the name plate below."""
    back, face = -1.25, 1.05
    body = housing(body_outline(style, 10, 8, .7), back, face, min(.2, EDGE[style]), .1, seam_tile(style))
    cut(body, merge([recess(move(outline(.8, 4.4, corners(style, .16), 6), s * 4.15, 0), face - .16, face + 1, RUBBER) for s in (-1, 1)]))
    cut(body, merge([bar((j - 3) * .86, 3.1, .62, .2, face - .12, face + 1, RUBBER) for j in range(7)]))
    trim = flank(style, -3.06, face, 2.05, 3.35)
    if trim:
        cut(body, merge(trim))
    soften(body)
    nameplate(body, 0, -3.06, face)

    # Bezel, gasket and glass in one piece. The glass keeps the place, size and corner of the symbol quad.
    ring = lambda grow, r: outline(6.36 + 2 * grow, 4.24 + 2 * grow, ('round', r), 8)
    fuse(body, loft([(ring(.24, .36), face - .06), (ring(.24, .36), 1.17), (ring(.224, .344), 1.205), (ring(.185, .305), 1.225),
                     (ring(.075, .195), 1.225), (ring(.055, .175), 1.205), (ring(.05, .17), 1.13), (ring(0, .123), 1.13),
                     (ring(0, .123), 1.25)],
                    [STEEL] * 7 + [RUBBER, RUBBER, SCREEN]))
    terminals = []
    for s in (-1, 1):
        for j in range(6):
            v = (j - 2.5) * .7
            t = block(s * 4.15, v, .54, .5, .09, face - .2, face + .01, .035, TRIM, 3)
            cut(t, bar(s * 4.15, v, .32, .1, face - .06, face + 1, RUBBER, n=4))
            terminals.append(t)
    fuse(body, merge(terminals))
    if style in ('enamel', 'underground'):
        u, v = (4.42, 3.42) if style == 'enamel' else (4.15, 2.9)
        fuse(body, merge([bolt(a * u, b * v, face, style, .2 if style == 'enamel' else .16) for a in (-1, 1) for b in (-1, 1)]))
    return body


def chip(style):
    """A name plate over a dark circuit board with the processor, its legs and its traces."""
    back, face = -.878, .62
    body = housing(body_outline(style, 9, 6, .5), back, face, min(.2, EDGE[style]), -.1, seam_tile(style))
    floor, mid = face - .14, -.33
    cut(body, recess(move(outline(7.8, 3.5, corners(style, .24), 8), 0, mid), floor, face + 1, SCREEN))
    cut(body, merge([bar((j - 6) * .34, -2.46, .16, .38, face - .12, face + 1, RUBBER, n=3) for j in range(13)]
                    + [bar(s * 3.05, -2.46, .6, .13, face - .035, face + 1, ACCENT, INSERT) for s in (-1, 1)]
                    + flank(style, 2.14, face, 2.05, 3.25)))
    soften(body)
    nameplate(body, 0, 2.14, face)

    rows = [mid + (j - 3) * .29 for j in range(7)]
    far = lambda j: 3.2 if j % 2 == 0 else 2.45
    cut(body, merge([bar(s * (1.3 + far(j)) / 2, v, far(j) - 1.3, .06, floor - .02, floor + .3, FRAME, FRAME, n=2)
                     for s in (-1, 1) for j, v in enumerate(rows)]))
    parts = []
    for s in (-1, 1):
        for j, v in enumerate(rows):
            parts.append(block(s * 1.35, v, .52, .15, .05, floor - .05, floor + .11, .03, TRIM, 2))
            parts.append(lathe(s * far(j), v, [(.12, floor - .05, TRIM), (.115, floor + .035, TRIM), (.055, floor + .035, RUBBER), (.055, floor + .01, RUBBER)], 24))
            parts.append(block((j - 3) * .29, mid + s * 1.35, .15, .4, .05, floor - .05, floor + .11, .03, TRIM, 2))
    fuse(body, merge(parts))
    top = .878
    p = lambda k: move(outline(2.3 - 2 * k, 2.3 - 2 * k, ('round', max(.05, .16 - k)), 6), 0, mid)
    cpu = loft([(p(0), floor - .05), (p(0), top - .09), (p(.02), top - .04), (p(.06), top)], [INSERT] * 5)
    chevron = [(-.36, 0), (.0, -.42), (.13, -.31), (-.135, 0), (.13, .31), (.0, .42)]
    marks = [recess([(a * f + f * -.44, b * f + mid) for a, b in chevron], top - .025, top + 1, LETTER, INSERT) for f in (1, -1)]
    marks.append(bar(0, mid, .95, .12, top - .025, top + 1, ACCENT, INSERT, 1.25))
    marks.append(lathe(-.85, mid + .85, [(.075, top - .025, ACCENT), (.075, top + 1, INSERT)], 28))
    cut(cpu, merge(marks))
    fuse(body, cpu)
    if style in ('enamel', 'underground'):
        spots = [(a * 4.02, b * 2.52) for a in (-1, 1) for b in (-1, 1)] if style == 'enamel' else \
                [(a * 3.85, b) for a in (-1, 1) for b in (2.14, -2.46)]
        fuse(body, merge([bolt(u, v, face, style, .17 if style == 'enamel' else .14) for u, v in spots]))
    return body


# The keypad's grid is the original one moved down by KEY_SHIFT to give the name plate its full height.
KEY_SHIFT = -.37
KEYS = [((k % 3 - 1) * 2.02, 2.168 - (k // 3) * 1.404, 1.8) for k in range(12)] + [(s * 1.515, -3.448, 2.81) for s in (-1, 1)]
KEY_H = 1.184
BOLD = .017  # Widens the regular letters on the caps to the weight of the live ones.


def keypad(style):
    """Name plate, display, then the key panel with one well for each moving key."""
    back, face = -.824, .824
    body = housing(body_outline(style, 7, 10, .5), back, face, min(.2, EDGE[style]), -.1, seam_tile(style))
    panel = move(outline(6.24, 7.06, ('cut', .18) if style in ('commercial', 'underground') else ('round', .3), 8), 0, -1.01)
    cut(body, recess(panel, .68, face + 1, RUBBER))
    cut(body, recess(move(outline(6.24, .86, corners(style, .16), 8), 0, 3.05), .764, face + 1, SCREEN))
    trim = flank(style, 4.15, face, 1.9, 2.75) if style != 'underground' else \
        [bar(s * 2.13 + j * .2, 4.15, .28, .09, face - .035, face + 1, ACCENT, INSERT, 1, 4) for s in (-1, 1) for j in (-1, 0, 1)]
    if trim:
        cut(body, merge(trim))
    soften(body)
    # The wells stay sharp: the caps fill them.
    cut(body, merge([recess(move(outline(w + .06, KEY_H + .06, ('round', .2), 5), u, v + KEY_SHIFT), .43, 1.5, RUBBER) for u, v, w in KEYS]))
    nameplate(body, 0, 4.15, face)
    if style in ('enamel', 'underground'):
        u = 2.75 if style == 'enamel' else 2.8
        sunk_bolts(body, [(-u, 4.15), (u, 4.15)], face, style, .17 if style == 'enamel' else .14)

    path, radii, tiles = [], [], []

    def add(v, d, r, tile):
        path.append((0, v, d))
        radii.append(r)
        tiles.append(tile)
    for v, r, tile in ((4.92, .54, STEEL), (5.14, .54, STEEL), (5.18, .525, STEEL), (5.205, .49, STEEL), (5.205, .40, RUBBER),
                       (5.42, .385, RUBBER), *[(5.42 + .15 * sin(a), .235 + .15 * cos(a), RUBBER) for a in (.26, .52, .79, 1.05, 1.31, pi / 2)],
                       (5.57, .14, RUBBER), (5.645, .14, RUBBER)):
        add(v, -.14, r, tile)
    for j in range(1, 15):
        a = j / 14 * pi / 2
        add(5.645 + .35 * sin(a), -.49 + .35 * cos(a), .14, RUBBER)
    for d, r, tile in ((-.75, .14, STEEL), (-.75, .22, STEEL), (-.78, .25, STEEL), (-.85, .25, STEEL), (-.88, .22, STEEL),
                       (-.88, .14, RUBBER), (-1.03, .14, RUBBER)):
        add(5.995, d, r, tile)
    fuse(body, sweep(path, radii, tiles, 32))
    return body


# The picture sits in this recess: width, height and centre height. The chin below it carries the name plate.
SCREEN_W, SCREEN_H, SCREEN_V = 40.0, 21.4, .55


def monitor(style):
    face, v = .75, -10.86
    body = housing(body_outline(style, 41, 23.5, .5), -.75, face, min(.2, EDGE[style]), -.15, seam_tile(style))
    cut(body, recess(move(outline(SCREEN_W, SCREEN_H, corners(style, .3), 8), 0, SCREEN_V), .69, face + 1, SCREEN))
    # Speaker slots on both sides of the plate, and a standby light at the right.
    cut(body, merge([bar(s * (6.2 + j * .5), v, .2, .62, face - .12, face + 1, RUBBER) for s in (-1, 1) for j in range(9)]))
    cut(body, merge([bar(17.6, v, .9, .16, face - .035, face + 1, ACCENT, INSERT)] + flank(style, v, face, 2.2, 5.3)))
    soften(body)
    nameplate(body, 0, v, face)
    if style in ('enamel', 'underground'):
        sunk_bolts(body, [(-19.3, v), (19.3, v)], face, style, .2)
    return body


def cap(u, v, w, low, tile, n=8, steps=5):
    """A key: a softly rounded top and round corners, the size the original had."""
    p, e = move(outline(w, KEY_H, ('round', .2), n), u, v), .12
    rings = [(inset(p, .03), low), (p, low + .03)]
    rings += [(inset(p, e * (1 - cos(j / steps * pi / 2))) if j else p, low + .34 - e * (1 - sin(j / steps * pi / 2))) for j in range(steps + 1)]
    return loft(rings, [tile] * (len(rings) + 1))


def weld(ob, other):
    """Fuse with the other solver: the exact one drops straight-sided letters."""
    apply(ob, 'BOOLEAN', object=other, operation='UNION', solver='MANIFOLD')
    bpy.data.objects.remove(other)


def area(points):
    return sum(p[0] * q[1] - q[0] * p[1] for p, q in zip(points, points[1:] + points[:1])) / 2


def simple(points):
    """Split an outline that crosses itself into plain loops, without the specks the offset makes."""
    n = len(points)
    for i in range(n - 1):
        for j in range(i + 2, n - (i == 0)):
            (a, b), (c, d), (e, f), (g, h) = points[i], points[i + 1], points[j], points[(j + 1) % n]
            det = (c - a) * (h - f) - (d - b) * (g - e)
            if abs(det) < 1e-9:
                continue
            s, t = ((e - a) * (h - f) - (f - b) * (g - e)) / det, ((e - a) * (d - b) - (f - b) * (c - a)) / det
            if 0 < s < 1 and 0 < t < 1:
                cross = (a + s * (c - a), b + s * (d - b))
                return simple(points[i + 1:j + 1] + [cross]) + simple(points[:i + 1] + [cross] + points[j + 1:])
    return [points] if n > 2 and abs(area(points)) > .001 else []


def widen(
points, amount):
    """Offset an outline outward. Points in a tight inner corner that the offset would turn over are dropped."""
    while True:
        result, n = inset(points, -amount), len(points)
        turned = {i for i in range(n) if sum((result[(i + 1) % n][k] - result[i][k]) * (points[(i + 1) % n][k] - points[i][k]) for k in (0, 1)) <= 0}
        if not turned:
            return result
        points = [p for i, p in enumerate(points) if i not in turned]


def glyphs(
text, u, v, size, low, high, tile):
    """Letters as clean solids standing on a key: a prism per stroke, less a prism per hole."""
    curve = bpy.data.curves.new('glyph', 'FONT')
    curve.body, curve.align_x, curve.align_y = text, 'CENTER', 'CENTER'
    # Inter is the font of the live legends, and it comes with Blender.
    curve.font = bpy.data.fonts.load(str(Path(bpy.utils.system_resource('DATAFILES')) / 'fonts' / 'Inter.woff2'), check_existing=True)
    curve.size, curve.resolution_u, curve.space_character, curve.fill_mode = size, 3, 1.12, 'NONE'
    ob = bpy.data.objects.new('glyph', curve)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    mesh = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob)
    after = {}
    for a, b in (e.vertices for e in mesh.edges):
        after.setdefault(a, []).append(b)
        after.setdefault(b, []).append(a)
    loops, seen = [], set()
    for start in after:
        if start in seen:
            continue
        chain, at = [], start
        while at is not None:
            seen.add(at)
            chain.append(at)
            at = next((n for n in after[at] if n not in seen), None)
        points = []
        for x, y, _ in (mesh.vertices[i].co for i in chain):
            if not points or abs(x - points[-1][0]) + abs(y - points[-1][1]) > .009:
                points.append((x, y))
        if abs(points[0][0] - points[-1][0]) + abs(points[0][1] - points[-1][1]) < .009:
            points.pop()
        loops.append(points)
    way = 1 if area(max(loops, key=lambda p: abs(area(p)))) > 0 else -1
    loops = [move(q, u, v) for p in loops for q in simple(widen(p[::way], BOLD))]
    # Some letters are drawn as several overlapping strokes, so join them one at a time.
    word, *strokes = [recess(p, low, high, tile, tile) for p in loops if area(p) > 0]
    for stroke in strokes:
        weld(word, stroke)
    holes = [recess(p[::-1], low - 1, high + 1, tile, tile) for p in loops if area(p) < 0]
    if holes:
        cut(word, merge(holes))
    return word


def key(style):
    return cap(0, 0, 1.8, 0, SHELL)


def key_wide(style):
    return cap(0, 0, 2.81, 0, SHELL)


def key_idle(style):
    """All fourteen keys at rest on the original grid, each one solid with its raised legend."""
    names = '1 2 3 4 5 6 7 8 9 < 0 OK SET RESET'.split()
    # A thin membrane behind the caps joins them. It stays below the key panel.
    keys = [recess(move(outline(5.84, 6.8, ('round', .2), 5), 0, -.64), .652, .672, RUBBER)]
    for name, (u, v, w) in zip(names, KEYS):
        k = cap(u, v, w, .65, dict(OK=OK, SET=SET, RESET=RED).get(name, RED if name == '<' else INSERT), 5, 3)
        weld(k, glyphs(name, u, v, .8 if len(name) == 1 else .68, .97, 1.022, LETTER))
        top = max(-p.co.y for p in k.data.vertices)
        if abs(top - 1.022) > .001:
            raise RuntimeError(f'legend {name} was lost')
        keys.append(k)
    weld(keys[0], merge(keys[1:]))
    return keys[0]


FAMILIES = {'gate': gate, 'chip': chip, 'keypad': keypad, 'monitor': monitor, 'key': key, 'key_wide': key_wide, 'key_idle': key_idle}


def finish(ob, path, style, plain=Seamless.finish):
    """The shared finish, then the second material of a gate's symbol quad or the tinted material of a key."""
    report = plain(ob, path, style)
    mesh = ob.data
    if path.stem in ('key', 'key_wide'):
        mesh.materials[0].name = 'lens'
    elif path.stem.split('_')[0] == 'gate':
        mesh.materials.append(bpy.data.materials.new('legend'))
        layer = mesh.uv_layers[0].data
        for f in mesh.polygons:
            if all(mesh.vertices[i].co.y < -1.2495 for i in f.vertices):
                f.material_index = 1
                for loop in f.loop_indices:
                    p = mesh.vertices[mesh.loops[loop].vertex_index].co
                    layer[loop].uv = (p.x / 6.36 + .5, p.z / 4.24 + .5)
    else:
        return report
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, axis_forward='-Y', axis_up='Z',
                             bake_anim=False, use_custom_props=False, mesh_smooth_type='OFF')
    return report


# main() looks finish up in this module, so parts of other groups pass straight through.
Seamless.finish = finish
