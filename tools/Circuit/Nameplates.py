"""Model a nameplate into every Circuit casing and door fitting, in all four district variants.

    blender -b --factory-startup --python tools/Circuit/Nameplates.py -- [--out DIR] [--only name,name]

Run from the Buildkit root. Sources are the meshes at BASE (read through git), so a second run
gives the same result. After a mesh generator is re-run, commit its output and move BASE to it.

Each plate is a thin rim around a slightly recessed dark face taken from the variant's atlas.
Engraved names, badges and vent rows under a plate are removed. Where a face is full, its features
shrink about the centre (never moved, so live readouts and attachments stay centred).
"""
import json, subprocess, sys, tempfile
from math import sin
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

BASE = '6bd7f84'
FIELD = 'circuit/Assets/circuit/field'
SUFFIXES = ('', '_residential', '_commercial', '_underground')

# name: (centre z, outer width, outer height). All plates are centred across the face.
PLATES = {
    'button': (-1.81, 3.44, .93), 'chip': (2.3, 5.6, 1.1), 'constant': (2.55, 5.8, 1.1),
    'gate': (-3.16, 7.4, 1.15), 'gps': (2.4, 5.2, 1.1), 'gyroscope': (2.6, 6.2, 1.1),
    'keypad': (-4.56, 4.8, .7), 'latch': (2.74, 4.6, 1.05), 'magnet': (-4.6, 7.6, 1.2),
    'microphone': (-3.36, 3.4, 1.1), 'notifier': (-2.02, 6.0, 1.9), 'numpad': (1.82, 6.6, 1.05),
    'pod': (1.82, 6.6, 1.05), 'radio': (2.12, 5.8, 1.15), 'ranger': (2.16, 4.8, 1.15),
    'servo': (-4.25, 6.8, 1.2), 'sound_emitter': (-3.55, 5.5, 1.1), 'speedometer': (2.9, 8.5, 1.2),
    'target_finder': (2.4, 4.4, .85), 'weight': (2.22, 5.4, 1.2),
    'lamp': (-3.45, 4.4, .85), 'indicator': (-2.12, 3.2, .7), 'plug': (-2.35, 3.4, .75),
    'socket': (-2.35, 3.4, .75), 'forcer': (-3.35, 4.6, .85), 'hydraulic': (-1.52, 2.6, .62),
    'vector_thruster': (-2.35, 3.4, .75),
    'door_key': (2.04, 3.0, 1.0), 'door_key_reverse': (2.04, 3.0, 1.0), 'door_key_base': (2.04, 3.0, 1.0),
    'door_smart': (1.8, 3.2, .8), 'door_smart_reverse': (1.8, 3.2, .8), 'door_smart_base': (1.8, 3.2, .8),
    'door_keypad': (1.83, 3.2, .75), 'door_keypad_reverse': (1.83, 3.2, .75),
    'door_keypad_base': (1.83, 3.2, .75), 'door_handle': (-1.95, 2.2, .8),
    'cctv': (-2.11, 3.77, .74), 'hoverball': (1.41, 3.4, .9), 'monitor': (-11.42, 10, .56),
}
# Plates which are not on the mesh's centre line.
CENTRE_X = {'door_handle': -1.7}
# Plates with a shallow rim, where a full one would push out the model's bounds.
FLAT = {'monitor', 'hoverball'}
# Full faces: features shrink until they clear the plate.
SHRINK = {'lamp', 'indicator', 'plug', 'socket', 'forcer', 'hydraulic', 'vector_thruster'}
# Outward distance of the casing, used to tell raised parts from the casing itself.
# Each plate's height is then measured from the surface actually under it.
CASING = dict(
    button=.41, chip=.512, constant=.62, forcer=-1.62, gate=.81, gps=.62, gyroscope=.62,
    hydraulic=-4.88, indicator=-.28, keypad=.58, lamp=-.65, latch=.64, magnet=-.07, microphone=.14,
    notifier=.14, numpad=.53, pod=.53, radio=.62, ranger=.8, servo=.27, socket=-.18, plug=-1.15,
    sound_emitter=.14, speedometer=.62, target_finder=.8, vector_thruster=-4.3, weight=2.17,
    door_handle=.58, door_key=.58, door_smart=.58, door_keypad=.58,
    cctv=99, hoverball=3.41, monitor=.68)
