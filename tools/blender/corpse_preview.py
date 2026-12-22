"""Preview the decoded BMV1/BMA1. No source geometry is used in the shots."""
import sys
import bpy
import numpy as np
from math import radians, pi
from mathutils import Vector
import gzip
from pathlib import Path
import io
import struct
from corpse import ROOT,PIVOTS


def load():
    raw=gzip.decompress((ROOT/'assets/corpse_atlas.bin.gz').read_bytes())
    assert raw[:8]==b'BMA1'+struct.pack('<i',512)
    rgb=np.frombuffer(raw[8:],'u1').reshape(512,512,3)
    f=io.BytesIO(gzip.decompress((ROOT/'assets/corpse_mesh.bin.gz').read_bytes()))
    def num():
        return struct.unpack('<I',f.read(4))[0]
    assert f.read(4)==b'BMV1' and num()==4
    meshes={}
    for expected in PIVOTS:
        name=f.read(num()).decode()
        assert name==expected
        vc,ic=num(),num()
        assert 0<vc<65536 and ic%3==0
        data=np.frombuffer(f.read(vc*32),'<f4').reshape(vc,8)
        tri=np.frombuffer(f.read(ic*4),'<i4').reshape(-1,3)
        assert np.isfinite(data).all() and tri.min()>=0 and tri.max()<vc
        assert np.allclose(np.linalg.norm(data[:,3:6],axis=1),1)
        assert np.all((data[:,6:]>=0)&(data[:,6:]<=1))
        a,b,c=data[tri,:3].transpose(1,0,2)
        normals=np.cross(b-a,c-a)
        assert np.all((normals[:,None,:]*data[tri,3:6]).sum(axis=2)>0),name
        meshes[name]=(data[:,[0,2,1]]*1000,data[:,6:],tri[:,[0,2,1]],data[:,[3,5,4]])
    assert not f.read() and sum(len(m[2]) for m in meshes.values())<3000
    return rgb,meshes


bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.render.engine='CYCLES'
sc.cycles.samples=4 if '--draft' in sys.argv else 10
sc.cycles.use_denoising=True
sc.cycles.max_bounces=4
sc.render.resolution_percentage=46 if '--draft' in sys.argv else 100
sc.render.image_settings.color_mode='RGB'
sc.world=bpy.data.worlds.new('Studio')
sc.view_settings.view_transform='AgX'
sc.view_settings.look='AgX - Medium High Contrast'
sc.render.use_stamp=False
out=ROOT/('_tmp' if '--draft' in sys.argv else 'docs/preview')
out.mkdir(exist_ok=True,parents=True)


def material(name,color,rough=.7,texture=0):
    m=bpy.data.materials.new(name)
    nt=m.node_tree
    bs=nt.nodes['Principled BSDF']
    bs.inputs['Base Color'].default_value=(*color,1)
    bs.inputs['Roughness'].default_value=rough
    if texture:
        noise=nt.nodes.new('ShaderNodeTexNoise')
        noise.inputs['Scale'].default_value=texture
        noise.inputs['Detail'].default_value=6
        nt.links.new(nt.nodes.new('ShaderNodeTexCoord').outputs['Object'],noise.inputs['Vector'])
        ramp=nt.nodes.new('ShaderNodeValToRGB')
        for e,p,f in zip(ramp.color_ramp.elements,[.31,.69],[.35,1.3]):
            e.position=p
            e.color=(*[c*f for c in color],1)
        nt.links.new(noise.outputs[0],ramp.inputs[0])
        nt.links.new(ramp.outputs[0],bs.inputs['Base Color'])
        bump=nt.nodes.new('ShaderNodeBump')
        bump.inputs['Distance'].default_value=.007
        nt.links.new(noise.outputs[0],bump.inputs['Height'])
        nt.links.new(bump.outputs['Normal'],bs.inputs['Normal'])
    return m


rgb,meshes=load()
im=bpy.data.images.new('Clockwork',512,512,alpha=False)
pixels=np.ones((512,512,4),dtype='f')
pixels[:,:,:3]=rgb/255
im.pixels.foreach_set(pixels.ravel())
im.update()


def obj(name,data,p):
    o=bpy.data.objects.new(name,data)
    sc.collection.objects.link(o)
    o.location=p
    return o


def aim(o,target):
    o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()


def light(p,w,col,size,target,angle=0):
    d=bpy.data.lights.new('Light','SPOT' if angle else 'AREA')
    d.energy=w
    d.color=col
    if angle:
        d.spot_size=radians(angle)
        d.spot_blend=.81
        d.shadow_soft_size=size
    else: d.size=size
    aim(obj('Light',d,p),target)


