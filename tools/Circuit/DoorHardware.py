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

# All parts share the spindle pivot. In the exported FBX -Y is outward.
# Keep the original door_handle files for pre-integrated saves only.
import sys
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).parent))
import Districts
Districts.original = field

def keypad(pts, tris, uv, normals, suffix):
    # Extend the actual casting, preserving key wells, plate, display and
    # legend coordinates. No second housing sits behind or below the pad.
    bpy.ops.import_scene.fbx(filepath=str(field/('keypad'+suffix+'.fbx')),use_anim=False)
    obj = bpy.context.selected_objects[0]
    mesh = obj.data
    conduit = set()
    for ids in Districts.parts(mesh):
        (left,right),_,(bottom,top) = Districts.bounds(mesh,ids)
        # The standalone unit's exposed cable elbow is unnecessary on a leaf.
        if bottom > 4.5 and left > -.6 and right < .6 and top > 5:
            conduit.update(ids)
            continue
        for j in ids:
            v = mesh.vertices[j].co
            if top < -4.25 or (top > 4.5 and bottom < -4.5 and
                               (v.z < -4.16 or (abs(v.x)>3.045 and v.z < -2.9))):
                v.z -= 3.55 / .68
            v.x *= .68
            v.z = v.z * .68 + 5.15
            v.y -= .82
    mesh.update()
    mesh.calc_loop_triangles()
    remap = {}
    for v in mesh.vertices:
        if v.index in conduit: continue
        remap[v.index] = len(pts)
        pts.append(tuple(v.co))
    for tri in mesh.loop_triangles:
        if tri.vertices[0] in conduit: continue
        tris.append(tuple(remap[j] for j in tri.vertices))
        for loop in tri.loops:
            uv.append(tuple(mesh.uv_layers.active.data[loop].uv))
            normals.append(tuple(mesh.corner_normals[loop].vector))
    bpy.data.objects.remove(obj,do_unlink=True)

def shield(width, top, depth, style):
    # One extrusion all the way from the top escutcheon to the foot.
    profiles = {
        'enamel': [(0,.09,14),(.18,0,14),(.28,0,1),(.39,.06,1),(.47,.04,0),(.9,.04,0),(1,.12,0)],
        'residential': [(0,.16,6),(.3,.04,14),(.43,0,13),(.54,0,0),(.92,.04,0),(1,.13,0)],
        'commercial': [(0,.21,6),(.32,.05,4),(.52,0,6),(.65,.12,2),(.76,.04,0),(.95,.04,0),(1,.1,0)],
        'underground': [(0,.07,14),(.18,0,14),(.29,0,1),(.38,.1,6),(.75,.1,6),(.88,.02,14),(1,.06,0)]
    }
    n = {'enamel':4,'residential':9,'commercial':1,'underground':1}[style]
    count = (n+1)*4
    rings = []
    for t,inset,slot in profiles[style]:
        ring = []
        for k,(sx,sy) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))):
            r = {'enamel':.31,'residential':.79,'commercial':.58 if k%2 else .19,'underground':.26}[style]
            for j in range(n+1):
                a = (k+j/n)*math.pi/2
                ring.append((sx*(width/2-inset-r)+r*math.cos(a),
                             (top if sy>0 else -1.8)-sy*(inset+r)+r*math.sin(a),depth*t))
        rings.append(ring)
    mesh = bpy.data.meshes.new('Door shield')
    faces = [tuple(reversed(range(count)))]
    slots = [14]
    for i,(_,_,slot) in enumerate(profiles[style][1:]):
        for j in range(count):
            a,b = i*count+j,i*count+(j+1)%count
            faces.append((a,b,b+count,a+count))
            slots.append(slot)
    faces.append(tuple(range((len(rings)-1)*count,len(rings)*count)))
    slots.append(0)
    mesh.from_pydata([p for ring in rings for p in ring],[],faces)
    for mat in mats: mesh.materials.append(mat)
    for f,slot in zip(mesh.polygons,slots): f.material_index = slot
    mesh.update()
    obj = bpy.data.objects.new('Shield',mesh)
    scene.collection.objects.link(obj)
    parts.append(obj)
    for sx in (-1,1):
        x = sx*(width/2-.49)
        for y in (-1.28,top-.55):
            cap(x,y,depth-.01,.156,.053,1)
            cap(x,y,depth+.033,.114,.049,4)
            box(x,y,depth+.08,.166,.033,.01,1).rotation_euler.z = sx*.67
        if style == 'underground':
            for y in (-.34,top-1.5):
                box(sx*(width/2-.19),y,depth-.17,.31,1.31,.26,14)
        if style == 'residential':
            box(sx*(width/2-.26),(top-1.8)/2,depth-.014,.07,top-.4,.044,13)
        if style == 'commercial':
            box(sx*(width/2-.24),1.9,depth-.014,.11,5.2,.046,2)

