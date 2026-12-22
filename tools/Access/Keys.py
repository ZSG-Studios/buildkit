"""Build the authored Access key set and articulated leather fob with Blender in the Buildkit root."""
from pathlib import Path
import math
import sys
import bpy
from mathutils import Vector

root = Path(__file__).resolve().parents[2]
field = root / 'access/Assets/access/field'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
palette = 'D6A247 765025 F9D98A 523A1D B4C4D1 F0F6FF 596775 174849 283A54 351C13 844428 DCB17A 49351B E1BA66 996331 211E19'.split()
roughness = [91,131,63,145,86,58,106,156,148,202,173,192,98,71,111,184]
metalness = [204,180,213,131,201,212,164,12,21,0,0,0,135,190,155,0]

def finish():
    """Brushed brass, nickel, enamel and saddle leather."""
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
                noise=rng.randint(-13,13) if i in (9,10) else grain if i in (0,1,2,4,5) else 0
                color=bytes.fromhex(palette[i])
                if channel=='rough': color=[roughness[i]]*3
                if channel=='metal': color=[metalness[i]]*3
                buf.extend(max(0,min(255,v+noise)) for v in color)
        name='keys.'+channel+'.png'
        (field/name).write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',256,256,8,2,0,0,0))+chunk(b'IDAT',zlib.compress(buf,9))+chunk(b'IEND',b''))



geometry_only = '--keys-only' in sys.argv
if not geometry_only:
    finish()
    material=(field/'handheld.vmat').read_text().replace('handheld_','keys.')
    (field/'keys.vmat').write_text(material,newline='\n')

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

# Coordinates before FBX export are the weapon's forward, lateral and up axes.
def save(name):
    export(name,lambda v:(v.y,-v.x,v.z))
    doc=(field/'lockpick.vmdl').read_text().replace('lockpick.fbx',name+'.fbx')
    (field/(name+'.vmdl')).write_text(doc.replace('handheld.vmat','keys.vmat'),newline='\n')

def loop(x,y,z,r,t,i,axis=0):
    bpy.ops.mesh.primitive_torus_add(major_segments=48 if r>.4 else 24,
        minor_segments=8,major_radius=r,minor_radius=t,location=(x,y,z))
    obj=surface(i)
    obj.rotation_euler.x=axis
    for f in obj.data.polygons: f.use_smooth=True
    return obj

# Two windings of drawn brass wire, with a short split between their ends.
def split_ring():
    verts=[]; faces=[]
    for j in range(97):
        a=math.tau*1.95*j/96
        for k in range(8):
            t=math.tau*k/8
            r=.62+.036*math.cos(t)
            verts.append((-2+r*math.cos(a),.036*math.sin(t)+.078*(j/48-.975),r*math.sin(a)))
            if j:
                u=(j-1)*8+k
                v=(j-1)*8+(k+1)%8
                faces.append((u,v,v+8,u+8))
    faces.extend([tuple(reversed(range(8))),tuple(range(768,776))])
    mesh=bpy.data.meshes.new('Split ring')
    mesh.from_pydata(verts,[],faces)
    mesh.update()
    for face in mesh.polygons: face.use_smooth=len(face.vertices)==4
    obj=bpy.data.objects.new('Split ring',mesh)
    scene.collection.objects.link(obj)
    bpy.context.view_layer.objects.active=obj
    surface(2)

