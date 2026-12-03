"""
デコトラの運転席（キャブ）。make_dekotora.py から呼ばれる（単体では実行しない）。

作る物（オブジェクト名を Unity 側が見ている）:
  CabShell       キャブの外板。窓の部分に穴が開いている
  CabGlass       フロントガラスとサイドガラス（Unity で半透明にする）
  Interior       内張り（天井・壁・床・ピラー）。車内側を向く
  InteriorProps  ダッシュボード、メーター、シート、シフトノブ、フリンジ、カーテン など
  SteeringWheel  ハンドル（Unity で回す）
  NeedleSpeed / NeedleTach / NeedleFuel   メーターの針（Unity で回す）
  Chandelier     シャンデリア（Unity で揺らす）

回転の中心（Unity 側の定数と同じ値）:
  ハンドル中心 WHEEL_C、回転軸 WHEEL_N
  メーター中心 SPEED_C / TACH_C / FUEL_C（軸は車の後ろ向き -Z）
  シャンデリアの吊り元 CHANDELIER_P
座標は Unity の向き（x=右, y=上, z=前）、原点は接地面の中心。
"""

import math

import bmesh
import bpy
from mathutils import Vector

from make_dekotora import MeshBuilder, to_blender, frange

# ---- キャブの寸法（外板）----
W = 1.22                  # 半幅
Z_BACK = 3.25
Y_BOTTOM, Y_ROOF = 0.85, 3.05
WIN_Y0, WIN_Y1 = 2.08, 2.88               # サイドウィンドウの上下
WIN_SMALL = (3.47, 3.77)
WIN_BIG = (3.82, 4.78)
WS_Y0, WS_Y1, WS_X = 2.06, 2.94, 1.08     # フロントガラス

# ---- 内張りの寸法 ----
WI = 1.17
Z_BACK_I = 3.30
Y_FLOOR, Y_CEIL = 1.05, 3.0

# ---- 動く部品の中心（Unity 側と同じ値）----
EYE = (0.55, 2.42, 3.62)
WHEEL_C = (0.55, 1.74, 4.12)
_n = Vector((0.0, 0.766, -0.643)).normalized()
WHEEL_N = (_n.x, _n.y, _n.z)
SPEED_C = (0.74, 1.77, 4.372)
TACH_C = (0.36, 1.77, 4.372)
FUEL_C = (0.55, 1.70, 4.372)
CHANDELIER_P = (-0.05, 3.0, 4.25)


def fz(y):
    """外板の前面（y の高さでの z）。下半分はほぼ垂直、上はフロントガラスの傾き。"""
    if y <= 1.95:
        return 5.0 + (y - Y_BOTTOM) * (0.03 / 1.1)
    return 5.03 - (y - 1.95) * (0.17 / 1.1)


def fz_i(y):
    return fz(y) - 0.05


# =============================================================================
# 形を作る道具
# =============================================================================
def poly(mb, pts, mat, tile=None, uv_axes=None):
    """平らな多角形1枚。tile を渡すとテクスチャ用の UV を付ける（uv_axes = 2本の向き）。"""
    uvs = None
    if tile is not None:
        o = Vector(pts[0])
        ax_u, ax_v = Vector(uv_axes[0]), Vector(uv_axes[1])
        uvs = [[((Vector(p) - o).dot(ax_u) / tile, (Vector(p) - o).dot(ax_v) / tile) for p in pts]]
    mb._add(pts, [tuple(range(len(pts)))], mat, uvs=uvs)


def side_poly(mb, x, zy, mat, tile=None):
    pts = [(x, y, z) for (z, y) in zy]
    poly(mb, pts, mat, tile, ((0, 0, 1), (0, 1, 0)))


def box_uv(mb, center, size, mat, tile=0.18):
    """UV 付きの箱（金華山などの模様を貼る用）。"""
    cx, cy, cz = center
    hx, hy, hz = size[0] / 2.0, size[1] / 2.0, size[2] / 2.0
    p = [
        (cx - hx, cy - hy, cz - hz), (cx + hx, cy - hy, cz - hz), (cx + hx, cy + hy, cz - hz), (cx - hx, cy + hy, cz - hz),
        (cx - hx, cy - hy, cz + hz), (cx + hx, cy - hy, cz + hz), (cx + hx, cy + hy, cz + hz), (cx - hx, cy + hy, cz + hz),
    ]
    faces = [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6), (1, 2, 6, 5), (0, 3, 7, 4)]
    uvs = []
    for f in faces:
        q = [Vector(p[i]) for i in f]
        e1 = (q[1] - q[0]).normalized() if (q[1] - q[0]).length > 1e-6 else Vector((1, 0, 0))
        n = (q[1] - q[0]).cross(q[3] - q[0])
        e2 = n.cross(e1).normalized() if n.length > 1e-6 else Vector((0, 1, 0))
        uvs.append([((v - q[0]).dot(e1) / tile, (v - q[0]).dot(e2) / tile) for v in q])
    mb._add(p, faces, mat, uvs=uvs)


def prism_uv(mb, profile, x0, x1, mat, tile=0.3, cap_mat=None):
    """側面形状 (z, y) を左右に押し出した柱（UV 付き）。"""
    n = len(profile)
    pts = [(x0, y, z) for (z, y) in profile] + [(x1, y, z) for (z, y) in profile]
    faces, uvs, mats = [], [], []
    acc = 0.0
    for i in range(n):
        j = (i + 1) % n
        seg = math.hypot(profile[j][0] - profile[i][0], profile[j][1] - profile[i][1])
        faces.append((i, j, n + j, n + i))
        uvs.append([(x0 / tile, acc / tile), (x0 / tile, (acc + seg) / tile), (x1 / tile, (acc + seg) / tile), (x1 / tile, acc / tile)])
        mats.append(mat)
        acc += seg
    for cap in (tuple(range(n)), tuple(range(n, 2 * n))):
        faces.append(cap)
        uvs.append([(profile[i % n][0] / tile, profile[i % n][1] / tile) for i in cap])
        mats.append(cap_mat or mat)
    mb._add(pts, faces, mats, uvs=uvs)


def obox(mb, center, axes, half, mat):
    """向きを指定した箱。axes = 3本の単位ベクトル、half = 各方向の半分の長さ。"""
    c = Vector(center)
    a = [Vector(v) * h for v, h in zip(axes, half)]
    pts = []
    for k in range(8):
        sx = 1 if k & 1 else -1
        sy = 1 if k & 2 else -1
        sz = 1 if k & 4 else -1
        pts.append(tuple(c + a[0] * sx + a[1] * sy + a[2] * sz))
    faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    mb._add(pts, faces, mat)


def torus(mb, center, normal, radius, tube, mat, seg=36, sides=8):
    c = Vector(center)
    n = Vector(normal).normalized()
    e1 = Vector((1, 0, 0)) if abs(n.x) < 0.9 else Vector((0, 1, 0))
    e1 = (e1 - n * e1.dot(n)).normalized()
    e2 = n.cross(e1).normalized()
    pts = []
    for i in range(seg):
        th = 2 * math.pi * i / seg
        d = e1 * math.cos(th) + e2 * math.sin(th)
        for j in range(sides):
            ph = 2 * math.pi * j / sides
            pts.append(tuple(c + d * (radius + tube * math.cos(ph)) + n * (tube * math.sin(ph))))
    faces = []
    for i in range(seg):
        for j in range(sides):
            a = i * sides + j
            b = ((i + 1) % seg) * sides + j
            cc = ((i + 1) % seg) * sides + (j + 1) % sides
            d = i * sides + (j + 1) % sides
            faces.append((a, b, cc, d))
    mb._add(pts, faces, mat)


def disc(mb, center, normal, radius, thick, mat, seg=20):
    """法線方向に厚みのある円盤（ハンドルの中心など）。"""
    c = Vector(center)
    n = Vector(normal).normalized()
    e1 = Vector((1, 0, 0)) if abs(n.x) < 0.9 else Vector((0, 1, 0))
    e1 = (e1 - n * e1.dot(n)).normalized()
    e2 = n.cross(e1).normalized()
    pts = []
    for side in (-0.5, 0.5):
        for i in range(seg):
            th = 2 * math.pi * i / seg
            pts.append(tuple(c + (e1 * math.cos(th) + e2 * math.sin(th)) * radius + n * (thick * side)))
    faces = [tuple(range(seg)), tuple(range(seg, 2 * seg))]
    for i in range(seg):
        j = (i + 1) % seg
        faces.append((i, j, seg + j, seg + i))
    mb._add(pts, faces, mat)


def crystal(mb, center, size, mat, elong=1.6):
    """カットガラス風の雫（縦長の八面体）。"""
    cx, cy, cz = center
    r = size / 2.0
    pts = [(cx + r, cy, cz), (cx, cy, cz + r), (cx - r, cy, cz), (cx, cy, cz - r), (cx, cy + r * 0.8, cz), (cx, cy - r * elong, cz)]
    faces = [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4), (1, 0, 5), (2, 1, 5), (3, 2, 5), (0, 3, 5)]
    mb._add(pts, faces, mat)


def orient_open_faces(obj, ref):
    """閉じていない板（文字盤など）だけ、基準点の方を向かせる。閉じた立体はそのまま。"""
    me = obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    r = Vector(to_blender(ref))
    flip = []
    for f in bm.faces:
        if all(len(e.link_faces) == 2 for e in f.edges):
            continue
        if f.normal.dot(r - f.calc_center_median()) < 0:
            flip.append(f)
    if flip:
        bmesh.ops.reverse_faces(bm, faces=flip)
    bm.to_mesh(me)
    bm.free()
    me.update()


