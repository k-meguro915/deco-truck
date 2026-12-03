"""
車内の生地・素材のテクスチャを作る（Pillow と numpy が必要）。
  python make_interior_tex.py 出力フォルダ
作るもの:
  Kinkazan.png  金華山（赤地に、クリーム色の牡丹・金の葉・唐草・金の格子。織りの盛り上がりの陰影つき）
  Velvet.png    赤いベルベット（毛足のむら）
  Wood.png      ハンドル用の濃い木目（つやのある塗装）
  Marble.png    コンソール用の茶色の大理石
すべて端がつながる（タイルとして並べても継ぎ目が出ない）。図柄はこのスクリプトで描いたオリジナル。
"""
import math
import os
import random
import sys

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

OUT = sys.argv[1] if len(sys.argv) > 1 else "."


# =============================================================================
# 共通：端がつながる描画（タイルの外にはみ出した分を反対側にも描く）
# =============================================================================
class WrapDraw:
    def __init__(self, img):
        self.img = img
        self.d = ImageDraw.Draw(img)
        self.S = img.size[0]

    def _shifts(self):
        S = self.S
        return [(dx, dy) for dx in (-S, 0, S) for dy in (-S, 0, S)]

    def polygon(self, pts, fill):
        for dx, dy in self._shifts():
            self.d.polygon([(x + dx, y + dy) for x, y in pts], fill=fill)

    def ellipse(self, box, fill):
        x0, y0, x1, y1 = box
        for dx, dy in self._shifts():
            self.d.ellipse((x0 + dx, y0 + dy, x1 + dx, y1 + dy), fill=fill)

    def line(self, pts, fill, width):
        for dx, dy in self._shifts():
            self.d.line([(x + dx, y + dy) for x, y in pts], fill=fill, width=width, joint="curve")


def periodic_noise(n, period, seed, octaves=4):
    """端がつながるなめらかなノイズ（0〜1）。"""
    rng = np.random.default_rng(seed)
    out = np.zeros((n, n))
    amp, total = 1.0, 0.0
    p = period
    for _ in range(octaves):
        g = rng.random((p, p))
        # 3×3 に並べて拡大し、真ん中を切り出す（端がつながる）
        big = Image.fromarray((np.tile(g, (3, 3)) * 255).astype(np.uint8)).resize((3 * n, 3 * n), Image.BICUBIC)
        a = np.asarray(big, dtype=np.float64)[n:2 * n, n:2 * n] / 255.0
        out += a * amp
        total += amp
        amp *= 0.5
        p *= 2
    return out / total


# =============================================================================
# 金華山
# =============================================================================
RED = (150, 14, 18)
RED_DARK = (96, 6, 10)
CREAM = (244, 232, 206)
CREAM_SHADE = (205, 178, 150)
PINK = (232, 168, 160)
GOLD = (196, 164, 82)
GOLD_DARK = (138, 110, 46)
GOLD_LIGHT = (228, 206, 128)


def leaf_shape(cx, cy, length, width, ang, bend=0.25):
    """先のとがった葉の輪郭（少し曲がる）。"""
    pts_l, pts_r = [], []
    n = 14
    ca, sa = math.cos(ang), math.sin(ang)
    for i in range(n + 1):
        t = i / n
        w = width * math.sin(math.pi * t) ** 0.9 * (1 - 0.25 * t)
        along = length * t
        off = bend * length * (t * t - t) * 0.6
        for sgn, lst in ((1, pts_l), (-1, pts_r)):
            px = along
            py = off + sgn * w
            lst.append((cx + px * ca - py * sa, cy + px * sa + py * ca))
    return pts_l + pts_r[::-1]


def draw_leaf(wd, cx, cy, length, width, ang, base=GOLD):
    wd.polygon(leaf_shape(cx, cy, length, width, ang), base)
    # 葉脈と縁の陰
    wd.polygon(leaf_shape(cx, cy, length * 0.92, width * 0.42, ang), GOLD_LIGHT)
    ca, sa = math.cos(ang), math.sin(ang)
    wd.line([(cx, cy), (cx + length * 0.85 * ca, cy + length * 0.85 * sa)], GOLD_DARK, max(2, int(width * 0.14)))


