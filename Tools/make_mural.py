"""
荷台の絵（箱絵）とアンドンのテクスチャを作る。Pillow が必要。
  python make_mural.py 出力フォルダ
波・日輪・雲はすべてこのスクリプトで描いたオリジナルの図柄。
"""
import math
import os
import random
import sys

from PIL import Image, ImageDraw, ImageFilter, ImageFont

FONT_CANDIDATES = [
    "/usr/share/fonts/opentype/noto/NotoSerifCJK-Bold.ttc",
    "C:/Windows/Fonts/yumindb.ttf",
    "C:/Windows/Fonts/HGRGE.TTC",
    "C:/Windows/Fonts/msmincho.ttc",
    "C:/Windows/Fonts/meiryob.ttc",
]


def load_font(size):
    for path in FONT_CANDIDATES:
        if os.path.exists(path):
            try:
                return ImageFont.truetype(path, size)
            except Exception:
                pass
    return ImageFont.load_default()


def gradient(w, h, top, bottom):
    img = Image.new("RGB", (w, h))
    px = img.load()
    for y in range(h):
        t = y / (h - 1)
        c = tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3))
        for x in range(w):
            px[x, y] = c
    return img


def sun(draw, cx, cy, r, rays=24):
    # 旭日風の光条 → 日輪
    for i in range(rays):
        a0 = 2 * math.pi * i / rays
        a1 = a0 + math.pi / rays
        col = (150, 20, 25) if i % 2 == 0 else (95, 12, 30)
        R = r * 4.2
        draw.polygon([(cx, cy), (cx + R * math.cos(a0), cy + R * math.sin(a0)),
                      (cx + R * math.cos(a1), cy + R * math.sin(a1))], fill=col)
    draw.ellipse([cx - r * 1.08, cy - r * 1.08, cx + r * 1.08, cy + r * 1.08], fill=(235, 190, 70))
    draw.ellipse([cx - r, cy - r, cx + r, cy + r], fill=(225, 35, 30))


def cloud(draw, cx, cy, s, col=(232, 190, 80), edge=(120, 80, 20)):
    blobs = [(-1.6, 0.1, 1.0), (-0.6, -0.35, 1.2), (0.5, -0.3, 1.1), (1.5, 0.1, 0.9), (0.0, 0.25, 1.5)]
    for dx, dy, k in blobs:
        r = s * k
        draw.ellipse([cx + dx * s - r - 3, cy + dy * s - r * 0.6 - 3, cx + dx * s + r + 3, cy + dy * s + r * 0.6 + 3], fill=edge)
    for dx, dy, k in blobs:
        r = s * k
        draw.ellipse([cx + dx * s - r, cy + dy * s - r * 0.6, cx + dx * s + r, cy + dy * s + r * 0.6], fill=col)


def waves(draw, w, h, base_y, rows, r):
    # 青海波：同心円の弧を鱗状に重ねる（奥の列から描く）
    for row in range(rows):
        y = base_y + row * r * 0.5
        off = 0 if row % 2 == 0 else r
        x = -r + off
        while x < w + r:
            for k, col in enumerate([(245, 245, 250), (25, 70, 150), (245, 245, 250), (35, 95, 180), (245, 245, 250), (20, 50, 120)]):
                rr = r * (1 - k * 0.16)
                draw.ellipse([x - rr, y - rr, x + rr, y + rr], fill=col)
            x += 2 * r


def spray(draw, w, y0, y1, n, seed):
    rnd = random.Random(seed)
    for _ in range(n):
        x = rnd.uniform(0, w)
        y = rnd.uniform(y0, y1)
        r = rnd.uniform(2, 7)
        draw.ellipse([x - r, y - r, x + r, y + r], fill=(250, 250, 255))


def text_outline(draw, pos, text, font, fill, outline, width):
    draw.text(pos, text, font=font, fill=fill, stroke_width=width, stroke_fill=outline)


