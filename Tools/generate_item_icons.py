"""Generate the five HUD prop icons (256x256 RGBA, transparent background).

The flash icon reuses the supplied Art/道具/flash.png (white background is
converted to alpha); the other four are vector-style badges drawn here.
Run from anywhere: python Tools/generate_item_icons.py
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Assets" / "Resources" / "ItemIcons"
FLASH_SRC = ROOT / "SourceAssets" / "Art" / "道具" / "flash.png"
W, S = 256, 3
N = W * S


def col(t):
    return (int(t[0]), int(t[1]), int(t[2]), 255)


def bezier(p0, p1, p2, p3, n=28):
    pts = []
    for i in range(n):
        t = i / n
        u = 1 - t
        x = u * u * u * p0[0] + 3 * u * u * t * p1[0] + 3 * u * t * t * p2[0] + t * t * t * p3[0]
        y = u * u * u * p0[1] + 3 * u * u * t * p1[1] + 3 * u * t * t * p2[1] + t * t * t * p3[1]
        pts.append((x, y))
    return pts


def curve_path(start, segs):
    pts = [start]
    cur = start
    for c1, c2, end in segs:
        pts.extend(bezier(cur, c1, c2, end))
        cur = end
    return pts


def px(pts):
    return [(x * N, y * N) for x, y in pts]


def badge(accent):
    """Dark rounded-square plate with an accent border and soft top tint."""
    plate = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    top = tuple(int(8 + (accent[i] - 8) * 0.30) for i in range(3))
    bottom = (8, 18, 28)
    grad = Image.new("RGBA", (N, N))
    gd = ImageDraw.Draw(grad)
    for y in range(N):
        t = y / (N - 1)
        gd.line([(0, y), (N, y)], fill=col([top[i] + (bottom[i] - top[i]) * t for i in range(3)]))
    mask = Image.new("L", (N, N), 0)
    ImageDraw.Draw(mask).rounded_rectangle([14 * S, 14 * S, (W - 14) * S, (W - 14) * S], radius=50 * S, fill=255)
    plate.paste(grad, (0, 0), mask)
    d = ImageDraw.Draw(plate)
    d.rounded_rectangle([14 * S, 14 * S, (W - 14) * S, (W - 14) * S], radius=50 * S, outline=col(accent), width=5 * S)
    d.rounded_rectangle([25 * S, 25 * S, (W - 25) * S, (W - 25) * S], radius=39 * S, outline=col([min(255, accent[i] + 30) for i in range(3)]) [:3] + (38,), width=1 * S)
    # a small top gloss so the tiles do not look completely flat
    d.line([(62 * S, 32 * S), ((W - 62) * S, 32 * S)], fill=(255, 255, 255, 26), width=2 * S)
    return plate


def finish(plate, glyph, accent):
    glow_alpha = glyph.getchannel("A").filter(ImageFilter.GaussianBlur(7 * S)).point(lambda v: int(v * 0.55))
    glow = Image.new("RGBA", (N, N), col(accent)[:3] + (0,))
    glow.putalpha(glow_alpha)
    plate.alpha_composite(glow)
    plate.alpha_composite(glyph)
    return plate.resize((W, W), Image.Resampling.LANCZOS)


def flash_glyph():
    src = Image.open(FLASH_SRC).convert("RGB")
    w, h = src.size
    mask = Image.new("L", (w, h), 0)
    sp, mp = src.load(), mask.load()
    for y in range(h):
        for x in range(w):
            r, g, b = sp[x, y]
            lum = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0
            a = max(0.0, min(1.0, (0.93 - lum) / 0.72))
            mp[x, y] = int(255 * (a ** 0.9))
    bbox = mask.getbbox()
    mask = mask.crop(bbox)
    mw, mh = mask.size
    k = (N * 0.66) / max(mw, mh)
    nw, nh = int(mw * k), int(mh * k)
    mask = mask.resize((nw, nh), Image.Resampling.LANCZOS)
    glyph = Image.new("RGBA", (N, N), (255, 236, 158, 0))
    glyph.paste((255, 236, 158, 255), ((N - nw) // 2, (N - nh) // 2), mask)
    return glyph


def flame_glyph():
    outline = curve_path((0.55, 0.10), [
        ((0.59, 0.22), (0.66, 0.30), (0.72, 0.44)),
        ((0.79, 0.56), (0.77, 0.73), (0.68, 0.83)),
        ((0.62, 0.90), (0.48, 0.92), (0.41, 0.86)),
        ((0.29, 0.80), (0.24, 0.66), (0.30, 0.52)),
        ((0.34, 0.45), (0.38, 0.40), (0.36, 0.31)),
        ((0.42, 0.36), (0.46, 0.30), (0.47, 0.22)),
        ((0.49, 0.17), (0.52, 0.13), (0.55, 0.10)),
    ])
    g = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(g)
    d.polygon(px(outline), fill=(255, 140, 58, 255))
    inner = [(0.50 + (x - 0.50) * 0.58, 0.88 + (y - 0.88) * 0.58) for x, y in outline]
    d.polygon(px(inner), fill=(255, 226, 128, 255))
    core = [(0.50 + (x - 0.50) * 0.30, 0.88 + (y - 0.88) * 0.30) for x, y in outline]
    d.polygon(px(core), fill=(255, 249, 214, 255))
    return g


def shield_glyph():
    outline = curve_path((0.50, 0.09), [
        ((0.62, 0.11), (0.74, 0.17), (0.82, 0.22)),
        ((0.82, 0.30), (0.82, 0.38), (0.82, 0.46)),
        ((0.82, 0.66), (0.68, 0.81), (0.50, 0.91)),
        ((0.32, 0.81), (0.18, 0.66), (0.18, 0.46)),
        ((0.18, 0.38), (0.18, 0.30), (0.18, 0.22)),
        ((0.26, 0.17), (0.38, 0.11), (0.50, 0.09)),
    ])
    g = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(g)
    d.polygon(px(outline), fill=(232, 222, 255, 255))
    inner = [(0.50 + (x - 0.50) * 0.66, 0.46 + (y - 0.50) * 0.66) for x, y in outline]
    d.line(px(inner + [inner[0]]), fill=(112, 82, 214, 255), width=int(0.030 * N), joint="curve")
    d.line(px([(0.50, 0.27), (0.50, 0.75)]), fill=(112, 82, 214, 255), width=int(0.030 * N))
    return g


def blink_glyph():
    pts = [(0.63, 0.08), (0.24, 0.56), (0.46, 0.56), (0.35, 0.92), (0.77, 0.40), (0.54, 0.40), (0.67, 0.08)]
    g = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(g)
    d.polygon(px(pts), fill=(222, 252, 255, 255))
    d.line(px([(0.63, 0.08), (0.24, 0.56), (0.46, 0.56), (0.35, 0.92), (0.77, 0.40), (0.54, 0.40), (0.67, 0.08), (0.63, 0.08)]), fill=(68, 214, 255, 255), width=int(0.022 * N), joint="curve")
    return g


def thick_line(d, a, b, width, fill):
    x1, y1 = a[0] * N, a[1] * N
    x2, y2 = b[0] * N, b[1] * N
    d.line([(x1, y1), (x2, y2)], fill=fill, width=int(width * N))
    r = int(width * N / 2)
    for cx, cy in ((x1, y1), (x2, y2)):
        d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=fill)


def disarm_glyph():
    g = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(g)
    gun = (255, 224, 226, 255)
    d.rounded_rectangle([0.235 * N, 0.30 * N, 0.80 * N, 0.445 * N], radius=int(0.022 * N), fill=gun)
    d.rectangle([0.70 * N, 0.285 * N, 0.755 * N, 0.31 * N], fill=gun)
    d.polygon(px([(0.31, 0.44), (0.55, 0.44), (0.455, 0.82), (0.24, 0.82)]), fill=gun)
    d.arc([0.53 * N, 0.44 * N, 0.69 * N, 0.61 * N], start=10, end=170, fill=gun, width=int(0.028 * N))
    thick_line(d, (0.16, 0.84), (0.84, 0.15), 0.072, (9, 20, 30, 255))
    thick_line(d, (0.16, 0.84), (0.84, 0.15), 0.045, (255, 112, 133, 255))
    return g


def milk_glyph():
    """A small sealed milk bottle with a clear, readable silhouette."""
    g = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(g)
    white = (231, 250, 255, 255)
    d.rounded_rectangle([.32*N,.27*N,.68*N,.84*N], radius=int(.055*N), fill=white)
    d.polygon(px([(.32,.39),(.22,.53),(.22,.82),(.32,.84)]), fill=(180,224,244,255))
    d.polygon(px([(.68,.39),(.78,.53),(.78,.82),(.68,.84)]), fill=(188,228,245,255))
    d.rectangle([.405*N,.16*N,.595*N,.30*N], fill=(119,223,246,255))
    d.rounded_rectangle([.39*N,.105*N,.61*N,.19*N], radius=int(.018*N), fill=(233,250,255,255))
    d.polygon(px([(.37,.56),(.50,.47),(.63,.56),(.50,.70)]), fill=(86,207,231,255))
    d.ellipse([.465*N,.55*N,.535*N,.62*N], fill=(236,254,255,255))
    return g


def guard_glyph():
    """A squat automated sentry turret with twin barrels and a stable base."""
    g = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    d = ImageDraw.Draw(g)
    metal=(221,239,247,255); blue=(111,205,237,255); dark=(43,94,122,255)
    d.polygon(px([(.29,.69),(.37,.49),(.63,.49),(.71,.69),(.83,.79),(.17,.79)]), fill=dark)
    d.rounded_rectangle([.28*N,.35*N,.72*N,.65*N], radius=int(.08*N), fill=blue, outline=metal, width=int(.025*N))
    d.rounded_rectangle([.34*N,.20*N,.43*N,.43*N], radius=int(.025*N), fill=metal)
    d.rounded_rectangle([.57*N,.20*N,.66*N,.43*N], radius=int(.025*N), fill=metal)
    d.ellipse([.42*N,.42*N,.58*N,.58*N], fill=(255,210,111,255))
    d.ellipse([.465*N,.465*N,.535*N,.535*N], fill=(255,250,222,255))
    d.line(px([(.23,.83),(.77,.83)]), fill=(136,222,248,255), width=int(.035*N))
    return g


def medkit_glyph():
    g = Image.new("RGBA", (N,N))
    d = ImageDraw.Draw(g)
    d.rounded_rectangle((.39*N,.22*N,.61*N,.42*N),radius=N//22,outline="#AEF4E7",width=N//30)
    d.rounded_rectangle((.18*N,.32*N,.82*N,.77*N),radius=N//13,fill="#21A58A",outline="#AEF4E7",width=N//35)
    d.rectangle((.45*N,.40*N,.55*N,.69*N),fill="white")
    d.rectangle((.355*N,.495*N,.645*N,.595*N),fill="white")
    return g


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    specs = [
        ("flash", (255, 196, 71), flash_glyph),
        ("fire", (255, 130, 64), flame_glyph),
        ("shield", (167, 139, 250), shield_glyph),
        ("blink", (64, 220, 255), blink_glyph),
        ("disarm", (255, 113, 133), disarm_glyph),
        ("milk", (102, 221, 246), milk_glyph),
        ("medkit", (114, 232, 190), medkit_glyph),
        ("guard", (114, 232, 190), guard_glyph),
    ]
    icons = []
    for name, accent, fn in specs:
        icon = finish(badge(accent), fn(), accent)
        icon.save(OUT / f"{name}.png")
        icons.append((name, icon))
        print("wrote", OUT / f"{name}.png")
    # contact sheet for a quick visual check / preview only
    columns=5
    sheet = Image.new("RGBA", (columns * 150 + 20, ((len(icons)+columns-1)//columns)*230), (12, 24, 35, 255))
    for i, (name, icon) in enumerate(icons):
        col,row=i%columns,i//columns
        ox,oy=20+col*150,row*230
        sheet.alpha_composite(icon.resize((120, 120), Image.Resampling.LANCZOS), (ox, oy+16))
        for j, (size, dx) in enumerate(((56, 20), (44, 86))):
            sheet.alpha_composite(icon.resize((size, size), Image.Resampling.LANCZOS), (ox-8+dx, oy+152))
    import tempfile
    preview = Path(tempfile.gettempdir()) / "echomine_item_icons_preview.png"
    sheet.convert("RGB").save(preview)
    print("preview", preview)


if __name__ == "__main__":
    main()
