"""
『デコトラ・レジェンド』一般車の生成スクリプト v2（Blender 4.2 LTS 以降 / 5.x 用）

使い方:
  Blender の Scripting タブでこのファイルを開いて実行 → デスクトップに TrafficCars.fbx
  （make_dekotora.py と同じフォルダに置いておくこと）
  それを Unity の Assets/DekotoraLegend/Resources/ に入れる。

車種（オブジェクト名を Unity 側が見ている）:
  Car_Sedan / Car_Minivan / Car_Kei / Car_Taxi / Car_BoxTruck / Car_Bus
マテリアル名 TC_〜 も Unity 側で付け直す（ボディ色は車ごとに Unity で決める）。
原点は接地面の中心、前方が +Z（Unity の向き）。

作り方:
  車体は「断面（角の丸い四角）」を前後方向にたくさん並べてつないだ曲面。
  幅・高さ・底（タイヤの所は丸く持ち上げてホイールハウス）を前後位置の関数で決める。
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

    def __init__(self, zr, zf, y0, y1, w, wt, rb=0.12, rt=0.1, bulge=0.02, crown=0.01, step=0.07, dense=()):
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


def wheel(mb, x, z, R, width, spokes=5, cy=None, inner=False):
    """タイヤとホイール。spokes = スポークの本数（0 なら鉄ホイール）。"""
    o = 1.0 if x > 0 else -1.0
    cy = R if cy is None else cy
    c = (x, cy, z)
    hw = width / 2.0
    prof = [(-hw * 0.8, R * 0.62), (-hw, R * 0.68), (-hw * 1.02, R * 0.82), (-hw * 0.95, R * 0.94), (-hw * 0.75, R * 0.995),
            (-hw * 0.3, R), (hw * 0.3, R), (hw * 0.75, R * 0.995), (hw * 0.95, R * 0.94), (hw * 1.02, R * 0.82), (hw, R * 0.68), (hw * 0.8, R * 0.62)]
    mb.lathe("x", c, [(o * t, r) for (t, r) in prof], ["tire"] * (len(prof) - 1), 28)
    if inner:
        return
    face = hw * 0.82
    rim = [(face, R * 0.63), (face + 0.004, R * 0.6), (face - 0.01, R * 0.58), (face - 0.06, R * 0.56), (face - 0.07, R * 0.2),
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
    mb.lathe("x", c, [(o * -hw * 0.8, R * 0.62), (o * -hw * 0.8, 0.0)], ["black"], 20)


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
# 窓まわりの塗り分け
# =============================================================================
def lower_mat(role, c, n):
    if role == "bot":
        return "black"
    return "paint"


def gh_mat_factory(pillars, roof_glass=False):
    """キャビン（窓の部分）の塗り分け。pillars = [(z0, z1)] は窓を区切る黒い柱。"""
    def f(role, c, n):
        if role in ("bot", "botc"):
            return "black"
        if role == "side":
            for (a, b) in pillars:
                if a <= c[2] <= b:
                    return "black"
            return "glass"
        if role == "sidetop":
            return "black"
        if role == "topc":
            return "paint"
        # 上面：前後に傾いた所はガラス、平らな所は屋根
        if abs(n[2]) > 0.32:
            return "glass"
        return "glass" if roof_glass else "paint"
    return f


# =============================================================================
# 車種
# =============================================================================
def sedan(name, taxi=False):
    mb = MeshBuilder(name, smooth_angle=42.0)
    zr, zf, W = -2.38, 2.38, 0.885
    arches = [(1.42, 0.385, 0.315), (-1.42, 0.385, 0.315)]
    top = curve([(-2.38, 0.74), (-2.3, 0.88), (-2.12, 0.955), (-1.6, 0.975), (-1.0, 0.982), (0.95, 0.97),
                 (1.5, 0.935), (2.0, 0.875), (2.28, 0.80), (2.38, 0.66)])
    bot = with_arches(curve([(-2.38, 0.47), (-2.24, 0.33), (-1.9, 0.29), (1.9, 0.275), (2.24, 0.31), (2.38, 0.42)]), arches)
    wf = plan_w(W, zr, zf, 0.46 if not taxi else 0.36, 0.36)
    body = Shell(zr, zf, bot, top, wf, lambda z: wf(z) - 0.035, rb=0.13, rt=0.11, bulge=0.022, crown=0.012,
                 step=0.07, dense=[(zf - 0.5, zf, 0.02), (zr, zr + 0.4, 0.02)] + arch_dense(arches))
    body.build(mb, lower_mat, "paint", "paint")
    # キャビン
    if taxi:
        roof = curve([(-1.58, 0.99), (-1.48, 1.22), (-1.25, 1.42), (-0.9, 1.48), (0.1, 1.49), (0.4, 1.42), (0.75, 1.2), (0.98, 0.985)])
        g0, g1 = -1.58, 0.98
    else:
        roof = curve([(-1.68, 0.99), (-1.4, 1.17), (-1.05, 1.36), (-0.6, 1.44), (0.0, 1.455), (0.25, 1.43), (0.6, 1.24), (1.0, 0.985)])
        g0, g1 = -1.68, 1.0
    gh = Shell(g0, g1, lambda z: top(z) - 0.015, roof, lambda z: wf(z) - 0.075,
               lambda z: wf(z) - 0.075 - 0.17, rb=0.01, rt=0.13, bulge=0.012, crown=0.025, step=0.05,
               dense=[(g0, g0 + 0.15, 0.02), (g1 - 0.15, g1, 0.02)])
    gh.build(mb, gh_mat_factory([(-0.34, -0.25)] + ([(-1.25, -1.18)] if taxi else [])), "black", "black")
    # ベルトモール（窓の下のメッキ）
    side_patch(mb, gh, g0 + 0.3, g1 - 0.1, (top(g0 + 0.3) + 0.004, top(g1 - 0.1) + 0.004),
               (top(g0 + 0.3) + 0.022, top(g1 - 0.1) + 0.022), "trim", off=0.004, nu=16, nv=1)
    seam(mb, body, 0.98, 0.42, top(0.98) - 0.02)
    seam(mb, body, -0.3, 0.33, top(-0.3) - 0.02)
    seam(mb, body, -1.0, 0.5, top(-1.0) - 0.02)
    handle(mb, body, 0.55, 0.86)
    handle(mb, body, -0.62, 0.86)
    mirror(mb, body, 0.82, 0.93, 1)
    mirror(mb, body, 0.82, 0.93, -1)
    # 前：グリル、ヘッドライト、フォグ、ナンバー
    front_patch(mb, body, 0.0, 0.44, (0.5, 0.5), (0.7, 0.7), "black", off=0.004, nu=6, nv=2)
    for y in (0.54, 0.585, 0.63):
        front_patch(mb, body, 0.0, 0.42, (y, y), (y + 0.012, y + 0.012), "trim", off=0.009, nu=6, nv=1)
    front_patch(mb, body, 0.0, 0.46, (0.69, 0.69), (0.715, 0.715), "trim", off=0.009, nu=6, nv=1)
    front_patch(mb, body, 0.5, 0.86, (0.66, 0.70), (0.76, 0.79), "housing", off=0.006, nu=8, nv=3)
    front_patch(mb, body, 0.52, 0.80, (0.675, 0.705), (0.705, 0.73), "head", off=0.01, nu=6, nv=1)
    front_patch(mb, body, 0.56, 0.84, (0.74, 0.765), (0.75, 0.775), "head", off=0.01, nu=6, nv=1)
    front_patch(mb, body, 0.25, 0.7, (0.33, 0.33), (0.42, 0.44), "black", off=0.005, nu=6, nv=1)
    front_patch(mb, body, 0.6, 0.72, (0.37, 0.37), (0.41, 0.41), "head", off=0.009, nu=3, nv=1)
    plate(mb, body, 0.46, True)
    # 後ろ：テール、ナンバー、ガーニッシュ
    front_patch(mb, body, 0.45, 0.86, (0.78, 0.78), (0.9, 0.9), "redlens", off=0.006, nu=8, nv=2, front=False)
    front_patch(mb, body, 0.5, 0.84, (0.835, 0.835), (0.855, 0.855), "tail", off=0.01, nu=6, nv=1, front=False)
    front_patch(mb, body, 0.66, 0.78, (0.795, 0.795), (0.82, 0.82), "amber", off=0.01, nu=3, nv=1, front=False)
    front_patch(mb, body, 0.0, 0.45, (0.8, 0.8), (0.86, 0.86), "trim", off=0.006, nu=6, nv=1, front=False)
    front_patch(mb, body, 0.0, 0.7, (0.36, 0.36), (0.42, 0.42), "black", off=0.005, nu=6, nv=1, front=False)
    plate(mb, body, 0.66, False)
    for s in (-1, 1):
        mb.cyl("z", (s * 0.48, 0.3, -2.34), 0.035, 0.08, "trim", 12)   # マフラー
    wiper(mb, gh, g1 - 0.05, -0.55, 0.0)
    wiper(mb, gh, g1 - 0.05, 0.05, 0.55)
    for z in (-1.42, 1.42):
        wheel_well(mb, z, 0.37, 0.315, 0.62, 0.84)
        for x in (-0.785, 0.785):
            wheel(mb, x, z, 0.315, 0.215, spokes=0 if taxi else 5)
    if taxi:
        mb.box((0, 1.5, -0.42), (0.26, 0.04, 0.3), "black")
        mb.lathe("z", (0, 1.53, -0.42), [(-0.15, 0.0), (-0.15, 0.07), (-0.11, 0.09), (0.11, 0.09), (0.15, 0.07), (0.15, 0.0)],
                 ["taxi"] * 5, 16)
        mb.box((0, 1.6, -0.42), (0.34, 0.12, 0.05), "taxi")
        side_patch(mb, body, -1.6, 1.4, (0.72, 0.72), (0.76, 0.76), "black", off=0.004, nu=20, nv=1)   # 帯
    return mb


def minivan(name):
    mb = MeshBuilder(name, smooth_angle=42.0)
    zr, zf, W = -2.47, 2.47, 0.925
    arches = [(1.5, 0.405, 0.33), (-1.48, 0.405, 0.33)]
    top = curve([(-2.47, 0.98), (-2.38, 1.05), (-2.0, 1.07), (1.3, 1.06), (1.8, 1.02), (2.2, 0.95), (2.4, 0.86), (2.47, 0.72)])
    bot = with_arches(curve([(-2.47, 0.46), (-2.3, 0.33), (2.25, 0.31), (2.47, 0.42)]), arches)
    wf = plan_w(W, zr, zf, 0.44, 0.22)
    body = Shell(zr, zf, bot, top, wf, lambda z: wf(z) - 0.03, rb=0.13, rt=0.09, bulge=0.018, crown=0.01,
                 step=0.07, dense=[(zf - 0.5, zf, 0.02), (zr, zr + 0.3, 0.02)] + arch_dense(arches))
    body.build(mb, lower_mat, "paint", "paint")
    roof = curve([(-2.42, 1.075), (-2.38, 1.6), (-2.3, 1.84), (-2.0, 1.9), (0.7, 1.915), (1.05, 1.82), (1.45, 1.44), (1.8, 1.07)])
    gh = Shell(-2.42, 1.8, lambda z: top(z) - 0.015, roof, lambda z: wf(z) - 0.06, lambda z: wf(z) - 0.06 - 0.12,
               rb=0.01, rt=0.12, bulge=0.01, crown=0.03, step=0.06, dense=[(-2.42, -2.2, 0.02), (1.5, 1.8, 0.02)])
    gh.build(mb, gh_mat_factory([(0.6, 0.68), (-0.95, -0.86), (-2.42, -2.3)]), "glass", "black")
    seam(mb, body, 1.15, 0.45, top(1.15) - 0.02)
    seam(mb, body, 0.64, 0.33, top(0.64) - 0.02)
    seam(mb, body, -0.9, 0.5, top(-0.9) - 0.02)
    seam_h(mb, body, -0.9, 0.64, 0.98)    # スライドドアのレール
    handle(mb, body, 0.9, 0.95)
    handle(mb, body, 0.3, 0.95)
    mirror(mb, body, 1.55, 1.08, 1)
    mirror(mb, body, 1.55, 1.08, -1)
    # 大きなメッキグリル
    front_patch(mb, body, 0.0, 0.62, (0.42, 0.42), (0.86, 0.86), "black", off=0.004, nu=8, nv=3)
    for y in frange2(0.47, 0.82, 0.05):
        front_patch(mb, body, 0.0, 0.6, (y, y), (y + 0.014, y + 0.014), "trim", off=0.009, nu=8, nv=1)
    front_patch(mb, body, 0.0, 0.64, (0.86, 0.86), (0.9, 0.9), "trim", off=0.009, nu=8, nv=1)
    front_patch(mb, body, 0.6, 0.9, (0.84, 0.87), (0.93, 0.95), "housing", off=0.006, nu=6, nv=2)
    front_patch(mb, body, 0.63, 0.88, (0.875, 0.895), (0.9, 0.915), "head", off=0.01, nu=6, nv=1)
    front_patch(mb, body, 0.66, 0.86, (0.48, 0.48), (0.53, 0.53), "head", off=0.008, nu=4, nv=1)
    plate(mb, body, 0.36, True)
    # 後ろ：縦長のテール
    for s_ in (-1, 1):   # 縦長のテール（後ろの柱に沿って）
        ax_box(mb, (s_ * 0.6, 1.36, -2.43), (0.065, 0.3, 0.04), "redlens")
        ax_box(mb, (s_ * 0.6, 1.25, -2.473), (0.04, 0.14, 0.004), "tail")
        ax_box(mb, (s_ * 0.6, 1.52, -2.473), (0.04, 0.08, 0.004), "amber")
    front_patch(mb, body, 0.5, 0.86, (0.92, 0.92), (1.0, 1.0), "redlens", off=0.006, nu=6, nv=1, front=False)
    front_patch(mb, body, 0.0, 0.5, (0.9, 0.9), (0.95, 0.95), "trim", off=0.006, nu=6, nv=1, front=False)
    plate(mb, body, 0.72, False)
    front_patch(mb, body, 0.0, 0.85, (0.36, 0.36), (0.44, 0.44), "black", off=0.005, nu=8, nv=1, front=False)
    for z in (-1.48, 1.5):
        wheel_well(mb, z, 0.39, 0.33, 0.66, 0.88)
        for x in (-0.8, 0.8):
            wheel(mb, x, z, 0.33, 0.225, spokes=6)
    wiper(mb, gh, 1.72, -0.6, 0.0)
    wiper(mb, gh, 1.72, 0.05, 0.6)
    for s in (-1, 1):
        mb.box((s * 0.62, 1.935, -0.6), (0.03, 0.04, 2.4), "black")   # ルーフレール
    return mb


def kei(name):
    mb = MeshBuilder(name, smooth_angle=42.0)
    zr, zf, W = -1.695, 1.695, 0.737
    arches = [(1.13, 0.33, 0.28), (-1.13, 0.33, 0.28)]
    top = curve([(-1.695, 0.95), (-1.62, 1.0), (-1.2, 1.02), (0.85, 1.01), (1.25, 0.97), (1.55, 0.9), (1.695, 0.76)])
    bot = with_arches(curve([(-1.695, 0.42), (-1.58, 0.31), (1.58, 0.30), (1.695, 0.40)]), arches)
    wf = plan_w(W, zr, zf, 0.3, 0.16)
    body = Shell(zr, zf, bot, top, wf, lambda z: wf(z) - 0.025, rb=0.11, rt=0.08, bulge=0.012, crown=0.01,
                 step=0.06, dense=[(zf - 0.35, zf, 0.02), (zr, zr + 0.2, 0.02)] + arch_dense(arches))
    body.build(mb, lower_mat, "paint", "paint")
    roof = curve([(-1.66, 1.025), (-1.63, 1.55), (-1.56, 1.76), (-1.2, 1.79), (0.55, 1.8), (0.85, 1.72), (1.12, 1.4), (1.28, 1.02)])
    gh = Shell(-1.66, 1.28, lambda z: top(z) - 0.015, roof, lambda z: wf(z) - 0.05, lambda z: wf(z) - 0.05 - 0.08,
               rb=0.01, rt=0.1, bulge=0.006, crown=0.02, step=0.05, dense=[(-1.66, -1.5, 0.02), (1.1, 1.28, 0.02)])
    gh.build(mb, gh_mat_factory([(-0.08, -0.01), (-1.66, -1.56)]), "glass", "black")
    seam(mb, body, 0.92, 0.42, top(0.92) - 0.02)
    seam(mb, body, -0.05, 0.32, top(-0.05) - 0.02)
    handle(mb, body, 0.25, 0.92)
    handle(mb, body, -0.7, 0.92)
    mirror(mb, body, 1.05, 1.06, 1, size=0.85)
    mirror(mb, body, 1.05, 1.06, -1, size=0.85)
    front_patch(mb, body, 0.0, 0.36, (0.66, 0.66), (0.74, 0.74), "trim", off=0.006, nu=4, nv=1)
    front_patch(mb, body, 0.38, 0.66, (0.66, 0.66), (0.86, 0.84), "housing", off=0.006, nu=6, nv=3)
    front_patch(mb, body, 0.42, 0.62, (0.72, 0.72), (0.8, 0.79), "head", off=0.01, nu=4, nv=2)
    front_patch(mb, body, 0.0, 0.45, (0.36, 0.36), (0.48, 0.48), "black", off=0.005, nu=4, nv=1)
    plate(mb, body, 0.56, True, kei=True)
    for s_ in (-1, 1):
        ax_box(mb, (s_ * 0.56, 1.06, -1.665), (0.065, 0.2, 0.045), "redlens")
        ax_box(mb, (s_ * 0.56, 0.98, -1.712), (0.042, 0.08, 0.004), "tail")
        ax_box(mb, (s_ * 0.56, 1.16, -1.712), (0.042, 0.06, 0.004), "amber")
    plate(mb, body, 0.66, False, kei=True)
    for z in (-1.13, 1.13):
        wheel_well(mb, z, 0.31, 0.28, 0.52, 0.71)
        for x in (-0.65, 0.65):
            wheel(mb, x, z, 0.28, 0.165, spokes=0)
    wiper(mb, gh, 1.22, -0.45, 0.0)
    wiper(mb, gh, 1.22, 0.05, 0.45)
    return mb


def box_truck(name):
    mb = MeshBuilder(name, bevel=0.008, smooth_angle=42.0)
    W = 0.94
    zr, zf = 1.95, 3.42
    arches = [(2.75, 0.45, 0.38)]
    top = curve([(1.95, 2.12), (2.9, 2.13), (3.2, 2.09), (3.36, 1.98), (3.42, 1.8)])
    bot = with_arches(curve([(1.95, 0.7), (3.2, 0.68), (3.42, 0.62)]), arches)
    wf = plan_w(W, zr, zf, 0.2, 0.03)
    cab = Shell(zr, zf, bot, top, wf, lambda z: wf(z) - 0.06, rb=0.05, rt=0.14, bulge=0.012, crown=0.02,
                step=0.06, dense=[(zf - 0.25, zf, 0.015)] + arch_dense(arches))
    cab.build(mb, lower_mat, "paint", "paint")
    # フロントガラスとサイドウインドウ
    front_patch(mb, cab, 0.0, 0.82, (1.32, 1.32), (1.98, 1.96), "glass", off=0.005, nu=8, nv=5)
    front_patch(mb, cab, 0.0, 0.86, (1.29, 1.29), (1.32, 1.32), "black", off=0.005, nu=8, nv=1)
    side_patch(mb, cab, 2.4, 3.22, (1.32, 1.32), (1.98, 1.95), "glass", off=0.005, nu=8, nv=4)
    side_patch(mb, cab, 2.32, 2.4, (1.32, 1.32), (1.98, 1.98), "black", off=0.005, nu=1, nv=4)
    seam(mb, cab, 2.32, 0.75, 2.02)
    seam(mb, cab, 3.24, 0.75, 1.98)
    handle(mb, cab, 2.5, 1.2)
    # 前：グリル帯、ライト、バンパー
    front_patch(mb, cab, 0.0, 0.7, (0.98, 0.98), (1.2, 1.2), "black", off=0.005, nu=8, nv=2)
    for y in (1.03, 1.09, 1.15):
        front_patch(mb, cab, 0.0, 0.68, (y, y), (y + 0.012, y + 0.012), "trim", off=0.009, nu=6, nv=1)
    front_patch(mb, cab, 0.62, 0.92, (0.96, 0.96), (1.2, 1.2), "housing", off=0.006, nu=6, nv=2)
    front_patch(mb, cab, 0.66, 0.88, (1.0, 1.0), (1.16, 1.16), "head", off=0.01, nu=4, nv=2)
    front_patch(mb, cab, 0.8, 0.93, (0.88, 0.88), (0.94, 0.94), "amber", off=0.008, nu=3, nv=1)
    mb.box((0, 0.66, 3.42), (1.9, 0.26, 0.14), "plastic")
    mb.box((0, 0.66, 3.495), (0.36, 0.18, 0.012), "plate")
    for s in (-1, 1):
        x = s * 1.0
        mb.cyl("y", (x, 1.65, 3.2), 0.012, 0.6, "black", 8)
        ax_box(mb, (x + s * 0.06, 1.68, 3.2), (0.04, 0.16, 0.08), "black")
        ax_box(mb, (x + s * 0.06, 1.68, 3.115), (0.035, 0.15, 0.004), "glass")
    # 荷台の箱（アルミバン）
    mb.box((0, 2.08, -0.8), (2.0, 2.2, 5.2), "cargo")
    for z in frange2(-3.2, 1.6, 0.4):
        mb.both((1.004, 2.08, z), (0.012, 2.12, 0.035), "cargo")
    mb.both((1.01, 3.15, -0.8), (0.03, 0.06, 5.22), "trim")
    mb.both((1.01, 1.0, -0.8), (0.03, 0.06, 5.22), "trim")
    for z in (1.8, -3.4):
        mb.both((0.99, 2.08, z), (0.05, 2.2, 0.05), "trim")
    mb.box((0, 2.08, -3.41), (0.02, 2.1, 0.02), "black")
    for x in (-0.6, -0.2, 0.2, 0.6):
        mb.cyl("y", (x, 2.0, -3.43), 0.015, 1.9, "trim", 8)
    mb.box((0, 0.84, -0.6), (1.5, 0.16, 6.0), "black")             # フレーム
    mb.both((0.95, 0.75, -2.25), (0.3, 0.04, 1.1), "black")        # 後輪の泥よけ
    mb.both((0.78, 0.86, -3.43), (0.28, 0.12, 0.04), "redlens")
    mb.both((0.72, 0.86, -3.455), (0.12, 0.08, 0.02), "tail")
    mb.both((0.88, 0.86, -3.455), (0.06, 0.08, 0.02), "amber")
    mb.box((0, 0.66, -3.42), (1.8, 0.1, 0.08), "black")
    mb.box((0, 0.8, -3.46), (0.36, 0.18, 0.02), "plate")
    mb.cyl("z", (-0.75, 0.62, 0.2), 0.2, 0.8, "trim", 18)          # 燃料タンク
    mb.box((0.75, 0.66, 0.4), (0.4, 0.3, 0.5), "black")
    for x in (-0.8, 0.8):
        wheel(mb, x, 2.75, 0.38, 0.24, spokes=0)
        wheel(mb, x, -2.25, 0.38, 0.22, spokes=0)
        wheel(mb, x * 0.71, -2.25, 0.38, 0.22, inner=True)
    wheel_well(mb, 2.75, 0.43, 0.38, 0.7, 0.92)
    return mb


def bus(name):
    mb = MeshBuilder(name, bevel=0.006, smooth_angle=42.0)
    zr, zf, W = -5.75, 5.75, 1.245
    arches = [(3.9, 0.56, 0.48), (-3.0, 0.56, 0.48)]
    top = curve([(-5.75, 3.0), (-5.68, 3.16), (-5.4, 3.24), (5.35, 3.24), (5.66, 3.17), (5.75, 3.02)])
    bot = with_arches(curve([(-5.75, 0.48), (-5.5, 0.33), (5.5, 0.33), (5.75, 0.46)]), arches)
    wf = plan_w(W, zr, zf, 0.3, 0.25)
    body = Shell(zr, zf, bot, top, wf, lambda z: wf(z) - 0.03, rb=0.1, rt=0.28, bulge=0.012, crown=0.03,
                 step=0.15, dense=[(zf - 0.35, zf, 0.03), (zr, zr + 0.3, 0.03)] + arch_dense(arches))
    body.build(mb, lower_mat, "paint", "paint")
    # 側面の窓（左右）と柱
    side_patch(mb, body, -5.35, 4.4, (1.55, 1.55), (2.85, 2.85), "glass", off=0.006, nu=40, nv=4)
    for z in frange2(-5.0, 4.0, 1.3):
        side_patch(mb, body, z - 0.04, z + 0.04, (1.55, 1.55), (2.85, 2.85), "black", off=0.01, nu=1, nv=4)
    side_patch(mb, body, -5.35, 4.4, (1.5, 1.5), (1.55, 1.55), "black", off=0.006, nu=40, nv=1)
    side_patch(mb, body, -5.35, 4.4, (2.85, 2.85), (2.9, 2.9), "black", off=0.006, nu=40, nv=1)
    side_patch(mb, body, 4.5, 5.45, (1.4, 1.4), (2.85, 2.85), "glass", off=0.006, nu=6, nv=4, sides=(1,))
    # 乗降口（左側 = -x）：2枚の縦長の扉
    side_patch(mb, body, 4.5, 5.5, (0.42, 0.42), (2.88, 2.88), "black", off=0.005, nu=6, nv=8, sides=(-1,))
    for (z0, z1) in ((4.55, 4.98), (5.02, 5.45)):
        side_patch(mb, body, z0, z1, (0.5, 0.5), (2.82, 2.82), "glass", off=0.009, nu=3, nv=8, sides=(-1,))
    # 前面：大きなフロントガラス、行先表示、ライト
    front_patch(mb, body, 0.0, 1.14, (1.25, 1.25), (2.7, 2.7), "glass", off=0.006, nu=8, nv=5)
    front_patch(mb, body, 0.0, 1.18, (1.2, 1.2), (1.25, 1.25), "black", off=0.006, nu=8, nv=1)
    front_patch(mb, body, 0.0, 0.78, (2.76, 2.76), (3.02, 3.02), "black", off=0.006, nu=6, nv=1)
    front_patch(mb, body, 0.0, 0.72, (2.8, 2.8), (2.98, 2.98), "amber", off=0.01, nu=6, nv=1)
    front_patch(mb, body, 0.0, 0.5, (0.55, 0.55), (0.9, 0.9), "black", off=0.005, nu=6, nv=2)
    for y in (0.62, 0.72, 0.82):
        front_patch(mb, body, 0.0, 0.48, (y, y), (y + 0.015, y + 0.015), "trim", off=0.009, nu=6, nv=1)
    front_patch(mb, body, 0.75, 1.15, (0.6, 0.6), (0.82, 0.82), "housing", off=0.006, nu=6, nv=2)
    for x in (0.84, 1.04):
        front_patch(mb, body, x - 0.07, x + 0.07, (0.64, 0.64), (0.78, 0.78), "head", off=0.01, nu=3, nv=2)
    plate(mb, body, 0.45, True)
    mb.box((0, 0.42, 5.76), (2.3, 0.18, 0.08), "plastic")
    # 後ろ：エンジンの格子、縦のテール、後ろの窓
    front_patch(mb, body, 0.0, 1.0, (2.3, 2.3), (2.9, 2.9), "glass", off=0.006, nu=6, nv=3, front=False)
    front_patch(mb, body, 0.0, 0.85, (0.6, 0.6), (1.3, 1.3), "black", off=0.005, nu=6, nv=3, front=False)
    for y in frange2(0.65, 1.25, 0.08):
        front_patch(mb, body, 0.0, 0.83, (y, y), (y + 0.02, y + 0.02), "paint", off=0.009, nu=6, nv=1, front=False)
    front_patch(mb, body, 0.95, 1.17, (0.7, 0.7), (1.6, 1.6), "redlens", off=0.006, nu=3, nv=5, front=False)
    front_patch(mb, body, 0.98, 1.14, (0.8, 0.8), (1.0, 1.0), "tail", off=0.01, nu=2, nv=2, front=False)
    front_patch(mb, body, 0.98, 1.14, (1.3, 1.3), (1.5, 1.5), "tail", off=0.01, nu=2, nv=2, front=False)
    front_patch(mb, body, 0.98, 1.14, (1.08, 1.08), (1.22, 1.22), "amber", off=0.01, nu=2, nv=1, front=False)
    plate(mb, body, 0.5, False)
    # 屋根のエアコン
    mb.box((0, 3.3, 0.6), (1.6, 0.16, 2.6), "paint")
    mb.box((0, 3.39, 0.6), (1.4, 0.03, 2.2), "plastic")
    # バックミラー（前へ突き出す）
    for s in (-1, 1):
        mb.cyl("z", (s * 1.18, 2.85, 5.9), 0.02, 0.4, "black", 8)
        mb.cyl("y", (s * 1.18, 2.55, 6.08), 0.02, 0.6, "black", 8)
        ax_box(mb, (s * 1.18, 2.2, 6.1), (0.1, 0.2, 0.05), "black")
        ax_box(mb, (s * 1.18, 2.2, 6.048), (0.09, 0.18, 0.004), "glass")
    for z, rear in ((3.9, False), (-3.0, True)):
        wheel_well(mb, z, 0.54, 0.48, 0.9, 1.23)
        for x in (-1.0, 1.0):
            wheel(mb, x, z, 0.48, 0.3, spokes=0)
            if rear:
                wheel(mb, x * 0.72, z, 0.48, 0.28, inner=True)
    side_patch(mb, body, -5.4, 5.4, (0.86, 0.86), (0.98, 0.98), "black", off=0.005, nu=40, nv=1)   # 帯
    return mb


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
    builders = [sedan("Car_Sedan"), minivan("Car_Minivan"), kei("Car_Kei"), sedan("Car_Taxi", taxi=True),
                box_truck("Car_BoxTruck"), bus("Car_Bus")]
    for mb in builders:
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
