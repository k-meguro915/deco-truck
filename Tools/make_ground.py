"""
『デコトラ・レジェンド』下道の地面（Blender で立体を組んで真上から描く）

1枚 = 96m 四方。端どうしがつながる（どの向きに並べても継ぎ目が出ない）。
  - 縁に沿って幹線道路（片側2車線・幅16m）と歩道（縁石・平板・植え込み・側溝のふた）
  - 交差点（四隅）に横断歩道・停止線・矢印
  - 内側は幅6m の生活道路で 4 区画に分け、駐車場・コンクリート土間・砂利・小さな公園・家の敷地などを置く
  - マンホール・補修跡・油じみ・ひび割れ
3通り（区画の中身が違う。道路の位置は同じなので混ぜても継ぎ目は出ない）。

書き出し（Resources/Ground/）: ground_V.png（色。a = ツヤ） / ground_V_n.png（凹凸）
使い方: blender -b -P make_ground.py -- 出力フォルダ [解像度]
"""

import math
import os
import random
import sys

import bpy
import numpy as np

OUT = "/tmp/dk/ground"
RES = 2048
if "--" in sys.argv:
    a = sys.argv[sys.argv.index("--") + 1:]
    if a:
        OUT = a[0]
    if len(a) > 1:
        RES = int(a[1])
os.makedirs(OUT, exist_ok=True)
T = 96.0

MATS = {}
GEO = {"v": [], "f": [], "m": []}
MI = {}


def mat(name, col, smooth=0.2):
    if name not in bpy.data.materials:
        bpy.data.materials.new(name)
    MATS[name] = (tuple(col), smooth)
    return name


def _mi(m):
    if m not in MI:
        MI[m] = len(MI)
    return MI[m]


def rect(x0, y0, x1, y1, h0, h1, m, wrap=True):
    """地面の上の箱（x, y は平面、h は高さ）。wrap = 縁をまたぐときは反対側にも置く。"""
    shifts = [(0, 0)]
    if wrap:
        shifts = [(dx, dy) for dx in (-T, 0, T) for dy in (-T, 0, T)]
    for dx, dy in shifts:
        a0, a1, b0, b1 = x0 + dx, x1 + dx, y0 + dy, y1 + dy
        if a1 < -0.5 or a0 > T + 0.5 or b1 < -0.5 or b0 > T + 0.5:
            continue
        v = GEO["v"]
        b = len(v)
        for k in range(8):
            v.append((a1 if k & 1 else a0, b1 if k & 2 else b0, h1 if k & 4 else h0))
        mi = _mi(m)
        for f in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)):
            GEO["f"].append(tuple(b + i for i in f))
            GEO["m"].append(mi)


def disc(cx, cy, r, h0, h1, m, seg=20):
    for dx in (-T, 0, T):
        for dy in (-T, 0, T):
            x, y = cx + dx, cy + dy
            if x < -r - 1 or x > T + r + 1 or y < -r - 1 or y > T + r + 1:
                continue
            v = GEO["v"]
            b = len(v)
            for i in range(seg):
                a = 2 * math.pi * i / seg
                v.append((x + r * math.cos(a), y + r * math.sin(a), h0))
                v.append((x + r * math.cos(a), y + r * math.sin(a), h1))
            mi = _mi(m)
            for i in range(seg):
                j = (i + 1) % seg
                GEO["f"].append((b + 2 * i, b + 2 * j, b + 2 * j + 1, b + 2 * i + 1))
                GEO["m"].append(mi)
            GEO["f"].append(tuple(b + 2 * i + 1 for i in range(seg)))
            GEO["m"].append(mi)


# =============================================================================
# 部品
# =============================================================================
def paving(x0, y0, x1, y1, h, base, joint, size=0.3):
    """平板（インターロッキング）の歩道：目地を少し低く。"""
    rect(x0, y0, x1, y1, 0, h, base)
    x = math.ceil(x0 / size) * size
    while x < x1:
        rect(x - 0.008, y0, x + 0.008, y1, h - 0.004, h + 0.0005, joint)
        x += size
    y = math.ceil(y0 / size) * size
    while y < y1:
        rect(x0, y - 0.008, x1, y + 0.008, h - 0.004, h + 0.0005, joint)
        y += size