def draw_peony(wd, cx, cy, r, rng):
    """クリーム色の牡丹（花びらを3重に重ね、外側ほど影を濃く）。"""
    for ring, (rr, count, col, shade) in enumerate(((1.0, 9, CREAM, CREAM_SHADE), (0.72, 7, CREAM, CREAM_SHADE),
                                                    (0.46, 6, (250, 240, 222), (226, 196, 172)))):
        rot = rng.random() * math.pi
        for k in range(count):
            a = rot + 2 * math.pi * k / count
            pr = r * rr
            px, py = cx + math.cos(a) * pr * 0.55, cy + math.sin(a) * pr * 0.55
            w = pr * 0.62
            # 花びら：影 → 本体 → ハイライト
            wd.ellipse((px - w, py - w * 0.9, px + w, py + w * 0.9), shade)
            wd.ellipse((px - w * 0.86, py - w * 0.78, px + w * 0.86, py + w * 0.74), col)
            if ring < 2:
                wd.ellipse((px - w * 0.5, py - w * 0.55, px + w * 0.35, py + w * 0.1), (252, 246, 232))
    # 中心：ピンクのぼかしと金の粒
    wd.ellipse((cx - r * 0.3, cy - r * 0.3, cx + r * 0.3, cy + r * 0.3), PINK)
    wd.ellipse((cx - r * 0.18, cy - r * 0.18, cx + r * 0.18, cy + r * 0.18), (214, 120, 118))
    for k in range(10):
        a = 2 * math.pi * k / 10
        wd.ellipse((cx + math.cos(a) * r * 0.2 - r * 0.04, cy + math.sin(a) * r * 0.2 - r * 0.04,
                    cx + math.cos(a) * r * 0.2 + r * 0.04, cy + math.sin(a) * r * 0.2 + r * 0.04), GOLD_LIGHT)


def draw_bud(wd, cx, cy, r):
    wd.ellipse((cx - r, cy - r, cx + r, cy + r), CREAM_SHADE)
    wd.ellipse((cx - r * 0.85, cy - r * 0.9, cx + r * 0.85, cy + r * 0.75), CREAM)
    wd.ellipse((cx - r * 0.3, cy - r * 0.3, cx + r * 0.3, cy + r * 0.3), PINK)


