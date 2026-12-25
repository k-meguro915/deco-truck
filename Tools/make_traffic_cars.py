"""
『デコトラ・レジェンド』一般車の生成スクリプト v3（Blender 4.2 LTS 以降 / 5.x 用）

使い方:
  Blender の Scripting タブでこのファイルを開いて実行 → デスクトップに TrafficCars.fbx
  （make_dekotora.py と同じフォルダに置いておくこと）
  それを Unity の Assets/DekotoraLegend/Resources/ に入れる。

車種（オブジェクト名を Unity 側が見ている）:
  Car_Sedan / Car_Compact / Car_Kei / Car_KeiVan / Car_KeiTruck / Car_Minivan / Car_VanCargo / Car_Taxi / Car_Bus /
  Car_BoxTruck（小型）/ Car_LargeTruck（大型ウイング）/ Car_Trailer / Car_Tanker / Car_Dump
  どれも架空のデザイン（実在の車種・メーカーの形やマークは使わない）
マテリアル名 TC_〜 も Unity 側で付け直す（ボディ色は車ごとに Unity で決める）。
原点は接地面の中心、前方が +Z（Unity の向き）。

作り方:
  車体は「断面（角の丸い四角）」を前後方向にたくさん並べてつないだ曲面。
  幅・高さ・底を前後位置の関数で決め、側面には折れ目（プレスライン）を入れる。
  タイヤの所は、円柱で車体をくり抜く（ブーリアン）。
  窓・ライト・グリルなどは、車体の表面に沿わせた薄い面を少し浮かせて貼る。
"""

import bisect
import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from make_dekotora import MeshBuilder, make_material  # noqa: E402

_home = os.path.expanduser("~")
_desktop = os.path.join(_home, "Desktop")
OUTPUT = os.path.join(_desktop if os.path.isdir(_desktop) else _home, "TrafficCars.fbx")
if "--" in sys.argv:
    _args = sys.argv[sys.argv.index("--") + 1:]
    if _args:
        OUTPUT = os.path.abspath(_args[0])

COLLECTION_NAME = "TrafficCars"


def build_materials():
    return {
        "paint": make_material("TC_Paint", (0.6, 0.6, 0.62), 0.6, 0.15),
        "glass": make_material("TC_Glass", (0.02, 0.03, 0.05), 0.3, 0.05),
        "black": make_material("TC_Black", (0.02, 0.02, 0.02), 0.1, 0.6),
        "trim": make_material("TC_Trim", (0.7, 0.72, 0.75), 1.0, 0.1),
        "head": make_material("TC_Head", (1.0, 0.96, 0.85), 0.0, 0.2, 5.0),
        "tail": make_material("TC_Tail", (1.0, 0.05, 0.03), 0.0, 0.2, 3.0),
        "amber": make_material("TC_Amber", (1.0, 0.55, 0.05), 0.0, 0.2, 3.0),
        "plate": make_material("TC_Plate", (0.92, 0.92, 0.88), 0.0, 0.5),
        "kplate": make_material("TC_PlateKei", (0.95, 0.8, 0.1), 0.0, 0.5),
        "tire": make_material("TC_Tire", (0.02, 0.02, 0.02), 0.0, 0.9),
        "rim": make_material("TC_Rim", (0.55, 0.57, 0.6), 0.9, 0.3),
        "taxi": make_material("TC_TaxiSign", (1.0, 0.85, 0.4), 0.0, 0.3, 4.0),
        "cargo": make_material("TC_CargoBox", (0.85, 0.86, 0.88), 0.4, 0.4),
        "housing": make_material("TC_LampHousing", (0.25, 0.26, 0.28), 1.0, 0.1),
        "redlens": make_material("TC_RedLens", (0.35, 0.02, 0.02), 0.0, 0.1),
        "gplate": make_material("TC_PlateGreen", (0.02, 0.22, 0.1), 0.0, 0.5),
        "soil": make_material("TC_Soil", (0.24, 0.17, 0.1), 0.0, 0.9),
        "stripe": make_material("TC_Stripe", (0.03, 0.2, 0.42), 0.3, 0.25),
        "amber2": make_material("TC_Sign", (1.0, 0.6, 0.15), 0.0, 0.3, 2.0),
        "plastic": make_material("TC_Plastic", (0.05, 0.05, 0.055), 0.0, 0.7),
    }


# =============================================================================
# 曲線と断面
# =============================================================================
def lerp(a, b, t):
    return a + (b - a) * t


def frange2(a, b, s):
    v = a
    out = []
    while v <= b + 1e-6:
        out.append(v)
        v += s
    return out


def curve(keys):
    """(位置, 値) の点を、行き過ぎのないなめらかな曲線でつなぐ（単調3次補間）。"""
    keys = sorted(keys)
    xs = [k[0] for k in keys]
    ys = [k[1] for k in keys]
    n = len(xs)
    d = [(ys[i + 1] - ys[i]) / (xs[i + 1] - xs[i]) for i in range(n - 1)]
    m = [d[0]] + [0.0 if d[i - 1] * d[i] <= 0 else (d[i - 1] + d[i]) / 2.0 for i in range(1, n - 1)] + [d[-1]]
    for i in range(n - 1):
        if d[i] == 0:
            m[i] = m[i + 1] = 0.0
            continue
        a, b = m[i] / d[i], m[i + 1] / d[i]
        s = a * a + b * b
        if s > 9.0:
            t = 3.0 / math.sqrt(s)
            m[i], m[i + 1] = t * a * d[i], t * b * d[i]

    def f(x):
        if x <= xs[0]:
            return ys[0]
        if x >= xs[-1]:
            return ys[-1]
        i = max(0, min(n - 2, bisect.bisect_right(xs, x) - 1))
        h = xs[i + 1] - xs[i]
        t = (x - xs[i]) / h
        t2, t3 = t * t, t * t * t
        return ((2 * t3 - 3 * t2 + 1) * ys[i] + (t3 - 2 * t2 + t) * h * m[i]
                + (-2 * t3 + 3 * t2) * ys[i + 1] + (t3 - t2) * h * m[i + 1])
    return f


NB, NS, NT = 4, 6, 5   # 断面の分割数：下の角 / 側面 / 上の角


# 側面の形：(高さの割合, 内側への引っこみ m)。すその絞り → いちばん広い所 → 折れ目 → 肩
BODY_PROF = [(0.0, 0.05), (0.07, 0.026), (0.2, 0.014), (0.36, 0.004), (0.5, 0.0), (0.62, 0.003), (0.695, 0.009), (0.72, 0.002),
             (0.755, 0.003), (0.84, 0.014), (0.93, 0.03), (0.975, 0.045)]


def psec(y0, y1, w, prof, rt, crown):
    """折れ目つきの断面（車体の下半分）。役割の並びは rsec と同じ考え方。"""
    h = max(y1 - y0, 0.02)
    k = min(1.0, h / 0.35)
    pts = [(0.0, y0), (max(0.02, w - prof[0][1] * k - 0.05), y0)]
    roles = ["bot", "botc"]
    for (v, inn) in prof:
        pts.append((w - inn * k, y0 + 0.012 + (h - 0.012 - rt * 0.55) * v))
    roles += ["side"] * (len(prof) - 1)
    x1, yy = pts[-1]
    for (dx, f) in ((0.3, 0.55), (0.7, 0.88), (1.15, 1.0)):
        pts.append((x1 - rt * dx, yy + (y1 - yy) * f))
    roles += ["topc"] * 3
    xe = pts[-1][0]
    for (f, c) in ((0.86, 0.3), (0.8, 0.55), (0.5, 0.88), (0.0, 1.0)):
        pts.append((xe * f, y1 + crown * c))
    roles += ["top"] * 4
    right = pts
    left = [(-x, y) for (x, y) in reversed(right[1:-1])]
    return right + left, roles + roles[::-1], right


def rsec(y0, y1, w, wt, rb, rt, bulge, crown):
    """角の丸い断面。右半分（下の中心→上の中心）を作って左右に折り返す。
    返り値: (点の列, 各辺の役割, 右半分の点)。役割は bot / botc / side / sidetop / topc / top。"""
    h = max(y1 - y0, 0.004)
    y1 = y0 + h
    rb = max(0.002, min(rb, h * 0.45, w * 0.9))
    rt = max(0.002, min(rt, h * 0.45, wt * 0.9))
    pts = [(0.0, y0)]
    roles = []
    cxb, cyb = w - rb, y0 + rb
    for i in range(NB + 1):
        a = -math.pi / 2 + (math.pi / 2) * i / NB
        pts.append((cxb + rb * math.cos(a), cyb + rb * math.sin(a)))
    roles += ["bot"] + ["botc"] * NB
    for i in range(1, NS):
        t = i / NS
        pts.append((lerp(w, wt, t) + bulge * math.sin(math.pi * t), lerp(y0 + rb, y1 - rt, t)))
    roles += ["side"] * (NS - 1) + ["sidetop"]
    cxt, cyt = wt - rt, y1 - rt
    for i in range(NT + 1):
        a = (math.pi / 2) * i / NT
        pts.append((cxt + rt * math.cos(a), cyt + rt * math.sin(a)))
    roles += ["topc"] * NT
    pts.append((cxt * 0.5, y1 + crown * 0.75))
    pts.append((0.0, y1 + crown))
    roles += ["top", "top"]
    right = pts
    left = [(-x, y) for (x, y) in reversed(right[1:-1])]
    return right + left, roles + roles[::-1], right


class Shell:
    """前後方向に断面を並べた曲面。各値は z（前後位置）の関数。"""

    def __init__(self, zr, zf, y0, y1, w, wt, rb=0.12, rt=0.1, bulge=0.02, crown=0.01, step=0.07, dense=(), prof=None):
        self.prof = prof
        self.zr, self.zf = zr, zf
        self.y0, self.y1, self.w, self.wt = y0, y1, w, wt
        self.rb, self.rt, self.bulge, self.crown = rb, rt, bulge, crown
        zs = set()
        z = zr
        while z < zf:
            zs.add(round(z, 4))
            z += step
        zs.add(zf)
        for (a, b, s) in dense:   # 細かく分ける区間（端の丸み、ホイールハウス）
            z = a
            while z < b:
                zs.add(round(min(max(z, zr), zf), 4))
                z += s
        self.zs = sorted(zs)

    def sec(self, z):
        if self.prof:
            return psec(self.y0(z), self.y1(z), self.w(z), self.prof, self.rt, self.crown)
        return rsec(self.y0(z), self.y1(z), self.w(z), self.wt(z), self.rb, self.rt, self.bulge, self.crown)

    def side_x(self, z, y):
        """高さ y での側面の x（右側）。範囲外なら None。"""
        right = self.sec(z)[2]
        best = None
        for (xa, ya), (xb, yb) in zip(right, right[1:]):
            lo, hi = min(ya, yb), max(ya, yb)
            if lo - 1e-9 <= y <= hi + 1e-9:
                if abs(yb - ya) < 1e-9:
                    x = max(xa, xb)
                else:
                    x = lerp(xa, xb, (y - ya) / (yb - ya))
                if best is None or x > best:
                    best = x
        return best

    def inside(self, x, y, z):
        sx = self.side_x(z, y)
        return sx is not None and abs(x) <= sx

    def end_z(self, x, y, front=True):
        """前面（または後面）の表面の z。"""
        zend = self.zf if front else self.zr
        if self.inside(x, y, zend):
            return zend
        span = (self.zf - self.zr) * 0.45
        a = zend - span if front else zend + span   # 内側
        b = zend
        if not self.inside(x, y, a):
            return None
        for _ in range(28):
            m = (a + b) * 0.5
            if self.inside(x, y, m):
                a = m
            else:
                b = m
        return a

    def build(self, mb, matfn, cap0="black", cap1="black"):
        rings = []
        roles = None
        for z in self.zs:
            ring, roles, _ = self.sec(z)
            rings.append([(x, y, z) for (x, y) in ring])
        n = len(rings[0])
        pts = [p for r in rings for p in r]
        faces, mats = [], []
        for i in range(len(rings) - 1):
            ra, rb_ = rings[i], rings[i + 1]
            ymid = sum(p[1] for p in ra) / n
            for k in range(n):
                j = (k + 1) % n
                p0, p1, p2 = ra[k], ra[j], rb_[k]
                c = tuple((ra[k][q] + ra[j][q] + rb_[j][q] + rb_[k][q]) * 0.25 for q in range(3))
                e1 = [p1[q] - p0[q] for q in range(3)]
                e2 = [p2[q] - p0[q] for q in range(3)]
                nrm = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]]
                ln = math.sqrt(sum(v * v for v in nrm)) or 1.0
                nrm = [v / ln for v in nrm]
                if nrm[0] * c[0] + nrm[1] * (c[1] - ymid) < 0:
                    nrm = [-v for v in nrm]
                faces.append((i * n + k, i * n + j, (i + 1) * n + j, (i + 1) * n + k))
                mats.append(matfn(roles[k], c, nrm))
        faces.append(tuple(range(n)))
        mats.append(cap0)
        last = (len(rings) - 1) * n
        faces.append(tuple(range(last, last + n)))
        mats.append(cap1)
        mb._add(pts, faces, mats)