def dashed(x0, y0, x1, y1, w, on, off, m, h=0.002):
    """破線（x0,y0 → x1,y1 は軸に沿う）。"""
    if abs(x1 - x0) > abs(y1 - y0):
        x = x0
        while x < x1:
            rect(x, y0 - w / 2, min(x + on, x1), y0 + w / 2, 0, h, m)
            x += on + off
    else:
        y = y0
        while y < y1:
            rect(x0 - w / 2, y, x0 + w / 2, min(y + on, y1), 0, h, m)
            y += on + off


def zebra(cx, cy, along_x, length, width, m):
    """横断歩道：道路を横切る白い縞。along_x = 縞が x 方向に並ぶ（道路が y 方向に走る）。"""
    n = int(length / 0.9)
    for i in range(n):
        o = -length / 2 + i * 0.9 + 0.2
        if along_x:
            rect(cx + o, cy - width / 2, cx + o + 0.45, cy + width / 2, 0, 0.003, m)
        else:
            rect(cx - width / 2, cy + o, cx + width / 2, cy + o + 0.45, 0, 0.003, m)


def arrow(cx, cy, ang, m):
    """進行方向の矢印（直進）。ang = 0 で +y 向き。"""
    ca, sa = math.cos(ang), math.sin(ang)

    def P(u, v):
        return (cx + u * ca - v * sa, cy + u * sa + v * ca)
    # 胴
    for (u0, v0, u1, v1) in ((-0.15, -2.5, 0.15, 1.2),):
        a, b = P(u0, v0), P(u1, v1)
        rect(min(a[0], b[0]), min(a[1], b[1]), max(a[0], b[0]), max(a[1], b[1]), 0, 0.003, m)
    # 頭（三角を細い帯で近似）
    for k in range(8):
        v = 1.2 + k * 0.18
        w = 0.6 * (1 - k / 8)
        a, b = P(-w, v), P(w, v + 0.18)
        rect(min(a[0], b[0]), min(a[1], b[1]), max(a[0], b[0]), max(a[1], b[1]), 0, 0.003, m)


def parking(x0, y0, x1, y1, rng, M):
    rect(x0, y0, x1, y1, 0, 0.02, M["asph_old"])
    # 区画線（縦向きに 2.5m 幅、奥行き 5m）を上下2列
    for row, (ya, yb) in enumerate(((y0 + 0.5, y0 + 5.5), (y1 - 5.5, y1 - 0.5))):
        x = x0 + 1.0
        while x + 2.5 < x1 - 0.5:
            rect(x, ya, x + 0.12, yb, 0.02, 0.023, M["paint"])
            if rng.random() < 0.8:                                 # 車止め
                wy = ya + 0.7 if row == 0 else yb - 0.85
                rect(x + 0.6, wy, x + 1.9, wy + 0.15, 0.02, 0.14, M["curb"])
            if rng.random() < 0.3:                                 # 油じみ
                disc(x + 1.25, (ya + yb) / 2, 0.5 + rng.random() * 0.4, 0.02, 0.0205, M["oil"], 14)
            x += 2.5
        rect(x, ya, x + 0.12, yb, 0.02, 0.023, M["paint"])
    rect(x0, y0, x1, y0 + 0.2, 0, 0.12, M["curb"])
    rect(x0, y1 - 0.2, x1, y1, 0, 0.12, M["curb"])


def slab(x0, y0, x1, y1, M, step=3.0):
    """コンクリートの土間：3m ごとの伸縮目地。"""
    rect(x0, y0, x1, y1, 0, 0.05, M["conc"])
    x = x0 + step
    while x < x1:
        rect(x - 0.01, y0, x + 0.01, y1, 0.045, 0.051, M["joint"])
        x += step
    y = y0 + step
    while y < y1:
        rect(x0, y - 0.01, x1, y + 0.01, 0.045, 0.051, M["joint"])
        y += step