def create_oriented(mb, collection, materials, parent, ref, outward):
    """開いた面（板）の向きを、基準点から見て外向き / 内向きにそろえて作る。"""
    obj = mb.create(collection, materials, parent, fix_normals=False)
    me = obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    r = Vector(to_blender(ref))
    flip = []
    for f in bm.faces:
        d = f.calc_center_median() - r
        facing_out = f.normal.dot(d) > 0
        if facing_out != outward:
            flip.append(f)
    if flip:
        bmesh.ops.reverse_faces(bm, faces=flip)
    bm.to_mesh(me)
    bm.free()
    me.update()
    return obj


# =============================================================================
# キャブ
# =============================================================================
def build_shell(collection, materials, root):
    """外板。角を丸めた箱を、高さ方向に断面を重ねて作る。窓の部分は穴（ガラスは CabGlass）。"""
    RF, RB, RR = 0.10, 0.05, 0.09        # 前の角・後ろの角・屋根の縁の丸み
    seg = 6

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
        for i in range(seg + 1):                  # 後ろの角
            a = -math.pi / 2 + (math.pi / 2) * i / seg
            right.append((w - rb + rb * math.cos(a), zb + rb + rb * math.sin(a)))
        zmax = zf_ - rf
        for idx, zz in enumerate((WIN_SMALL[0], WIN_SMALL[1], WIN_BIG[0], WIN_BIG[1])):   # 窓の前後の位置
            right.append((w, min(zz, zmax - 0.02 * (4 - idx))))
        for i in range(seg + 1):                  # 前の角
            a = (math.pi / 2) * i / seg
            right.append((w - rf + rf * math.cos(a), zmax + rf * math.sin(a)))
        for xx in (WS_X, 0.55):
            right.append((min(xx, w - rf - 0.002), zf_))
        right.append((0.0, zf_))
        left = [(-x, z) for (x, z) in reversed(right[1:-1])]
        return [(x, y, z) for (x, z) in right + left]

    ys = [Y_BOTTOM, 1.4, 1.95, WS_Y0, WIN_Y0, 2.3, 2.5, 2.7, WIN_Y1, WS_Y1]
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
            # 窓の穴
            if abs(cx) > W - 0.02 and WIN_Y0 < cy < WIN_Y1 and (WIN_SMALL[0] < cz < WIN_SMALL[1] or WIN_BIG[0] < cz < WIN_BIG[1]):
                continue
            if cz > fz(cy) - 0.03 and abs(cx) < WS_X and WS_Y0 < cy < WS_Y1:
                continue
            faces.append((i * n + k, i * n + j, (i + 1) * n + j, (i + 1) * n + k))
            mats.append("cab")
    last = (len(rings) - 1) * n
    faces.append(tuple(range(last, last + n)))      # 屋根
    mats.append("cab")
    faces.append(tuple(range(n)))                    # 底
    mats.append("chassis")
    mb = MeshBuilder("CabShell", smooth_angle=50.0)
    mb._add(pts, faces, mats)
    create_oriented(mb, collection, materials, root, (0.0, 1.95, 4.1), outward=True)

    # 窓のゴム枠・雨どい・ドアの見切り
    t = MeshBuilder("CabTrim", bevel=0.004)
    for sx in (-1, 1):
        x = sx * (W + 0.006)
        for (z0, z1) in (WIN_SMALL, WIN_BIG):
            t.box((x, WIN_Y0 - 0.012, (z0 + z1) / 2), (0.014, 0.024, z1 - z0 + 0.048), "rubber")
            t.box((x, WIN_Y1 + 0.012, (z0 + z1) / 2), (0.014, 0.024, z1 - z0 + 0.048), "rubber")
            t.box((x, (WIN_Y0 + WIN_Y1) / 2, z0 - 0.012), (0.014, WIN_Y1 - WIN_Y0, 0.024), "rubber")
            t.box((x, (WIN_Y0 + WIN_Y1) / 2, z1 + 0.012), (0.014, WIN_Y1 - WIN_Y0, 0.024), "rubber")
        t.box((sx * (W - 0.01), Y_ROOF - 0.035, (Z_BACK + 4.7) / 2), (0.03, 0.025, 4.7 - Z_BACK), "chrome")   # 雨どい
    # フロントガラスの枠
    for (y0, y1) in ((WS_Y0 - 0.02, WS_Y0 + 0.005), (WS_Y1 - 0.005, WS_Y1 + 0.02)):
        yc = (y0 + y1) / 2
        t.box((0, yc, fz(yc) + 0.01), (2 * WS_X + 0.05, y1 - y0, 0.02), "rubber")
    for sx in (-1, 1):
        ym = (WS_Y0 + WS_Y1) / 2
        zt, zb = fz(WS_Y1), fz(WS_Y0)
        ang = math.atan2(zb - zt, WS_Y1 - WS_Y0)
        t.obox((sx * (WS_X + 0.012), ym, (zt + zb) / 2 + 0.01),
               ((1, 0, 0), (0, math.cos(ang), -math.sin(ang)), (0, math.sin(ang), math.cos(ang))),
               (0.014, (WS_Y1 - WS_Y0) / 2 / math.cos(ang) + 0.02, 0.01), "rubber")
    t.create(collection, materials, root)


def build_glass(collection, materials, root):
    g = MeshBuilder("CabGlass")
    g.prism([(5.027, 2.06), (5.042, 2.06), (4.892, 2.94), (4.877, 2.94)], -WS_X, WS_X, "glass_cab")
    for s in (-1, 1):
        g.box((s * 1.226, 2.48, 4.3), (0.02, 0.8, 0.96), "glass_cab")
        g.box((s * 1.226, 2.48, 3.62), (0.02, 0.8, 0.3), "glass_cab")
    g.create(collection, materials, root)


def lathe_axis(mb, base, axis, profile, mat, seg=20, tile=None):
    """任意の向きの軸まわりの回転体。profile = [(軸方向の距離, 半径)]。tile を渡すと UV を付ける。"""
    b = Vector(base)
    n = Vector(axis).normalized()
    e1 = Vector((1, 0, 0)) if abs(n.x) < 0.9 else Vector((0, 1, 0))
    e1 = (e1 - n * e1.dot(n)).normalized()
    e2 = n.cross(e1).normalized()
    pts, uvs_pt = [], []
    acc = 0.0
    for k, (t, r) in enumerate(profile):
        if k > 0:
            acc += math.hypot(t - profile[k - 1][0], r - profile[k - 1][1])
        for i in range(seg + 1):
            th = 2 * math.pi * i / seg
            pts.append(tuple(b + n * t + (e1 * math.cos(th) + e2 * math.sin(th)) * r))
            uvs_pt.append((i / seg * 2 * math.pi * 0.12 / (tile or 1), acc / (tile or 1)))
    faces, uvs = [], []
    w = seg + 1
    for k in range(len(profile) - 1):
        for i in range(seg):
            a, bb, c, d = k * w + i, k * w + i + 1, (k + 1) * w + i + 1, (k + 1) * w + i
            faces.append((a, bb, c, d))
            uvs.append([uvs_pt[a], uvs_pt[bb], uvs_pt[c], uvs_pt[d]])
    mb._add(pts, faces, mat, uvs=uvs if tile else None)


def flower_cluster(mb, center, radius, count=46, seed=1):
    """花のコサージュ：球の表面に、外を向いた花びらを重ねる。"""
    rnd = __import__("random").Random(seed)
    c = Vector(center)
    golden = math.pi * (3 - math.sqrt(5))
    for i in range(count):
        y = 1 - (i + 0.5) / count * 2
        r = math.sqrt(max(0.0, 1 - y * y))
        th = golden * i
        d = Vector((math.cos(th) * r, y, math.sin(th) * r))
        tilt = Vector((rnd.uniform(-0.4, 0.4), rnd.uniform(-0.4, 0.4), rnd.uniform(-0.4, 0.4)))
        nrm = (d + tilt).normalized()
        mat = "petal" if i % 3 else "petal_light"
        disc(mb, tuple(c + d * radius * rnd.uniform(0.8, 1.0)), tuple(nrm), radius * rnd.uniform(0.3, 0.42), 0.004, mat, 10)
    disc(mb, tuple(c), (0, 1, 0), radius * 0.75, radius * 1.3, "petal", 12)   # 芯（すき間を埋める）


def crystal_strand(mb, top, length, beads=4, drop=0.05):
    """天井から下がるクリスタルの吊り飾り。"""
    x, y, z = top
    mb.box((x, y - length * 0.5, z), (0.004, length, 0.004), "gold")
    for k in range(beads):
        crystal(mb, (x, y - length * (k + 1) / (beads + 1), z), 0.018, "crystal", 1.2)
    crystal(mb, (x, y - length - drop * 0.4, z), drop, "crystal", 2.2)


