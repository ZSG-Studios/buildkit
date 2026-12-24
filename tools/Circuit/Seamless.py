"""Build Circuit parts as one continuous, watertight mesh each, in all four district styles.

    blender -b --factory-startup --python tools/Circuit/Seamless.py -- [--out DIR] [--only button,...]

Run from the Buildkit root. Output goes to Exports/CircuitSeamless unless --out says otherwise.

A part starts as one solid casing. Panels, name plates and trim are recesses cut into it, edges are
rounded, then round fittings (bezels, bolts, cable glands) are fused on, so nothing overlaps or floats.
Coordinates are face coordinates: u across, v up, d outward. Every face carries an atlas tile number.
"""
import json, math, sys
from math import cos, pi, sin
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

FIELD = Path('circuit/Assets/circuit/field')
STYLES = ('enamel', 'residential', 'commercial', 'underground')
SHELL, RUBBER, ACCENT, RED, STEEL, INSERT, SCREEN, TRIM, FRAME = 0, 1, 2, 3, 4, 6, 9, 13, 14


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for k in range(16):
        bpy.data.materials.new(f'tile{k}')


def solid(verts, faces, tiles):
    """An object from (u, v, d) points, with one material slot per atlas tile."""
    mesh = bpy.data.meshes.new('part')
    mesh.from_pydata([(u, -d, v) for u, v, d in verts], [], faces)
    for k in range(16):
        mesh.materials.append(bpy.data.materials[f'tile{k}'])
    mesh.polygons.foreach_set('material_index', tiles)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    ob = bpy.data.objects.new('part', mesh)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def outline(w, h, corners, n=10):
    """Counterclockwise outline. Each corner (top right, top left, bottom left, bottom right) is
    ('round', radius) or ('cut', length)."""
    points = []
    for i, (su, sv) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
        kind, size = corners[i] if isinstance(corners, list) else corners
        if kind == 'round':
            cu, cv = su * (w / 2 - size), sv * (h / 2 - size)
            points += [(cu + size * cos((i + j / n) * pi / 2), cv + size * sin((i + j / n) * pi / 2)) for j in range(n + 1)]
        else:
            a, b = (su * w / 2, sv * (h / 2 - size)), (su * (w / 2 - size), sv * h / 2)
            points += [a, b] if i % 2 == 0 else [b, a]
    return points


def inset(points, amount):
    """Move a convex outline inward by the same distance on every side."""
    result, n = [], len(points)
    for i, (u, v) in enumerate(points):
        (pu, pv), (qu, qv) = points[i - 1], points[(i + 1) % n]
        a, b = Vector((u - pu, v - pv)).normalized(), Vector((qu - u, qv - v)).normalized()
        na, nb = Vector((-a.y, a.x)), Vector((-b.y, b.x))
        m = (na + nb).normalized()
        k = amount / max(.2, m.dot(na))
        result.append((u + m.x * k, v + m.y * k))
    return result


def loft(rings, tiles):
    """Rings are (points, d) from back to front; tiles are the back, each band, then the front."""
    n = len(rings[0][0])
    verts = [(u, v, d) for points, d in rings for u, v in points]
    faces, slots = [tuple(reversed(range(n)))], [tiles[0]]
    for r in range(len(rings) - 1):
        for i in range(n):
            j = (i + 1) % n
            faces.append((r * n + i, r * n + j, (r + 1) * n + j, (r + 1) * n + i))
            slots.append(tiles[1 + r])
    faces.append(tuple(range((len(rings) - 1) * n, len(rings) * n)))
    slots.append(tiles[-1])
    return solid(verts, faces, slots)


def casing(points, back, front, round_front, round_back=.05, tile=SHELL, steps=6):
    """One body: a small round at the wall, a straight side, and a quarter round into the face."""
    rings = [(inset(points, round_back * (1 - sin(a))), back + round_back * (1 - cos(a)))
             for a in (0, pi / 4, pi / 2)]
    rings += [(inset(points, round_front * (1 - cos(j / steps * pi / 2))),
               front - round_front * (1 - sin(j / steps * pi / 2))) for j in range(steps + 1)]
    return loft(rings, [tile] * (len(rings) + 1))


def move(points, u, v):
    return [(a + u, b + v) for a, b in points]


def turn(points, angle):
    return [(a * cos(angle) - b * sin(angle), a * sin(angle) + b * cos(angle)) for a, b in points]


