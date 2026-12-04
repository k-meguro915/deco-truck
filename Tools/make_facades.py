"""
『デコトラ・レジェンド』建物の外壁テクスチャ（Blender で立体を作って真正面から描く）

1枚 = 横 8 区画（1区画 3.6m）× 縦 8 階（1階 3.5m）= 28.8m × 28m。Unity の FacadeKit と同じ割り付け。
各階の下 0.95m は窓の無い腰壁（建物の上端がここで切れても不自然にならない）。
種類：0 事務所 / 1 マンション / 2 ガラス張り / 3 古い雑居ビル / 4 戸建て。各 3 色。

書き出し（Resources/Facades/）:
  facade_S_V.png      色（a = ツヤ）
  facade_S_V_n.png    凹凸（接空間の法線）
  facade_S_V_e.png    夜の明かり
使い方: blender -b -P make_facades.py -- 出力フォルダ [解像度]
"""

import math
import os
import random
import sys

import bpy
import numpy as np

OUT = "/tmp/dk/facades"
RES = 2048
if "--" in sys.argv:
    a = sys.argv[sys.argv.index("--") + 1:]
    if a:
        OUT = a[0]
    if len(a) > 1:
        RES = int(a[1])
os.makedirs(OUT, exist_ok=True)

BAY, FLOOR, N = 3.6, 3.5, 8
WIDTH, HEIGHT = BAY * N, FLOOR * N

# ---- 材質の登録：名前 → (色, ツヤ, 夜の明かりの色) ----
MATS = {}


def mat(name, col, smooth=0.2, emit=(0, 0, 0)):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    MATS[name] = (tuple(col), smooth, tuple(emit))
    return m


LIGHTS = [(1.0, 0.78, 0.5), (1.0, 0.88, 0.7), (0.95, 0.95, 0.9), (0.82, 0.9, 1.0), (1.0, 0.7, 0.45)]


def lit_variants(prefix, base_col, smooth, rng, n=6, scale=1.0):
    """明かりのついた窓の材質を n 通り（色と明るさが違う）作って返す。"""
    out = []
    for i in range(n):
        c = LIGHTS[rng.randrange(len(LIGHTS))]
        k = (0.18 + 0.82 * rng.random() ** 1.6) * scale
        out.append(mat("%s%d" % (prefix, i), base_col, smooth, tuple(x * k for x in c)))
    return out


def jitter(c, k, rng):
    f = 1.0 + (rng.random() - 0.5) * k
    return tuple(max(0.0, min(1.0, v * f)) for v in c)


# ---- 形（頂点を直接ためて、最後に1つの形にする：bpy.ops を使うより桁違いに速い）----
GEO = {"v": [], "f": [], "m": []}
MAT_INDEX = {}


def _mi(m):
    if m.name not in MAT_INDEX:
        MAT_INDEX[m.name] = len(MAT_INDEX)
    return MAT_INDEX[m.name]


def box(x0, x1, z0, z1, y0, y1, m, objs=None):
    """x: 左右、z: 高さ、y: 奥行き（手前が負）。"""
    v = GEO["v"]
    b = len(v)
    for k in range(8):
        v.append((x1 if k & 1 else x0, y1 if k & 2 else y0, z1 if k & 4 else z0))
    mi = _mi(m)
    for f in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)):
        GEO["f"].append(tuple(b + i for i in f))
        GEO["m"].append(mi)


def cyl(x, z0, z1, y, r, m, objs=None, axis="z", seg=12):
    v = GEO["v"]
    b = len(v)
    for i in range(seg):
        a = 2 * math.pi * i / seg
        dx, dy = r * math.cos(a), r * math.sin(a)
        v.append((x + dx, y + dy, z0))
        v.append((x + dx, y + dy, z1))
    mi = _mi(m)
    for i in range(seg):
        j = (i + 1) % seg
        GEO["f"].append((b + 2 * i, b + 2 * j, b + 2 * j + 1, b + 2 * i + 1))
        GEO["m"].append(mi)
    GEO["f"].append(tuple(b + 2 * i + 1 for i in range(seg)))
    GEO["m"].append(mi)


def join(objs, name):
    me = bpy.data.meshes.new(name)
    me.from_pydata(GEO["v"], [], GEO["f"])
    for nm, i in sorted(MAT_INDEX.items(), key=lambda t: t[1]):
        me.materials.append(bpy.data.materials[nm])
    me.polygons.foreach_set("material_index", GEO["m"])
    me.update()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


