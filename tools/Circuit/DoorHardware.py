"""Build the authored Circuit door fittings with Blender in the Buildkit root."""
from pathlib import Path
import math
import bpy
from mathutils import Vector

root = Path(__file__).resolve().parents[2]
field = root / 'circuit/Assets/circuit/field'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
palette = ['738875','222724','E8A734','C44728','B6BAB1','EFEBD2','3B4241','365F75',
           '289666','11201E','80FFBB','FFAE34','FF6543','C79044','727F79','FDFCF4']
mats = []
parts = []
for i, rgb in enumerate(palette):
    m = bpy.data.materials.new(str(i))
    m.use_nodes = True
    shader = m.node_tree.nodes.get("Principled BSDF")
    shader.inputs['Base Color'].default_value = tuple((int(rgb[j:j+2],16)/255)**2.2 for j in (0,2,4))+(1,)
    shader.inputs['Roughness'].default_value = (145,192,113,124,72,147,129,110,116,53,99,99,99,79,105,92)[i]/255
    shader.inputs['Metallic'].default_value = (46,0,22,0,217,0,7,10,10,24,0,0,0,210,160,0)[i]/255
    mats.append(m)

def surface(i, bevel=0):
    obj = bpy.context.object
    obj.data.materials.append(mats[i])
    if bevel:
        mod = obj.modifiers.new('Rolled edge','BEVEL')
        mod.width = bevel
        mod.segments = 3 if bevel >= .07 else 2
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

def text(label,x,y,z,h,i=5):
    bpy.ops.object.text_add(location=(x,y,z))
    curve=bpy.context.object.data
    curve.body=label
    curve.resolution_u=3
    curve.font=bpy.data.fonts.load("C:/Windows/Fonts/bahnschrift.ttf",check_existing=True)
    bpy.ops.object.convert(target='MESH')
    o=surface(i)
    v=o.data.vertices
    s=h/(max(p.co.y for p in v)-min(p.co.y for p in v))
    for n in (0,1):
        mid=(max(p.co[n] for p in v)+min(p.co[n] for p in v))/2
        for p in v:
            p.co[n]=(p.co[n]-mid)*s

def casting(x,w,h,d):
    box(x,0,0,w,h,d*.32,14,.14)
    box(x,0,d*.30,w-.13,h-.13,d*.24,1,.07)
    box(x,0,d*.53,w-.08,h-.08,d*.47,0,.18)
    for sx in (-1,1):
        for sy in (-1,1):
            xx=x+sx*(w/2-.36)
            yy=sy*(h/2-.36)
            cap(xx,yy,d-.005,.152,.032,1)
            cap(xx,yy,d+.021,.119,.062,4)
            box(xx,yy,d+.082,.18,.036,.008,1).rotation_euler.z=sx*.86+sy*.45

