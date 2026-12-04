"""
『デコトラ・レジェンド』デコトラ生成スクリプト v3（Blender 4.2 以降 / 5.x 用）

v2（make_dekotora.py / make_cabin.py）の運転席の中はそのまま使い、外側を作り直す。
  - キャブの外板：角と屋根の縁を大きく丸め、面の分割を細かくした
  - 顔まわり：ヘッドライトのケース、メッキの縁、角を回り込むウインカー
  - 荷台：角の丸いアルミの箱、屋根のふくらみ、ウロコのステンレス腰板、観音扉
  - タイヤ：ブロック模様、側面のふくらみ、穴あきのメッキホイール
  - 装飾：なめらかな舟形バンパー、アーチ付きの行灯、電球の形を細かく

オブジェクト名・マテリアル名・寸法・原点は v2 と同じ（Unity 側をそのまま使える）。
使い方: blender -b -P make_dekotora_v3.py -- 出力先.fbx
"""

import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy
import bmesh
from mathutils import Vector

import make_dekotora as md
import make_cabin as mc
from make_dekotora import MeshBuilder, frange, angled_k, arc_profile, tank_lathe

W, Z_BACK = mc.W, mc.Z_BACK
Y_BOTTOM, Y_ROOF = mc.Y_BOTTOM, mc.Y_ROOF
WIN_Y0, WIN_Y1 = mc.WIN_Y0, mc.WIN_Y1
WIN_SMALL, WIN_BIG = mc.WIN_SMALL, mc.WIN_BIG
WS_Y0, WS_Y1, WS_X = mc.WS_Y0, mc.WS_Y1, mc.WS_X
fz = mc.fz

# 電球の分割を細かく（丸く見えるように）
_bulb_orig = MeshBuilder.bulb


def _bulb(self, center, diameter, mat_name, normal=None, segments=10):
    return _bulb_orig(self, center, diameter, mat_name, normal, max(16, segments + 6))


MeshBuilder.bulb = _bulb


# =============================================================================
# 形を作る道具
# =============================================================================
def grid(mb, P, nu, nv, mat, closed_u=False, closed_v=False):
    """P(i, j) → 点（Unity の向き）。nu × nv の格子を四角形でつなぐ。mat は名前か関数 (i, j) → 名前。"""
    pts = [P(i, j) for i in range(nu) for j in range(nv)]
    faces, mats = [], []
    iu = nu if closed_u else nu - 1
    jv = nv if closed_v else nv - 1
    for i in range(iu):
        for j in range(jv):
            a = i * nv + j
            b = ((i + 1) % nu) * nv + j
            c = ((i + 1) % nu) * nv + (j + 1) % nv
            d = i * nv + (j + 1) % nv
            faces.append((a, b, c, d))
            mats.append(mat(i, j) if callable(mat) else mat)
    mb._add(pts, faces, mats)


def round_rect(cx, cy, hw, hh, r, seg=6):
    """角の丸い四角の輪郭（x, y）。反時計回り。"""
    out = []
    for k, (sx, sy) in enumerate(((1, -1), (1, 1), (-1, 1), (-1, -1))):
        ccx, ccy = cx + sx * (hw - r), cy + sy * (hh - r)
        a0 = -math.pi / 2 + k * math.pi / 2
        for i in range(seg + 1):
            a = a0 + (math.pi / 2) * i / seg
            out.append((ccx + r * math.cos(a), ccy + r * math.sin(a)))
    return out


def loft_z(mb, outline, z0, z1, mat, cap_mat=None, cap=True):
    """輪郭 (x, y) を z0 → z1 へ押し出した柱。"""
    n = len(outline)
    pts = [(x, y, z0) for (x, y) in outline] + [(x, y, z1) for (x, y) in outline]
    faces, mats = [], []
    for i in range(n):
        j = (i + 1) % n
        faces.append((i, j, n + j, n + i))
        mats.append(mat)
    if cap:
        faces.append(tuple(range(n)))
        faces.append(tuple(range(n, 2 * n)))
        mats += [cap_mat or mat, cap_mat or mat]
    mb._add(pts, faces, mats)


def rr_box(mb, center, size, r, mat, seg=4, axis="z", cap_mat=None):
    """角の丸い箱（axis 方向から見た四隅が丸い）。"""
    cx, cy, cz = center
    if axis == "z":
        ol = round_rect(cx, cy, size[0] / 2, size[1] / 2, r, seg)
        loft_z(mb, ol, cz - size[2] / 2, cz + size[2] / 2, mat, cap_mat)
    elif axis == "x":
        ol = round_rect(cz, cy, size[2] / 2, size[1] / 2, r, seg)
        n = len(ol)
        x0, x1 = cx - size[0] / 2, cx + size[0] / 2
        pts = [(x0, y, z) for (z, y) in ol] + [(x1, y, z) for (z, y) in ol]
        faces = [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)] + [tuple(range(n)), tuple(range(n, 2 * n))]
        mb._add(pts, faces, [mat] * n + [cap_mat or mat] * 2)
    else:
        ol = round_rect(cx, cz, size[0] / 2, size[2] / 2, r, seg)
        n = len(ol)
        y0, y1 = cy - size[1] / 2, cy + size[1] / 2
        pts = [(x, y0, z) for (x, z) in ol] + [(x, y1, z) for (x, z) in ol]
        faces = [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)] + [tuple(range(n)), tuple(range(n, 2 * n))]
        mb._add(pts, faces, [mat] * n + [cap_mat or mat] * 2)


