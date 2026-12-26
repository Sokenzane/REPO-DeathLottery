"""Condemned casino wheel. Z up, front faces -Y, scale 512 px/m."""
import math
from math import sin, cos, pi, tau
from random import Random
import bpy
import bmesh
from mathutils import Vector

S = 512
PARTS = ('rim','bulbs_a','bulbs_b','wedges','hub','pointer')
# sRGB, metallic, roughness, emission, wear frequency
FINISH = {
    'brass': ('E89939',.73,.32,0,29),
    'gold': ('FFBF51',.7,.24,0,0),
    'chrome': ('C6D9E4',.9,.2,0,0),
    'steel': ('485262',.78,.3,0,36),
    'iron': ('231A29',.52,.38,0,18),
    'wine': ('792134',.45,.32,0,22),
    'felt': ('094646',.18,.54,0,48),
    'bone': ('FBE7BD',.03,.39,0,0),
    'socket': ('170F20',.08,.67,0,0),
    'crack': ('442936',.1,.6,0,0),
    'ruby': ('BE112F',.38,.2,0,0),
    'pink': ('FF124E',.05,.23,3,0),
    'aqua': ('18FFD5',.1,.18,2.4,0),
    'halo': ('FFAD24',.12,.21,4,0),
    'lamp': ('FFB440',.08,.2,5,0),
    'filament': ('FFE8A3',.04,.19,7,0),
    'ash': ('93A1B5',.05,.6,0,0),
    'dead': ('723B31',.36,.22,0,0),
}


def material(name,color,metal,rough,emit,wear):
    m = bpy.data.materials.new(name)
    nt = m.node_tree
    bs = nt.nodes['Principled BSDF']
    c = tuple(((int(color[i:i+2],16)/255+.055)/1.055)**2.4 for i in (0,2,4))
    bs.inputs['Base Color'].default_value = (*c,1)
    bs.inputs['Metallic'].default_value = metal
    bs.inputs['Roughness'].default_value = rough
    if emit:
        bs.inputs['Emission Color'].default_value = (*c,1)
        bs.inputs['Emission Strength'].default_value = emit
    if wear:
        noise = nt.nodes.new('ShaderNodeTexNoise')
        nt.links.new(nt.nodes.new('ShaderNodeTexCoord').outputs['Object'],noise.inputs['Vector'])
        noise.inputs['Scale'].default_value = wear
        noise.inputs['Detail'].default_value = 5
        ramp = nt.nodes.new('ShaderNodeValToRGB')
        for e,p,k in zip(ramp.color_ramp.elements,(.32,.61),((.68,1.05) if wear==48 else (.27,1.15))):
            e.position = p
            e.color = (*[v*k for v in c],1)
        nt.links.new(noise.outputs[0],ramp.inputs[0])
        nt.links.new(ramp.outputs[0],bs.inputs['Base Color'])
        bump = nt.nodes.new('ShaderNodeBump')
        bump.inputs['Distance'].default_value = .002
        bump.inputs['Strength'].default_value = .32
        nt.links.new(noise.outputs[0],bump.inputs['Height'])
        nt.links.new(bump.outputs[0],bs.inputs['Normal'])
    return m


def polar(r,a,d,t=0):
    return (r*sin(a)+t*cos(a),r*cos(a)-t*sin(a),d)


def world(p):
    x,z,d = p
    return Vector((x,-d,z))/S


