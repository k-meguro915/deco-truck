"""
『デコトラ・レジェンド』デコトラ生成スクリプト v4（Blender 4.2 以降 / 5.x 用）

v3（make_dekotora_v3.py）をもとに、次を作り直す。
  - キャブの顔：実在の大型トラック風（前面がゆるく弧を描く、角の大きな回り込み、
    横桟の大きなグリル、角に回り込む異形ヘッドライトと昼間の光の帯、樹脂のバンパー）
  - 飾り：二段の舟形バンパー、ツノ、大型の鳥居、一番星、星形・ロケット形のマーカー

フロントガラス・窓・運転席の中の位置は v2/v3 と同じ（内装はそのまま合う）。
使い方: blender -b -P make_dekotora_v4.py -- 出力先.fbx
"""

import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy

import make_dekotora as md
import make_cabin as mc
import make_dekotora_v3 as v3
from make_dekotora import MeshBuilder, frange, angled_k, arc_profile, tank_lathe
from make_dekotora_v3 import grid, round_rect, loft_z, rr_box, ellipse_disc, uroko

W, Z_BACK = mc.W, mc.Z_BACK
Y_BOTTOM, Y_ROOF = mc.Y_BOTTOM, mc.Y_ROOF
WIN_Y0, WIN_Y1 = mc.WIN_Y0, mc.WIN_Y1
WIN_SMALL, WIN_BIG = mc.WIN_SMALL, mc.WIN_BIG
WS_Y0, WS_Y1, WS_X = mc.WS_Y0, mc.WS_Y1, mc.WS_X
fz = mc.fz

RF_LOW, RF_HI = 0.15, 0.15      # 前の角の丸み（内装が外へ出ない大きさ）
BOW = 0.07                      # 顔の弧のふくらみ（中央で前へ出る量）


def rf_at(y):
    if y <= 1.9:
        return RF_LOW
    if y >= WS_Y0:
        return RF_HI
    t = (y - 1.9) / (WS_Y0 - 1.9)
    return RF_LOW + (RF_HI - RF_LOW) * t


def bow_k(y):
    """顔の弧の効き（窓の下で 0 → 下へ行くほど 1）。"""
    return max(0.0, min(1.0, (1.97 - y) / 0.35))


def front_z(x, y):
    """外板の顔の表面の z（角の丸みの手前まで）。"""
    w = W
    flat = w - rf_at(y)
    t = min(1.0, abs(x) / flat)
    return fz(y) + BOW * bow_k(y) * (1.0 - t * t)


def corner_pt(a, y, off=0.0):
    """前の角の丸みの上の点。a = 0 で側面、90° で正面。右側 (+x)。"""
    rf = rf_at(y)
    cx = W - rf
    cz = fz(y) - rf
    r = rf + off
    return (cx + r * math.cos(a), y, cz + r * math.sin(a))


