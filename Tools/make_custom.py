"""
ガレージ（細かいカスタマイズ）用のテクスチャを作る。Pillow が必要。
  python make_custom.py 出力フォルダ（Assets/DekotoraLegend/Resources/Custom）
- 荷台の絵の背景（文字なし）6種：側面 2048x512、後ろ 1024x1024。屋号の文字は Unity 側で重ねる
- 金華山の色違い：黒・青・紫・緑（赤は Kinkazan.png）
図柄はすべてこのスクリプトで描いたオリジナル。
"""
import math
import os
import random
import sys

from PIL import Image, ImageDraw, ImageFilter

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from make_mural import gradient, sun, cloud, waves, spray  # noqa: E402

GOLD = (235, 190, 70)


def frame(d, w, h):
    d.rectangle([4, 4, w - 5, h - 5], outline=GOLD, width=10)


# ---- 0 旭日と青海波 ----
def asahi(w, h, rear):
    img = gradient(w, h, (8, 10, 40), (30, 20, 70) if not rear else (40, 15, 60))
    d = ImageDraw.Draw(img)
    if rear:
        sun(d, w * 0.5, h * 0.3, w * 0.2)
        waves(d, w, h, h * 0.86, 3, 70)
        spray(d, w, h * 0.62, h * 0.8, 60, 5)
    else:
        sun(d, w * 0.27, h * 0.42, h * 0.26)
        cloud(d, w * 0.08, h * 0.2, 46)
        cloud(d, w * 0.47, h * 0.16, 40)
        cloud(d, w * 0.93, h * 0.22, 44)
        waves(d, w, h, h * 0.78, 4, 64)
        spray(d, w, h * 0.5, h * 0.7, 90, 3)
    return img


# ---- 1 銀河と三日月 ----
def ginga(w, h, rear):
    img = gradient(w, h, (6, 10, 40), (20, 40, 110))
    rnd = random.Random(7 + rear)
    band = Image.new("L", (w, h), 0)
    bd = ImageDraw.Draw(band)
    for _ in range(int(2600 * w / 2048)):
        x = rnd.uniform(0, w)
        y = h * 0.55 - (x / w) * h * 0.4 + rnd.gauss(0, h * 0.09)
        r = rnd.uniform(1, 3.5)
        bd.ellipse((x - r, y - r, x + r, y + r), fill=int(rnd.uniform(80, 255)))
    glow = band.filter(ImageFilter.GaussianBlur(25)).point(lambda v: int(v * 0.5))
    img = Image.composite(Image.new("RGB", (w, h), (180, 200, 255)), img, glow)
    img = Image.composite(Image.new("RGB", (w, h), (255, 255, 255)), img, band.filter(ImageFilter.GaussianBlur(1.2)))
    d = ImageDraw.Draw(img)
    for _ in range(500):
        x, y = rnd.uniform(0, w), rnd.uniform(0, h)
        r = rnd.choice([1, 1, 1, 2, 3])
        d.ellipse((x - r, y - r, x + r, y + r), fill=(255, 255, 240))
    cx, cy, R = (w * 0.14, h * 0.37, h * 0.23) if not rear else (w * 0.3, h * 0.25, w * 0.14)
    moon = Image.new("L", (w, h), 0)
    md = ImageDraw.Draw(moon)
    md.ellipse((cx - R, cy - R, cx + R, cy + R), fill=255)
    md.ellipse((cx - R * 0.45, cy - R * 1.25, cx + R * 1.5, cy + R * 0.85), fill=0)
    img = Image.composite(Image.new("RGB", (w, h), (255, 236, 170)), img, moon)
    d = ImageDraw.Draw(img)
    for k in range(3):
        x, y = rnd.uniform(w * 0.25, w * 0.5), rnd.uniform(h * 0.1, h * 0.6)
        d.line([(x, y), (x + w * 0.12, y + h * 0.13)], fill=(255, 255, 255), width=5)
    return img