def ellipse_disc(mb, center, normal, ru, rv, mat, seg=16, up=(0, 1, 0)):
    """楕円の板（片面）。normal の向きに見える。"""
    n = Vector(normal).normalized()
    u = Vector(up).cross(n)
    if u.length < 1e-4:
        u = Vector((1, 0, 0)).cross(n)
    u.normalize()
    v = n.cross(u)
    c = Vector(center)
    pts = [tuple(c)] + [tuple(c + u * ru * math.cos(2 * math.pi * k / seg) + v * rv * math.sin(2 * math.pi * k / seg)) for k in range(seg)]
    faces = [(0, 1 + k, 1 + (k + 1) % seg) for k in range(seg)]
    mb._add(pts, faces, mat)


# =============================================================================
# タイヤ（ブロック模様・ふくらんだ側面・穴あきメッキホイール）
# =============================================================================
def tire(mb, c, o, hw, R=0.5, r_in=0.29, seg=96):
    """c = 中心、o = 外側の向き(+1/-1)、hw = 幅の半分。"""
    # 断面（横位置 t[-1..1], 半径）
    prof = [(-0.84, r_in), (-0.96, 0.34), (-1.03, 0.40), (-1.0, 0.455), (-0.9, 0.488), (-0.76, 0.5)]
    tread = [i / 10.0 * 1.52 - 0.76 for i in range(11)]
    prof += [(t, R) for t in tread[1:-1]]
    prof += [(0.76, 0.5), (0.9, 0.488), (1.0, 0.455), (1.03, 0.40), (0.96, 0.34), (0.84, r_in)]
    pitch = 2 * math.pi / 34

    def P(i, j):
        a = 2 * math.pi * i / seg
        t, r = prof[j]
        if abs(r - R) < 1e-6:
            ph = (a / pitch + (0.5 if t > 0 else 0.0)) % 1.0
            groove = (ph < 0.22 and abs(t) > 0.1) or abs(t) < 0.07 or abs(abs(t) - 0.45) < 0.04
            if groove:
                r -= 0.018
        x = c[0] + o * t * hw
        return (x, c[1] + r * math.cos(a), c[2] + r * math.sin(a))

    grid(mb, P, seg, len(prof), "tire", closed_u=True)


def add_wheel(mb, center, outward, rear):
    o = outward
    cx, cy, cz = center
    hw = 0.15
    offsets = [0.0] if not rear else [-0.16, 0.16]
    for off in offsets:
        tire(mb, (cx + o * off, cy, cz), o, hw)
    c = (cx, cy, cz)
    face = hw + (0.16 if rear else 0.0)
    if not rear:
        # 前輪：メッキのリム → 穴あきのディスク → 大きなメッキのハブキャップ
        f = face * 0.84
        rim = [(f, 0.30), (f + 0.014, 0.296), (f + 0.008, 0.276), (f - 0.02, 0.268), (f - 0.035, 0.24), (f - 0.04, 0.2), (f - 0.04, 0.17)]
        mb.lathe("x", c, [(o * t, r) for (t, r) in rim], ["chrome"] * 6, 48)
        for i in range(8):                                    # ハンドホール
            a = 2 * math.pi * (i + 0.5) / 8
            pc = (cx + o * (f - 0.038), cy + 0.205 * math.cos(a), cz + 0.205 * math.sin(a))
            radial = (0, math.cos(a), math.sin(a))
            ellipse_disc(mb, pc, (o, 0, 0), 0.026, 0.042, "chassis", 14, up=radial)
        f0 = f - 0.04
        cap = [(f0, 0.17), (f0 + 0.018, 0.168), (f0 + 0.035, 0.152), (f0 + 0.055, 0.12), (f0 + 0.075, 0.085), (f0 + 0.09, 0.045),
               (f0 + 0.097, 0.015), (f0 + 0.098, 0.0)]
        mb.lathe("x", c, [(o * t, r) for (t, r) in cap], ["chrome"] * 7, 48)
        nut_r, nut_x, n_nut = 0.128, f0 + 0.045, 10
    else:
        # 後輪：深いお皿のメッキカバーと、突き出たハブ
        f = face * 0.92
        rim = [(f, 0.30), (f + 0.012, 0.296), (f, 0.274), (f - 0.05, 0.258), (f - 0.1, 0.23), (f - 0.125, 0.19), (f - 0.13, 0.15)]
        mb.lathe("x", c, [(o * t, r) for (t, r) in rim], ["chrome"] * 6, 48)
        for i in range(8):
            a = 2 * math.pi * (i + 0.5) / 8
            pc = (cx + o * (f - 0.114), cy + 0.212 * math.cos(a), cz + 0.212 * math.sin(a))
            radial = (0, math.cos(a), math.sin(a))
            ellipse_disc(mb, pc, (o, 0.0, 0), 0.022, 0.034, "chassis", 14, up=radial)
        f0 = f - 0.13
        hub = [(f0, 0.15), (f0 + 0.012, 0.15), (f0 + 0.03, 0.132), (f0 + 0.032, 0.112), (f0 + 0.062, 0.102), (f0 + 0.1, 0.082),
               (f0 + 0.12, 0.055), (f0 + 0.132, 0.02), (f0 + 0.133, 0.0)]
        mb.lathe("x", c, [(o * t, r) for (t, r) in hub], ["chrome"] * 8, 48)
        nut_r, nut_x, n_nut = 0.125, f0 + 0.03, 10
    for i in range(n_nut):                                    # 砲弾形のナットキャップ
        a = 2 * math.pi * i / n_nut + math.pi / n_nut
        p = (cx + o * nut_x, cy + nut_r * math.cos(a), cz + nut_r * math.sin(a))
        mb.lathe("x", p, [(0.0, 0.0), (0.0, 0.021), (o * 0.018, 0.021), (o * 0.036, 0.017), (o * 0.05, 0.01), (o * 0.058, 0.0)],
                 ["chrome"] * 5, 12)
    inner = -(hw + (0.16 if rear else 0.0))
    mb.lathe("x", c, [(o * inner * 0.85, 0.29), (o * inner * 0.85, 0.0)], ["chassis"], 32)