def maneki_neko(mb, base, scale=1.0):
    """金の招き猫（ダッシュボードの置物）。運転手の方を向く。"""
    x, y, z = base
    s = scale
    mb.lathe("y", (x, y, z), [(0.0, 0.0), (0.0, 0.055 * s), (0.04 * s, 0.06 * s), (0.09 * s, 0.05 * s), (0.11 * s, 0.035 * s), (0.115 * s, 0.0)],
             ["gold"] * 5, 16)
    mb.lathe("y", (x, y + 0.15 * s, z), [(-0.05 * s, 0.0), (-0.045 * s, 0.03 * s), (-0.02 * s, 0.05 * s), (0.02 * s, 0.05 * s), (0.045 * s, 0.03 * s), (0.05 * s, 0.0)],
             ["gold"] * 5, 16)
    for sx in (-1, 1):
        crystal(mb, (x + sx * 0.03 * s, y + 0.2 * s, z), 0.03 * s, "gold", -0.4)
    mb.box((x + 0.05 * s, y + 0.17 * s, z - 0.02 * s), (0.025 * s, 0.07 * s, 0.025 * s), "gold")     # 上げた手
    mb.box((x, y + 0.06 * s, z - 0.058 * s), (0.04 * s, 0.03 * s, 0.006 * s), "red")              # 小判の代わりの赤い前掛け
    mb.box((x, y + 0.11 * s, z - 0.05 * s), (0.06 * s, 0.01 * s, 0.01 * s), "red")


def daruma(mb, base, scale=1.0):
    x, y, z = base
    s = scale
    mb.lathe("y", (x, y, z), [(0.0, 0.0), (0.0, 0.04 * s), (0.03 * s, 0.055 * s), (0.07 * s, 0.05 * s), (0.1 * s, 0.03 * s), (0.11 * s, 0.0)],
             ["red"] * 5, 16)
    disc(mb, (x, y + 0.07 * s, z - 0.042 * s), (0, 0.15, -1), 0.026 * s, 0.006, "white", 14)
    for sx in (-1, 1):
        disc(mb, (x + sx * 0.01 * s, y + 0.075 * s, z - 0.046 * s), (0, 0.15, -1), 0.005 * s, 0.003, "dash", 8)


def plush_cat(mb, top):
    """黒い猫のマスコット（吊り下げ）。"""
    x, y, z = top
    mb.box((x, y - 0.04, z), (0.004, 0.08, 0.004), "gold")
    mb.lathe("y", (x, y - 0.16, z), [(-0.045, 0.0), (-0.04, 0.03), (0.0, 0.042), (0.04, 0.03), (0.045, 0.0)], ["plush"] * 4, 14)
    mb.lathe("y", (x, y - 0.235, z), [(-0.04, 0.0), (-0.03, 0.035), (0.0, 0.04), (0.03, 0.035), (0.04, 0.0)], ["plush"] * 4, 14)
    for sx in (-1, 1):
        crystal(mb, (x + sx * 0.022, y - 0.12, z), 0.022, "plush", -0.5)
        disc(mb, (x + sx * 0.014, y - 0.155, z - 0.04), (0, 0, -1), 0.008, 0.004, "white", 8)


# =============================================================================
# ふっくらした内張り（ボタン留め）・カーテン・シャンデリア用の道具
# =============================================================================
def tufted(mb, origin, u, v, w, h, inward, cell, depth, mat, tile, diamond=False, sub=7, buttons="gold", base=0.004):
    """ボタン留めのクッション面。origin から u 方向に w、v 方向に h の長方形を、inward（車内側）へ膨らませる。
    diamond=True でひし形（天井）、False で四角（壁）。ボタンは折り目の交点に付ける。"""
    O, U, V, N = Vector(origin), Vector(u).normalized(), Vector(v).normalized(), Vector(inward).normalized()
    cu, cv = max(1, round(w / cell)), max(1, round(h / cell))
    nu, nv = cu * sub, cv * sub
    if diamond:
        nu, nv = max(nu, int(w / 0.02)), max(nv, int(h / 0.02))

    def height(a, b):
        if diamond:
            pp = (a * w + b * h) / cell
            qq = (a * w - b * h) / cell
            f = abs(math.sin(math.pi * pp) * math.sin(math.pi * qq))
        else:
            f = abs(math.sin(math.pi * a * cu) * math.sin(math.pi * b * cv))
        edge = min(a * w, (1 - a) * w, b * h, (1 - b) * h)
        fade = min(1.0, edge / (cell * 0.35))
        return base + depth * (f ** 0.55) * (0.35 + 0.65 * fade)

    pts = []
    for j in range(nv + 1):
        for i in range(nu + 1):
            a, b = i / nu, j / nv
            pts.append(tuple(O + U * (a * w) + V * (b * h) + N * height(a, b)))
    faces, uvs = [], []
    flip = U.cross(V).dot(N) < 0
    for j in range(nv):
        for i in range(nu):
            q = [j * (nu + 1) + i, j * (nu + 1) + i + 1, (j + 1) * (nu + 1) + i + 1, (j + 1) * (nu + 1) + i]
            uv = [((i / nu) * w / tile, (j / nv) * h / tile), (((i + 1) / nu) * w / tile, (j / nv) * h / tile),
                  (((i + 1) / nu) * w / tile, ((j + 1) / nv) * h / tile), ((i / nu) * w / tile, ((j + 1) / nv) * h / tile)]
            if flip:
                q, uv = q[::-1], uv[::-1]
            faces.append(tuple(q))
            uvs.append(uv)
    mb._add(pts, faces, mat, uvs=uvs)
    # ボタン（折り目の交点）
    if buttons:
        spots = []
        if diamond:
            for k in range(-int(h / cell) - 2, int(w / cell) + int(h / cell) + 3):
                for m in range(-int(h / cell) - 2, int(w / cell) + int(h / cell) + 3):
                    if (k + m) % 2:
                        continue
                    x_ = (k + m) * cell / 2.0
                    y_ = (k - m) * cell / 2.0
                    if cell * 0.4 < x_ < w - cell * 0.4 and cell * 0.4 < y_ < h - cell * 0.4:
                        spots.append((x_, y_))
        else:
            for i in range(1, cu):
                for j in range(1, cv):
                    spots.append((i * w / cu, j * h / cv))
        for (x_, y_) in spots:
            c = O + U * x_ + V * y_ + N * (base + 0.002)
            disc(mb, tuple(c), tuple(N), 0.011, 0.012, buttons, 10)


def torus_uv(mb, center, normal, radius, tube, mat, seg=48, sides=12, tile=0.12):
    """UV 付きのドーナツ形（木のハンドルの輪など）。木目が輪に沿って流れる。"""
    c = Vector(center)
    n = Vector(normal).normalized()
    e1 = Vector((1, 0, 0)) if abs(n.x) < 0.9 else Vector((0, 1, 0))
    e1 = (e1 - n * e1.dot(n)).normalized()
    e2 = n.cross(e1).normalized()
    pts = []
    for i in range(seg):
        th = 2 * math.pi * i / seg
        d = e1 * math.cos(th) + e2 * math.sin(th)
        for j in range(sides):
            ph = 2 * math.pi * j / sides
            pts.append(tuple(c + d * (radius + tube * math.cos(ph)) + n * (tube * math.sin(ph))))
    L, T = 2 * math.pi * radius, 2 * math.pi * tube
    faces, uvs = [], []
    for i in range(seg):
        for j in range(sides):
            a = i * sides + j
            b = ((i + 1) % seg) * sides + j
            cc = ((i + 1) % seg) * sides + (j + 1) % sides
            d = i * sides + (j + 1) % sides
            faces.append((a, b, cc, d))
            uvs.append([(i / seg * L / tile, j / sides * T / tile), ((i + 1) / seg * L / tile, j / sides * T / tile),
                        ((i + 1) / seg * L / tile, (j + 1) / sides * T / tile), (i / seg * L / tile, (j + 1) / sides * T / tile)])
    mb._add(pts, faces, mat, uvs=uvs)


def gathered_curtain(mb, x, z, ytop, ybot, ytie, r_top=0.07, r_tie=0.028, r_bot=0.075, mat="kinkazan", pleats=9, seg=36):
    """タッセルで束ねたカーテン（ひだのある柱）。金の房とロープ付き。"""
    rings = 22
    pts, faces, uvs = [], [], []
    for k in range(rings + 1):
        t = k / rings
        y = ytop + (ybot - ytop) * t
        if y > ytie:
            u = (ytop - y) / max(1e-6, ytop - ytie)
            r = r_top + (r_tie - r_top) * (u ** 1.4)
        else:
            u = (ytie - y) / max(1e-6, ytie - ybot)
            r = r_tie + (r_bot - r_tie) * (u ** 0.7)
        for i in range(seg + 1):
            th = 2 * math.pi * i / seg
            rr = r * (1.0 + 0.22 * math.sin(pleats * th) * (0.4 + 0.6 * min(1.0, r / r_top)))
            pts.append((x + math.cos(th) * rr, y, z + math.sin(th) * rr * 0.75))
    w = seg + 1
    for k in range(rings):
        for i in range(seg):
            a = k * w + i
            faces.append((a, a + 1, a + w + 1, a + w))
            uvs.append([(i / seg * 1.2, k / rings * 2.4), ((i + 1) / seg * 1.2, k / rings * 2.4),
                        ((i + 1) / seg * 1.2, (k + 1) / rings * 2.4), (i / seg * 1.2, (k + 1) / rings * 2.4)])
    mb._add(pts, faces, mat, uvs=uvs)
    # 金のロープとタッセル
    torus(mb, (x, ytie, z), (0, 1, 0), r_tie * 1.05, 0.009, "gold", 20, 6)
    torus(mb, (x, ytie - 0.02, z), (0, 1, 0), r_tie * 1.08, 0.007, "gold", 20, 6)
    mb.lathe("y", (x, ytie - 0.03, z), [(0.0, 0.0), (0.0, 0.018), (-0.02, 0.022), (-0.04, 0.014), (-0.05, 0.022), (-0.11, 0.03), (-0.115, 0.0)],
             ["gold"] * 6, 12)