# =============================================================================
# 外板
# =============================================================================
def build_shell(collection, materials, root):
    RB, RR = 0.08, 0.15
    seg = 12

    def inset(y):
        if y <= Y_ROOF - RR:
            return 0.0
        d = min(RR, y - (Y_ROOF - RR))
        return RR - math.sqrt(max(0.0, RR * RR - d * d))

    def ring(y):
        e = inset(y)
        w = W - e
        zf_ = fz(y) - e
        zb = Z_BACK + e
        rf, rb = min(rf_at(y), w * 0.5), RB
        right = [(0.0, zb)]
        for i in range(seg + 1):
            a = -math.pi / 2 + (math.pi / 2) * i / seg
            right.append((w - rb + rb * math.cos(a), zb + rb + rb * math.sin(a)))
        zmax = zf_ - rf
        for idx, zz in enumerate((WIN_SMALL[0], WIN_SMALL[1], WIN_BIG[0], WIN_BIG[1])):
            right.append((w, min(zz, zmax - 0.02 * (4 - idx))))
        for i in range(seg + 1):
            a = (math.pi / 2) * i / seg
            right.append((w - rf + rf * math.cos(a), zmax + rf * math.sin(a)))
        flat = w - rf
        for xx in (0.9, 0.8, 0.7, 0.6, 0.5, 0.4, 0.3, 0.2, 0.1):
            x = xx * flat
            t = x / flat
            right.append((x, zf_ + BOW * bow_k(y) * (1 - t * t)))
        right.append((0.0, zf_ + BOW * bow_k(y)))
        left = [(-x, z) for (x, z) in reversed(right[1:-1])]
        return [(x, y, z) for (x, z) in right + left]

    ys = [Y_BOTTOM, 0.95, 1.05, 1.2, 1.35, 1.5, 1.65, 1.8, 1.9, 1.97, WS_Y0, WIN_Y0, 2.3, 2.5, 2.7, WIN_Y1, WS_Y1]
    for i in range(1, seg + 1):
        a = (math.pi / 2) * i / seg
        ys.append(Y_ROOF - RR + RR * math.sin(a))
    rings = [ring(y) for y in ys]
    n = len(rings[0])
    pts = [p for r in rings for p in r]
    faces, mats = [], []
    for i in range(len(rings) - 1):
        for k in range(n):
            j = (k + 1) % n
            q = [rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]]
            cx = sum(p[0] for p in q) / 4
            cy = sum(p[1] for p in q) / 4
            cz = sum(p[2] for p in q) / 4
            if abs(cx) > W - 0.02 and WIN_Y0 < cy < WIN_Y1 and (WIN_SMALL[0] < cz < WIN_SMALL[1] or WIN_BIG[0] < cz < WIN_BIG[1]):
                continue
            if cz > fz(cy) - 0.03 and abs(cx) < WS_X and WS_Y0 < cy < WS_Y1:
                continue
            faces.append((i * n + k, i * n + j, (i + 1) * n + j, (i + 1) * n + k))
            mats.append("cab")
    last = (len(rings) - 1) * n
    faces.append(tuple(range(last, last + n)))
    mats.append("cab")
    faces.append(tuple(range(n)))
    mats.append("chassis")
    mb = MeshBuilder("CabShell", smooth_angle=55.0)
    mb._add(pts, faces, mats)
    mc.create_oriented(mb, collection, materials, root, (0.0, 1.95, 4.1), outward=True)

    # 窓のゴム枠・雨どい・ドア・フロントガラスの枠
    t = MeshBuilder("CabTrim", bevel=0.005, bevel_segments=2)
    for sx in (-1, 1):
        x = sx * (W + 0.006)
        for (z0, z1) in (WIN_SMALL, WIN_BIG):
            t.box((x, WIN_Y0 - 0.012, (z0 + z1) / 2), (0.016, 0.026, z1 - z0 + 0.05), "rubber")
            t.box((x, WIN_Y1 + 0.012, (z0 + z1) / 2), (0.016, 0.026, z1 - z0 + 0.05), "rubber")
            t.box((x, (WIN_Y0 + WIN_Y1) / 2, z0 - 0.012), (0.016, WIN_Y1 - WIN_Y0, 0.026), "rubber")
            t.box((x, (WIN_Y0 + WIN_Y1) / 2, z1 + 0.012), (0.016, WIN_Y1 - WIN_Y0, 0.026), "rubber")
        t.box((sx * (W - 0.02), Y_ROOF - 0.07, (Z_BACK + 4.62) / 2), (0.035, 0.028, 4.62 - Z_BACK), "chrome")
        for z in (3.80, 4.72):
            t.box((sx * (W + 0.002), 1.5, z), (0.01, 1.3, 0.012), "chassis")
        t.box((sx * (W + 0.002), 0.86, 4.26), (0.01, 0.012, 0.92), "chassis")
        rr_box(t, (sx * (W + 0.012), 1.98, 3.98), (0.03, 0.045, 0.2), 0.012, "chrome", 2, axis="x")
        rr_box(t, (sx * (W + 0.004), 1.98, 3.98), (0.01, 0.075, 0.27), 0.02, "chassis", 2, axis="x")
    for (y0, y1) in ((WS_Y0 - 0.025, WS_Y0 + 0.005), (WS_Y1 - 0.005, WS_Y1 + 0.025)):
        yc = (y0 + y1) / 2
        t.box((0, yc, fz(yc) + 0.01), (2 * WS_X + 0.06, y1 - y0, 0.022), "rubber")
    for sx in (-1, 1):
        ym = (WS_Y0 + WS_Y1) / 2
        zt, zb = fz(WS_Y1), fz(WS_Y0)
        ang = math.atan2(zb - zt, WS_Y1 - WS_Y0)
        t.obox((sx * (WS_X + 0.014), ym, (zt + zb) / 2 + 0.01),
               ((1, 0, 0), (0, math.cos(ang), -math.sin(ang)), (0, math.sin(ang), math.cos(ang))),
               (0.016, (WS_Y1 - WS_Y0) / 2 / math.cos(ang) + 0.025, 0.011), "rubber")
    t.create(collection, materials, root)


mc.build_shell = build_shell


# =============================================================================
# 顔の部品（弧に沿わせる）
# =============================================================================
def face_band(mb, x0, x1, y0, y1, depth, mat, off=0.0, nx=24, round_top=0.0):
    """顔の弧に沿った帯（横長の板）。off = 表面からの浮き、depth = 厚み。縦にも面の曲がりに沿わせる。"""
    ny = max(1, int(math.ceil((y1 - y0) / 0.05)))
    ys = [y0 + (y1 - y0) * k / ny for k in range(ny + 1)]
    st = []
    for i in range(nx + 1):
        x = x0 + (x1 - x0) * i / nx
        back = [(front_z(x, y) + off, y) for y in ys]
        front = []
        for k, y in enumerate(reversed(ys)):
            yy = y
            if k == 0:
                yy = y - round_top
            elif k == ny:
                yy = y + round_top
            front.append((front_z(x, y) + off + depth, yy))
        st.append((x, back + front))
    mb.loft_x(st, mat, mat)


def corner_band(mb, a0, a1, y0, y1, off, depth, mat, n=10, side=1):
    """前の角の丸みに沿った帯。side = +1 右 / -1 左。"""
    def P(i, j):
        a = math.radians(a0 + (a1 - a0) * i / (n - 1))
        y = (y0, y0, y1, y1)[j]
        o = (off, off + depth, off + depth, off)[j]
        p = corner_pt(a, y, o)
        return (side * p[0], p[1], p[2])
    grid(mb, P, n, 4, mat, closed_v=True)


def headlight_unit(b, side):
    """角に回り込む異形ヘッドライト：黒いケース、2つのレンズ、昼間の光の帯（L字）。"""
    s = side
    y0, y1 = 0.98, 1.24
    # ケース（正面の部分と角の部分）
    face_band(b, s * 0.5 if s > 0 else -0.9, s * 0.9 if s > 0 else -0.5, y0, y1, 0.035, "chassis", off=-0.005)
    corner_band(b, 40, 90, y0, y1, -0.005, 0.035, "chassis", 10, s)
    # 内側：アルミの反射板（ケースの前面いっぱい）
    face_band(b, s * 0.52 if s > 0 else -0.88, s * 0.88 if s > 0 else -0.52, y0 + 0.025, y1 - 0.045, 0.004, "alu", off=0.03)
    corner_band(b, 42, 88, y0 + 0.025, y1 - 0.045, 0.03, 0.004, "alu", 10, s)
    # 丸い投光レンズ2つ（メッキの筒と、白いレンズ）
    for x in (0.6, 0.78):
        xx = s * x
        z = front_z(xx, 1.09) + 0.034
        b.lathe("z", (xx, 1.09, z), [(0.0, 0.0), (0.0, 0.078), (0.012, 0.078), (0.02, 0.064), (0.022, 0.0)], ["chrome"] * 4, 32)
        b.lathe("z", (xx, 1.09, z + 0.02), [(0.0, 0.056), (0.012, 0.052), (0.022, 0.036), (0.028, 0.0)], ["head"] * 3, 28)
    # 角の補助ライト
    p = corner_pt(math.radians(62), 1.09, 0.036)
    b.lathe("x" if False else "z", (s * p[0], 1.09, p[2]), [(0.0, 0.0), (0.0, 0.05), (0.012, 0.045), (0.016, 0.0)], ["head"] * 3, 20)
    # 昼間の光の帯：上辺と角に沿って
    face_band(b, s * 0.5 if s > 0 else -0.9, s * 0.9 if s > 0 else -0.5, 1.2, 1.222, 0.012, "head", off=0.03)
    corner_band(b, 40, 90, 1.2, 1.222, 0.03, 0.012, "head", 10, s)
    # 角のウインカー（オレンジ）
    corner_band(b, 15, 40, 1.0, 1.22, 0.0, 0.03, "amber", 6, s)