md.add_wheel = add_wheel


# =============================================================================
# キャブの外板（角と屋根の縁を大きく丸める）
# =============================================================================
def build_shell(collection, materials, root):
    RF, RB, RR = 0.16, 0.08, 0.15
    seg = 10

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
        rf, rb = min(RF, w * 0.5), RB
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
        for xx in (WS_X, 0.8, 0.55, 0.28):
            right.append((min(xx, w - rf - 0.002), zf_ + 0.012 * (1 - (xx / W) ** 2) * (1 if y < WS_Y0 else 0)))
        right.append((0.0, zf_ + 0.012 * (1 if y < WS_Y0 else 0)))
        left = [(-x, z) for (x, z) in reversed(right[1:-1])]
        return [(x, y, z) for (x, z) in right + left]

    ys = [Y_BOTTOM, 1.0, 1.2, 1.4, 1.6, 1.8, 1.95, WS_Y0, WIN_Y0, 2.3, 2.5, 2.7, WIN_Y1, WS_Y1]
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

    # 窓のゴム枠・雨どい・ドアの見切り・フロントガラスの枠
    t = MeshBuilder("CabTrim", bevel=0.005, bevel_segments=2)
    for sx in (-1, 1):
        x = sx * (W + 0.006)
        for (z0, z1) in (WIN_SMALL, WIN_BIG):
            t.box((x, WIN_Y0 - 0.012, (z0 + z1) / 2), (0.016, 0.026, z1 - z0 + 0.05), "rubber")
            t.box((x, WIN_Y1 + 0.012, (z0 + z1) / 2), (0.016, 0.026, z1 - z0 + 0.05), "rubber")
            t.box((x, (WIN_Y0 + WIN_Y1) / 2, z0 - 0.012), (0.016, WIN_Y1 - WIN_Y0, 0.026), "rubber")
            t.box((x, (WIN_Y0 + WIN_Y1) / 2, z1 + 0.012), (0.016, WIN_Y1 - WIN_Y0, 0.026), "rubber")
        t.box((sx * (W - 0.02), Y_ROOF - 0.07, (Z_BACK + 4.62) / 2), (0.035, 0.028, 4.62 - Z_BACK), "chrome")   # 雨どい
        # ドアの見切り線とヒンジ
        for z in (3.80, 4.84):
            t.box((sx * (W + 0.002), 1.55, z), (0.01, 1.4, 0.012), "chassis")
        t.box((sx * (W + 0.002), WIN_Y0 - 0.04, 4.32), (0.01, 0.012, 1.04), "chassis")
        t.box((sx * (W + 0.012), 1.98, 3.98), (0.03, 0.045, 0.2), "chrome")              # ドアハンドル
        t.box((sx * (W + 0.004), 1.98, 3.98), (0.01, 0.07, 0.26), "chassis")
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
# 車体（フレーム・顔・荷台）
# =============================================================================
def headlight(b, cx, cy, cz):
    """角の丸いケースに、丸目2灯とウインカー。"""
    rr_box(b, (cx, cy, cz - 0.02), (0.56, 0.22, 0.1), 0.05, "chassis", 5)
    rr_box(b, (cx, cy, cz + 0.035), (0.52, 0.19, 0.012), 0.04, "chrome", 5)
    for dx in (-0.12, 0.12):
        b.lathe("z", (cx + dx, cy, cz + 0.04), [(0.0, 0.0), (0.0, 0.085), (0.01, 0.085), (0.02, 0.072), (0.018, 0.0)],
                ["chrome", "chrome", "chrome", "chrome"], 28)
        b.lathe("z", (cx + dx, cy, cz + 0.045), [(0.0, 0.068), (0.012, 0.063), (0.022, 0.045), (0.028, 0.0)], ["head"] * 3, 28)