class Wheel:
    def __init__(self):
        self.groups = {}
        self.mats = {}

    def mesh(self,name,key,vertices,faces,bevel=0,smooth=False,sub=0):
        me = bpy.data.meshes.new(name)
        me.from_pydata([world(v) for v in vertices],[],faces)
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bm.to_mesh(me)
        bm.free()
        if key not in self.mats:
            self.mats[key] = material(key,*self.finishes[key])
        me.materials.append(self.mats[key])
        obj = bpy.data.objects.new(self.part+'.'+name,me)
        bpy.context.collection.objects.link(obj)
        obj['node'],obj['mat'] = self.part,key
        self.groups[self.part].append(obj)
        if smooth:
            for p in me.polygons:
                p.use_smooth = True
        if bevel:
            mod = obj.modifiers.new('Rolled edge','BEVEL')
            mod.width = bevel/S
            mod.segments = 3
            mod.harden_normals = True
            if not smooth:
                obj.modifiers.new('Face highlights','WEIGHTED_NORMAL')
        if sub:
            mod = obj.modifiers.new('Sculpt','SUBSURF')
            mod.levels = mod.render_levels = sub
        return obj

    def rings(self,name,key,rows,closed=False,**kw):
        n = len(rows[0])
        count = len(rows)
        f = []
        for j in range(count if closed else count-1):
            a,b = j*n, ((j+1)%count)*n
            for i in range(n):
                k = (i+1)%n
                f.append((a+i,a+k,b+k,b+i))
        if not closed:
            f.extend([tuple(range(n)),tuple(range(n*(count-1),n*count))])
        return self.mesh(name,key,[v for r in rows for v in r],f,**kw)

    def lathe(self,name,key,profile,x=0,z=0,n=128,**kw):
        rows = [[(x+r*cos(i*tau/n),z+r*sin(i*tau/n),d) for i in range(n)] for r,d in profile]
        return self.rings(name,key,rows,**kw)

    def band(self,name,key,r,w,d,h,b=1):
        self.lathe(name,key,[(r,d),(r+w,d),(r+w,d+h),(r,d+h)],closed=True,bevel=b,n=192)

    def plate(self,name,key,points,d,h,b=1):
        return self.rings(name,key,[[(x,z,y) for x,z in points] for y in (d,d+h)],bevel=b)

    def tube(self,name,key,path,w,loop=False):
        rows = []
        for i,p in enumerate(path):
            a = Vector(path[i-1 if i or loop else 0])
            b = Vector(path[(i+1)%len(path) if loop else min(i+1,len(path)-1)])
            t = (b-a).normalized()
            u = t.cross(Vector((0,0,1))).normalized()
            v = u.cross(t)
            rows.append([Vector(p)+w*(u*cos(j*tau/10)+v*sin(j*tau/10)) for j in range(10)])
        return self.rings(name,key,rows,closed=loop,smooth=True)

    def arc(self,name,key,r,d,w,a=0,b=tau):
        loop = b-a >= tau
        n = max(6,int((b-a)*25))
        self.tube(name,key,[polar(r,a+(b-a)*i/n,d) for i in range(n+int(not loop))],w,loop)

    def rim(self):
        self.lathe('Cast housing','iron',[(406,-44),(478,-44),(494,-32),(494,0),
                 (485,19),(475,26),(427,26),(408,15)],closed=True,bevel=3,n=192)
        self.band('Fender','brass',477,14,9,15,3)
        self.arc('Rolled chrome','chrome',490,17,3)
        self.band('Marquee','wine',425,48,20,10,3)
        self.band('Inner lip','brass',406,26,10,21,4)
        self.arc('Trim','gold',430,31,3)
        self.arc('Race','iron',415,31,7)
        self.arc('Neon','aqua',415,36,3.8)
        self.arc('Fillet','chrome',406,29,2.6)
        self.arc('Outer bead','gold',467,31,3)
        for i in range(12):
            a = tau*(i+.5)/12
            self.arc('Bent glass','pink',477,31,5,a+.037,a+pi/6-.037)
            pts = [(400,-8),(414,-15),(468,-12),(480,-21),(500,-16),(505,0),
                   (500,16),(480,21),(468,12),(414,15),(400,8)]
            self.plate('Cleat','brass',[polar(r,a,0,t)[:2] for r,t in pts],25,17,4)
            self.plate('Enamel','iron',[polar(r,a,0,t)[:2] for r,t in
                       [(431,0),(449,-8),(475,0),(449,8)]],42,3,1)
            x,z,_ = polar(489,a,0)
            self.lathe('Bolt','steel',[(9,42),(9,48),(7,50)],x,z,n=6,bevel=1)
            x,z,_ = polar(412,a,0)
            self.lathe('Stop peg','chrome',[(16,41),(16,47),(10,52),(10,73),(15,76),
                       (15,84),(12,87)],x,z,n=16,bevel=1.5)
            self.lathe('Peg cap','gold',[(9,86),(9,89)],x,z,n=16,bevel=1)
        for i in range(24):
            x,z,_ = polar(450,(i+.5)*tau/24,0)
            self.lathe('Socket','brass',[(22,28),(22,38),(20,42),(16,42),(15,38)],x,z,n=24,bevel=1)
            self.lathe('Amber glass','dead',[(16,37),(16,44),(13,52),(8,56),(3,57)],x,z,n=20,smooth=True)
            if i==15:
                for path in [[(-11,10,49),(-4,7,56),(-6,1,58),(4,-2,58),(1,-7,57),(9,-11,50)],
                             [(4,-2,58),(8,4,56),(13,5,50)]]:
                    self.tube('Shattered','socket',[(x+u,z+v,d) for u,v,d in path],1.9)

    def lamps(self,phase):
        for i in range(phase,24,2):
            if i==15:
                continue
            x,z,_ = polar(450,(i+.5)*tau/24,0)
            self.lathe('Live','lamp',[(16.5,38),(16.5,45),(14,53),(10,57),(5,59)],x,z,n=24,smooth=True)
            self.lathe('Hot spot','filament',[(11,56),(9,59),(4,61)],x,z,n=20,smooth=True)

    def wedges(self):
        for i,k in enumerate(self.layout.ORDER):
            a = self.layout.EDGES[i]*tau/360
            key = self.layout.NAMES[k]
            self.finishes[key] = (self.layout.COLORS[k],.18,.44,0,48)
            edge = [a+j/12*self.layout.ARCS[i]*tau/360 for j in range(13)]
            self.plate(key,key,[polar(r,t,0)[:2] for r,angles in
                       [(self.layout.OUTER,edge),(70,edge[::-1])] for t in angles],-24,24,2)
            self.tube('Divider','gold',[polar(r,edge[0],1) for r in (90,409)],3)

    def skull(self):
        # Flattened cheek planes roll back into a broad forehead.
        rows = []
        for z,w,d,f in [(-66,45,103,23),(-57,57,108,36),(-42,65,112,40),
                        (-38,97,96,39),(-22,106,99,47),(-8,95,96,51),
                        (20,111,97,61),(57,108,96,63),(82,89,95,53),
                        (99,56,89,43),(106,24,84,29),(106,6,83,9)]:
            def curve(t):
                return math.copysign(abs(t)**.76,t)
            rows.append([(w*curve(cos(a)),z,d+f*curve(sin(a))) for a in [j*tau/32 for j in range(32)]])
        skull = self.rings('Cranium','bone',rows,smooth=True,sub=2)
        cuts = []
        eye = [(13,10),(21,26),(47,36),(74,43),(86,27),(87,1),
               (75,-21),(55,-29),(30,-25),(17,-12)]
        for sign in (-1,1):
            shape = [(x*sign,z) for x,z in eye]
            cuts.append(self.rings('Orbit tool','iron',[[(x,z,y) for x,z in shape]
                                   for y in (70,74,176,183)],smooth=True,sub=2))
            self.rings('Hollow','socket',[[(x,z,y) for x,z in shape]
                       for y in (85,95,112,115)],smooth=True,sub=2)
            x = sign*49
            star = [(x+u,v+3) for u,v in [(0,18),(4,5),(14,0),(4,-4),(0,-18),(-4,-5),(-14,0),(-4,5)]]
            if self.mood == 'good':
                arc = [(x+19*cos(a),19*sin(a)-6,119) for a in [pi*j/14 for j in range(15)]]
                self.tube('Smiling eye','pink',arc,5)
                self.tube('Core','filament',[(u,v,d+4) for u,v,d in arc[1:-1]],1.8)
            elif self.mood == 'bad':
                glare = [(-24,-8),(20,20),(22,-6),(2,-17)]
                self.plate('Glare','pink',[(x+sign*u,v) for u,v in glare],115,4,.65)
                self.plate('Core','filament',[(x+sign*u,v) for u,v in [(-3,-6),(8,1),(9,-7),(3,-10)]],119,1,.25)
            elif self.mood == 'none':
                for t in (-1,1):
                    self.tube('Crossed eye','ash',[(x+t*w*15,w*17,118) for w in (-1,0,1)],4.5)
            else:
                self.plate('Jackpot glint','pink',star,115,4,.65)
                self.plate('Core','filament',[(x,10),(x+3,3),(x,-4),(x-3,3)],119,1,.25)
        nose = [(-3,-8),(3,-8),(13,-32),(9,-39),(0,-35),(-9,-39),(-13,-32)]
        cuts.append(self.plate('Nose tool','iron',nose,87,100,2))
        self.plate('Nasal cavity','socket',nose,101,18,2)
        for o in cuts:
            mod = skull.modifiers.new('Carve','BOOLEAN')
            mod.operation = 'DIFFERENCE'
            mod.object = o
        graph = bpy.context.evaluated_depsgraph_get()
        old = skull.data
        skull.data = bpy.data.meshes.new_from_object(skull.evaluated_get(graph))
        skull.modifiers.clear()
        bpy.data.meshes.remove(old)
        for o in cuts:
            me = o.data
            self.groups[self.part].remove(o)
            bpy.data.objects.remove(o,do_unlink=True)
            bpy.data.meshes.remove(me)
        # A chipped temple. Project the fissure onto the curved surface.
        for points in [[(-54,91),(-39,75),(-46,67),(-27,48),(-31,61),(-27,64)],
                       [(-39,75),(-23,78),(-18,83)],[(94,56),(81,54),(74,48)]]:
            line = []
            for x,z in points:
                hit,p,_,_ = skull.ray_cast(world((x,z,200)),Vector((0,1,0)))
                if hit:
                    line.append((x,z,-p.y*S+.5))
            if len(line)>1:
                self.tube('Fissure','crack',line,1.8)
        self.plate('Grin','socket',[(-75,-41),(75,-41),(53,-90),(0,-99),(-55,-90)],79,31,9)
        rng = Random(1977)
        for i in range(-3,4):
            x = i*20
            z = -69+i*i*1.8+rng.uniform(-2,2)
            d = 127-1.6*i*i
            rows = []
            for h,w,t in [(-21,6,9),(-18,10,16),(13,11,18),(20,9,13)]:
                rows.append([(x+w*u+i*h*.087,z+h-u*i*1.3,d+t*v) for u,v in
                             [(-1,-1),(1,-1),(1,.65),(.75,1),(-.75,1),(-1,.65)]])
            self.rings('Ivory' if i!=2 else 'Lucky tooth','bone' if i!=2 else 'gold',
                       rows,smooth=True,sub=1)

    def hub(self):
        self.lathe('Boss','brass',[(143,-4),(159,10),(159,28),(151,40),(142,46),(126,47)],
                   bevel=3,n=96)
        self.arc('Outer bead','chrome',155,33,4)
        self.lathe('Inset','felt',[(139,37),(139,46),(116,55),(85,58)],bevel=2)
        self.arc('Inner bead','iron',135,49,10)
        self.arc('Death light','pink',135,54,5)
        for i in range(8):
            x,z,_ = polar(146,(i+.5)*tau/8,0)
            self.lathe('Fastener','steel',[(7,40),(7,49)],x,z,n=6,bevel=1)
        self.skull()
        self.tube('Broken mount','brass',[(-57,70,84),(-65,125,94),(-49,132,108)],5)
        for name,key,w in [('Halo rim','gold',10),('Heaven','halo',6)]:
            self.tube(name,key,[(62*cos(a)-10,119+18*sin(a)-11*cos(a),
                      (117 if key=='gold' else 125)-37*sin(a)) for a in
                      [i*tau/64 for i in range(64)]],w,True)

    def pointer(self):
        # Local origin is the axle. Swept, bevel-ground blade with a luminous spine.
        self.plate('Haft','wine',[(-87,28),(-88,5),(38,-17),(47,7)],12,23,5)
        for i in range(4):
            x = -83+i*13
            z = -x*.18
            self.plate('Binding','gold' if not i else 'brass',
                       [(x-6,z+14),(x+1,z+14),(x+6,z-14),(x-1,z-14)],13,26,2)
        rows = []
        for x,z,w in [(20,4,22),(40,-4,25),(49,-22,24),(52,-42,21),(49,-63,16),
                      (40,-82,11),(26,-99,6),(0,-118,.55)]:
            rows.append([(x+u*w,z,d) for u,d in [(-1,34),(-.45,22),(1,22),(1,46),
                                                   (.06,46)]])
        self.rings('Reaper','chrome',rows,bevel=1.2)
        self.plate('Blood groove','ruby',[(27,0),(53,-1),(70,-31),(65,-58),(47,-85),
                   (13,-108),(46,-77),(53,-53),(51,-27),(22,-15)],46,3,1)
        self.tube('Hot edge','pink',[(27,5,50),(54,-5,50),(65,-31,50),(60,-55,50),
                  (43,-83,50),(14,-108,50)],3)
        self.lathe('Hinge','brass',[(29,0),(35,18),(35,46),(30,55),(24,55)],bevel=3,n=48)
        self.arc('Hinge lip','gold',28,54,3)
        self.lathe('Garnet','ruby',[(23,52),(22,61),(15,71),(8,73)],n=10,bevel=1)
        self.plate('Inlay','halo',[(0,13),(9,0),(0,-15),(-9,0)],72,2,1)
        for o in self.groups['pointer']:
            o.location = world((0,self.layout.HINGE,98))


