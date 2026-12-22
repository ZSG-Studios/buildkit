"""Generate only the Circuit voice fittings with Blender in background mode."""
from pathlib import Path
from math import sin, cos, pi, sqrt
import bpy

field = Path(__file__).resolve().parents[2] / 'circuit/Assets/circuit/field'
field.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
material = bpy.data.materials.new('enamel')
styles = ('enamel', 'residential', 'commercial', 'underground')


class Casting:
    # Model in face coordinates (across, up, outward), then export -Y forward.
    def __init__(self, style):
        self.style = style
        self.xyz, self.faces, self.slots = [], [], []

    def face(self, indices, slot):
        self.faces.append(tuple(indices))
        self.slots.append(slot)

    def loft(self, x, y, rings, angle=0):
        """Join closed sections, assigning each band a Field enamel atlas tile."""
        c, s = cos(angle), sin(angle)
        last = None
        for profile, d, tile in rings:
            start = len(self.xyz)
            self.xyz.extend((x+c*u-s*v, -d, y+s*u+c*v) for u,v in profile)
            ring = list(range(start, len(self.xyz)))
            if last is None:
                self.face(reversed(ring), tile)
            else:
                assert len(last) == len(ring)
                for i in range(len(ring)):
                    self.face((last[i-1], last[i], ring[i], ring[i-1]), tile)
            last = ring
        self.face(last, tile)

    @staticmethod
    def outline(w, h, radius, n=2, asymmetric=False):
        result = []
        for i,(sx,sy) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))):
            r = min(radius, min(w,h)*.49)
            if asymmetric and i%2: r *= .27
            for j in range(n+1):
                a = (i+j/n)*pi/2
                result.append((sx*(w/2-r)+r*cos(a), sy*(h/2-r)+r*sin(a)))
        return result

    def bar(self,x,y,d,w,h,t,slot,r=.05,angle=0):
        b = min(.042, t*.36, w*.15, h*.15)
        n = 4 if r > .25 else 1
        section = self.outline(w,h,r,n)
        self.loft(x,y,[(section,d,slot),(section,d+t-b,slot),
                       (self.outline(w-2*b,h-2*b,max(.006,r-b),n),d+t,slot)],angle)

    def lathe(self,x,y,profile,n=32):
        circle = [(cos(i*2*pi/n), sin(i*2*pi/n)) for i in range(n)]
        self.loft(x,y,[([(a*r,b*r) for a,b in circle],d,tile) for r,d,tile in profile])

    def fastener(self,x,y,d):
        self.lathe(x,y,[(.147,d-.015,1),(.147,d+.022,1),(.113,d+.025,4),(.094,d+.062,4)],12)
        self.bar(x,y,d+.061,.137,.031,.007,1,.009,.61 if x*y>0 else -.61)

    def cabinet(self,w,h,rear,front):
        # Four distinct silhouettes: stepped flange, rounded wood, asymmetric
        # chamfers with a thin reveal, and a protective clamped casing.
        r,n = ((.35,3),(.93,7),(.64,1),(.46,1))[self.style]
        profiles = (
            [(0,.09,6),(.08,0,14),(.19,0,6),(.23,.11,1),(.32,.11,1),
             (.37,.04,0),(.91,.04,0),(1,.125,0)],
            [(0,.15,6),(.16,.04,14),(.25,0,13),(.35,0,13),(.44,.04,0),
             (.79,.04,0),(.95,.085,0),(1,.15,0)],
            [(0,.16,6),(.19,0,4),(.32,0,6),(.38,.12,1),(.55,.12,1),
             (.59,.03,2),(.67,.03,2),(.75,.065,0),(.94,.065,0),(1,.14,0)],
            [(0,.08,14),(.18,0,14),(.26,0,1),(.31,.135,1),(.75,.135,6),
             (.81,.018,14),(.87,.018,14),(.93,.066,1),(1,.106,0)]
        )[self.style]
        self.loft(0,0,[(self.outline(w-2*i,h-2*i,r-i,n,self.style==2),
                        rear+(front-rear)*t,k) for t,i,k in profiles])
        for side in (-1,1):
            for end in (-1,1):
                self.fastener(side*(w/2-.53),end*(h/2-.53),front)
            if self.style == 0:
                for j in range(4):
                    self.bar(side*(w/2-.35),j*.27-.4,front-.01,.19,.104,.039,6,.02)
            elif self.style == 1:
                self.bar(side*(w/2-.29),0,front-.012,.076,h-2.45,.056,13)
            elif self.style == 2:
                self.bar(side*(w/2-.34),0,front-.012,.14,h-3,.057,6)
                self.bar(side*(w/2-.34),side*.61,front+.04,.064,h-4.6,.035,2)
            else:
                for end in (-1,1):
                    x,y = side*(w/2-.17),end*h*.266
                    self.bar(x,y,front-.83,.32,1.51,.95,14,.07)
                    for j in (-1,0,1):
                        self.bar(x,y+j*.205,front+.118,.208,.086,.025,2,.01,.5)

    def label(self,word,y,d,height):
        # Raised lettering uses the built-in font and no external font assets.
        bpy.ops.object.text_add()
        obj = bpy.context.object
        obj.data.body = word
        obj.data.space_character = 1.24
        obj.data.resolution_u = 3
        obj.data.extrude = .012
        bpy.ops.object.convert(target='MESH')
        mesh = obj.data
        mesh.calc_loop_triangles()
        xx,yy,_ = zip(*(v.co for v in mesh.vertices))
        factor = height/(max(yy)-min(yy))
        start = len(self.xyz)
        for v in mesh.vertices:
            u,z,t = v.co
            self.xyz.append(((u-(min(xx)+max(xx))/2)*factor,-d-t,y+(z-(min(yy)+max(yy))/2)*factor))
        for tri in mesh.loop_triangles:
            self.face([start+i for i in tri.vertices],5)
        bpy.data.objects.remove(obj,do_unlink=True)

    def microphone(self):
        self.cabinet(6,9,-1.5,.14)
        # U-shaped suspension, hinge pins and a ribbed capsule grille.
        self.bar(0,-2.13,.127,.55,.34,.32,4,.11)
        self.bar(0,-2.15,.32,3.9,.36,.4,14,.155)
        for side in (-1,1):
            self.bar(side*1.86,-.51,.33,.316,3.61,.39,4,.14)
            self.bar(side*1.68,.85,.39,.67,.54,.38,6,.08)
            self.lathe(side*1.855,.85,[(.305,.7,1),(.305,.79,14),(.245,.85,4),(.142,.86,1)],16)
        self.bar(0,1.045,.125,3.015,4.98,.804,6,1.4)
        self.bar(0,1.045,.91,2.84,4.76,.31,4,1.35)
        self.bar(0,1.045,1.204,2.57,4.51,.103,1,1.25)
        for j in range(-6,7):
            dy = j*.307
            edge = sqrt(1.25**2-max(0,abs(dy)-.93)**2)
            for side in (-1,1):
                self.bar(side*edge*.5,1.045+dy,1.298,edge,.123,.157,4,.06)
        self.bar(0,1.045,1.29,.232,4.28,.172,14,.102)
        self.lathe(0,1.045,[(.314,1.425,1),(.31,1.47,6),(.24,1.49,2),(.145,1.5,13)],20)
        # The raised badge sits ahead of the yoke, clear even from above.
        self.bar(0,-3.36,.126,2.98,1.037,.61,1,.135)
        self.label('MIC',-3.36,.74,.626)
        for side in (-1,1):
            self.bar(side*1.805,-3.36,.134,.15,.634,.069,2)

    def speaker(self):
        self.cabinet(10,12,-2,.3)
        driver = len(self.xyz)
        # Recessed cone with rubber surround, stepped bezel and convex dust cap.
        self.lathe(0,1.07,[(3.99,.28,1),(3.99,.61,6),(3.9,.75,14),(3.64,.75,6),
            (3.565,.945,4),(3.49,.945,2),(3.42,.764,1),(3.3,.825,1),
            (3.19,1.012,6),(3.04,1.08,6),(2.89,1.01,6),(2.76,.79,1),
            (2.58,.685,7),(1.59,.43,7),(1.4,.414,1),(1.32,.705,6),
            (1.2,.95,14),(.97,1.13,14),(.65,1.26,14),(.31,1.32,14),(.075,1.34,14)],48)
        for i in range(8):
            a=(i+.5)*pi/4
            self.fastener(3.77*cos(a),1.07+3.77*sin(a),.75)
        # Arched impact bars guard the driver without masking the cone.
        for x in (-1.97,1.97):
            for side in (-1,1):
                self.bar(x,1.07+side*3.246,.724,.456,.441,1.024,6,.07)
                self.bar(x,1.07+side*3.246,1.72,.41,.392,.215,14,.06)
            self.bar(x,1.07,1.68,.23,6.55,.32,4,.1)
        # Keep the cone round on the original square Sound Emitter housing.
        self.xyz[driver:] = [(x*5/6,y,z) for x,y,z in self.xyz[driver:]]
        self.bar(0,-4.259,.27,5.48,1.277,.19,1,.148)
        self.label('SPEAKER',-4.259,.463,.635)
        for side in (-1,1):
            for j in range(4):
                self.bar(side*3.59,-4.646+j*.256,.284,1.28,.165,.068,1,.065)
                self.bar(side*3.59,-4.598+j*.256,.33,1.154,.065,.071,14)
        self.xyz = [(x,y*.8,z*5/6) for x,y,z in self.xyz]

    def save(self,slug,dims):
        name = slug + ('' if self.style == 0 else '_'+styles[self.style])
        for values,span in zip(zip(*self.xyz),dims):
            assert abs(min(values)+span/2)<.0001 and abs(max(values)-span/2)<.0001, name
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.xyz,[],self.faces)
        mesh.update()
        assert not mesh.validate()
        mesh.materials.append(material)
        uv = mesh.uv_layers.new()
        for poly,slot in zip(mesh.polygons,self.slots):
            for loop in poly.loop_indices:
                x,y,z = self.xyz[mesh.loops[loop].vertex_index]
                uv.data[loop].uv = ((slot%4+.5+.37*sin(x*.79+y*.43))/4,
                                    (slot//4+.5+.37*sin(z*.83-y*.53))/4)
        obj = bpy.data.objects.new(name,mesh)
        bpy.context.scene.collection.objects.link(obj)
        bpy.ops.object.select_all(action='DESELECT')
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
        bpy.ops.export_scene.fbx(filepath=str(field/(name+'.fbx')),use_selection=True,
            axis_forward='-Y',axis_up='Z',bake_anim=False,mesh_smooth_type='OFF')
        mesh.calc_loop_triangles()
        print(name, len(mesh.loop_triangles), 'triangles')
        bpy.data.objects.remove(obj,do_unlink=True)
        doc = """<!-- kv3 encoding:text:version{e21c7f3c-8a33-41c5-9977-a76d3a32aa0d} format:modeldoc29:version{3cec427c-1b0e-4d48-a90a-0436f33a6041} -->
{
 rootNode = {
 _class = "RootNode"
 children = [
 { _class = "MaterialGroupList" children = [
 { _class = "DefaultMaterialGroup" remaps = [ { from = "enamel.vmat" to = "circuit/field/STYLE.vmat" } ] use_global_default = false }
 ] },
 { _class = "RenderMeshList" children = [
 { _class = "RenderMeshFile" name = "field" filename = "circuit/field/SLUG.fbx" import_scale = 0.01 }
 ] }
 ]
 }
}
"""
        (field/(name+'.vmdl')).write_text(doc.replace('STYLE',styles[self.style]).replace('SLUG',name),newline='\n')


for index in range(4):
    mic = Casting(index)
    mic.microphone()
    mic.save('microphone',(6,3,9))
    speaker = Casting(index)
    speaker.speaker()
    speaker.save('sound_emitter',(10,3.2,10))