def build_body(collection, materials, root):
    b = MeshBuilder("Body", bevel=0.012)

    # ---- フレーム・足回り ----
    for sx in (-1, 1):
        rr_box(b, (sx * 0.45, 0.72, -0.4), (0.16, 0.26, 9.0), 0.02, "chassis", 3)
    for z in (3.6, -2.4, -3.7):
        b.cyl("x", (0, 0.5, z), 0.11, 1.9, "chassis", 16)
    rr_box(b, (0, 0.55, -3.05), (0.5, 0.4, 0.5), 0.08, "chassis", 4)
    b.cyl("z", (0, 0.6, 0.5), 0.06, 5.2, "chassis", 12)
    for z in (-2.4, -3.7):                                          # 板ばね
        for sx in (-1, 1):
            for k in range(4):
                b.box((sx * 0.45, 0.58 - k * 0.03, z), (0.09, 0.025, 1.1 - k * 0.2), "chassis")

    # ---- ワイパー ----
    for x in (-0.48, 0.48):
        b.box((x, 2.1, 5.06), (0.78, 0.018, 0.022), "chassis")
        b.box((x + 0.36, 2.07, 5.05), (0.05, 0.04, 0.04), "chassis")
    b.box((0, 2.03, 5.04), (2.1, 0.04, 0.05), "chassis")              # ガラス下のカウル
    # 純正ミラー
    b.both((1.36, 2.55, 4.95), (0.08, 0.42, 0.18), "chassis")
    b.both((1.29, 2.7, 4.92), (0.14, 0.03, 0.03), "chassis")
    # ---- 顔：グリルの奥、ヘッドライト、角を回るウインカー ----
    rr_box(b, (0, 1.5, 5.03), (2.0, 0.66, 0.04), 0.06, "chassis", 4)
    for y in frange(1.25, 1.75, 0.083):
        b.box((0, y, 5.055), (1.84, 0.03, 0.02), "alu")
    rr_box(b, (0, 1.92, 5.04), (0.6, 0.12, 0.03), 0.05, "alu", 4)     # エンブレム台
    rr_box(b, (0, 0.76, 5.08), (2.44, 0.36, 0.26), 0.08, "chassis", 5, axis="x")   # 純正バンパー
    for sx in (-1, 1):
        headlight(b, sx * 0.78, 1.0, 5.08)
        # 角を回り込むウインカー
        b.lathe("y", (sx * 1.1, 1.0, 5.0), [(-0.08, 0.0), (-0.08, 0.075), (0.08, 0.075), (0.08, 0.0)], ["amber"] * 3, 20)
        b.bulb((sx * 0.56, 0.76, 5.215), 0.1, "head", "z", 20)        # フォグ
    for x in (-0.3, 0.0, 0.3):
        rr_box(b, (x, 3.08, 4.6), (0.13, 0.06, 0.09), 0.02, "amber", 3)
    # キャブ背面とエアクリーナー
    b.box((0, 1.9, 3.2), (2.2, 2.0, 0.08), "chassis")
    b.cyl("y", (-1.0, 2.3, 3.14), 0.09, 1.8, "chassis", 16)
    # ステップ
    for sx in (-1, 1):
        rr_box(b, (sx * 1.16, 0.62, 4.3), (0.3, 0.06, 0.6), 0.02, "alu", 3)
        rr_box(b, (sx * 1.16, 0.95, 4.3), (0.3, 0.05, 0.6), 0.02, "alu", 3)

    # ---- フェンダー ----
    b.prism(arc_profile(3.6, 0.5, 0.58, 0.63, 15, 165, 40), 0.82, 1.25, "chassis")
    b.prism(arc_profile(3.6, 0.5, 0.58, 0.63, 15, 165, 40), -1.25, -0.82, "chassis")
    for sx in (-1, 1):
        rr_box(b, (sx * 1.03, 1.1, -3.05), (0.62, 0.04, 2.7), 0.02, "chassis", 3)
        b.box((sx * 1.03, 0.62, -4.42), (0.6, 0.62, 0.02), "chassis")
        b.box((sx * 1.03, 0.75, -1.72), (0.6, 0.7, 0.02), "chassis")

    # ---- 燃料タンク・バッテリー・エアタンク ----
    tank_lathe(b, (-0.98, 0.72, 1.4), 0.3, 1.3, "alu")
    for z in (0.95, 1.85):
        b.cyl("z", (-0.98, 0.72, z), 0.31, 0.05, "chassis", 32)
    rr_box(b, (0.98, 0.76, 1.6), (0.5, 0.5, 0.9), 0.04, "chassis", 3)
    b.cyl("z", (0.95, 0.62, 0.5), 0.13, 0.9, "chassis", 16)
    for sx in (-1, 1):
        for y in (0.6, 0.85):
            rr_box(b, (sx * 1.2, y, -0.4), (0.04, 0.1, 2.4), 0.015, "alu", 2)

    # ---- 荷台：角の丸いアルミの箱（屋根は少しふくらむ）----
    b.box((0, 1.14, -0.95), (2.3, 0.18, 8.0), "chassis")
    ol = []
    hx, y0, y1, r1 = 1.25, 1.22, 3.62, 0.07
    for i in range(7):                       # 右上の角
        a = (math.pi / 2) * i / 6
        ol.append((hx - r1 + r1 * math.cos(a), y1 - r1 + r1 * math.sin(a)))
    for k in range(1, 10):                   # 屋根のふくらみ
        x = (hx - r1) * (1 - 2 * k / 10)
        ol.append((x, y1 + 0.025 * (1 - (x / (hx - r1)) ** 2)))
    for i in range(7):                       # 左上の角
        a = math.pi / 2 + (math.pi / 2) * i / 6
        ol.append((-hx + r1 + r1 * math.cos(a), y1 - r1 + r1 * math.sin(a)))
    ol += [(-hx, y0 + 0.02), (-hx + 0.02, y0), (hx - 0.02, y0), (hx, y0 + 0.02)]
    loft_z(b, list(reversed(ol)), -5.0, 3.1, "cargo")
    for z in frange(-4.8, 2.9, 0.385):       # 側面のリブ
        b.both((1.256, 2.42, z), (0.014, 2.24, 0.05), "cargo")
    # 観音扉：合わせ目、ロックロッド、取っ手、ヒンジ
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
    # リアバンパーとテール（純正）
    rr_box(b, (0, 0.62, -4.96), (2.3, 0.14, 0.12), 0.03, "chassis", 3, axis="x")
    b.both((0.82, 0.92, -5.02), (0.62, 0.2, 0.06), "chassis")
    for x, m in ((0.62, "head"), (0.82, "amber"), (1.02, "tail")):
        for sx in (-1, 1):
            rr_box(b, (sx * x, 0.92, -5.055), (0.16, 0.14, 0.02), 0.03, m, 3)
    b.create(collection, materials, root)


