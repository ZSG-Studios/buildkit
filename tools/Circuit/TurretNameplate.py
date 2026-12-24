"""Model a recessed nameplate into the fixed base of the Kestrel turret (the separate circuit_turret project).

    blender -b --factory-startup --python tools/Circuit/TurretNameplate.py -- ORIGINAL.fbx OUT.fbx

Run from the Buildkit root, always on the original base. The standard 3.2 x 1.0 plate and its
thin steel frame are sunk into the sloped front of the collar. The frame's corners sit flush with the curve;
the middle lies a little below it. Everything else keeps its triangles, normals and texture coordinates,
so the collar's own paint and wear run right up to the frame and on over the edge of the pocket.
"""
import json, sys
from math import atan2, cos, degrees, pi, sin
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform

sys.path.insert(0, str(Path(__file__).resolve().parent))
import Seamless
from Seamless import combine, inset, loft, outline, shade

IRON, RUBBER, STEEL = 0, 1, 4
# The collar's profile as (radius, height). The plate lies in its middle, steep part.
FOOT, LOW, HIGH = (9.73, .79), (8.93, 1.27), (7.84, 2.49)
WIDTH, HEIGHT, FRAME, DEEP = 3.2, 1.0, .07, .06

slope = Vector((0, LOW[0] - HIGH[0], HIGH[1] - LOW[1])).normalized()
out = Vector((0, -slope.z, slope.y))
middle = Vector((0, -(LOW[0] + HIGH[0]) / 2, (LOW[1] + HIGH[1]) / 2))


def divided(points, step=.24):
    """Extra points on long sides, so borrowed texture bends along with the round foot."""
    result = []
    for i, p in enumerate(points):
        p, q = Vector(p), Vector(points[(i + 1) % len(points)])
        n = max(1, round((q - p).length / step))
        result += [tuple(p.lerp(q, j / n)) for j in range(n)]
    return result


def collar(tree, u, v):
    """How far the collar's surface lies out of the plate's plane at a point of the plate."""
    at = tree.ray_cast(middle + Vector((u, 0, 0)) + slope * v + out * 3, -out)[0]
    return (at - middle).dot(out)


def ring(grow, r):
    return divided(outline(WIDTH + 2 * grow, HEIGHT + 2 * grow, ('round', r), 5), .12)


def level(tree):
    """The frame's height: its raised edge just under the lowest point of the collar around it."""
    return min(collar(tree, *p) for p in ring(FRAME, .13)) - .022


def pocket(tree, top):
    """The solid to take out of the collar, down to the plate, with the frame as a step in its side."""
    body = loft([(ring(0, .06), top - DEEP), (ring(0, .06), top - .015), (ring(.015, .075), top),
                 (ring(FRAME - .02, .11), top), (ring(FRAME, .13), top + .02), (ring(FRAME, .13), .5), (ring(FRAME, .13), 1)],
                [RUBBER, RUBBER, STEEL, STEEL, STEEL, IRON, IRON, IRON])
    # One step of the side follows the collar's surface, so the paint folds over at the edge. It stays
    # just clear of the surface, because touching faces leave slivers when cut.
    for vertex in body.data.vertices:
        if abs(vertex.co.y + .5) < .001:
            vertex.co.y = -collar(tree, vertex.co.x, vertex.co.z) - .006
    return body


def source(tree, tile, u, v, d):
    """The place on the original base whose finish a point of the plate takes, in Blender axes."""
    if tile == RUBBER:
        # The underside; depth shifts sideways, so the short walls keep some texture too.
        return Vector((u + d * 1.3, v + d * .8, 0))
    if tile == STEEL:
        # The top of the front right foundation nut, clear of its rubber cap.
        a = -pi / 4
        return Vector((10.49 * cos(a) + u * .15, 10.49 * sin(a) + .53 + v * .15, 1.0515))
    # The pocket's side: the collar's paint folded over the edge, as far in as the side is deep.
    down = max(0, collar(tree, u, v) - d)
    w, h = WIDTH / 2 + FRAME - .13, HEIGHT / 2 + FRAME - .13
    away = Vector((u - max(-w, min(w, u)), v - max(-h, min(h, v)))).normalized() * down
    u, v = u + away.x, v + away.y
    return middle + Vector((u, 0, 0)) + slope * v + out * collar(tree, u, v)