def clean_png(path):
    """Keep the rendered RGB scanlines and omit machine and render metadata."""
    data=path.read_bytes()
    result=bytearray(data[:8])
    pos=8
    while pos<len(data):
        end=pos+12+struct.unpack_from('>I',data,pos)[0]
        if data[pos+4:pos+8] in (b'IHDR',b'IDAT',b'IEND'):
            result.extend(data[pos:end])
        pos=end
    path.write_bytes(result)


def render(name,p,target,lens,w,h,ortho=0):
    cam=bpy.data.cameras.new(name)
    sc.camera=obj(name,cam,p)
    aim(sc.camera,target)
    cam.lens=lens
    cam.clip_start=.015
    if ortho:
        cam.type='ORTHO'
        cam.ortho_scale=ortho
    sc.render.resolution_x=w
    sc.render.resolution_y=h
    sc.render.filepath=str(out/('corpse-'+name+'.png'))
    bpy.ops.render.render(write_still=True)
    clean_png(Path(sc.render.filepath))


def cube(p,d,m,b=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=p)
    o=bpy.context.object
    for v in o.data.vertices:
        v.co=Vector([a*s for a,s in zip(v.co,d)])
    o.data.materials.append(m)
    if b:
        bevel=o.modifiers.new('Corner','BEVEL')
        bevel.width=b
    return o


def surface(name,rough,metal):
    m=material(name,(.1,.1,.1),rough)
    nt=m.node_tree
    bs=nt.nodes['Principled BSDF']
    bs.inputs['Metallic'].default_value=metal
    tex=nt.nodes.new('ShaderNodeTexImage')
    tex.image=im
    nt.links.new(tex.outputs[0],bs.inputs['Base Color'])
    return m


enamel=surface('Enamel',.39,.12)
models={}
for name,(v,uv,f,normals) in meshes.items():
    me=bpy.data.meshes.new(name)
    me.from_pydata((v*.001).tolist(),[],f.tolist())
    me.materials.append(enamel)
    me.uv_layers.new().data.foreach_set('uv',uv[f.ravel()].ravel().tolist())
    me.update()
    me.polygons.foreach_set('use_smooth',np.ones(len(f),bool))
    me.normals_split_custom_set_from_vertices(normals.tolist())
    models[name]=me


def stage(show):
    for o in list(sc.objects): bpy.data.objects.remove(o,do_unlink=True)
    for k,p in PIVOTS.items():
        o=obj(k,models[k],Vector(p)*.001+Vector((0,0,.4)))
        if k=='Jaw': o.rotation_euler.x=radians(-12 if show=='angle' else -5)
        if k=='Key': o.rotation_euler.x=radians(27)
    # Preview-only stand-in for a player-coloured head and two sprung feet.
    shell=material('Shell',(.025,.35,.32),.39)
    ink=material('Rubber',(.009,.013,.024),.34)
    white=material('Porcelain',(.94,.94,.8),.25)
    def oval(p,scale,m):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=32,ring_count=16,radius=1,location=p)
        o=bpy.context.object
        o.scale=scale
        o.data.materials.append(m)
        for f in o.data.polygons: f.use_smooth=True
        return o
    oval((0,0,.4),(.235,.212,.217),shell)
    for sign in (-1,1):
        x=.093*sign
        oval((x,.173,.46),(.108,.076,.106),ink)
        oval((x,.188,.46),(.098,.081,.099),white)
        oval((x*.82,.262,.46+sign*.012),(.041,.019,.052),ink)
        oval((x*.82+.013,.279,.48+sign*.012),(.008,.003,.009),white)
        leg=oval((x*1.35,0,.145),(.024,.024,.135),ink)
        leg.rotation_euler.y=-sign*.19
        oval((x*1.6,.035,.033),(.049,.083,.033),shell)
        oval((x*1.6,.035,.015),(.05,.082,.015),ink)


def studio():
    sc.world.color=(.09,.12,.17)
    cube((0,0,-.04),(140,140,.08),material('Slate',(.042,.064,.089),.78))
    light((.93,1.1,1.47),63,(1,.82,.65),.9,(0,0,.35))
    light((-.95,.71,.83),35,(.62,.78,1),.87,(0,0,.35))
    light((-.16,-.74,1.15),48,(.75,.9,1),.59,(0,0,.47))


requested={a for a in sys.argv[1:] if not a.startswith('--')}
for k,p in [('front',(0,2.1,.65)),('angle',(1.31,1.67,.88))]:
    if requested and k not in requested: continue
    stage(k)
    studio()
    render(k,p,(.045,.04,.48),64,1000,1000)