# ---- 2 富士と桜 ----
def fuji(w, h, rear):
    img = gradient(w, h, (40, 20, 80), (230, 110, 90))
    d = ImageDraw.Draw(img)
    cx = w * (0.3 if not rear else 0.5)
    base = h * 0.92
    peak = h * (0.18 if not rear else 0.3)
    half = h * (1.15 if not rear else 0.55) * (1 if not rear else 1.0)
    d.polygon([(cx - half, base), (cx - half * 0.12, peak), (cx + half * 0.12, peak), (cx + half, base)], fill=(40, 60, 130))
    snow = peak + (base - peak) * 0.3
    pts = [(cx - half * 0.12, peak), (cx + half * 0.12, peak)]
    sx = cx + half * 0.12 + (half - half * 0.12) * 0.3
    pts.append((sx, snow))
    for i in range(6):
        t = i / 5.0
        x = sx - t * (2 * (sx - cx))
        y = snow + (18 if i % 2 else -4)
        pts.append((x, y))
    d.polygon(pts, fill=(245, 245, 250))
    sun_r = h * 0.11
    d.ellipse([cx - sun_r, peak - sun_r * 2.6, cx + sun_r, peak - sun_r * 0.6], fill=(255, 220, 120))
    rnd = random.Random(11 + rear)
    for _ in range(int(220 * w / 2048) + 60):
        x, y = rnd.uniform(0, w), rnd.uniform(0, h)
        r = rnd.uniform(6, 16)
        for k in range(5):
            a = 2 * math.pi * k / 5 + rnd.uniform(0, 1)
            ex, ey = x + math.cos(a) * r * 0.6, y + math.sin(a) * r * 0.6
            d.ellipse([ex - r * 0.45, ey - r * 0.45, ex + r * 0.45, ey + r * 0.45], fill=(255, 190, 210))
        d.ellipse([x - r * 0.18, y - r * 0.18, x + r * 0.18, y + r * 0.18], fill=(230, 90, 130))
    # 桜の枝（左上）
    for k in range(4):
        x0, y0 = -20, h * (0.05 + k * 0.08)
        d.line([(x0, y0), (w * 0.12, y0 + h * 0.12), (w * 0.2, y0 + h * 0.1)], fill=(60, 30, 30), width=10)
    return img


# ---- 3 炎 ----
def honoo(w, h, rear):
    img = gradient(w, h, (20, 5, 5), (60, 10, 10))
    d = ImageDraw.Draw(img)
    rnd = random.Random(21 + rear)
    n = int(w / 60)
    for layer, col in enumerate(((180, 20, 10), (240, 90, 10), (255, 190, 40), (255, 240, 170))):
        for i in range(n + 2):
            x = i * w / n + rnd.uniform(-20, 20)
            top = h * (0.08 + 0.18 * layer) + rnd.uniform(-h * 0.05, h * 0.08)
            wid = w / n * (1.3 - layer * 0.18)
            pts = [(x - wid, h)]
            for k in range(9):
                t = k / 8.0
                yy = h - (h - top) * t
                xx = x + math.sin(t * 5 + i) * wid * 0.35 * (1 - t)
                pts.append((xx - wid * (1 - t) * 0.6, yy))
            pts.append((x + math.sin(i) * 10, top))
            for k in range(8, -1, -1):
                t = k / 8.0
                yy = h - (h - top) * t
                xx = x + math.sin(t * 5 + i) * wid * 0.35 * (1 - t)
                pts.append((xx + wid * (1 - t) * 0.6, yy))
            pts.append((x + wid, h))
            d.polygon(pts, fill=col)
    return img.filter(ImageFilter.GaussianBlur(1.5))


# ---- 4 鯉と荒波 ----
def koi_shape(d, cx, cy, L, ang, body, spot):
    ca, sa = math.cos(ang), math.sin(ang)

    def P(x, y):
        return (cx + x * ca - y * sa, cy + x * sa + y * ca)
    pts = []
    for k in range(21):
        t = k / 20.0
        x = -L / 2 + L * t
        r = L * 0.16 * math.sin(math.pi * min(1.0, t * 1.1)) + 2
        pts.append(P(x, -r))
    for k in range(20, -1, -1):
        t = k / 20.0
        x = -L / 2 + L * t
        r = L * 0.16 * math.sin(math.pi * min(1.0, t * 1.1)) + 2
        pts.append(P(x, r))
    d.polygon(pts, fill=body)
    d.polygon([P(-L / 2, 0), P(-L * 0.75, -L * 0.22), P(-L * 0.68, 0), P(-L * 0.75, L * 0.22)], fill=body)   # 尾びれ
    for (sx, sy, sr) in ((0.05, -0.03, 0.09), (-0.15, 0.04, 0.07), (0.2, 0.05, 0.06)):
        x, y = P(sx * L, sy * L)
        r = sr * L
        d.ellipse([x - r, y - r * 0.7, x + r, y + r * 0.7], fill=spot)
    ex, ey = P(L * 0.38, -L * 0.05)
    d.ellipse([ex - 6, ey - 6, ex + 6, ey + 6], fill=(10, 10, 10))


