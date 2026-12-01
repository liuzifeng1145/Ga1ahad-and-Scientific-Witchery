#!/usr/bin/env python3
"""Generate the GASW app mark.

Design: a dark "room" tile, an alchemical hex ring, a bold G monogram and one
emerald node at the monogram's aperture. No Excalibur blade, no copyrighted art.

Outputs
  apps/windows-agent/assets/gasw.ico            full tile, 16..256
  apps/android/app/src/main/res/mipmap-*/...    transparent adaptive foreground
  artifacts/icon-preview.png                    review sheet (gitignored)
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
FONT = ROOT / "apps/windows-agent/web/fonts/HarmonySansSC-Bold.ttf"
ICO = ROOT / "apps/windows-agent/assets/gasw.ico"
PREVIEW = ROOT / "artifacts/icon-preview.png"

INK = (8, 17, 13, 255)
INK2 = (15, 31, 24, 255)
GOLD = (231, 194, 122, 255)
GOLD_SOFT = (201, 169, 106, 190)
EMERALD = (94, 234, 212, 255)
IVORY = (245, 235, 214, 255)


def lerp(a, b, t):
    return tuple(round(a[i] + (b[i] - a[i]) * t) for i in range(4))


def rounded_tile(size):
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    r = int(size * 0.22)
    # vertical gradient inside the rounded square
    for y in range(size):
        t = y / max(1, size - 1)
        d.line([(0, y), (size, y)], fill=lerp(INK2, INK, t))
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, size - 1, size - 1], radius=r, fill=255)
    img.putalpha(mask)
    return img


def hex_points(cx, cy, radius, rotation=-90):
    import math
    pts = []
    for k in range(6):
        a = math.radians(rotation + k * 60)
        pts.append((cx + radius * math.cos(a), cy + radius * math.sin(a)))
    return pts


def draw_mark(size, tile=False):
    img = rounded_tile(size) if tile else Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    cx = cy = size / 2
    scale = size / 1024.0

    if tile:
        # soft emerald glow behind the ring
        glow = Image.new("RGBA", (size, size), (0, 0, 0, 0))
        gd = ImageDraw.Draw(glow)
        gd.ellipse([cx - 300 * scale, cy - 300 * scale, cx + 300 * scale, cy + 300 * scale],
                   fill=(30, 90, 70, 70))
        img.alpha_composite(glow.filter(__import__("PIL.ImageFilter", fromlist=["GaussianBlur"]).GaussianBlur(60 * scale)))

    ring_r = 352 * scale
    lw = max(2, int(22 * scale))
    d.line(hex_points(cx, cy, ring_r) + [hex_points(cx, cy, ring_r)[0]], fill=GOLD_SOFT, width=lw, joint="curve")

    # G monogram
    font_size = int(430 * scale)
    try:
        font = ImageFont.truetype(str(FONT), font_size)
    except Exception:
        font = ImageFont.load_default()
    text = "G"
    box = d.textbbox((0, 0), text, font=font)
    tw, th = box[2] - box[0], box[3] - box[1]
    tx = cx - tw / 2 - box[0]
    ty = cy - th / 2 - box[1] - 6 * scale
    # subtle drop shadow then ivory fill
    d.text((tx + 4 * scale, ty + 6 * scale), text, font=font, fill=(0, 0, 0, 160))
    d.text((tx, ty), text, font=font, fill=IVORY)

    # emerald node at the G aperture (right, slightly above centre)
    nr = max(2, int(34 * scale))
    nx, ny = cx + 252 * scale, cy - 8 * scale
    d.ellipse([nx - nr, ny - nr, nx + nr, ny + nr], fill=EMERALD, outline=INK, width=max(1, int(8 * scale)))

    # three micro nodes on the ring for the "room / bus" reading
    for px, py in hex_points(cx, cy, ring_r, rotation=-30)[:3]:
        mr = max(1, int(15 * scale))
        d.ellipse([px - mr, py - mr, px + mr, py + mr], fill=GOLD)

    return img


def main():
    ICO.parent.mkdir(parents=True, exist_ok=True)
    PREVIEW.parent.mkdir(parents=True, exist_ok=True)
    master = draw_mark(1024, tile=True)
    master.save(ICO, sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])

    fg = draw_mark(1024, tile=False)
    targets = {
        "mdpi": 108, "hdpi": 162, "xhdpi": 216, "xxhdpi": 324, "xxxhdpi": 432,
    }
    for name, px in targets.items():
        out = ROOT / f"apps/android/app/src/main/res/mipmap-{name}/ic_launcher_foreground.png"
        fg.resize((px, px), Image.LANCZOS).save(out)

    # review sheet: 256 tile + real size row
    sheet = Image.new("RGBA", (720, 360), (19, 22, 27, 255))
    d = ImageDraw.Draw(sheet)
    sheet.alpha_composite(master.resize((256, 256), Image.LANCZOS), (32, 32))
    for i, s in enumerate((16, 24, 32, 48, 64, 128)):
        icon = master.resize((s, s), Image.LANCZOS)
        sheet.alpha_composite(icon, (340, 40 + i * 46))
    d.text((340, 320), "16 / 24 / 32 / 48 / 64 / 128 px", fill=(200, 205, 215, 255))
    sheet.save(PREVIEW)
    print(f"ico: {ICO}")
    print(f"preview: {PREVIEW}")
    for name, px in targets.items():
        print(f"android {name}: {px}px")


if __name__ == "__main__":
    main()
