"""Generate assets/excalibur.ico: the alpha blade mark, multi-resolution."""
import math
import pathlib

from PIL import Image, ImageDraw, ImageFont

ROOT = pathlib.Path(r"G:\Users\liuzi\Documents\deepseek-harness\default-workspace\Excalibur\apps\windows-agent")
OUT = ROOT / "assets" / "excalibur.ico"
SIZE = 512


def lerp(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))


def rounded_mask(size, radius):
    mask = Image.new("L", (size, size), 0)
    d = ImageDraw.Draw(mask)
    d.rounded_rectangle((2, 2, size - 3, size - 3), radius=radius, fill=255)
    return mask


def font(size):
    for name in ("georgia.ttf", "times.ttf", "constan.ttf", "DejaVuSerif-Italic.ttf", "DejaVuSerif.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except Exception:
            continue
    return ImageFont.load_default()


def render(size):
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # dark plate with a subtle vertical gradient
    plate = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    pd = ImageDraw.Draw(plate)
    for y in range(size):
        t = y / max(1, size - 1)
        pd.line([(0, y), (size, y)], fill=lerp((26, 22, 44), (12, 16, 24), t) + (255,))
    img.paste(plate, (0, 0), rounded_mask(size, int(size * 0.24)))

    # aether rim
    rim = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    rd = ImageDraw.Draw(rim)
    ring = []
    steps = 240
    cx = cy = size / 2
    radius = size * 0.40
    for i in range(steps + 1):
        a = (i / steps) * 2 * math.pi - math.pi / 2
        ring.append((cx + radius * math.cos(a), cy + radius * math.sin(a)))
    for i, (x, y) in enumerate(ring):
        t = i / max(1, len(ring) - 1)
        color = lerp((139, 92, 246), (34, 211, 238), t) + (235,)
        rd.ellipse((x - size * 0.012, y - size * 0.012, x + size * 0.012, y + size * 0.012), fill=color)
    img.alpha_composite(rim)

    # the alpha, clipped by the rim so it reads as a blade
    glyph = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glyph)
    f = font(int(size * 0.62))
    text = "α"
    box = gd.textbbox((0, 0), text, font=f)
    tw, th = box[2] - box[0], box[3] - box[1]
    gx = (size - tw) / 2 - box[0]
    gy = (size - th) / 2 - box[1] + size * 0.02
    gd.text((gx, gy), text, font=f, fill=(255, 255, 255, 255))

    grad = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    gd2 = ImageDraw.Draw(grad)
    for y in range(size):
        t = y / max(1, size - 1)
        gd2.line([(0, y), (size, y)], fill=lerp((196, 181, 253), (34, 211, 238), t) + (255,))
    glyph.putalpha(Image.composite(grad.split()[3], Image.new("L", (size, size), 0), glyph.split()[3]))
    colored = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    colored.paste(grad, (0, 0), glyph.split()[3])
    colored.putalpha(glyph.split()[3])
    img.alpha_composite(colored)

    return img


def main():
    OUT.parent.mkdir(parents=True, exist_ok=True)
    base = render(SIZE)
    sizes = [256, 128, 64, 48, 32, 24, 16]
    frames = [base.resize((s, s), Image.LANCZOS) for s in sizes]
    frames[0].save(OUT, format="ICO", sizes=[(s, s) for s in sizes], append_images=frames[1:])
    print("wrote", OUT, OUT.stat().st_size, "bytes")


if __name__ == "__main__":
    main()