class Atlas:
    """Looks texture coordinates up on the original, one connected chart at a time."""

    def __init__(self, mesh):
        self.mesh, self.uv = mesh, mesh.uv_layers.active.data
        self.points = [v.co.copy() for v in mesh.vertices]
        corner, parent = {}, list(range(len(mesh.polygons)))

        def find(i):
            while parent[i] != i:
                parent[i] = parent[parent[i]]
                i = parent[i]
            return i
        for f in mesh.polygons:
            for loop in f.loop_indices:
                key = (mesh.loops[loop].vertex_index, round(self.uv[loop].uv.x, 5), round(self.uv[loop].uv.y, 5))
                if key in corner:
                    parent[find(f.index)] = find(corner[key])
                corner[key] = f.index
        self.chart = [find(i) for i in range(len(parent))]
        self.trees = {}

    def tree(self, key):
        if key not in self.trees:
            faces = [f.index for f in self.mesh.polygons if (f.material_index if key[0] == 'material' else self.chart[f.index]) == key[1]]
            self.trees[key] = faces, BVHTree.FromPolygons(self.points, [list(self.mesh.polygons[i].vertices) for i in faces])
        return self.trees[key]

    def nearest(self, point, key):
        faces, tree = self.tree(key)
        at, _, index, gap = tree.find_nearest(point)
        return faces[index], at, gap

    def at(self, face, point):
        f = self.mesh.polygons[face]
        a, b, c = (self.points[i] for i in f.vertices)
        return barycentric_transform(point, a, b, c, *(self.uv[i].uv.to_3d() for i in f.loop_indices)).to_2d()