def bead_strand(mb, top, length, bead=0.016, mat="crystal", alt=None, drop=0.0):
    """細い金の糸に、カットクリスタルの粒を並べた房。"""
    x, y, z = top
    n = max(1, int(length / (bead * 1.25)))
    for k in range(n):
        m = alt if (alt and k % 2) else mat
        crystal(mb, (x, y - (k + 0.6) * length / n, z), bead, m, 1.1)
    if drop > 0:
        crystal(mb, (x, y - length - drop * 0.5, z), drop, mat, 2.0)


def build_interior_shell(collection, materials, root):
    """内張り。すべて運転手の目の方を向く板。壁（DT_Botan）・天井と背面（DT_Kinkazan）・床（DT_FloorMat）。生地はガレージで選べる。"""
    mb = MeshBuilder("Interior")
    t = 0.32
    for s in (-1, 1):
        x = s * WI
        side_poly(mb, x, [(Z_BACK_I, Y_FLOOR), (fz_i(Y_FLOOR), Y_FLOOR), (fz_i(1.95), 1.95), (fz_i(WIN_Y0), WIN_Y0), (Z_BACK_I, WIN_Y0)], "botan", t)
        side_poly(mb, x, [(Z_BACK_I, WIN_Y1), (fz_i(WIN_Y1), WIN_Y1), (fz_i(Y_CEIL), Y_CEIL), (Z_BACK_I, Y_CEIL)], "botan", t)
        side_poly(mb, x, [(Z_BACK_I, WIN_Y0), (WIN_SMALL[0], WIN_Y0), (WIN_SMALL[0], WIN_Y1), (Z_BACK_I, WIN_Y1)], "botan", t)
        side_poly(mb, x, [(WIN_SMALL[1], WIN_Y0), (WIN_BIG[0], WIN_Y0), (WIN_BIG[0], WIN_Y1), (WIN_SMALL[1], WIN_Y1)], "botan", t)
        side_poly(mb, x, [(WIN_BIG[1], WIN_Y0), (fz_i(WIN_Y0), WIN_Y0), (fz_i(WIN_Y1), WIN_Y1), (WIN_BIG[1], WIN_Y1)], "botan", t)
        for (z0, z1) in (WIN_SMALL, WIN_BIG):
            poly(mb, [(s * WI, WIN_Y0, z0), (s * W, WIN_Y0, z0), (s * W, WIN_Y0, z1), (s * WI, WIN_Y0, z1)], "chrome")
            poly(mb, [(s * WI, WIN_Y1, z0), (s * W, WIN_Y1, z0), (s * W, WIN_Y1, z1), (s * WI, WIN_Y1, z1)], "dash")
    poly(mb, [(-WI, Y_CEIL, Z_BACK_I), (WI, Y_CEIL, Z_BACK_I), (WI, Y_CEIL, fz_i(Y_CEIL)), (-WI, Y_CEIL, fz_i(Y_CEIL))], "kinkazan", 0.2, ((1, 0, 0), (0, 0, 1)))
    poly(mb, [(-WI, Y_FLOOR, Z_BACK_I), (WI, Y_FLOOR, Z_BACK_I), (WI, Y_CEIL, Z_BACK_I), (-WI, Y_CEIL, Z_BACK_I)], "kinkazan", 0.2, ((1, 0, 0), (0, 1, 0)))
    poly(mb, [(-WI, Y_FLOOR, Z_BACK_I), (WI, Y_FLOOR, Z_BACK_I), (WI, Y_FLOOR, fz_i(Y_FLOOR)), (-WI, Y_FLOOR, fz_i(Y_FLOOR))], "floormat", 0.35, ((1, 0, 0), (0, 0, 1)))
    for s in (-1, 1):
        poly(mb, [(s * WS_X, 1.98, fz_i(1.98)), (s * WI, 1.98, fz_i(1.98)), (s * WI, WS_Y1, fz_i(WS_Y1)), (s * WS_X, WS_Y1, fz_i(WS_Y1))], "botan", 0.25, ((1, 0, 0), (0, 1, 0)))
    poly(mb, [(-WI, WS_Y1, fz_i(WS_Y1)), (WI, WS_Y1, fz_i(WS_Y1)), (WI, Y_CEIL, fz_i(Y_CEIL)), (-WI, Y_CEIL, fz_i(Y_CEIL))], "kinkazan", 0.2, ((1, 0, 0), (0, 1, 0)))
    create_oriented(mb, collection, materials, root, EYE, outward=False)