def make_side(path, w=2048, h=512):
    img = gradient(w, h, (8, 10, 40), (30, 20, 70))
    d = ImageDraw.Draw(img)
    sun(d, w * 0.27, h * 0.42, h * 0.26)
    cloud(d, w * 0.08, h * 0.2, 46)
    cloud(d, w * 0.47, h * 0.16, 40)
    cloud(d, w * 0.93, h * 0.22, 44)
    waves(d, w, h, h * 0.78, 4, 64)
    spray(d, w, h * 0.5, h * 0.7, 90, 3)
    f = load_font(300)
    text_outline(d, (w * 0.53, h * 0.06), "夜街道", f, (245, 205, 80), (20, 8, 8), 12)
    # 金の縁取り
    d.rectangle([4, 4, w - 5, h - 5], outline=(235, 190, 70), width=10)
    img.save(path)


def make_rear(path, w=1024, h=1024):
    img = gradient(w, h, (8, 10, 40), (40, 15, 60))
    d = ImageDraw.Draw(img)
    sun(d, w * 0.5, h * 0.3, w * 0.2)
    waves(d, w, h, h * 0.86, 3, 70)
    spray(d, w, h * 0.62, h * 0.8, 60, 5)
    f = load_font(210)
    # 縦書き：右の列から「一夢」「一路」
    for col, chars in enumerate(["一夢", "一路"]):
        x = w * (0.62 - col * 0.38)
        for i, ch in enumerate(chars):
            text_outline(d, (x, h * 0.16 + i * 250), ch, f, (250, 245, 235), (15, 8, 8), 12)
    d.rectangle([4, 4, w - 5, h - 5], outline=(235, 190, 70), width=10)
    img.save(path)


def make_andon(path, w=1024, h=256):
    img = gradient(w, h, (150, 10, 15), (90, 5, 10))
    d = ImageDraw.Draw(img)
    f = load_font(190)
    box = d.textbbox((0, 0), "夜街道", font=f, stroke_width=8)
    tw, th = box[2] - box[0], box[3] - box[1]
    text_outline(d, ((w - tw) / 2 - box[0], (h - th) / 2 - box[1]), "夜街道", f, (255, 225, 120), (30, 5, 5), 8)
    d.rectangle([3, 3, w - 4, h - 4], outline=(255, 215, 110), width=8)
    img.save(path)


# =============================================================================
# 運転席の内装：金華山（キルティングの生地）とメーターの文字盤
# =============================================================================
def make_kinkazan(path, size=512, cell=128):
    """赤地に金糸のキルティング。ひし形の膨らみ、縫い目、金ボタン、花の刺繍。縦横 cell ごとに繰り返す。"""
    img = Image.new("RGB", (size, size))
    px = img.load()
    half = cell / 2.0
    for y in range(size):
        for x in range(size):
            # ひし形の格子座標（0〜1 の中で、中心 0.5 が膨らみの頂点）
            u = ((x + y) % cell) / cell
            v = ((x - y) % cell) / cell
            du, dv = abs(u - 0.5) * 2, abs(v - 0.5) * 2          # 0 = 中心, 1 = 縫い目
            edge = max(du, dv)
            bulge = 1.0 - edge ** 2.2
            light = 0.45 + 0.55 * bulge + (0.5 - (u + v) / 2) * 0.25   # 左上から光が当たる
            r, g, b = 150 * light, 12 * light, 28 * light
            if edge > 0.94:                                          # 縫い目（金糸）
                r, g, b = 200, 150, 60
            px[x, y] = (int(min(255, r)), int(min(255, g)), int(min(255, b)))
    d = ImageDraw.Draw(img)
    # 縫い目の交点に金ボタン、ひし形の膨らみの中心に金の花
    for cy in range(-cell, size + cell, cell):
        for cx in range(-cell, size + cell, cell):
            # ボタン：縫い目の交点は (cx, cy) と (cx+half, cy+half)
            for (ox, oy) in ((0, 0), (half, half)):
                bx, by = cx + ox, cy + oy
                d.ellipse([bx - 6, by - 6, bx + 6, by + 6], fill=(225, 180, 80), outline=(120, 80, 20))
            # 花：ひし形の中心は (cx+half, cy) と (cx, cy+half)
            for (ox, oy) in ((half, 0), (0, half)):
                fx, fy = cx + ox, cy + oy
                for k in range(6):
                    a = math.pi * 2 * k / 6
                    ex, ey = fx + math.cos(a) * 11, fy + math.sin(a) * 11
                    d.ellipse([ex - 7, ey - 4, ex + 7, ey + 4], fill=(230, 185, 85))
                d.ellipse([fx - 5, fy - 5, fx + 5, fy + 5], fill=(255, 225, 140))
    img.save(path)