def plan_w(W, zr, zf, rcf, rcr, e=2.2):
    """上から見た半幅。前後の角を丸める（超楕円）。"""
    def f(z):
        if z > zf - rcf:
            u = min(1.0, (z - (zf - rcf)) / rcf)
            return (W - rcf) + rcf * max(0.0, 1.0 - u ** e) ** (1.0 / e)
        if z < zr + rcr:
            u = min(1.0, ((zr + rcr) - z) / rcr)
            return (W - rcr) + rcr * max(0.0, 1.0 - u ** e) ** (1.0 / e)
        return W
    return f


def with_arches(base, arches):
    """底の高さに、タイヤの所の丸いホイールハウスを足す。arches = [(z, 半径, 中心の高さ)]。"""
    def f(z):
        b = base(z)
        for (az, R, cy) in arches:
            dz = z - az
            if abs(dz) < R:
                b = max(b, cy + math.sqrt(R * R - dz * dz))
        return b
    return f


def arch_dense(arches):
    return [(az - R - 0.02, az + R + 0.02, 0.03) for (az, R, cy) in arches]


# =============================================================================
# 表面に沿った薄い面（窓・ライト・グリルなど）
# =============================================================================
def patch(mb, fn, nu, nv, mat, out):
    """fn(u, v) → 点。out = 外側の向き（面の表をそちらへ向ける）。"""
    pts = []
    for j in range(nv + 1):
        for i in range(nu + 1):
            pts.append(fn(i / nu, j / nv))
    faces = []
    for j in range(nv):
        for i in range(nu):
            a = j * (nu + 1) + i
            faces.append((a, a + 1, a + nu + 2, a + nu + 1))
    f = faces[len(faces) // 2]
    p0, p1, p3 = pts[f[0]], pts[f[1]], pts[f[3]]
    e1 = [p1[q] - p0[q] for q in range(3)]
    e2 = [p3[q] - p0[q] for q in range(3)]
    nrm = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]]
    if sum(nrm[q] * out[q] for q in range(3)) < 0:
        faces = [tuple(reversed(fc)) for fc in faces]
    mb._add(pts, faces, mat)


def front_patch(mb, sh, x0, x1, yb, yt, mat, off=0.006, nu=6, nv=3, both=True, front=True):
    """前面（front=False なら後面）に貼る。yb / yt = 下辺・上辺の高さ（x0 側, x1 側）。
    both=True なら x を左右に折り返して2枚（x0=0 なら中央をまたぐ1枚分になる）。"""
    sg = 1.0 if front else -1.0
    for s in ((1, -1) if both else (1,)):
        def fn(u, v, s=s):
            x = lerp(x0, x1, u)
            y = lerp(lerp(yb[0], yb[1], u), lerp(yt[0], yt[1], u), v)
            z = end_z_multi(sh, x, y, front)
            while z is None and abs(x) > 0.01:   # 車体からはみ出す所は、角に沿わせる
                x *= 0.98
                z = end_z_multi(sh, x, y, front)
            if z is None:
                z = sh[0].zf if isinstance(sh, (list, tuple)) else sh.zf
            return (s * x, y, z + sg * off)
        patch(mb, fn, nu, nv, mat, (0, 0, sg))


def end_z_multi(sh, x, y, front):
    """複数の形（車体とキャビンなど）のうち、いちばん外側の表面。"""
    shells = sh if isinstance(sh, (list, tuple)) else [sh]
    best = None
    for one in shells:
        z = one.end_z(x, y, front)
        if z is None:
            continue
        if best is None or (z > best if front else z < best):
            best = z
    return best


def side_patch(mb, sh, z0, z1, yb, yt, mat, off=0.006, nu=8, nv=3, both=True, sides=None):
    """側面に貼る。yb / yt = (z0 側, z1 側) の下辺・上辺の高さ。"""
    for s in (sides or ((1, -1) if both else (1,))):
        def fn(u, v, s=s):
            z = lerp(z0, z1, u)
            y = lerp(lerp(yb[0], yb[1], u), lerp(yt[0], yt[1], u), v)
            x = sh.side_x(z, y)
            if x is None:
                x = sh.w(z)
            return (s * (x + off), y, z)
        patch(mb, fn, nu, nv, mat, (s, 0, 0))


# =============================================================================
# 部品
# =============================================================================
def ax_box(mb, c, half, mat):
    mb.obox(c, ((1, 0, 0), (0, 1, 0), (0, 0, 1)), half, mat)


RIM = 0.67   # リムの大きさ（タイヤの半径に対する割合）


def wheel(mb, x, z, R, width, spokes=5, cy=None, inner=False):
    """タイヤとホイール。spokes = スポークの本数（0 なら鉄ホイール）。"""
    o = 1.0 if x > 0 else -1.0
    cy = R if cy is None else cy
    c = (x, cy, z)
    hw = width / 2.0
    r0 = RIM
    prof = [(-hw * 0.8, R * (r0 - 0.01)), (-hw, R * (r0 + 0.05)), (-hw * 1.02, R * 0.84), (-hw * 0.95, R * 0.94), (-hw * 0.75, R * 0.995),
            (-hw * 0.3, R), (hw * 0.3, R), (hw * 0.75, R * 0.995), (hw * 0.95, R * 0.94), (hw * 1.02, R * 0.84), (hw, R * (r0 + 0.05)), (hw * 0.8, R * (r0 - 0.01))]
    mb.lathe("x", c, [(o * t, r) for (t, r) in prof], ["tire"] * (len(prof) - 1), 28)
    if inner:
        return
    face = hw * 0.82
    rim = [(face, R * r0), (face + 0.004, R * (r0 - 0.03)), (face - 0.01, R * (r0 - 0.05)), (face - 0.06, R * (r0 - 0.07)), (face - 0.07, R * 0.2),
           (face - 0.03, R * 0.16), (face - 0.02, R * 0.08), (face - 0.015, 0.0)]
    mats = ["rim", "rim", "rim", "black", "rim", "rim", "rim"] if spokes else ["rim"] * 7
    mb.lathe("x", c, [(o * t, r) for (t, r) in rim], mats, 28)
    if spokes:
        for i in range(spokes):
            a = 2 * math.pi * i / spokes + 0.3
            for da in (-0.13, 0.13):
                aa = a + da
                rc = R * 0.37
                ca, sa = math.cos(aa), math.sin(aa)
                mb.obox((x + o * (face - 0.03), cy + rc * ca, z + rc * sa),
                        ((0, ca, sa), (0, -sa, ca), (1, 0, 0)), (R * 0.21, R * 0.045, 0.025), "rim")
    else:
        for i in range(8):   # 鉄ホイールの穴
            a = 2 * math.pi * i / 8
            mb.cyl("x", (x + o * (face - 0.055), cy + R * 0.4 * math.cos(a), z + R * 0.4 * math.sin(a)), R * 0.06, 0.012, "black", 10)
    nn = 5 if R < 0.4 else 8
    for i in range(nn):   # ナット
        a = 2 * math.pi * i / nn
        mb.cyl("x", (x + o * (face - 0.02), cy + R * 0.11 * math.cos(a), z + R * 0.11 * math.sin(a)), 0.012, 0.02, "trim", 6)
    mb.lathe("x", c, [(o * -hw * 0.8, R * r0), (o * -hw * 0.8, 0.0)], ["black"], 20)


def wheel_well(mb, z, R, cy, xin, xout):
    """ホイールハウスの内側（黒）。タイヤの奥が抜けて見えないように。"""
    n = 14
    arc = [(z + R * math.cos(math.pi * i / n), cy + R * math.sin(math.pi * i / n)) for i in range(n + 1)]
    for s in (-1, 1):
        pts = [(xin * s, y, zz) for (zz, y) in arc] + [(xout * s, y, zz) for (zz, y) in arc]
        faces = [(i, i + 1, n + 2 + i, n + 1 + i) for i in range(n)]
        mb._add(pts, faces, "black")
        # 奥の壁
        wall = [(xin * s, cy, z - R)] + [(xin * s, y, zz) for (zz, y) in arc[::-1]] + [(xin * s, cy, z + R)]
        mb._add(wall[1:], [tuple(range(len(wall) - 1))], "black")


def mirror(mb, sh, z, y, s, mat="paint", size=1.0):
    """ドアミラー。"""
    x = (sh.side_x(z, y) or sh.w(z)) * s
    ax_box(mb, (x + s * 0.05 * size, y + 0.01, z - 0.02), (0.05 * size, 0.02, 0.04), "black")
    hx = x + s * 0.16 * size
    ax_box(mb, (hx, y + 0.05 * size, z - 0.04), (0.11 * size, 0.065 * size, 0.06 * size), mat)
    ax_box(mb, (hx, y + 0.05 * size, z - 0.102 * size), (0.1 * size, 0.055 * size, 0.004), "glass")
    ax_box(mb, (hx + s * 0.06 * size, y + 0.03 * size, z - 0.01), (0.035, 0.008, 0.035), "amber")


def handle(mb, sh, z, y, mat="paint"):
    for s in (-1, 1):
        x = (sh.side_x(z, y) or sh.w(z)) * s
        ax_box(mb, (x + s * 0.012, y, z), (0.012, 0.018, 0.09), mat)
        ax_box(mb, (x + s * 0.003, y - 0.004, z), (0.006, 0.02, 0.07), "black")


def seam(mb, sh, z, y0, y1):
    """ドアの見切り線（細い黒線）。"""
    side_patch(mb, sh, z - 0.004, z + 0.004, (y0, y0), (y1, y1), "black", off=0.003, nu=1, nv=8)


def seam_h(mb, sh, z0, z1, y):
    side_patch(mb, sh, z0, z1, (y - 0.004, y - 0.004), (y + 0.004, y + 0.004), "black", off=0.003, nu=12, nv=1)


def plate(mb, sh, y, front=True, kei=False, w=0.33, h=0.165):
    z = end_z_multi(sh, 0.0, y, front)
    sg = 1.0 if front else -1.0
    mb.box((0, y, z + sg * 0.008), (w + 0.024, h + 0.024, 0.012), "black")
    mb.box((0, y, z + sg * 0.016), (w, h, 0.01), "kplate" if kei else "plate")


def wiper(mb, gh, z, x0, x1):
    y = gh.y0(z) + 0.035
    ax_box(mb, ((x0 + x1) / 2, y, z + 0.03), (abs(x1 - x0) / 2, 0.008, 0.012), "black")


# =============================================================================
# 車体の組み立て（v3）
# =============================================================================
def solid(mat):
    return lambda role, c, n: "black" if role in ("bot", "botc") else mat


def cut_arches(obj, arches, W):
    """車体を円柱でくり抜いて、ホイールハウスを作る。arches = [(z, 半径, 中心の高さ, 内側の x)]"""
    names = [m.name for m in obj.data.materials]
    if "TC_Black" not in names:
        obj.data.materials.append(bpy.data.materials["TC_Black"])
        names.append("TC_Black")
    bi = names.index("TC_Black")
    cb = MeshBuilder("cut", smooth=False)
    for (z, R, cy, xin) in arches:
        for s in (-1, 1):
            x0, x1 = s * xin, s * (W + 0.3)
            n = 32
            prof = [(z + R * math.cos(2 * math.pi * i / n), cy + R * math.sin(2 * math.pi * i / n)) for i in range(n)]
            cb.prism(prof, x0, x1, "black")
    co = cb.create(bpy.context.scene.collection, {"black": bpy.data.materials["TC_Black"]})
    co.data.materials.clear()
    for m in obj.data.materials:
        co.data.materials.append(m)
    for p in co.data.polygons:
        p.material_index = bi
    for m in list(obj.modifiers) + []:
        obj.modifiers.remove(m)
    md = obj.modifiers.new("Cut", "BOOLEAN")
    md.operation, md.object, md.solver = "DIFFERENCE", co, "EXACT"
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    obj.modifiers.remove(md)
    obj.data = me
    bpy.data.objects.remove(co, do_unlink=True)


class Car:
    """車体（くり抜く形）と、部品（窓・ライト・タイヤなど）をまとめて 1 つのモデルにする。"""

    def __init__(self, name, W, bevel=0.0, angle=30.0):
        self.name, self.W = name, W
        self.body = MeshBuilder(name + "_b", smooth_angle=angle)
        self.mb = MeshBuilder(name, bevel=bevel, smooth_angle=38.0)
        self.arches = []

    def create(self, collection, mats, parent=None):
        a = self.body.create(collection, mats)
        a.data.name = self.name + "_body"
        if self.arches:
            cut_arches(a, self.arches, self.W)
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(a.data)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        for f in bm.faces:
            f.smooth = True
        for e in bm.edges:
            if len(e.link_faces) == 2:
                same = e.link_faces[0].material_index == e.link_faces[1].material_index
                e.smooth = e.calc_face_angle(0.0) < math.radians(28 if same else 20)
        bm.to_mesh(a.data)
        bm.free()
        b = self.mb.create(collection, mats)
        for o in bpy.context.scene.objects:
            o.select_set(False)
        a.select_set(True)
        b.select_set(True)
        bpy.context.view_layer.objects.active = b
        bpy.ops.object.join()
        b.name = self.name
        if parent is not None:
            b.parent = parent
        return b


