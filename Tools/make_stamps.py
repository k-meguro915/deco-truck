"""絵柄エディタのスタンプ（透明な背景の PNG）を作る。Resources/Stamps/*.png
牡丹・桜・波・炎・星・稲妻・旭光・唐草の縁・菊・雲。"""
import math
import os
import random
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "DekotoraLegend", "Resources", "Stamps")
S = 4            # 4倍で描いて縮める
N = 512


def canvas():
    return Image.new("RGBA", (N * S, N * S), (0, 0, 0, 0))


def save(img, name, glow=None):
    if glow:
        g = Image.new("RGBA", img.size, glow + (0,))
        a = img.split()[3].filter(ImageFilter.GaussianBlur(14 * S))
        g.putalpha(a.point(lambda v: int(v * 0.8)))
        g.alpha_composite(img)
        img = g
    img = img.resize((N, N), Image.LANCZOS)
    img.save(os.path.join(OUT, name + ".png"))
    print("saved", name)


def P(x, y):
    return (x * S, y * S)


def petal(d, cx, cy, ang, length, width, fill, edge):
    pts = []
    for i in range(41):
        t = i / 40
        r = length * t
        w = width * math.sin(math.pi * t) ** 0.8 * (1 + 0.15 * math.sin(t * 9))
        a = ang
        x = cx + math.cos(a) * r
        y = cy + math.sin(a) * r
        pts.append((x - math.sin(a) * w, y + math.cos(a) * w))
    for i in range(40, -1, -1):
        t = i / 40
        r = length * t
        w = width * math.sin(math.pi * t) ** 0.8 * (1 + 0.15 * math.sin(t * 9 + 1))
        a = ang
        x = cx + math.cos(a) * r
        y = cy + math.sin(a) * r
        pts.append((x + math.sin(a) * w, y - math.cos(a) * w))
    d.polygon([P(*p) for p in pts], fill=fill, outline=edge)


# ---- 牡丹 ----
img = canvas(); d = ImageDraw.Draw(img)
rnd = random.Random(1)
for layer, (L, Wd, col) in enumerate([(230, 95, (150, 10, 40, 255)), (185, 80, (205, 30, 70, 255)), (140, 66, (235, 70, 110, 255)), (95, 48, (250, 130, 160, 255)), (55, 30, (255, 190, 205, 255))]):
    n = 7 + layer
    for k in range(n):
        a = k / n * math.tau + layer * 0.37 + rnd.uniform(-0.08, 0.08)
        petal(d, 256, 256, a, L, Wd, col, (90, 0, 20, 255))
d.ellipse([P(232, 232), P(280, 280)], fill=(255, 210, 60, 255))
for k in range(24):
    a = k / 24 * math.tau
    d.ellipse([P(256 + math.cos(a) * 30 - 5, 256 + math.sin(a) * 30 - 5), P(256 + math.cos(a) * 30 + 5, 256 + math.sin(a) * 30 + 5)], fill=(255, 230, 120, 255))
save(img, "botan")

# ---- 桜 ----
img = canvas(); d = ImageDraw.Draw(img)
for k in range(5):
    a = -math.pi / 2 + k / 5 * math.tau
    cx, cy = 256 + math.cos(a) * 110, 256 + math.sin(a) * 110
    d.ellipse([P(cx - 105, cy - 115), P(cx + 105, cy + 115)], fill=(255, 183, 205, 255), outline=(210, 90, 130, 255), width=4 * S)
    tx, ty = 256 + math.cos(a) * 215, 256 + math.sin(a) * 215
    d.polygon([P(tx, ty), P(256 + math.cos(a - 0.12) * 240, 256 + math.sin(a - 0.12) * 240), P(256 + math.cos(a + 0.12) * 240, 256 + math.sin(a + 0.12) * 240)], fill=(0, 0, 0, 0))
d.ellipse([P(206, 206), P(306, 306)], fill=(255, 120, 160, 255))
for k in range(10):
    a = k / 10 * math.tau
    d.line([P(256, 256), P(256 + math.cos(a) * 70, 256 + math.sin(a) * 70)], fill=(200, 40, 90, 255), width=3 * S)
    d.ellipse([P(256 + math.cos(a) * 70 - 7, 256 + math.sin(a) * 70 - 7), P(256 + math.cos(a) * 70 + 7, 256 + math.sin(a) * 70 + 7)], fill=(255, 220, 90, 255))
save(img, "sakura")

# ---- 波（青海波の大波）----
img = canvas(); d = ImageDraw.Draw(img)
for row in range(4):
    for col in range(-1, 4):
        cx = col * 150 + (75 if row % 2 else 0)
        cy = 150 + row * 85
        for r, c in [(110, (20, 60, 160, 255)), (88, (240, 245, 255, 255)), (80, (40, 100, 200, 255)), (58, (240, 245, 255, 255)), (50, (70, 140, 230, 255)), (28, (240, 245, 255, 255)), (20, (110, 180, 250, 255))]:
            d.pieslice([P(cx - r, cy - r), P(cx + r, cy + r)], 180, 360, fill=c)
mask = Image.new("L", img.size, 0)
ImageDraw.Draw(mask).ellipse([P(10, 40), P(502, 500)], fill=255)
img.putalpha(Image.composite(img.split()[3], mask, mask))
save(img, "nami")