def _dial_point(cx, cy, r, t):
    a = math.radians(-135 + 270 * t)      # 0 = 左下、1 = 右下、時計回り
    return cx + r * math.sin(a), cy - r * math.cos(a)


def make_dial(path, vmax, major, minor, label, unit, red_from=None, size=512):
    img = Image.new("RGB", (size, size), (6, 6, 8))
    d = ImageDraw.Draw(img)
    c = size / 2
    d.ellipse([8, 8, size - 8, size - 8], fill=(150, 150, 158))          # メッキの縁
    d.ellipse([22, 22, size - 22, size - 22], fill=(12, 12, 16))
    if red_from is not None:
        for i in range(60):
            t0 = red_from / vmax + (1 - red_from / vmax) * i / 60
            t1 = red_from / vmax + (1 - red_from / vmax) * (i + 1) / 60
            p = [_dial_point(c, c, 205, t0), _dial_point(c, c, 205, t1), _dial_point(c, c, 180, t1), _dial_point(c, c, 180, t0)]
            d.polygon(p, fill=(220, 30, 20))
    n = int(round(vmax / minor))
    for i in range(n + 1):
        val = i * minor
        t = val / vmax
        is_major = abs(val / major - round(val / major)) < 1e-6
        r0 = 168 if is_major else 188
        col = (255, 90, 60) if (red_from is not None and val >= red_from) else (240, 240, 230)
        d.line([_dial_point(c, c, r0, t), _dial_point(c, c, 210, t)], fill=col, width=7 if is_major else 3)
        if is_major:
            f = load_font(44)
            txt = str(int(val))
            bb = d.textbbox((0, 0), txt, font=f)
            x, y = _dial_point(c, c, 132, t)
            d.text((x - (bb[2] - bb[0]) / 2 - bb[0], y - (bb[3] - bb[1]) / 2 - bb[1]), txt, font=f, fill=col)
    for txt, yy, fs in ((label, c - 62, 40), (unit, c + 60, 28)):
        f = load_font(fs)
        bb = d.textbbox((0, 0), txt, font=f)
        d.text((c - (bb[2] - bb[0]) / 2 - bb[0], yy - (bb[3] - bb[1]) / 2 - bb[1]), txt, font=f, fill=(255, 190, 90))
    img.save(path)


def make_fuel_dial(path, size=256):
    img = Image.new("RGB", (size, size), (6, 6, 8))
    d = ImageDraw.Draw(img)
    c = size / 2
    d.ellipse([4, 4, size - 4, size - 4], fill=(150, 150, 158))
    d.ellipse([12, 12, size - 12, size - 12], fill=(12, 12, 16))
    for i in range(5):
        t = i / 4
        col = (255, 80, 60) if i == 0 else (240, 240, 230)
        d.line([_dial_point(c, c, 80, t), _dial_point(c, c, 104, t)], fill=col, width=5)
    f = load_font(30)
    for txt, t in (("E", 0.0), ("F", 1.0)):
        x, y = _dial_point(c, c, 62, t)
        bb = d.textbbox((0, 0), txt, font=f)
        d.text((x - (bb[2] - bb[0]) / 2 - bb[0], y - (bb[3] - bb[1]) / 2 - bb[1]), txt, font=f, fill=(240, 240, 230))
    f = load_font(30)
    bb = d.textbbox((0, 0), "燃料", font=f)
    d.text((c - (bb[2] - bb[0]) / 2 - bb[0], c + 40), "燃料", font=f, fill=(255, 190, 90))
    img.save(path)