def export(name, dims, offset):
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
        pts.extend((v.x,-v.z,v.y) for v in verts)
        nm=obj.matrix_world.to_3x3().inverted_safe().transposed()
        for tri in mesh.loop_triangles:
            tris.append(tuple(start+j for j in tri.vertices))
            for loop in tri.loops:
                p=verts[mesh.loops[loop].vertex_index]
                n=(nm@mesh.corner_normals[loop].vector).normalized()
                normals.append((n.x,-n.z,n.y))
                uv.append(((idx%4+.5+.37*math.sin(p.x*.81+p.z*.43))/4,
                           (idx//4+.5+.37*math.sin(p.y*.8-p.z*.69))/4))
    d,w,h=dims
    for coords,lo,hi in zip(zip(*pts),(-w/2,-d,-h/2),(w/2,0,h/2)):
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
    doc=(field/'chip.vmdl').read_text().replace('field/chip.fbx','field/'+name+'.fbx')
    (field/(name+'.vmdl')).write_text(doc,encoding='utf-8',newline='\n')
    print(name, dims, len(tris),flush=True)
    for p in parts:
        p.location.x+=offset
    parts.clear()

# Cast lever with a pinned steel rose and rubber grip.
casting(-1.7,2.6,6,.58)
cap(-1.7,0,.57,1.012,.16,1)
cap(-1.7,0,.718,.936,.24,4)
cap(-1.7,0,.942,.724,.105,14)
cap(-1.7,0,1.032,.628,.106,13)
cap(-1.7,0,1.115,.556,1.075,4)
box(.32,0,1.985,5.36,.84,.563,4,.19)
box(.91,0,1.905,3.64,.98,.69,6,.18)
box(-.781,0,1.911,.105,.967,.677,2,.04)
for i in range(6):
    box(2.22-i*.225,0,2.594,.054,.60,.006,1)
for y in (-1.925,1.925):
    box(-1.7,y,.576,1.53,.071,.02,14)
export('door_handle',(2.6,6,6),-5.35)

# Mortise key cylinder with a recessed pin bore and milled keyway.
casting(0,3,6,.54)
cap(0,0,.53,1.26,.14,1)
cap(0,0,.648,1.183,.26,4)
cap(0,0,.896,1.045,.08,14)
cap(0,0,.972,.94,.219,13)
cap(0,0,1.18,.683,.075,1)
cap(0,0,1.24,.632,.056,13)
cap(0,.168,1.293,.203,.007,1)
box(0,-.158,1.292,.153,.528,.007,1)
box(.087,-.201,1.292,.118,.098,.006,1)
text('KEY',0,1.824,.546,.35)
for k in range(5):
    box((k-2)*.328,-1.89,.536,.122,.444,.055,1)
export('door_key',(1.3,3,6),-.29)

# Contactless reader with a recessed scanning plate and etched radio waves.
casting(0,5,9,1.36)
box(0,.1,1.35,4.28,6.57,.246,1,.12)
box(0,.1,1.59,4.01,6.25,.14,6,.06)
cap(0,.62,1.718,1.694,.1,14)
cap(0,.62,1.806,1.553,.088,9)
cap(-.66,.62,1.893,.122,.007,5)
for radius in (.48,.91,1.34):
    points=[]
    for j in range(21):
        angle=math.radians((j-10)*4.45)
        for r in (radius-.054,radius+.054):
            points.append((-.66+r*math.cos(angle),.62+r*math.sin(angle),1.9))
    shape=bpy.data.meshes.new('Wave')
    shape.from_pydata(points,[],[(i,i+1,i+3,i+2) for i in range(0,40,2)])
    shape.materials.append(mats[5])
    ob=bpy.data.objects.new('Signal',shape)
    scene.collection.objects.link(ob)
    parts.append(ob)
text('SMART',0,3.852,1.367,.398)
box(0,-2.03,1.725,2.68,.372,.056,1)
box(0,-2.03,1.774,2.41,.139,.02,8)
for k in range(9):
    box((k-4)*.314,-3.768,1.351,.144,.434,.068,1)
export('door_smart',(1.9,5,9),4.37)

# Optional studio proof, outside the addon and package.
import sys
if '--render-proof' in sys.argv:
    box(0,0,-.30,48,36,.3,14)
    def aim(o):
        o.rotation_euler=(Vector((-.75,0,1))-o.location).to_track_quat('-Z','Y').to_euler()
    for loc,energy,size in [((-9,7,13),2900,8),((8,0,8),800,6),((-4,-6,3),260,3)]:
        bpy.ops.object.light_add(type='AREA',location=loc)
        obj=bpy.context.object
        obj.data.energy=energy
        obj.data.size=size
        aim(obj)
    bpy.ops.object.camera_add(location=(.45,-7,27))
    cam=bpy.context.object
    aim(cam)
    cam.data.type='ORTHO'
    cam.data.ortho_scale=18.5
    scene.camera=cam
    scene.world=bpy.data.worlds.new('Studio')
    scene.world.color=(.17,.19,.22)
    scene.render.engine='CYCLES'
    scene.cycles.samples=10
    scene.render.resolution_x=1200
    scene.render.resolution_y=740
    scene.render.resolution_percentage=100
    scene.render.filepath=sys.argv[-1]
    bpy.ops.render.render(write_still=True)
