"""Rebuild the CCTV ball optic using Blender's bundled Python (no editor session).
Keep the authored FBX node, transform, enamel material and import settings intact.
"""
from importlib import reload
from math import asin, cos, pi, sin
from tempfile import TemporaryDirectory
from pathlib import Path
import sys

import numpy as np

sys.path.insert(0, str(Path(sys.prefix).parent / 'scripts/addons_core/io_scene_fbx'))
import encode_bin
import fbx2json

asset = Path(__file__).resolve().parents[2] / 'circuit/Assets/circuit/field/cctv_lens.fbx'
shell, version = fbx2json.parse(str(asset))
radius = .98
sides = 48
points, faces, uv = [], [], []

# A continuous ball around the local origin. The authored FBX maps -Y to game +X.
# Sample the same enamel atlas as the mount. Build the iris on the ball itself,
# so rolling or panning never exposes the edge of a separate lens plate.
def ring(angle):
    indices = []
    for i in range(1 if angle in (0, pi) else sides):
        t = 2 * pi * i / sides
        indices.append(len(points))
        points.append((sin(angle) * cos(t), -cos(angle), sin(angle) * sin(t)))
    return indices


def triangle(a, b, c, paint):
    if len({a, b, c}) != 3:
        return
    faces.append((a, b, c))
    for idx in (a, b, c):
        x, y, z = points[idx]
        uv.append(((paint % 4 + .50 + .32 * x) / 4, (paint // 4 + .50 + .32 * z) / 4))


# Outer radius of each band, from the pupil through coated glass, machined
# retaining rings and the rubber gasket. Reflections stay fixed to the eye.
bands = [(.11, 9), (.17, 9), (.23, 9), (.29, 9), (.32, 7), (.39, 7),
         (.42, 10), (.46, 8), (.49, 9), (.55, 1), (.58, 4), (.65, 14),
         (.68, 1), (.71, 6)]
profile = [(asin(r / radius), paint) for r, paint in bands]
profile += [(pi * i / 32, 14 if i == 17 else 6) for i in range(9, 33)]
inner = ring(0)
for band, (angle, material) in enumerate(profile):
    outer = ring(angle)
    for i in range(sides):
        paint = material
        if (band == 1 and 15 <= i <= 19) or (band == 2 and 16 <= i <= 18):
            paint = 15
        elif band == 3 and i in (38, 39):
            paint = 10
        elif band == 5 and i % 4 == 0:
            paint = 8
        a, b = inner[i % len(inner)], inner[(i + 1) % len(inner)]
        c, d = outer[i % len(outer)], outer[(i + 1) % len(outer)]
        triangle(a, c, d, paint)
        triangle(a, d, b, paint)
    inner = outer

# FBX edges point to the first polygon corner that uses each undirected edge.
edges = {}
indices = []
for tri in faces:
    for a, b in zip(tri, tri[1:] + tri[:1]):
        edges.setdefault(tuple(sorted((a, b))), []).append(len(indices))
        indices.append(a)
assert all(len(uses) == 2 for uses in edges.values())
assert len(points) - len(edges) + len(faces) == 2
xyz = np.array(points) * radius
a, b, c = xyz[np.array(faces)].transpose(1, 0, 2)
assert (np.sum(np.cross(b - a, c - a) * a, axis=1) > 0).all()
assert np.allclose(xyz.min(axis=0), -radius) and np.allclose(xyz.max(axis=0), radius)
data = {
    b'Vertices': xyz.ravel(),
    b'PolygonVertexIndex': [~i if k % 3 == 2 else i for k, i in enumerate(indices)],
    b'Edges': [uses[0] for uses in edges.values()],
    b'Normals': np.array(points).ravel(),
    b'NormalsIndex': indices,
    b'UV': np.array(uv).ravel(),
    b'UVIndex': range(len(indices)),
}

# Copy only the existing file structure. Replace all topology and corner data.
methods = dict(S='string', R='bytes', I='int32', L='int64', D='float64', F='float32',
               Y='int16', B='bool', C='char', i='int32_array', d='float64_array', f='float32_array')


def rebuild(node):
    out = encode_bin.FBXElem(node.id)
    for code, value in zip(node.props_type, node.props):
        if node.id in data:
            value = data.pop(node.id)
        if chr(code) in 'idf':
            value = np.asarray(value, dtype=chr(code))
        getattr(out, 'add_' + methods[chr(code)])(value)
    out.elems = [rebuild(child) for child in node.elems]
    return out


result = rebuild(shell)
assert not data
with TemporaryDirectory() as folder:
    stage = Path(folder) / asset.name
    encode_bin.write(str(stage), result, version)
    # The standalone reader initializes its FBX version only once per module.
    checked, revision = reload(fbx2json).parse(str(stage))
    assert revision == version and len(checked.elems) == len(shell.elems)
    asset.write_bytes(stage.read_bytes())
print(f'{asset.name}: {len(points)} vertices, {len(faces)} triangles, closed radius {radius}')