def build_props(collection, materials, root):
    p = MeshBuilder("InteriorProps")
    # 大きな樹脂の部品は角を丸めた別オブジェクト（DashBody）に作る。実物の内装は角がすべて丸い
    d = MeshBuilder("DashBody", bevel=0.009, bevel_segments=3, smooth_angle=50.0)
    # ---- ダッシュボード本体 ----
    dash = [(4.99, Y_FLOOR), (4.99, 1.98), (4.70, 2.0), (4.47, 1.92), (4.42, 1.60), (4.50, Y_FLOOR)]
    d.prism(dash, -WI + 0.01, WI - 0.01, "dash")
    # 上面：豹柄のカバー。運転手側の縁は丸く巻き込む
    top = [(5.0, 1.99), (4.70, 2.012), (4.50, 1.95), (4.465, 1.905), (4.445, 1.895), (4.437, 1.915), (4.447, 1.945),
           (4.475, 1.972), (4.52, 1.99), (4.70, 2.046), (5.0, 2.026)]
    prism_uv(p, top, -WI + 0.02, WI - 0.02, "leopard", 0.3, "leopard")
    # ---- メーターの台とフード（豹柄の丸いひさし）----
    d.box((0.55, 1.77, 4.415), (0.86, 0.32, 0.07), "dash")
    hood = [(4.33, 1.905), (4.345, 1.945), (4.385, 1.975), (4.45, 1.99), (4.54, 1.982), (4.56, 1.95), (4.47, 1.958), (4.40, 1.948),
            (4.36, 1.928), (4.345, 1.902)]
    prism_uv(p, hood, 0.10, 1.00, "velvet", 0.3, "velvet")
    for (c, size, mat) in ((SPEED_C, 0.22, "gauge_speed"), (TACH_C, 0.22, "gauge_tach"), (FUEL_C, 0.11, "gauge_fuel")):
        h = size / 2.0
        x, y, z = c
        p.panel((x - h, y - h, z + 0.006), (x + h, y - h, z + 0.006), (x + h, y + h, z + 0.006), (x - h, y + h, z + 0.006), mat)
        torus(p, (x, y, z + 0.002), (0, 0, -1), h + 0.004, 0.006, "chrome", 32, 6)
    for i, col in enumerate(("lamp_green", "lamp_amber", "lamp_red", "lamp_blue", "lamp_green")):
        p.box((0.36 + i * 0.095, 1.905, 4.379), (0.03, 0.014, 0.004), col)
    # ---- ハンドルの柱：桜ちりめんの大きなコラムカバー ----
    n = Vector(WHEEL_N)
    lathe_axis(p, WHEEL_C, tuple(-n), [(0.05, 0.0), (0.05, 0.06), (0.08, 0.095), (0.15, 0.12), (0.26, 0.13), (0.38, 0.125), (0.5, 0.11), (0.56, 0.0)],
               "sakura", 24, 0.3)
    # ---- センターパネル（桜ちりめん）：ナビ、吹き出し口、エアコン、CD ----
    box_uv(d, (-0.12, 1.50, 4.44), (0.46, 0.66, 0.06), "sakura", 0.3)
    p.box((-0.12, 1.41, 4.408), (0.4, 0.26, 0.012), "dash")
    # センターパネル（上から）：タコグラフ、1DINのオーディオ、メッキの帯、エアコンの3つのダイヤル、スイッチ列
    cx = -0.12
    p.box((cx, 1.785, 4.404), (0.38, 0.05, 0.014), "dash")                    # デジタルタコグラフ
    p.panel((cx - 0.15, 1.776, 4.3965), (cx - 0.04, 1.776, 4.3965), (cx - 0.04, 1.794, 4.3965), (cx - 0.15, 1.794, 4.3965), "display")
    p.box((cx + 0.02, 1.785, 4.396), (0.012, 0.008, 0.003), "lamp_green")
    for i in range(3):
        p.box((cx + 0.07 + i * 0.035, 1.785, 4.396), (0.022, 0.016, 0.004), "chrome")
    p.box((cx, 1.7, 4.402), (0.38, 0.095, 0.018), "dash")                     # 1DIN のオーディオ
    p.panel((cx - 0.06, 1.69, 4.392), (cx + 0.1, 1.69, 4.392), (cx + 0.1, 1.715, 4.392), (cx - 0.06, 1.715, 4.392), "display")
    p.cyl("z", (cx - 0.12, 1.7, 4.39), 0.026, 0.016, "chrome", 20)
    for i in range(6):
        p.box((cx - 0.05 + i * 0.03, 1.668, 4.392), (0.022, 0.012, 0.004), "chrome")
    p.box((cx, 1.635, 4.404), (0.4, 0.012, 0.012), "chrome")
    for i in range(3):                                                        # エアコンのダイヤル
        x = cx - 0.12 + i * 0.12
        p.cyl("z", (x, 1.555, 4.404), 0.045, 0.012, "chrome", 28)
        p.cyl("z", (x, 1.555, 4.394), 0.037, 0.02, "dash", 28)
        p.box((x, 1.575, 4.383), (0.006, 0.024, 0.003), "white")
    for i in range(6):                                                        # スイッチ列（赤と緑の表示灯）
        x = cx - 0.15 + i * 0.06
        p.box((x, 1.455, 4.404), (0.045, 0.04, 0.012), "dash")
        p.box((x, 1.458, 4.396), (0.012, 0.012, 0.004), "lamp_red" if i in (2, 3) else "lamp_green")
    p.box((cx, 1.37, 4.404), (0.36, 0.06, 0.012), "chrome")
    p.box((-0.32, 1.86, 4.37), (0.035, 0.05, 0.02), "gel")                   # 芳香剤
    # 右の吹き出し口と助手席側の吹き出し口
    for x in (0.95, -0.75):
        p.box((x, 1.76, 4.428), (0.2, 0.09, 0.02), "dash")
        for k in range(4):
            p.box((x, 1.73 + k * 0.02, 4.414), (0.18, 0.006, 0.004), "chrome")
    build_radio(p)
    p.box((-0.75, 1.52, 4.425), (0.5, 0.18, 0.012), "chrome")
    # ---- ダッシュボードの置物：招き猫、大入りの額、だるま、行灯 ----
    maneki_neko(p, (-0.98, 2.04, 4.62), 1.1)
    fx = 0.88      # 大入りの額は運転席側の角
    p.box((fx, 2.12, 4.64), (0.2, 0.25, 0.02), "gold")
    p.panel((fx - 0.085, 2.01, 4.6285), (fx + 0.085, 2.01, 4.6285), (fx + 0.085, 2.23, 4.6285), (fx - 0.085, 2.23, 4.6285), "frame")
    p.box((fx, 2.02, 4.67), (0.05, 0.04, 0.06), "gold")
    daruma(p, (-0.13, 1.995, 4.5), 0.9)
    ax = -0.8     # 行灯の置物（ナビの画面に隠れない位置）
    p.box((ax, 2.1, 4.86), (0.42, 0.12, 0.06), "chassis")
    p.panel((ax - 0.19, 2.045, 4.8285), (ax + 0.19, 2.045, 4.8285), (ax + 0.19, 2.155, 4.8285), (ax - 0.19, 2.155, 4.8285), "andon")
    p.box((ax, 2.165, 4.86), (0.44, 0.012, 0.07), "gold")
    # ---- 床のコンソールとシフトレバー ----
    box_uv(d, (0.0, 1.2, 3.85), (0.36, 0.3, 0.7), "sakura", 0.3)
    box_uv(d, (0.0, 1.365, 3.85), (0.4, 0.035, 0.74), "velvet", 0.3)
    for x in (0.55, -0.55):
        for sx in (-1, 1):
            p.box((x + sx * 0.215, 1.2, 3.62), (0.025, 0.025, 0.5), "chrome")   # シートのスライドレール
    p.box((0.0, 1.384, 3.72), (0.26, 0.006, 0.3), "gold")                    # 大理石の天板と金の縁
    box_uv(p, (0.0, 1.387, 3.72), (0.24, 0.006, 0.28), "marble", 0.3)
    # 蛇腹のシフトブーツ（黒いゴム）
    boot = [(0.0, 0.0), (0.0, 0.1)]
    for k in range(8):
        t = 0.012 + k * 0.017
        boot += [(t, 0.095 - k * 0.009), (t + 0.008, 0.085 - k * 0.009)]
    boot.append((0.152, 0.0))
    lathe_axis(p, (0.04, 1.385, 3.98), (0, 1, 0), boot, "rubber", 18)
    p.cyl("y", (0.04, 1.565, 3.98), 0.011, 0.19, "chrome", 12)   # レバーの軸（ノブは build_shift_knob で別オブジェクト）
    # シフトレバーに下げたピンクのコサージュ
    p.box((0.04, 1.6, 4.02), (0.004, 0.06, 0.004), "gold")
    flower_cluster(p, (0.04, 1.53, 4.04), 0.075, 50, 3)
    # ---- フロントガラス上のフリンジ（運転席の前を空けて助手席側だけ）----
    zf = fz_i(2.9) - 0.03
    p.cyl("x", (-0.45, 2.935, zf), 0.01, 1.2, "gold", 8)
    for x in frange(-1.03, 0.12, 0.028):
        p.box((x, 2.865, zf), (0.012, 0.13, 0.006), "gold")
    # ---- ダッシュの縁のフリンジ（助手席側）----
    for x in frange(-1.12, -0.38, 0.025):
        p.box((x, 1.875, 4.462), (0.01, 0.11, 0.005), "gold")
    # ---- 右の窓際：アシストグリップ、ピンクのコサージュ、黒猫のマスコット ----
    p.box((1.12, 2.8, 4.6), (0.04, 0.03, 0.3), "chrome")
    flower_cluster(p, (1.06, 2.66, 4.66), 0.085, 56, 7)
    p.box((1.06, 2.76, 4.66), (0.004, 0.08, 0.004), "gold")
    plush_cat(p, (1.08, 2.78, 4.52))
    # ---- サンバイザー（金華山）----
    for x in (0.55, -0.55):
        box_uv(p, (x, 2.965, 4.62), (0.66, 0.025, 0.2), "sakura", 0.3)
    # ---- お守り ----
    p.box((0.2, 2.92, 4.55), (0.004, 0.14, 0.004), "red")
    p.box((0.2, 2.82, 4.55), (0.05, 0.07, 0.012), "red")
    p.box((0.2, 2.86, 4.543), (0.03, 0.012, 0.002), "gold")
    # ---- ペダル ----
    for x, w in ((0.42, 0.06), (0.6, 0.1), (0.78, 0.1)):
        p.box((x, 1.18, 4.33), (w, 0.12, 0.02), "chrome")
    build_navi_monitor(p)
    obj = p.create(collection, materials, root)
    orient_open_faces(obj, EYE)
    d.create(collection, materials, root)


NAVI_C = (0.0, 2.15, 4.36)     # ナビの画面の中心。センターパネルの上にアームで立てる（目線を少し左下へ流せば見える）


def tube(mb, pts, r, mat, sides=6):
    """点の列に沿った細い管（コード）。"""
    pts = [Vector(p_) for p_ in pts]
    ring_pts, faces = [], []
    prev_n = None
    for i, c in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        if prev_n is None:
            a = Vector((0, 1, 0)) if abs(t.y) < 0.9 else Vector((1, 0, 0))
            prev_n = t.cross(a).normalized()
        n = (prev_n - t * prev_n.dot(t)).normalized()
        b = t.cross(n)
        prev_n = n
        for k in range(sides):
            ang = 2 * math.pi * k / sides
            ring_pts.append(tuple(c + (n * math.cos(ang) + b * math.sin(ang)) * r))
    for i in range(len(pts) - 1):
        for k in range(sides):
            a0, a1 = i * sides + k, i * sides + (k + 1) % sides
            faces.append((a0, a1, a1 + sides, a0 + sides))
    mb._add(ring_pts, faces, mat)


def build_navi_monitor(p):
    """写真のトラックと同じ、センターパネルの上にアームで立てたタブレット型のナビ。
    画面の左は地図（走行中は Unity でナビの地図を映す）、右はメニュー（NavMenu.png）。画面は運転席の方へ向ける。"""
    c = Vector(NAVI_C)
    f = (c - Vector(EYE)).normalized()
    up = Vector((0.0, 1.0, 0.0))
    r = up.cross(f).normalized()
    u = f.cross(r).normalized()
    n = -f
    axes = (r, u, n)
    W2, H2 = 0.122, 0.162           # 本体の半分の大きさ（縦長のタブレット）
    obox(p, tuple(c - n * 0.014), axes, (W2, H2, 0.012), "dash")
    for sy in (-1, 1):              # 金の縁
        obox(p, tuple(c + u * (sy * (H2 - 0.002))), axes, (W2 + 0.002, 0.0035, 0.004), "gold")
    for sx in (-1, 1):
        obox(p, tuple(c + r * (sx * (W2 - 0.002))), axes, (0.0035, H2 + 0.002, 0.004), "gold")
    e = 0.0025
    def quad(r0, r1, u0, u1, mat):
        pts = [c + r * r0 + u * u0 + n * e, c + r * r1 + u * u0 + n * e, c + r * r1 + u * u1 + n * e, c + r * r0 + u * u1 + n * e]
        p.panel(*[tuple(v) for v in pts], mat)
    # 画面：上が正方形の地図、下がメニューの帯（NavMenu.png は横 704 × 縦 256）
    quad(-0.11, 0.11, -0.03, 0.15, "nav")        # 地図（0.22 × 0.18。Unity では正方形の地図を少し上下に詰めて映す）
    quad(-0.11, 0.11, -0.11, -0.03, "navmenu")   # 0.22 × 0.08 ≒ 704:256
    # 上下のホルダーの爪と、裏から伸びるアーム
    obox(p, tuple(c + u * (H2 + 0.012) - n * 0.012), axes, (0.06, 0.014, 0.016), "dash")
    obox(p, tuple(c - u * (H2 + 0.01) - n * 0.012), axes, (0.06, 0.012, 0.016), "dash")
    base = Vector((c.x, 1.84, 4.415))
    top = c - u * 0.04 - n * 0.03
    mid = (base + top) * 0.5
    a = (top - base).normalized()
    b = Vector((1, 0, 0)).cross(a).normalized()
    obox(p, tuple(mid), (Vector((1, 0, 0)), a, b), (0.025, (top - base).length * 0.5 + 0.01, 0.012), "chrome")
    p.box((c.x, 1.835, 4.415), (0.1, 0.02, 0.04), "dash")