def gravel(x0, y0, x1, y1, rng, M):
    rect(x0, y0, x1, y1, 0, 0.03, M["gravel"])
    for i in range(int((x1 - x0) * (y1 - y0) * 0.6)):           # 小石
        cx, cy = x0 + rng.random() * (x1 - x0), y0 + rng.random() * (y1 - y0)
        r = 0.03 + rng.random() * 0.06
        rect(cx - r, cy - r, cx + r, cy + r, 0.03, 0.03 + r * 0.6, rng.choice((M["gravel2"], M["gravel3"])), wrap=False)
    for k in range(3):                                            # 轍の土
        cy = y0 + (k + 1) * (y1 - y0) / 4
        rect(x0 + 1, cy - 0.3, x1 - 1, cy + 0.3, 0.03, 0.033, M["dirt"])


def park(x0, y0, x1, y1, rng, M):
    rect(x0, y0, x1, y1, 0, 0.04, M["grass"])
    for i in range(140):                                          # 芝のむら
        cx, cy = x0 + rng.random() * (x1 - x0), y0 + rng.random() * (y1 - y0)
        r = 0.5 + rng.random() * 1.8
        disc(cx, cy, r, 0.04, 0.042, rng.choice((M["grass2"], M["grass3"], M["dirt"])) if rng.random() < 0.9 else M["dirt"], 12)
    # 園路（土）と広場
    rect(x0, (y0 + y1) / 2 - 1.2, x1, (y0 + y1) / 2 + 1.2, 0.04, 0.045, M["dirt"])
    rect((x0 + x1) / 2 - 1.2, y0, (x0 + x1) / 2 + 1.2, y1, 0.04, 0.045, M["dirt"])
    disc((x0 + x1) / 2, (y0 + y1) / 2, 5.5, 0.04, 0.046, M["dirt"], 32)
    disc((x0 + x1) / 2, (y0 + y1) / 2, 4.6, 0.046, 0.05, M["sand"], 32)
    rect(x0, y0, x1, y0 + 0.25, 0, 0.2, M["curb"])
    rect(x0, y1 - 0.25, x1, y1, 0, 0.2, M["curb"])
    rect(x0, y0, x0 + 0.25, y1, 0, 0.2, M["curb"])
    rect(x1 - 0.25, y0, x1, y1, 0, 0.2, M["curb"])


def houses(x0, y0, x1, y1, rng, M):
    """家の敷地が並ぶ区画：ブロック塀・庭・駐車スペース・屋根が無い地面（建物は上に Unity が置く）。"""
    rect(x0, y0, x1, y1, 0, 0.03, M["dirt"])
    lot = 11.0
    x = x0
    while x + lot <= x1 + 0.1:
        y = y0
        while y + lot <= y1 + 0.1:
            kind = rng.random()
            if kind < 0.4:
                slab(x + 0.3, y + 0.3, x + lot - 0.3, y + lot * 0.45, M, 2.0)
                rect(x + 0.3, y + lot * 0.45, x + lot - 0.3, y + lot - 0.3, 0.0, 0.04, rng.choice((M["grass"], M["gravel"])))
            elif kind < 0.7:
                rect(x + 0.3, y + 0.3, x + lot - 0.3, y + lot - 0.3, 0.0, 0.035, M["gravel"])
            else:
                rect(x + 0.3, y + 0.3, x + lot - 0.3, y + lot - 0.3, 0.0, 0.04, M["conc"])
            # ブロック塀
            rect(x, y, x + lot, y + 0.12, 0, 1.2, M["block"], wrap=False)
            rect(x, y, x + 0.12, y + lot, 0, 1.2, M["block"], wrap=False)
            y += lot
        x += lot