def make_cabin_textures(out):
    os.makedirs(out, exist_ok=True)
    make_kinkazan(os.path.join(out, "Kinkazan.png"))
    make_dial(os.path.join(out, "GaugeSpeed.png"), 160, 20, 10, "速度", "km/h")
    make_dial(os.path.join(out, "GaugeTach.png"), 35, 5, 1, "回転", "x100 r/min", red_from=28)
    make_fuel_dial(os.path.join(out, "GaugeFuel.png"))


# =============================================================================
# 内装の生地（すべて 512px で上下左右につながる柄）
# =============================================================================
def _tile_draw(d, size, fn):
    """上下左右に1枚ずつずらして描き、端で途切れないようにする。"""
    for ox in (-size, 0, size):
        for oy in (-size, 0, size):
            fn(d, ox, oy)


def _noise_img(size, base, amp, seed, blur=1.2):
    rnd = random.Random(seed)
    img = Image.new("RGB", (size, size))
    px = img.load()
    for y in range(size):
        for x in range(size):
            n = (rnd.random() - 0.5) * amp
            px[x, y] = tuple(max(0, min(255, int(c + n))) for c in base)
    return img.filter(ImageFilter.GaussianBlur(blur)) if blur > 0 else img


def make_leopard(path, size=512):
    """豹柄：黄土色の地に、輪が途切れ途切れになったロゼット模様と小さな斑点。"""
    img = _noise_img(size, (200, 145, 72), 36, 11, 5)
    d = ImageDraw.Draw(img)
    rnd = random.Random(5)
    rosettes = [(rnd.uniform(0, size), rnd.uniform(0, size), rnd.uniform(15, 25), rnd.random()) for _ in range(62)]
    dots = [(rnd.uniform(0, size), rnd.uniform(0, size), rnd.uniform(2, 4.5)) for _ in range(160)]

    def draw(d, ox, oy):
        r2 = random.Random(9)
        for (cx, cy, r, k) in rosettes:
            cx += ox
            cy += oy
            rx, ry = r, r * (0.75 + 0.2 * k)
            d.ellipse([cx - rx * 0.8, cy - ry * 0.8, cx + rx * 0.8, cy + ry * 0.8], fill=(168, 104, 46))   # 輪の中の濃い色
            # 輪：3〜5本の弧に分かれた黒い縁
            n = 3 + int(k * 3)
            start = r2.uniform(0, 360)
            for i in range(n):
                a0 = start + 360.0 * i / n + r2.uniform(-8, 8)
                a1 = a0 + 360.0 / n * r2.uniform(0.45, 0.75)
                d.arc([cx - rx, cy - ry, cx + rx, cy + ry], a0, a1, fill=(30, 18, 10), width=int(5 + k * 4))
        for (x, y, rr) in dots:
            x += ox
            y += oy
            d.ellipse([x - rr, y - rr * 0.8, x + rr, y + rr * 0.8], fill=(34, 20, 11))
    _tile_draw(d, size, draw)
    img.filter(ImageFilter.GaussianBlur(0.7)).save(path)


def _sakura(d, cx, cy, r, col, center):
    for k in range(5):
        a = math.radians(-90 + 72 * k)
        px, py = cx + math.cos(a) * r * 0.55, cy + math.sin(a) * r * 0.55
        d.ellipse([px - r * 0.42, py - r * 0.42, px + r * 0.42, py + r * 0.42], fill=col)
        # 花びらの先の切れ込み
        tx, ty = cx + math.cos(a) * r * 0.98, cy + math.sin(a) * r * 0.98
        d.polygon([(tx, ty), (tx + math.cos(a + 2.4) * r * 0.2, ty + math.sin(a + 2.4) * r * 0.2),
                   (tx + math.cos(a - 2.4) * r * 0.2, ty + math.sin(a - 2.4) * r * 0.2)], fill=(238, 160, 185))
    d.ellipse([cx - r * 0.18, cy - r * 0.18, cx + r * 0.18, cy + r * 0.18], fill=center)


