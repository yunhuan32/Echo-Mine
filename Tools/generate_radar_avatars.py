"""Crop nine small, circular minimap faces from the existing character cards."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

ART = Path(__file__).resolve().parents[1] / "Assets/Resources/CharacterArt"
# Centre and diameter on a 174px reference square, independent of source resolution.
FACES = {
    "Claude": (95, 61, 65), "DeepSeek": (118, 81, 74), "GLM": (117, 83, 74),
    "GPT": (89, 62, 71), "Grok": (89, 43, 73), "Kimi": (63, 50, 71),
    "Qwen": (81, 29, 56), "Seedance": (83, 43, 68), "哈基米": (89, 52, 72),
}

def main():
    dest = ART / "Radar"
    dest.mkdir(exist_ok=True)
    mask = Image.new("L", (256, 256))
    ImageDraw.Draw(mask).ellipse((1, 1, 254, 254), fill=255)
    mask = mask.resize((64, 64), Image.Resampling.LANCZOS)
    preview = Image.new("RGB", (9 * 84, 128), "#122637")
    for i, (key, (x, y, d)) in enumerate(FACES.items()):
        with Image.open(ART / "Cards" / (key + ".png")) as src:
            factor = src.width / 174
            box = tuple(round(n * factor) for n in (x-d/2, y-d/2, x+d/2, y+d/2))
            icon = src.crop(box).convert("RGB").resize((64, 64), Image.Resampling.LANCZOS)
        icon = ImageEnhance.Contrast(icon).enhance(1.22)
        icon = ImageEnhance.Color(icon).enhance(1.20)
        icon = icon.filter(ImageFilter.UnsharpMask(1.6, 80, 2))
        icon.putalpha(mask)
        icon.save(dest / (key + ".png"))
        preview.paste(icon, (10 + i*84, 9), icon)
        small = icon.resize((18, 18), Image.Resampling.LANCZOS)
        cx = 42 + i*84
        ImageDraw.Draw(preview).ellipse((cx-11, 88, cx+10, 109), fill=("#52e6ff", "#ff835f")[i%2])
        preview.paste(small, (cx-9, 90), small)
    (ART.parents[2] / "Preview").mkdir(exist_ok=True)
    preview.save(ART.parents[2] / "Preview" / "radar-avatars.png")

if __name__ == "__main__":
    main()