def build_radio(p):
    """無線機（助手席側のダッシュ）と、フックに掛けたテンキー付きのハンドマイク。らせんのコードでつなぐ。"""
    ux, uy, uz = -0.62, 1.66, 4.40
    p.box((ux, uy, uz), (0.2, 0.06, 0.05), "dash")
    p.panel((ux - 0.07, uy - 0.008, uz - 0.0255), (ux + 0.03, uy - 0.008, uz - 0.0255), (ux + 0.03, uy + 0.014, uz - 0.0255), (ux - 0.07, uy + 0.014, uz - 0.0255), "display")
    p.cyl("z", (ux + 0.07, uy, uz - 0.03), 0.015, 0.014, "chrome", 16)
    p.box((ux - 0.085, uy - 0.022, uz - 0.026), (0.012, 0.006, 0.003), "lamp_green")
    # マイクを掛けるフック
    hx, hy, hz = -0.47, 1.575, 4.405
    p.box((hx, hy, hz), (0.03, 0.022, 0.02), "chrome")
    # ハンドマイク（少し傾けて吊るす）
    tilt = math.radians(6)
    ax_u = Vector((math.sin(tilt), math.cos(tilt), 0.0))
    ax_r = Vector((math.cos(tilt), -math.sin(tilt), 0.0))
    ax_n = Vector((0.0, 0.0, -1.0))
    mc = Vector((hx, hy - 0.095, hz - 0.03))
    obox(p, tuple(mc), (ax_r, ax_u, ax_n), (0.027, 0.085, 0.012), "dash")
    obox(p, tuple(mc + ax_u * 0.085), (ax_r, ax_u, ax_n), (0.018, 0.01, 0.01), "dash")    # 首の部分
    e = 0.0125
    def quad(c_, hw, hh, mat):
        pts = [c_ - ax_r * hw - ax_u * hh + ax_n * e, c_ + ax_r * hw - ax_u * hh + ax_n * e,
               c_ + ax_r * hw + ax_u * hh + ax_n * e, c_ - ax_r * hw + ax_u * hh + ax_n * e]
        p.panel(*[tuple(v) for v in pts], mat)
    quad(mc + ax_u * 0.045, 0.02, 0.022, "white")          # 液晶
    for row in range(4):                                   # テンキー
        for col in range(3):
            kc = mc + ax_r * ((col - 1) * 0.015) + ax_u * (-0.008 - row * 0.014) + ax_n * 0.013
            obox(p, tuple(kc), (ax_r, ax_u, ax_n), (0.0055, 0.0045, 0.002), "chrome")
    # らせんのコード：マイクの下から垂れて、無線機の下へ戻る
    p0 = mc - ax_u * 0.085
    p1 = Vector((-0.53, 1.12, 4.34))
    p2 = Vector((ux + 0.04, uy - 0.03, uz - 0.01))
    pts = []
    N = 260
    for i in range(N + 1):
        t = i / N
        c_ = p0 * (1 - t) ** 2 + p1 * 2 * t * (1 - t) + p2 * t * t
        d_ = (p1 - p0) * 2 * (1 - t) + (p2 - p1) * 2 * t
        d_.normalize()
        a_ = Vector((0, 0, 1)) if abs(d_.z) < 0.9 else Vector((1, 0, 0))
        nn = d_.cross(a_).normalized()
        bb = d_.cross(nn)
        ang = t * 2 * math.pi * 55
        coil = 0.0 if (t < 0.03 or t > 0.97) else 0.0075
        pts.append(tuple(c_ + (nn * math.cos(ang) + bb * math.sin(ang)) * coil))
    tube(p, pts, 0.0022, "dash", 6)


def build_cab_details(collection, materials, root):
    """本物のキャブにある細かい部品：ルームミラー、室内灯、ドアの内張り（肘掛け・取っ手・スピーカー）、
    レバー、デフロスターの吹き出し、タコグラフ、ドリンクホルダー、シートベルト。"""
    q = MeshBuilder("CabDetails", bevel=0.004, bevel_segments=2, smooth_angle=50.0)
    # ---- ルームミラー（フロントガラス上の中央）----
    zt = fz_i(2.93)
    q.box((0.0, 2.93, zt - 0.03), (0.06, 0.02, 0.05), "dash")
    q.box((0.0, 2.87, zt - 0.05), (0.018, 0.11, 0.018), "dash")
    q.box((0.0, 2.8, zt - 0.07), (0.3, 0.085, 0.035), "dash")
    q.panel((0.14, 2.764, zt - 0.0885), (-0.14, 2.764, zt - 0.0885), (-0.14, 2.836, zt - 0.0885), (0.14, 2.836, zt - 0.0885), "mirror")
    # ---- 室内灯（天井。ボタン留めの天井から少し下げ、シャンデリアの後ろに付ける）----
    q.box((0.0, 2.935, 3.62), (0.28, 0.02, 0.15), "gold")
    q.box((0.0, 2.923, 3.62), (0.22, 0.006, 0.1), "dome_lens")
    # ---- ドアの内張り：肘掛け、取っ手、パワーウィンドウのスイッチ、スピーカー、ポケット ----
    for s_ in (-1, 1):
        xin = s_ * (WI - 0.075)
        box_uv(q, (xin, 2.0, 4.2), (0.1, 0.06, 0.52), "velvet", 0.3)
        q.box((s_ * (WI - 0.05), 2.2, 4.55), (0.03, 0.05, 0.16), "gold")
        q.box((s_ * (WI - 0.075), 2.2, 4.55), (0.02, 0.022, 0.13), "chrome")
        q.box((s_ * (WI - 0.065), 1.36, 4.15), (0.07, 0.14, 0.55), "dash")
        disc(q, (s_ * (WI - 0.045), 1.62, 4.45), (-s_, 0, 0), 0.085, 0.012, "dash", 28)
        torus(q, (s_ * (WI - 0.052), 1.62, 4.45), (-s_, 0, 0), 0.088, 0.006, "gold", 28, 6)
        for k in range(-3, 4):
            q.box((s_ * (WI - 0.052), 1.62 + k * 0.02, 4.45), (0.004, 0.006, 0.13 - abs(k) * 0.015), "chassis")
    q.box((WI - 0.075, 2.034, 4.25), (0.07, 0.012, 0.16), "dash")
    for k in range(2):
        q.box((WI - 0.075, 2.043, 4.2 + k * 0.08), (0.03, 0.008, 0.035), "chassis")
    # ---- ハンドルの柱のレバー（左：ワイパー、右：ウィンカー）----
    c = Vector(WHEEL_C)
    n = Vector(WHEEL_N)
    e1 = Vector((1, 0, 0))
    e2 = n.cross(e1).normalized()
    for sx in (-1, 1):
        base = c - n * 0.13 + e1 * (sx * 0.075)
        mid = base + e1 * (sx * 0.08) - e2 * 0.01
        obox(q, tuple(mid), (e1, e2, n), (0.085, 0.009, 0.009), "dash")
        obox(q, tuple(mid + e1 * (sx * 0.095)), (e1, e2, n), (0.018, 0.014, 0.014), "dash")
    # ---- デフロスターの吹き出し口（ダッシュの上、ガラス際）----
    for x in frange(-0.95, 1.0, 0.24):
        for k in range(5):
            q.box((x + k * 0.03, 2.0405, 4.9), (0.012, 0.004, 0.1), "chassis")
    # ---- 小物入れとドリンクホルダー（タコグラフはセンターパネルの上）----
    q.box((-0.12, 1.2, 4.43), (0.32, 0.1, 0.07), "dash")
    for x in (-0.08, 0.08):
        q.cyl("y", (x, 1.39, 3.56), 0.042, 0.03, "gold", 20)
        q.cyl("y", (x, 1.395, 3.56), 0.036, 0.03, "chassis", 20)
    # ---- 駐車ブレーキのノブ（黄色）----
    q.cyl("z", (0.98, 1.56, 4.39), 0.008, 0.06, "chrome", 10)
    q.cyl("z", (0.98, 1.56, 4.35), 0.022, 0.035, "yellow", 16)
    # ---- Aピラーのアシストグリップ（左）----
    q.box((-WS_X + 0.02, 2.5, fz_i(2.5) - 0.06), (0.03, 0.32, 0.03), "chrome")
    # ---- シートベルト ----
    for x in (0.55, -0.55):
        side = 1 if x > 0 else -1
        top = Vector((x + side * 0.31, 2.78, 3.36))
        bot = Vector((x + side * 0.29, 1.6, 3.56))
        mid = (top + bot) * 0.5
        a = (top - bot).normalized()
        b = Vector((1, 0, 0)).cross(a).normalized()
        obox(q, tuple(mid), (a, Vector((1, 0, 0)), b), ((top - bot).length * 0.5, 0.024, 0.004), "chassis")
        q.box((x - side * 0.3, 1.62, 3.58), (0.03, 0.06, 0.04), "chrome")
        q.box((x - side * 0.3, 1.57, 3.58), (0.035, 0.06, 0.05), "chassis")
    obj = q.create(collection, materials, root)
    orient_open_faces(obj, EYE)