# =============================================================================
# エアロ（舟形バンパー・バイザー・ミラー・リアバンパー）
# =============================================================================
def build_aero(collection, materials, root):
    a = MeshBuilder("Part_Aero", bevel=0.01)
    # 舟形バンパー：断面をなめらかにし、端を斜めに落とす
    z0 = 5.08
    prof = [(0.0, 0.2), (0.5, 0.2), (0.66, 0.23), (0.77, 0.3), (0.84, 0.38), (0.87, 0.46), (0.875, 0.55), (0.87, 0.64), (0.84, 0.72),
            (0.77, 0.79), (0.66, 0.84), (0.5, 0.86), (0.0, 0.86)]
    mats = ["chrome", "chrome", "chrome", "cab", "cab", "cab", "chrome", "chrome", "cab", "cab", "cab", "cab", "chassis"]
    xs = [-1.27, -1.25, -1.22, -1.17, -1.1, -1.02, -0.94, -0.7, -0.35, 0.0, 0.35, 0.7, 0.94, 1.02, 1.1, 1.17, 1.22, 1.25, 1.27]
    st = []
    for x in xs:
        k = angled_k(x, 0.94, 1.27, 0.42)
        st.append((x, [(z0 + dz * k, y) for (dz, y) in prof]))
    a.loft_x(st, lambda i, kk: mats[kk], "chrome")
    zf = z0 + 0.875
    a.box((0, 0.5, zf + 0.002), (1.88, 0.03, 0.012), "chrome")
    for x in (-0.85, -0.6, 0.6, 0.85):
        a.bulb((x, 0.5, zf - 0.01), 0.17, "head", "z", 24)
    for x in (-0.36, 0.36):
        a.bulb((x, 0.5, zf - 0.01), 0.12, "amber", "z", 20)
    rr_box(a, (0, 0.32, zf + 0.005), (0.44, 0.22, 0.012), 0.02, "chrome", 3)     # ナンバー枠
    a.box((0, 0.32, zf + 0.012), (0.38, 0.18, 0.01), "white")
    for x in frange(-0.9, 0.9, 0.15):
        a.bulb((x, 0.8, z0 + 0.79), 0.065, "amber", "z", 12)
    for s in (-1, 1):
        for y in (0.4, 0.55, 0.7):
            x = s * 1.12
            k = angled_k(x, 0.94, 1.27, 0.42)
            a.bulb((x, y, z0 + 0.86 * k + 0.02), 0.09, "amber", "z", 14)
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
    # シートキャリア
    rr_box(a, (0, 3.1, 4.0), (2.3, 0.05, 1.3), 0.03, "alu", 3, axis="y")
    for x in (-1.15, 1.15):
        a.cyl("z", (x, 3.36, 4.0), 0.025, 1.3, "chrome", 16)
        for z in (3.4, 4.0, 4.6):
            a.cyl("y", (x, 3.23, z), 0.02, 0.26, "chrome", 16)
    a.cyl("x", (0, 3.36, 3.38), 0.025, 2.3, "chrome", 16)
    # ヤンキーホーン
    for x in (-0.32, 0.32):
        horn = [(-0.3, 0.0), (-0.3, 0.035), (-0.1, 0.03), (0.05, 0.035), (0.14, 0.045), (0.2, 0.06), (0.25, 0.08), (0.28, 0.1), (0.3, 0.118),
                (0.302, 0.11), (0.29, 0.0)]
        a.lathe("z", (x, 3.24, 4.15), horn, ["chrome"] * 10, 28)
        rr_box(a, (x, 3.15, 4.0), (0.05, 0.1, 0.05), 0.01, "chrome", 2)
    # ミラーステー（大型）
    for s in (-1, 1):
        a.cyl("y", (s * 1.5, 2.45, 5.0), 0.022, 1.3, "chrome", 16)
        a.cyl("x", (s * 1.37, 3.08, 5.0), 0.022, 0.3, "chrome", 16)
        a.cyl("x", (s * 1.37, 1.82, 5.0), 0.022, 0.3, "chrome", 16)
        rr_box(a, (s * 1.56, 2.55, 5.0), (0.1, 0.62, 0.3), 0.04, "chrome", 4, axis="x")
        a.box((s * 1.56, 2.55, 4.846), (0.08, 0.56, 0.01), "glass")
        a.bulb((s * 1.56, 2.9, 5.15), 0.07, "amber", "z", 12)
    # リアの箱型バンパー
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
    a.create(collection, materials, root)


