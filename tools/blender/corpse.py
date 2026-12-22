"""Clockwork grin and a crooked paper cone. Millimetres, front +Y, head centre at zero."""
import gzip
import struct
import numpy as np
from math import pi, sqrt
from pathlib import Path
from math import sin, cos, tau, radians
import bpy
from mathutils.bvhtree import BVHTree
import bmesh
from mathutils import Vector as V

ROOT = Path(__file__).resolve().parents[2]
PIVOTS = dict(Upper=(0,0,0), Jaw=(0,75,-153), Key=(292,82,-142), Hat=(69,0,173))
X,Y,Z = V((1,0,0)), V((0,1,0)), V((0,0,1))
parts = []


def loft(rings, colors, ends=None, cycle=False):
    """Connected profile with optional annular return. Split sharp bevels."""
    n = len(rings[0])
    faces, paint = [], []
    for i in range(len(rings) if cycle else len(rings)-1):
        a,b = i*n, (i+1)%len(rings)*n
        for j in range(n):
            k = (j+1)%n
            faces.append((a+j,a+k,b+k,b+j))
            paint.append(colors if isinstance(colors,str) else colors[i])
    if not cycle:
        last = n*(len(rings)-1)
        faces += [tuple(range(n)), tuple(range(last,last+n))]
        paint.extend(ends or [paint[0],paint[-1]])
    me = bpy.data.meshes.new(node)
    me.from_pydata([p for ring in rings for p in ring], [], faces)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    assert bm.calc_volume(signed=True)>0
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        e.smooth = e.calc_face_angle()<radians(44)
    bm.to_mesh(me)
    bm.free()
    me.update()
    me.calc_loop_triangles()
    parts.append((node,me,paint))


def profile(p,axis,rows,colors,n=12,ends=None,power=1,cycle=False,angle=0):
    """Superellipse loft. Each row gives distance, two radii and optional drift."""
    z = V(axis).normalized()
    x = Y if abs(z.x)>.99 else (X-z*z.x).normalized()
    y = z.cross(x)
    def curve(t):
        return abs(t)**power * (1 if t>0 else -1)
    ring = [(curve(cos(tau*j/n+angle)),curve(sin(tau*j/n+angle))) for j in range(n)]
    rings = []
    for t,w,*opt in rows:
        h = opt[0] if opt else w
        centre = V(p)+z*t+(V(opt[1]) if len(opt)>1 else V())
        rings.append([centre+x*(w*a)+y*(h*b) for a,b in ring])
    loft(rings,colors,ends,cycle)



def build():
    global node
    parts.clear()
    # Broad rolled gum rails. Teeth follow an elliptical arch with uneven crowns.
    for sign,node in [(1,'Upper'),(-1,'Jaw')]:
        profile((0,144,-153),Z*sign,[(38,209,127),(42,231,143),(56,242,150),
                (78,238,148),(92,218,139),(94,190,115)],
                ['wine','gum','red','coral','red'],20,['wine','wine'],.83)
        for j in range(8):
            a=(j-3.5)*.331
            p=V((206*sin(a),144+121*cos(a),-153+sign*(3+abs(j-3.5)*2)))
            enamel='gold' if j==5 and sign==1 else 'cream'
            tilt=V((.04*sin(j*14),-.13,sign))
            profile(p,tilt,[(0,24,17),(5,30,22),(37,32,24),(49,26,19)],
                    [enamel,enamel,'shade' if enamel=='cream' else 'brass'],8,power=.62)
            # Turn the wide dimension along the bite.
            from mathutils import Matrix
            r=Matrix.Rotation(-a*.73,3,'Z')
            me=parts[-1][1]
            for v in me.vertices:
                v.co=p+r@(v.co-p)
            me.update()
    node='Upper'
    profile((0,119,-150),Z,[(-50,157,92),(0,170,103),(55,167,93)],'wine',16)
    for sign in (-1,1):
        profile((0,82,-142),X*sign,[(145,68),(213,65),(224,55),(228,42),(230,32),(234,27)],
                ['wine','red','gold','brass','gold'],12)
    profile((0,82,-142),X,[(228,16),(237,19),(241,14),(301,12)],['brass','gold','gold'],10)
    node='Key'
    for sign in (-1,1):
        profile((314,82,-142+sign*44),Y,[(-9,33),(-7,48),(7,48),(10,32),(7,25),(-7,25)],
                ['gold','brass','gold','gold','brass','gold'],12,cycle=True)
    node='Hat'
    axis=V((.42,-.11,1)).normalized()
    p=V(PIVOTS[node])
    profile(p,axis,[(-19,119),(-14,144),(0,148),(11,140),(13,128),(47,112),
             (52,110),(99,89),(143,69),(148,67),(190,49),(235,28),(276,10)],
             ['wine','gold','lemon','brass','red','cream','mint','red','cream','mint','red','gold'],20)
    # Fluted pompom.
    q=p+axis*277
    rows=[]
    for h,radius in [(-43,14),(-26,38),(0,49),(29,36),(43,12)]:
        rows.append([q+V((r*cos(t),r*sin(t),h)) for j in range(20)
                     for t,r in [(tau*j/20,radius*(1 if j%2 else .8))]])
    loft(rows,['brass','gold','lemon','cream'])
    return parts