# =============================================================================
# 1枚分
# =============================================================================
def build(var):
    rng = random.Random(100 + var)
    M = {
        "asph": mat("asph", (0.085, 0.085, 0.09), 0.22),
        "asph_old": mat("asph_old", (0.14, 0.14, 0.14), 0.18),
        "patch": mat("patch", (0.06, 0.06, 0.065), 0.25),
        "paint": mat("paint", (0.78, 0.78, 0.76), 0.35),
        "yellow": mat("yellow", (0.8, 0.6, 0.12), 0.35),
        "curb": mat("curb", (0.62, 0.61, 0.58), 0.2),
        "pave": mat("pave", (0.55, 0.52, 0.48), 0.15),
        "pave2": mat("pave2", (0.46, 0.4, 0.36), 0.15),
        "joint": mat("joint", (0.28, 0.27, 0.26), 0.1),
        "conc": mat("conc", (0.52, 0.51, 0.49), 0.15),
        "gravel": mat("gravel", (0.42, 0.4, 0.37), 0.1),
        "gravel2": mat("gravel2", (0.55, 0.53, 0.5), 0.15),
        "gravel3": mat("gravel3", (0.32, 0.3, 0.28), 0.1),
        "dirt": mat("dirt", (0.3, 0.25, 0.19), 0.1),
        "sand": mat("sand", (0.55, 0.48, 0.38), 0.1),
        "grass": mat("grass", (0.13, 0.2, 0.07), 0.12),
        "grass2": mat("grass2", (0.16, 0.24, 0.08), 0.12),
        "grass3": mat("grass3", (0.11, 0.16, 0.07), 0.12),
        "hedge": mat("hedge", (0.08, 0.15, 0.05), 0.1),
        "iron": mat("iron", (0.18, 0.17, 0.16), 0.45),
        "oil": mat("oil", (0.05, 0.05, 0.05), 0.5),
        "block": mat("block", (0.6, 0.58, 0.54), 0.1),
        "green_paint": mat("greenpaint", (0.2, 0.42, 0.22), 0.3),
    }
    RW, SW = 8.0, 3.5          # 幹線道路の半幅、歩道の幅
    # ---- 幹線道路（x = 0 の縦、y = 0 の横。縁をまたぐ）----
    rect(-RW, -2, RW, T + 2, 0, 0.0, M["asph"])
    rect(-2, -RW, T + 2, RW, 0, 0.0, M["asph"])
    rect(-RW, -RW, T + RW, T + RW, -0.01, 0.0, M["asph"])     # 下地
    # 補修跡
    for i in range(10):
        if rng.random() < 0.5:
            cx, cy = rng.uniform(-6, 6), rng.uniform(10, 86)
        else:
            cx, cy = rng.uniform(10, 86), rng.uniform(-6, 6)
        w, h = rng.uniform(0.8, 3), rng.uniform(0.8, 4)
        rect(cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2, 0, 0.002, M["patch"])
    # 区画線：中央の黄色（2本）、車線の白破線、外側線
    for o in (-0.12, 0.12):
        rect(o - 0.075, RW + 4, o + 0.075, T - RW - 4, 0, 0.003, M["yellow"])
        rect(RW + 4, o - 0.075, T - RW - 4, o + 0.075, 0, 0.003, M["yellow"])
    for o in (-3.5, 3.5):
        dashed(o, RW + 4, o, T - RW - 4, 0.15, 5.0, 5.0, M["paint"])
        dashed(RW + 4, o, T - RW - 4, o, 0.15, 5.0, 5.0, M["paint"])
    for o in (-6.9, 6.9):
        rect(o - 0.075, RW + 4, o + 0.075, T - RW - 4, 0, 0.003, M["paint"])
        rect(RW + 4, o - 0.075, T - RW - 4, o + 0.075, 0, 0.003, M["paint"])
    # 交差点：横断歩道・停止線・矢印
    zebra(0, RW + 2.0, True, 2 * RW - 0.6, 4.0, M["paint"])
    zebra(0, T - RW - 2.0, True, 2 * RW - 0.6, 4.0, M["paint"])
    zebra(RW + 2.0, 0, False, 2 * RW - 0.6, 4.0, M["paint"])
    zebra(T - RW - 2.0, 0, False, 2 * RW - 0.6, 4.0, M["paint"])
    rect(0.2, RW + 4.6, RW - 0.4, RW + 5.0, 0, 0.003, M["paint"])
    rect(-RW + 0.4, T - RW - 5.0, -0.2, T - RW - 4.6, 0, 0.003, M["paint"])
    rect(RW + 4.6, -RW + 0.4, RW + 5.0, -0.2, 0, 0.003, M["paint"])
    rect(T - RW - 5.0, 0.2, T - RW - 4.6, RW - 0.4, 0, 0.003, M["paint"])
    for o in (1.75, 5.25):
        arrow(o, RW + 9, 0.0, M["paint"])
        arrow(-o, T - RW - 9, math.pi, M["paint"])
        arrow(RW + 9, -o, -math.pi / 2, M["paint"])
        arrow(T - RW - 9, o, math.pi / 2, M["paint"])
    # マンホール
    for (cx, cy) in ((-3.5, 30), (3.5, 62), (30, -3.5), (64, 3.5), (0.0, 48), (48, 0.0)):
        disc(cx, cy, 0.32, 0.0, 0.006, M["iron"], 24)
        disc(cx, cy, 0.26, 0.006, 0.008, M["iron"], 24)
    # ---- 歩道（縁石・平板・植え込み・側溝のふた）----
    for (x0, y0, x1, y1, vert) in ((RW, RW + SW, RW + SW, T - RW - SW, True), (T - RW - SW, RW + SW, T - RW, T - RW - SW, True),
                                   (RW + SW, RW, T - RW - SW, RW + SW, False), (RW + SW, T - RW - SW, T - RW - SW, T - RW, False)):
        pass
    walks = [(RW, RW, RW + SW, T - RW), (T - RW - SW, RW, T - RW, T - RW), (RW, RW, T - RW, RW + SW), (RW, T - RW - SW, T - RW, T - RW)]
    for k, (x0, y0, x1, y1) in enumerate(walks):
        paving(x0, y0, x1, y1, 0.15, M["pave"] if (k + var) % 2 == 0 else M["pave2"], M["joint"])
    # 縁石（車道側）と、切り下げ（交差点の角）
    rect(RW - 0.18, RW + 4.5, RW, T - RW - 4.5, 0, 0.17, M["curb"])
    rect(T - RW, RW + 4.5, T - RW + 0.18, T - RW - 4.5, 0, 0.17, M["curb"])
    rect(RW + 4.5, RW - 0.18, T - RW - 4.5, RW, 0, 0.17, M["curb"])
    rect(RW + 4.5, T - RW, T - RW - 4.5, T - RW + 0.18, 0, 0.17, M["curb"])
    # 植え込み（歩道の車道寄り）と側溝のふた
    for i in range(6):
        a = RW + 10 + i * 12.5
        rect(RW + 0.2, a, RW + 1.2, a + 6.5, 0.15, 0.32, M["hedge"])
        rect(T - RW - 1.2, a, T - RW - 0.2, a + 6.5, 0.15, 0.32, M["hedge"])
        rect(a, RW + 0.2, a + 6.5, RW + 1.2, 0.15, 0.32, M["hedge"])
        rect(a, T - RW - 1.2, a + 6.5, T - RW - 0.2, 0.15, 0.32, M["hedge"])
        g = a + 8.5
        for (gx0, gy0, gx1, gy1) in ((RW - 0.6, g, RW - 0.2, g + 1.0), (T - RW + 0.2, g, T - RW + 0.6, g + 1.0), (g, RW - 0.6, g + 1.0, RW - 0.2),
                                     (g, T - RW + 0.2, g + 1.0, T - RW + 0.6)):
            rect(gx0, gy0, gx1, gy1, 0, 0.004, M["iron"])
            for s in range(6):                                        # 格子
                yy = gy0 + (gy1 - gy0) * (s + 0.5) / 6 if (gy1 - gy0) > (gx1 - gx0) else None
                if yy is not None:
                    rect(gx0, yy - 0.02, gx1, yy + 0.02, 0.004, 0.006, M["joint"])
                else:
                    xx = gx0 + (gx1 - gx0) * (s + 0.5) / 6
                    rect(xx - 0.02, gy0, xx + 0.02, gy1, 0.004, 0.006, M["joint"])
    # ---- 内側：生活道路（幅6m、白い外側線、緑の路側帯は一部）----
    L0, L1 = RW + SW, T - RW - SW
    mid = T / 2
    rect(mid - 3, L0, mid + 3, L1, 0, 0.0, M["asph_old"])
    rect(L0, mid - 3, L1, mid + 3, 0, 0.0, M["asph_old"])
    for o in (-2.4, 2.4):
        rect(mid + o - 0.07, L0, mid + o + 0.07, mid - 3, 0, 0.003, M["paint"])
        rect(mid + o - 0.07, mid + 3, mid + o + 0.07, L1, 0, 0.003, M["paint"])
        rect(L0, mid + o - 0.07, mid - 3, mid + o + 0.07, 0, 0.003, M["paint"])
        rect(mid + 3, mid + o - 0.07, L1, mid + o + 0.07, 0, 0.003, M["paint"])
    if var != 1:
        rect(mid + 2.47, L0, mid + 3, mid - 3, 0, 0.003, M["green_paint"])
    for o in (-1.0, 1.0):                                             # 交差点の十字の点線（徐行）
        dashed(mid - 3, mid + o, mid + 3, mid + o, 0.1, 0.5, 0.5, M["paint"])
    # 止まれの停止線
    rect(mid - 3, L0 + 0.5, mid, L0 + 0.85, 0, 0.003, M["paint"])
    rect(mid, L1 - 0.85, mid + 3, L1 - 0.5, 0, 0.003, M["paint"])
    # ---- 4つの区画の中身 ----
    lots = [(L0, L0, mid - 3, mid - 3), (mid + 3, L0, L1, mid - 3), (L0, mid + 3, mid - 3, L1), (mid + 3, mid + 3, L1, L1)]
    kinds = [["parking", "houses", "slab", "park"], ["houses", "parking", "gravel", "houses"], ["slab", "houses", "parking", "gravel"]][var]
    for (x0, y0, x1, y1), kd in zip(lots, kinds):
        x0, y0, x1, y1 = x0 + 0.3, y0 + 0.3, x1 - 0.3, y1 - 0.3
        if kd == "parking":
            parking(x0, y0, x1, y1, rng, M)
        elif kd == "slab":
            slab(x0, y0, x1, y1, M)
        elif kd == "gravel":
            gravel(x0, y0, x1, y1, rng, M)
        elif kd == "park":
            park(x0, y0, x1, y1, rng, M)
        else:
            houses(x0, y0, x1, y1, rng, M)