def recess(points, floor, top, tile, wall=RUBBER):
    """A cutter whose floor and walls colour the pocket it leaves."""
    return loft([(points, floor), (points, top)], [tile, wall, wall])


def lathe(u, v, profile, n=64, start=0):
    """Profile is (radius, d, tile of the band that starts here)."""
    circle = [(cos(start + 2 * pi * i / n), sin(start + 2 * pi * i / n)) for i in range(n)]
    rings = [([(u + a * r, v + b * r) for a, b in circle], d) for r, d, _ in profile]
    return loft(rings, [profile[0][2]] + [t for _, _, t in profile])


def rounded(radius, depth, edge, tile, n=5):
    """Lathe points for a rounded outer edge that ends flat at depth."""
    return [(radius - edge * (1 - cos(j / n * pi / 2)), depth - edge * (1 - sin(j / n * pi / 2)), tile) for j in range(n + 1)]


def sweep(path, radii, tiles, n=24):
    """A closed tube along points in the v/d plane (u is constant)."""
    verts, faces, slots = [], [], []
    for i, (u, v, d) in enumerate(path):
        a, b = Vector(path[max(0, i - 1)]), Vector(path[min(len(path) - 1, i + 1)])
        # At a radius step two points coincide, so look further for the direction.
        k = 1
        while (b - a).length < 1e-6:
            k += 1
            a, b = Vector(path[max(0, i - k)]), Vector(path[min(len(path) - 1, i + k)])
        t = (b - a).normalized()
        side = Vector((1, 0, 0))
        up = t.cross(side)
        for j in range(n):
            p = Vector((u, v, d)) + (side * cos(2 * pi * j / n) + up * sin(2 * pi * j / n)) * radii[i]
            verts.append(tuple(p))
    faces.append(tuple(range(n)))
    slots.append(tiles[0])
    for i in range(len(path) - 1):
        for j in range(n):
            k = (j + 1) % n
            faces.append((i * n + j, i * n + k, (i + 1) * n + k, (i + 1) * n + j))
            slots.append(tiles[i])
    faces.append(tuple(range((len(path) - 1) * n, len(path) * n)))
    slots.append(tiles[-1])
    return solid(verts, faces, slots)


def apply(ob, kind, **settings):
    m = ob.modifiers.new(kind, kind)
    for key, value in settings.items():
        setattr(m, key, value)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier=m.name)


def combine(ob, other, operation):
    apply(ob, 'BOOLEAN', object=other, operation=operation, solver='EXACT')
    bpy.data.objects.remove(other)


def cut(ob, *cutters):
    for c in cutters:
        combine(ob, c, 'DIFFERENCE')


def fuse(ob, *others):
    for o in others:
        combine(ob, o, 'UNION')


def soften(ob, width=.03, segments=2, angle=50):
    """Round the edges that the recesses left."""
    apply(ob, 'BEVEL', width=width, segments=segments, limit_method='ANGLE', angle_limit=math.radians(angle),
          use_clamp_overlap=True, miter_outer='MITER_ARC', harden_normals=False)


def shade(ob):
    """Exact normals. A corner that touches a clearly larger flat face takes that face's normal, however
    thin the triangles there are, so flats stay flat; curves blend by area."""
    mesh = ob.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bm.faces.ensure_lookup_table()
    region, area = {}, []
    for f in bm.faces:
        if f in region:
            continue
        k, total, stack = len(area), 0, [f]
        region[f] = k
        while stack:
            g = stack.pop()
            total += g.calc_area()
            for e in g.edges:
                for h in e.link_faces:
                    if h not in region and h.normal.dot(f.normal) > .99999:
                        region[h] = k
                        stack.append(h)
        area.append(total)
    normals = [None] * len(mesh.loops)
    for v in bm.verts:
        left = set(v.link_faces)
        while left:
            fan, stack = [], [left.pop()]
            while stack:
                f = stack.pop()
                fan.append(f)
                for e in f.edges:
                    if v in e.verts and e.smooth:
                        for g in e.link_faces:
                            if g in left:
                                left.discard(g)
                                stack.append(g)
            weight, facing = {}, {}
            for f in fan:
                k = region[f]
                weight[k] = area[k]
                facing.setdefault(k, f if f.calc_area() > 1e-7 else None)
                facing[k] = facing[k] or f
            order = sorted(weight, key=weight.get, reverse=True)
            if len(order) == 1 or weight[order[0]] > 4 * weight[order[1]]:
                n = facing[order[0]].normal.copy()
                # The rounded lip beside a flat gets a hair of its own direction. That keeps the two as
                # separate corners, so a renderer that simplifies the mesh cannot bend the flat's shading.
                lip = [facing[k].normal for k in order[1:]]
                lean = sum(lip, Vector()) - n * n.dot(sum(lip, Vector()))
                lip = (n + lean.normalized() * .04).normalized() if lean.length > 1e-4 else n
            else:
                n = lip = sum((facing[k].normal * weight[k] for k in order), Vector()).normalized()
            for f in fan:
                for loop in f.loops:
                    if loop.vert == v:
                        normals[loop.index] = n if region[f] == order[0] else lip
    bm.free()
    mesh.normals_split_custom_set(normals)


