#!/usr/bin/env python3
"""Generate the GASW official banner used by the Gitee README."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "docs" / "assets"
COVER = ROOT / "site" / "assets" / "img" / "ga1ahad-cover.jpg"
ICON = ASSETS / "icon-256.png"
FONT_EN = Path(r"C:\Windows\Fonts\georgia.ttf")
FONT_EN_BOLD = Path(r"C:\Windows\Fonts\georgiab.ttf")
FONT_EN_ITALIC = Path(r"C:\Windows\Fonts\georgiai.ttf")
FONT_SC_BOLD = ROOT / "apps" / "windows-agent" / "web" / "fonts" / "HarmonySansSC-Bold.ttf"
FONT_SC = ROOT / "apps" / "windows-agent" / "web" / "fonts" / "HarmonySansSC-Regular.ttf"
FONT_MONO = Path(r"C:\Windows\Fonts\consola.ttf")

W, H = 1600, 900
INK = (7, 11, 9)
GOLD = (231, 194, 122)
GOLD_SOFT = (201, 176, 128)
EMERALD = (94, 234, 212)
IVORY = (244, 241, 232)
MUTED = (154, 168, 160)


def font(path, size):
    return ImageFont.truetype(str(path), size)


def rounded(img, radius):
    mask = Image.new("L", img.size, 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, img.width - 1, img.height - 1], radius=radius, fill=255)
    out = img.copy()
    out.putalpha(mask)
    return out


def text(d, xy, s, f, fill, anchor=None, spacing=4):
    d.multiline_text(xy, s, font=f, fill=fill, anchor=anchor, spacing=spacing)


img = Image.new("RGB", (W, H), INK)
d = ImageDraw.Draw(img)
for y in range(H):
    t = y / (H - 1)
    d.line([(0, y), (W, y)], fill=(round(7 + 7 * t), round(11 + 10 * t), round(9 + 8 * t)))

glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
g = ImageDraw.Draw(glow)
g.ellipse([-320, -260, 760, 580], fill=(16, 185, 129, 34))
g.ellipse([820, 100, 1780, 980], fill=(231, 194, 122, 26))
g.ellipse([1180, -260, 1800, 360], fill=(94, 234, 212, 16))
img = Image.alpha_composite(img.convert("RGBA"), glow.filter(ImageFilter.GaussianBlur(95))).convert("RGB")
d = ImageDraw.Draw(img)

# faint hex ring behind the cover
cx, cy, r = 1280, 450, 390
hexpts = [(cx + r * __import__("math").cos(__import__("math").radians(60 * i - 30)),
           cy + r * __import__("math").sin(__import__("math").radians(60 * i - 30))) for i in range(6)]
d.line(hexpts + [hexpts[0]], fill=(42, 43, 32), width=2, joint="curve")

# top brand
icon = Image.open(ICON).convert("RGBA").resize((64, 64), Image.LANCZOS)
img.paste(icon, (92, 70), icon)
text(d, (172, 72), "GASW", font(FONT_EN_BOLD, 38), IVORY)
text(d, (174, 116), "DESKTOP ORCHESTRATION", font(FONT_MONO, 13), GOLD_SOFT)

# dev pill
pill = [92, 190, 356, 228]
d.rounded_rectangle(pill, radius=19, fill=(18, 38, 31), outline=(48, 94, 78), width=1)
d.ellipse([108, 202, 118, 212], fill=EMERALD)
text(d, (128, 196), "0.1DEV  ·  内部开发", font(FONT_SC_BOLD, 15), (167, 217, 200))

# title
text(d, (88, 245), "Ga1ahad", font(FONT_EN_BOLD, 92), IVORY)
text(d, (90, 350), "and Scientific Witchery", font(FONT_EN_ITALIC, 57), GOLD)
text(d, (92, 438), "加拉哈德1号与科学性巫术", font(FONT_SC_BOLD, 29), (167, 217, 200))

text(d, (94, 494), "用智能家居的调度思路，管理这台电脑。", font(FONT_SC, 22), (211, 220, 213))
text(d, (94, 528), "能力是设备，场景是按钮，自动化是规则。", font(FONT_SC, 22), (211, 220, 213))

# feature chips
chips = ["CAPABILITY", "SCENE", "AUTOMATION"]
x = 94
for s in chips:
    tw = d.textlength(s, font=font(FONT_MONO, 13))
    d.rounded_rectangle([x, 590, x + tw + 30, 622], radius=16, outline=(70, 88, 78), width=1)
    text(d, (x + 15, 597), s, font(FONT_MONO, 13), GOLD_SOFT)
    x += tw + 42

# cover card
cover = Image.open(COVER).convert("RGB").resize((520, 520), Image.LANCZOS)
cover = rounded(cover, 26)
border = Image.new("RGBA", (532, 532), (0, 0, 0, 0))
ImageDraw.Draw(border).rounded_rectangle([1, 1, 530, 530], radius=28, outline=(231, 194, 122, 150), width=2)
img = img.convert("RGBA")
img.paste(cover, (1000, 178), cover)
img.alpha_composite(border, (994, 172))
img = img.convert("RGB")
d = ImageDraw.Draw(img)
text(d, (1014, 720), "Mili · Ga1ahad and Scientific Witchery", font(FONT_MONO, 13), GOLD_SOFT)
text(d, (1014, 742), "Miracle Milk (2016)", font(FONT_MONO, 12), MUTED)

# footer
d.line([(92, 806), (1508, 806)], fill=(42, 52, 46), width=1)
text(d, (92, 826), "gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery", font(FONT_MONO, 13), MUTED)

out = ASSETS / "banner.png"
img.save(out, optimize=True)
print("banner:", out, img.size)
