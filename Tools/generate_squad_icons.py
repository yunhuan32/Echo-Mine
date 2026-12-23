"""Build the two squad consumable badges without re-exporting existing artwork."""
from generate_item_icons import Image, ImageDraw, badge, finish, S, N, OUT

def build(smoke):
    color=(125,215,255) if smoke else (255,151,63)
    layer=Image.new("RGBA",(N,N))
    d=ImageDraw.Draw(layer)
    def box(x,y,w,h):
        return x*S,y*S,(x+w)*S,(y+h)*S
    ink="#112538"
    if smoke:
        for x,y,r in [(92,80,25),(126,74,35),(162,84,31),(187,95,23),(114,110,18)]:
            d.ellipse(box(x-r,y-r,2*r,2*r),fill="#d4ecff")
        d.rounded_rectangle(box(78,119,80,91),radius=15*S,fill="#5bc0dd",outline=ink,width=5*S)
        d.rectangle(box(80,145,76,36),fill="#ecfcff")
        d.line([(93*S,165*S),(112*S,154*S),(130*S,168*S),(144*S,161*S)],fill=ink,width=6*S)
        d.rectangle(box(94,106,46,15),fill="#92abc8")
    else:
        d.ellipse(box(88,42,80,120),fill="#ff7641")
        d.rounded_rectangle(box(88,91,80,108),radius=7*S,fill="#ffb838",outline=ink,width=5*S)
        d.rectangle(box(86,115,84,51),fill=ink)
        for y in (121,141):
            d.line([(102*S,(y+14)*S),(128*S,y*S),(154*S,(y+14)*S)],fill="#fff1bb",width=7*S)
        d.rounded_rectangle(box(78,190,100,18),radius=6*S,fill="#fff2bd")
        layer=layer.rotate(-32,resample=Image.Resampling.BICUBIC)
    finish(badge(color),layer,color).save(OUT/("smoke.png" if smoke else "grenade.png"))

if __name__=="__main__":
    build(False)
    build(True)