def build_face(b):
    """顔：大きな横桟のグリル、エンブレムの帯、ライト、樹脂バンパー、ステップ。"""
    # グリルの奥（黒）とまわりの段差
    face_band(b, -0.92, 0.92, 1.3, 1.9, 0.01, "chassis", off=0.012)
    for k in range(6):                                         # 太い横桟（塗装色）
        y = 1.36 + k * 0.1
        face_band(b, -0.9, 0.9, y - 0.022, y + 0.022, 0.03, "cab", off=0.022, round_top=0.01)
    for x in (-0.92, 0.92):                                    # 左右の縁
        z0 = front_z(x, 1.6)
        rr_box(b, (x, 1.6, z0 + 0.02), (0.05, 0.62, 0.04), 0.015, "cab", 2, axis="z")
    # エンブレムの帯（ガラスの下）
    face_band(b, -0.6, 0.6, 1.93, 1.99, 0.02, "chassis", off=0.012)
    # ヘッドライト
    for s in (-1, 1):
        headlight_unit(b, s)
    # 樹脂のバンパー（濃いグレー）とフォグ・下のリップ
    face_band(b, -1.0, 1.0, 0.62, 0.96, 0.12, "chassis", off=0.0, nx=30, round_top=0.04)
    for s in (-1, 1):
        corner_band(b, 10, 90, 0.62, 0.96, 0.0, 0.12, "chassis", 12, s)
        x = s * 0.78
        z = front_z(x, 0.79) + 0.12
        rr_box(b, (x, 0.79, z), (0.24, 0.1, 0.02), 0.04, "chrome", 4)
        b.lathe("z", (x, 0.79, z + 0.01), [(0.0, 0.04), (0.008, 0.038), (0.014, 0.0)], ["head"] * 2, 20)
    face_band(b, -0.6, 0.6, 0.64, 0.7, 0.01, "chassis", off=0.125)    # 下の吸気口
    # 角のパネル：ドア前の縦の見切りと、ステップの切り欠き（黒）
    for s in (-1, 1):
        corner_band(b, 0, 12, 0.62, 1.0, 0.002, 0.008, "chassis", 4, s)
        rr_box(b, (s * (W + 0.005), 0.75, 4.55), (0.02, 0.22, 0.34), 0.04, "chassis", 3, axis="x")
        rr_box(b, (s * (W + 0.008), 0.75, 4.55), (0.012, 0.03, 0.3), 0.01, "alu", 2, axis="x")


# =============================================================================
# 車体
# =============================================================================
_build_body_v3 = v3.build_body