# =============================================================================
# 窓まわりの共通部品
# =============================================================================
def window(x0, x1, z0, z1, depth, frame_m, glass_m, objs, mullions=1, transoms=0, fw=0.05, rng=None, deco=None):
    """壁の穴（奥まった窓）：枠・方立・ガラス。depth = 壁の面からガラスまでの奥行き。"""
    # 奥の抱き（四方の側面）は真正面からは見えないが、陰（AO）を作る
    box(x0, x1, z0 - 0.02, z0, 0.0, depth, frame_m, objs)          # 下枠の台
    box(x0, x1, z1 - fw, z1, depth - 0.02, depth, frame_m, objs)
    box(x0, x1, z0, z0 + fw, depth - 0.02, depth, frame_m, objs)
    box(x0, x0 + fw, z0, z1, depth - 0.02, depth, frame_m, objs)
    box(x1 - fw, x1, z0, z1, depth - 0.02, depth, frame_m, objs)
    for k in range(1, mullions + 1):
        x = x0 + (x1 - x0) * k / (mullions + 1)
        box(x - fw * 0.6, x + fw * 0.6, z0, z1, depth - 0.025, depth, frame_m, objs)
    for k in range(1, transoms + 1):
        z = z0 + (z1 - z0) * k / (transoms + 1)
        box(x0, x1, z - fw * 0.5, z + fw * 0.5, depth - 0.025, depth, frame_m, objs)
    box(x0, x1, z0, z1, depth, depth + 0.01, glass_m, objs)
    # 窓台（手前に出る水切り）
    box(x0 - 0.04, x1 + 0.04, z0 - 0.05, z0, -0.04, 0.02, frame_m, objs)


def blinds(x0, x1, z0, z1, y, m, objs, drop):
    """ブラインド（上から drop 割まで）。"""
    zt = z1
    zb = z1 - (z1 - z0) * drop
    k = 0
    z = zt - 0.03
    while z > zb:
        box(x0 + 0.02, x1 - 0.02, z - 0.012, z, y - 0.004, y, m, objs)
        z -= 0.04
        k += 1


def wall_rects(xb, zb, win, x_end=None, z_end=None):
    """1区画の壁の面を、窓（x0, x1, z0, z1）の穴を除いた長方形の列で返す。"""
    xe = xb + BAY if x_end is None else x_end
    ze = zb + FLOOR if z_end is None else z_end
    if win is None:
        return [(xb, xe, zb, ze)]
    x0, x1, z0, z1 = win
    return [(xb, xe, zb, z0), (xb, xe, z1, ze), (xb, x0, z0, z1), (x1, xe, z0, z1)]


def wall_face(rects, m, y0=0.0, depth=0.2, grooves=None):
    """壁の面（手前の面が y0）。grooves = (目地の材質, 横の間隔, 縦の間隔, 幅)。"""
    for (x0, x1, z0, z1) in rects:
        if x1 - x0 < 1e-3 or z1 - z0 < 1e-3:
            continue
        box(x0, x1, z0, z1, y0, y0 + depth, m)
        if grooves:
            gm, dz, dx, w = grooves
            if dz:
                z = math.ceil(z0 / dz) * dz
                while z < z1 - w:
                    box(x0, x1, z, z + w, y0 - 0.003, y0, gm)
                    z += dz
            if dx:
                x = math.ceil(x0 / dx) * dx
                while x < x1 - w:
                    box(x, x + w, z0, z1, y0 - 0.003, y0, gm)
                    x += dx


