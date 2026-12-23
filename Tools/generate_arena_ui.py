"""Draw original interface plates and letterforms at 3x. Requires Pillow + numpy."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageColor, ImageFilter

OUT = Path(__file__).resolve().parents[1]/'Assets/Resources/ArenaUI'
OUT.mkdir(exist_ok=True)
S=3
navy='#192041'
white='#ffffff'
aqua='#60f4ff'
pink='#ff779a'
lilac='#c4b2ff'

def make(w,h):
    return Image.new('RGBA',(w*S,h*S))

def pts(a):
    return [(round(x*S),round(y*S)) for x,y in a]

def poly(im,a,c):
    ImageDraw.Draw(im).polygon(pts(a),fill=c)

def line(im,a,c,w=1):
    ImageDraw.Draw(im).line(pts(a),fill=c,width=round(w*S),joint='curve')

def star(im,x,y,r,c):
    poly(im,[(x,y-r),(x+r*.23,y-r*.23),(x+r*.85,y),(x+r*.23,y+r*.23),
             (x,y+r),(x-r*.23,y+r*.23),(x-r*.85,y),(x-r*.23,y-r*.23)],c)

def shade(im,shape,c1,c2):
    a,b=[np.array(ImageColor.getcolor(c,'RGBA')) for c in (c1,c2)]
    t=np.linspace(0,1,im.width)[:,None]
    g=Image.fromarray((a+(b-a)*t).astype('uint8')[None,:,:]).resize(im.size)
    mask=Image.new('L',im.size)
    ImageDraw.Draw(mask).polygon(pts(shape),fill=255)
    im.paste(g,mask=mask)

def word(im,x,y,txt,sz,c,font='msyhbd.ttc',skew=.16,stroke=.28):
    f=ImageFont.truetype('C:/Windows/Fonts/'+font,round(sz*S))
    temp=make(440,110)
    ImageDraw.Draw(temp).text((10*S,5*S),txt,font=f,fill=c,anchor='lt',stroke_width=round(stroke*S))
    temp=temp.transform(temp.size,Image.Transform.AFFINE,(1,skew,-16*S,0,1,0),Image.Resampling.BICUBIC)
    temp=temp.crop(temp.getbbox())
    im.alpha_composite(temp,(int(x*S-temp.width/2),int(y*S-temp.height/2)))

def save(im,name,m=2):
    im.resize((im.width*m//S,im.height*m//S),Image.Resampling.LANCZOS).save(OUT/(name+'.png'))

def button(key,colors,label='',icon=0):
    for i,state in enumerate(('','Hot','Down')):
        im=make(240,60)
        shape=[(18,3),(237,3),(226,48),(218,55),(3,55),(13,9)]
        poly(im,[(x-1,y+4) for x,y in shape], '#121938')
        poly(im,shape,white if i==1 else colors[2])
        shade(im,[(19,5),(234,5),(224,47),(217,53),(6,53),(15,10)],
              *(colors[:2] if i==0 else ('#fffffa',colors[0]) if i==1 else (colors[1],colors[0])))
        ink=navy if (key!='Secondary' or i==1) else white
        gleam=make(240,60)
        poly(gleam,[(19,5),(172,5),(131,53),(6,53)],'#ffffff18')
        poly(gleam,[(203,5),(211,5),(172,53),(164,53)],'#ffffff2b')
        for x in range(178,227,6):
            for y in range(10,49,6):
                if x+y*.55<217:continue
                r=(x-163)/38
                ImageDraw.Draw(gleam).ellipse(pts([(x-r,y-r),(x+r,y+r)]),fill='#ffffff4f')
        im.alpha_composite(gleam)
        line(im,[(23,8),(83,8)],'#ffffffad',1.2)
        line(im,[(159,51),(216,51),(222,46)],colors[2],1.3)
        if label:
            word(im,125,29,label,22,ink,stroke=.52)
        if icon in (1,2):
            for x in ([39] if icon==1 else [34,46]):
                poly(im,[(x,16),(x+7,21),(x+5,33),(x,40),(x-5,33),(x-7,21)],ink)
                line(im,[(x-4,22),(x,25),(x+4,22)],colors[0],1)
        elif icon==3:
            line(im,[(54,22),(54,17),(28,17),(28,41),(54,41),(54,34)],ink,2.3)
            ImageDraw.Draw(im).ellipse(pts([(34,22),(42,30)]),ink)
            poly(im,[(31,37),(34,32),(42,32),(45,37)],ink)
            line(im,[(46,26),(57,26)],ink,2)
            line(im,[(46,31),(54,31)],ink,2)
        else:
            for x in (19,25):
                line(im,[(x,41),(x+6,17)],colors[2] if i!=1 else navy,2)
        if i==1:
            star(im,213,26,12,navy)
            star(im,223,15,4,navy)
        else:
            line(im,[(209,23),(214,29),(206,35)],ink,2)
        save(im,key+state)

button('Duel',('#96fff3','#46d8fc','#d9ffff'),'1v1  对决',1)
button('Squad',('#ead9ff','#ae9bff','#faedff'),'团队模式',2)
button('Profile',('#fff0f5','#ff91bc','#ffe5f2'),'人物介绍',3)
button('Primary',('#9cfdf3','#43d4ff','#c2faff'))
button('Secondary',('#324471','#252952','#91baff'))

im=make(308,96)
poly(im,[(24,10),(291,10),(271,68),(8,68)],navy)
poly(im,[(24,10),(87,10),(73,15),(21,20)],aqua)
poly(im,[(85,62),(267,62),(260,86),(73,86)],'#6954bc')
for x in (269,277,285):
    poly(im,[(x,56),(x+5,56),(x-9,86),(x-14,86)],pink)
word(im,150,40,'ECHO MINE',44,'#736bd7','arialbd.ttf',.21,1.1)
word(im,150,37,'ECHO MINE',44,white,'arialbd.ttf',.21,1.1)
for x in (113,149,185,221):
    line(im,[(x,74),(x+18,74)],aqua,2)
    star(im,x-7,74,4,white)
star(im,289,19,17,aqua)
star(im,24,65,11,pink)
save(im,'Logo')

im=make(600,520)
shape=[(52,8),(591,8),(574,485),(545,510),(6,510),(27,35)]
poly(im,[(x+4,y+6) for x,y in shape],'#13163c8f')
poly(im,shape,'#b4b9ff')
shade(im,[(53,10),(589,10),(572,484),(544,508),(8,508),(29,36)],'#171f41f6','#27224cf4')
poly(im,[(52,8),(309,8),(294,14),(45,15)],aqua)
poly(im,[(314,8),(360,8),(349,14),(303,14)],pink)
for x in (516,531,546):
    poly(im,[(x,25),(x+9,25),(x-13,61),(x-22,61)],'#9096dc55')
line(im,[(404,504),(542,504),(568,481)],'#9588f2',2)
star(im,45,469,11,lilac)
star(im,57,456,5,pink)
save(im,'Panel')

im=make(550,550)
d=ImageDraw.Draw(im)
for r,a,b,w,c in [(236,0,360,1,'#ffffff90'),(224,188,315,4,'#fffaff99'),(224,4,137,3,'#fffaff99'),
                  (248,106,159,8,'#b8faffba'),(248,303,349,8,'#ffecffa9')]:
    d.arc(pts([(275-r,275-r),(275+r,275+r)]),a,b,fill=c,width=w*S)
for x,y,r in [(51,193,17),(490,369,14),(463,108,24),(487,88,10),(96,429,19),(68,404,8)]:
    star(im,x,y,r,white)
save(im,'Orbit')

im=make(1280,720)
shade(im,[(0,0),(1280,0),(1280,720),(0,720)],'#c0dfff','#ffe5f6')
poly(im,[(0,0),(600,0),(71,720),(0,720)],'#dadbff')
poly(im,[(1000,0),(1280,0),(1280,720),(390,720)],'#faf6ff')
for x in range(820,1300,16):
    for y in range(0,720,16):
        if x+y*.8<1160:continue
        ImageDraw.Draw(im).ellipse(pts([(x,y),(x+3,y+3)]),'#e6dcfd')
poly(im,[(0,493),(0,540),(665,433),(677,389)],'#939af7')
poly(im,[(0,551),(640,456),(648,440),(0,543)],white)
save(im,'Album',1)

im=make(1280,180)
poly(im,[(0,25),(1280,25),(1280,180),(0,180)],'#171932eb')
line(im,[(0,25),(1280,25)],'#b9ceff',2)
for x in (0,10,20,1258,1268,1278):
    poly(im,[(x,25),(x+5,25),(x-14,61),(x-19,61)],pink)
save(im,'Tray',1)