def build_body(collection, materials, root):
    b = MeshBuilder("Body", bevel=0.01)
    # フレーム・足回り
    for sx in (-1, 1):
        rr_box(b, (sx * 0.45, 0.72, -0.4), (0.16, 0.26, 9.0), 0.02, "chassis", 3)
    for z in (3.6, -2.4, -3.7):
        b.cyl("x", (0, 0.5, z), 0.11, 1.9, "chassis", 16)
    rr_box(b, (0, 0.55, -3.05), (0.5, 0.4, 0.5), 0.08, "chassis", 4)
    b.cyl("z", (0, 0.6, 0.5), 0.06, 5.2, "chassis", 12)
    for z in (-2.4, -3.7):
        for sx in (-1, 1):
            for k in range(4):
                b.box((sx * 0.45, 0.58 - k * 0.03, z), (0.09, 0.025, 1.1 - k * 0.2), "chassis")
    # ワイパーとカウル
    for x in (-0.48, 0.48):
        b.box((x, 2.1, 5.06), (0.78, 0.018, 0.022), "chassis")
        b.box((x + 0.36, 2.07, 5.05), (0.05, 0.04, 0.04), "chassis")
    b.box((0, 2.03, 5.04), (2.1, 0.04, 0.05), "chassis")
    # 純正ミラー
    b.both((1.36, 2.55, 4.95), (0.08, 0.42, 0.18), "chassis")
    b.both((1.29, 2.7, 4.92), (0.14, 0.03, 0.03), "chassis")
    f = MeshBuilder("BodyFace", bevel=0.0, smooth_angle=50.0)
    build_face(f)
    f.create(collection, materials, root)
    for x in (-0.3, 0.0, 0.3):
        rr_box(b, (x, 3.08, 4.6), (0.13, 0.06, 0.09), 0.02, "amber", 3)
    b.box((0, 1.9, 3.2), (2.2, 2.0, 0.08), "chassis")
    b.cyl("y", (-1.0, 2.3, 3.14), 0.09, 1.8, "chassis", 16)
    for sx in (-1, 1):
        rr_box(b, (sx * 1.14, 0.62, 4.3), (0.26, 0.05, 0.56), 0.02, "alu", 3)
    # フェンダー
    b.prism(arc_profile(3.6, 0.5, 0.58, 0.63, 15, 165, 40), 0.82, 1.25, "chassis")
    b.prism(arc_profile(3.6, 0.5, 0.58, 0.63, 15, 165, 40), -1.25, -0.82, "chassis")
    for sx in (-1, 1):
        rr_box(b, (sx * 1.03, 1.1, -3.05), (0.62, 0.04, 2.7), 0.02, "chassis", 3)
        b.box((sx * 1.03, 0.62, -4.42), (0.6, 0.62, 0.02), "chassis")
        b.box((sx * 1.03, 0.75, -1.72), (0.6, 0.7, 0.02), "chassis")
    # タンク類
    tank_lathe(b, (-0.98, 0.72, 1.4), 0.3, 1.3, "alu")
    for z in (0.95, 1.85):
        b.cyl("z", (-0.98, 0.72, z), 0.31, 0.05, "chassis", 32)
    rr_box(b, (0.98, 0.76, 1.6), (0.5, 0.5, 0.9), 0.04, "chassis", 3)
    b.cyl("z", (0.95, 0.62, 0.5), 0.13, 0.9, "chassis", 16)
    for sx in (-1, 1):
        for y in (0.6, 0.85):
            rr_box(b, (sx * 1.2, y, -0.4), (0.04, 0.1, 2.4), 0.015, "alu", 2)
    # 荷台（v3 と同じ）
    b.box((0, 1.14, -0.95), (2.3, 0.18, 8.0), "chassis")
    ol = []
    hx, y0, y1, r1 = 1.25, 1.22, 3.62, 0.07
    for i in range(7):
        a = (math.pi / 2) * i / 6
        ol.append((hx - r1 + r1 * math.cos(a), y1 - r1 + r1 * math.sin(a)))
    for k in range(1, 10):
        x = (hx - r1) * (1 - 2 * k / 10)
        ol.append((x, y1 + 0.025 * (1 - (x / (hx - r1)) ** 2)))
    for i in range(7):
        a = math.pi / 2 + (math.pi / 2) * i / 6
        ol.append((-hx + r1 + r1 * math.cos(a), y1 - r1 + r1 * math.sin(a)))
    ol += [(-hx, y0 + 0.02), (-hx + 0.02, y0), (hx - 0.02, y0), (hx, y0 + 0.02)]
    loft_z(b, list(reversed(ol)), -5.0, 3.1, "cargo")
    for z in frange(-4.8, 2.9, 0.385):
        b.both((1.256, 2.42, z), (0.014, 2.24, 0.05), "cargo")
    b.box((0, 2.42, -5.008), (0.025, 2.3, 0.02), "chassis")
    for x in (-0.9, -0.3, 0.3, 0.9):
        b.cyl("y", (x, 2.42, -5.035), 0.022, 2.3, "alu", 12)
        for y in (1.3, 3.55):
            rr_box(b, (x, y, -5.03), (0.08, 0.06, 0.04), 0.015, "alu", 2)
        rr_box(b, (x, 1.9, -5.055), (0.13, 0.05, 0.03), 0.015, "alu", 2)
        b.cyl("z", (x + 0.05, 1.9, -5.08), 0.014, 0.05, "alu", 8)
    for y in (1.55, 2.42, 3.3):
        b.both((1.2, y, -5.02), (0.12, 0.14, 0.035), "alu")
        b.cyl("y", (1.24, y, -5.04), 0.016, 0.16, "alu", 8)
        b.cyl("y", (-1.24, y, -5.04), 0.016, 0.16, "alu", 8)
    rr_box(b, (0, 0.62, -4.96), (2.3, 0.14, 0.12), 0.03, "chassis", 3, axis="x")
    b.both((0.82, 0.92, -5.02), (0.62, 0.2, 0.06), "chassis")
    for x, m in ((0.62, "head"), (0.82, "amber"), (1.02, "tail")):
        for sx in (-1, 1):
            rr_box(b, (sx * x, 0.92, -5.055), (0.16, 0.14, 0.02), 0.03, m, 3)
    b.create(collection, materials, root)


# =============================================================================
# 飾りの部品
# =============================================================================
def star(mb, center, normal_axis, r_out, r_in, depth, mat, rot=0.0, points=5):
    """星形のふくらんだ板。normal_axis = 'z' / '-z' / 'x' / '-x'。"""
    cx, cy, cz = center
    sg = -1.0 if normal_axis.startswith("-") else 1.0
    ax = normal_axis[-1]

    def place(u, v, w):
        if ax == "z":
            return (cx + u, cy + v, cz + sg * w)
        return (cx + sg * w, cy + v, cz + u)

    ring = []
    for k in range(points * 2):
        a = rot + math.pi / 2 + math.pi * k / points
        r = r_out if k % 2 == 0 else r_in
        ring.append((r * math.cos(a), r * math.sin(a)))
    pts = [place(u, v, 0.0) for (u, v) in ring] + [place(0, 0, depth)] + [place(0, 0, 0.0)]
    n = len(ring)
    faces = [(n, i, (i + 1) % n) for i in range(n)] + [(n + 1, (i + 1) % n, i) for i in range(n)]
    mb._add(pts, faces, mat)


def rocket(mb, base, axis, length, r, lamp="red"):
    """ロケット形マーカー：メッキの胴とレンズの頭。axis = 'z' / '-z' / 'y'。"""
    sg = -1 if axis.startswith("-") else 1
    prof = [(0.0, 0.0), (0.0, r * 0.6), (0.1 * length, r), (0.62 * length, r), (0.7 * length, r * 1.08), (0.72 * length, r * 0.95)]
    mb.lathe(axis[-1], base, [(sg * t, rr) for (t, rr) in prof], ["chrome"] * 5, 20)
    head = [(0.72 * length, r * 0.95), (0.82 * length, r * 0.85), (0.92 * length, r * 0.55), (0.98 * length, r * 0.2), (length, 0.0)]
    mb.lathe(axis[-1], base, [(sg * t, rr) for (t, rr) in head], [lamp] * 4, 20)


