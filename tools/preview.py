"""Recompose the HUD from the shipped PNGs. Pass --bake after a Blender render."""
import math
import sys
import os
from pathlib import Path
from functools import lru_cache

from art import (np, Image, ImageDraw, ImageFilter, AA, ROOT, ASSETS, canvas,
                 tint, bake, INK, CREAM, GOLD, MINT)
from PIL import ImageFont
from layout import NAMES, COLORS, ORDER, EDGES, ARCS, INNER, OUTER, TRACK, HINGE, BORDER

OUT = ROOT/'docs/preview'
PINK = '#ff4060'
FONTS = Path(os.environ.get('WINDIR','C:/Windows'))/'Fonts'


@lru_cache(None)
def asset(name):
    with Image.open(ASSETS/(name+'.png')) as im:
        return im.convert('RGBA')


def put(bg,im,x,y,size=None):
    if size:
        im = im.resize((size,size),AA)
    bg.alpha_composite(im,(round(x-im.width/2),round(y-im.height/2)))


def shadow(im,radius,opacity=.85):
    return tint(im.getchannel('A').filter(ImageFilter.GaussianBlur(radius)),'#080311',opacity)


def label(im,xy,text,h,color=CREAM,font='impact',maxw=1800,stroke=0):
    x,y = xy
    f = ImageFont.truetype(str(FONTS/(font+'.ttf')),h)
    d = ImageDraw.Draw(im)
    while d.textlength(text,font=f)>maxw:
        h -= 1
        f = ImageFont.truetype(str(FONTS/(font+'.ttf')),h)
    box = d.textbbox((0,0),text,font=f)
    p = (round(x-(box[2]+box[0])/2),round(y-(box[3]+box[1])/2))
    if stroke:
        d.text((p[0],p[1]+stroke),text,font=f,fill=INK,stroke_width=stroke,stroke_fill=INK)
    d.text(p,text,font=f,fill=color,stroke_width=stroke,stroke_fill=INK)


def emblem(k):
    x,y = k%4*256,k//4*256
    return asset('emblems').crop((x,y,x+256,y+256))


