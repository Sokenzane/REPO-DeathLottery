"""Run the shared stage, keep its raw render and apply the Sokenzane stamp."""
import os
from pathlib import Path
import subprocess
import sys
try:
    from PIL import Image, ImageDraw
except ImportError:
    sys.path.append(str(Path(sys.base_prefix)/'Lib/site-packages'))
    from PIL import Image, ImageDraw

root=Path(__file__).resolve().parents[2]
scratch=root/'_tmp'
scratch.mkdir(exist_ok=True)
env=dict(os.environ)
subprocess.run([sys.executable,'-B',str(root.parent/'_brand/render3d.py'),str(scratch),
                'DeathLottery'],check=True,cwd=scratch,env=env)
render=scratch/'DeathLottery-raw.png'
with Image.open(render) as source:
    raw=source.convert('RGB')
assert raw.size==(512,512)
raw.info.clear()
out=root/'docs/icon'
out.mkdir(parents=True,exist_ok=True)
raw.save(out/'icon-512-raw.png')
render.unlink()
stamp=Image.new('RGBA',(1024,1024))
d=ImageDraw.Draw(stamp)
for r,c in [(110,'#a6e01a'),(90,'#120f15')]:
    d.ellipse((904-r,904-r,904+r,904+r),c)
d.polygon([(4*x,4*y) for x,y in [(238,211),(220,211),(214,217),(214,223),
    (220,229),(230,229),(232,232),(230,235),(214,235),(214,241),(232,241),
    (238,235),(238,229),(232,223),(222,223),(220,220),(222,217),(238,217)]],'#f3e7cc')
icon=raw.resize((256,256),Image.Resampling.LANCZOS)
badge=stamp.resize(icon.size,Image.Resampling.LANCZOS)
icon.paste(badge,mask=badge)
icon.save(root/'icon.png')