def horn(mb, base, direction, length, r0, mat="chrome"):
    """ツノ：根元が太く先がとがった、ゆるく反ったメッキの角。direction = (dx, dy, dz)。"""
    import mathutils
    d = mathutils.Vector(direction).normalized()
    up = mathutils.Vector((0, 1, 0))
    side = d.cross(up)
    if side.length < 1e-3:
        side = mathutils.Vector((1, 0, 0))
    side.normalize()
    upv = side.cross(d).normalized()
    nseg, nr = 14, 12
    b = mathutils.Vector(base)

    def P(i, j):
        t = i / (nseg - 1)
        c = b + d * (length * t) + upv * (0.12 * length * t * t)
        r = r0 * (1 - t) ** 1.2 + 0.002
        a = 2 * math.pi * j / nr
        p = c + side * (r * math.cos(a)) + upv * (r * math.sin(a))
        return (p.x, p.y, p.z)

    grid(mb, P, nseg, nr, mat, closed_v=True)


# ---- エアロ：二段の舟形バンパー、ツノ、一番星 ----
_build_aero_v3 = v3.build_aero


def build_aero(collection, materials, root):
    a = MeshBuilder("Part_Aero", bevel=0.01)
    z0 = 5.08
    # 上の段（v3 の舟形）
    prof = [(0.0, 0.42), (0.5, 0.42), (0.66, 0.45), (0.77, 0.5), (0.84, 0.56), (0.87, 0.62), (0.875, 0.68), (0.87, 0.74), (0.84, 0.8),
            (0.77, 0.85), (0.66, 0.88), (0.5, 0.9), (0.0, 0.9)]
    mats = ["chrome", "chrome", "chrome", "cab", "cab", "cab", "chrome", "chrome", "cab", "cab", "cab", "cab", "chassis"]
    xs = [-1.27, -1.25, -1.22, -1.17, -1.1, -1.02, -0.94, -0.7, -0.35, 0.0, 0.35, 0.7, 0.94, 1.02, 1.1, 1.17, 1.22, 1.25, 1.27]
    st = []
    for x in xs:
        k = angled_k(x, 0.94, 1.27, 0.42)
        st.append((x, [(z0 + dz * k, y) for (dz, y) in prof]))
    a.loft_x(st, lambda i, kk: mats[kk], "chrome")
    # 下の段：さらに前へ張り出したメッキの段（ステンレスの縦スリット）
    prof2 = [(0.0, 0.14), (0.7, 0.14), (0.92, 0.17), (1.02, 0.24), (1.05, 0.32), (1.02, 0.39), (0.92, 0.42), (0.0, 0.42)]
    mats2 = ["chrome", "chrome", "chrome", "cab", "chrome", "chrome", "chrome", "chassis"]
    st = []
    for x in xs:
        k = angled_k(x, 0.85, 1.27, 0.35)
        st.append((x, [(z0 + dz * k, y) for (dz, y) in prof2]))
    a.loft_x(st, lambda i, kk: mats2[kk], "chrome")
    zf2 = z0 + 1.05
    for x in frange(-0.84, 0.84, 0.12):
        a.box((x, 0.28, zf2 + 0.004), (0.06, 0.1, 0.01), "chassis")
    for x in frange(-0.9, 0.9, 0.2):
        a.bulb((x, 0.4, z0 + 0.95), 0.06, "amber", "z", 12)
    zf = z0 + 0.875
    a.box((0, 0.66, zf + 0.002), (1.88, 0.03, 0.012), "chrome")
    for x in (-0.85, -0.6, 0.6, 0.85):
        a.bulb((x, 0.66, zf - 0.01), 0.16, "head", "z", 24)
    for x in (-0.36, 0.36):
        a.bulb((x, 0.66, zf - 0.01), 0.12, "amber", "z", 20)
    rr_box(a, (0, 0.53, zf + 0.005), (0.44, 0.2, 0.012), 0.02, "chrome", 3)      # ナンバー
    a.box((0, 0.53, zf + 0.012), (0.38, 0.16, 0.01), "white")
    for x in frange(-0.9, 0.9, 0.15):
        a.bulb((x, 0.84, z0 + 0.79), 0.065, "amber", "z", 12)
    for s in (-1, 1):
        for y in (0.56, 0.7, 0.84):
            x = s * 1.12
            k = angled_k(x, 0.94, 1.27, 0.42)
            a.bulb((x, y, z0 + 0.86 * k + 0.02), 0.08, "amber", "z", 14)
        # ツノ：バンパーの両端から斜め前上へ
        horn(a, (s * 1.2, 0.86, z0 + 0.45), (s * 0.35, 0.55, 0.75), 0.9, 0.05)
        rr_box(a, (s * 1.2, 0.86, z0 + 0.45), (0.14, 0.08, 0.14), 0.03, "chrome", 3, axis="y")
    # バイザー
    vprof = [(4.72, 3.04), (5.3, 2.86), (5.55, 2.75), (5.64, 2.73), (5.69, 2.75), (5.71, 2.79), (5.66, 2.84), (5.5, 2.92), (4.72, 3.2)]
    vm = ["chassis", "chrome", "chrome", "chrome", "chrome", "chrome", "chrome", "chrome", "chrome"]
    st = []
    for x in [-1.27, -1.24, -1.2, -1.15, -1.1, -0.6, 0.0, 0.6, 1.1, 1.15, 1.2, 1.24, 1.27]:
        k = angled_k(x, 1.1, 1.27, 0.55)
        st.append((x, [(4.72 + (z - 4.72) * k, y) for (z, y) in vprof]))
    a.loft_x(st, lambda i, kk: vm[kk], "chrome")
    for x in frange(-1.0, 1.0, 0.2):
        a.bulb((x, 2.74, 5.6), 0.07, "amber", "-y", 12)
    for s in (-1, 1):                                          # バイザーの端のツノ
        horn(a, (s * 1.25, 2.8, 5.45), (s * 0.5, 0.35, 0.8), 0.55, 0.035)
    # 一番星：バイザーの中央に立つ星
    a.cyl("y", (0, 3.2, 5.45), 0.015, 0.3, "chrome", 10)
    star(a, (0, 3.5, 5.45), "z", 0.2, 0.085, 0.05, "chrome")
    star(a, (0, 3.5, 5.475), "z", 0.15, 0.064, 0.04, "red")
    star(a, (0, 3.5, 5.425), "-z", 0.2, 0.085, 0.05, "chrome")
    # シートキャリア・ホーン・ミラー・リアバンパー（v3 と同じ）
    rr_box(a, (0, 3.1, 4.0), (2.3, 0.05, 1.3), 0.03, "alu", 3, axis="y")
    for x in (-1.15, 1.15):
        a.cyl("z", (x, 3.36, 4.0), 0.025, 1.3, "chrome", 16)
        for z in (3.4, 4.0, 4.6):
            a.cyl("y", (x, 3.23, z), 0.02, 0.26, "chrome", 16)
    a.cyl("x", (0, 3.36, 3.38), 0.025, 2.3, "chrome", 16)
    for x in (-0.32, 0.32):
        hp = [(-0.3, 0.0), (-0.3, 0.035), (-0.1, 0.03), (0.05, 0.035), (0.14, 0.045), (0.2, 0.06), (0.25, 0.08), (0.28, 0.1), (0.3, 0.118),
              (0.302, 0.11), (0.29, 0.0)]
        a.lathe("z", (x, 3.24, 4.15), hp, ["chrome"] * 10, 28)
        rr_box(a, (x, 3.15, 4.0), (0.05, 0.1, 0.05), 0.01, "chrome", 2)
    for s in (-1, 1):
        a.cyl("y", (s * 1.5, 2.45, 5.0), 0.022, 1.3, "chrome", 16)
        a.cyl("x", (s * 1.37, 3.08, 5.0), 0.022, 0.3, "chrome", 16)
        a.cyl("x", (s * 1.37, 1.82, 5.0), 0.022, 0.3, "chrome", 16)
        rr_box(a, (s * 1.56, 2.55, 5.0), (0.1, 0.62, 0.3), 0.04, "chrome", 4, axis="x")
        a.box((s * 1.56, 2.55, 4.846), (0.08, 0.56, 0.01), "glass")
        a.bulb((s * 1.56, 2.9, 5.15), 0.07, "amber", "z", 12)
        rocket(a, (s * 1.56, 3.26, 5.0), "y", 0.22, 0.03, "amber")          # ミラーの上のロケット
    rprof = [(-5.0, 0.3), (-5.0, 0.82), (-5.3, 0.82), (-5.38, 0.8), (-5.42, 0.74), (-5.43, 0.56), (-5.42, 0.38), (-5.38, 0.32),
             (-5.32, 0.3)]
    st = []
    for x in [-1.27, -1.24, -1.2, -1.14, -1.05, -0.5, 0.0, 0.5, 1.05, 1.14, 1.2, 1.24, 1.27]:
        k = angled_k(x, 1.05, 1.27, 0.5)
        st.append((x, [(-5.0 + (z + 5.0) * k, y) for (z, y) in rprof]))
    a.loft_x(st, "chrome", "chrome")
    for row, y in enumerate((0.47, 0.64)):
        for i, x in enumerate(frange(-0.99, 0.99, 0.18)):
            m = "tail" if (i + row) % 3 else "amber"
            rr_box(a, (x, y, -5.432), (0.15, 0.12, 0.012), 0.025, "chassis", 3)
            rr_box(a, (x, y, -5.44), (0.13, 0.1, 0.01), 0.02, m, 3)
    a.box((0, 0.3, -5.2), (2.52, 0.04, 0.45), "chrome")
    for s in (-1, 1):                                          # 後ろのツノ
        horn(a, (s * 1.22, 0.78, -5.35), (s * 0.3, 0.5, -0.8), 0.6, 0.04)
    a.create(collection, materials, root)


