"""Dial decals, silk-screen emblems and straight-alpha export."""
from pathlib import Path
import sys
import numpy as np

# The local bpy environment shares the base interpreter's Pillow installation.
sys.path.append(str(Path(sys.base_prefix)/'Lib/site-packages'))
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT/'assets'
RAW = ROOT/'_tmp/wheel'
INK, CREAM, GOLD, MINT = '#1b1024','#fff4ce','#ffbd32','#66ffce'
AA = Image.Resampling.LANCZOS


def canvas(w,h=None):
    return Image.new('RGBA',(w,h or w))


def tint(mask,color,gain=1):
    im = Image.new('RGBA',mask.size,color)
    im.putalpha(mask.point(lambda i:min(255,round(i*gain))))
    return im


def sprite(name,im):
    # Extend nearest colour through the transparent margin for bilinear sampling.
    a = np.array(im)
    known = a[:,:,3]>0
    a[~known] = 0
    for _ in range(4):
        prior = known.copy()
        for axis in (0,1):
            for shift in (-1,1):
                take = np.roll(prior,shift,axis)&~known
                a[take,:3] = np.roll(a,shift,axis)[take,:3]
                known |= take
    Image.fromarray(a).save(ASSETS/(name+'.png'),optimize=True)


def emblem(k):
    s = 4
    im = canvas(256*s)
    d = ImageDraw.Draw(im)

    def xy(pts):
        return [(round(x*s),round(y*s)) for x,y in pts]

    def line(pts,w=13,c=INK):
        d.line(xy(pts),fill=c,width=w*s,joint='curve')

    def poly(pts,c,w=12):
        d.polygon(xy(pts),fill=c)
        if w:
            line([pts[-1]]+pts+[pts[0]],w)

    def oval(box,c,w=0):
        d.ellipse(tuple(v*s for v in box),c,outline=INK,width=w*s)

    def star(x,y,r,c):
        poly([(x,y-r),(x+.27*r,y-.25*r),(x+.8*r,y),(x+.27*r,y+.25*r),
              (x,y+r),(x-.27*r,y+.25*r),(x-.8*r,y),(x-.27*r,y-.25*r)],c,0)

    def dollar(x,y):
        pts = [(x+22,y-22),(x+9,y-30),(x-12,y-30),(x-22,y-19),(x-21,y-8),
               (x+17,y+7),(x+21,y+18),(x+11,y+29),(x-11,y+29),(x-23,y+21)]
        line([(x,y-47),(x,y+47)],12)
        line(pts,15)

    if k==0:
        oval((67,23,189,72),GOLD,9)
        oval((87,41,169,54),INK)
        heart = [(128,216),(47,142),(36,116),(40,90),(58,71),(84,65),
                 (108,71),(128,90),(148,71),(172,65),(198,71),(216,90),
                 (220,116),(209,142)]
        poly(heart,'#ff3159',15)
        poly([(53,133),(128,196),(204,133),(128,206)],'#bc1647',0)
        line([(55,107),(63,91),(79,85)],9,CREAM)
        line([(128,102),(128,171)],23,CREAM)
        line([(93,136),(163,136)],23,CREAM)
    elif k==1:
        for i,col in [(2,'#218a70'),(1,CREAM),(0,MINT)]:
            y = i*22
            poly([(25,80+y),(200,37+y),(227,143+y),(52,186+y)],col)
        line([(52,98),(67,94),(76,78),(166,56),(184,68),(191,66)],6,'#16876b')
        oval((78,62,174,158),GOLD,9)
        dollar(126,110)
        star(61,124,15,INK)
        star(189,95,15,INK)
    elif k==2:
        ghost = [(43,207),(55,167),(55,108),(61,75),(77,51),(102,35),(135,30),
                 (166,38),(190,57),(202,83),(205,141),(222,197),(184,183),
                 (158,214),(126,186),(93,218),(76,193)]
        poly(ghost,'#a1f6fc',15)
        poly([(63,172),(64,93),(76,66),(102,46),(134,40),(165,48),(184,65),
              (193,93),(191,150),(161,186),(127,163),(96,190),(80,172)],CREAM,0)
        oval((84,86,111,132),INK)
        oval((148,86,175,132),INK)
        oval((115,126,144,157),INK)
    elif k==3:
        oval((26,29,181,185),GOLD,14)
        oval((49,50,157,160),'#ffdf76',6)
        dollar(101,107)
        poly([(145,98),(193,98),(193,151),(229,151),(169,222),(108,151),(145,151)],'#ff455b',13)
        line([(158,119),(158,158)],7,CREAM)
    elif k==4:
        for t in (1,-1):
            poly([(128+t*x,y) for x,y in [(38,79),(76,65),(103,26),(103,89),
                 (83,126),(47,133)]],GOLD)
        poly([(34,113),(64,71),(101,52),(155,52),(192,71),(222,113),(200,183),
              (163,212),(93,212),(56,183)],'#ff5540',15)
        for t in (1,-1):
            poly([(128+t*x,y) for x,y in [(14,114),(68,90),(56,122),(31,129)]],CREAM,9)
        poly([(62,137),(128,150),(194,137),(173,188),(83,188)],INK,6)
        for x in (94,162):
            poly([(x-15,146),(x+15,151),(x,183)],CREAM,0)
    elif k==5:
        poly([(41,84),(82,36),(153,42),(185,108),(141,224),(61,211)],'#934c5c',14)
        poly([(55,87),(87,51),(142,56),(169,109),(132,208),(75,199)],'#512543',6)
        line([(116,76),(102,172)],19,CREAM)
        line([(77,105),(148,115)],19,CREAM)
        line([(148,171),(205,149),(206,77)],17)
        poly([(196,31),(209,57),(237,52),(221,77),(231,99),(204,95),
              (186,116),(186,90),(164,80),(188,66)],GOLD,9)
        star(204,75,18,CREAM)
    elif k==7:
        oval((39,62,217,208),CREAM,15)
        poly([(73,88),(87,27),(166,68)],'#ff3159',12)
        line([(87,60),(122,48)],11,MINT)
        oval((67,13,104,50),GOLD,8)
        for x in (93,163):
            oval((x-24,98,x+24,148),INK)
            oval((x-7,106,x+7,120),CREAM)
        poly([(128,136),(117,156),(139,156)],INK,0)
        d.rounded_rectangle((47*s,158*s,209*s,229*s),27*s,'#ff3159',INK,11*s)
        d.rounded_rectangle((65*s,175*s,191*s,212*s),10*s,CREAM,INK,5*s)
        line([(68,193),(188,193)],5)
        for x in (96,128,160):
            line([(x,177),(x,211)],5)
    else:
        oval((30,30,226,226),'#b2bfd2',15)
        oval((48,45,204,192),CREAM)
        for x in (91,165):
            for t in (-1,1):
                line([(x-18,104-t*19),(x+18,104+t*19)],15)
        line([(83,175),(108,157),(148,157),(173,175)],14)
    # A thin ivory keyline keeps dark silhouettes clear on the slate wedge.
    small = im.resize((512,512),AA)
    border = small.getchannel('A').filter(ImageFilter.MaxFilter(19))
    return Image.alpha_composite(tint(border,CREAM),small).resize((256,256),AA)


