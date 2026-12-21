"""Run with Blender in background mode from the Buildkit main root.
Author separate fitted casings using the original mesh, lens and legend slots.
The original meshes and their material groups remain unchanged.
"""
from pathlib import Path
import bpy, math, random, struct, zlib
from math import pi, cos, sin

import sys
original = Path("circuit/Assets/circuit/field").resolve()
root = Path("Exports/DistrictAssets").resolve() if "--prepare" in sys.argv else original
styles = {
    # shell, rubber, key accent, button, screws, lettering, insert, side rail
    "residential": "986B50 382D29 E6AA59 AA432C CCB48A FFF5D7 54473E 586D64 488671 151D19 A8FFD6 FFBC61 FF663C C48D49 D8BE94 FFFFFF",
    "commercial": "355976 111D2C 54CEDE C7413F C4D7DD EFFBFF 273C51 14809B 48AD92 081420 85FFE1 FFBB46 FF5144 A7C3CB 8DA5B0 FFFFFF",
    "underground": "41443E 151618 EDA32E C44425 9B958A FFE4AB 292524 80543A 7A9650 080F0C 99F3A5 FFAD20 FF4F31 BA8141 61584D FFFFFF"
}
# Measured front of the casting in Blender coordinates, before raised parts.
front = dict(door_handle=-.58,door_smart=-1.36,door_key=-.54,button=-.41, cctv=2.29, chip=-.512, constant=-.62, forcer=1.62,
    gate=-.81, gps=-.62, gyroscope=-.62, hoverball=0, hydraulic=4.88, indicator=.28, keypad=-.58,
    lamp=.65, latch=-.64, magnet=.07, monitor=-.68, numpad=-.53, pod=-.53, radio=-.62,
    ranger=-.8, servo=-.27, socket=.18, plug=1.15, sound_emitter=-.9, speedometer=-.62,
    target_finder=-.8, vector_thruster=4.3, weight=-2.17)