def rows(mb, fn, nu, nv, mat, out):
    patch(mb, fn, nu, nv, mat, out)


def glass_front(mb, sh, xb, xt, yb, yt, mat, off, front=True, arc=0.0, nu=14, nv=8):
    """前（後ろ）の窓。下の半幅 xb、上の半幅 xt。arc = 下辺の中央を下げる量。"""
    sg = 1.0 if front else -1.0

    def fn(u, v):
        t = 2 * u - 1
        x = t * lerp(xb, xt, v)
        y = lerp(yb + arc * t * t, yt - arc * 0.4 * t * t, v)
        z = end_z_multi(sh, x, y, front)
        k = 0
        while z is None and k < 60:
            x *= 0.985
            k += 1
            z = end_z_multi(sh, x, y, front)
        return (x, y + off * 0.5, (z if z is not None else 0.0) + sg * off)
    patch(mb, fn, nu, nv, mat, (0, 0, sg))


def glass_side(mb, sh, z0, z1, yb, yt, mat, off, sides=(1, -1), nu=14, nv=5, slant0=0.0, slant1=0.0):
    """横の窓。yb(z)・yt(z) = 下辺・上辺。slant = 上の角を前後へずらす量。"""
    for s in sides:
        def fn(u, v, s=s):
            z = lerp(z0 + slant0 * v, z1 + slant1 * v, u)
            y = lerp(yb(z), max(yt(z), yb(z) + 0.004), v)
            x = sh.side_x(z, y)
            return (s * ((x if x is not None else sh.w(z)) + off), y, z)
        patch(mb, fn, nu, nv, mat, (s, 0, 0))


def corner_patch(mb, sh, a0, a1, yb, yt, mat, off=0.006, nu=10, nv=3, front=True, depth=0.9, sides=(1, -1)):
    """車体の角にまたがるライトなど。a = 中央の前（後ろ）から外へ測った角度（度）。"""
    sg = 1.0 if front else -1.0
    zo = (sh.zf if front else sh.zr) - sg * depth
    for s in sides:
        def fn(u, v, s=s):
            a = math.radians(lerp(a0, a1, u))
            y = lerp(lerp(yb[0], yb[1], u), lerp(yt[0], yt[1], u), v)
            dx, dz = math.sin(a), math.cos(a) * sg
            lo, hi = 0.0, 2.6
            for _ in range(30):
                m = (lo + hi) / 2
                z = zo + dz * m
                if z <= sh.zf and z * sg <= (sh.zf if front else -sh.zr) and sh.inside(dx * m, y, max(z, sh.zr)):
                    lo = m
                else:
                    hi = m
            r = lo + off
            return (s * dx * r, y, zo + dz * r)
        am = math.radians((a0 + a1) / 2)
        patch(mb, fn, nu, nv, mat, (s * math.sin(am), 0, sg * math.cos(am)))


def top_line(mb, sh, x0, z0, x1, z1, w=0.008, mat="black", both=True):
    """ボンネットやトランクの上の見切り線。"""
    n = 12
    L = math.hypot(x1 - x0, z1 - z0)
    ux, uz = (z1 - z0) / L, -(x1 - x0) / L

    def ytop(x, z):
        r = sh.sec(z)[2]
        x = abs(x)
        best = None
        for (xa, ya), (xb_, yb_) in zip(r, r[1:]):
            if min(xa, xb_) - 1e-9 <= x <= max(xa, xb_) + 1e-9 and abs(xa - xb_) > 1e-9:
                y = lerp(ya, yb_, (x - xa) / (xb_ - xa))
                best = y if best is None or y > best else best
        return best if best is not None else sh.y1(z)
    for s in ((1, -1) if both else (1,)):
        def fn(u, v, s=s):
            x = lerp(x0, x1, u) + ux * w * (v - 0.5)
            z = lerp(z0, z1, u) + uz * w * (v - 0.5)
            return (s * x, ytop(x, z) + 0.0035, z)
        patch(mb, fn, n, 1, mat, (0, 1, 0))


def arch_lip(mb, sh, z, R, cy, mat="paint", w=0.03, out=0.008, a0=-8, a1=188, both=True):
    """ホイールアーチのふち。"""
    for s in (1, -1):
        def fn(u, v, s=s):
            a = math.radians(lerp(a0, a1, u))
            r = R - 0.004 + w * v
            zz, y = z + r * math.cos(a), cy + r * math.sin(a)
            y = max(y, sh.y0(zz) + 0.014)
            x = sh.side_x(zz, y)
            return (s * ((x if x is not None else sh.w(zz)) + (out if v < 0.7 else 0.002)), y, zz)
        patch(mb, fn, 22, 2, mat, (s, 0, 0))


def door_mirror(mb, sh, z, y, size=1.0, mat="paint"):
    """丸みのあるドアミラー。"""
    for s in (-1, 1):
        x = (sh.side_x(z, y) or sh.w(z)) * s
        ax_box(mb, (x + s * 0.045 * size, y + 0.012, z), (0.05 * size, 0.014, 0.03), "black")
        w, h, d = 0.1 * size, 0.062 * size, 0.055 * size
        hx = x + s * 0.17 * size
        pts, n = [], 14
        secs = [(-d * 0.9, 1.0), (-d * 0.3, 1.0), (d * 0.5, 0.86), (d, 0.5)]
        for (dz, k) in secs:
            for i in range(n):
                a = 2 * math.pi * i / n
                ca, sa = math.cos(a), math.sin(a)
                e = lambda q: math.copysign(abs(q) ** 0.55, q)
                pts.append((hx + w * k * e(ca), y + 0.06 * size + h * k * e(sa), z + dz))
        faces = [(i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j) for i in range(len(secs) - 1) for j in range(n)]
        faces += [tuple(range(n)), tuple(range((len(secs) - 1) * n, len(secs) * n))]
        mb._add(pts, faces, [mat] * (len(faces) - 2) + ["glass", mat])
        ax_box(mb, (hx + s * w * 0.55, y + 0.045 * size, z + d * 0.82), (w * 0.35, 0.007, 0.012), "amber")


def grip(mb, sh, z, y, mat="paint"):
    """ドアハンドル（くぼみと取っ手）。"""
    for s in (-1, 1):
        x = (sh.side_x(z, y) or sh.w(z)) * s
        ax_box(mb, (x + s * 0.001, y, z), (0.003, 0.024, 0.075), "black")
        ax_box(mb, (x + s * 0.014, y + 0.004, z), (0.008, 0.011, 0.092), mat)


def tail_lamp(mb, x, y0, y1, zr, w):
    """縦長のテールランプ（箱型の車の後ろの柱）。"""
    for s in (-1, 1):
        ax_box(mb, (s * x, (y0 + y1) / 2, zr + 0.01), (w, (y1 - y0) / 2, 0.03), "redlens")
        h = y1 - y0
        ax_box(mb, (s * x, y0 + h * 0.3, zr - 0.022), (w * 0.62, h * 0.2, 0.004), "tail")
        ax_box(mb, (s * x, y0 + h * 0.66, zr - 0.022), (w * 0.62, h * 0.09, 0.004), "amber")
        ax_box(mb, (s * x, y0 + h * 0.86, zr - 0.022), (w * 0.62, h * 0.07, 0.004), "plate")


def car_body(name, W, zr, zf, belt, roof, wheels, R, sill=0.24, plan=(0.42, 0.3), wT=0.075, wheel_w=0.2, tum=0.13, rt=0.05,
             groof=0.13, spokes=5, nose_up=0.16, tail_up=0.14, exp=2.6, gh_z=None, lip="paint", crown=0.022):
    """乗用車の共通：下の車体 + キャビン + タイヤ。返り値 (Car, body, cabin)"""
    car = Car(name, W)
    top = curve(belt)
    bot = curve([(zr, sill + tail_up), (zr + 0.1, sill + 0.05), (zr + 0.35, sill), (zf - 0.4, sill - 0.01), (zf - 0.1, sill + 0.03), (zf, sill + nose_up)])
    wf = plan_w(W, zr, zf, plan[0], plan[1], exp)
    body = Shell(zr, zf, bot, top, wf, wf, rt=rt, crown=crown, step=0.09,
                 dense=[(zf - plan[0], zf, 0.03), (zf - 0.08, zf, 0.012), (zr, zr + plan[1], 0.03), (zr, zr + 0.06, 0.012)], prof=BODY_PROF)
    body.build(car.body, solid("paint"), "paint", "paint")
    g0, g1 = gh_z
    rf = curve(roof)
    gh = Shell(g0, g1, lambda z: top(z) - 0.03, rf, lambda z: min(wf(z), W) - wT, lambda z: min(wf(z), W) - wT - tum * min(1.0, max(0.05, (rf(z) - top(z)) / 0.45)),
               rb=0.004, rt=groof, bulge=0.012, crown=0.028, step=0.06, dense=[(g0, g0 + 0.2, 0.02), (g1 - 0.15, g1, 0.02)])
    gh.build(car.mb, solid("paint"), "paint", "paint")
    for z in wheels:
        car.arches.append((z, R + 0.055, R + 0.005, W - wheel_w - 0.1))
        arch_lip(car.mb, body, z, R + 0.055, R + 0.005, lip, w=0.03 if lip == "paint" else 0.05)
        for s in (-1, 1):
            wheel(car.mb, s * (W - wheel_w / 2 - 0.018), z, R, wheel_w, spokes=spokes)
        ax_box(car.mb, (0, R, z), (W - wheel_w, 0.045, 0.045), "black")
    # すその黒い部分（サイドシル）
    side_patch(car.mb, body, wheels[1] + R + 0.09, wheels[0] - R - 0.09, (sill + 0.015, sill + 0.015), (sill + 0.05, sill + 0.05), "plastic", off=0.004, nu=10, nv=1)
    return car, body, gh


def windows(mb, body, gh, cuts, zA, zC, roofgap=0.085, belt_up=0.022, slantC=0.0, mold=None):
    """横の窓：黒いふち + ガラス。cuts = 柱の位置。zA = 前の端、zC = 後ろの端。"""
    yb = lambda z: body.y1(z) + belt_up
    yt = lambda z: gh.y1(z) - roofgap
    glass_side(mb, gh, zC - 0.03, zA + 0.03, lambda z: yb(z) - 0.02, lambda z: yt(z) + 0.02, "black", 0.004, nu=26, slant0=slantC)
    edges = [zC] + sorted(cuts) + [zA]
    for i, (a, b) in enumerate(zip(edges, edges[1:])):
        glass_side(mb, gh, a + (0.0 if i == 0 else 0.03), b - (0.0 if i == len(edges) - 2 else 0.03), yb, yt, "glass", 0.008, nu=12, slant0=slantC if i == 0 else 0.0)
    if mold:
        glass_side(mb, gh, zC - 0.03, zA + 0.03, lambda z: yb(z) - 0.034, lambda z: yb(z) - 0.018, mold, 0.009, nu=26, nv=1)


def screen(mb, gh, xb, xt, yb, yt, front=True, arc=0.02):
    glass_front(mb, gh, xb + 0.03, xt + 0.03, yb - 0.025, yt + 0.022, "black", 0.004, front, arc)
    glass_front(mb, gh, xb, xt, yb, yt, "glass", 0.008, front, arc)


def face_common(mb, body, y_plate, kei=False, plate_mat=None):
    plate(mb, body, y_plate, True, kei=kei)