# ---- メッキ：顔のメッキ、大型の鳥居 ----
_build_chrome_v3 = v3.build_chrome


def build_chrome(collection, materials, root):
    c = MeshBuilder("Part_Chrome", bevel=0.008)
    # 顔：グリルの横桟をメッキで包み、枠をメッキにする
    for k in range(6):
        y = 1.36 + k * 0.1
        face_band(c, -0.905, 0.905, y - 0.026, y + 0.026, 0.008, "chrome", off=0.054, round_top=0.006)
    face_band(c, -0.96, 0.96, 1.9, 1.94, 0.05, "chrome", off=0.0)
    face_band(c, -0.96, 0.96, 1.26, 1.3, 0.05, "chrome", off=0.0)
    for x in (-0.94, 0.94):
        rr_box(c, (x, 1.6, front_z(x, 1.6) + 0.045), (0.06, 0.66, 0.02), 0.02, "chrome", 2)
    c.obox((0, 1.6, front_z(0, 1.6) + 0.08), ((0.7071, 0.7071, 0), (-0.7071, 0.7071, 0), (0, 0, 1)), (0.11, 0.11, 0.02), "chrome")
    c.obox((0, 1.6, front_z(0, 1.6) + 0.095), ((0.7071, 0.7071, 0), (-0.7071, 0.7071, 0), (0, 0, 1)), (0.08, 0.08, 0.01), "cab")
    face_band(c, -0.6, 0.6, 1.935, 1.985, 0.006, "chrome", off=0.026)
    for s in (-1, 1):                                          # ライトの上のメッキまゆ毛
        face_band(c, s * 0.48 if s > 0 else -0.92, s * 0.92 if s > 0 else -0.48, 1.245, 1.27, 0.02, "chrome", off=0.0)
        corner_band(c, 40, 90, 1.245, 1.27, 0.0, 0.02, "chrome", 10, s)
        corner_band(c, 0, 90, 0.95, 0.97, 0.115, 0.012, "chrome", 14, s)   # バンパー上縁
    face_band(c, -1.0, 1.0, 0.95, 0.97, 0.012, "chrome", off=0.115)
    for sx in (-1, 1):                                         # ドア下のメッキとウロコ
        rr_box(c, (sx * 1.23, 1.3, 4.25), (0.014, 0.8, 0.9), 0.06, "chrome", 4, axis="x")
        uroko(c, sx, sx * 1.238, 0.94, 1.66, 3.84, 4.66, 0.1)
    c.both((1.228, 1.9, 3.36), (0.014, 2.2, 0.18), "chrome")
    # マフラー
    for s in (-1, 1):
        c.cyl("y", (s * 1.08, 2.4, 3.16), 0.075, 2.9, "chrome", 20)
        c.lathe("y", (s * 1.08, 3.86, 3.16), [(0.0, 0.075), (0.04, 0.09), (0.16, 0.095), (0.17, 0.08), (0.17, 0.0)], ["chrome"] * 4, 20)
        for y in (1.5, 2.4, 3.3):
            c.cyl("y", (s * 1.08, y, 3.16), 0.085, 0.04, "chrome", 20)
    # タンクカバー
    tank_lathe(c, (-0.98, 0.72, 1.4), 0.312, 1.24, "chrome")
    for z in (1.0, 1.4, 1.8):
        c.cyl("z", (-0.98, 0.72, z), 0.318, 0.03, "chrome", 40)
    rr_box(c, (0.98, 0.76, 1.6), (0.52, 0.52, 0.86), 0.05, "chrome", 4)
    # 荷台
    for sx in (-1, 1):
        rr_box(c, (sx * 1.262, 1.62, -0.95), (0.012, 0.64, 8.12), 0.02, "chrome", 2, axis="x")
        uroko(c, sx, sx * 1.27, 1.32, 1.92, -5.0, 3.08, 0.12)
    rr_box(c, (0, 3.645, -0.95), (2.56, 0.05, 8.16), 0.02, "chrome", 3, axis="y")
    c.both((1.262, 1.27, -0.95), (0.03, 0.12, 8.14), "chrome")
    for z in (3.08, -4.98):
        for sx in (-1, 1):
            c.lathe("y", (sx * 1.235, 2.42, z), [(-1.21, 0.0), (-1.21, 0.05), (1.21, 0.05), (1.21, 0.0)], ["chrome"] * 3, 16)
    rr_box(c, (0, 3.58, -5.03), (2.5, 0.1, 0.03), 0.02, "chrome", 2)
    rr_box(c, (0, 1.26, -5.03), (2.5, 0.1, 0.03), 0.02, "chrome", 2)
    rr_box(c, (0, 0.62, -5.03), (2.34, 0.18, 0.04), 0.03, "chrome", 2)
    for (xa, xb) in ((-1.15, -0.95), (-0.85, -0.35), (0.35, 0.85), (0.95, 1.15)):
        rr_box(c, ((xa + xb) / 2, 1.62, -5.022), (xb - xa, 0.5, 0.008), 0.02, "chrome", 2)
    c.prism(arc_profile(3.6, 0.5, 0.63, 0.66, 15, 165, 40), 0.84, 1.26, "chrome")
    c.prism(arc_profile(3.6, 0.5, 0.63, 0.66, 15, 165, 40), -1.26, -0.84, "chrome")
    for sx in (-1, 1):
        rr_box(c, (sx * 1.03, 1.125, -3.05), (0.64, 0.02, 2.72), 0.03, "chrome", 3, axis="y")
    for x in (-0.95, -0.55):
        c.cyl("y", (x, 2.4, 3.14), 0.02, 2.4, "chrome", 12)
    for y in frange(1.4, 3.4, 0.4):
        c.cyl("x", (-0.75, y, 3.14), 0.016, 0.4, "chrome", 12)

    # 大型の鳥居：太い2本柱、反った笠木、ウロコの額、両脇の羽、電球びっしり
    zt = 3.19
    top = 4.55
    for x in (-1.22, 1.22):
        rr_box(c, (x, (3.04 + top) / 2, zt), (0.12, top - 3.04, 0.12), 0.03, "chrome", 3, axis="y")
        rr_box(c, (x, 3.05, zt), (0.2, 0.06, 0.2), 0.03, "chrome", 3, axis="y")
    st = []
    for x in [v * 0.05 for v in range(-34, 35)]:
        lift = 0.22 * (abs(x) / 1.7) ** 2.6
        y = top + lift
        st.append((x, [(zt - 0.1, y - 0.07), (zt + 0.1, y - 0.07), (zt + 0.13, y), (zt + 0.1, y + 0.07), (zt - 0.1, y + 0.07),
                       (zt - 0.13, y)]))
    c.loft_x(st, "chrome", "chrome")
    rr_box(c, (0, top - 0.2, zt), (2.56, 0.09, 0.1), 0.03, "chrome", 3, axis="x")         # 貫
    rr_box(c, (0, top - 0.62, zt), (2.56, 0.07, 0.08), 0.02, "chrome", 3, axis="x")
    rr_box(c, (0, top - 0.41, zt - 0.01), (2.3, 0.34, 0.03), 0.03, "chrome", 3)           # 額の板
    for sx in (1,):
        pass
    for k in range(-9, 10):                                    # 額のウロコ（後ろから見える面）
        for r in range(3):
            pass
    # 額に後ろ向きのウロコを並べる（uroko は x 向きなので、ここは小さな半円を z 向きに）
    for r in range(5):
        yb = top - 0.57 + r * 0.06
        off = 0.06 if r % 2 else 0.0
        for k in range(19):
            xc = -1.08 + off + k * 0.12
            if xc > 1.1:
                continue
            seg = 8
            pts = [(xc + 0.06 * math.cos(math.pi * i / seg), yb + 0.066 * math.sin(math.pi * i / seg), zt - 0.027) for i in range(seg + 1)]
            pts.append((xc, yb + 0.026, zt - 0.034))
            ci = len(pts) - 1
            c._add(pts, [(ci, i + 1, i) for i in range(seg)] + [(ci, 0, seg)], "chrome")
    # 両脇の羽（三角の板）
    for s in (-1, 1):
        x0 = s * 1.28
        pts = [(x0, top - 0.6, zt - 0.02), (x0 + s * 0.32, top - 0.15, zt - 0.02), (x0, top + 0.02, zt - 0.02),
               (x0, top - 0.6, zt + 0.02), (x0 + s * 0.32, top - 0.15, zt + 0.02), (x0, top + 0.02, zt + 0.02)]
        c._add(pts, [(0, 1, 2), (3, 5, 4), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)], "chrome")
    for x in frange(-1.6, 1.6, 0.16):
        lift = 0.22 * (abs(x) / 1.7) ** 2.6
        c.bulb((x, top + 0.09 + lift, zt), 0.07, "amber", "y", 12)
        c.bulb((x, top - 0.2, zt - 0.06), 0.06, "blue", "-z", 12) if abs(x) < 1.25 else None
        c.bulb((x, top - 0.62, zt - 0.05), 0.055, "red", "-z", 12) if abs(x) < 1.25 else None
    for x in (-1.22, 1.22):
        for y in frange(3.15, top - 0.1, 0.13):
            c.bulb((x, y, zt - 0.065), 0.06, "red", "-z", 12)
            c.bulb((x, y, zt + 0.065), 0.06, "amber", "z", 12)
    # 泥よけのメッキ板
    for s in (-1, 1):
        rr_box(c, (s * 1.03, 0.9, -4.45), (0.6, 0.18, 0.02), 0.03, "chrome", 3)
        for x in (0.82, 1.03, 1.24):
            c.bulb((s * x, 0.9, -4.47), 0.05, "red", "-z", 12)
    c.create(collection, materials, root)