def koi(w, h, rear):
    img = gradient(w, h, (10, 40, 90), (5, 15, 45))
    d = ImageDraw.Draw(img)
    rnd = random.Random(31 + rear)
    for row in range(6):
        y = h * (0.15 + row * 0.16)
        pts = [(0, y)]
        for x in range(0, int(w) + 40, 40):
            pts.append((x, y + math.sin(x * 0.01 + row) * 18))
        d.line(pts, fill=(60, 120, 200), width=6)
    if rear:
        koi_shape(d, w * 0.45, h * 0.35, w * 0.55, 0.5, (240, 80, 30), (250, 245, 240))
        koi_shape(d, w * 0.55, h * 0.68, w * 0.45, -2.6, (250, 245, 240), (230, 40, 30))
    else:
        koi_shape(d, w * 0.18, h * 0.45, h * 0.95, -0.25, (240, 80, 30), (250, 245, 240))
        koi_shape(d, w * 0.42, h * 0.55, h * 0.7, 3.4, (250, 245, 240), (230, 40, 30))
    waves(d, w, h, h * (0.86 if not rear else 0.9), 3, 60 if not rear else 70)
    spray(d, w, h * 0.55, h * 0.8, 70, 9)
    return img


# ---- 5 雷雲と稲妻 ----
def kaminari(w, h, rear):
    img = gradient(w, h, (25, 20, 45), (70, 60, 90))
    d = ImageDraw.Draw(img)
    rnd = random.Random(41 + rear)
    for _ in range(int(40 * w / 2048) + 12):
        x, y = rnd.uniform(0, w), rnd.uniform(-h * 0.05, h * 0.35)
        s = rnd.uniform(30, 70)
        cloud(d, x, y, s, col=(120, 110, 140), edge=(60, 55, 80))
    for k in range(3 if not rear else 2):
        x = rnd.uniform(w * 0.05, w * (0.45 if not rear else 0.9))
        y = h * 0.3
        pts = [(x, y)]
        while y < h * 0.95:
            x += rnd.uniform(-40, 40)
            y += rnd.uniform(30, 60)
            pts.append((x, y))
        d.line(pts, fill=(200, 210, 255), width=14)
        d.line(pts, fill=(255, 255, 255), width=6)
    for i in range(12):
        x = rnd.uniform(0, w)
        d.ellipse([x - 4, h * 0.9 - 4, x + 4, h * 0.9 + 4], fill=(255, 255, 200))
    return img


DESIGNS = [asahi, ginga, fuji, honoo, koi, kaminari]


def make_kinkazan_variant(path, base, size=512, cell=128):
    img = Image.new("RGB", (size, size))
    px = img.load()
    half = cell / 2.0
    for y in range(size):
        for x in range(size):
            u = ((x + y) % cell) / cell
            v = ((x - y) % cell) / cell
            du, dv = abs(u - 0.5) * 2, abs(v - 0.5) * 2
            edge = max(du, dv)
            bulge = 1.0 - edge ** 2.2
            light = 0.45 + 0.55 * bulge + (0.5 - (u + v) / 2) * 0.25
            r, g, b = base[0] * light, base[1] * light, base[2] * light
            if edge > 0.94:
                r, g, b = 200, 150, 60
            px[x, y] = (int(min(255, r)), int(min(255, g)), int(min(255, b)))
    d = ImageDraw.Draw(img)
    for cy in range(-cell, size + cell, cell):
        for cx in range(-cell, size + cell, cell):
            for (ox, oy) in ((0, 0), (half, half)):
                bx, by = cx + ox, cy + oy
                d.ellipse([bx - 6, by - 6, bx + 6, by + 6], fill=(225, 180, 80), outline=(120, 80, 20))
            for (ox, oy) in ((half, 0), (0, half)):
                fx, fy = cx + ox, cy + oy
                for k in range(6):
                    a = math.pi * 2 * k / 6
                    ex, ey = fx + math.cos(a) * 11, fy + math.sin(a) * 11
                    d.ellipse([ex - 7, ey - 4, ex + 7, ey + 4], fill=(230, 185, 85))
                d.ellipse([fx - 5, fy - 5, fx + 5, fy + 5], fill=(255, 225, 140))
    img.save(path)


def main(out):
    os.makedirs(out, exist_ok=True)
    for i, fn in enumerate(DESIGNS):
        side = fn(2048, 512, False)
        frame(ImageDraw.Draw(side), 2048, 512)
        side.save(os.path.join(out, "Mural_%d.png" % i))
        rear = fn(1024, 1024, True)
        frame(ImageDraw.Draw(rear), 1024, 1024)
        rear.save(os.path.join(out, "MuralRear_%d.png" % i))
    for name, base in (("Black", (40, 38, 42)), ("Blue", (20, 40, 150)), ("Purple", (95, 20, 140)), ("Green", (20, 110, 50))):
        make_kinkazan_variant(os.path.join(out, "Kinkazan_%s.png" % name), base)


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else "Custom")