def disc(layout,win=None,turn=0):
    n = len(layout)
    y,x = np.ogrid[-511.5:512,-511.5:512]
    radius = np.hypot(x,y)
    edges = np.radians(EDGES)
    angle = (np.arctan2(x,-y)-edges[0])%math.tau + edges[0]
    index = np.searchsorted(edges,angle,side='right')-1
    # Radial colour stops plus a recessed edge under each brass divider.
    pal = np.array([list(bytes.fromhex(COLORS[k])) for k in layout])
    value = np.interp(radius,[INNER,181,255,339,386,405,OUTER],[.28,.6,.94,1,.78,.36,.25])
    dist = np.minimum(angle-edges[index],edges[index+1]-angle)*radius
    value *= np.interp(dist,[0,4,14],[.32,.55,1])
    rgb = pal[index]*value[:,:,None]
    rare = layout.index(7)
    shine = .18+.72*(.5+.5*np.cos(radius/30+(angle-edges[rare])*16))**2
    rgb += ((index==rare)*shine)[:,:,None]*(np.array([255,247,158])-rgb)
    for delta,c in [(3.6-dist,'6B3426'),(2.1-dist,'FFCD70'),
                    (1-np.abs(radius-385),'FFE099')]:
        mask = np.clip(delta+.5,0,1)[:,:,None]
        rgb += mask*(np.array(list(bytes.fromhex(c)))-rgb)
    gap = np.maximum(0,np.maximum(edges[rare]-angle,angle-edges[rare+1]))
    rgb += (.34*np.maximum(0,1-gap/.066)*(index!=rare))[:,:,None]*(np.array([255,195,40])-rgb)
    if win is not None:
        rgb *= np.where(index==win,1.12,.2)[:,:,None]
    im = Image.fromarray(rgb.clip(0,255).astype('uint8'))
    im.putalpha(Image.fromarray((((radius>=INNER)&(radius<=OUTER))*255).astype('uint8')))
    d = ImageDraw.Draw(im)
    for i,k in enumerate(layout):
        a = (edges[i]+edges[i+1])/2
        arc = math.radians(ARCS[i])
        def at(r,s=0):
            return round(512+r*math.sin(a)+s*math.cos(a)),round(512-r*math.cos(a)+s*math.sin(a))
        if arc>.15:
            dark = win not in (None,i)
            d.polygon([at(172),at(207,10),at(225),at(207,-10)],fill='#332613' if dark else '#ffc060',outline=INK,width=2)
            d.polygon([at(192),at(207,4),at(216),at(207,-4)],fill='#333129' if dark else CREAM)
        r = np.interp(arc,[.125,.45],[356,TRACK])
        badge = emblem(k).resize((round(min(136,r*arc)*(1.2 if i==win else 1)),)*2,AA)
        if win not in (None,i):
            badge = Image.merge('RGBA',[c.point(lambda v:v//5) for c in badge.split()[:3]]+[badge.getchannel('A')])
        badge = badge.rotate(turn,Image.Resampling.BICUBIC,expand=True)
        bx,by = at(r)
        put(im,shadow(badge,4),bx,by+6)
        put(im,badge,bx,by)
    return im


GLOW = {None: '#ff1659', 'good': '#21f59b', 'bad': '#ff2414', 'none': '#788ca5'}


def wheel(bg,x,y,size,phase='a',win=None,mood=None):
    # Draw once in native dial coordinates. Keep the hub and pointer upright.
    face = canvas(1280)
    put(face,tint(asset('glow').getchannel('A'),GLOW[mood],.43 if mood=='none' else 1),640,640,1280)
    turn = -(EDGES[win]+ARCS[win]*.3) if win is not None else 0
    # The dial and rim turn together. Badges stay upright in the game.
    for part in (disc(ORDER,win,turn),asset('rim'),*([] if mood=='none' else [asset('bulbs_'+phase)])):
        put(face,part.rotate(-turn,Image.Resampling.BICUBIC),640,640)
    for key,cy in [('hub_'+mood if mood else 'hub',640),('pointer',640-HINGE)]:
        obj = asset(key)
        put(face,shadow(obj,8),640,cy+9)
        put(face,obj,640,cy)
    put(bg,face,x,y,round(size*1.25))


def room():
    # Original level stand-in. Perspective ribs, utility runs, hanging lamps and freight.
    bg = Image.new('RGBA',(1920,1080),'#10151d')
    d = ImageDraw.Draw(bg)
    def p(x,y,z):
        return (round(990+x/z),round(492+y/z))
    def panel(x,y,u,v,a,b,c):
        d.polygon([p(x,y,a),p(u,v,a),p(u,v,b),p(x,y,b)],c)
    def box(x,y,w,h,z,length,front,top,side):
        q = x if x>0 else x+w
        panel(x,y,x+w,y,z,z+length,top)
        panel(q,y,q,y+h,z,z+length,side)
        d.rectangle([p(x,y,z),p(x+w,y+h,z)],front)
    panel(-960,566,960,566,.7,8,'#2e3737')
    panel(-960,-630,960,-630,.7,8,'#181f25')
    for x in range(-960,961,240):
        panel(x-3,566,x+3,566,.7,8,'#171c23')
    for z in reversed([.88,1.3,1.86,2.61,3.8,5.6]):
        panel(-960,566,960,566,z,z+.016,'#141921')
        panel(-960,-610,960,-610,z,z+.13,'#0e1118')
        for s in (-1,1):
            panel(960*s,-615,960*s,565,z,z*1.5,'#424347')
            panel(957*s,58,957*s,565,z,z*1.5,'#163535')
            panel(954*s,33,954*s,62,z,z*1.5,'#ab713f')
            panel(928*s,-600,928*s,565,z,z+.08,'#161c24')
            for j in range(3):
                x = (621+91*j)*s
                panel(x-37,-523,x+37,-523,z,z*1.5,'#4e3025')
                panel(x-20,-519,x,-519,z,z*1.5,'#95603a')
                panel(x-42,-508,x+42,-508,z,z+.055,'#121820')
    for x,y,z in [(-648,-285,1.04),(501,-295,1.62),(-280,-320,2.3)]:
        u,v = p(x,y,z)
        r = round(60/z)
        d.line([(u,0),(u,v)],'#0a0c11',7)
        d.ellipse((u-r*.67,v-r*.4,u+r*.67,v+r*.42),'#ffe3ac')
        d.polygon([(u-r,v),(u-r*.34,v-r*.65),(u+r*.34,v-r*.65),(u+r,v)],'#17181a')
        d.line([(u-r,v),(u+r,v)],'#d49352',4)
        l = canvas(1920,1080)
        ld = ImageDraw.Draw(l)
        ld.polygon([(u-r,v),(u+r,v),(u+6*r,v+12*r),(u-6*r,v+12*r)],'#ffb7582d')
        ld.ellipse((u-1.6*r,v-r,u+1.6*r,v+2*r),'#ffb45788')
        bg.alpha_composite(l.filter(ImageFilter.GaussianBlur(r*.7)))
    for x,z,w,h in [(-861,1.64,307,244),(-930,1.12,350,312),(-902,1.14,256,534),
                    (523,1.4,308,355),(634,.91,277,236)]:
        y = 566-h
        height = min(234,h)
        box(x,y,w,height,z,.32,'#49362c','#685442','#30282a')
        for q in (x+12,x+w-44):
            box(q,y,32,height,z-.007,.01,'#211d21','#463125','#101118')
        for v in (y+8,y+height-29):
            box(x,v,w,21,z-.009,.01,'#292226','#785b38','#101118')
    bg = bg.filter(ImageFilter.GaussianBlur(5))
    y,x = np.ogrid[:1080,:1920]
    v = np.maximum(.25,1-.42*((x-960)/960)**2-.48*((y-520)/540)**2)
    a = np.array(bg)
    a[:,:,:3] = a[:,:,:3]*(v*.78)[:,:,None]
    return Image.fromarray(a)


def wings(bg,x,y,offset,scale):
    d = ImageDraw.Draw(bg)
    for s in (-1,1):
        for j,w in [(-1,53),(0,82),(1,53)]:
            start = x+s*(offset+scale*abs(j)*5)
            v = y+j*scale*12
            d.line([(start,v),(start+s*scale*w,v)],GOLD if j==0 else PINK,round(scale*5))
        u = x+s*(offset+scale*102)
        d.polygon([(u,y-14*scale),(u+8*scale,y),(u,y+14*scale),(u-8*scale,y)],CREAM)


def nine_slice(w,h,mood):
    im = canvas(w,h)
    src = asset('card_'+mood)
    def axis(a,b):
        l = BORDER
        return [(0,l,0,l),(l,a-l,l,b-l),(a-l,a,b-l,b)]
    for x,X,u,U in axis(src.width,w):
        for y,Y,v,V in axis(src.height,h):
            im.alpha_composite(src.crop((x,y,X,Y)).resize((U-u,V-v)),(u,v))
    return im


def main():
    if '--bake' in sys.argv:
        bake()
    OUT.mkdir(exist_ok=True,parents=True)
    backdrop = room()
    def save(im,key):
        im.convert('RGB').save(OUT/(key+'.png'))

    bg = backdrop.copy()
    wheel(bg,960,550,750)
    wings(bg,960,83,242,1.1)
    label(bg,(960,83),"MAX'S LAST SPIN",74,stroke=4)
    d = ImageDraw.Draw(bg)
    d.rounded_rectangle((828,962,970,1025),10,'#b97932',INK,3)
    d.rounded_rectangle((828,960,970,1017),10,CREAM,INK,3)
    label(bg,(899,988),'SPACE',37,INK)
    label(bg,(1045,991),'SPIN',53,GOLD,stroke=3)
    save(bg,'wheel')

    bg = backdrop.copy()
    wheel(bg,1710,540,300,'b')
    label(bg,(1710,348),"MAX'S LAST SPIN",33,stroke=2)
    label(bg,(1710,724),'Waiting for MAX',24,GOLD,'segoeuib',stroke=2)
    save(bg,'living')

    for key,win,mood,title,detail,color in [
            ('result',7,'good','LIFE INSURANCE','The team gets $5K.',MINT),
            ('result-bad',1,'bad','HUNGRY MONSTER','A monster heard the death rattle.','#ff7d6b'),
            ('result-none',3,'none','NOTHING','Better luck next life.','#c9d3df')]:
        bg = backdrop.copy()
        wheel(bg,960,550,750,'a',win,mood)
        label(bg,(960,83),"MAX'S LAST SPIN",74,stroke=4)
        put(bg,nine_slice(838,250,mood),960,870)
        put(bg,emblem(ORDER[win]),682,870,158)
        label(bg,(1050,800),'MAX',27,GOLD,'segoeuib')
        label(bg,(1050,860),title,61,color,maxw=510)
        label(bg,(1050,927),detail,32,CREAM,'segoeuib',510)
        save(bg,key)

    bg = Image.new('RGBA',(1440,820),'#101521')
    label(bg,(720,65),'DEATH LOTTERY',48,CREAM)
    wings(bg,720,65,167,.8)
    for i,name in enumerate(NAMES):
        x = 231+326*(i%4)
        y = 231+(i//4)*331
        put(bg,emblem(i),x,y,180)
        label(bg,(x,y+124),name,27,CREAM,'segoeuib',310)
        d = ImageDraw.Draw(bg)
        d.rounded_rectangle((x-46,y+153,x+46,y+205),10,'#'+COLORS[i])
        put(bg,emblem(i),x,y+179,40)
    save(bg,'emblems')


if __name__=='__main__':
    main()