# ---- 電飾：星形・ロケット形のマーカーを追加 ----
_build_lights_v3 = v3.build_lights


def build_lights(collection, materials, root):
    # v3 の電飾（行灯・箱絵・マーカー）をそのまま作り、名前を変えずに部品を足す
    l = MeshBuilder("Part_Lights")
    _orig_create = l.create

    def extra():
        # 荷台の後ろの角：星形マーカー（上下）
        for sx in (-1, 1):
            for y in (1.55, 3.3):
                star(l, (sx * 1.0, y, -5.07), "-z", 0.11, 0.045, 0.03, "chrome")
                star(l, (sx * 1.0, y, -5.085), "-z", 0.085, 0.035, 0.025, "red")
        # 荷台の屋根の4隅：ロケット形マーカー
        for sx in (-1, 1):
            rocket(l, (sx * 1.15, 3.68, 3.05), "z", 0.34, 0.05, "amber")
            rocket(l, (sx * 1.15, 3.68, -4.95), "-z", 0.34, 0.05, "red")
        # 荷台の側面：中段の星
        for sx in (-1, 1):
            for z in (-3.6, -0.95, 1.7):
                star(l, (sx * 1.285, 1.62, z), "x" if sx > 0 else "-x", 0.09, 0.037, 0.025, "amber")

    def create(collection_, materials_, root_, fix_normals=True):
        extra()
        return _orig_create(collection_, materials_, root_, fix_normals)

    l.create = create
    # v3 の関数は MeshBuilder("Part_Lights") を内部で作るので、ここで同じ手順を呼ぶため一時的に差し替える
    orig_cls = v3.MeshBuilder
    v3.MeshBuilder = lambda name, *a, **k: l if name == "Part_Lights" else orig_cls(name, *a, **k)
    try:
        _build_lights_v3(collection, materials, root)
    finally:
        v3.MeshBuilder = orig_cls