def sedan(name, taxi=False):
    W = 0.9
    if taxi:      # 背の高いタクシー
        belt = [(-2.2, 0.62), (-2.17, 0.9), (-2.05, 1.03), (-1.7, 1.045), (0.95, 1.03), (1.3, 1.0), (1.8, 0.93), (2.1, 0.85), (2.17, 0.74), (2.2, 0.55)]
        roof = [(-2.08, 1.04), (-2.0, 1.34), (-1.85, 1.58), (-1.5, 1.665), (-0.6, 1.7), (0.2, 1.68), (0.5, 1.58), (0.85, 1.32), (1.2, 1.0)]
        car, b, g = car_body(name, W, -2.2, 2.2, belt, roof, (1.36, -1.36), 0.32, sill=0.23, gh_z=(-2.08, 1.2), plan=(0.42, 0.26), spokes=0, groof=0.12)
        mb = car.mb
        windows(mb, b, g, [-0.42, -1.35], 0.86, -1.86, slantC=0.03, roofgap=0.1)
        screen(mb, g, 0.66, 0.56, 1.09, 1.57)
        screen(mb, g, 0.62, 0.55, 1.12, 1.52, False)
        dz = (1.02, -0.36, -1.0)
        corner_patch(mb, b, 26, 60, (0.7, 0.74), (0.85, 0.87), "housing", nu=10, nv=3)
        corner_patch(mb, b, 31, 45, (0.73, 0.745), (0.82, 0.825), "head", off=0.011, nu=6, nv=2)
        corner_patch(mb, b, 48, 57, (0.75, 0.76), (0.83, 0.84), "amber", off=0.011, nu=4, nv=1)
        front_patch(mb, b, 0.0, 0.5, (0.72, 0.72), (0.79, 0.79), "black", off=0.005, nu=6, nv=1)
        front_patch(mb, b, 0.0, 0.5, (0.745, 0.745), (0.765, 0.765), "trim", off=0.01, nu=6, nv=1)
        front_patch(mb, b, 0.0, 0.62, (0.34, 0.34), (0.48, 0.48), "black", off=0.005, nu=8, nv=2)
        plate(mb, b, 0.58, True)
        corner_patch(mb, b, 34, 62, (0.84, 0.84), (1.0, 1.0), "redlens", front=False)
        corner_patch(mb, b, 37, 57, (0.86, 0.86), (0.92, 0.92), "tail", off=0.011, front=False, nv=1)
        corner_patch(mb, b, 40, 57, (0.95, 0.95), (0.985, 0.985), "amber", off=0.011, front=False, nv=1)
        plate(mb, b, 0.78, False)
        front_patch(mb, b, 0.0, 0.7, (0.4, 0.4), (0.48, 0.48), "plastic", off=0.005, nu=8, nv=1, front=False)
        mb.box((0, 1.735, -0.1), (0.2, 0.05, 0.24), "black")
        for (yy, ww) in ((1.79, 0.26), (1.84, 0.23), (1.88, 0.17)):
            mb.box((0, yy, -0.1), (ww * 1.3, 0.052, 0.11), "taxi")
        side_patch(mb, b, -0.96, 0.98, (0.62, 0.62), (0.7, 0.7), "plate", off=0.004, nu=14, nv=1)
        mz, my = 0.92, 1.06
    else:
        belt = [(-2.36, 0.6), (-2.335, 0.86), (-2.26, 0.985), (-1.9, 1.015), (-1.3, 1.01), (0.2, 0.975), (0.98, 0.955), (1.4, 0.92), (1.9, 0.845), (2.2, 0.765), (2.31, 0.69), (2.36, 0.52)]
        roof = [(-1.95, 1.0), (-1.62, 1.14), (-1.2, 1.32), (-0.75, 1.415), (-0.2, 1.44), (0.12, 1.42), (0.45, 1.3), (0.8, 1.115), (1.12, 0.93)]
        car, b, g = car_body(name, W, -2.36, 2.36, belt, roof, (1.42, -1.38), 0.335, sill=0.2, gh_z=(-1.95, 1.12), plan=(0.55, 0.4), wheel_w=0.215, groof=0.14, tum=0.2)
        mb = car.mb
        windows(mb, b, g, [-0.3], 0.78, -1.42, roofgap=0.078, mold="trim")
        screen(mb, g, 0.7, 0.53, 1.0, 1.375)
        screen(mb, g, 0.64, 0.53, 1.075, 1.36, False)
        dz = (0.98, -0.25, -1.02)
        # 薄いヘッドライトと、下が広いグリル
        corner_patch(mb, b, 20, 52, (0.625, 0.685), (0.7, 0.755), "housing", nu=12, nv=3)
        corner_patch(mb, b, 21, 49, (0.688, 0.735), (0.7, 0.748), "head", off=0.011, nu=12, nv=1)
        corner_patch(mb, b, 25, 32, (0.645, 0.66), (0.68, 0.695), "head", off=0.011, nu=4, nv=1)
        corner_patch(mb, b, 34, 41, (0.66, 0.675), (0.695, 0.71), "head", off=0.011, nu=4, nv=1)
        front_patch(mb, b, 0.0, 0.42, (0.4, 0.44), (0.64, 0.63), "black", off=0.005, nu=8, nv=3)
        for y in frange2(0.43, 0.61, 0.036):
            front_patch(mb, b, 0.0, 0.39, (y, y), (y + 0.009, y + 0.009), "trim", off=0.01, nu=6, nv=1)
        front_patch(mb, b, 0.0, 0.62, (0.27, 0.27), (0.36, 0.36), "black", off=0.005, nu=8, nv=1)
        corner_patch(mb, b, 34, 50, (0.36, 0.37), (0.45, 0.46), "black", nu=6, nv=2)
        corner_patch(mb, b, 38, 46, (0.39, 0.395), (0.42, 0.425), "head", off=0.011, nu=4, nv=1)
        plate(mb, b, 0.47, True)
        corner_patch(mb, b, 22, 56, (0.8, 0.79), (0.9, 0.93), "redlens", front=False, nu=12)
        corner_patch(mb, b, 25, 54, (0.865, 0.88), (0.885, 0.9), "tail", off=0.011, front=False, nu=12, nv=1)
        corner_patch(mb, b, 34, 50, (0.815, 0.815), (0.84, 0.84), "amber", off=0.011, front=False, nu=6, nv=1)
        front_patch(mb, b, 0.0, 0.36, (0.845, 0.845), (0.87, 0.87), "redlens", off=0.007, nu=6, nv=1, front=False)
        plate(mb, b, 0.68, False)
        front_patch(mb, b, 0.0, 0.72, (0.36, 0.36), (0.44, 0.44), "plastic", off=0.005, nu=8, nv=1, front=False)
        for s in (-1, 1):
            mb.cyl("z", (s * 0.52, 0.3, -2.27), 0.032, 0.16, "trim", 14)
        mz, my = 0.8, 0.985
    for z in dz[:2]:
        seam(mb, b, z, 0.27, b.y1(z) - 0.012)
    seam(mb, b, dz[2] + 0.02, 0.62, b.y1(dz[2]) - 0.012)
    grip(mb, b, dz[1] + 0.2, 0.855 if not taxi else 0.92)
    grip(mb, b, dz[2] + 0.2, 0.86 if not taxi else 0.92)
    door_mirror(mb, b, mz, my - 0.02)
    top_line(mb, b, 0.7, 1.1, 0.6, 2.05)
    front_patch(mb, b, 0.0, 0.6, (b.y1(b.zf - 0.05) - 0.03,) * 2, (b.y1(b.zf - 0.05) - 0.024,) * 2, "black", off=0.003, nu=8, nv=1)
    wiper(mb, g, g.zf - 0.06, -0.6, -0.02)
    wiper(mb, g, g.zf - 0.06, 0.05, 0.6)
    return car


def compact(name):
    W = 0.85
    belt = [(-1.98, 0.6), (-1.96, 0.9), (-1.9, 0.99), (-1.4, 1.015), (0.9, 0.97), (1.3, 0.93), (1.65, 0.85), (1.86, 0.76), (1.95, 0.68), (1.98, 0.52)]
    roof = [(-1.9, 0.98), (-1.82, 1.2), (-1.66, 1.42), (-1.4, 1.485), (-0.6, 1.52), (0.0, 1.505), (0.3, 1.41), (0.7, 1.18), (1.08, 0.94)]
    car, b, g = car_body(name, W, -1.98, 1.98, belt, roof, (1.24, -1.24), 0.305, sill=0.21, gh_z=(-1.9, 1.08), plan=(0.5, 0.34), wheel_w=0.19, groof=0.13, tum=0.17)
    mb = car.mb
    windows(mb, b, g, [-0.28, -1.12], 0.74, -1.55, roofgap=0.085)
    screen(mb, g, 0.64, 0.52, 1.0, 1.43)
    screen(mb, g, 0.58, 0.5, 1.12, 1.4, False)
    corner_patch(mb, b, 22, 55, (0.62, 0.68), (0.77, 0.83), "housing", nu=12, nv=3)
    corner_patch(mb, b, 27, 38, (0.66, 0.68), (0.74, 0.765), "head", off=0.011, nu=6, nv=2)
    corner_patch(mb, b, 23, 53, (0.622, 0.68), (0.637, 0.695), "head", off=0.011, nu=10, nv=1)
    corner_patch(mb, b, 43, 52, (0.72, 0.74), (0.76, 0.785), "amber", off=0.011, nu=4, nv=1)
    front_patch(mb, b, 0.0, 0.4, (0.64, 0.64), (0.69, 0.69), "black", off=0.005, nu=6, nv=1)
    front_patch(mb, b, 0.0, 0.56, (0.3, 0.33), (0.47, 0.45), "black", off=0.005, nu=8, nv=2)
    for y in (0.35, 0.4):
        front_patch(mb, b, 0.0, 0.5, (y, y), (y + 0.01, y + 0.01), "plastic", off=0.01, nu=6, nv=1)
    plate(mb, b, 0.54, True)
    corner_patch(mb, b, 34, 60, (0.8, 0.8), (0.97, 0.98), "redlens", front=False)
    corner_patch(mb, b, 37, 57, (0.9, 0.9), (0.945, 0.945), "tail", off=0.011, front=False, nv=1)
    corner_patch(mb, b, 40, 56, (0.825, 0.825), (0.86, 0.86), "amber", off=0.011, front=False, nv=1)
    plate(mb, b, 0.76, False)
    front_patch(mb, b, 0.0, 0.66, (0.36, 0.36), (0.5, 0.5), "plastic", off=0.005, nu=8, nv=2, front=False)
    for z in (0.93, -0.24):
        seam(mb, b, z, 0.27, b.y1(z) - 0.012)
    seam(mb, b, -0.94, 0.6, b.y1(-0.94) - 0.012)
    grip(mb, b, -0.05, 0.86)
    grip(mb, b, -0.75, 0.87)
    door_mirror(mb, b, 0.78, 0.97, size=0.95)
    top_line(mb, b, 0.66, 1.05, 0.56, 1.72)
    mb.prism([(-1.45, 1.49), (-1.8, 1.45), (-1.8, 1.43), (-1.5, 1.4)], -0.53, 0.53, "paint")   # 屋根の後ろの羽
    wiper(mb, g, g.zf - 0.06, -0.55, -0.02)
    wiper(mb, g, g.zf - 0.06, 0.05, 0.55)
    return car


def kei(name):
    W = 0.7375
    belt = [(-1.695, 0.6), (-1.685, 0.9), (-1.65, 0.97), (-1.2, 0.99), (0.8, 0.98), (1.15, 0.965), (1.45, 0.915), (1.6, 0.85), (1.67, 0.74), (1.695, 0.55)]
    roof = [(-1.655, 0.97), (-1.62, 1.35), (-1.56, 1.62), (-1.4, 1.715), (-0.5, 1.75), (0.35, 1.735), (0.6, 1.66), (0.88, 1.38), (1.2, 0.95)]
    car, b, g = car_body(name, W, -1.695, 1.695, belt, roof, (1.17, -1.17), 0.275, sill=0.2, gh_z=(-1.655, 1.2), plan=(0.3, 0.18), wheel_w=0.155, groof=0.1, tum=0.1, wT=0.05, exp=3.0)
    mb = car.mb
    windows(mb, b, g, [-0.12, -1.02], 0.92, -1.44, roofgap=0.09, slantC=0.02)
    screen(mb, g, 0.6, 0.54, 1.02, 1.64)
    screen(mb, g, 0.54, 0.5, 1.06, 1.58, False)
    corner_patch(mb, b, 28, 48, (0.68, 0.7), (0.86, 0.87), "housing", nu=8, nv=4, depth=0.7)
    corner_patch(mb, b, 31, 41, (0.71, 0.715), (0.83, 0.835), "head", off=0.011, nu=6, nv=3, depth=0.7)
    corner_patch(mb, b, 43, 47.5, (0.72, 0.72), (0.84, 0.845), "amber", off=0.011, nu=3, nv=2, depth=0.7)
    front_patch(mb, b, 0.0, 0.34, (0.71, 0.71), (0.8, 0.8), "black", off=0.005, nu=6, nv=1)
    front_patch(mb, b, 0.0, 0.33, (0.745, 0.745), (0.765, 0.765), "trim", off=0.01, nu=6, nv=1)
    front_patch(mb, b, 0.0, 0.5, (0.3, 0.3), (0.42, 0.42), "black", off=0.005, nu=6, nv=2)
    plate(mb, b, 0.55, True, kei=True)
    tail_lamp(mb, 0.61, 1.0, 1.44, -1.63, 0.04)
    plate(mb, b, 0.74, False, kei=True)
    front_patch(mb, b, 0.0, 0.62, (0.32, 0.32), (0.44, 0.44), "plastic", off=0.005, nu=8, nv=1, front=False)
    for z in (0.92, -0.08):
        seam(mb, b, z, 0.26, b.y1(z) - 0.012)
    seam(mb, b, -0.98, 0.6, b.y1(-0.98) - 0.012)
    seam_h(mb, b, -1.6, -0.98, 0.9)
    grip(mb, b, 0.1, 0.86)
    grip(mb, b, -0.28, 0.86)
    door_mirror(mb, b, 0.98, 0.99, size=0.88)
    top_line(mb, b, 0.58, 1.18, 0.54, 1.5)
    wiper(mb, g, g.zf - 0.05, -0.5, -0.02)
    wiper(mb, g, g.zf - 0.05, 0.04, 0.5)
    return car


