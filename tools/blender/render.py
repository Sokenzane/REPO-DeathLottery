"""Run with bpy 5.3.1. Stage straight RGBA renders for tools/preview.py --bake."""
import sys
from pathlib import Path
import bpy
from mathutils import Vector
import model

out = Path(__file__).resolve().parents[2]/'_tmp'/'wheel'
out.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = 'CYCLES'
sc.cycles.device = 'CPU'
sc.cycles.samples = 12
sc.cycles.max_bounces = 3
sc.cycles.use_denoising = True
sc.render.resolution_percentage = 100
sc.render.film_transparent = True
sc.render.image_settings.file_format = 'PNG'
sc.render.image_settings.color_mode = 'RGBA'
sc.render.use_stamp = False
sc.view_settings.view_transform = 'AgX'
sc.view_settings.look = 'AgX - Medium High Contrast'
sc.view_settings.exposure = -.68
sc.world = bpy.data.worlds.new('Vault')
sc.world.color = (.19,.15,.23)
mood = sys.argv[sys.argv.index('--mood')+1] if '--mood' in sys.argv else None
groups = model.build(['hub'] if mood else None,mood)
cam = bpy.data.cameras.new('Elevation')
sc.camera = bpy.data.objects.new('Camera',cam)
sc.collection.objects.link(sc.camera)
cam.type = 'ORTHO'
sc.camera.rotation_euler = Vector((0,1,0)).to_track_quat('-Z','Y').to_euler()


def softbox(p,w,c,size):
    data = bpy.data.lights.new('Softbox','AREA')
    o = bpy.data.objects.new('Light',data)
    sc.collection.objects.link(o)
    o.location = p
    o.rotation_euler = (-Vector(p)).to_track_quat('-Z','Y').to_euler()
    data.energy,data.color,data.size = w,c,size


softbox((-1.4,-2,2),160,(1,.79,.53),1.5)
softbox((1.8,-1,.4),95,(.31,.84,1),.85)
softbox((-.7,-.45,-1.7),74,(1,.21,.25),.68)
softbox((0,-3,.4),46,(1,.84,.72),1.8)
softbox((0,.4,1.3),100,(1,.42,.18),.8)


def shoot(name,size,span,z=0):
    for k,items in groups.items():
        for o in items:
            o.hide_render = name not in (k,'assembly')
    sc.camera.location = (0,-5,z/model.S)
    cam.ortho_scale = span/model.S
    sc.render.resolution_x = sc.render.resolution_y = size
    sc.render.filepath = str(out/(name+'.png'))
    bpy.ops.render.render(write_still=True)


if mood:
    shoot('hub',768,384)
    (out/'hub.png').replace(out/f'hub_{mood}.png')
elif '--check' in sys.argv:
    shoot('assembly',1024,1136,32)
else:
    for layer in ('rim','bulbs_a','bulbs_b'):
        shoot(layer,1024,1024)
    shoot('hub',768,384)
    shoot('pointer',512,256,492)