def palette(style):
    # Keep the original 4x4 atlas layout, especially glass, contacts and live lenses.
    rng=random.Random(304)
    swatches=[bytes.fromhex(c) for c in styles[style].split()]
    def chunk(t,d):
        return struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d)&0xffffffff)
    for channel in ["color","rough","metal"]:
        data=bytearray()
        for y in range(256):
            data.append(0)
            for x in range(256):
                k=(3-y//64)*4+x//64
                delta=rng.randint(-3,3)
                if k in (0,6,14):
                    if style=="residential":delta+=int(5*sin(y*1.8+sin(x*.15)+sin(y*.31)))
                    elif style=="commercial":delta+=rng.randint(-2,2)
                    else:delta+=rng.randint(-10,10)+(25 if rng.random()<.024 else 0)
                rough=[147,192,116,126,68,145,128,114,116,53,99,99,99,78,110,92]
                metal=[46,0,20,0,219,0,7,10,10,24,0,0,0,210,160,0]
                rough[0],metal[0],rough[14],metal[14]={"commercial":(100,122,77,205),"residential":(162,8,110,152),"underground":(188,83,149,173)}[style]
                if channel=="color":vals=[v+delta for v in swatches[k]]
                elif channel=="rough":vals=[rough[k]+delta]*3
                else:vals=[metal[k]]*3
                data.extend(max(0,min(255,t)) for t in vals)
        (root/f'{style}_{channel}.png').write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',256,256,8,2,0,0,0))+chunk(b'IDAT',zlib.compress(data))+chunk(b'IEND',b''))
    mat=(original/"enamel.vmat").read_text()
    for orig,channel in [("paint","color"),("rough","rough"),("metal","metal")]:
        mat=mat.replace('/'+orig+'.png','/'+style+'_'+channel+'.png')
    (root/f'{style}.vmat').write_text(mat,newline='\n')

def parts(mesh):
    ns=len(mesh.vertices)
    link=list(range(ns))
    def parent(v):
        while link[v]!=v:
            link[v]=link[link[v]]
            v=link[v]
        return v
    for edge in mesh.edges:
        a,b=edge.vertices
        link[parent(a)]=parent(b)
    parts={}
    for v in mesh.vertices:
        parts.setdefault(parent(v.index),[]).append(v.index)
    return list(parts.values())
def bounds(mesh,ids):
    return [(min(mesh.vertices[i].co[k] for i in ids),max(mesh.vertices[i].co[k] for i in ids)) for k in range(3)]
def get(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(original/f'{name}.fbx'),use_anim=False)
    return bpy.context.selected_objects[0]
def make(name,style):
    ob=get(name)
    mesh=ob.data
    pieces=parts(mesh)
    original_bounds=bounds(mesh,range(len(mesh.vertices)))
    if name=='hoverball':
        # The active end plates stay put. Replace the sphere and equator with a new body of revolution.
        remove={4,5}
    elif name=='monitor':remove={0,1}
    elif name=='button':remove={0,1,2,*range(6,14)}
    elif name in ('keypad','gate'):remove=set(range(11))
    else:remove=set(range(15))
    b=bounds(mesh,pieces[0])
    x0=(b[0][0]+b[0][1])*.5
    X=(b[0][1]-b[0][0])*.5
    Z=b[2][1]
    rear=b[1][1]
    face=bounds(mesh,pieces[1 if name=='monitor' else 2])[1][0]
    D=rear-face
    clearance=face-original_bounds[1][0]
    forbidden={j for i in remove for j in pieces[i]}
    keep=[v.index for v in mesh.vertices if v.index not in forbidden]
    remap={v:j for j,v in enumerate(keep)}
    verts=[tuple(mesh.vertices[i].co) for i in keep]
    faces=[];uv=[];ids=[]
    enamel=next(i for i,m in enumerate(mesh.materials) if m.name=='enamel')
    for f in mesh.polygons:
        if f.vertices[0] in forbidden:continue
        ids.append(f.material_index)
        faces.append(tuple(remap[v] for v in f.vertices))
        uv.extend(tuple(mesh.uv_layers.active.data[j].uv) for j in f.loop_indices)
    def poly(ii,k):
        faces.append(tuple(ii));ids.append(enamel)
        for i in ii:
            u,v,w=verts[i]
            uv.append(((k%4+.5+.37*sin(.87*u+.54*v))/4,(k//4+.5+.36*sin(.75*w-.62*v))/4))
    # Loops run counterclockwise seen from the control side. Profiles run from the wall toward the user.
    def loft(loops):
        previous=None
        for polygon,y,slot in loops:
            start=len(verts)
            verts.extend((x+x0,y,z) for x,z in polygon)
            indices=list(range(start,len(verts)))
            if previous is None:poly(indices[::-1],slot)
            else:
                assert len(indices)==len(previous)
                for j,a in enumerate(indices):
                    k=(j+1)%len(indices)
                    poly((previous[j],previous[k],indices[k],a),slot)
            previous=indices
        if name=='keypad' and len(loops)>=8:
            # A real recess behind the original perforated key plate allows full key travel.
            for y in (face,face+.18):
                rim=outline(3.04,3.51,.17,len(indices)//4-1,(0,-.64))
                start=len(verts)
                verts.extend((u,y,v) for u,v in rim)
                for j,a in enumerate(indices):
                    k=(j+1)%len(indices)
                    poly((a,indices[k],start+k,start+j),1 if y>face else slot)
                indices=list(range(start,start+len(indices)))
            slot=1
        poly(indices,slot)
    def outline(w,h,r,n=1,offset=(0,0),mixed=False):
        pts=[]
        for i,(sx,sz) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))):
            rad=min(w*.98,h*.98,r if not mixed or i%2==0 else .085)
            for j in range(n+1):
                a=(i+j/n)*pi/2
                pts.append((offset[0]+sx*(w-rad)+rad*cos(a),offset[1]+sz*(h-rad)+rad*sin(a)))
        return pts
    def disc(cx,cz,R,d,slot,n=12):
        def circle(r):return [(cx+cos(2*pi*j/n)*r,cz+sin(2*pi*j/n)*r) for j in range(n)]
        loft([(circle(R),face-.002,slot),(circle(R),face-d*.7,slot),(circle(.84*R),face-d,slot)])
    def strip(cx,cz,w,h,depth,slot,r=.025,turn=0):
        def path(inset):
            return [(cx+u*cos(turn)-v*sin(turn),cz+u*sin(turn)+v*cos(turn)) for u,v in outline(w*.5-inset,h*.5-inset,r,2)]
        loft([(path(0),face+.012,slot),(path(0),face-depth*.74,slot),(path(min(w*.11,h*.11,.019)),face-depth,slot)])
    size=min(X,Z)
    if name=='hoverball':
        shape={'residential':[(2.43,2.55,6),(1.7,3.33,14),(.79,3.91,0),(.22,4.04,0),(.11,3.96,13),(-.02,3.96,13),(-.16,4.04,0),(-1.74,3.74,0),(-2.68,3.21,0),(-3.17,2.42,14)],
               'commercial':[(2.43,2.6,6),(1.71,3.65,6),(.3,4.04,0),(.17,3.84,4),(-.34,3.84,2),(-.49,4.04,4),(-2.29,3.81,0),(-3.17,2.44,6)],
               'underground':[(2.43,2.54,1),(1.87,3.19,14),(1.65,4.04,1),(1.36,4.04,2),(1.23,3.72,1),(-.44,3.61,0),(-.69,4.04,4),(-1.08,4.04,1),(-1.29,3.72,2),(-2.71,3.19,6),(-3.17,2.42,14)]}[style]
        count={'residential':48,'commercial':12,'underground':8}[style]
        loft([([(r*cos(2*pi*j/count),r*sin(2*pi*j/count)) for j in range(count)],y,k) for y,r,k in shape])
    else:
        # Different structural cross sections, including the backplate, gasket, shell and chamfer.
        screen=name=='monitor'
        d=min(.135,clearance*.79)
        if style=='residential':
            radius=min(size*.68,1.96)
            radius={'keypad':1.38,'monitor':.75,'door_smart':1.18,'button':1.47,'chip':1.56}.get(name,radius)
            profile=[(0,.26,6),(.09,.20,6),(.20,.18,14),(.27,.13,14),(.32,.075,13),(.41,.023,0),(.53,0,0),(.79,.012,0),(.92,.042,0),(.976,.079,0),(1,.118,0)]
            loft([(outline(X-i,Z-i,max(.14,radius-i),10),rear-D*t,k) for t,i,k in profile])
            if not screen:
                for sign in [-1,1]:
                    u=sign*(X-.294)
                    if name=='gate':u=sign*(X-.248)
                    strip(u,0,.111,Z*.82,d*.41,13,.055)
            else:
                for sign in [-1,1]:strip(sign*(X-.232),0,.123,Z*1.68,d*.57,13,.051)
        if style=='commercial':
            cut=min(1.31,.44*size)
            if name=='keypad':cut=.91
            if name=='chip':cut=1.045
            if screen:cut=.46
            profile=[(0,.33,6),(.31,.27,6),(.37,.12,4),(.42,0,4),(.47,0,6),(.51,.21,1),(.69,.21,1),(.71,.065,2),(.755,.065,2),(.785,0,4),(.92,0,0),(1,.066,0)]
            loft([(outline(X-i,Z-i,max(.09,cut-i*.45),1,mixed=True),rear-D*t,k) for t,i,k in profile])
            for s in (-1,1):
                u=s*(X-.214)
                strip(u,-s*Z*.18,.16,Z*.96,d*.35,6,.03)
                strip(u,-s*Z*.23,.071,Z*.74,d*.48,2,.016)
                strip(u,s*Z*.38,.145,.15,d*.38,4,.023)
        if style=='underground':
            cut=min(1.04,.372*size)
            if name in ('keypad','door_smart'):cut=.69
            if screen:cut=.44
            profile=[(0,.09,14),(.09,0,14),(.18,0,1),(.245,.156,1),(.69,.156,6),(.745,.086,2),(.825,.086,1),(.904,0,14),(1,.077,0)]
            loft([(outline(X-i,Z-i,max(.08,cut-i*.42)),rear-D*t,k) for t,i,k in profile])
            for s in (-1,1):
                for t in (-1,1):
                    # Clamp blocks extend back across the sheet-metal seam.
                    W=.32 if size>2.1 else .21
                    if name in ('door_smart','keypad','gate','monitor'):W=.224
                    center=Z*.51
                    if name=='gate':center=Z*.53
                    length=max(.27,Z*.53)
                    def clamp(i):
                        return outline(W*.5-i,length*.5-i,.068,1,(s*(X-W*.5),t*center))
                    loft([(clamp(.014),rear-.035,1),(clamp(0),face-d*.36,6),(clamp(.028),face-d*.61,1)])
                    for j in (-1,0,1):
                        strip(s*(X-W*.5),t*center+j*min(.13,length*.19),W*.59,.052,d*.79,2,.011,.51)
                    if screen or name.startswith('door_'):continue
                    ix=.83 if name=='gate' else .41
                    iz=.76 if name=='gate' else max(.48,cut-.034)
                    R=min(.17 if name=='gate' else .108,size*.048)
                    if name=='button':ix=.57;iz=.71
                    if name=='keypad':ix=.51;iz=.57
                    if name=='chip':ix=.44;iz=.93
                    assert ix+iz > cut+.13+R*1.42,(name,ix,iz,cut,R)
                    disc(s*(X-ix),t*(Z-iz),R,d*.60,1,10)
                    disc(s*(X-ix),t*(Z-iz),R*.75,d*.85,4,6)
                    disc(s*(X-ix),t*(Z-iz),R*.31,d,6,6)
        if screen:
            # Controls and narrow vents stay in the 0.325 inch bezel, outside the picture.
            for sign in (-1,1):
                if style=='underground':
                    for j in range(8):
                        strip(sign*(X-1.65-j*.48),-Z+.201,.282,.105,.045,1,.025)
                elif style=='residential':
                    strip(sign*12,-Z+.204,12,.096,.042,13,.045)
                else:
                    strip(sign*(X-.212),Z*.61,.133,2.7,.041,2,.025)
            strip(0,-Z+.20,1.4,.132,.045,1,.046)
            strip(0,-Z+.20,.70,.071,.052,2 if style!='residential' else 13,.031)
    rebuilt=bpy.data.meshes.new('district')
    rebuilt.from_pydata(verts,[],faces)
    rebuilt.update()
    for m in mesh.materials:rebuilt.materials.append(m)
    for f,k in zip(rebuilt.polygons,ids):f.material_index=k
    layer=rebuilt.uv_layers.new()
    assert len(layer.data)==len(uv)
    for item,point in zip(layer.data,uv):item.uv=point
    ob.data=rebuilt
    new_bounds=bounds(rebuilt,range(len(rebuilt.vertices)))
    assert all(abs(a-b)<.001 for left,right in zip(original_bounds,new_bounds) for a,b in zip(left,right)),(name,style,original_bounds,new_bounds)
    suffix=name+'_'+style
    bpy.context.view_layer.objects.active=ob
    bpy.ops.export_scene.fbx(filepath=str(root/f'{suffix}.fbx'),use_selection=True,axis_forward='-Y',axis_up='Z',bake_anim=False,use_custom_props=False,mesh_smooth_type='OFF')
    template=(original/f'{name}.vmdl').read_text()
    template=template.replace('field/enamel.vmat',f'field/{style}.vmat').replace(f'/{name}.fbx',f'/{suffix}.fbx')
    (root/f'{suffix}.vmdl').write_text(template,newline='\n')

if __name__=='__main__':
    root.mkdir(parents=True,exist_ok=True)
    for style in styles:
        palette(style)
        for name in front:
            make(name,style)
    print('Housing variants:',len(front)*len(styles))