# =============================================================================
# メッキ（グリル・ウロコ腰板・鳥居・タンクカバーなど）
# =============================================================================
def uroko(c, sx, x, y0, y1, z0, z1, size=0.12):
    """ウロコ（鱗）模様のステンレス：半円の浅いふくらみを互い違いに並べる。sx = 外側の向き。"""
    rows = int((y1 - y0) / (size * 0.5))
    cols = int((z1 - z0) / size)
    for r in range(rows):
        yb = y0 + r * size * 0.5
        off = (size * 0.5) if r % 2 else 0.0
        for k in range(cols):
            zc = z0 + off + k * size + size * 0.5
            if zc + size * 0.5 > z1 + 1e-4:
                continue
            seg = 8
            pts = []
            for i in range(seg + 1):
                a = math.pi * i / seg
                pts.append((x, yb + 0.5 * size * math.sin(a) * 1.1, zc + 0.5 * size * math.cos(a)))
            pts.append((x + sx * 0.006, yb + size * 0.22, zc))
            ci = len(pts) - 1
            faces = [(ci, i, i + 1) for i in range(seg)] + [(ci, seg, 0)]
            c._add(pts, faces, "chrome")


def build_chrome(collection, materials, root):
    c = MeshBuilder("Part_Chrome", bevel=0.008)
    # フロントグリル：メッキの枠と縦格子、中央のエンブレム
    rr_box(c, (0, 1.5, 5.045), (2.06, 0.7, 0.02), 0.06, "chassis", 4)
    ol_o = round_rect(0, 1.5, 1.06, 0.37, 0.08, 5)
    ol_i = round_rect(0, 1.5, 1.01, 0.32, 0.05, 5)
    n = len(ol_o)
    pts = [(x, y, 5.04) for (x, y) in ol_o] + [(x, y, 5.09) for (x, y) in ol_o] + [(x, y, 5.09) for (x, y) in ol_i] + \
          [(x, y, 5.04) for (x, y) in ol_i]
    faces = []
    for i in range(n):
        j = (i + 1) % n
        faces += [(i, j, n + j, n + i), (n + i, n + j, 2 * n + j, 2 * n + i), (2 * n + i, 2 * n + j, 3 * n + j, 3 * n + i)]
    c._add(pts, faces, "chrome")
    for x in frange(-0.95, 0.95, 0.1):
        c.cyl("y", (x, 1.5, 5.07), 0.014, 0.64, "chrome", 12)
    for y in (1.36, 1.64):
        c.box((0, y, 5.085), (1.96, 0.02, 0.02), "chrome")
    c.obox((0, 1.5, 5.11), ((0.7071, 0.7071, 0), (-0.7071, 0.7071, 0), (0, 0, 1)), (0.11, 0.11, 0.02), "chrome")
    c.obox((0, 1.5, 5.125), ((0.7071, 0.7071, 0), (-0.7071, 0.7071, 0), (0, 0, 1)), (0.08, 0.08, 0.01), "cab")
    rr_box(c, (0, 0.76, 5.225), (2.46, 0.38, 0.03), 0.06, "chrome", 4)
    c.box((0, 2.0, 5.045), (2.3, 0.06, 0.03), "chrome")
    for sx in (-1, 1):
        rr_box(c, (sx * 1.23, 1.35, 4.3), (0.014, 0.9, 1.0), 0.06, "chrome", 4, axis="x")   # ドア下のメッキパネル
        uroko(c, sx, sx * 1.238, 0.95, 1.75, 3.86, 4.74, 0.1)
    c.both((1.228, 1.9, 3.36), (0.014, 2.2, 0.18), "chrome")    # キャブ後ろの柱
    # マフラー（キャブ後ろの縦出し）
    for s in (-1, 1):
        c.cyl("y", (s * 1.08, 2.4, 3.16), 0.075, 2.9, "chrome", 20)
        c.lathe("y", (s * 1.08, 3.86, 3.16), [(0.0, 0.075), (0.04, 0.09), (0.16, 0.095), (0.17, 0.08), (0.17, 0.0)], ["chrome"] * 4, 20)
        for y in (1.5, 2.4, 3.3):
            c.cyl("y", (s * 1.08, y, 3.16), 0.085, 0.04, "chrome", 20)
    # タンク・バッテリーのカバー
    tank_lathe(c, (-0.98, 0.72, 1.4), 0.312, 1.24, "chrome")
    for z in (1.0, 1.4, 1.8):
        c.cyl("z", (-0.98, 0.72, z), 0.318, 0.03, "chrome", 40)
    rr_box(c, (0.98, 0.76, 1.6), (0.52, 0.52, 0.86), 0.05, "chrome", 4)
    # 荷台：ウロコの腰板、上下レール、コーナー、扉枠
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
    # 扉のステンレス化粧板（ロックロッドの間）
    for (xa, xb) in ((-1.15, -0.95), (-0.85, -0.35), (0.35, 0.85), (0.95, 1.15)):
        rr_box(c, ((xa + xb) / 2, 1.62, -5.022), (xb - xa, 0.5, 0.008), 0.02, "chrome", 2)
    # フェンダーのメッキ
    c.prism(arc_profile(3.6, 0.5, 0.63, 0.66, 15, 165, 40), 0.84, 1.26, "chrome")
    c.prism(arc_profile(3.6, 0.5, 0.63, 0.66, 15, 165, 40), -1.26, -0.84, "chrome")
    for sx in (-1, 1):
        rr_box(c, (sx * 1.03, 1.125, -3.05), (0.64, 0.02, 2.72), 0.03, "chrome", 3, axis="y")
    # はしご
    for x in (-0.95, -0.55):
        c.cyl("y", (x, 2.4, 3.14), 0.02, 2.4, "chrome", 12)
    for y in frange(1.4, 3.4, 0.4):
        c.cyl("x", (-0.75, y, 3.14), 0.016, 0.4, "chrome", 12)
    # 鳥居（キャブの後ろ）
    zt = 3.19
    for x in (-1.2, 1.2):
        rr_box(c, (x, 3.6, zt), (0.08, 1.16, 0.08), 0.02, "chrome", 3, axis="y")
        rr_box(c, (x, 3.04, zt), (0.14, 0.05, 0.14), 0.02, "chrome", 3, axis="y")
    st = []
    for x in [v * 0.05 for v in range(-30, 31)]:
        lift = 0.13 * (abs(x) / 1.5) ** 3
        y = 4.18 + lift
        st.append((x, [(zt - 0.07, y - 0.05), (zt + 0.07, y - 0.05), (zt + 0.095, y + 0.0), (zt + 0.08, y + 0.05),
                       (zt - 0.08, y + 0.05), (zt - 0.095, y + 0.0)]))
    c.loft_x(st, "chrome", "chrome")
    rr_box(c, (0, 3.95, zt), (2.5, 0.07, 0.06), 0.02, "chrome", 2, axis="x")
    rr_box(c, (0, 4.06, zt), (0.46, 0.18, 0.05), 0.03, "chrome", 3)
    c.box((0, 4.06, zt + 0.028), (0.38, 0.13, 0.01), "cab")
    for x in frange(-1.4, 1.4, 0.2):
        lift = 0.13 * (abs(x) / 1.5) ** 3
        c.bulb((x, 4.29 + lift, zt + 0.02), 0.07, "amber", "y", 12)
        c.bulb((x, 3.95, zt + 0.04), 0.06, "blue", "z", 12)
    for x in (-1.2, 1.2):
        for y in frange(3.15, 3.85, 0.14):
            c.bulb((x, y, zt + 0.045), 0.06, "red", "z", 12)
    # 泥よけのメッキ板
    for s in (-1, 1):
        rr_box(c, (s * 1.03, 0.9, -4.45), (0.6, 0.18, 0.02), 0.03, "chrome", 3)
        for x in (0.82, 1.03, 1.24):
            c.bulb((s * x, 0.9, -4.47), 0.05, "red", "-z", 12)
    c.create(collection, materials, root)


