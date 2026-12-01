#!/usr/bin/env python3
"""Generate the GASW official banner used by the Gitee README.

Layout follows the Excαlibur promo: large wordmark and positioning on the
left, framed real console screenshot on the right, capability chips and
credit/repository line at the bottom.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageOps

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "docs" / "assets"
ICON = ASSETS / "icon-256.png"
SHOT = ASSETS / "desktop-overview.png"
FONT_SC_BOLD = ROOT / "apps" / "windows-agent" / "web" / "fonts" / "HarmonySansSC-Bold.ttf"
FONT_SC = ROOT / "apps" / "windows-agent" / "web" / "fonts" / "HarmonySansSC-Regular.ttf"
FONT_SERIF = Path(r"C:\Windows\Fonts\georgiai.ttf")
FONT_MONO = Path(r"C:\Windows\Fonts\consola.ttf")

W, H = 1600, 800
INK = (6, 10, 8)
IVORY = (244, 241, 232)
GOLD = (231, 194, 122)
GOLD_SOFT = (201, 176, 128)
EMERALD = (94, 234, 212)
MUTED = (154, 168, 160)
PILL = (16, 28, 23)


def font(path, size):
    return ImageFont.truetype(str(path), size)


def glow(base, box, color, blur):
    layer = Image.new("RGBA", base.size, (0, 0, 0, 0))
    ImageDraw.Draw(layer).ellipse(box, fill=color)
    return Image.alpha_composite(base, layer.filter(ImageFilter.GaussianBlur(blur)))


img = Image.new("RGB", (W, H), INK)
d = ImageDraw.Draw(img)
for y in range(H):
    t = y / (H - 1)
    d.line([(0, y), (W, y)], fill=(round(6 + 7 * t), round(10 + 10 * t), round(8 + 8 * t)))
img = glow(img.convert("RGBA"), [-260, -220, 700, 560], (16, 185, 129, 32), 100)
img = glow(img, (860, 80, 1760, 850), (231, 194, 122, 30), 110)
img = glow(img, (1200, -240, 1850, 300), (94, 234, 212, 16), 90)
img = img.convert("RGB")
d = ImageDraw.Draw(img)

# eyebrow + wordmark
text = lambda xy, s, f, fill, anchor=None: d.text(xy, s, font=f, fill=fill, anchor=anchor)
text((90, 58), "DESKTOP ORCHESTRATION  ·  0.1DEV", font(FONT_MONO, 14), GOLD_SOFT)
text((86, 96), "GASW", font(FONT_SC_BOLD, 150), IVORY)
text((90, 258), "Ga1ahad and Scientific Witchery", font(FONT_SERIF, 42), GOLD)
text((92, 312), "加拉哈德1号与科学性巫术", font(FONT_SC_BOLD, 26), (167, 217, 200))
text((92, 366), "电脑侧能力与场景调度", font(FONT_SC, 24), IVORY)
text((92, 402), "能力是设备 · 场景是按钮 · 自动化是规则", font(FONT_SC, 18), MUTED)

# capability chips
chips = ["能力注册表", "SMTC 媒体", "自建中继", "AI 代码 100%", "MIT"]
x, y = 92, 474
for s in chips:
    f = font(FONT_SC, 15) if any("\u4e00" <= ch <= "\u9fff" for ch in s) else font(FONT_MONO, 14)
    tw = d.textlength(s, font=f)
    d.rounded_rectangle([x, y, x + tw + 30, y + 34], radius=17, fill=PILL, outline=(58, 82, 69), width=1)
    text((x + 15, y + 8), s, f, GOLD_SOFT)
    x += tw + 42
    if x > 690:
        x, y = 92, y + 44

# right console panel
panel = [820, 96, 1520, 704]
shadow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
ImageDraw.Draw(shadow).rounded_rectangle([panel[0] + 6, panel[1] + 16, panel[2] + 14, panel[3] + 18], radius=34, fill=(0, 0, 0, 150))
img = Image.alpha_composite(img.convert("RGBA"), shadow.filter(ImageFilter.GaussianBlur(28))).convert("RGB")
d = ImageDraw.Draw(img)
d.rounded_rectangle(panel, radius=30, fill=(12, 20, 16), outline=(86, 108, 88), width=2)

shot = Image.open(SHOT).convert("RGB")
inner = (panel[2] - panel[0] - 24, panel[3] - panel[1] - 24)
shot = ImageOps.contain(shot, inner, Image.LANCZOS)
shot = ImageOps.pad(shot, inner, color=(9, 15, 12), centering=(0.5, 0.5))
mask = Image.new("L", shot.size, 0)
ImageDraw.Draw(mask).rounded_rectangle([0, 0, shot.width - 1, shot.height - 1], radius=18, fill=255)
shot.putalpha(mask)
img = img.convert("RGBA")
img.alpha_composite(shot, (panel[0] + 12, panel[1] + 12))
img = img.convert("RGB")
d = ImageDraw.Draw(img)

# footer
d.line([(90, 740), (760, 740)], fill=(38, 52, 44), width=1)
text((90, 692), "致敬 Mili《Ga1ahad and Scientific Witchery》", font(FONT_SC, 16), MUTED)
text((90, 756), "gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery", font(FONT_MONO, 13), EMERALD)

out = ASSETS / "banner.png"
img.save(out, optimize=True)
print("banner:", out, img.size)