# =============================================================================
# 描画（真上からの平行投影）
# =============================================================================
def setup():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "CPU"
    sc.render.resolution_x = RES
    sc.render.resolution_y = RES
    sc.view_settings.view_transform = "Standard"
    sc.render.image_settings.file_format = "OPEN_EXR"
    sc.render.image_settings.color_depth = "32"
    cam = bpy.data.cameras.new("cam")
    cam.type = "ORTHO"
    cam.ortho_scale = T
    cam.clip_end = 200
    o = bpy.data.objects.new("cam", cam)
    sc.collection.objects.link(o)
    o.location = (T / 2, T / 2, 50.0)
    sc.camera = o
    sc.world = bpy.data.worlds.new("w")


def set_mode(mode):
    for name, (col, sm) in MATS.items():
        m = bpy.data.materials[name]
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        e = nt.nodes.new("ShaderNodeEmission")
        nt.links.new(e.outputs[0], out.inputs[0])
        if mode == "albedo":
            e.inputs["Color"].default_value = (*col, 1)
        elif mode == "smooth":
            e.inputs["Color"].default_value = (sm, sm, sm, 1)
        elif mode == "height":
            g = nt.nodes.new("ShaderNodeNewGeometry")
            sep = nt.nodes.new("ShaderNodeSeparateXYZ")
            nt.links.new(g.outputs["Position"], sep.inputs[0])
            comb = nt.nodes.new("ShaderNodeCombineXYZ")
            for i in range(3):
                nt.links.new(sep.outputs["Z"], comb.inputs[i])
            nt.links.new(comb.outputs[0], e.inputs["Color"])
        elif mode == "ao":
            ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
            ao.inputs["Distance"].default_value = 0.6
            ao.samples = 12
            nt.links.new(ao.outputs["AO"], e.inputs["Color"])