def kei_van(name):
    """軽バン（配達などの四角い車）。"""
    W = 0.7375
    belt = [(-1.695, 0.6), (-1.688, 0.96), (-1.66, 1.02), (-1.2, 1.03), (0.9, 1.03), (1.25, 1.01), (1.45, 0.96), (1.6, 0.89), (1.675, 0.77), (1.695, 0.55)]
    roof = [(-1.665, 1.02), (-1.64, 1.5), (-1.6, 1.78), (-1.45, 1.86), (0.4, 1.885), (0.72, 1.86), (0.92, 1.72), (1.15, 1.4), (1.42, 0.98)]
    car, b, g = car_body(name, W, -1.695, 1.695, belt, roof, (1.13, -1.15), 0.27, sill=0.22, gh_z=(-1.665, 1.42), plan=(0.26, 0.12), wheel_w=0.15, groof=0.085, tum=0.07, wT=0.04, exp=3.2, spokes=0, lip="plastic")
    mb = car.mb
    windows(mb, b, g, [0.12, -0.72], 1.1, -1.42, roofgap=0.12)
    screen(mb, g, 0.62, 0.56, 1.08, 1.76)
    screen(mb, g, 0.55, 0.53, 1.12, 1.68, False)
    corner_patch(mb, b, 32, 48, (0.72, 0.72), (0.9, 0.89), "housing", nu=8, nv=4, depth=0.7)
    corner_patch(mb, b, 34, 43, (0.75, 0.75), (0.87, 0.865), "head", off=0.011, nu=6, nv=3, depth=0.7)
    corner_patch(mb, b, 44.5, 47.5, (0.75, 0.75), (0.87, 0.865), "amber", off=0.011, nu=3, nv=2, depth=0.7)
    front_patch(mb, b, 0.0, 0.4, (0.8, 0.8), (0.86, 0.86), "black", off=0.005, nu=6, nv=1)
    front_patch(mb, b, 0.0, 0.62, (0.26, 0.26), (0.5, 0.5), "plastic", off=0.006, nu=8, nv=2)
    plate(mb, b, 0.6, True, kei=True)
    tail_lamp(mb, 0.65, 0.62, 0.98, -1.68, 0.045)
    plate(mb, b, 0.78, False, kei=True)
    front_patch(mb, b, 0.0, 0.66, (0.3, 0.3), (0.5, 0.5), "plastic", off=0.006, nu=8, nv=1, front=False)
    seam(mb, b, 1.02, 0.6, b.y1(1.0) - 0.012)
    seam(mb, b, 0.16, 0.28, b.y1(0.16) - 0.012)
    seam(mb, b, -0.7, 0.28, b.y1(-0.7) - 0.012)
    seam_h(mb, b, -1.6, -0.7, 0.93)
    grip(mb, b, 0.32, 0.9, "black")
    grip(mb, b, 0.0, 0.9, "black")
    door_mirror(mb, b, 1.18, 1.03, size=0.88, mat="plastic")
    wiper(mb, g, g.zf - 0.05, -0.5, -0.02)
    wiper(mb, g, g.zf - 0.05, 0.04, 0.5)
    return car


def kei_truck(name):
    """軽トラ：キャブ + あおりのある荷台。"""
    W = 0.7375
    belt = [(0.48, 1.0), (0.9, 1.0), (1.3, 0.985), (1.5, 0.94), (1.63, 0.86), (1.68, 0.74), (1.695, 0.55)]
    roof = [(0.5, 1.0), (0.52, 1.6), (0.57, 1.72), (0.7, 1.765), (0.98, 1.755), (1.08, 1.68), (1.28, 1.35), (1.48, 0.95)]
    car = Car(name, W)
    mb = car.mb
    top = curve(belt)
    wf = plan_w(W, 0.48, 1.695, 0.24, 0.03, 3.2)
    b = Shell(0.48, 1.695, curve([(0.48, 0.3), (1.4, 0.26), (1.66, 0.3), (1.695, 0.4)]), top, wf, wf, rt=0.045, crown=0.015, step=0.07,
              dense=[(1.45, 1.695, 0.03), (1.62, 1.695, 0.012)], prof=BODY_PROF)
    b.build(car.body, solid("paint"), "paint", "paint")
    rf = curve(roof)
    g = Shell(0.5, 1.48, lambda z: top(z) - 0.03, rf, lambda z: wf(z) - 0.035, lambda z: wf(z) - 0.035 - 0.07, rb=0.004, rt=0.075, bulge=0.008, crown=0.02, step=0.05)
    g.build(mb, solid("paint"), "paint", "paint")
    glass_side(mb, g, 0.63, 1.31, lambda z: top(z) + 0.0, lambda z: rf(z) - 0.09, "black", 0.004)
    glass_side(mb, g, 0.66, 1.28, lambda z: top(z) + 0.022, lambda z: rf(z) - 0.11, "glass", 0.008)
    screen(mb, g, 0.62, 0.56, 1.06, 1.66)
    screen(mb, g, 0.5, 0.5, 1.12, 1.6, False, arc=0)
    corner_patch(mb, b, 32, 48, (0.68, 0.68), (0.84, 0.835), "housing", nu=8, nv=4, depth=0.7)
    corner_patch(mb, b, 34, 43, (0.71, 0.71), (0.81, 0.805), "head", off=0.011, nu=6, nv=3, depth=0.7)
    corner_patch(mb, b, 44.5, 47.5, (0.71, 0.71), (0.81, 0.805), "amber", off=0.011, nu=3, nv=2, depth=0.7)
    front_patch(mb, b, 0.0, 0.42, (0.76, 0.76), (0.81, 0.81), "black", off=0.005, nu=6, nv=1)
    front_patch(mb, b, 0.0, 0.62, (0.3, 0.3), (0.48, 0.48), "plastic", off=0.006, nu=8, nv=2)
    plate(mb, b, 0.58, True, kei=True)
    seam(mb, b, 0.62, 0.36, top(0.62) - 0.012)
    grip(mb, b, 0.8, 0.88, "black")
    door_mirror(mb, b, 1.24, 1.0, size=0.85, mat="plastic")
    R = 0.265
    car.arches.append((1.12, R + 0.05, R, W - 0.26))
    arch_lip(mb, b, 1.12, R + 0.05, R, "plastic", w=0.04)
    # 荷台
    mb.box((0, 0.66, -0.63), (1.4, 0.05, 2.06), "black")
    for s in (-1, 1):
        mb.box((s * 0.36, 0.52, -0.5), (0.07, 0.16, 2.4), "black")
        mb.box((s * 0.715, 0.82, -0.63), (0.035, 0.3, 2.06), "paint")
        mb.box((s * 0.737, 0.95, -0.63), (0.014, 0.035, 2.06), "paint")
        mb.box((s * 0.737, 0.70, -0.63), (0.014, 0.035, 2.06), "paint")
        for z in (-1.3, -0.63, 0.04):
            mb.box((s * 0.738, 0.82, z), (0.012, 0.22, 0.03), "paint")
        for z in (-1.6, 0.33):
            mb.box((s * 0.742, 0.86, z), (0.02, 0.06, 0.05), "trim")
        ax_box(mb, (s * 0.6, 0.55, -1.655), (0.09, 0.045, 0.02), "redlens")
        ax_box(mb, (s * 0.565, 0.55, -1.678), (0.04, 0.032, 0.003), "tail")
        ax_box(mb, (s * 0.655, 0.55, -1.678), (0.025, 0.032, 0.003), "amber")
        mb.prism([(-1.48, 0.62), (-1.48, 0.44), (-1.45, 0.62)], s * 0.55, s * 0.72, "plastic")
        mb.cyl("y", (s * 0.6, 1.36, 0.43), 0.018, 0.8, "black", 10)   # 鳥居
    mb.box((0, 0.82, -1.655), (1.44, 0.3, 0.035), "paint")
    mb.box((0, 0.95, -1.677), (1.44, 0.035, 0.012), "paint")
    mb.box((0, 0.82, 0.4), (1.44, 0.3, 0.035), "paint")
    mb.box((0, 1.75, 0.43), (1.24, 0.04, 0.04), "black")
    mb.box((0, 1.35, 0.43), (1.2, 0.03, 0.03), "black")
    mb.box((0, 0.56, -1.665), (0.36, 0.18, 0.02), "kplate")
    mb.box((0, 0.46, -1.62), (1.3, 0.06, 0.05), "black")
    for z in (1.12, -0.95):
        for s in (-1, 1):
            wheel(mb, s * (W - 0.09), z, R, 0.15, spokes=0)
        mb.box((0, R, z), (1.2, 0.07, 0.07), "black")
    wiper(mb, g, 1.43, -0.5, -0.02)
    wiper(mb, g, 1.43, 0.04, 0.5)
    return car


def minivan(name):
    W = 0.925
    belt = [(-2.42, 0.62), (-2.41, 0.98), (-2.36, 1.05), (-1.9, 1.07), (1.0, 1.05), (1.5, 1.03), (1.9, 0.975), (2.2, 0.9), (2.36, 0.8), (2.42, 0.56)]
    roof = [(-2.37, 1.05), (-2.32, 1.45), (-2.2, 1.76), (-1.95, 1.84), (-1.0, 1.885), (0.3, 1.875), (0.65, 1.79), (1.05, 1.5), (1.62, 1.0)]
    car, b, g = car_body(name, W, -2.42, 2.42, belt, roof, (1.5, -1.42), 0.345, sill=0.21, gh_z=(-2.37, 1.62), plan=(0.44, 0.24), wheel_w=0.215, groof=0.13, tum=0.14, wT=0.06, exp=2.9, spokes=6)
    mb = car.mb
    windows(mb, b, g, [0.42, -0.78], 1.22, -2.0, roofgap=0.11, mold="trim")
    screen(mb, g, 0.74, 0.62, 1.1, 1.78)
    screen(mb, g, 0.66, 0.6, 1.2, 1.7, False)
    # 大きなグリルと、細い上下 2 段のライト
    corner_patch(mb, b, 24, 50, (0.8, 0.84), (0.9, 0.93), "housing", nu=12, nv=2)
    corner_patch(mb, b, 25, 48, (0.875, 0.9), (0.89, 0.918), "head", off=0.011, nu=12, nv=1)
    corner_patch(mb, b, 27, 41, (0.82, 0.84), (0.85, 0.868), "head", off=0.011, nu=8, nv=1)
    front_patch(mb, b, 0.0, 0.56, (0.4, 0.46), (0.82, 0.8), "black", off=0.005, nu=8, nv=3)
    for y in frange2(0.46, 0.78, 0.055):
        front_patch(mb, b, 0.0, 0.53, (y, y), (y + 0.016, y + 0.016), "trim", off=0.01, nu=8, nv=1)
    front_patch(mb, b, 0.0, 0.58, (0.82, 0.8), (0.85, 0.83), "trim", off=0.01, nu=8, nv=1)
    corner_patch(mb, b, 35, 47, (0.42, 0.42), (0.62, 0.62), "black", nu=5, nv=2)
    corner_patch(mb, b, 38, 44, (0.46, 0.46), (0.58, 0.58), "head", off=0.011, nu=3, nv=2)
    front_patch(mb, b, 0.0, 0.7, (0.26, 0.26), (0.34, 0.34), "plastic", off=0.005, nu=8, nv=1)
    plate(mb, b, 0.42, True)
    tail_lamp(mb, 0.765, 1.12, 1.56, -2.275, 0.045)
    corner_patch(mb, b, 38, 58, (0.92, 0.92), (1.02, 1.02), "redlens", front=False)
    front_patch(mb, b, 0.0, 0.6, (0.95, 0.95), (0.99, 0.99), "trim", off=0.007, nu=8, nv=1, front=False)
    plate(mb, b, 0.82, False)
    front_patch(mb, b, 0.0, 0.8, (0.34, 0.34), (0.46, 0.46), "plastic", off=0.005, nu=8, nv=1, front=False)
    for z in (1.02, 0.42, -0.84):
        seam(mb, b, z, 0.28, b.y1(z) - 0.012)
    seam_h(mb, b, -2.25, -0.84, 0.97)
    grip(mb, b, 0.58, 0.93)
    grip(mb, b, 0.26, 0.93)
    door_mirror(mb, b, 1.26, 1.06)
    top_line(mb, b, 0.74, 1.6, 0.66, 2.2)
    wiper(mb, g, g.zf - 0.08, -0.62, -0.02)
    wiper(mb, g, g.zf - 0.08, 0.05, 0.62)
    mb.prism([(-1.95, 1.845), (-2.27, 1.8), (-2.27, 1.775), (-1.95, 1.77)], -0.6, 0.6, "paint")
    return car