def draw_scroll(wd, cx, cy, r, ang, turns, width, mirror=1):
    """唐草（渦を巻く金のつる）。"""
    pts = []
    n = 60
    for i in range(n + 1):
        t = i / n
        a = ang + mirror * t * turns * 2 * math.pi
        rr = r * (1 - 0.8 * t)
        pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
    wd.line(pts, GOLD_DARK, width + 4)
    wd.line(pts, GOLD, width)
    wd.line(pts, GOLD_LIGHT, max(1, width // 3))


def draw_lattice(img, cx, cy, rx, ry, cell, S):
    """金の細かい格子（楕円の範囲の中だけ）。"""
    lay = Image.new("L", img.size, 0)
    ld = ImageDraw.Draw(lay)
    for dx in (-S, 0, S):
        for dy in (-S, 0, S):
            ld.ellipse((cx - rx + dx, cy - ry + dy, cx + rx + dx, cy + ry + dy), 255)
    net = Image.new("RGB", img.size, RED)
    nd = ImageDraw.Draw(net)
    for k in range(-2 * S // cell, 2 * S // cell + 2):
        o = k * cell
        nd.line([(o, 0), (o + S, S)], fill=GOLD, width=max(2, cell // 6))
        nd.line([(o + S, 0), (o, S)], fill=GOLD, width=max(2, cell // 6))
    # 格子の目の中に小さな点
    for i in range(0, S, cell):
        for j in range(0, S, cell):
            nd.ellipse((i + cell // 2 - 2, j - 2, i + cell // 2 + 2, j + 2), GOLD_LIGHT)
    img.paste(net, (0, 0), lay.filter(ImageFilter.GaussianBlur(2)))


def kinkazan(size=1024):
    S = size * 2   # 2倍で描いて縮める（ふちをなめらかに）
    rng = random.Random(8)
    base = Image.new("RGB", (S, S), RED)
    # 地の赤：織りのむら
    nz = periodic_noise(S, 8, 3, 4)
    arr = np.asarray(base, dtype=np.float64)
    arr *= (0.82 + 0.3 * nz)[..., None]
    base = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))

    # 金の格子（花のあいだ）
    for (cx, cy) in ((0.5, 0.0), (0.0, 0.5)):
        draw_lattice(base, cx * S, cy * S, S * 0.26, S * 0.22, S // 48, S)

    motif = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    wd = WrapDraw(motif)

    def medallion(cx, cy, scale):
        # 葉とつる（放射状）
        for k in range(8):
            a = 2 * math.pi * k / 8 + rng.random() * 0.3
            draw_leaf(wd, cx + math.cos(a) * S * 0.05 * scale, cy + math.sin(a) * S * 0.05 * scale,
                      S * 0.16 * scale, S * 0.032 * scale, a + rng.uniform(-0.4, 0.4))
        for k in range(6):
            a = 2 * math.pi * k / 6 + 0.5
            draw_scroll(wd, cx + math.cos(a) * S * 0.17 * scale, cy + math.sin(a) * S * 0.17 * scale,
                        S * 0.045 * scale, a + math.pi, 1.3, int(S * 0.007 * scale) + 2, 1 if k % 2 else -1)
        # 周りの小さな花とつぼみ
        for k in range(6):
            a = 2 * math.pi * k / 6 + 0.25
            px, py = cx + math.cos(a) * S * 0.135 * scale, cy + math.sin(a) * S * 0.135 * scale
            draw_peony(wd, px, py, S * 0.04 * scale, rng)
        for k in range(10):
            a = 2 * math.pi * k / 10 + 0.1
            draw_bud(wd, cx + math.cos(a) * S * 0.21 * scale, cy + math.sin(a) * S * 0.21 * scale, S * 0.014 * scale)
        # 中央の大輪
        draw_peony(wd, cx, cy, S * 0.075 * scale, rng)

    # すき間を埋める葉・つる・つぼみ（花の中心から離れた所）
    centers = [(0, 0), (S, 0), (0, S), (S, S), (S * 0.5, S * 0.5)]
    for _ in range(140):
        x, y = rng.random() * S, rng.random() * S
        dmin = min(math.hypot(x - cx, y - cy) for cx, cy in centers)
        if dmin < S * 0.2:
            continue
        a = rng.random() * 2 * math.pi
        if rng.random() < 0.55:
            draw_leaf(wd, x, y, S * rng.uniform(0.05, 0.09), S * rng.uniform(0.012, 0.02), a)
        elif rng.random() < 0.6:
            draw_scroll(wd, x, y, S * rng.uniform(0.02, 0.035), a, 1.2, int(S * 0.005) + 2, rng.choice((1, -1)))
        else:
            draw_bud(wd, x, y, S * rng.uniform(0.01, 0.016))
    medallion(S * 0.0, S * 0.0, 1.45)     # 角（= 4隅で1つ）
    medallion(S * 0.5, S * 0.5, 1.45)     # 中央
    # 格子の上の花束
    for (cx, cy) in ((0.5, 0.0), (0.0, 0.5)):
        for k in range(6):
            a = k * math.pi / 3 + 0.3
            draw_leaf(wd, cx * S, cy * S, S * 0.1, S * 0.022, a)
        for k in range(4):
            a = k * math.pi / 2 + 0.8
            draw_peony(wd, cx * S + math.cos(a) * S * 0.06, cy * S + math.sin(a) * S * 0.06, S * 0.03, rng)
        draw_peony(wd, cx * S, cy * S, S * 0.045, rng)

    # 織りの盛り上がり：図柄の下に影、上に光
    alpha = motif.split()[3]
    shadow = Image.new("RGB", (S, S), RED_DARK)
    sh_mask = ImageChops.offset(alpha, 4, 6).filter(ImageFilter.GaussianBlur(5))
    out = base.copy()
    out.paste(shadow, (0, 0), sh_mask.point(lambda v: int(v * 0.85)))
    out.paste(motif, (0, 0), alpha)
    # 細かい織り目（糸の凹凸）
    weave = np.zeros((S, S))
    yy, xx = np.mgrid[0:S, 0:S]
    weave += 0.5 + 0.5 * np.sin(xx * 2 * np.pi / 6) * np.sin(yy * 2 * np.pi / 6)
    arr = np.asarray(out, dtype=np.float64)
    m = (np.asarray(alpha, dtype=np.float64) / 255.0)[..., None]
    arr *= (0.94 + 0.08 * weave[..., None] * (0.5 + 0.5 * m))
    out = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))
    return out.resize((size, size), Image.LANCZOS)


def velvet(size=512):
    nz = periodic_noise(size, 4, 11, 5)
    fine = periodic_noise(size, 64, 12, 2)
    base = np.array([138, 8, 14], dtype=np.float64)
    shade = 0.72 + 0.38 * nz + 0.1 * (fine - 0.5)
    arr = base[None, None, :] * shade[..., None]
    arr[..., 1] += 6 * nz
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))


def wood(size=512):
    yy, xx = np.mgrid[0:size, 0:size] / size
    nz = periodic_noise(size, 4, 21, 4)
    grain = np.sin((yy * 34 + nz * 1.6) * 2 * np.pi)
    # 繊維：横に長いすじ
    fib = np.asarray(Image.fromarray((periodic_noise(size, 64, 23, 2) * 255).astype(np.uint8)).resize((size // 8, size)).resize((size, size)), dtype=np.float64) / 255.0
    fine = 0.6 * fib + 0.4 * periodic_noise(size, 32, 22, 2)
    t = 0.5 + 0.5 * grain
    dark = np.array([46, 20, 10], dtype=np.float64)
    light = np.array([120, 58, 26], dtype=np.float64)
    arr = dark + (light - dark) * (t ** 1.6)[..., None]
    arr *= (0.9 + 0.2 * fine)[..., None]
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))


def marble(size=512):
    nz = periodic_noise(size, 4, 31, 5)
    veins = np.abs(np.sin((nz * 9.0) * np.pi))
    veins = 1 - np.clip(veins * 6, 0, 1)        # 細い白い筋
    base = np.array([58, 38, 28], dtype=np.float64)
    arr = base * (0.75 + 0.5 * periodic_noise(size, 8, 32, 3))[..., None]
    arr += np.array([150, 130, 110]) * (veins ** 2)[..., None]
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))


def main():
    os.makedirs(OUT, exist_ok=True)
    kinkazan().save(os.path.join(OUT, "Kinkazan.png"))
    velvet().save(os.path.join(OUT, "Velvet.png"))
    wood().save(os.path.join(OUT, "Wood.png"))
    marble().save(os.path.join(OUT, "Marble.png"))
    print("書き出し完了:", OUT)


if __name__ == "__main__":
    main()