def render(samples):
    sc = bpy.context.scene
    sc.cycles.samples = samples
    sc.cycles.use_denoising = False
    path = "/tmp/dk/_ground.exr"
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(path)
    a = np.array(img.pixels[:], dtype=np.float32).reshape(img.size[1], img.size[0], 4)
    bpy.data.images.remove(img)
    return a


def save_png(path, arr, srgb):
    h, w = arr.shape[:2]
    img = bpy.data.images.new("out", w, h, alpha=True)
    img.colorspace_settings.name = "sRGB" if srgb else "Non-Color"
    img.pixels[:] = np.clip(arr, 0, 1).astype(np.float32).ravel()
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def lin2srgb(x):
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(np.clip(x, 0, None), 1 / 2.4) - 0.055)


def tile_noise(n, period, rs, octaves=4):
    """つながるノイズ（端どうしが合う）。"""
    acc = np.zeros((n, n), np.float32)
    amp, tot = 1.0, 0.0
    p = period
    for o in range(octaves):
        g = rs.rand(p, p).astype(np.float32)
        t = np.arange(n) * p / n
        i0 = t.astype(int) % p
        i1 = (i0 + 1) % p
        f = t - np.floor(t)
        f = f * f * (3 - 2 * f)
        a = g[i0][:, i0]; b = g[i0][:, i1]; c = g[i1][:, i0]; d = g[i1][:, i1]
        acc += amp * ((a * (1 - f[None, :]) + b * f[None, :]) * (1 - f[:, None]) + (c * (1 - f[None, :]) + d * f[None, :]) * f[:, None])
        tot += amp
        amp *= 0.5
        p *= 2
    return acc / tot