def van_cargo(name):
    """商用バン（鼻の短い、四角い箱の車）。"""
    W = 0.86
    belt = [(-2.35, 0.62), (-2.342, 1.06), (-2.31, 1.12), (-1.9, 1.13), (1.4, 1.13), (1.8, 1.09), (2.1, 1.0), (2.27, 0.88), (2.335, 0.74), (2.35, 0.55)]
    roof = [(-2.32, 1.12), (-2.29, 1.6), (-2.24, 1.9), (-2.05, 1.965), (0.9, 1.985), (1.2, 1.94), (1.42, 1.78), (1.7, 1.45), (2.02, 1.02)]
    car, b, g = car_body(name, W, -2.35, 2.35, belt, roof, (1.5, -1.15), 0.32, sill=0.24, gh_z=(-2.32, 2.02), plan=(0.32, 0.12), wheel_w=0.19, groof=0.1, tum=0.08, wT=0.04, exp=3.2, spokes=0, lip="paint")
    mb = car.mb
    windows(mb, b, g, [0.75, -0.55], 1.66, -2.0, roofgap=0.14)
    screen(mb, g, 0.72, 0.63, 1.17, 1.86)
    screen(mb, g, 0.62, 0.6, 1.2, 1.78, False)
    corner_patch(mb, b, 30, 50, (0.7, 0.73), (0.92, 0.94), "housing", nu=8, nv=4)
    corner_patch(mb, b, 32, 42, (0.74, 0.75), (0.88, 0.89), "head", off=0.011, nu=6, nv=3)
    corner_patch(mb, b, 44.5, 49, (0.76, 0.77), (0.9, 0.905), "amber", off=0.011, nu=3, nv=2)
    front_patch(mb, b, 0.0, 0.52, (0.72, 0.72), (0.88, 0.88), "black", off=0.005, nu=8, nv=2)
    for y in (0.76, 0.82):
        front_patch(mb, b, 0.0, 0.5, (y, y), (y + 0.018, y + 0.018), "plastic", off=0.012, nu=6, nv=1)
    front_patch(mb, b, 0.0, 0.76, (0.28, 0.28), (0.56, 0.56), "plastic", off=0.006, nu=8, nv=3)
    corner_patch(mb, b, 42, 62, (0.3, 0.3), (0.56, 0.56), "plastic", nu=8, nv=2)
    plate(mb, b, 0.46, True)
    tail_lamp(mb, 0.775, 0.72, 1.12, -2.335, 0.05)
    plate(mb, b, 0.86, False)
    front_patch(mb, b, 0.0, 0.78, (0.34, 0.34), (0.56, 0.56), "plastic", off=0.006, nu=8, nv=1, front=False)
    seam(mb, b, 1.0, 0.32, b.y1(1.0) - 0.012)
    seam(mb, b, 0.72, 0.32, b.y1(0.72) - 0.012)
    seam(mb, b, -0.55, 0.32, b.y1(-0.55) - 0.012)
    seam_h(mb, b, -2.2, -0.55, 1.0)
    grip(mb, b, 0.9, 0.98, "black")
    grip(mb, b, 0.55, 0.98, "black")
    door_mirror(mb, b, 1.72, 1.12, mat="plastic")
    wiper(mb, g, g.zf - 0.06, -0.6, -0.02)
    wiper(mb, g, g.zf - 0.06, 0.05, 0.6)
    return car


# =============================================================================
# トラック
# =============================================================================
TRUCK_PROF = [(0.0, 0.03), (0.04, 0.012), (0.2, 0.004), (0.36, 0.0), (0.44, 0.002), (0.455, 0.012), (0.5, 0.014), (0.75, 0.04), (0.9, 0.058), (0.965, 0.075)]


def truck_cab(car, zr, zf, W, y0, y1, wz, R, belt, big):
    """キャブ（前が平らなトラック）。belt = 窓の下の高さ。"""
    mb = car.mb
    h = y1 - y0
    top = curve([(zr, y1 - 0.02), (zr + 0.15, y1), (zf - 0.55, y1), (zf - 0.3, y1 - 0.06), (zf - 0.17, y1 - 0.2), (zf - 0.07, belt + 0.15), (zf - 0.015, belt - 0.02), (zf, belt - 0.25)])
    wf = plan_w(W, zr, zf, 0.24 if big else 0.2, 0.03, 3.0)
    prof = [(v, inn * (1.2 if big else 1.0)) for (v, inn) in TRUCK_PROF]
    sh = Shell(zr, zf, curve([(zr, y0), (zf - 0.1, y0), (zf, y0 + 0.03)]), top, wf, wf, rt=0.09, crown=0.03, step=0.08,
               dense=[(zf - 0.35, zf, 0.025), (zf - 0.06, zf, 0.01)], prof=prof)
    sh.build(car.body, solid("paint"), "paint", "paint")
    car.arches.append((wz, R + 0.07, R, W - 0.42))
    arch_lip(mb, sh, wz, R + 0.07, R, "plastic", w=0.05, out=0.02)
    # 窓
    ty = y1 - (0.34 if big else 0.2)
    glass_front(mb, sh, W * 0.93, W * 0.87, belt - 0.03, ty + 0.03, "black", 0.005, arc=0.0)
    glass_front(mb, sh, W * 0.885, W * 0.83, belt + 0.02, ty, "glass", 0.01, arc=0.015)
    wz0, wz1 = zr + (0.62 if big else 0.42), zf - 0.2
    glass_side(mb, sh, wz0 - 0.04, wz1 + 0.02, lambda z: belt - 0.03, lambda z: min(ty + 0.03, sh.y1(z) - 0.1), "black", 0.004)
    glass_side(mb, sh, wz0, wz1, lambda z: belt + 0.01 - 0.1 * max(0.0, (z - (wz1 - 0.35)) / 0.35), lambda z: min(ty, sh.y1(z) - 0.12), "glass", 0.009)
    for z in (wz0 - 0.08, zf - 0.13):
        seam(mb, sh, z, y0 + 0.05, min(ty + 0.1, sh.y1(z) - 0.1))
    grip(mb, sh, wz0 + 0.08, belt - 0.13, "black")
    # 前：グリル、ライト、バンパー
    gy0, gy1 = y0 + h * 0.18, belt - 0.12
    front_patch(mb, sh, 0.0, W * 0.72, (gy0, gy0), (gy1, gy1), "black", off=0.006, nu=8, nv=3)
    k = 5 if big else 3
    for i in range(k):
        y = lerp(gy0 + 0.03, gy1 - 0.06, i / (k - 1))
        front_patch(mb, sh, 0.0, W * 0.7, (y, y), (y + 0.022, y + 0.022), "trim" if i in (0, k - 1) else "plastic", off=0.013, nu=6, nv=1)
    by = y0 - (0.02 if big else 0.06)      # バンパー
    bh = 0.36 if big else 0.27
    bw = plan_w(W + 0.005, zf - 0.34, zf + 0.075, 0.2, 0.01, 3.2)
    zb = zf - (0.34 if big else 0.15)
    bump = Shell(zb, zf + 0.075, lambda z: by, lambda z: by + bh, bw, bw, rb=0.03, rt=0.03, bulge=0.0, crown=0.0, step=0.05, dense=[(zf - 0.12, zf + 0.075, 0.015)])
    bump.build(car.body if big else mb, solid("paint" if big else "plastic"), "plastic", "paint" if big else "plastic")
    corner_patch(mb, bump, 34 if big else 32, 62, (by + 0.07,) * 2, (by + bh - 0.05,) * 2, "housing", nu=8, nv=3, depth=0.4 + W * 0.45)
    corner_patch(mb, bump, 37, 46, (by + 0.1,) * 2, (by + bh - 0.08,) * 2, "head", off=0.011, nu=5, nv=2, depth=0.4 + W * 0.45)
    corner_patch(mb, bump, 48, 54, (by + 0.1,) * 2, (by + bh - 0.08,) * 2, "head", off=0.011, nu=4, nv=2, depth=0.4 + W * 0.45)
    corner_patch(mb, bump, 56, 61, (by + 0.09,) * 2, (by + bh - 0.07,) * 2, "amber", off=0.011, nu=3, nv=2, depth=0.4 + W * 0.45)
    front_patch(mb, bump, 0.0, W * 0.42, (by + 0.05,) * 2, (by + bh * 0.55,) * 2, "black", off=0.005, nu=6, nv=2)
    pm = "gplate" if big else "plate"
    mb.box((0, by + bh * 0.42, zf + 0.09), (0.44, 0.22, 0.012) if big else (0.34, 0.17, 0.012), pm)
    # ワイパー、ミラー、ステップ、日よけ
    for x in (-0.55, 0.1):
        ax_box(mb, (x * W + 0.18, belt + 0.03, zf - 0.02), (0.3 * W, 0.01, 0.012), "black")
    for s in (-1, 1):
        x = s * (W + 0.12)
        z = zf - 0.02
        for y in (belt + 0.52 * (1.3 if big else 1), belt + 0.02):
            ax_box(mb, (s * (W + 0.02), y, z - 0.03), (0.11, 0.014, 0.014), "black")
        ax_box(mb, (x + s * 0.03, belt + 0.3 * (1.25 if big else 1), z), (0.085, 0.2 if big else 0.15, 0.045), "plastic")
        ax_box(mb, (x + s * 0.03, belt + 0.3 * (1.25 if big else 1), z - 0.048), (0.075, 0.18 if big else 0.135, 0.004), "glass")
        ax_box(mb, (s * (W - 0.03), y0 + h * 0.31, zf - 0.23), (0.045, 0.03, 0.03), "amber")
        if big:
            for y in (y0 - 0.12, y0 + 0.12):
                ax_box(mb, (s * (W - 0.06), y, zr + 0.45), (0.05, 0.02, 0.2), "trim")
    if big:
        mb.box((0, y1 - 0.2, zf - 0.06), (W * 1.72, 0.09, 0.2), "glass")       # サンバイザー
        for x in (-0.8, -0.4, 0.0, 0.4, 0.8):
            ax_box(mb, (x * W, y1 - 0.03, zf - 0.36), (0.05, 0.022, 0.03), "amber")
    return sh


def chassis(mb, zr, zf, y, half=0.42, hgt=0.22):
    for s in (-1, 1):
        mb.box((s * half, y, (zr + zf) / 2), (0.09, hgt, zf - zr), "black")
    z = zr + 0.3
    while z < zf - 0.2:
        mb.box((0, y, z), (half * 2, hgt * 0.7, 0.08), "black")
        z += 1.1


def duals(mb, z, R, W, width=0.26, axle=True):
    for s in (-1, 1):
        wheel(mb, s * (W - width / 2 - 0.03), z, R, width, spokes=0)
        wheel(mb, s * (W - width * 1.5 - 0.06), z, R, width, inner=True)
    if axle:
        mb.box((0, R, z), (1.4, 0.16, 0.16), "black")


def mudguard(mb, z, R, W, width, y, mat="plastic", z2=None):
    """後輪の泥よけ（丸い板）と、後ろの垂れゴム。"""
    r = R + 0.06
    zb = z if z2 is None else z2
    n = 8
    arc = [(z + r * math.cos(math.radians(a)), R + r * math.sin(math.radians(a))) for a in [15 + 75 * i / n for i in range(n + 1)]]
    arc += [(zb + r * math.cos(math.radians(a)), R + r * math.sin(math.radians(a))) for a in [90 + 75 * i / n for i in range(n + 1)]]
    inner = [(zz + (0.012 if zz < (z + zb) / 2 else -0.012), yy - 0.02) for (zz, yy) in arc]
    for s in (-1, 1):
        mb.prism(arc + inner[::-1], s * (W - width), s * (W - 0.01), mat)
        mb.box((s * (W - width / 2), R * 0.95, zb - r - 0.03), (width * 0.9, R * 1.1, 0.012), "black")


def side_guard(mb, z0, z1, W, ys=(0.55, 0.78)):
    """巻きこみ防止の柵。"""
    for s in (-1, 1):
        for y in ys:
            mb.box((s * (W - 0.05), y, (z0 + z1) / 2), (0.025, 0.09, z1 - z0), "trim")
        for z in frange2(z0 + 0.15, z1 - 0.1, max(0.5, (z1 - z0 - 0.3) / 3)):
            mb.box((s * (W - 0.08), (ys[0] + ys[1]) / 2 + 0.08, z), (0.03, ys[1] - ys[0] + 0.3, 0.05), "black")


def rear_lights(mb, zr, y, W, big):
    mb.box((0, y, zr + 0.06), (W * 1.9, 0.12, 0.08), "black")
    for s in (-1, 1):
        n = 3 if big else 1
        ax_box(mb, (s * (W - 0.28), y, zr), (0.24 if big else 0.17, 0.065, 0.03), "black")
        for i, m in enumerate(("amber", "tail", "tail") if big else ("amber", "tail")):
            ax_box(mb, (s * (W - 0.11 - i * (0.155 if big else 0.15)), y, zr - 0.033), (0.065, 0.048, 0.006), m)
    mb.box((0, y + 0.01, zr - 0.0), (0.44, 0.22, 0.02) if big else (0.34, 0.17, 0.02), "gplate" if big else "plate")
    if big:      # 後ろの反射板（赤と黄のしま）
        for s in (-1, 1):
            for i in range(5):
                mb.box((s * (0.36 + i * 0.09), y - 0.14, zr + 0.01), (0.088, 0.1, 0.012), "kplate" if i % 2 else "redlens")
        mb.box((0, 0.48, zr + 0.12), (W * 1.86, 0.12, 0.1), "trim")
        for s in (-1, 1):
            mb.box((s * 0.6, (y + 0.48) / 2, zr + 0.12), (0.07, y - 0.45, 0.07), "black")