def make_sakura(path, size=512):
    """桜のちりめん：ピンクの地に、赤・黄・白・薄桃の小さな桜。"""
    img = _noise_img(size, (238, 160, 185), 30, 21, 0.6)
    # ちりめんのしぼ（細かい縦横のうねり）
    px = img.load()
    for y in range(size):
        for x in range(size):
            w = math.sin(x * 0.9 + math.sin(y * 0.35) * 2) * 6 + math.sin(y * 1.1 + math.sin(x * 0.4) * 2) * 5
            r, g, b = px[x, y]
            px[x, y] = (max(0, min(255, int(r + w))), max(0, min(255, int(g + w))), max(0, min(255, int(b + w))))
    d = ImageDraw.Draw(img)
    rnd = random.Random(8)
    cols = [((215, 40, 70), (255, 220, 90)), ((250, 205, 60), (220, 90, 40)), ((255, 250, 245), (240, 120, 150)),
            ((250, 200, 215), (220, 60, 100)), ((200, 60, 140), (255, 230, 120))]
    flowers = [(rnd.uniform(0, size), rnd.uniform(0, size), rnd.uniform(9, 20), rnd.randrange(len(cols))) for _ in range(150)]

    def draw(d, ox, oy):
        for (x, y, r, c) in flowers:
            _sakura(d, x + ox, y + oy, r, cols[c][0], cols[c][1])
    _tile_draw(d, size, draw)
    img.save(path)


def _peony(d, cx, cy, r, petal, shade, center):
    """牡丹：外から内へ重ねた花びら。"""
    for layer in range(4):
        rr = r * (1 - layer * 0.22)
        n = 9 - layer
        for k in range(n):
            a = 2 * math.pi * k / n + layer * 0.35
            px, py = cx + math.cos(a) * rr * 0.55, cy + math.sin(a) * rr * 0.55
            w = rr * 0.48
            col = petal if layer % 2 == 0 else shade
            d.ellipse([px - w, py - w * 0.8, px + w, py + w * 0.8], fill=col, outline=shade)
    d.ellipse([cx - r * 0.15, cy - r * 0.15, cx + r * 0.15, cy + r * 0.15], fill=center)


def make_botan(path, size=512, base=(62, 18, 88), petal=(240, 236, 245), shade=(170, 160, 185), seed=3):
    """紫の地に白い牡丹と唐草。"""
    img = _noise_img(size, base, 18, seed, 1.0)
    d = ImageDraw.Draw(img)
    rnd = random.Random(seed + 10)
    flowers = [(rnd.uniform(0, size), rnd.uniform(0, size), rnd.uniform(34, 56)) for _ in range(15)]
    vines = []
    for _ in range(26):
        cx, cy, r = rnd.uniform(0, size), rnd.uniform(0, size), rnd.uniform(14, 34)
        vines.append((cx, cy, r, rnd.uniform(0, 360)))

    def draw(d, ox, oy):
        for (cx, cy, r, a0) in vines:            # 唐草（渦巻き）
            pts = []
            for i in range(28):
                t = i / 27.0
                a = math.radians(a0) + t * 4.5
                rr = r * (1 - t * 0.85)
                pts.append((cx + ox + math.cos(a) * rr, cy + oy + math.sin(a) * rr))
            d.line(pts, fill=petal, width=4)
            lx, ly = pts[3]
            d.ellipse([lx - 7, ly - 4, lx + 7, ly + 4], fill=shade)
        for (cx, cy, r) in flowers:
            _peony(d, cx + ox, cy + oy, r, petal, shade, (220, 200, 120))
    _tile_draw(d, size, draw)
    img.filter(ImageFilter.GaussianBlur(0.6)).save(path)