def main():
    original, target = (Path(p).resolve() for p in sys.argv[sys.argv.index('--') + 1:][:2])
    Seamless.reset()
    bpy.ops.import_scene.fbx(filepath=str(original), use_manual_orientation=True, axis_forward='-Y', axis_up='Z')
    base = next(o for o in bpy.context.scene.objects if o.type == 'MESH')
    base.data.transform(base.matrix_world)
    base.matrix_world = Matrix()
    before = base.data.copy()
    names = [m.name for m in base.data.materials]
    slots = {IRON: names.index('ct_base_iron'), RUBBER: names.index('ct_base_rubber'), STEEL: names.index('ct_base_steel')}
    atlas, old_tree = Atlas(before), BVHTree.FromPolygons([v.co for v in before.vertices], [list(f.vertices) for f in before.polygons])
    old_normals = [n.vector.copy() for n in before.corner_normals]

    top = level(old_tree)
    boss = pocket(old_tree, top)
    # Shade and map the pocket on its own, in its flat frame, then lean it back into the collar.
    bm = bmesh.new()
    bm.from_mesh(boss.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=.0004)
    bmesh.ops.triangulate(bm, faces=bm.faces, quad_method='BEAUTY', ngon_method='BEAUTY')
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        e.smooth = e.calc_face_angle(0) < .66
    bm.to_mesh(boss.data)
    bm.free()
    shade(boss)
    place = Matrix((( 1, 0, 0, 0), (0, -out.y, slope.y, 0), (0, -out.z, slope.z, 0), (0, 0, 0, 1)))
    place = Matrix.Translation(middle) @ place
    layer = boss.data.uv_layers.new(name='Atlas')
    wide = 0
    for f in boss.data.polygons:
        tile = f.material_index
        corners = [boss.data.vertices[i].co for i in f.vertices]
        flat = [(p.x, p.z, -p.y) for p in corners]
        centre = [sum(c) / 3 for c in zip(*flat)]
        face, _, gap = atlas.nearest(source(old_tree, tile, *centre), ('material', slots[tile]))
        if f.normal.y < .99:
            wide = max(wide, gap)
        for loop, p in zip(f.loop_indices, flat):
            hit, at, _ = atlas.nearest(source(old_tree, tile, *p), ('chart', atlas.chart[face]))
            layer.data[loop].uv = atlas.at(hit, at)
    print('SOURCE furthest', round(wide, 4))
    # Clearing the materials also resets every face to the first one, so the numbers go in last.
    numbers = [slots[f.material_index] for f in boss.data.polygons]
    boss.data.materials.clear()
    for m in base.data.materials:
        boss.data.materials.append(m)
    boss.data.polygons.foreach_set('material_index', numbers)
    # The collar keeps the inside of this solid's surface, so it all faces the other way.
    boss_normals = [-(place.to_3x3() @ n.vector) for n in boss.data.corner_normals]
    boss.data.transform(place)
    pad_mesh = boss.data.copy()
    pad_tree = BVHTree.FromPolygons([v.co for v in pad_mesh.vertices], [list(f.vertices)[::-1] for f in pad_mesh.polygons])

    combine(base, boss, 'DIFFERENCE')
    mesh = base.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    # Weld only what the cut left at the pocket; the rest of the base stays as it was.
    old = {tuple(round(c, 4) for c in v.co) for v in before.vertices}
    fresh = [v for v in bm.verts if tuple(round(c, 4) for c in v.co) not in old]
    bmesh.ops.remove_doubles(bm, verts=fresh, dist=.0015)
    bmesh.ops.dissolve_degenerate(bm, edges=list({e for v in fresh if v.is_valid for e in v.link_edges}), dist=.0005)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(mesh)
    bm.free()

    # Each face lies on exactly one face of the collar or the pad: take normals and texture from it.
    normals, uv, new, stray = [None] * len(mesh.loops), mesh.uv_layers['Atlas'].data, 0, 0
    for f in mesh.polygons:
        best = None
        for tree, m, ns, is_pad in ((old_tree, before, old_normals, False), (pad_tree, pad_mesh, boss_normals, True)):
            for at, n, index, gap in tree.find_nearest_range(f.center, .002):
                score = gap + (1 - n.dot(f.normal)) * .05
                if best is None or score < best[0]:
                    best = score, m, ns, index, is_pad
        if best is None or best[0] > .002:
            stray += 1
            normals_here = [f.normal] * 3
        _, m, ns, index, is_pad = best
        g = m.polygons[index]
        new += is_pad
        a, b, c = (m.vertices[i].co for i in g.vertices)
        for loop in f.loop_indices:
            p = mesh.vertices[mesh.loops[loop].vertex_index].co
            normals[loop] = barycentric_transform(p, a, b, c, *(ns[i] for i in g.loop_indices)).normalized()
            uv[loop].uv = barycentric_transform(p, a, b, c, *(m.uv_layers['Atlas'].data[i].uv.to_3d() for i in g.loop_indices)).to_2d()
        f.material_index = g.material_index
    for f in mesh.polygons:
        f.use_smooth = True
    mesh.normals_split_custom_set(normals)
    base.name = mesh.name = 'base'
    # The renamed import keeps the material names the model file remaps.
    assert [m.name for m in mesh.materials] == names, [m.name for m in mesh.materials]
    for o in bpy.context.scene.objects:
        o.select_set(o == base)
    bpy.context.view_layer.objects.active = base
    target.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=str(target), use_selection=True, axis_forward='-Y', axis_up='Z', apply_unit_scale=False,
                             bake_anim=False, use_triangles=True)
    face = middle + out * (top - DEEP)
    # Engine axes: x forward is Blender's -y, y left is Blender's x.
    report = dict(centre=[round(-face.y, 4), round(face.x, 4), round(face.z, 4)], width=WIDTH, height=HEIGHT,
                  normal=[round(-out.y, 4), 0, round(out.z, 4)], up=[round(-slope.y, 4), 0, round(slope.z, 4)],
                  pitch=round(degrees(atan2(out.z, -out.y)), 3), triangles=len(mesh.polygons), added=len(mesh.polygons) - len(before.polygons),
                  pad_faces=new, stray=stray,
                  frame_below_collar={n: round(collar(old_tree, *p) - top - .02, 3) for n, p in dict(
                      top=(0, HEIGHT / 2 + FRAME), bottom=(0, -HEIGHT / 2 - FRAME), end=(WIDTH / 2 + FRAME, 0),
                      high_corner=(WIDTH / 2, HEIGHT / 2), low_corner=(WIDTH / 2, -HEIGHT / 2)).items()})
    target.with_suffix('.json').write_text(json.dumps(report, indent=1))
    print('TURRET', json.dumps(report))


if __name__ == '__main__':
    main()
