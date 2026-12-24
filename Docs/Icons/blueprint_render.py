"""Blueprint's cover art: a small crate build, an arrow, and the same build again as a glowing copy on a grid.

blender --background --python Docs/Icons/blueprint_render.py
"""
import os

here = os.path.dirname(os.path.abspath(__file__))
exec(open(os.path.join(here, "cover_scene.py"), encoding="utf-8").read())

SIZE = (2400, 1466)                      # at least 2048 wide, in the shared shape
setup()


def build(x, **materials):
    """Two crates side by side and one on top, the same for the original and the copy."""
    crate((x - 1.14, 0, 1.0), 2.0, 4, **materials)
    crate((x + 1.14, 0.1, 1.0), 2.0, -6, **materials)
    crate((x - 0.05, 0.05, 2.9), 1.8, 18, **materials)


build(-3.25)
build(3.25,
      wood=paint((0.07, 0.34, 0.78), 0.4, glow=0.22),
      frame=paint((0.30, 0.68, 0.95), 0.35, glow=0.22),
      iron=paint((0.62, 0.86, 1.00), 0.35, glow=0.18))

# The grid the copy stands on: real bars, so the cover still has no floor of its own.
line = paint((0.30, 0.75, 1.00), 0.4, glow=0.45)
for i in range(7):
    block((3.25 - 2.7 + i * 0.9, 0, -0.06), (0.05, 3.6, 0.05), line, 0.0)
for i in range(5):
    block((3.25, -1.8 + i * 0.9, -0.06), (5.45, 0.05, 0.05), line, 0.0)


def arrow(x, z, mat):
    """A thick flat arrow pointing right, facing the front."""
    outline = [(-0.95, -0.28), (0.1, -0.28), (0.1, -0.7), (0.95, 0.0), (0.1, 0.7), (0.1, 0.28), (-0.95, 0.28)]
    bm = bmesh.new()
    face = bm.faces.new([bm.verts.new((px, -0.2, pz)) for px, pz in outline])
    pushed = bmesh.ops.extrude_face_region(bm, geom=[face])
    bmesh.ops.translate(bm, vec=(0, 0.4, 0), verts=[v for v in pushed["geom"] if isinstance(v, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    data = bpy.data.meshes.new("arrow")
    bm.to_mesh(data)
    bm.free()
    data.materials.append(mat)
    o = bpy.data.objects.new("arrow", data)
    bpy.context.scene.collection.objects.link(o)
    o.location = (x, 0, z)
    soft = o.modifiers.new("bevel", "BEVEL")
    soft.width, soft.segments = 0.06, 3


arrow(0.0, 1.5, paint((1.00, 0.72, 0.18), 0.45))
render(os.path.join(here, "source", "blueprint.png"))