def key(brass):
    start=len(parts)
    metal,polish,dark=(0,2,1) if brass else (4,5,6)
    # Bow pierced by the split ring, apron and shoulder.
    loop(0,0,0,.278,.094,metal)
    bevelbox(.975,0,-.119,1.54,1.49,.238,metal,.31,.046)
    bevelbox(1.68,0,-.113,.49,.95,.226,metal,.115,.036)
    bevelbox(1.939,0,-.135,.222,.806,.27,polish,.063,.027)
    # Different cut patterns and longitudinal milling on both sides.
    outline=[(1.87,-.295),(3.97,-.295),(4.09,-.19),(5.26,-.19),(5.53,.014),(5.34,.29)]
    cuts=[.057,.188,.012,.112,.034,.168] if brass else [.17,.025,.158,.062,.19,.009]
    for j,h in enumerate(cuts):
        x=5.23-j*.441
        outline.extend([(x,.29),(x-.151,h),(x-.237,h),(x-.377,.29)])
    outline.append((1.87,.29))
    blade=shell(outline,-.082,.164,metal,.019)
    for side in (-1,1):
        def face(base,d): return base if side>0 else -base-d
        box(3.643,-.094,face(.078,.013),3.143,.075,.013,dark,.004)
        box(3.644,-.149,face(.079,.015),3.142,.026,.015,polish,.004)
        bevelbox(.985,0,face(.116,.029),1.29,1.226,.029,dark,.239,.012)
        bevelbox(.985,0,face(.141,.044),1.193,1.128,.044,7 if brass else 8,.214,.018)
        # Recessed enamel and matching three-bar maker's mark.
        for j in range(3):
            box(.81+j*.175,0,face(.182,.016),.088,.55 if j==1 else .32,.016,polish,.006)
        for j in range(4):
            box(1.7+j*.046,0,face(.109,.014),.023,.695,.014,dark,.004)
    from mathutils import Matrix
    bpy.context.view_layer.update()
    # The brass bow threads the upper arc. The loose key's eye is its
    # own pivot, with its blade hanging down from the bottom of the ring.
    transform=Matrix.Translation((-1.51,0,.38))
    if not brass:
        transform=Matrix.Rotation(math.pi/2,4,'Y') @ Matrix.Scale(.66,4)
    for obj in parts[start:]:
        if brass and obj != parts[start] and obj != blade and obj.location.x < 1.85:
            obj.location.y *= .67
            obj.scale.y *= .67
        if not brass:
            obj.location.z *= .70
            obj.scale.z *= .70
    bpy.context.view_layer.update()
    for obj in parts[start:]:
        obj.matrix_world=transform@obj.matrix_world

split_ring()
key(True)
save('keys')
key(False)
save('keys_spare')

# The fob eye follows the tangent of the split ring at the rear stop.
eye=loop(0,0,0,.21,.033,2)
eye.rotation_euler.y=math.radians(128)
box(-.055,0,-.53,.32,.16,.39,1,.048)
box(0,0,-.51,.345,.187,.17,2,.025)
# Cut and stitched leather layers in the XZ plane.
outline=[(-.22,-2.55),(.22,-2.55),(.55,-2.26),(.55,-.865),(.194,-.48),
         (-.194,-.48),(-.55,-.865),(-.55,-2.26)]
first=len(parts)
shell(outline,-.091,.182,9,.038)
for side in (-1,1):
    def face(base,d): return base if side>0 else -base-d
    shell([(x*.936,(y+1.515)*.96-1.515) for x,y in outline],face(.084,.032),.032,10,.012)
    seam=[(x*.791,(y+1.515)*.877-1.515) for x,y in outline]
    for (x,y),(u,v) in zip(seam,seam[1:]+seam[:1]):
        n=max(1,round(math.hypot(u-x,v-y)/.137))
        for j in range(n):
            t=(j+.5)/n
            stitch=box(x+(u-x)*t,y+(v-y)*t,face(.114,.011),.076,.018,.011,11,0)
            stitch.rotation_euler.z=math.atan2(v-y,u-x)
    cap(0,-.861,face(.112,.028),.122,.028,1)
    cap(0,-.861,face(.139,.014),.085,.014,2)
    loop(0,-1.635,side*.115,.306,.016,9)
    # Debossed house stamp and brass door.
    house=[(-.198,-1.81),(.198,-1.81),(.198,-1.61),(0,-1.439),(-.198,-1.61)]
    shell(house,face(.113,.008),.008,9,0)
    box(0,-1.729,face(.12,.009),.098,.161,.009,2,0)
from mathutils import Matrix
bpy.context.view_layer.update()
for obj in parts[first:]: obj.matrix_world=Matrix.Rotation(math.pi/2,4,'X')@obj.matrix_world
save('keys_fob')