def box_body(mb, zr, zf, y0, y1, W, wing, stripe=True):
    """アルミの箱。wing=True なら横が開くウイングの形（あおりと、上の折れ目）。"""
    L, zc, yc, H = zf - zr, (zf + zr) / 2, (y0 + y1) / 2, y1 - y0
    mb.box((0, yc, zc), (2 * W - 0.02, H, L), "cargo")
    f = 0.05
    for s in (-1, 1):
        for y in (y0 + f / 2, y1 - f / 2):
            mb.box((s * (W - 0.01), y, zc), (0.045, f, L + 0.02), "trim")
        for z in (zr + f / 2, zf - f / 2):
            mb.box((s * (W - 0.01), yc, z), (0.045, H, f), "trim")
        if wing:
            ya = y0 + 0.55
            mb.box((s * (W - 0.004), ya, zc), (0.03, 0.03, L - 0.1), "black")
            mb.box((s * (W - 0.004), ya + 0.035, zc), (0.035, 0.03, L - 0.1), "trim")
            n = max(3, round(L / 2.4))
            for i in range(1, n):
                z = lerp(zr, zf, i / n)
                mb.box((s * (W - 0.002), (y0 + ya) / 2, z), (0.03, ya - y0 - 0.06, 0.06), "trim")
            for i in range(n * 2):
                z = lerp(zr, zf, (i + 0.5) / (n * 2))
                ax_box(mb, (s * (W + 0.012), ya - 0.11, z), (0.012, 0.05, 0.018), "black")
            if stripe:
                mb.box((s * (W - 0.0055), lerp(ya, y1, 0.42), zc), (0.012, 0.26, L - 0.14), "paint")
            ax_box(mb, (s * (W - 0.02), y1 + 0.005, zc), (0.05, 0.02, L / 2 - 0.05), "trim")
            for z in frange2(zr + 0.5, zf - 0.4, 1.9):
                ax_box(mb, (s * (W + 0.02), y0 - 0.05, z), (0.02, 0.025, 0.045), "amber" if s > 0 or True else "tail")
        else:
            for z in frange2(zr + 0.4, zf - 0.3, 0.42):
                mb.box((s * (W - 0.006), yc, z), (0.014, H - 0.12, 0.03), "cargo")
            if stripe:
                mb.box((s * (W + 0.002), y0 + H * 0.3, zc), (0.01, 0.2, L - 0.12), "paint")
    # 後ろの扉
    mb.box((0, yc, zr - 0.004), (0.018, H - 0.1, 0.02), "black")
    for y in (y0 + f / 2, y1 - f / 2):
        mb.box((0, y, zr), (2 * W, f, 0.05), "trim")
    for s in (-1, 1):
        for x in (0.22, 0.62):
            mb.cyl("y", (s * x * W, yc, zr - 0.03), 0.016, H - 0.16, "trim", 8)
            ax_box(mb, (s * x * W + s * 0.07, y0 + 0.5, zr - 0.035), (0.09, 0.014, 0.01), "trim")
        for k in (0.12, 0.38, 0.64, 0.9):
            ax_box(mb, (s * (W - 0.05), y0 + H * k, zr - 0.012), (0.05, 0.03, 0.012), "trim")
        ax_box(mb, (s * (W - 0.16), y1 - 0.1, zr - 0.02), (0.06, 0.025, 0.01), "tail")


def tanks(mb, z, W, y, s=1):
    """燃料タンクとバッテリー箱。"""
    mb.cyl("z", (s * (W - 0.36), y, z), 0.27, 1.0, "trim", 22)
    for dz in (-0.3, 0.3):
        mb.cyl("z", (s * (W - 0.36), y, z + dz), 0.278, 0.05, "black", 22)
    mb.box((-s * (W - 0.32), y, z), (0.45, 0.45, 0.7), "plastic")
    for dz in (0.55,):
        mb.cyl("z", (-s * (W - 0.3), y - 0.02, z + dz + 0.12), 0.13, 0.5, "black", 16)


def box_truck(name):
    W = 0.95
    car = Car(name, W + 0.08, bevel=0.006)
    mb = car.mb
    truck_cab(car, 1.92, 3.4, W, 0.52, 2.16, 2.78, 0.38, 1.36, False)
    chassis(mb, -3.3, 2.0, 0.72)
    box_body(mb, -3.42, 1.8, 0.98, 3.16, 1.02, False)
    mb.box((0, 0.9, -0.8), (1.9, 0.1, 5.0), "black")
    for z in (2.78,):
        for s in (-1, 1):
            wheel(mb, s * (W - 0.12), z, 0.38, 0.22, spokes=0)
    duals(mb, -2.2, 0.38, W, 0.2)
    mudguard(mb, -2.2, 0.38, W, 0.45, 0.8)
    side_guard(mb, -1.6, 1.2, W + 0.03, (0.5, 0.68))
    tanks(mb, 1.45, W, 0.62)
    rear_lights(mb, -3.42, 0.78, W + 0.02, False)
    return car


BW = 1.245


def big_front(car, zf, sleeper=True):
    zr = zf - (2.25 if sleeper else 1.75)
    truck_cab(car, zr, zf, BW, 0.62, 2.95 if sleeper else 2.75, zf - 1.38 if sleeper else zf - 1.3, 0.5, 1.72, True)
    for s in (-1, 1):
        wheel(car.mb, s * (BW - 0.17), zf - (1.38 if sleeper else 1.3), 0.5, 0.29, spokes=0)
    car.mb.box((0, 0.5, zf - 1.35), (1.7, 0.16, 0.16), "black")
    return zr


def large_truck(name):
    """大型トラック（ウイング車）。"""
    car = Car(name, BW, bevel=0.006)
    mb = car.mb
    zf, zr = 5.9, -5.95
    cz = big_front(car, zf)
    chassis(mb, zr + 0.1, cz + 0.1, 0.88, 0.45, 0.28)
    box_body(mb, zr, cz - 0.12, 1.12, 3.72, BW, True)
    mb.box((0, 1.07, (zr + cz) / 2), (2.3, 0.08, cz - zr - 0.3), "black")
    # 風よけ
    mb.loft_x([(x, [(cz + 0.1, 2.9), (cz + 1.7, 2.95), (cz + 1.45, 3.1), (cz + 0.7, 3.5), (cz + 0.1, 3.66)]) for x in (-1.0, 1.0)], "paint", "paint")
    for z in (-3.0, -4.32):
        duals(mb, z, 0.5, BW, 0.27)
    mudguard(mb, -3.0, 0.5, BW, 0.6, 1.0, z2=-4.32)
    side_guard(mb, -2.25, 2.1, BW)
    tanks(mb, 2.85, BW, 0.72)
    rear_lights(mb, zr, 0.95, BW, True)
    return car


def trailer(name):
    """トラクタと、箱のトレーラー。"""
    car = Car(name, BW, bevel=0.006)
    mb = car.mb
    zf, zr = 7.3, -7.3
    cz = big_front(car, zf)
    chassis(mb, 1.6, cz + 0.1, 0.82, 0.42, 0.24)
    mb.loft_x([(x, [(cz + 0.1, 2.9), (cz + 1.7, 2.95), (cz + 1.45, 3.1), (cz + 0.7, 3.45), (cz + 0.1, 3.6)]) for x in (-1.0, 1.0)], "paint", "paint")
    duals(mb, 2.65, 0.5, BW, 0.27)
    mudguard(mb, 2.65, 0.5, BW, 0.6, 1.0)
    mb.box((0, 1.05, 2.65), (1.0, 0.1, 0.9), "black")
    tanks(mb, 3.95, BW, 0.72)
    # トレーラー
    box_body(mb, zr, 4.35, 1.2, 3.75, BW, True)
    mb.box((0, 1.14, (zr + 4.3) / 2), (2.3, 0.1, 4.2 - zr), "black")
    chassis(mb, zr + 0.1, 1.2, 0.98, 0.5, 0.26)
    for z in (-4.0, -5.3):
        duals(mb, z, 0.5, BW, 0.27)
    mudguard(mb, -4.0, 0.5, BW, 0.6, 1.0, z2=-5.3)
    side_guard(mb, -3.2, 0.2, BW, (0.6, 0.85))
    for s in (-1, 1):      # 支えの脚
        mb.box((s * 0.75, 0.75, 1.0), (0.12, 0.8, 0.12), "black")
        mb.box((s * 0.75, 0.36, 1.0), (0.26, 0.03, 0.26), "black")
    for (y, m) in ((2.0, "redlens"), (2.12, "kplate"), (2.24, "redlens")):      # ブレーキのホース
        mb.cyl("z", (-0.2 + (y - 2) * 1.5, 1.7, (cz + 4.35) / 2), 0.018, abs(cz - 4.35) + 0.04, m, 8)
    rear_lights(mb, zr, 0.98, BW, True)
    return car


def tanker(name):
    """タンクローリー。"""
    car = Car(name, BW, bevel=0.006)
    mb = car.mb
    zf, zr = 5.2, -5.2
    cz = big_front(car, zf, False)
    chassis(mb, zr + 0.1, cz + 0.1, 0.88, 0.45, 0.28)
    z0, z1 = zr + 0.35, cz - 0.3
    R, yc = 1.08, 2.18
    n = 10
    prof = [(z0 - 0.22 * math.cos(math.pi / 2 * i / n), R * math.sin(math.pi / 2 * i / n)) for i in range(n + 1)]
    prof += [(z1 + 0.22 * math.sin(math.pi / 2 * i / n), R * math.cos(math.pi / 2 * i / n)) for i in range(n + 1)]
    v0 = len(mb.verts)
    mb.lathe("z", (0, yc, 0), prof, ["trim"] * (len(prof) - 1), 48)
    for i in range(v0, len(mb.verts)):      # 横に広い楕円にする
        x, y, z = mb.verts[i]
        mb.verts[i] = (x * 1.12, y, z)
    for k in range(5):
        z = lerp(z0 + 0.1, z1 - 0.1, k / 4)
        v0 = len(mb.verts)
        mb.lathe("z", (0, yc, z), [(-0.04, R - 0.01), (-0.03, R + 0.018), (0.03, R + 0.018), (0.04, R - 0.01)], ["trim"] * 3, 48)
        for i in range(v0, len(mb.verts)):
            x, y, zz = mb.verts[i]
            mb.verts[i] = (x * 1.12, y, zz)
    v0 = len(mb.verts)      # 横の帯
    for s in (-1, 1):
        def fn(u, v, s=s):
            a = math.radians(lerp(-7, 9, v))
            return (s * 1.12 * (R + 0.006) * math.cos(a), yc + (R + 0.006) * math.sin(a), lerp(z0 + 0.06, z1 - 0.06, u))
        patch(mb, fn, 8, 4, "paint", (s, 0, 0))
    mb.box((0, yc + R + 0.09, (z0 + z1) / 2), (0.7, 0.03, z1 - z0 - 0.4), "plastic")      # 上の通路
    for s in (-1, 1):
        mb.box((s * 0.55, yc + R + 0.12, (z0 + z1) / 2), (0.04, 0.2, z1 - z0 - 0.3), "trim")
    for k in range(4):
        z = lerp(z0 + 0.7, z1 - 0.7, k / 3)
        mb.cyl("y", (0, yc + R + 0.13, z), 0.27, 0.12, "trim", 22)
        mb.cyl("y", (0, yc + R + 0.21, z), 0.22, 0.05, "plastic", 22)
    for s in (-1, 1):
        mb.box((s * 0.62, 1.13, (z0 + z1) / 2), (0.12, 0.3, z1 - z0 - 0.2), "black")
        mb.box((s * (BW - 0.2), 0.98, 0.35), (0.38, 0.34, 1.7), "paint")      # 弁の箱
        mb.box((s * (BW - 0.005), 0.98, 0.35), (0.02, 0.28, 0.8), "trim")
        mb.box((s * 0.3, 1.95, zr + 0.12), (0.03, 2.4, 0.03), "trim")      # はしご
        for x in (0.95,):      # 「危」の札（黒地に黄）
            pass
    for y in frange2(0.95, 3.1, 0.28):
        mb.box((0, y, zr + 0.12), (0.6, 0.03, 0.03), "trim")
    mb.box((0.72, 1.35, zr + 0.09), (0.3, 0.3, 0.02), "black")
    mb.box((0.72, 1.35, zr + 0.077), (0.2, 0.2, 0.01), "kplate")
    for z in (-2.7, -4.0):
        duals(mb, z, 0.5, BW, 0.27)
    mudguard(mb, -2.7, 0.5, BW, 0.6, 1.0, z2=-4.0)
    side_guard(mb, -1.9, -0.65, BW)
    tanks(mb, 2.25, BW, 0.72)
    rear_lights(mb, zr, 0.92, BW, True)
    return car