palette=dict(wine='4a122d',gum='b5143a',red='f52e52',coral='ff7983',cream='fff7dc',
             shade='e2c4a4',gold='ffb620',brass='b46a16',lemon='ffe372',mint='28ead0')


def atlas():
    y,x=np.mgrid[0:128,0:128]
    gain=(1.07-.61*y/127+.032*np.sin(x*.15)+np.random.default_rng(42).normal(0,.021,x.shape))
    rgb=np.zeros((512,512,3),'u1')
    for i,c in enumerate(palette.values()):
        u,v=i%4*128,i//4*128
        rgb[v:v+128,u:u+128]=np.clip(gain[:,:,None]*list(bytes.fromhex(c)),0,255)
    return rgb


def uv(key,u,v):
    i=list(palette).index(key)
    return ((i%4+.11+.78*u)/4,1-(i//4+.11+.78*min(1,v))/4)


def tree(parts):
    points,triangles=[],[]
    for name,me,_ in parts:
        off=len(points)
        triangles.extend(tuple(off+j for j in t.vertices) for t in me.loop_triangles)
        points.extend(v.co.copy() for v in me.vertices)
    return BVHTree.FromPolygons(points,triangles,all_triangles=True)


def occlusion(bvh,p,n,count=48):
    x=n.orthogonal().normalized()
    y=n.cross(x)
    total=0
    for i in range(count):
        a=i*pi*(3-sqrt(5))
        r=sqrt((i+.5)/count)
        v=(x*cos(a)+y*sin(a))*r+n*sqrt(1-r*r)
        d=bvh.ray_cast(p+n*.32,v,32)[3]
        if d is not None: total+=1-d/32
    return total/count


def unity(v):
    return v.x,v.z,v.y


def bake():
    parts=build()
    bvh=tree(parts)
    blob=bytearray(b'BMV1'+struct.pack('<i',len(PIVOTS)))
    count=0
    for name,pivot in PIVOTS.items():
        indices,vertices,lookup=[],[],{}
        for group,me,paint in parts:
            if group!=name: continue
            corners={}
            for t in me.loop_triangles:
                key=paint[t.polygon_index]
                ids=[]
                for l in t.loops:
                    p=me.vertices[me.loops[l].vertex_index].co
                    n=me.corner_normals[l].vector
                    token=(key,tuple(p),tuple(n))
                    if token not in corners:
                        ao=occlusion(bvh,p,n)
                        u=.5+.46*sin(p.x*.22+p.y*.13+p.z*.17)
                        v=.08+ao*.86+.09*max(0,-p.z/260)
                        corners[token]=uv(key,u,v)
                    data=struct.pack('<8f',*unity((p-V(pivot))*.001),*unity(n),*corners[token])
                    if data not in lookup:
                        lookup[data]=len(vertices)
                        vertices.append(data)
                    ids.append(lookup[data])
                indices.extend([ids[0],ids[2],ids[1]])
        count+=len(indices)//3
        blob+=struct.pack('<i',len(name))+name.encode()+struct.pack('<ii',len(vertices),len(indices))
        blob+=b''.join(vertices)+np.asarray(indices,dtype='<i4').tobytes()
        print(name,len(vertices),'vertices',len(indices)//3,'triangles',flush=True)
    print(count,'triangles')
    assert count<3000
    rgb=atlas()
    out=ROOT/'assets'
    out.mkdir(exist_ok=True)
    for kind,buf in [('atlas',b'BMA1'+struct.pack('<i',512)+rgb[::-1].tobytes()),('mesh',blob)]:
        (out/('corpse_'+kind+'.bin.gz')).write_bytes(gzip.compress(buf,mtime=0))


if __name__=='__main__':
    bake()