md.build_body = build_body
md.build_aero = build_aero
md.build_chrome = build_chrome
md.build_lights = build_lights


EXTERIOR = ("Body", "BodyFace", "CabShell", "CabTrim", "Part_Aero", "Part_Chrome", "Part_Lights", "Part_Side", "Proto_WheelFront",
            "Proto_WheelRear")


def box_uv(obj):
    """UV の無い面に、向きに合わせた箱型の UV（1 = 1m）を付ける。Unity で塗装の凹凸・汚れ・ヘアラインを貼るため。"""
    me = obj.data
    uv = me.uv_layers.get("UVMap")
    if uv is None:
        return
    for poly in me.polygons:
        loops = list(poly.loop_indices)
        if any(uv.data[li].uv.length > 1e-6 for li in loops):
            continue
        n = poly.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for li in loops:
            co = me.vertices[me.loops[li].vertex_index].co
            if ax == 0:
                uv.data[li].uv = (co.y, co.z)
            elif ax == 1:
                uv.data[li].uv = (co.x, co.z)
            else:
                uv.data[li].uv = (co.x, co.y)


def main():
    collection, root = v3.main()
    for obj in collection.objects:
        if obj.type == "MESH" and (obj.name in EXTERIOR or obj.name.startswith("Wheel_")):
            box_uv(obj)
    return collection, root


if __name__ == "__main__":
    collection, root = main()
    out = md.OUTPUT
    for obj in bpy.context.scene.objects:
        obj.select_set(False)
    for obj in collection.objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"EMPTY", "MESH"}, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="OFF",
                             use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
    print("書き出し完了: " + out)