# =============================================================================
# 種類ごとの外壁
# =============================================================================
def facade_office(v, rng):
    pal = [((0.66, 0.64, 0.6), (0.58, 0.6, 0.62)), ((0.52, 0.53, 0.55), (0.3, 0.31, 0.33)), ((0.74, 0.7, 0.62), (0.62, 0.6, 0.56))][v]
    wall = mat("wall", pal[0], 0.15)
    wall2 = mat("wall2", jitter(pal[0], 0.15, rng), 0.15)
    seam = mat("seam", tuple(c * 0.6 for c in pal[0]), 0.1)
    frame = mat("frame", pal[1], 0.55)
    glass = mat("glass", (0.05, 0.065, 0.08), 0.95)
    blind = mat("blind", (0.75, 0.75, 0.72), 0.3)
    lit_glass = lit_variants("glass_lit", (0.06, 0.07, 0.085), 0.95, rng)
    lit_blind = lit_variants("blind_lit", (0.78, 0.78, 0.74), 0.3, rng, scale=0.6)
    objs = []
    box(0, WIDTH, 0, HEIGHT, 0.3, 0.5, wall)                               # 奥（窓の奥の壁）
    for f in range(N):
        zb = f * FLOOR
        for b in range(N):
            xb = b * BAY
            win = (xb + 0.42, xb + BAY - 0.14, zb + 0.95, zb + 3.12)
            wall_face(wall_rects(xb, zb, win), wall, 0.0, 0.2, (seam, 0.5, 1.2, 0.012))
            box(xb, xb + 0.28, zb, zb + FLOOR, -0.08, 0.0, wall2)            # 柱型
            lit = rng.random() < 0.38
            li = rng.randrange(len(lit_glass))
            window(win[0], win[1], win[2], win[3], 0.14, frame, lit_glass[li] if lit else glass, objs, mullions=1, transoms=0, fw=0.05)
            if rng.random() < 0.4:
                blinds(win[0] + 0.05, win[1] - 0.05, win[2] + 0.05, win[3] - 0.05, 0.13, lit_blind[li] if lit else blind, objs, 0.2 + rng.random() * 0.7)
        box(0, WIDTH, zb, zb + 0.02, -0.005, 0.0, seam)
    return objs


def facade_mansion(v, rng):
    pal = [(0.86, 0.83, 0.76), (0.62, 0.45, 0.36), (0.78, 0.78, 0.76)][v]
    wall = mat("wall", pal, 0.15)
    slab = mat("slab", (0.84, 0.83, 0.8), 0.15)
    soffit = mat("soffit", (0.55, 0.55, 0.53), 0.1)
    fin = mat("fin", jitter(pal, 0.08, rng), 0.15)
    frame = mat("frame", (0.7, 0.71, 0.72), 0.55)
    glass = mat("glass", (0.05, 0.06, 0.075), 0.95)
    rail_glass = mat("railglass", (0.55, 0.6, 0.62), 0.6)
    rail_bar = mat("railbar", (0.25, 0.26, 0.27), 0.5)
    ac = mat("ac", (0.82, 0.82, 0.8), 0.35)
    acdark = mat("acdark", (0.15, 0.15, 0.15), 0.2)
    curtains = [mat("cur%d" % i, c, 0.1) for i, c in enumerate([(0.86, 0.82, 0.72), (0.72, 0.78, 0.84), (0.84, 0.74, 0.62), (0.92, 0.9, 0.86),
                                                                 (0.6, 0.66, 0.55)])]
    curtains_lit = [mat("curl%d" % i, MATS["cur%d" % i][0], 0.1, tuple(c * (0.25 + 0.45 * rng.random()) * m for c, m in zip(rng.choice(LIGHTS), MATS["cur%d" % i][0])))
                    for i in range(5)]
    glass_lits = lit_variants("glass_lit", (0.07, 0.065, 0.06), 0.95, rng)
    laundry = [mat("cloth%d" % i, c, 0.1) for i, c in enumerate([(0.9, 0.9, 0.9), (0.3, 0.45, 0.75), (0.85, 0.5, 0.5), (0.95, 0.85, 0.4)])]
    objs = []
    bar_rail = v == 1
    box(0, WIDTH, 0, HEIGHT, 0.4, 0.6, wall, objs)
    for f in range(N):
        zb = f * FLOOR
        for b in range(N):
            xb = b * BAY
            # 奥の壁と掃き出し窓（バルコニーの奥 1.2m）
            lit = rng.random() < 0.4
            window(xb + 0.35, xb + BAY - 0.35, zb + 0.3, zb + 2.75, 0.02, frame, rng.choice(glass_lits) if lit else glass, objs, mullions=1, fw=0.05)
            # 窓の前に移しておく（バルコニーの奥 = y 0.0 〜 0.4 の間）
            if rng.random() < 0.75:
                ci = rng.randrange(5)
                cm = curtains_lit[ci] if lit else curtains[ci]
                w = rng.choice([0.5, 0.9, 1.4])
                box(xb + 0.42, xb + 0.42 + w, zb + 0.35, zb + 2.7, 0.0, 0.015, cm, objs)
                if rng.random() < 0.6:
                    box(xb + BAY - 0.42 - w * 0.7, xb + BAY - 0.42, zb + 0.35, zb + 2.7, 0.0, 0.015, cm, objs)
            # バルコニーの天井の陰
            box(xb, xb + BAY, zb + 2.95, zb + FLOOR, -1.2, 0.4, soffit, objs)
            # 室外機・物干し
            if rng.random() < 0.55:
                ax = xb + 0.3 + rng.random() * (BAY - 1.2)
                box(ax, ax + 0.8, zb + 0.25, zb + 0.85, -0.55, -0.25, ac, objs)
                cyl(ax + 0.4, zb + 0.35, zb + 0.75, -0.56, 0.17, acdark, objs)
            if rng.random() < 0.35:
                box(xb + 0.3, xb + BAY - 0.3, zb + 2.3, zb + 2.33, -0.8, -0.77, rail_bar, objs)
                for k in range(rng.randrange(2, 6)):
                    cx = xb + 0.4 + rng.random() * (BAY - 1.2)
                    box(cx, cx + 0.35 + rng.random() * 0.3, zb + 1.5 + rng.random() * 0.3, zb + 2.3, -0.79, -0.76, rng.choice(laundry), objs)
            # 戸境の壁（縦のひれ）
            box(xb - 0.1, xb + 0.1, zb, zb + FLOOR, -1.25, 0.4, fin, objs)
            # バルコニーの床の先端と手すり
            box(xb, xb + BAY, zb, zb + 0.28, -1.3, -1.2, slab, objs)
            if bar_rail:
                box(xb, xb + BAY, zb + 1.1, zb + 1.16, -1.32, -1.26, rail_bar, objs)
                x = xb + 0.15
                while x < xb + BAY - 0.1:
                    box(x, x + 0.02, zb + 0.28, zb + 1.1, -1.3, -1.28, rail_bar, objs)
                    x += 0.11
            else:
                box(xb + 0.1, xb + BAY - 0.1, zb + 0.28, zb + 1.1, -1.3, -1.28, rail_glass, objs)
                box(xb, xb + BAY, zb + 1.1, zb + 1.18, -1.33, -1.25, slab, objs)
    return objs