def scale():
    stage('scale')
    sc.world.color=(.26,.34,.42)
    light((.26,.58,.52),7,(1,.85,.68),.44,(0,0,.135))
    light((-.4,1.3,2.4),70,(1,.91,.84),2,(0,0,.8))
    # Front elevation with one shared ground plane and 30 cm graduations.
    wall=material('Stone',(.49,.61,.7))
    cube((0,-.45,1.2),(4,.08,2.8),wall)
    ink=material('Silhouette',(.012,.021,.036))
    outline=[(.035,1.80),(.079,1.779),(.096,1.739),(.099,1.67),(.105,1.66),
             (.098,1.621),(.085,1.615),(.065,1.567),(.072,1.51),(.193,1.467),
             (.227,1.44),(.251,1.365),(.279,1.191),(.305,1.119),(.323, .971),
             (.338,.939),(.342,.866),(.329,.805),(.303,.796),(.293,.843),
             (.289,.886),(.268,.848),(.261,.865),(.278,.93),(.232,1.059),
             (.216,1.152),(.175,1.25),(.154,1.115),(.17,.993),(.18,.914),
             (.173,.798),(.16,.565),(.165,.486),(.175,.394),(.16,.256),
             (.154,.119),(.167,.081),(.205,.04),(.206,0),(.078,0),
             (.075,.074),(.084,.128),(.06,.32),(.061,.423),(.045,.5),
             (.038,.605),(.017,.79),(0,.828)]
    verts=[(-.98+x,0,z) for x,z in outline+[(-x,z) for x,z in outline[-2::-1]]]
    mesh=bpy.data.meshes.new('Scale')
    mesh.from_pydata(verts,[],[list(range(len(verts)))])
    mesh.materials.append(ink)
    obj('1.80 m',mesh,(0,0,0))
    line=material('Gauge',(.018,.029,.041))
    cube((0,0,-.12),(4,.1,.24),line)
    for j in range(7):
        z=.3*j
        cube((-.495,0,z),(.095 if j in (0,1,6) else .043,.003,.006),line)
        if j in (1,6):
            font=bpy.data.curves.new('Height','FONT')
            font.body='0.30 m' if j==1 else '1.80 m'
            font.align_x='RIGHT'
            font.size=.057
            font.materials.append(line)
            label=obj('Height',font,(-.44,.01,z+.018 if j==1 else z-.016))
            label.rotation_euler=(pi/2,0,pi)
    cube((-.495,0,.9),(.003,.003,1.8),line)
    render('scale',(-.39,4,.9),(-.39,0,.9),55,1150,1150,2.1)


def corridor():
    stage('corridor')
    sc.world.color=(.0004,.0008,.0016)
    mat=material('Concrete',(.077,.086,.093),.65,33)
    trim=material('Channel',(.032,.038,.045),.38,17)
    walls=material('Plaster',(.12,.17,.19),.8,10)
    warning=material('Ochre',(.37,.16,.03),.73,42)
    red=material('Signal',(.22,.015,.003))
    lamp=red.node_tree.nodes['Principled BSDF']
    lamp.inputs['Emission Color'].default_value=(1,.045,.009,1)
    lamp.inputs['Emission Strength'].default_value=4
    for j in range(-10,9):
        for i in range(-2,4):
            cube((.43*i-.13,j*.43+.03,-.034),(.429,.429,.068),mat,.002)
    for x,s in [(-.69,1),(1.17,-1)]:
        cube((x,0,.80),(.08,10,1.6),walls)
        cube((x+s*.037,0,.053),(.044,10,.106),trim,.005)
        cube((x+s*.04,0,.36),(.006,10,.03),warning)
        cube((x+s*.13,0,.0001),(.012,10,.0002),warning)
        for j in range(5):
            y=.33-j*.94
            cube((x+s*.059,y,.8),(.07,.1,1.6),trim,.006)
            cube((x+s*.1,y,.234),(.013,.05,.105),trim,.004)
            cube((x+s*.108,y,.235),(.01,.02,.065),red,.003)
    cube((.25,-3.7,1),(2,.1,2),trim)
    light((.28,.6,1.05),10,(1,.55,.13),.42,(0,0,.3))
    light((-.39,2.2,1.58),82,(1,.82,.57),.065,(.03,0,.35),36)
    light((.05,-1.2,1.2),16,(.25,.58,1),.6,(.1,-.28,.1))
    light((.12,-2.8,.72),4,(.2,.45,1),.45,(.1,-2,.1))
    g=bpy.data.node_groups.new('Halation','CompositorNodeTree')
    sc.compositor_effects.new('Halation').node_group=g
    g.interface.new_socket(name='Image',in_out='OUTPUT',socket_type='NodeSocketColor')
    glare=g.nodes.new('CompositorNodeGlare')
    glare.inputs['Type'].default_value='Fog Glow'
    glare.inputs['Strength'].default_value=2.2
    glare.inputs['Size'].default_value=.55
    g.links.new(g.nodes.new('CompositorNodeRLayers').outputs['Image'],glare.inputs['Image'])
    g.links.new(glare.outputs['Image'],g.nodes.new('NodeGroupOutput').inputs['Image'])
    render('corridor',(.51,2.74,1.48),(.09,0,.48),45,1440,900)


if not requested or 'scale' in requested: scale()
if not requested or 'corridor' in requested: corridor()