# Meshes whose atlas tile 5 is lettering (on the others it is a lens glint).
LETTERED = {'chip', 'constant', 'gps', 'gyroscope', 'keypad', 'microphone', 'notifier', 'numpad',
    'pod', 'radio', 'servo', 'sound_emitter', 'speedometer', 'weight'} | {n for n in PLATES if n.startswith('door_')}


def islands(bm):
    seen, result = set(), []
    for start in bm.verts:
        if start in seen:
            continue
        stack, piece = [start], []
        seen.add(start)
        while stack:
            v = stack.pop()
            piece.append(v)
            for e in v.link_edges:
                other = e.other_vert(v)
                if other not in seen:
                    seen.add(other)
                    stack.append(other)
        result.append(piece)
    return result


def tile(piece, layer):
    counts = {}
    for face in {f for v in piece for f in v.link_faces}:
        u = sum(l[layer].uv.x for l in face.loops) / len(face.loops)
        v = sum(l[layer].uv.y for l in face.loops) / len(face.loops)
        k = int(v * 4) * 4 + int(u * 4)
        counts[k] = counts.get(k, 0) + 1
    return max(counts, key=counts.get)


def build(source, target, name, seat=None):
    """Without a seat, only measure the lowest and highest surface under the plate."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(source), use_anim=False)
    ob = next(o for o in bpy.context.scene.objects if o.type == 'MESH')
    world, local = ob.matrix_world.copy(), ob.matrix_world.inverted()
    mesh = ob.data
    enamel = next(i for i, m in enumerate(mesh.materials) if m.name.startswith('enamel'))
    bm = bmesh.new()
    bm.from_mesh(mesh)
    layer = bm.loops.layers.uv.active
    # World space: x across, -y outward, z up.
    for v in bm.verts:
        v.co = world @ v.co
    before = [(min(v.co[a] for v in bm.verts), max(v.co[a] for v in bm.verts)) for a in range(3)]

    cz, width, height = PLATES[name]
    casing = CASING[name.replace('_reverse', '').replace('_base', '')]
    low, high = cz - height / 2, cz + height / 2
    half_x = (before[0][1] - before[0][0]) / 2
    half_z = (before[2][1] - before[2][0]) / 2
    mid_x = CENTRE_X.get(name, 0 if name.startswith('door_') else (before[0][0] + before[0][1]) / 2)

    doomed, features = [], []
    for piece in islands(bm):
        box = [(min(v.co[a] for v in piece), max(v.co[a] for v in piece)) for a in range(3)]
        front = -box[1][0]
        size_x, size_z = box[0][1] - box[0][0], box[2][1] - box[2][0]
        if name in LETTERED and tile(piece, layer) == 5:
            doomed += piece
            continue
        # A badge, vent or engraving lying under the plate.
        if (name not in SHRINK and front > casing - .02 and size_x <= width + .5 and size_z <= height + .35
                and box[0][0] >= mid_x - width / 2 - .25 and box[0][1] <= mid_x + width / 2 + .25
                and box[2][0] >= low - .2 and box[2][1] <= high + .2):
            doomed += piece
            continue
        if name in SHRINK and front > casing + .03:
            centre_x = (box[0][0] + box[0][1]) / 2 - mid_x
            centre_z = (box[2][0] + box[2][1]) / 2
            corner = abs(centre_x) > half_x - .8 and abs(centre_z) > half_z - .8
            edge = abs(centre_x) > half_x * .72 and size_x < half_x * .3 and front < casing + .15
            casing_shell = size_x > 2 * half_x * .88 and front < casing + .15
            if not (corner or edge or casing_shell):
                features.append(piece)

    scale = 1.0
    if features:
        reach = -min(v.co.z for piece in features for v in piece)
        room = -(high + .06)
        if reach > room:
            scale = room / reach
            for piece in features:
                for v in piece:
                    v.co.x = mid_x + (v.co.x - mid_x) * scale
                    v.co.z *= scale
    if doomed:
        bmesh.ops.delete(bm, geom=doomed, context='VERTS')

    if seat is None:
        tree = BVHTree.FromBMesh(bm)
        hits = []
        for i in range(41):
            for j in range(11):
                point = (mid_x + (i / 40 - .5) * (width - .06), -50, cz + (j / 10 - .5) * (height - .06))
                hit = tree.ray_cast(Vector(point), Vector((0, 1, 0)))[0]
                if hit is not None:
                    hits.append(-hit.y)
        bm.free()
        return min(hits), max(hits)
    floor, casing = seat

    def face(verts, slot):
        f = bm.faces.new(verts)
        f.material_index = enamel
        for loop in f.loops:
            x, y, z = loop.vert.co
            loop[layer].uv = ((slot % 4 + .5 + .37 * sin(.87 * x + .54 * y)) / 4,
                              (slot // 4 + .5 + .36 * sin(.75 * z - .62 * y)) / 4)

    def ring(inset, out):
        w, h, cut = width / 2 - inset, height / 2 - inset, max(.02, .14 - inset)
        outline = ((w, h - cut), (w - cut, h), (-w + cut, h), (-w, h - cut),
                   (-w, -h + cut), (-w + cut, -h), (w - cut, -h), (w, -h + cut))
        return [bm.verts.new((mid_x + u, -out, cz + v)) for u, v in outline]

    # Outward profile: buried back, side wall, chamfer, rim, inner wall, recessed face.
    lip, face_at = (.045, .02) if name in FLAT else (.125, .06)
    profile = [(0, floor - .063, 1), (0, casing + lip * .72, 1), (.035, casing + lip, 4),
               (.1, casing + lip, 4), (.115, casing + face_at, 1)]
    rings = [ring(inset, out) for inset, out, _ in profile]
    face(list(reversed(rings[0])), 1)
    for (lower, upper), (_, _, slot) in zip(zip(rings, rings[1:]), profile[1:]):
        for i in range(8):
            face((lower[i - 1], lower[i], upper[i], upper[i - 1]), slot)
    face(rings[-1], 9)
    bm.normal_update()

    after = [(min(v.co[a] for v in bm.verts), max(v.co[a] for v in bm.verts)) for a in range(3)]
    for v in bm.verts:
        v.co = local @ v.co
    bm.to_mesh(mesh)
    bm.free()
    for o in bpy.context.scene.objects:
        o.select_set(o == ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.export_scene.fbx(filepath=str(target), use_selection=True, axis_forward='-Y', axis_up='Z',
                             bake_anim=False, use_custom_props=False, mesh_smooth_type='OFF')
    growth = max(abs(a - b) for left, right in zip(before, after) for a, b in zip(left, right))
    return dict(x=round(casing + face_at, 3), gap=round(casing - floor, 3), y=round(mid_x, 3), z=cz, width=round(width - .23, 3),
                height=round(height - .23, 3), scale=round(scale, 3), removed=len(doomed),
                bounds_change=round(growth, 3))


def main():
    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    out = Path(args[args.index('--out') + 1] if '--out' in args else FIELD).resolve()
    only = args[args.index('--only') + 1].split(',') if '--only' in args else list(PLATES)
    out.mkdir(parents=True, exist_ok=True)
    table = {}
    with tempfile.TemporaryDirectory() as work:
        for name in only:
            for suffix in SUFFIXES:
                file = f'{name}{suffix}.fbx'
                source = Path(work) / file
                source.write_bytes(subprocess.check_output(['git', 'show', f'{BASE}:{FIELD}/{file}']))
            # One depth for all four districts, so one table row serves them.
            seats = [build(Path(work) / f'{name}{suffix}.fbx', None, name) for suffix in SUFFIXES]
            seat = min(low for low, _ in seats), max(high for _, high in seats)
            for suffix in SUFFIXES:
                file = f'{name}{suffix}.fbx'
                table[name + suffix] = build(Path(work) / file, out / file, name, seat)
    for name in only:
        print('PLATE', name, json.dumps(table[name]), 'changes',
              [table[name + s]['bounds_change'] for s in SUFFIXES])


if __name__ == '__main__':
    main()