# Neon, then halo. The skull's face after the spin, see hub_*.png.
MOODS = {
    'good': {'pink': ('16FF92',.05,.23,3,0)},
    'bad': {'pink': ('FF1C08',.05,.23,3.4,0), 'halo': ('723B31',.36,.22,0,0)},
    'none': {'pink': ('4A3A48',.3,.4,0,0), 'halo': ('5B4A44',.36,.3,0,0)},
}


def build(parts=None,mood=None):
    """Build all or selected PARTS. Does not reset the scene, camera or lights."""
    from pathlib import Path
    from importlib.util import module_from_spec, spec_from_file_location
    spec = spec_from_file_location('layout',Path(__file__).resolve().parents[1]/'layout.py')
    wheel = Wheel()
    wheel.layout = module_from_spec(spec)
    spec.loader.exec_module(wheel.layout)
    wheel.finishes = {**FINISH,**MOODS.get(mood,{})}
    wheel.mood = mood
    selected = PARTS if parts is None else ([parts] if isinstance(parts,str) else parts)
    for name in selected:
        if name not in PARTS:
            raise ValueError(name)
        wheel.part = name
        wheel.groups[name] = []
        if name.startswith('bulbs_'):
            wheel.lamps(int(name=='bulbs_b'))
        else:
            getattr(wheel,name)()
    return wheel.groups