# ---- 炎 ----
img = canvas(); d = ImageDraw.Draw(img)
rnd = random.Random(4)
for layer, col in enumerate([(200, 20, 0, 255), (255, 90, 0, 255), (255, 180, 20, 255), (255, 240, 150, 255)]):
    sc = 1 - layer * 0.22
    for k in range(7):
        bx = 256 + (k - 3) * 62 * sc
        h = (330 + rnd.uniform(-60, 60)) * sc
        w = 70 * sc
        pts = []
        for i in range(31):
            t = i / 30
            y = 470 - h * t
            x = bx + math.sin(t * 5 + k) * 25 * t - w * (1 - t) ** 0.9
            pts.append(P(x, y))
        for i in range(30, -1, -1):
            t = i / 30
            y = 470 - h * t
            x = bx + math.sin(t * 5 + k) * 25 * t + w * (1 - t) ** 0.9
            pts.append(P(x, y))
        d.polygon(pts, fill=col)
save(img, "honoo", glow=(255, 120, 0))

# ---- 星 ----
img = canvas(); d = ImageDraw.Draw(img)
pts = []
for k in range(10):
    a = -math.pi / 2 + k * math.pi / 5
    r = 230 if k % 2 == 0 else 95
    pts.append(P(256 + math.cos(a) * r, 266 + math.sin(a) * r))
d.polygon(pts, fill=(255, 205, 40, 255), outline=(150, 90, 0, 255), width=6 * S)
pts2 = [((p[0] / S - 256) * 0.62 + 256, (p[1] / S - 266) * 0.62 + 266) for p in pts]
d.polygon([P(*p) for p in pts2], fill=(255, 240, 150, 255))
save(img, "hoshi", glow=(255, 220, 80))

# ---- 稲妻 ----
img = canvas(); d = ImageDraw.Draw(img)
bolt = [(300, 20), (150, 260), (250, 260), (170, 492), (380, 200), (270, 200), (360, 20)]
d.polygon([P(*p) for p in bolt], fill=(255, 245, 120, 255), outline=(255, 160, 0, 255), width=6 * S)
save(img, "inazuma", glow=(255, 230, 90))

# ---- 旭光（放射の光）----
img = canvas(); d = ImageDraw.Draw(img)
for k in range(16):
    a0 = k / 16 * math.tau
    a1 = a0 + math.tau / 32
    col = (230, 30, 30, 255) if k % 2 == 0 else (255, 245, 235, 255)
    d.pieslice([P(6, 6), P(506, 506)], math.degrees(a0), math.degrees(a1), fill=col)
    d.pieslice([P(6, 6), P(506, 506)], math.degrees(a1), math.degrees(a1 + math.tau / 32), fill=(255, 245, 235, 255) if k % 2 == 0 else (230, 30, 30, 255))
d.ellipse([P(166, 166), P(346, 346)], fill=(220, 20, 30, 255), outline=(255, 210, 80, 255), width=8 * S)
mask = Image.new("L", img.size, 0)
ImageDraw.Draw(mask).ellipse([P(6, 6), P(506, 506)], fill=255)
img.putalpha(mask)
save(img, "kyokko")

# ---- 菊 ----
img = canvas(); d = ImageDraw.Draw(img)
for layer, (L, Wd, col) in enumerate([(240, 22, (240, 190, 40, 255)), (190, 20, (255, 215, 80, 255)), (140, 18, (255, 235, 140, 255))]):
    n = 32
    for k in range(n):
        a = (k + layer * 0.5) / n * math.tau
        petal(d, 256, 256, a, L, Wd, col, (150, 100, 0, 255))
d.ellipse([P(220, 220), P(292, 292)], fill=(200, 120, 0, 255))
save(img, "kiku")

# ---- 雲 ----
img = canvas(); d = ImageDraw.Draw(img)
for (cx, cy, r) in [(150, 300, 100), (250, 250, 130), (360, 290, 105), (430, 340, 70), (90, 350, 70), (260, 350, 110)]:
    d.ellipse([P(cx - r, cy - r), P(cx + r, cy + r)], fill=(245, 245, 250, 255), outline=(170, 175, 200, 255), width=6 * S)
for (cx, cy, r) in [(170, 290, 50), (270, 240, 60), (370, 290, 50)]:
    d.arc([P(cx - r, cy - r), P(cx + r, cy + r)], 200, 340, fill=(170, 175, 200, 255), width=6 * S)
save(img, "kumo")

# ---- 唐草の縁（金の枠。荷台の縁取りに）----
img = Image.new("RGBA", (1024 * S // 2, 256 * S // 2), (0, 0, 0, 0))
d = ImageDraw.Draw(img)
W, H = 1024 // 2, 256 // 2
gold, dark = (255, 205, 70, 255), (150, 95, 10, 255)
k = S
d.rectangle([4 * k, 4 * k, (W - 4) * k, (H - 4) * k], outline=gold, width=7 * k)
d.rectangle([14 * k, 14 * k, (W - 14) * k, (H - 14) * k], outline=dark, width=2 * k)
for side in (0, 1):
    y = 9 if side == 0 else H - 9
    for x in range(20, W - 20, 26):
        d.arc([(x - 11) * k, (y - 7) * k, (x + 11) * k, (y + 7) * k], 0 if side == 0 else 180, 180 if side == 0 else 360, fill=gold, width=3 * k)
for (cx, cy) in [(10, 10), (W - 10, 10), (10, H - 10), (W - 10, H - 10)]:
    d.ellipse([(cx - 9) * k, (cy - 9) * k, (cx + 9) * k, (cy + 9) * k], fill=gold, outline=dark, width=2 * k)
img = img.resize((W * 2, H * 2), Image.LANCZOS)
img.save(os.path.join(OUT, "fuchi.png"))
print("saved fuchi")