def build_steering_wheel(collection, materials, root):
    """太いメッキのハンドルカバーを巻いたハンドル。"""
    s = MeshBuilder("SteeringWheel")
    c = Vector(WHEEL_C)
    n = Vector(WHEEL_N)
    torus_uv(s, tuple(c), tuple(n), 0.25, 0.022, "wood", 64, 14, 0.09)       # 木のリム（つやのある塗装）
    torus(s, tuple(c + n * 0.004), tuple(n), 0.226, 0.008, "chrome", 56, 8)   # 内側のメッキの縁
    e1 = Vector((1, 0, 0))
    e2 = n.cross(e1).normalized()
    for d in (e1, -e1, e2):
        mid = c + d * 0.14 + n * 0.012
        side = n.cross(d).normalized()
        obox(s, tuple(mid), (d, side, n), (0.085, 0.022, 0.01), "chrome")
        obox(s, tuple(mid + n * 0.011), (d, side, n), (0.07, 0.008, 0.002), "gold")
    # 中央：大きなメッキのドーム（ホーンボタン）
    lathe_axis(s, tuple(c + n * 0.0), tuple(n), [(0.0, 0.0), (0.0, 0.09), (0.02, 0.092), (0.04, 0.085), (0.06, 0.07), (0.075, 0.045), (0.083, 0.02), (0.085, 0.0)],
               "chrome", 32)
    disc(s, tuple(c + n * 0.086), tuple(n), 0.025, 0.006, "gold", 16)
    # ハンドルスピナー（ピンクのクリスタル）。運転手から見て左下
    knob = c + (-e1 * 0.7 + e2 * 0.7).normalized() * 0.25 + n * 0.055
    disc(s, tuple(knob), tuple(n), 0.026, 0.07, "crystal_pink", 8)
    s.create(collection, materials, root)


def build_needles(collection, materials, root):
    for name, c, length in (("NeedleSpeed", SPEED_C, 0.085), ("NeedleTach", TACH_C, 0.085), ("NeedleFuel", FUEL_C, 0.04)):
        m = MeshBuilder(name)
        x, y, z = c
        # 真上（12時）を向いた状態で作る。Unity で角度をつける
        m.box((x, y + length * 0.45, z - 0.004), (0.006, length, 0.003), "needle")
        m.cyl("z", (x, y, z - 0.006), 0.012, 0.008, "chrome", 12)
        m.create(collection, materials, root)


def build_chandelier(collection, materials, root):
    """天井に付いた金縁のクリスタルシャンデリア（3段のビーズの房）。"""
    ch = MeshBuilder("Chandelier")
    px, py, pz = CHANDELIER_P
    # 金の台座（浅いお皿）と縁
    ch.lathe("y", (px, py, pz), [(-0.004, 0.0), (-0.004, 0.27), (-0.02, 0.272), (-0.034, 0.262), (-0.04, 0.24), (-0.036, 0.2), (-0.03, 0.0)],
             ["gold"] * 6, 48)
    torus(ch, (px, py - 0.034, pz), (0, 1, 0), 0.262, 0.012, "gold", 64, 8)
    # 中の電球（クリスタルを通して光る）
    for k in range(8):
        a = 2 * math.pi * k / 8
        ch.lathe("y", (px + math.cos(a) * 0.15, py - 0.06, pz + math.sin(a) * 0.15), [(0.0, 0.0), (-0.01, 0.018), (-0.03, 0.016), (-0.04, 0.0)],
                 ["bulb_warm"] * 3, 10)
    tiers = ((0.25, py - 0.045, 0.12, 64), (0.19, py - 0.13, 0.1, 50), (0.12, py - 0.2, 0.09, 34))
    for (r, ytop, ln, cnt) in tiers:
        torus(ch, (px, ytop, pz), (0, 1, 0), r, 0.007, "gold", 56, 6)
        for k in range(cnt):
            a = 2 * math.pi * (k + 0.5 * (cnt % 2)) / cnt
            bead_strand(ch, (px + math.cos(a) * r, ytop, pz + math.sin(a) * r), ln * (0.92 + 0.16 * ((k % 3) / 2.0)), 0.017,
                        "crystal", "crystal_gold" if k % 4 == 0 else None)
        # 段と段をつなぐ金の棒
        for k in range(6):
            a = 2 * math.pi * k / 6
            ch.box((px + math.cos(a) * r * 0.75, ytop - 0.04, pz + math.sin(a) * r * 0.75), (0.006, 0.09, 0.006), "gold")
    # 一番下の房と大きな雫
    for k in range(12):
        a = 2 * math.pi * k / 12
        bead_strand(ch, (px + math.cos(a) * 0.05, py - 0.27, pz + math.sin(a) * 0.05), 0.05, 0.016, "crystal")
    ch.lathe("y", (px, py - 0.27, pz), [(0.0, 0.0), (0.0, 0.075), (-0.012, 0.07), (-0.02, 0.0)], ["gold"] * 3, 24)
    crystal(ch, (px, py - 0.35, pz), 0.05, "crystal", 2.2)
    ch.create(collection, materials, root)


def build_tufting(collection, materials, root):
    """天井・背面・側面のボタン留めの金華山。"""
    t = MeshBuilder("InteriorTuft", smooth_angle=60.0)
    zf_ceil = fz_i(Y_CEIL) - 0.02
    # 天井：ひし形
    tufted(t, (-WI, Y_CEIL - 0.002, Z_BACK_I), (1, 0, 0), (0, 0, 1), 2 * WI, zf_ceil - Z_BACK_I, (0, -1, 0),
           0.24, 0.05, "kinkazan", 0.3, diamond=True, buttons="gold")
    # 背面：四角
    tufted(t, (-WI, Y_FLOOR, Z_BACK_I), (1, 0, 0), (0, 1, 0), 2 * WI, Y_CEIL - Y_FLOOR, (0, 0, 1),
           0.19, 0.04, "botan", 0.3, buttons="gold")
    for sx in (-1, 1):
        x = sx * WI
        # 窓の下
        tufted(t, (x, Y_FLOOR + 0.2, Z_BACK_I), (0, 0, 1), (0, 1, 0), 4.42 - Z_BACK_I, WIN_Y0 - (Y_FLOOR + 0.2), (-sx, 0, 0),
               0.19, 0.035, "botan", 0.3, buttons="gold")
        # 小窓の後ろ
        tufted(t, (x, WIN_Y0, Z_BACK_I), (0, 0, 1), (0, 1, 0), WIN_SMALL[0] - Z_BACK_I - 0.01, WIN_Y1 - WIN_Y0, (-sx, 0, 0),
               0.16, 0.03, "botan", 0.3, buttons="gold")
        # 天井と壁の境の金のモール
        t.cyl("z", (sx * (WI - 0.02), Y_CEIL - 0.03, (Z_BACK_I + zf_ceil) / 2), 0.012, zf_ceil - Z_BACK_I, "gold", 10)
        t.cyl("y", (sx * (WI - 0.02), (Y_FLOOR + Y_CEIL) / 2, Z_BACK_I + 0.03), 0.012, Y_CEIL - Y_FLOOR, "gold", 10)
    t.cyl("x", (0, Y_CEIL - 0.03, Z_BACK_I + 0.03), 0.012, 2 * WI, "gold", 10)
    t.cyl("x", (0, WIN_Y1 + 0.01, Z_BACK_I + 0.045), 0.008, 2 * WI, "gold", 10)
    t.create(collection, materials, root)