def make_suede(path, size=512):
    """グレーのスエード。縦のステッチで区切った膨らみ。"""
    img = _noise_img(size, (150, 148, 145), 26, 31, 1.5)
    px = img.load()
    ch = 64
    for y in range(size):
        for x in range(size):
            f = (x % ch) / ch
            k = 0.82 + 0.25 * math.sin(f * math.pi)
            if (x % ch) < 2:
                k = 0.6
            r, g, b = px[x, y]
            px[x, y] = (int(min(255, r * k)), int(min(255, g * k)), int(min(255, b * k)))
    img.save(path)


def make_nav(path, w=512, h=320):
    """ナビ画面：夜の地図、道、案内のルート。"""
    img = Image.new("RGB", (w, h), (12, 18, 30))
    d = ImageDraw.Draw(img)
    rnd = random.Random(4)
    for _ in range(40):                                             # 街区
        x, y = rnd.uniform(0, w), rnd.uniform(40, h)
        d.rectangle([x, y, x + rnd.uniform(20, 60), y + rnd.uniform(15, 40)], fill=(22, 30, 46))
    for _ in range(12):
        y = rnd.uniform(40, h)
        d.line([(0, y), (w, y + rnd.uniform(-40, 40))], fill=(70, 80, 100), width=3)
    for _ in range(10):
        x = rnd.uniform(0, w)
        d.line([(x, 40), (x + rnd.uniform(-60, 60), h)], fill=(70, 80, 100), width=3)
    d.line([(60, h), (150, 220), (260, 190), (330, 120), (470, 60)], fill=(255, 210, 60), width=10)   # 高速道路
    d.line([(60, h), (150, 220), (260, 190), (330, 120), (400, 90)], fill=(80, 170, 255), width=6)    # 案内ルート
    d.polygon([(250, 205), (262, 175), (274, 205), (262, 197)], fill=(255, 80, 120))                   # 自車
    d.rectangle([0, 0, w, 38], fill=(30, 40, 60))
    f = load_font(26)
    d.text((12, 5), "夜街道  市場出口まで 2.1km", font=f, fill=(240, 240, 240))
    d.text((w - 90, 5), "23:47", font=f, fill=(240, 240, 240))
    img.save(path)


def make_ooiri(path, w=256, h=320):
    """縁起物の額「大入」。"""
    img = Image.new("RGB", (w, h), (190, 20, 25))
    d = ImageDraw.Draw(img)
    d.rectangle([10, 10, w - 11, h - 11], outline=(240, 200, 90), width=6)
    f = load_font(110)
    for i, ch in enumerate("大入"):
        bb = d.textbbox((0, 0), ch, font=f)
        d.text(((w - (bb[2] - bb[0])) / 2 - bb[0], 30 + i * 135 - bb[1]), ch, font=f, fill=(255, 225, 120))
    img.save(path)


def make_interior_fabrics(out):
    os.makedirs(out, exist_ok=True)
    make_leopard(os.path.join(out, "Leopard.png"))
    make_sakura(os.path.join(out, "Sakura.png"))
    make_botan(os.path.join(out, "Botan.png"))
    make_botan(os.path.join(out, "FloorMat.png"), base=(30, 22, 18), petal=(200, 160, 90), shade=(120, 90, 50), seed=6)
    make_suede(os.path.join(out, "Suede.png"))
    make_nav(os.path.join(out, "NavScreen.png"))
    make_ooiri(os.path.join(out, "FrameOoiri.png"))


if __name__ == "__main__":
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    os.makedirs(out, exist_ok=True)
    make_side(os.path.join(out, "DekotoraMural.png"))
    make_rear(os.path.join(out, "DekotoraMuralRear.png"))
    make_andon(os.path.join(out, "DekotoraAndon.png"))
    make_cabin_textures(out)
    make_interior_fabrics(out)
    print("done:", out)