# =============================================================================
# 電飾（行灯・箱絵・マーカー）
# =============================================================================
def build_lights(collection, materials, root):
    l = MeshBuilder("Part_Lights")
    # 行灯：角の丸い黒い箱、メッキの縁、上にアーチ
    rr_box(l, (0, 3.5, 4.98), (1.9, 0.5, 0.14), 0.05, "chassis", 4)
    ol_o = round_rect(0, 3.5, 0.985, 0.27, 0.07, 5)
    ol_i = round_rect(0, 3.5, 0.94, 0.225, 0.04, 5)
    n = len(ol_o)
    pts = [(x, y, 4.92) for (x, y) in ol_o] + [(x, y, 5.07) for (x, y) in ol_o] + [(x, y, 5.07) for (x, y) in ol_i] + \
          [(x, y, 5.03) for (x, y) in ol_i]
    faces = []
    for i in range(n):
        j = (i + 1) % n
        faces += [(i, j, n + j, n + i), (n + i, n + j, 2 * n + j, 2 * n + i), (2 * n + i, 2 * n + j, 3 * n + j, 3 * n + i)]
    l._add(pts, faces, "chrome")
    l.panel((0.9, 3.28, 5.052), (-0.9, 3.28, 5.052), (-0.9, 3.72, 5.052), (0.9, 3.72, 5.052), "andon")
    arch = []
    for i in range(33):
        x = -0.95 + 1.9 * i / 32
        arch.append((x, [(4.95, 3.77 + 0.1 * math.cos(x / 0.95 * math.pi / 2)), (5.0, 3.77 + 0.1 * math.cos(x / 0.95 * math.pi / 2)),
                         (5.0, 3.80 + 0.1 * math.cos(x / 0.95 * math.pi / 2)), (4.95, 3.80 + 0.1 * math.cos(x / 0.95 * math.pi / 2))]))
    l.loft_x(arch, "chrome", "chrome")
    for i in range(9):
        x = -0.8 + 1.6 * i / 8
        l.bulb((x, 3.84 + 0.1 * math.cos(x / 0.95 * math.pi / 2), 4.975), 0.06, "amber", "y", 12)
    # 荷台の箱絵
    y0, y1 = 1.97, 3.5
    l.panel((-1.272, y0, 2.9), (-1.272, y0, -4.8), (-1.272, y1, -4.8), (-1.272, y1, 2.9), "mural")
    l.panel((1.272, y0, -4.8), (1.272, y0, 2.9), (1.272, y1, 2.9), (1.272, y1, -4.8), "mural")
    l.panel((-1.12, 1.36, -5.05), (1.12, 1.36, -5.05), (1.12, 3.5, -5.05), (-1.12, 3.5, -5.05), "mural_rear")
    # 箱絵のメッキの額縁
    for sx in (-1, 1):
        x = sx * 1.276
        l.box((x, y0 - 0.025, -0.95), (0.012, 0.03, 7.76), "chrome")
        l.box((x, y1 + 0.025, -0.95), (0.012, 0.03, 7.76), "chrome")
        for z in (2.92, -4.82):
            l.box((x, (y0 + y1) / 2, z), (0.012, y1 - y0 + 0.08, 0.03), "chrome")
    for y in (1.335, 3.525):
        l.box((0, y, -5.054), (2.3, 0.03, 0.012), "chrome")
    for x in (-1.14, 1.14):
        l.box((x, 2.43, -5.054), (0.03, 2.22, 0.012), "chrome")
    # マーカーランプ
    for z in frange(-4.85, 2.95, 0.3):
        for x in (-1.29, 1.29):
            l.bulb((x, 3.58, z), 0.1, "amber")
            l.bulb((x, 1.9, z), 0.1, "amber")
    for y in frange(2.05, 3.45, 0.28):
        for x in (-1.29, 1.29):
            l.bulb((x, y, 3.0), 0.09, "blue")
            l.bulb((x, y, -4.9), 0.09, "red")
    for x in frange(-1.1, 1.1, 0.2):
        l.bulb((x, 3.1, 4.88), 0.1, "amber")
        l.bulb((x, 0.94, 5.24), 0.09, "amber")
    for x in frange(-0.9, 0.9, 0.3):
        l.bulb((x, 2.0, 5.07), 0.07, "blue")
    for y in frange(1.2, 2.9, 0.34):
        l.bulb((-1.24, y, 4.95), 0.08, "amber")
        l.bulb((1.24, y, 4.95), 0.08, "amber")
    for x in frange(-1.1, 1.1, 0.2):
        l.bulb((x, 3.6, -5.06), 0.1, "red")
        l.bulb((x, 1.28, -5.06), 0.1, "red")
    # 屋根のロケットランプ
    for x in (-0.7, 0.0, 0.7):
        l.lathe("z", (x, 3.86, 4.7), [(-0.2, 0.0), (-0.2, 0.02), (-0.15, 0.04), (-0.08, 0.06), (0.0, 0.07), (0.16, 0.075), (0.18, 0.082),
                                     (0.18, 0.0)], ["chrome"] * 7, 28)
        l.lathe("z", (x, 3.86, 4.88), [(0.0, 0.072), (0.03, 0.07), (0.06, 0.06), (0.085, 0.04), (0.1, 0.015), (0.103, 0.0)], ["red"] * 5, 28)
        rr_box(l, (x, 3.79, 4.7), (0.04, 0.06, 0.2), 0.01, "chrome", 2)
    # 車体下のネオン
    l.both((1.16, 1.0, -0.95), (0.04, 0.04, 7.8), "neon")
    l.box((0, 0.5, 5.2), (2.2, 0.03, 0.03), "neon")
    l.create(collection, materials, root, fix_normals=True)