def build_one(var):
    setup()
    MATS.clear(); MI.clear()
    GEO["v"].clear(); GEO["f"].clear(); GEO["m"].clear()
    build(var)
    me = bpy.data.meshes.new("g")
    me.from_pydata(GEO["v"], [], GEO["f"])
    for nm, i in sorted(MI.items(), key=lambda t: t[1]):
        me.materials.append(bpy.data.materials[nm])
    me.polygons.foreach_set("material_index", GEO["m"])
    me.update()
    o = bpy.data.objects.new("g", me)
    bpy.context.scene.collection.objects.link(o)
    set_mode("albedo"); alb = render(16)
    set_mode("ao"); ao = render(24)
    set_mode("smooth"); sm = render(8)
    set_mode("height"); hg = render(16)
    n = RES
    rs = np.random.RandomState(7 + var)
    # 色：陰・アスファルトの粒・まだらの汚れ・ひび
    occ = 0.45 + 0.55 * np.clip(ao[..., 0:1], 0, 1)
    grain = tile_noise(n, 256, rs, 2)[..., None]
    mott = tile_noise(n, 6, rs, 5)[..., None]
    crack = np.abs(tile_noise(n, 24, rs, 3) - 0.5)
    crack = np.clip(1 - crack / 0.012, 0, 1)[..., None] * (tile_noise(n, 4, rs, 2)[..., None] > 0.55)
    asph = (alb[..., :3].mean(axis=2, keepdims=True) < 0.2).astype(np.float32)
    crack = crack * asph
    col = alb[..., :3] * occ * (0.88 + 0.24 * grain) * (0.86 + 0.28 * mott) * (1 - 0.45 * crack)
    smooth = np.clip(sm[..., :1] * (0.8 + 0.4 * mott) * (1 - 0.5 * crack), 0, 1)
    # 画像は下が y = 0（Blender の pixels は下の行から）
    base = os.path.join(OUT, "ground_%d" % var)
    save_png(base + ".png", np.concatenate([lin2srgb(col), smooth], axis=2), True)
    h = hg[..., 0] + (grain[..., 0] - 0.5) * 0.004 - crack[..., 0] * 0.004
    px = T / n
    gx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) / (2 * px)
    gy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) / (2 * px)
    k = 0.5
    gx = np.clip(gx * k, -2, 2); gy = np.clip(gy * k, -2, 2)
    nx, ny, nz = -gx, -gy, np.ones_like(gx)
    ln = np.sqrt(nx * nx + ny * ny + 1)
    save_png(base + "_n.png", np.stack([nx / ln * 0.5 + 0.5, ny / ln * 0.5 + 0.5, nz / ln * 0.5 + 0.5, np.ones_like(nx)], axis=2), False)
    print("書き出し:", base)


if __name__ == "__main__":
    only = os.environ.get("ONLY")
    for v in range(3):
        if only and only != str(v):
            continue
        build_one(v)