def lever(depth):
    cap(0,0,depth-.035,1.38,.145,1)
    cap(0,0,depth+.095,1.28,.16,4)
    cap(0,0,depth+.24,1.085,.09,14)
    cap(0,0,depth+.31,.89,.13,13)
    cap(0,0,depth+.41,.73,2.64-depth,4)

def grip():
    box(-1.95,0,2.49,5.36,1.26,.82,4,.24)
    box(-2.98,0,2.43,3.64,1.36,.96,6,.21)
    box(-1.29,0,2.421,.16,1.375,.975,13,.06)
    for i in range(7):
        box(-4.28+i*.255,0,3.385,.088,.86,.015,1)
    cap(0,0,3.294,.42,.075,14)
    cap(0,0,3.361,.25,.031,4)

def cylinder():
    cap(0,0,.53,1.26,.14,1)
    cap(0,0,.648,1.183,.26,4)
    cap(0,0,.896,1.045,.08,14)
    cap(0,0,.972,.94,.219,13)
    cap(0,0,1.18,.683,.075,1)
    cap(0,0,1.24,.632,.056,13)
    # The keyhole's three pieces overlap, so each face sits at its own depth.
    cap(0,.168,1.293,.203,.010,1)
    box(0,-.158,1.292,.153,.528,.016,1)
    box(.087,-.201,1.292,.118,.098,.021,1)
    text('KEY',0,1.824,.546,.35)
    for k in range(5):
        box((k-2)*.328,-1.89,.536,.122,.444,.055,1)

def reader():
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

def export(name, dims, style, suffix, reverse):
    bpy.context.view_layer.update()
    dep=bpy.context.evaluated_depsgraph_get()
    pts=[]; tris=[]; uv=[]; normals=[]
    for o in parts:
        obj=o.evaluated_get(dep)
        mesh=obj.data
        mesh.calc_loop_triangles()
        start=len(pts)
        verts=[obj.matrix_world@v.co for v in mesh.vertices]
        pts.extend((v.x,-v.z,v.y) for v in verts)
        nm=obj.matrix_world.to_3x3().inverted_safe().transposed()
        for tri in mesh.loop_triangles:
            idx=int(mesh.materials[tri.material_index].name)
            tris.append(tuple(start+j for j in tri.vertices))
            for loop in tri.loops:
                p=verts[mesh.loops[loop].vertex_index]
                n=(nm@mesh.corner_normals[loop].vector).normalized()
                normals.append((n.x,-n.z,n.y))
                uv.append(((idx%4+.5+.37*math.sin(p.x*.81+p.z*.43))/4,
                           (idx//4+.5+.37*math.sin(p.y*.8-p.z*.69))/4))
    if name in ('door_keypad','door_keypad_base'):
        keypad(pts,tris,uv,normals,suffix)
    split = name.endswith('_base') or name=='door_grip'
    name += ('_reverse' if reverse else '') + suffix
    w,top,d=dims
    left,right = (-w/2,4.8) if reverse else (-4.8,w/2)
    for coords,lo,hi in zip(zip(*pts),(left,-3.4,-1.8),(right,.6,top)):
        if split:
            assert min(coords)>=lo-.0001 and max(coords)<=hi+.0001
            continue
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
    doc=doc.replace('field/enamel.vmat','field/'+style+'.vmat')
    (field/(name+'.vmdl')).write_text(doc,encoding='utf-8',newline='\n')
    print(name, dims, len(tris),flush=True)


for style in ['enamel',*Districts.styles]:
    suffix = '' if style=='enamel' else '_'+style
    grip()
    export('door_grip',(3.6,6.3,.54),style,suffix,False)
    for obj in parts: bpy.data.objects.remove(obj,do_unlink=True)
    parts.clear()
    for name,dim in [('door_key',(3.6,6.3,.54)),('door_smart',(4.6,8,1.36)),('door_keypad',(4.76,8.55,1.4))]:
        if name!='door_keypad':
            if name=='door_key': cylinder()
            else: reader()
            for part in parts:
                if name=='door_key':
                    part.location.y += 3.9
                else:
                    part.scale.x *= .8
                    part.scale.y *= .74
                    part.location.x *= .8
                    part.location.y = part.location.y*.74 + 4.62
            shield(*dim,style)
        # Bridge the recess on inset leaf panels without moving the pivot.
        box(0,(dim[1]-1.8)/2,-.60,dim[0]-.7,dim[1]+1.1,.63,1,.19)
        lever(dim[2])
        export(name+'_base',dim,style,suffix,False)
        if '--moving-only' in sys.argv:
            for obj in parts: bpy.data.objects.remove(obj,do_unlink=True)
            parts.clear()
            continue
        first = len(parts)
        grip()
        export(name,dim,style,suffix,False)
        # The grip is built from symmetric caps and blocks. Reflect only
        # their centres to keep the lock, keypad and legends unchanged.
        for obj in parts[first:]:
            obj.location.x = -obj.location.x
        export(name,dim,style,suffix,True)
        for obj in parts: bpy.data.objects.remove(obj,do_unlink=True)
        parts.clear()