def facade_glass(v, rng):
    tint = [(0.08, 0.13, 0.2), (0.08, 0.15, 0.14), (0.15, 0.12, 0.09)][v]
    glass = mat("glass", tint, 0.96)
    spand = mat("spandrel", tuple(c * 0.55 for c in tint), 0.95)
    mull = mat("mullion", (0.36, 0.38, 0.4), 0.7)
    ceil = mat("ceiling_lit", tuple(c * 1.2 for c in tint), 0.95, (0.8, 0.86, 0.92))
    glass_lits = lit_variants("glass_lit", tuple(c * 1.1 for c in tint), 0.96, rng, scale=0.55)
    objs = []
    box(0, WIDTH, 0, HEIGHT, 0.2, 0.4, spand, objs)
    for f in range(N):
        zb = f * FLOOR
        lit_floor = rng.random() < 0.5
        box(0, WIDTH, zb, zb + 0.55, 0.0, 0.02, spand, objs)
        for b in range(N * 3):
            x0 = b * 1.2
            lit = lit_floor and rng.random() < 0.8
            box(x0, x0 + 1.2, zb + 0.55, zb + FLOOR, 0.0, 0.02, glass_lits[(b // 4 + f) % len(glass_lits)] if lit else glass, objs)
            if lit:
                box(x0, x0 + 1.2, zb + FLOOR - 0.12, zb + FLOOR - 0.05, -0.002, 0.0, ceil, objs)
        for b in range(N * 3 + 1):
            box(b * 1.2 - 0.03, b * 1.2 + 0.03, zb, zb + FLOOR, -0.12, 0.0, mull, objs)
        box(0, WIDTH, zb + 0.52, zb + 0.58, -0.06, 0.0, mull, objs)
    return objs


def facade_old(v, rng):
    pal = [(0.52, 0.4, 0.32), (0.55, 0.55, 0.52), (0.62, 0.56, 0.46)][v]
    tile = mat("tile", pal, 0.25)
    grout = mat("grout", tuple(c * 0.72 for c in pal), 0.1)
    frame = mat("frame", (0.62, 0.63, 0.64), 0.5)
    glass = mat("glass", (0.06, 0.07, 0.08), 0.93)
    stain = mat("stain", tuple(c * 0.62 for c in pal), 0.1)
    ac = mat("ac", (0.78, 0.77, 0.74), 0.3)
    acdark = mat("acdark", (0.12, 0.12, 0.12), 0.2)
    pipe = mat("pipe", (0.7, 0.7, 0.68), 0.3)
    signs = [mat("sign%d" % i, c, 0.5, tuple(x * 0.9 for x in c)) for i, c in enumerate([(0.85, 0.15, 0.15), (0.95, 0.8, 0.2), (0.15, 0.45, 0.85),
                                                                                         (0.95, 0.95, 0.9), (0.2, 0.65, 0.35)])]
    signtext = mat("signtext", (0.08, 0.08, 0.1), 0.4)
    glass_lit = lit_variants("glass_lit", (0.08, 0.075, 0.07), 0.93, rng) + [mat("glass_litc%d" % i, (0.08, 0.075, 0.07), 0.93, c)
                                                                         for i, c in enumerate([(0.8, 0.3, 0.45), (0.35, 0.7, 0.8)])]
    objs = []
    box(0, WIDTH, 0, HEIGHT, 0.3, 0.5, tile)
    for f in range(N):
        zb = f * FLOOR
        for b in range(N):
            xb = b * BAY
            lit = rng.random() < 0.32
            g = rng.choice(glass_lit) if lit else glass
            win = (xb + 0.75, xb + BAY - 0.75, zb + 1.0, zb + 2.85)
            wall_face(wall_rects(xb, zb, win), tile, 0.0, 0.2, (grout, 0.06, 0.23, 0.008))
            window(win[0], win[1], win[2], win[3], 0.1, frame, g, objs, mullions=1, transoms=0, fw=0.045)
            # 窓の下の雨だれの筋
            if rng.random() < 0.6:
                for k in range(3):
                    sx = xb + 0.8 + rng.random() * (BAY - 1.6)
                    box(sx, sx + 0.03 + rng.random() * 0.05, zb + 0.2 + rng.random() * 0.4, zb + 0.97, -0.003, -0.001, stain, objs)
            if rng.random() < 0.3:                        # 壁掛けの室外機
                ax = xb + 0.6 + rng.random() * (BAY - 1.6)
                box(ax, ax + 0.75, zb + 0.15, zb + 0.72, -0.45, -0.1, ac, objs)
                cyl(ax + 0.37, zb + 0.25, zb + 0.62, -0.46, 0.16, acdark, objs)
            if rng.random() < 0.14:                       # 看板
                sm = rng.choice(signs)
                sx = xb + 0.3
                box(sx, sx + BAY - 0.6, zb + 2.95, zb + 3.42, -0.18, -0.05, sm, objs)
                for k in range(rng.randrange(3, 6)):
                    cx = sx + 0.25 + k * 0.5
                    if cx + 0.35 < sx + BAY - 0.7:
                        box(cx, cx + 0.34, zb + 3.04, zb + 3.33, -0.19, -0.18, signtext, objs)
        # 縦の雨どい
    for px in (0.12, WIDTH * 0.5 + 0.1, WIDTH - 0.2):
        cyl(px, 0, HEIGHT, -0.08, 0.05, pipe, objs)
    return objs


def facade_house(v, rng):
    pal = [(0.88, 0.86, 0.8), (0.62, 0.66, 0.7), (0.72, 0.6, 0.48)][v]
    siding = mat("siding", pal, 0.2)
    groove = mat("groove", tuple(c * 0.78 for c in pal), 0.1)
    frame = mat("frame", (0.8, 0.8, 0.78), 0.5)
    glass = mat("glass", (0.07, 0.08, 0.09), 0.93)
    shutter = mat("shutter", (0.62, 0.62, 0.6), 0.35)
    grille = mat("grille", (0.72, 0.72, 0.7), 0.5)
    eave = mat("eave", (0.35, 0.35, 0.36), 0.3)
    glass_lits = lit_variants("glass_lit", (0.09, 0.08, 0.07), 0.93, rng, scale=0.8)
    objs = []
    box(0, WIDTH, 0, HEIGHT, 0.3, 0.5, siding)
    for f in range(N):
        zb = f * FLOOR
        for b in range(N):
            xb = b * BAY
            if rng.random() < 0.35:
                wall_face(wall_rects(xb, zb, None), siding, 0.0, 0.2, (groove, 0.25, 0, 0.012))
                continue
            wide = rng.random() < 0.4
            x0, x1 = (xb + 0.5, xb + BAY - 0.5) if wide else (xb + 1.1, xb + BAY - 1.1)
            wall_face(wall_rects(xb, zb, (x0, x1, zb + 1.1, zb + 2.55)), siding, 0.0, 0.2, (groove, 0.25, 0, 0.012))
            lit = rng.random() < 0.4
            window(x0, x1, zb + 1.1, zb + 2.55, 0.06, frame, rng.choice(glass_lits) if lit else glass, objs, mullions=1 if wide else 0, fw=0.04)
            if wide and rng.random() < 0.5:              # 雨戸の戸袋
                box(x1 + 0.02, x1 + 0.7, zb + 1.05, zb + 2.6, -0.12, 0.0, shutter, objs)
            elif not wide and rng.random() < 0.6:        # 面格子
                gx = x0 + 0.05
                while gx < x1 - 0.04:
                    box(gx, gx + 0.02, zb + 1.12, zb + 2.5, -0.08, -0.06, grille, objs)
                    gx += 0.12
            box(x0 - 0.12, x1 + 0.12, zb + 2.6, zb + 2.68, -0.35, 0.0, eave, objs)   # 庇
    return objs


BUILDERS = [facade_office, facade_mansion, facade_glass, facade_old, facade_house]


# =============================================================================
# 描画（真正面の平行投影）
# =============================================================================
def setup_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.render.resolution_x = RES
    sc.render.resolution_y = int(RES * HEIGHT / WIDTH)
    sc.render.film_transparent = False
    sc.view_settings.view_transform = "Standard"
    sc.render.image_settings.file_format = "OPEN_EXR"
    sc.render.image_settings.color_depth = "32"
    cam = bpy.data.cameras.new("cam")
    cam.type = "ORTHO"
    cam.ortho_scale = WIDTH
    o = bpy.data.objects.new("cam", cam)
    sc.collection.objects.link(o)
    o.location = (WIDTH / 2, -30.0, HEIGHT / 2)
    o.rotation_euler = (math.pi / 2, 0, 0)
    sc.camera = o
    w = bpy.data.worlds.new("w")
    sc.world = w
    return sc


def set_mode(mode):
    """全部の材質を、描きたい値をそのまま出す発光にする。mode = albedo / smooth / emit / normal / ao"""
    for name, (col, sm, em) in MATS.items():
        m = bpy.data.materials[name]
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        e = nt.nodes.new("ShaderNodeEmission")
        e.inputs["Strength"].default_value = 1.0
        nt.links.new(e.outputs[0], out.inputs[0])
        if mode == "albedo":
            e.inputs["Color"].default_value = (*col, 1)
        elif mode == "smooth":
            e.inputs["Color"].default_value = (sm, sm, sm, 1)
        elif mode == "emit":
            e.inputs["Color"].default_value = (*em, 1)
        elif mode == "depth":
            g = nt.nodes.new("ShaderNodeNewGeometry")
            sep = nt.nodes.new("ShaderNodeSeparateXYZ")
            nt.links.new(g.outputs["Position"], sep.inputs[0])
            comb = nt.nodes.new("ShaderNodeCombineXYZ")
            nt.links.new(sep.outputs["Y"], comb.inputs[0])
            nt.links.new(sep.outputs["Y"], comb.inputs[1])
            nt.links.new(sep.outputs["Y"], comb.inputs[2])
            nt.links.new(comb.outputs[0], e.inputs["Color"])
        elif mode == "ao":
            ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
            ao.inputs["Distance"].default_value = 1.2
            ao.samples = 16
            nt.links.new(ao.outputs["AO"], e.inputs["Color"])


def render(path, samples):
    sc = bpy.context.scene
    sc.cycles.samples = samples
    sc.cycles.use_denoising = False
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(path)
    a = np.array(img.pixels[:], dtype=np.float32).reshape(img.size[1], img.size[0], 4)
    bpy.data.images.remove(img)
    return a


def save_png(path, arr, srgb):
    h, w = arr.shape[:2]
    img = bpy.data.images.new("out", w, h, alpha=True, float_buffer=False)
    img.colorspace_settings.name = "sRGB" if srgb else "Non-Color"
    img.pixels[:] = np.clip(arr, 0, 1).astype(np.float32).ravel()
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def lin2srgb(x):
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(np.clip(x, 0, None), 1 / 2.4) - 0.055)


def build_one(style, var):
    setup_scene()
    MATS.clear()
    GEO["v"].clear(); GEO["f"].clear(); GEO["m"].clear(); MAT_INDEX.clear()
    rng = random.Random(style * 100 + var * 7 + 3)
    objs = BUILDERS[style](var, rng)
    join(objs, "facade")
    tmp = "/tmp/dk/_fac.exr"
    # 縁のギザギザ・ザラつきが出ないよう、どれも十分な回数で描く（1画素の中を何度も測って平均する）
    set_mode("albedo")
    alb = render(tmp, 16)
    set_mode("ao")
    ao = render(tmp, 40)
    set_mode("smooth")
    sm = render(tmp, 12)
    set_mode("emit")
    em = render(tmp, 12)
    set_mode("depth")
    dp = render(tmp, 16)
    H, Wd = alb.shape[:2]
    rs = np.random.RandomState(style * 10 + var)

    def noise(scale_px, octaves=4):
        acc = np.zeros((H, Wd), np.float32)
        amp, tot = 1.0, 0.0
        for o in range(octaves):
            sp = max(1, int(scale_px / (2 ** o)))
            g = rs.rand(H // sp + 2, Wd // sp + 2).astype(np.float32)
            yy = np.linspace(0, H / sp, H, endpoint=False)
            xx = np.linspace(0, Wd / sp, Wd, endpoint=False)
            y0, x0 = yy.astype(int), xx.astype(int)
            fy, fx = (yy - y0)[:, None], (xx - x0)[None, :]
            fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
            a = g[y0][:, x0]; b = g[y0][:, x0 + 1]; c = g[y0 + 1][:, x0]; d = g[y0 + 1][:, x0 + 1]
            acc += amp * ((a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy)
            tot += amp
            amp *= 0.5
        return acc / tot

    # 色：陰（AO）を焼き込み、うっすらした汚れのまだらと、上から下への雨だれの筋を重ねる
    occ = 0.3 + 0.7 * np.clip(ao[..., :3].mean(axis=2, keepdims=True), 0, 1)
    mott = noise(H / 6.0)[..., None]
    streak = noise(H / 3.0, 2)
    streak = np.repeat(noise(H, 1)[:1, :], H, axis=0) * 0.5 + 0.5 * streak
    glassy = (sm[..., :1] > 0.85).astype(np.float32)
    dirt = 1.0 - (1 - glassy) * (0.16 * (mott - 0.5) * 2 + 0.1 * np.clip(streak[..., None] - 0.55, 0, 1) * 3)
    col = alb[..., :3] * occ * np.clip(dirt, 0.6, 1.15)
    rgba = np.concatenate([lin2srgb(col), sm[..., :1] * (1 - 0.15 * (1 - glassy) * mott)], axis=2)
    base = os.path.join(OUT, "facade_%d_%d" % (style, var))
    save_png(base + ".png", rgba, True)
    # 凹凸：奥行き（手前ほど高い）の傾きから法線を作る
    h = -dp[..., 0]
    h = h + (noise(H / 40.0, 2) - 0.5) * 0.004 * (1 - glassy[..., 0])        # 壁のざらつき
    px = WIDTH / Wd
    gx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) / (2 * px)
    gy = (np.roll(h, 1, axis=0) - np.roll(h, -1, axis=0)) / (2 * px)
    k = 0.35
    gx = np.clip(gx * k, -2, 2); gy = np.clip(gy * k, -2, 2)
    nx, ny, nz = -gx, gy, np.ones_like(gx)
    ln = np.sqrt(nx * nx + ny * ny + nz * nz)
    tn = np.stack([nx / ln * 0.5 + 0.5, ny / ln * 0.5 + 0.5, nz / ln * 0.5 + 0.5, np.ones_like(nx)], axis=2)
    save_png(base + "_n.png", tn, False)
    e = np.concatenate([lin2srgb(np.clip(em[..., :3], 0, 1)), np.ones_like(em[..., :1])], axis=2)
    save_png(base + "_e.png", e, True)
    # 正方形に直す（Unity の UV は 0〜1 で 28.8m × 28m）
    from PIL import Image
    for suf in ("", "_n", "_e"):
        im = Image.open(base + suf + ".png")
        im.resize((RES, RES), Image.LANCZOS).save(base + suf + ".png")
    print("書き出し:", base)


if __name__ == "__main__":
    only = os.environ.get("ONLY")
    for s in range(5):
        for v in range(3):
            if only and only != "%d_%d" % (s, v):
                continue
            build_one(s, v)
