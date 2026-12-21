"""Build the authored Access handhelds with Blender in the Buildkit root."""
from pathlib import Path
import math
import bpy
from mathutils import Vector

root = Path(__file__).resolve().parents[2]
field = root / 'access/Assets/access/field'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
palette = '25282A 0C0E10 BDC8CE 72808B E1E6E8 EBF4F6 3A3F43 586067 136979 031519 3EE9FC A6F7FF 4BEAFF A9B2B9 737F86 FFFFFF'.split()
roughness = [188,211,94,116,65,140,162,117,104,40,80,76,93,84,116,94]
metalness = [26,0,193,3,214,0,18,12,28,19,0,0,0,214,201,0]

def finish():
    """Matte black, rubber, brushed steel and cyan instrument glass."""
    import random, struct, zlib
    rng=random.Random(9107)
    def chunk(k,b):
        return struct.pack('>I',len(b))+k+b+struct.pack('>I',zlib.crc32(k+b)&0xffffffff)

    for channel in ('paint','rough','metal'):
        buf=bytearray()
        for y in range(256):
            buf.append(0)
            grain=rng.randint(-11,11)
            for x in range(256):
                i=(3-y//64)*4+x//64
                noise=grain if i in (4,13,14) else rng.randint(-3,3) if i in (0,1,6) else 0
                color=bytes.fromhex(palette[i])
                if channel=='rough': color=[roughness[i]]*3
                if channel=='metal': color=[metalness[i]]*3
                buf.extend(max(0,min(255,v+noise)) for v in color)
        name='handheld_'+channel+'.png'
        (field/name).write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',256,256,8,2,0,0,0))+chunk(b'IDAT',zlib.compress(buf,9))+chunk(b'IEND',b''))



finish()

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
    if bevel >= .006:
        mod = obj.modifiers.new('Rolled edge','BEVEL')
        mod.width = bevel
        mod.segments = 2 if bevel >= .023 else 1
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
    bpy.ops.mesh.primitive_cylinder_add(vertices=24 if r>.25 else 12, radius=r, depth=d, location=(x,y,z+d/2))
    return surface(i,min(.052,d*.23))

def text(label,x,y,z,h,i=5):
    bpy.ops.object.text_add(location=(x,y,z))
    curve=bpy.context.object.data
    curve.body=label
    curve.resolution_u=2
    curve.font=bpy.data.fonts.load("C:/Windows/Fonts/bahnschrift.ttf",check_existing=True)
    bpy.ops.object.convert(target='MESH')
    o=surface(i)
    v=o.data.vertices
    s=h/(max(p.co.y for p in v)-min(p.co.y for p in v))
    for n in (0,1):
        mid=(max(p.co[n] for p in v)+min(p.co[n] for p in v))/2
        for p in v:
            p.co[n]=(p.co[n]-mid)*s

def export(name, axes):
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
        pts.extend(axes(v) for v in verts)
        nm=obj.matrix_world.to_3x3().inverted_safe().transposed()
        for tri in mesh.loop_triangles:
            tris.append(tuple(start+j for j in tri.vertices))
            for loop in tri.loops:
                p=verts[mesh.loops[loop].vertex_index]
                n=(nm@mesh.corner_normals[loop].vector).normalized()
                normals.append(axes(n))
                uv.append(((idx%4+.5+.37*math.sin(p.x*.81+p.z*.43))/4,
                           (idx//4+.5+.37*math.sin(p.y*.8-p.z*.69))/4))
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

    print(name, len(tris), 'triangles', [(round(min(v),3),round(max(v),3)) for v in zip(*pts)])
    parts.clear()

def strip(a,b,z,w,d,i):
    x,y=a
    u,v=b
    o=box((x+u)/2,(y+v)/2,z,math.hypot(u-x,v-y)+.025,w,d,i,.014)
    o.rotation_euler.z=math.atan2(v-y,u-x)

def bolt(x,y,z):
    cap(x,y,z,.115,.024,1)
    cap(x,y,z+.02,.084,.034,4)
    box(x,y,z+.054,.121,.025,.007,1,.002).rotation_euler.z=.63


# Casing profiles are drawn counter-clockwise in the visible face plane.
def shell(outline,z,d,mat,bevel=.04):
    n=len(outline)
    verts=[(x,y,z+h) for h in (0,d) for x,y in outline]
    faces=[tuple(reversed(range(n))),tuple(range(n,n*2))]
    for j in range(n):
        k=(j+1)%n
        faces.append((j,k,k+n,j+n))
    m=bpy.data.meshes.new('formed')
    m.from_pydata(verts,[],faces)
    m.update()
    o=bpy.data.objects.new('casting',m)
    scene.collection.objects.link(o)
    bpy.context.view_layer.objects.active=o
    return surface(mat,bevel)

def bevelbox(x,y,z,w,h,d,m,c=.2,b=.045):
    a=w/2
    t=h/2
    return shell([(x+u,y+v) for u,v in [(-a+c,-t),(a-c,-t),(a,-t+c),(a,t-c),(a-c,t),(-a+c,t),(-a,t-c),(-a,-t+c)]],z,d,m,b)

def ring(x,y,z,r,t,i):
    bpy.ops.mesh.primitive_torus_add(major_segments=32 if r>.4 else 24,minor_segments=5,major_radius=r,minor_radius=t,location=(x,y,z))
    return surface(i)
def disc(x,y,z,r):
    cap(x,y,z,r,.025,1)
    cap(x,y,z+.021,r*.77,.025,4)
    bpy.ops.mesh.primitive_cylinder_add(vertices=6,radius=r*.4,depth=.006,location=(x,y,z+.047))
    surface(1)

# Anodized spine, knurled scales, nested blades and a single continuous swept hook.
outline=[(-2.30,-.22),(-2.05,-.54),(-1.55,-.602),(-1.08,-.535),(-.28,-.49),
         (.5,-.51),(.92,-.6),(1.13,-.58),(1.43,-.42),(1.95,-.412),(2.24,-.23),
         (2.24,.24),(2.02,.46),(1.25,.47),(.93,.58),(.2,.605),(-1.54,.56),(-2.07,.47),(-2.30,.24)]
def handle(scale,z,d,m,b):
    return shell([(x*scale,y*scale) for x,y in outline],z,d,m,b)
handle(1,-.185,.37,1,.055)
for level in [-.115,.04]:
    handle(.997,level,.068,4,.019)
for side in [-1,1]:
    handle(.986,side*.205-.043,.086,13,.025)
    handle(.965,side*.265-.036,.072,0,.024)
grip=[(-1.59,-.24),(-1.38,-.426),(-.15,-.339),(.67,-.39),(.95,-.42),(1.23,.29),(.67,.421),(-1.188,.406)]
shell(grip,.292,.037,1,.015)
for i in range(10):
    x=-1.245+i*.144
    strip((x,-.286),(x+.264,.325),.321,.077,.039,6)
for i in range(3):
    x=.925-i*.128
    strip((x,-.31),(x+.209,.292),.328,.078,.019,2 if i==0 else 14)
disc(-1.85,0,.3,.242)
ring(-1.85,0,.34,.236,.023,13)
cap(1.795,0,.289,.342,.025,1)
cap(1.795,0,.313,.295,.028,13)
ring(1.795,0,.345,.229,.022,4)
disc(1.795,0,.341,.164)
# Embossed pocket clip on the back and thumb catch along the spine.
bevelbox(-.36,.05,-.342,2.92,.397,.062,14,.15,.024)
for i in range(7):
    box(.76+i*.106,.52,.005,.066,.102,.118,14,.018)
# Ferrule and thumb wheel
bevelbox(2.35,0,-.128,.62,.597,.256,14,.12,.038)
for i in range(4):
    box(2.21+i*.104,0,-.152,.061,.58,.304,1,.028)
box(2.636,0,-.147,.104,.53,.294,13,.032)
# Tapered, polished pick with a curved nose and no intersecting end cap.
blade=[(2.65,-.177),(2.98,-.145),(3.27,-.079),(4.88,-.065),(5.10,-.043),
       (5.28,.004),(5.403,.075),(5.526,.204),(5.616,.383),(5.611,.422),
       (5.569,.443),(5.523,.415),(5.397,.278),(5.285,.208),(5.127,.164),
       (4.912,.113),(3.29,.123),(3.02,.162),(2.65,.177)]
shell(blade,-.058,.116,4,.021)
strip((2.843,.024),(4.38,.025),.057,.026,.006,14)
export('lockpick',lambda p:(p.y,-p.x,p.z))
for obj in scene.objects:
    obj.location.y+=6

# Asymmetric reinforced field terminal, rubber shock boots and a recessed display.
outline=[(-1.52,-3.49),(1.52,-3.49),(1.98,-3.03),(1.98,-.98),(2.20,-.50),
         (2.20,2.77),(1.55,3.49),(-1.55,3.49),(-2.20,2.77),(-2.20,-.50),(-1.98,-.98),(-1.98,-3.03)]
for z,d,m,b,s in [(-.60,.67,1,.13,1),(-.198,.106,14,.035,1.001),(-.054,.158,2,.032,.991),(.072,.312,0,.088,.983)]:
    shell([(x*s,y*s) for x,y in outline],z,d,m,b)
for sign in [-1,1]:
    def boot(pts,z,d,m,b):
        poly=[(sign*x,y) for x,y in pts]
        if sign<0:poly.reverse()
        shell(poly,z,d,m,b)
    boot([(1.88,1.97),(2.208,1.97),(2.208,2.811),(1.576,3.5),(1.012,3.5),(1.012,3.01),(1.88,2.36)],-.46,.956,1,.079)
    boot([(1.12,-3.5),(1.55,-3.5),(2.03,-3.02),(2.03,-2.3),(1.62,-2.3),(1.62,-2.86),(1.12,-3.13)],-.47,.937,1,.062)
    for i in range(5):
        box(sign*1.94,-1.047-i*.258,-.338,.239,.153,.638,6,.06)
    disc(sign*1.423,3.172,.49,.127)
    disc(sign*1.718,-2.901,.46,.126)
    for i in range(3):
        strip((sign*(1.7+.141*i),2.91-.14*i),(sign*(1.85+.141*i),3.052-.14*i),.49,.065,.019,14)
bevelbox(0,1.05,.371,3.996,3.413,.13,14,.287,.052)
bevelbox(0,1.05,.472,3.887,3.315,.091,1,.285,.04)
bevelbox(0,1.05,.548,3.53,2.987,.018,9,.163,.006)
# Antenna and status LEDs.
def antenna(y,length,r,i):
    cap(-.627,y,-.06-length/2,r,length,i).rotation_euler.x=math.pi/2
antenna(3.525,.26,.25,1)
antenna(3.716,.132,.221,13)
antenna(4.267,1.116,.145,1)
for j in range(4): antenna(3.81+j*.087,.051,.18,6)
antenna(4.708,.063,.15,2)
bevelbox(0,3.081,.37,1.833,.387,.075,1,.105,.024)
for j in range(6):
    box(-.641+.255*j,3.079,.437,.167,.115,.023,10 if j<3 else 6,.01)
# Screen with a padlock glyph, radio bands and frequency analyzer.
text('HACKPAD',-.824,2.204,.571,.215,10)
for j in range(4):
    box(1.017+.16*j,2.13+.032*j,.572,.104,.094+.066*j,.011,10,.003)
box(0,1.91,.568,3.171,.022,.009,8,.003)
for i in range(3):
    ring(-.796,.832,.572,.591+.085*i,.012,8)
ring(-.796,1.01,.582,.218,.048,10)
bevelbox(-.796,.667,.576,.704,.53,.064,10,.068,.009)
cap(-.796,.726,.639,.078,.005,9)
box(-.796,.615,.64,.059,.16,.006,9,.003)
text('RF',.343,1.477,.574,.175,11)
text('02',1.17,1.416,.574,.296,10)
for j,n in enumerate([2,3,5,4,2,1,3,6,7,5,3,2]):
    x=.134+j*.12
    box(x,.237+.066*n,.571,.078,.132*n,.012,10 if j<9 else 8,.003)
for i in range(16):
    box((i-7.5)*.193,-.153,.571,.148,.112,.012,11 if i<9 else 6,.005)
# Thumb controls, machined dial, soft keys and a guarded confirm paddle.
bevelbox(0,-1.684,.372,3.5,1.772,.102,1,.209,.038)
cap(-.851,-1.67,.462,.777,.061,14)
cap(-.851,-1.67,.519,.679,.048,1)
for k in range(4):
    ang=k*math.pi/2
    u,v=math.cos(ang),math.sin(ang)
    x,y=-.851+u*.422,-1.67+v*.422
    box(x,y,.545,.372,.373,.089,6,.035)
    for sign in [-1,1]:
        strip((x+.063*u,y+.063*v),(x-.036*u-sign*v*.086,y-.036*v+sign*u*.086),.634,.034,.009,5)
cap(-.851,-1.67,.553,.197,.084,2)
cap(.454,-1.622,.458,.448,.078,14)
cap(.454,-1.622,.528,.357,.074,6)
ring(.454,-1.622,.603,.264,.024,1)
box(.454,-1.352,.59,.068,.17,.045,2,.011)
for k in range(12):
    angle=k*math.pi/6
    cap(.454+.49*math.cos(angle),-1.622+.49*math.sin(angle),.474,.022,.022,5)
for k in range(2):
    box(1.331,-1.34-k*.68,.465,.525,.545,.125,2 if k==0 else 7,.057)
    text('A' if k==0 else 'B',1.331,-1.34-k*.68,.594,.206,1 if k==0 else 5)
for i in range(9):
    box((i-4)*.24,-2.968,.377,.12,.388,.026,1,.012).rotation_euler.z=-.343
export('hackpad',lambda p:(-p.x,p.z,p.y))