def finish(ob, path, style, weld=.0004):
    """Weld, shade, map the atlas and export. Returns the numbers for the report."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=weld)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=weld)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0) < math.radians(38)
    bm.to_mesh(ob.data)
    bm.free()
    apply(ob, 'TRIANGULATE', quad_method='BEAUTY', ngon_method='BEAUTY')
    shade(ob)
    mesh = ob.data
    while mesh.uv_layers:
        mesh.uv_layers.remove(mesh.uv_layers[0])
    layer = mesh.uv_layers.new(name='UVMap')
    # Straight projection along each face's main axis, scaled to stay inside its atlas tile, so paint
    # grain runs evenly over a face however it was split into triangles.
    reach = max(max(abs(c) for c in v.co) for v in mesh.vertices)
    for f in mesh.polygons:
        k, axis = f.material_index, max(range(3), key=lambda a: abs(f.normal[a]))
        a, b = ((1, 2), (0, 2), (0, 1))[axis]
        for loop in f.loop_indices:
            co = mesh.vertices[mesh.loops[loop].vertex_index].co
            layer.data[loop].uv = ((k % 4 + .5 + .38 * co[a] / reach) / 4, (k // 4 + .5 + .38 * co[b] / reach) / 4)
        if ob.get('strips') and abs(f.normal.y) < .01:
            # The renderer's simplified meshes merge the strips of a large round corner into skewed triangles,
            # which show as a wedge of light. A hair of paint offset on every other strip keeps them whole.
            at = math.degrees(math.atan2(f.normal.z, f.normal.x)) % 90 / 90 * ob['strips']
            if .1 < at < ob['strips'] - .1:
                for loop in f.loop_indices:
                    layer.data[loop].uv.x += .002 * (1 + int(at) % 2)
    enamel = bpy.data.materials.new('enamel')
    mesh.polygons.foreach_set('material_index', [0] * len(mesh.polygons))
    mesh.materials.clear()
    mesh.materials.append(enamel)

    bm = bmesh.new()
    bm.from_mesh(mesh)
    open_edges = sum(len(e.link_faces) != 2 for e in bm.edges)
    seen, shells = set(), 0
    for v in bm.verts:
        if v in seen:
            continue
        shells += 1
        stack = [v]
        seen.add(v)
        while stack:
            for e in stack.pop().link_edges:
                for w in e.verts:
                    if w not in seen:
                        seen.add(w)
                        stack.append(w)
    bm.free()
    low = [round(min(v.co[a] for v in mesh.vertices), 4) for a in range(3)]
    high = [round(max(v.co[a] for v in mesh.vertices), 4) for a in range(3)]
    for o in bpy.context.scene.objects:
        o.select_set(o == ob)
    path.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, axis_forward='-Y', axis_up='Z',
                             bake_anim=False, use_custom_props=False, mesh_smooth_type='OFF')
    template = (FIELD / f'{path.stem}.vmdl').read_text()
    path.with_suffix('.vmdl').write_text(template, newline='\n')
    return dict(tris=len(mesh.polygons), open_edges=open_edges, shells=shells, low=low, high=high)


# Outline corners and edge softness which make each district recognisable.
def body_outline(style, w, h, corner):
    if style == 'residential':
        return outline(w, h, ('round', corner * 1.9), 16)
    if style == 'commercial':
        return outline(w, h, [('cut', corner * 1.25), ('round', corner * .3), ('cut', corner * 1.25), ('round', corner * .3)], 6)
    if style == 'underground':
        return outline(w, h, ('cut', corner * 1.25))
    return outline(w, h, ('round', corner), 12)


EDGE = dict(enamel=.17, residential=.30, commercial=.09, underground=.12)


# Every part carries the same name plate: a dark face this wide and high, inside a thin flush frame.
PLATE_W, PLATE_H, PLATE_FRAME, PLATE_DEPTH = 3.2, 1.0, .05, .08
plate = {}


def nameplate(ob, u, v, face):
    """Cut the standard name plate into a flat face at depth `face`. Call it after soften(): it
    brings its own bevels."""
    w, h, rim = PLATE_W, PLATE_H, PLATE_FRAME
    ring = lambda grow, r: move(outline(w + 2 * grow, h + 2 * grow, ('round', r), 6), u, v)
    cut(ob, loft([(ring(rim, .13), face - .02), (ring(rim + .02, .15), face), (ring(rim + 1.02, 1), face + 1)], [STEEL, STEEL, STEEL, STEEL]))
    cut(ob, loft([(ring(0, .06), face - PLATE_DEPTH), (ring(0, .06), face - .035), (ring(.015, .075), face - .02),
                  (ring(.015, .075), face + 1)], [SCREEN, SCREEN, STEEL, STEEL, STEEL]))
    plate.update(x=round(face - PLATE_DEPTH, 4), y=u, z=v, width=w, height=h)


def bolt(u, v, d, style, r=.17):
    """A flush bolt: slotted, or hexagonal underground."""
    if style == 'underground':
        head = lathe(u, v, [(r, d - .06, STEEL), (r, d + .045, STEEL), (r - .03, d + .07, STEEL)], 6, pi / 6)
        cut(head, lathe(u, v, [(r * .42, d + .02, RUBBER), (r * .42, d + .2, RUBBER)], 20))
        return head
    head = lathe(u, v, [(r, d - .06, STEEL)] + rounded(r, d + .05, .035, STEEL, 3), 32)
    slot = move(turn(outline(r * 3, r * .3, ('round', .008), 1), .6 if u * v > 0 else -.6), u, v)
    cut(head, recess(slot, d + .012, d + .2, RUBBER))
    return head


def button(style):
    """Face layout, top to bottom: the coloured panel with the push button, then the name plate."""
    back, face = -.99, .41
    body = casing(body_outline(style, 4.98, 6.06, .5), back, face, min(.2, EDGE[style]))
    flat = lambda w, h, r: outline(w, h, ('cut', r) if style in ('commercial', 'underground') else ('round', r), 8)
    cut(body, recess(move(flat(3.3, 3.8, .3), 0, .33), face - .07, face + 1, ACCENT, ACCENT))
    if style in ('commercial', 'residential'):
        for side in (-1, 1):
            cut(body, recess(move(outline(.1, 2.5, ('round', .049), 6), side * 2.05, .32), face - .035, face + 1,
                             TRIM if style == 'residential' else ACCENT, INSERT))
    if style == 'underground':
        for side in (-1, 1):
            for j in (-1, 0, 1):
                cut(body, recess(move(turn(outline(.28, .09, ('round', .044), 4), .6), side * 2.06, .32 + j * .24),
                                 face - .035, face + 1, ACCENT, INSERT))
    soften(body)
    nameplate(body, 0, -2.235, face)
    floor = face - .07
    fuse(body, lathe(0, 0, [(1.5, floor - .05, STEEL), (1.5, .60, STEEL)] + rounded(1.5, .70, .05, STEEL)
                     + [(1.44, .70, STEEL), (1.415, .69, STEEL), (1.40, .66, RUBBER), (1.40, .44, RUBBER), (1.2, .44, RUBBER),
                        (1.2, .78, RUBBER)] + [(1.2 - .75 * (1 - cos(a)), .78 + .26 * sin(a), RUBBER) for a in (.3, .6, .9, 1.2, pi / 2)], 72))
    if style in ('enamel', 'underground'):
        for su in (-1, 1):
            for v in (2.52, -2.52) if style == 'enamel' else (-1.35, 1.99):
                fuse(body, bolt(su * (2.08 if style == 'enamel' else 2.06), v, face, style, .17 if style == 'enamel' else .14))
    # Cable gland, strain relief and lead: turned about the vertical, then bent back to the wall.
    path, radii, tiles = [], [], []

    def add(v, r, tile):
        path.append((0, v, -.31))
        radii.append(r)
        tiles.append(tile)
    for v, r, tile in ((2.95, .54, STEEL), (3.17, .54, STEEL), (3.21, .525, STEEL), (3.235, .49, STEEL),
                       (3.235, .40, RUBBER), (3.40, .385, RUBBER), *[(3.40 + .15 * sin(a), .235 + .15 * cos(a), RUBBER) for a in (.26, .52, .79, 1.05, 1.31, pi / 2)],
                       (3.55, .14, RUBBER), (3.60, .14, RUBBER)):
        add(v, r, tile)
    bend, centre = 14, (3.60, -.66)
    for j in range(1, bend + 1):
        a = j / bend * pi / 2
        path.append((0, centre[0] + .35 * sin(a), centre[1] + .35 * cos(a)))
        radii.append(.14)
        tiles.append(RUBBER)
    for d, r, tile in ((-.92, .14, STEEL), (-.92, .22, STEEL), (-.95, .25, STEEL), (-1.02, .25, STEEL),
                       (-1.05, .22, STEEL), (-1.05, .14, RUBBER), (-1.2, .14, RUBBER)):
        path.append((0, 3.95, d))
        radii.append(r)
        tiles.append(tile)
    fuse(body, sweep(path, radii, tiles, 32))
    return body


def button_cap(style):
    """The moving push cap: a smooth dome with its word cut in. It slides inside the 1.40 bezel."""
    r, edge = 1.36, .30
    side = [(r - edge * (1 - cos(a)), .30 + edge * sin(a), RED) for a in [j / 7 * 1.32 for j in range(8)]]
    r1, d1, _ = side[-1]
    dome = [(r1 * (1 - j / 5), .69 - (.69 - d1) * (1 - j / 5) ** 2, RED) for j in range(1, 5)] + [(.03, .69, RED)]
    cap = lathe(0, 0, [(r - .06, 0, RED), (r - .02, .02, RED), (r, .06, RED)] + side + dome, 72)
    curve = bpy.data.curves.new('word', 'FONT')
    curve.body, curve.align_x, curve.align_y = 'PRESS', 'CENTER', 'CENTER'
    curve.size, curve.extrude, curve.resolution_u, curve.space_character, curve.offset = .52, .2, 9, 1.08, .008
    word = bpy.data.objects.new('word', curve)
    bpy.context.scene.collection.objects.link(word)
    word.rotation_euler, word.location = (pi / 2, 0, 0), (0, -(.60 + .2), 0)
    bpy.context.view_layer.update()
    mesh = bpy.data.meshes.new_from_object(word.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    mesh.transform(word.matrix_world)
    bpy.data.objects.remove(word)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.0005)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    letters = solid([(v.co.x, v.co.z, -v.co.y) for v in bm.verts], [[v.index for v in f.verts] for f in bm.faces], [RUBBER] * len(bm.faces))
    bm.free()
    cut(cap, letters)
    return cap


FAMILIES = {'button': button, 'button_cap': button_cap}
# Parts shared by all four districts have one file.
SHARED = {'button_cap', 'cctv_lens', 'servo_rotor', 'key', 'key_idle', 'key_wide'}


def main():
    # Each family group lives in its own file beside this one and adds to FAMILIES.
    import importlib
    sys.modules['Seamless'] = sys.modules['__main__']
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    for file in sorted(Path(__file__).resolve().parent.glob('Seamless_*.py')):
        try:
            FAMILIES.update(importlib.import_module(file.stem).FAMILIES)
        except Exception as error:
            print('SKIPPED', file.stem, repr(error))
    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    out = Path(args[args.index('--out') + 1] if '--out' in args else 'Exports/CircuitSeamless').resolve()
    only = args[args.index('--only') + 1].split(',') if '--only' in args else list(FAMILIES)
    for name in only:
        for style in ['enamel'] if name in SHARED else STYLES:
            reset()
            plate.clear()
            suffix = '' if style == 'enamel' else '_' + style
            report = finish(FAMILIES[name](style), out / f'{name}{suffix}.fbx', style)
            report['plate'] = dict(plate)
            (out / f'{name}{suffix}.json').write_text(json.dumps(report))
            print('BUILT', name + suffix, json.dumps(report))


if __name__ == '__main__':
    main()
