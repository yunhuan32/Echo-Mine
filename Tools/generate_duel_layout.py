"""Render a tactical reference from the latest PvpBuilder.ExportDuel output."""
import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
data = json.loads((ROOT / 'Library/duel-layout.json').read_text(encoding='utf-8-sig'))
S = 2
W, H = 1600*S, 1080*S
scale = 1440*S/data['width']
bg, white, muted = '#081422', '#edf7ff', '#9db6cc'
blue, red, gold = '#54d9ff', '#ff756d', '#ffd371'
img = Image.new('RGB', (W,H), bg)
d = ImageDraw.Draw(img, 'RGBA')

def label(x,y,text,size,color=white,anchor='lm',bold=False):
    font = ImageFont.truetype('C:/Windows/Fonts/msyh'+('bd' if bold else '')+'.ttc',size*S)
    d.text((x*S,y*S), text, fill=color, font=font, anchor=anchor)

def pos(p):
    return round(80*S+p['x']*scale), round(64*S+p['y']*scale)

def box(x,y,r):
    return (x-r,y-r,x+r,y+r)

def diamond(x,y,r):
    return [(x-r,y),(x,y-r),(x+r,y),(x,y+r)]

def crystal(x,y,c):
    d.polygon(diamond(x,y,23*S),bg,c,3*S)
    d.polygon(diamond(x,y,15*S),c)
    d.polygon(diamond(x,y,6*S),white)

def tower(x,y,c,number):
    d.ellipse(box(x,y,17*S),bg,c,3*S)
    label(x/S,y/S-1,str(number),18,white,'mm',True)

def mine(x,y,large=False):
    r = (27 if large else 20)*S
    d.regular_polygon((x,y,r),6,rotation=30,fill='#362c20',outline=gold,width=2*S)
    label(x/S,y/S-1,'+5' if large else '+3',20 if large else 16,gold,'mm',True)

outline=[(80*S,514*S),(800*S,64*S),(1520*S,514*S),(800*S,964*S)]
d.polygon(outline,'#152a3b','#49708a',3*S)
for x in range(120,1500,40):
    for y in range(74,964,40):
        if abs(x-800)*.625+abs(y-514)<440:
            d.ellipse(box(x*S,y*S,S),'#325066')
for lane in ['upper','lower']:
    pts=[pos(p) for p in data[lane]]
    for thickness,c in [(240,'#3b5b71'),(214,'#263e52'),(8,'#648397')]:
        d.line(pts,c,round(thickness*scale),joint='curve')
for f in data['towers']:
    x,y=pos(f['pos'])
    c=(blue,red)[f['team']]
    ring=box(x,y,round(data['range']*scale))
    d.ellipse(ring,c+'15')
    for a in range(0,360,10):
        d.arc(ring,a,a+6,c+'cf',2*S)
for kind in ['grass','walls']:
    for b in data[kind]:
        x,y=pos(b)
        w,h=round(b['z']*scale),round(b['w']*scale)
        if kind=='grass':
            d.rectangle((x,y,x+w,y+h),'#225749','#51cb92',S)
            for i in range(3*S,w-3*S,6*S):
                d.line((x+i,y+h-S,x+i+3*S,y+S),'#50b78c',S)
        else:
            d.rectangle((x,y,x+w,y+h),'#607689','#b1c9db',S)
for m in data['mines']:
    mine(*pos(m['pos']),m['big'])
for f in data['towers']:
    tower(*pos(f['pos']),(blue,red)[f['team']],3-f['index'])
for p,c in zip(data['crystals'],[blue,red]):
    crystal(*pos(p),c)

label(64,57,'1v1   /   双路小图',42,white,bold=True)
label(66,115,f"{int(data['width'])} × {int(data['height'])}     ·     4 座普通矿 + 1 座中央矿",21,muted)
label(1536,58,'上路   /   开阔对枪',25,white,'rm',True)
label(1536,102,'下路   /   密集掩体',25,white,'rm',True)
label(64,892,'推塔顺序    1 → 2 → 3',24,blue,bold=True)
label(64,937,'推通任意一路，即可攻击敌方水晶。',21,muted)
length=data['range']*scale
x,y=1536*S,928*S
d.line((x-length,y,x,y),muted,2*S)
for xx in [x-length,x]:
    d.line((xx,y-6*S,xx,y+6*S),muted,2*S)
label(1536,889,f"塔射程   /   {data['range']}",22,red,'rm',True)
d.line((64*S,980*S,1536*S,980*S),'#375064',S)
y=1026*S
crystal(90*S,y,blue)
tower(340*S,y,red,1)
mine(735*S,y)
d.rectangle((1070*S,y-9*S,1106*S,y+9*S),'#607689','#b1c9db',S)
d.rectangle((1336*S,y-9*S,1372*S,y+9*S),'#225749','#51cb92',S)
for x,text in [(128,'水晶'),(375,'防御塔与最大射程'),(770,'矿区每秒收益'),(1124,'掩体'),(1390,'草丛')]:
    label(x,1026,text,22)
img.resize((W//S,H//S),Image.Resampling.LANCZOS).save(ROOT/'duel-layout.png')