# =============================================================================
# サイドバンパー
# =============================================================================
def build_side(collection, materials, root):
    s = MeshBuilder("Part_Side", bevel=0.008)
    for sign in (-1, 1):
        rr_box(s, (sign * 1.3, 0.62, 0.6), (0.05, 0.56, 4.7), 0.04, "side", 4, axis="x")
        uroko(s, sign, sign * 1.326, 0.4, 0.84, -1.6, 2.8, 0.1)
        for y in (0.42, 0.62, 0.82):
            s.cyl("z", (sign * 1.38, y, 0.6), 0.05, 4.8, "chrome", 16)
            for z in (0.6 - 2.4, 0.6 + 2.4):                       # パイプの端を丸く
                s.lathe("z", (sign * 1.38, y, z), [(0.0, 0.05), (0.025 * (1 if z > 0.6 else -1), 0.04),
                                                     (0.045 * (1 if z > 0.6 else -1), 0.02), (0.05 * (1 if z > 0.6 else -1), 0.0)],
                        ["chrome"] * 3, 16)
        for z in (-1.75, -0.6, 0.6, 1.8, 2.95):
            rr_box(s, (sign * 1.36, 0.62, z), (0.1, 0.62, 0.06), 0.02, "chrome", 2, axis="y")
        for z in frange(-1.4, 2.6, 0.5):
            s.bulb((sign * 1.445, 0.62, z), 0.09, "amber")
        rr_box(s, (sign * 1.33, 1.14, -3.05), (0.12, 0.06, 2.7), 0.02, "chrome", 2, axis="z")
        for z in frange(-4.2, -1.9, 0.46):
            s.bulb((sign * 1.4, 1.14, z), 0.08, "red")
    s.create(collection, materials, root)


md.build_body = build_body
md.build_aero = build_aero
md.build_chrome = build_chrome
md.build_lights = build_lights
md.build_side = build_side


def main():
    old = bpy.data.collections.get(md.COLLECTION_NAME)
    if old is not None:
        for obj in list(old.objects):
            bpy.data.objects.remove(obj, do_unlink=True)
        bpy.data.collections.remove(old)
    collection = bpy.data.collections.new(md.COLLECTION_NAME)
    bpy.context.scene.collection.children.link(collection)
    materials = md.build_materials()
    root = md.build_truck(collection, materials)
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
