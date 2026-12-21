"""Build the authored Access camera tablet with Blender in the Buildkit root."""
from pathlib import Path
import math
import bpy


root = Path(__file__).resolve().parents[2]
field = root / 'access/Assets/access/field'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
palette = '25282A 0C0E10 BDC8CE 72808B E1E6E8 EBF4F6 3A3F43 586067 136979 031519 3EE9FC A6F7FF 4BEAFF A9B2B9 737F86 FFFFFF'.split()
roughness = [188,211,94,116,65,140,162,117,104,40,80,76,93,84,116,94]
metalness = [26,0,193,3,214,0,18,12,28,19,0,0,0,214,201,0]

mats = []
parts = []
for i, rgb in enumerate(palette):
    m = bpy.data.materials.new(str(i))
    m.use_nodes = True
    shader = m.node_tree.nodes.get("Principled BSDF")
    shader.inputs['Base Color'].default_value = tuple((int(rgb[j:j+2],16)/255)**2.2 for j in (0,2,4))+(1,)
    shader.inputs['Roughness'].default_value = roughness[i]/255
    shader.inputs['Metallic'].default_value = metalness[i]/255
    mats.append(m)

def surface(i, bevel=0):
    obj = bpy.context.object
    obj.data.materials.append(mats[i])
    if bevel:
        mod = obj.modifiers.new('Rolled edge','BEVEL')
        mod.width = bevel
        mod.segments = 3 if bevel >= .07 else 1
        obj.modifiers.new('Normals','WEIGHTED_NORMAL')
    parts.append(obj)
    return obj

def box(x,y,z,w,h,d,i,b=.06):
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x,y,z+d/2))
    obj = bpy.context.object
    obj.dimensions = (w,h,d)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return surface(i,min(b,.45*min(w,h,d)))

def cap(x,y,z,r,d,i):
    bpy.ops.mesh.primitive_cylinder_add(vertices=48 if r>.25 else 16, radius=r, depth=d, location=(x,y,z+d/2))
    return surface(i,min(.052,d*.23))

def export(name, dims):
    bpy.context.view_layer.update()
    dep=bpy.context.evaluated_depsgraph_get()
    pts=[]; tris=[]; uv=[]; normals=[]
    for o in parts:
        obj=o.evaluated_get(dep)
        mesh=obj.data
        mesh.calc_loop_triangles()
        idx=int(mesh.materials[0].name)
        start=len(pts)
        verts=[obj.matrix_world@v.co for v in mesh.vertices]
        pts.extend((-v.x,v.z,v.y) for v in verts)
        nm=obj.matrix_world.to_3x3().inverted_safe().transposed()
        for tri in mesh.loop_triangles:
            tris.append(tuple(start+j for j in tri.vertices))
            for loop in tri.loops:
                p=verts[mesh.loops[loop].vertex_index]
                n=(nm@mesh.corner_normals[loop].vector).normalized()
                normals.append((-n.x,n.z,n.y))
                uv.append(((idx%4+.5+.37*math.sin(p.x*.81+p.z*.43))/4,
                           (idx//4+.5+.37*math.sin(p.y*.8-p.z*.69))/4))
    d,w,h=dims
    for coords,lo,hi in zip(zip(*pts),(-w/2,-d/2,-h/2),(w/2,d/2,h/2)):
        assert max(abs(min(coords)-lo),abs(max(coords)-hi))<.0001,(name,min(coords),max(coords))
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(pts,[],tris)
    mesh.update()
    mesh.materials.append(bpy.data.materials.get('enamel') or bpy.data.materials.new('enamel'))
    for poly in mesh.polygons:
        poly.use_smooth=True
    mesh.normals_split_custom_set(normals)
    uvmap=mesh.uv_layers.new()
    for item,coord in zip(uvmap.data,uv):
        item.uv=coord
    output=bpy.data.objects.new(name,mesh)
    scene.collection.objects.link(output)
    bpy.ops.object.select_all(action='DESELECT')
    output.select_set(True)
    bpy.context.view_layer.objects.active=output
    bpy.ops.export_scene.fbx(filepath=str(field/(name+'.fbx')),use_selection=True,axis_forward='-Y',
                             axis_up='Z',bake_anim=False,mesh_smooth_type='OFF')
    bpy.data.objects.remove(output,do_unlink=True)
    doc=(field/'hackpad.vmdl').read_text().replace('field/hackpad.fbx','field/'+name+'.fbx')
    (field/(name+'.vmdl')).write_text(doc,encoding='utf-8',newline='\n')
    print(name, dims, len(tris),flush=True)

# Face coordinates are right, up and toward the viewer. The FBX import
# converts these to -Y, +Z, -X. Keep the active 10 x 5.625 glass centered.
box(0,0,-.39,11.85,6.84,.42,0,.18)
box(0,0,.01,11.83,6.80,.08,1,.035)
box(0,0,.08,11.8,6.76,.23,14,.097)
box(0,0,.29,10.96,6.41,.07,1,.03)
box(0,0,.35,10.23,5.85,.05,9,.02)
# Rubber corner guards, recessed screw heads and knurled grip rails.
for side in (-1,1):
    box(side*5.71,0,-.397,.59,5.43,.794,1,.11)
    for k in range(-6,7):
        box(side*5.76,k*.33,-.426,.47,.14,.852,6,.052)
    for end in (-1,1):
        x,y=side*5.61,end*3.015
        box(x,y,-.45,.98,.97,.90,1,.155)
        cap(x,y,.446,.148,.023,14)
        cap(x,y,.464,.10,.018,4)
        box(x,y,.481,.135,.032,.009,1,0).rotation_euler.z=side*.73
        box(side*5.935,end*2.61,-.28,.265,.44,.56,2,.075)
# Stereo perforations, status lamp, optical sensor and small page rocker.
for side in (-1,1):
    for k in range(-4,5):
        box(3.76*side+.144*k,3.06,.354,.069,.17,.018,6,.008)
    box(side*.22,-3.069,.35,.33,.083,.032,14,.012)
cap(0,3.06,.358,.128,.017,14)
cap(0,3.06,.372,.091,.015,7)
cap(-.029,3.092,.385,.024,.008,5)
cap(-.305,3.06,.356,.047,.027,10)
for k in range(6):
    box(-4.16+.16*k,-3.075,.352,.112,.086,.031,10 if k<3 else 6,.014)
# Rear service plate, mounting bolts and a four-tile surveillance glyph.
box(0,0,-.455,8.4,4.55,.084,1,.04)
box(0,0,-.475,8.24,4.39,.04,6,.018)
for side in (-1,1):
    for end in (-1,1):
        cap(side*3.81,end*1.91,-.49,.091,.026,4)
        box(side*.36,end*.242,-.487,.635,.403,.022,10 if side==end else 14,.009)
    for k in range(7):
        box(side*3.28,(k-3)*.32,-.488,.83,.105,.023,1,.01).rotation_euler.z=side*.19
export('tablet',(.98,12.2,7.0))
