"""Draws the NotchHUD app icon and writes assets/NotchHUD.ico (+ a preview PNG).

Design: a rounded tile in the default theme's cyan-to-violet gradient, with the
black notch pill near the top holding the green "good" dot and three meter
bars; large sizes also get a faint frame-time line. Every size is drawn on its
own (supersampled), with less detail at small sizes so they stay crisp.

Run:  python tools/make-icon.py      (needs Pillow)
"""
import io
import struct
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "assets"
SIZES = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]

CYAN = (96, 210, 255)
VIOLET = (167, 139, 250)
GOOD = (120, 222, 150)


def lerp(a, b, t):
    return tuple(round(a[i] + (b[i] - a[i]) * t) for i in range(3))


def gradient(n):
    """Diagonal cyan (top-left) to violet (bottom-right) square, n x n."""
    small = Image.new("RGB", (64, 64))
    px = small.load()
    for y in range(64):
        for x in range(64):
            px[x, y] = lerp(CYAN, VIOLET, (x + y) / 126)
    return small.resize((n, n), Image.BICUBIC)


def layer(img, paint, blur=0):
    """Paints on a transparent layer and blends it over img (keeps the tile opaque)."""
    top = Image.new("RGBA", img.size, (0, 0, 0, 0))
    paint(ImageDraw.Draw(top))
    if blur:
        top = top.filter(ImageFilter.GaussianBlur(blur))
    return Image.alpha_composite(img, top)


def draw(size):
    ss = 8 if size <= 64 else 4
    n = size * ss
    u = n / 256  # design units: everything below is laid out on a 256 grid

    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))

    # Tile. Small sizes use more of the canvas.
    pad = (1 if size <= 24 else 10) * u * (256 / size if size <= 24 else 1)
    pad = min(pad, 16 * u)
    radius = (60 if size >= 32 else 70) * u
    mask = Image.new("L", (n, n), 0)
    ImageDraw.Draw(mask).rounded_rectangle([pad, pad, n - pad, n - pad], radius=radius, fill=255)
    img.paste(gradient(n), (0, 0), mask)

    d = ImageDraw.Draw(img)

    # Soft top highlight on the tile (larger sizes only).
    if size >= 48:
        ramp = Image.linear_gradient("L").resize((n, n)).point(lambda v: max(0, 60 - v * 60 // 140))
        hl = Image.composite(ramp, Image.new("L", (n, n), 0), mask)
        white = Image.new("RGBA", (n, n), (255, 255, 255, 255))
        img = Image.composite(white, img, hl)

    # The notch pill.
    if size <= 24:
        px0, py0, px1, py1 = 34 * u, 62 * u, 222 * u, 150 * u
    else:
        px0, py0, px1, py1 = 40 * u, 52 * u, 216 * u, 124 * u
    ph = py1 - py0

    if size >= 48:  # drop shadow under the pill
        img = layer(img, lambda d: d.rounded_rectangle([px0, py0 + 6 * u, px1, py1 + 6 * u], radius=ph / 2,
                                                       fill=(20, 10, 60, 110)), blur=8 * u)

    border = max(ss * 0.9, 5 * u) if size > 24 else 0
    if border:  # light rim: a slightly larger pill behind the black one
        img = layer(img, lambda d: d.rounded_rectangle([px0 - border, py0 - border, px1 + border, py1 + border],
                                                       radius=ph / 2 + border, fill=(255, 255, 255, 110)))
    d = ImageDraw.Draw(img)
    d.rounded_rectangle([px0, py0, px1, py1], radius=ph / 2, fill=(6, 7, 10, 255))

    # Green dot.
    cy = (py0 + py1) / 2
    r = ph * (0.22 if size > 24 else 0.26)
    cx = px0 + ph / 2
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=GOOD + (255,))

    # Meter bars (from 32 px up).
    if size >= 32:
        bw = 13 * u
        gap = 9 * u
        right = px1 - ph * 0.42
        heights = [0.36, 0.56, 0.78]
        for i, h in enumerate(reversed(heights)):
            x1 = right - i * (bw + gap)
            bh = ph * h * 0.62
            col = (255, 255, 255, 255) if i == 0 else (178, 182, 192, 255)  # opaque: drawn on the black pill
            d.rounded_rectangle([x1 - bw, cy + ph * 0.24 - bh, x1, cy + ph * 0.24], radius=bw / 2, fill=col)

    # Frame-time line across the lower half (from 64 px up).
    if size >= 64:
        pts = [(48, 196), (78, 186), (100, 192), (124, 170), (146, 180), (170, 160), (192, 168), (212, 150)]
        pts = [(x * u, y * u) for x, y in pts]
        rr = 4.5 * u

        def line(d):
            d.line(pts, fill=(255, 255, 255, 225), width=round(9 * u), joint="curve")
            for x, y in (pts[0], pts[-1]):
                d.ellipse([x - rr, y - rr, x + rr, y + rr], fill=(255, 255, 255, 225))
        img = layer(img, line)

    return img.resize((size, size), Image.LANCZOS)


def bmp_entry(im):
    """32-bit BGRA DIB with an AND mask, the most compatible ICO payload."""
    w, h = im.size
    header = struct.pack("<IiiHHIIiiII", 40, w, h * 2, 1, 32, 0, 0, 0, 0, 0, 0)
    rows = []
    px = im.load()
    for y in range(h - 1, -1, -1):
        rows.append(b"".join(struct.pack("BBBB", px[x, y][2], px[x, y][1], px[x, y][0], px[x, y][3]) for x in range(w)))
    stride = ((w + 31) // 32) * 4
    mask = b"\x00" * stride * h
    return header + b"".join(rows) + mask


def write_ico(path, images):
    entries, blobs = [], []
    offset = 6 + 16 * len(images)
    for im in images:
        w = im.size[0]
        if w >= 256:
            buf = io.BytesIO()
            im.save(buf, "PNG", optimize=True)
            data = buf.getvalue()
        else:
            data = bmp_entry(im)
        entries.append(struct.pack("<BBBBHHII", w % 256, w % 256, 0, 0, 1, 32, len(data), offset))
        blobs.append(data)
        offset += len(data)
    path.write_bytes(struct.pack("<HHH", 0, 1, len(images)) + b"".join(entries) + b"".join(blobs))


def main():
    OUT.mkdir(exist_ok=True)
    images = [draw(s) for s in SIZES]
    write_ico(OUT / "NotchHUD.ico", images)
    images[-1].save(OUT / "NotchHUD-256.png")

    # Preview sheet: every size on a dark and a light strip.
    w = sum(SIZES) + 20 * (len(SIZES) + 1)
    sheet = Image.new("RGBA", (w, 2 * 276), (0, 0, 0, 0))
    for row, bg in enumerate([(32, 32, 36, 255), (238, 238, 242, 255)]):
        ImageDraw.Draw(sheet).rectangle([0, row * 276, w, row * 276 + 276], fill=bg)
        x = 20
        for im in images:
            sheet.alpha_composite(im, (x, row * 276 + (276 - im.size[1]) // 2))
            x += im.size[0] + 20
    sheet.save(OUT / "icon-preview.png")
    print("wrote", OUT / "NotchHUD.ico", (OUT / "NotchHUD.ico").stat().st_size, "bytes")


if __name__ == "__main__":
    main()