def build_deco(collection, materials, root):
    """壁のクリスタル灯、窓上のクリスタルの房、カーテン、ビーズののれん、紋章、金の飾り。"""
    d = MeshBuilder("InteriorDeco")
    zf_ceil = fz_i(Y_CEIL) - 0.02
    # ---- 背面の円筒形クリスタル灯（左右）----
    for x in (-0.9, 0.9):
        zc = Z_BACK_I + 0.13
        d.box((x, 2.6, Z_BACK_I + 0.05), (0.08, 0.3, 0.03), "gold")
        for y in (2.73, 2.47):
            d.lathe("y", (x, y, zc), [(0.012, 0.0), (0.012, 0.085), (0.0, 0.09), (-0.012, 0.085), (-0.012, 0.0)], ["gold"] * 4, 32)
        d.cyl("y", (x, 2.6, zc), 0.045, 0.22, "bulb_warm", 16)
        for k in range(22):
            a = 2 * math.pi * k / 22
            bead_strand(d, (x + math.cos(a) * 0.075, 2.72, zc + math.sin(a) * 0.075), 0.23, 0.016, "crystal",
                        "crystal_gold" if k % 3 == 0 else None)
        d.box((x, 2.6, zc - 0.07), (0.03, 0.03, 0.12), "gold")
    # ---- 背面中央の金の紋章 ----
    zc = Z_BACK_I + 0.06
    shield = [(0.0, 2.43), (0.085, 2.47), (0.11, 2.56), (0.11, 2.70), (-0.11, 2.70), (-0.11, 2.56), (-0.085, 2.47)]
    pts = [(x, y, zc) for (x, y) in shield] + [(x, y, zc + 0.025) for (x, y) in shield]
    n = len(shield)
    faces = [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    d._add(pts, faces, "gold")
    d.box((0.0, 2.58, zc + 0.03), (0.16, 0.012, 0.01), "red")
    d.box((0.0, 2.58, zc + 0.03), (0.012, 0.18, 0.01), "red")
    for k in range(5):   # 王冠
        d.box((-0.07 + k * 0.035, 2.74, zc + 0.012), (0.014, 0.05 + 0.02 * (k % 2), 0.02), "gold")
    d.box((0.0, 2.715, zc + 0.012), (0.17, 0.02, 0.022), "gold")
    for sx in (-1, 1):   # 両脇の月桂樹
        for k in range(6):
            a = math.radians(200 - k * 22) if sx < 0 else math.radians(-20 + k * 22)
            cx, cy = 0.0 + sx * 0.0 + math.cos(a) * 0.15 * sx * sx, 2.57 + math.sin(a) * 0.15
            crystal(d, (cx if sx > 0 else -abs(cx), cy, zc + 0.01), 0.03, "gold", 0.6)
    d.box((0.0, 2.4, zc + 0.012), (0.24, 0.035, 0.02), "gold")   # リボン
    # ---- 窓の上のクリスタルの房（金の棒から下がる）----
    for sx in (-1, 1):
        x = sx * (WI - 0.035)
        d.cyl("z", (x, 2.935, (Z_BACK_I + WIN_BIG[1]) / 2), 0.008, WIN_BIG[1] - Z_BACK_I, "gold", 8)
        for z in frange(Z_BACK_I + 0.02, WIN_BIG[1] - 0.01, 0.028):
            bead_strand(d, (x, 2.93, z), 0.1 + 0.03 * math.sin(z * 40) ** 2, 0.014, "crystal_gold", "crystal")
    # 背面の上にも
    for x in frange(-WI + 0.05, WI - 0.05, 0.028):
        if abs(abs(x) - 0.9) < 0.1:
            continue
        bead_strand(d, (x, 2.95, Z_BACK_I + 0.05), 0.09, 0.014, "crystal_gold", "crystal")
    # ---- フロントガラス上の金のゆり紋の列 ----
    zf = fz_i(2.97) - 0.012
    for x in frange(-1.0, 1.0, 0.125):
        crystal(d, (x, 2.975, zf), 0.022, "gold", 1.2)
        for sx in (-1, 1):
            crystal(d, (x + sx * 0.014, 2.97, zf), 0.014, "gold", 0.9)
    # ---- フロントガラス上の、ふっくらした巻きひさし（運転席の前は低く）----
    st = []
    for x in [v * 0.03 for v in range(-37, 38)]:
        bulge = 0.75 + 0.25 * abs(math.cos(math.pi * x / 0.12))
        r = 0.045 * bulge
        yc = 2.955
        zc_ = fz_i(yc) - 0.05
        st.append((x, [(zc_ + r * math.cos(t), yc + r * math.sin(t)) for t in [2 * math.pi * k / 14 for k in range(14)]]))
    d.loft_x(st, "kinkazan", "kinkazan")
    # ---- カーテン：フロントガラスの両脇と、大きい窓の前後 ----
    for sx in (-1, 1):
        gathered_curtain(d, sx * (WS_X - 0.03), fz_i(2.5) - 0.06, 2.93, 2.02, 2.4)
        for z in (WIN_BIG[1] - 0.07, WIN_BIG[0] + 0.07):
            gathered_curtain(d, sx * (WI - 0.06), z, 2.92, 2.05, 2.42, r_top=0.06, r_tie=0.025, r_bot=0.065)
    # ---- ビーズののれん（小窓の前）----
    for sx in (-1, 1):
        for z in frange(WIN_SMALL[1] - 0.005, WIN_SMALL[1] + 0.03, 0.012):
            bead_strand(d, (sx * (WI - 0.03), 2.9, z), 0.75, 0.016, "crystal_gold", "crystal")
    obj = d.create(collection, materials, root)
    orient_open_faces(obj, EYE)


def pillow(mb, center, size, mat, tile=0.3, e=0.35, nu=24, nv=14):
    """ふっくらしたクッション（角の丸い箱を、超楕円で作る）。e が大きいほど丸い。"""
    cx, cy, cz = center
    hx, hy, hz = size[0] / 2.0, size[1] / 2.0, size[2] / 2.0

    def sp(v, ex):
        return math.copysign(abs(v) ** ex, v)

    pts = []
    for j in range(nv + 1):
        phi = -math.pi / 2 + math.pi * j / nv
        for i in range(nu):
            th = 2 * math.pi * i / nu
            x = sp(math.cos(phi), e) * sp(math.cos(th), e)
            z = sp(math.cos(phi), e) * sp(math.sin(th), e)
            y = sp(math.sin(phi), e)
            pts.append((cx + x * hx, cy + y * hy, cz + z * hz))
    faces, uvs = [], []
    for j in range(nv):
        for i in range(nu):
            a = j * nu + i
            b = j * nu + (i + 1) % nu
            c = (j + 1) * nu + (i + 1) % nu
            d = (j + 1) * nu + i
            q = [a, d, c, b]
            pv = [Vector(pts[k]) for k in q]
            n = (pv[1] - pv[0]).cross(pv[3] - pv[0])
            ax = max(range(3), key=lambda k: abs(n[k]))
            uu, vv = [(2, 1), (0, 2), (0, 1)][ax]
            uvs.append([(p_[uu] / tile, p_[vv] / tile) for p_ in pv])
            faces.append(tuple(q))
    mb._add(pts, faces, mat, uvs=uvs)


def build_seats(collection, materials, root):
    """赤いベルベットの土手に金華山の座面。ふっくらしたクッションを組み合わせる。"""
    st = MeshBuilder("InteriorSeats", smooth_angle=70.0)
    for x in (0.55, -0.55):
        box_uv(st, (x, 1.32, 3.62), (0.4, 0.26, 0.4), "velvet", 0.3)                       # 台
        # 座面：中央に金華山、左右に太い赤ベルベットの土手、前にロール
        pillow(st, (x, 1.53, 3.64), (0.36, 0.13, 0.46), "suede", 0.3, 0.25)
        for sx in (-1, 1):
            pillow(st, (x + sx * 0.215, 1.56, 3.64), (0.13, 0.19, 0.5), "velvet", 0.3, 0.45)
        pillow(st, (x, 1.55, 3.87), (0.54, 0.14, 0.1), "velvet", 0.3, 0.5)
        # 背もたれ：金華山の中央（縦に3つのふくらみ）と、赤ベルベットの土手
        for k, y in enumerate((1.76, 2.02, 2.28)):
            pillow(st, (x, y, 3.43), (0.34, 0.27, 0.11), "suede", 0.3, 0.3)
        for sx in (-1, 1):
            pillow(st, (x + sx * 0.215, 2.04, 3.46), (0.14, 0.86, 0.17), "velvet", 0.3, 0.45)
        pillow(st, (x, 2.45, 3.42), (0.56, 0.12, 0.15), "velvet", 0.3, 0.5)
        # ヘッドレスト
        pillow(st, (x, 2.64, 3.41), (0.32, 0.2, 0.13), "velvet", 0.3, 0.45)
        st.cyl("y", (x - 0.1, 2.52, 3.41), 0.008, 0.12, "chrome", 8)
        st.cyl("y", (x + 0.1, 2.52, 3.41), 0.008, 0.12, "chrome", 8)
    st.create(collection, materials, root)


# ---- 30cm のロングシフトノブ（クリスタル・八角・気泡入り）----
KNOB_BASE = (0.04, 1.66, 3.98)     # メッキの金具の下端
KNOB_LEN = 0.30


def build_shift_knob(collection, materials, root):
    """透明な八角柱のクリスタル（上に向かって少し太く、頭は面取り）。中に細かい気泡、根元はメッキの金具。"""
    import random
    k = MeshBuilder("ShiftKnob")
    bx, by, bz = KNOB_BASE
    # メッキの金具：太いスリーブ → 細いねじ部 → クリスタルの受け
    lathe_axis(k, (bx, by, bz), (0, 1, 0), [(0.0, 0.0), (0.0, 0.0105), (0.004, 0.0105), (0.012, 0.0125), (0.012, 0.0155),
                                           (0.016, 0.0165), (0.046, 0.0165), (0.05, 0.0155), (0.05, 0.0), ], "chrome", 24)
    base = by + 0.05
    # クリスタル本体。seg=8 で八角形。下端 r=0.019 → 上端 r=0.026、頭は2段の面取り
    prof = [(0.0, 0.0), (0.0, 0.0175), (0.006, 0.0192), (0.24, 0.0255), (0.265, 0.0262),
            (0.282, 0.0235), (0.294, 0.0165), (0.298, 0.0)]
    lathe_axis(k, (bx, base, bz), (0, 1, 0), prof, "knob_crystal", 8)
    # 芯：ほんのり光る細い柱（透明な中で気泡が浮いて見えるように、奥を少し明るくする）
    lathe_axis(k, (bx, base + 0.01, bz), (0, 1, 0), [(0.0, 0.0), (0.0, 0.004), (0.26, 0.006), (0.26, 0.0)], "knob_core", 8)
    # 気泡：大小の粒を八角柱の内側に散らす（上ほど少し大きく）
    rnd = random.Random(30)
    for i in range(170):
        t = rnd.uniform(0.015, 0.27)
        rmax = (0.0175 + (0.0255 - 0.0175) * t / 0.24) * 0.78
        a = rnd.uniform(0, 2 * math.pi)
        rr = rmax * math.sqrt(rnd.uniform(0.0, 1.0))
        size = rnd.uniform(0.0011, 0.0024) * (1.0 + 0.6 * t / 0.27)
        if rnd.random() < 0.08:
            size *= 1.8
        cx, cy, cz = bx + math.cos(a) * rr, base + t, bz + math.sin(a) * rr
        lathe_axis(k, (cx, cy - size, cz), (0, 1, 0),
                   [(0.0, 0.0), (size * 0.3, size * 0.75), (size, size), (size * 1.7, size * 0.75), (size * 2.0, 0.0)], "knob_bubble", 6)
    k.create(collection, materials, root)


def build_cab(collection, materials, root):
    build_shell(collection, materials, root)
    build_glass(collection, materials, root)
    build_interior_shell(collection, materials, root)
    build_props(collection, materials, root)
    build_cab_details(collection, materials, root)
    build_shift_knob(collection, materials, root)
    build_steering_wheel(collection, materials, root)
    build_needles(collection, materials, root)
    build_chandelier(collection, materials, root)
    build_tufting(collection, materials, root)
    build_deco(collection, materials, root)
    build_seats(collection, materials, root)