# Back glow, inner bloom and hot core of the card's neon tube, one set per mood.
NEON = {'good': ('#13d98a','#0bbf74','#dcffef'), 'bad': ('#ff3a22','#ff1c08','#ffd9c9'),
        'none': ('#75869c','#3c4a5e','#d5dde8')}


def card(mood):
    tone,bloom,core = NEON[mood]
    s = 4
    im = canvas(512*s,256*s)
    d = ImageDraw.Draw(im)
    def frame(i,r,col,w):
        d.rounded_rectangle((i*s,i*s,(512-i)*s-1,(256-i)*s-1),r*s,
                            fill=None if w else col,outline=col,width=w*s)
    frame(12,30,'#180f21',0)
    frame(13,29,'#89512a',9)
    frame(16,26,'#ffcd68',3)
    frame(23,21,'#441d32',6)
    frame(30,17,'#112529',0)
    frame(33,14,'#28615a',2)
    tube = canvas(*im.size)
    d = ImageDraw.Draw(tube)
    frame(24,22,tone,5)
    im.alpha_composite(tint(tube.getchannel('A').filter(ImageFilter.GaussianBlur(8*s)),bloom,2 if mood!='none' else 1))
    im.alpha_composite(tube)
    d = ImageDraw.Draw(im)
    frame(25,21,core,2)
    for x in (33,478):
        for y in (33,222):
            x0,y0 = x*s+s//2,y*s+s//2
            d.polygon([(x0,y0-15*s),(x0+13*s,y0),(x0,y0+15*s),(x0-13*s,y0)],GOLD,INK,3*s)
            d.ellipse((x0-4*s,y0-4*s,x0+4*s,y0+4*s),CREAM)
    return im.resize((512,256),AA)


def bake():
    ASSETS.mkdir(exist_ok=True)
    for name in ('rim','bulbs_a','bulbs_b','pointer','hub'):
        im = Image.open(RAW/(name+'.png')).convert('RGBA')
        if name in ('pointer','hub'):
            im = im.resize((im.width//2,)*2,AA)
        if name.startswith('bulbs'):
            light = im.getchannel('A').filter(ImageFilter.GaussianBlur(12))
            im = Image.alpha_composite(tint(light,'#ff9526',1.8),im)
        sprite(name,im)
    y,x = np.ogrid[:640,:640]
    r = np.hypot(x-319.5,y-319.5)*2
    mask = 118*np.exp(-((r-489)/65)**2)+93*np.exp(-((r-493)/23)**2)
    mask *= np.clip((636-r)/28,0,1)
    # White: the game tints it.
    sprite('glow',tint(Image.fromarray(mask.round().astype('uint8')),'#ffffff'))
    bake_moods()
    bake_emblems()


def bake_moods():
    for mood in NEON:
        sprite('card_'+mood,card(mood))
        im = Image.open(RAW/f'hub_{mood}.png').convert('RGBA')
        sprite('hub_'+mood,im.resize((im.width//2,)*2,AA))


def bake_emblems():
    atlas = canvas(1024,512)
    for i in range(8):
        atlas.alpha_composite(emblem(i),(256*(i%4),256*(i//4)))
    sprite('emblems',atlas)