def dump(name):
    """大型ダンプ。"""
    car = Car(name, BW, bevel=0.008)
    mb = car.mb
    zf, zr = 3.85, -3.85
    cz = big_front(car, zf, False)
    chassis(mb, zr + 0.25, cz + 0.1, 0.88, 0.45, 0.28)
    z0, z1, y0, y1 = zr + 0.02, cz - 0.12, 1.18, 2.32
    W = BW - 0.02
    mb.box((0, y0 + 0.04, (z0 + z1) / 2), (2 * W, 0.12, z1 - z0), "paint")
    mb.box((0, y0 + 0.13, (z0 + z1) / 2), (2 * W - 0.16, 0.04, z1 - z0 - 0.1), "plastic")
    for s in (-1, 1):
        mb.box((s * (W - 0.05), (y0 + y1) / 2, (z0 + z1) / 2), (0.05, y1 - y0, z1 - z0), "paint")
        mb.box((s * (W - 0.03), y1 - 0.05, (z0 + z1) / 2), (0.13, 0.12, z1 - z0), "paint")
        mb.box((s * (W - 0.03), y0 + 0.06, (z0 + z1) / 2), (0.13, 0.14, z1 - z0), "paint")
        for k in range(7):
            z = lerp(z0 + 0.08, z1 - 0.08, k / 6)
            mb.box((s * (W - 0.015), (y0 + y1) / 2, z), (0.09, y1 - y0 - 0.1, 0.1), "paint")
        mb.box((s * 0.7, 1.02, (z0 + z1) / 2 - 0.2), (0.1, 0.2, z1 - z0 - 0.8), "black")
    mb.box((0, (y0 + y1) / 2 + 0.12, z1 - 0.04), (2 * W, y1 - y0 + 0.24, 0.08), "paint")
    mb.prism([(z1 - 0.06, y1 + 0.2), (z1 + 0.62, y1 + 0.62), (z1 + 0.62, y1 + 0.68), (z1 - 0.06, y1 + 0.28)], -W * 0.86, W * 0.86, "paint")   # キャブの上のひさし
    mb.box((0, (y0 + y1) / 2 - 0.02, z0 + 0.03), (2 * W - 0.12, y1 - y0 - 0.06, 0.07), "paint")
    for x in (-0.8, -0.27, 0.27, 0.8):
        mb.box((x, (y0 + y1) / 2, z0 - 0.02), (0.09, y1 - y0 - 0.12, 0.05), "paint")
    mb.cyl("x", (0, y1 + 0.02, z0 + 0.02), 0.045, 2 * W + 0.06, "trim", 12)
    mb.cyl("z", (0, 1.0, 0.4), 0.13, 1.4, "trim", 16)      # 持ち上げる筒
    nz = 26      # 積み荷の土
    pts = [(lerp(-W + 0.09, W - 0.09, i / 8), y1 - 0.42 + 0.34 * math.sin(math.pi * i / 8) * max(0.0, math.sin(math.pi * j / nz)) ** 0.6 + 0.03 * math.sin(i * 7.3 + j * 3.1), lerp(z0 + 0.1, z1 - 0.1, j / nz)) for j in range(nz + 1) for i in range(9)]
    mb._add(pts, [(j * 9 + i, (j + 1) * 9 + i, (j + 1) * 9 + i + 1, j * 9 + i + 1) for j in range(nz) for i in range(8)], "soil")
    for z in (-1.45, -2.78):
        duals(mb, z, 0.5, BW, 0.27)
    mudguard(mb, -1.45, 0.5, BW, 0.6, 1.0, z2=-2.78)
    side_guard(mb, -0.75, 0.55, BW)
    tanks(mb, 1.2, BW, 0.72)
    rear_lights(mb, zr + 0.1, 0.88, BW, True)
    return car


def bus(name):
    """路線バス（床の低い、大きな窓）。"""
    W = 1.245
    car = Car(name, W, bevel=0.004)
    mb = car.mb
    zr, zf = -5.3, 5.3
    top = curve([(zr, 2.85), (zr + 0.05, 3.0), (zr + 0.25, 3.06), (zf - 0.5, 3.06), (zf - 0.22, 2.98), (zf - 0.08, 2.6), (zf - 0.02, 1.4), (zf, 0.9)])
    wf = plan_w(W, zr, zf, 0.34, 0.16, 2.9)
    prof = [(0.0, 0.03), (0.03, 0.01), (0.12, 0.0), (0.3, 0.0), (0.36, 0.0), (0.5, 0.004), (0.75, 0.016), (0.9, 0.03), (0.965, 0.045)]
    b = Shell(zr, zf, curve([(zr, 0.5), (zr + 0.3, 0.36), (zf - 0.7, 0.3), (zf, 0.34)]), top, wf, wf, rt=0.17, crown=0.05, step=0.16,
              dense=[(zf - 0.4, zf, 0.035), (zf - 0.06, zf, 0.01), (zr, zr + 0.25, 0.03)], prof=prof)
    b.build(car.body, solid("paint"), "paint", "paint")
    R = 0.47
    wz = (2.95, -2.35)
    for z in wz:
        car.arches.append((z, R + 0.08, R, W - 0.5))
        arch_lip(mb, b, z, R + 0.08, R, "plastic", w=0.04)
        for s in (-1, 1):
            wheel(mb, s * (W - 0.17), z, R, 0.28, spokes=0)
        mb.box((0, R, z), (1.6, 0.14, 0.14), "black")
    # 横の窓：黒い帯の中に 1 枚ずつ
    yb, yt = 1.32, 2.42
    fl = lambda v: (lambda z: v)
    glass_side(mb, b, -4.95, 4.0, fl(yb - 0.06), fl(yt + 0.08), "black", 0.004, nu=50)
    glass_side(mb, b, 4.0, 5.0, fl(yb - 0.06), fl(yt + 0.08), "black", 0.004, sides=(1,))
    glass_side(mb, b, 4.08, 4.93, fl(yb - 0.02), fl(yt), "glass", 0.009, sides=(1,))
    doors = {-1: [(4.02, 4.98), (-0.62, 0.62)], 1: []}      # 乗降口は左（-x）：前と中ほど
    for s in (1, -1):
        for i in range(7):
            a, c = lerp(-4.9, 3.96, i / 7), lerp(-4.9, 3.96, (i + 1) / 7)
            if s < 0 and i == 3:
                continue
            glass_side(mb, b, a + 0.03, c - 0.03, fl(yb), fl(yt), "glass", 0.009, sides=(s,), nu=6)
            glass_side(mb, b, a + 0.05, c - 0.05, fl(yt - 0.32), fl(yt - 0.3), "black", 0.013, sides=(s,), nu=4, nv=1)
    for (a, c) in doors[-1]:
        glass_side(mb, b, a, c, fl(0.4), fl(yt + 0.08), "black", 0.006, sides=(-1,), nu=8)
        m = (a + c) / 2
        for (p, q) in ((a + 0.05, m - 0.02), (m + 0.02, c - 0.05)):
            glass_side(mb, b, p, q, fl(0.5), fl(yt), "glass", 0.011, sides=(-1,), nu=4)
    # 帯と、行き先の表示
    for (y0_, y1_, m) in ((0.86, 0.98, "stripe"), (1.02, 1.07, "stripe")):
        for s in (1, -1):
            for (p, q) in (((-5.05, wz[1] - 0.62), (wz[1] + 0.62, -0.66), (0.66, wz[0] - 0.62), (wz[0] + 0.62, 3.98)) if s < 0 else ((-5.05, wz[1] - 0.62), (wz[1] + 0.62, wz[0] - 0.62), (wz[0] + 0.62, 4.9))):
                glass_side(mb, b, p, q, fl(y0_), fl(y1_), m, 0.005, sides=(s,), nu=10, nv=1)
    glass_side(mb, b, 1.0, 2.6, fl(yt - 0.26), fl(yt - 0.04), "black", 0.014, sides=(-1,), nu=6)
    glass_side(mb, b, 1.06, 2.54, fl(yt - 0.23), fl(yt - 0.07), "amber2", 0.017, sides=(-1,), nu=6)
    # 前
    glass_front(mb, b, 1.13, 1.06, 1.02, 2.88, "black", 0.005, arc=0.0, nu=16, nv=10)
    glass_front(mb, b, 1.07, 1.02, 1.1, 2.46, "glass", 0.01, arc=0.02, nu=16, nv=8)
    glass_front(mb, b, 0.74, 0.72, 2.56, 2.78, "amber2", 0.012, arc=0.0, nu=10, nv=3)
    corner_patch(mb, b, 33, 60, (0.62, 0.62), (0.86, 0.86), "housing", nu=10, nv=3, depth=1.2)
    for (p, q, m) in ((35, 41, "head"), (43, 49, "head"), (52, 58, "amber")):
        corner_patch(mb, b, p, q, (0.67, 0.67), (0.81, 0.81), m, off=0.011, nu=4, nv=2, depth=1.2)
    front_patch(mb, b, 0.0, 0.5, (0.66, 0.66), (0.88, 0.88), "stripe", off=0.006, nu=6, nv=2)
    front_patch(mb, b, 0.0, 1.0, (0.36, 0.36), (0.42, 0.42), "plastic", off=0.006, nu=8, nv=1)
    z = b.end_z(0, 0.52, True)
    mb.box((0, 0.52, z + 0.012), (0.44, 0.22, 0.014), "gplate")
    for x in (-0.6, 0.12):
        ax_box(mb, (x + 0.24, 1.14, zf + 0.0), (0.38, 0.012, 0.014), "black")
    # 後ろ
    glass_front(mb, b, 0.95, 0.92, 1.72, 2.5, "black", 0.004, False, 0.0)
    glass_front(mb, b, 0.89, 0.86, 1.78, 2.44, "glass", 0.009, False, 0.0)
    glass_front(mb, b, 0.5, 0.5, 2.6, 2.8, "black", 0.006, False, 0.0, nu=8, nv=2)
    glass_front(mb, b, 0.46, 0.46, 2.63, 2.77, "amber2", 0.01, False, 0.0, nu=8, nv=2)
    front_patch(mb, b, 0.0, 0.82, (0.72, 0.72), (1.35, 1.35), "black", off=0.005, nu=6, nv=3, front=False)
    for y in frange2(0.76, 1.3, 0.075):
        front_patch(mb, b, 0.0, 0.8, (y, y), (y + 0.03, y + 0.03), "paint", off=0.012, nu=6, nv=1, front=False)
    for s in (-1, 1):
        for (y, m) in ((0.85, "tail"), (1.05, "tail"), (1.25, "amber"), (1.42, "plate")):
            mb.cyl("z", (s * 1.03, y, b.end_z(1.03, y, False) - 0.004), 0.082, 0.03, "black", 20)
            mb.cyl("z", (s * 1.03, y, b.end_z(1.03, y, False) - 0.02), 0.068, 0.02, m, 20)
    mb.box((0, 0.58, zr - 0.012), (0.44, 0.22, 0.014), "gplate")
    # 屋根のエアコン、ミラー
    mb.box((0, 3.18, -1.2), (1.7, 0.2, 2.6), "paint")
    mb.box((0, 3.29, -1.2), (1.4, 0.03, 2.2), "plastic")
    for z in (-1.9, -0.5):
        mb.cyl("y", (0, 3.31, z), 0.36, 0.03, "black", 24)
    for s in (-1, 1):
        mb.cyl("z", (s * 1.1, 2.72, zf + 0.06), 0.02, 0.5, "black", 8)
        mb.cyl("y", (s * 1.1, 2.5, zf + 0.3), 0.02, 0.45, "black", 8)
        ax_box(mb, (s * 1.1, 2.16, zf + 0.31), (0.11, 0.2, 0.045), "plastic")
        ax_box(mb, (s * 1.1, 2.16, zf + 0.262), (0.1, 0.185, 0.004), "glass")
    return car


BUILD = {
    "Car_Sedan": lambda: sedan("Car_Sedan"), "Car_Compact": lambda: compact("Car_Compact"), "Car_Kei": lambda: kei("Car_Kei"),
    "Car_KeiVan": lambda: kei_van("Car_KeiVan"), "Car_KeiTruck": lambda: kei_truck("Car_KeiTruck"), "Car_Minivan": lambda: minivan("Car_Minivan"),
    "Car_VanCargo": lambda: van_cargo("Car_VanCargo"), "Car_Taxi": lambda: sedan("Car_Taxi", taxi=True), "Car_Bus": lambda: bus("Car_Bus"),
    "Car_BoxTruck": lambda: box_truck("Car_BoxTruck"), "Car_LargeTruck": lambda: large_truck("Car_LargeTruck"), "Car_Trailer": lambda: trailer("Car_Trailer"),
    "Car_Tanker": lambda: tanker("Car_Tanker"), "Car_Dump": lambda: dump("Car_Dump"),
}


def main():
    old = bpy.data.collections.get(COLLECTION_NAME)
    if old is not None:
        for obj in list(old.objects):
            bpy.data.objects.remove(obj, do_unlink=True)
        bpy.data.collections.remove(old)
    collection = bpy.data.collections.new(COLLECTION_NAME)
    bpy.context.scene.collection.children.link(collection)
    mats = build_materials()

    root = bpy.data.objects.new("TrafficCars", None)
    collection.objects.link(root)
    for make in BUILD.values():
        mb = make()
        obj = mb.create(collection, mats, root)
        # 遠くで使う軽い版（Unity の LODGroup で自動的に切り替える）
        lod = obj.copy()
        lod.data = obj.data.copy()
        lod.name = obj.name + "_Far"
        collection.objects.link(lod)
        dec = lod.modifiers.new("Decimate", "DECIMATE")
        dec.ratio = 0.2
        try:
            lod.modifiers.move(len(lod.modifiers) - 1, 0)   # 法線の調整より先に減らす
        except Exception:
            pass

    for obj in bpy.context.scene.objects:
        obj.select_set(False)
    for obj in collection.objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(
        filepath=OUTPUT, use_selection=True, object_types={"EMPTY", "MESH"},
        apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
        mesh_smooth_type="OFF", use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP",
    )
    print("書き出し完了: " + OUTPUT)


if __name__ == "__main__":
    main()
