"""
『デコトラ・レジェンド』道路・街の部品（Blender）→ Resources/CityKit.fbx

部品（オブジェクト名を Unity 側が見る。原点は足元の中心、Unity の向き：x 右, y 上, z 前）:
  KitPierColumn   首都高の T 字橋脚の柱（高さ 1。Unity で y を伸ばす）。断面 3.2 × 2.6、角を面取り
  KitPierCap      T 字橋脚の梁（長さ 1。Unity で x を伸ばす）。中央が深く、両端が細くなる。上に支承
  KitPier         高速の普通の橋脚（高さ 1）。断面 2.4 × 2.4、角を丸め、縦の化粧目地
  KitLampDouble   中央分離帯の両腕の照明柱（高さ 11m）。根元のベース、細くなる柱、曲がった腕、薄い灯具
  KitStreetLamp   一般道の街灯（高さ 8m、片腕）
  KitDenchu       電柱（高さ 12m）：腕金・碍子・変圧器・足場ボルト・看板
  KitTree         街路樹（高さ 7m 前後）：幹と、葉のかたまり
マテリアル: Kit_Concrete / Kit_ConcreteDark / Kit_Steel / Kit_Galv / Kit_Lamp / Kit_Bark / Kit_Leaf / Kit_Black / Kit_Insulator / Kit_Sign
UV は 1 = 1m の箱型（Unity でコンクリートの模様を貼る）。
使い方: blender -b -P make_citykit.py -- 出力.fbx
"""

import math
import os
import random
import sys

import bpy
import bmesh
from mathutils import Vector, Matrix

OUT = "/tmp/dk/CityKit.fbx"
if "--" in sys.argv:
    a = sys.argv[sys.argv.index("--") + 1:]
    if a:
        OUT = a[0]

bpy.ops.wm.read_factory_settings(use_empty=True)
COLL = bpy.data.collections.new("CityKit")
bpy.context.scene.collection.children.link(COLL)
MATS = {}


def M(name, col, metal=0.0, rough=0.5, emit=0.0):
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*col, 1)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    if b:
        b.inputs["Base Color"].default_value = (*col, 1)
        b.inputs["Metallic"].default_value = metal
        b.inputs["Roughness"].default_value = rough
        if emit > 0:
            b.inputs["Emission Color"].default_value = (*col, 1)
            b.inputs["Emission Strength"].default_value = emit
    MATS[name] = m
    return m


def U2B(p):
    """Unity (x 右, y 上, z 前) → Blender。FBX 書き出し時に元へ戻る。"""
    return Vector((-p[0], -p[2], p[1]))


class Part:
    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.mats = []

    def mi(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def poly(self, pts, m):
        vs = [self.bm.verts.new(U2B(p)) for p in pts]
        f = self.bm.faces.new(vs)
        f.material_index = self.mi(m)
        return f

    def loft(self, rings, m, cap0=True, cap1=True, closed=True):
        """rings = [[(x,y,z), ...], ...] 同じ点数の輪を順につなぐ。"""
        vv = [[self.bm.verts.new(U2B(p)) for p in r] for r in rings]
        n = len(rings[0])
        idx = self.mi(m)
        for i in range(len(vv) - 1):
            for k in range(n if closed else n - 1):
                j = (k + 1) % n
                f = self.bm.faces.new((vv[i][k], vv[i][j], vv[i + 1][j], vv[i + 1][k]))
                f.material_index = idx
        if cap0:
            f = self.bm.faces.new(list(reversed(vv[0])))
            f.material_index = idx
        if cap1:
            f = self.bm.faces.new(vv[-1])
            f.material_index = idx

    def box(self, c, s, m, rot=None):
        hx, hy, hz = s[0] / 2, s[1] / 2, s[2] / 2
        R = rot or Matrix.Identity(3)
        pts = []
        for k in range(8):
            v = Vector(((hx if k & 1 else -hx), (hy if k & 2 else -hy), (hz if k & 4 else -hz)))
            v = R @ v
            pts.append((c[0] + v.x, c[1] + v.y, c[2] + v.z))
        ring0 = [pts[0], pts[1], pts[5], pts[4]]
        ring1 = [pts[2], pts[3], pts[7], pts[6]]
        ring1 = [pts[2], pts[3], pts[7], pts[6]]
        self.loft([[pts[0], pts[1], pts[5], pts[4]], [pts[2], pts[3], pts[7], pts[6]]][::1], m)

    def tube_y(self, c, r0, r1, y0, y1, m, seg=16, cap=True):
        rings = []
        for y, r in ((y0, r0), (y1, r1)):
            rings.append([(c[0] + r * math.cos(2 * math.pi * i / seg), y, c[2] + r * math.sin(2 * math.pi * i / seg)) for i in range(seg)])
        self.loft(rings, m, cap, cap)

    def sweep(self, path, radius, m, seg=10, r_end=None):
        """path = 中心の点の列に沿った管。"""
        rings = []
        n = len(path)
        for i, p in enumerate(path):
            p = Vector(p)
            t = (Vector(path[min(n - 1, i + 1)]) - Vector(path[max(0, i - 1)])).normalized()
            a = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
            u = t.cross(a).normalized()
            v = t.cross(u).normalized()
            r = radius if r_end is None else radius + (r_end - radius) * i / (n - 1)
            rings.append([tuple(p + (u * math.cos(2 * math.pi * k / seg) + v * math.sin(2 * math.pi * k / seg)) * r) for k in range(seg)])
        self.loft(rings, m)

    def ico(self, c, r, m, sub=2, squash=1.0, seed=0):
        tmp = bmesh.new()
        bmesh.ops.create_icosphere(tmp, subdivisions=sub, radius=1.0)
        rng = random.Random(seed)
        idx = self.mi(m)
        vm = {}
        for v in tmp.verts:
            d = 1.0 + (rng.random() - 0.5) * 0.5
            p = (c[0] + v.co.x * r * d, c[1] + v.co.z * r * squash * d, c[2] + v.co.y * r * d)
            vm[v] = self.bm.verts.new(U2B(p))
        for f in tmp.faces:
            nf = self.bm.faces.new([vm[v] for v in f.verts])
            nf.material_index = idx
        tmp.free()

    def finish(self, smooth_angle=40, bevel=0.0):
        bm = self.bm
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        if bevel > 0:
            edges = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(60)]
            bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=2, affect="EDGES", clamp_overlap=True)
        ngons = [f for f in bm.faces if len(f.verts) > 4]
        if ngons:
            bmesh.ops.triangulate(bm, faces=ngons)
        me = bpy.data.meshes.new(self.name)
        bm.to_mesh(me)
        bm.free()
        for m in self.mats:
            me.materials.append(m)
        # 箱型の UV（1 = 1m）
        uv = me.uv_layers.new(name="UVMap")
        for poly in me.polygons:
            n = poly.normal
            ax = max(range(3), key=lambda i: abs(n[i]))
            for li in poly.loop_indices:
                co = me.vertices[me.loops[li].vertex_index].co
                uv.data[li].uv = (co.y, co.z) if ax == 0 else ((co.x, co.z) if ax == 1 else (co.x, co.y))
        lim = math.radians(smooth_angle)
        for poly in me.polygons:
            poly.use_smooth = True
        me.update()
        o = bpy.data.objects.new(self.name, me)
        COLL.objects.link(o)
        mod = o.modifiers.new("ws", "WEIGHTED_NORMAL")
        mod.keep_sharp = True
        bm2 = bmesh.new()
        bm2.from_mesh(me)
        for e in bm2.edges:
            if len(e.link_faces) == 2 and e.calc_face_angle(0) > lim:
                e.smooth = False
        bm2.to_mesh(me)
        bm2.free()
        return o


def rrect(cx, cz, hx, hz, r, seg=4):
    out = []
    for k, (sx, sz) in enumerate(((1, -1), (1, 1), (-1, 1), (-1, -1))):
        ccx, ccz = cx + sx * (hx - r), cz + sz * (hz - r)
        a0 = -math.pi / 2 + k * math.pi / 2
        for i in range(seg + 1):
            a = a0 + (math.pi / 2) * i / seg
            out.append((ccx + r * math.cos(a), ccz + r * math.sin(a)))
    return out


CON = M("Kit_Concrete", (0.5, 0.5, 0.49), 0, 0.85)
COND = M("Kit_ConcreteDark", (0.33, 0.33, 0.33), 0, 0.85)
STEEL = M("Kit_Steel", (0.45, 0.47, 0.5), 0.6, 0.45)
GALV = M("Kit_Galv", (0.62, 0.63, 0.62), 0.8, 0.5)
LAMP = M("Kit_Lamp", (1.0, 0.92, 0.75), 0, 0.3, 5)
BARK = M("Kit_Bark", (0.22, 0.17, 0.13), 0, 0.9)
LEAF = M("Kit_Leaf", (0.16, 0.3, 0.1), 0, 0.7)
BLACK = M("Kit_Black", (0.04, 0.04, 0.045), 0, 0.6)
INS = M("Kit_Insulator", (0.75, 0.72, 0.66), 0, 0.3)
SIGN = M("Kit_Sign", (0.9, 0.85, 0.2), 0, 0.5)


# ---- 橋脚 ----
def pier_column():
    p = Part("KitPierColumn")
    ol = rrect(0, 0, 1.6, 1.3, 0.18, 4)
    rings = [[(x, y, z) for (x, z) in ol] for y in (0.0, 1.0)]
    p.loft(rings, CON)
    return p.finish(smooth_angle=50)


def pier_cap():
    """長さ 1（x = -0.5〜0.5）。断面の深さは中央 1.9m → 端 0.9m、幅 2.4m。上面 y = 0。"""
    p = Part("KitPierCap")
    xs = [-0.5, -0.42, -0.3, -0.15, 0.0, 0.15, 0.3, 0.42, 0.5]
    rings = []
    for x in xs:
        t = abs(x) / 0.5
        d = 1.9 - 1.0 * t ** 1.5
        sec = [(-1.2, 0.0), (1.2, 0.0), (1.2, -d + 0.15), (1.05, -d), (-1.05, -d), (-1.2, -d + 0.15)]
        rings.append([(x, y, z) for (z, y) in sec])
    # loft は z, y を使うので並びを整える
    rings = [[(r[0], r[1], r[2]) for r in ring] for ring in rings]
    p.loft(rings, CON)
    return p.finish(smooth_angle=35)


def pier_plain():
    p = Part("KitPier")
    ol = rrect(0, 0, 1.2, 1.2, 0.3, 5)
    rings = [[(x, y, z) for (x, z) in ol] for y in (0.0, 1.0)]
    p.loft(rings, CON)
    return p.finish(smooth_angle=50)


# ---- 照明柱 ----
def lamp_double():
    p = Part("KitLampDouble")
    p.box((0, 0.3, 0), (0.6, 0.6, 0.6), CON)                           # 基礎
    p.tube_y((0, 0, 0), 0.2, 0.2, 0.6, 1.0, GALV, 20)                    # ベース
    p.tube_y((0, 0, 0), 0.14, 0.085, 1.0, 10.2, GALV, 20)                # 細くなる柱
    for s in (-1, 1):
        pts = []
        for i in range(13):
            t = i / 12
            a = t * math.pi / 2
            pts.append((s * (1.6 * (1 - math.cos(a)) + 2.2 * t * t), 10.0 + 1.0 * math.sin(a), 0))
        p.sweep(pts, 0.075, GALV, 10, 0.055)
        hx = s * 3.75
        p.box((hx, 10.98, 0), (1.0, 0.12, 0.42), GALV)                   # 灯具
        p.box((hx, 10.91, 0), (0.86, 0.03, 0.34), LAMP)                  # 光る面
    return p.finish(smooth_angle=50)


def street_lamp():
    p = Part("KitStreetLamp")
    p.tube_y((0, 0, 0), 0.13, 0.13, 0.0, 0.5, GALV, 16)
    p.tube_y((0, 0, 0), 0.09, 0.06, 0.5, 7.6, GALV, 16)
    pts = []
    for i in range(11):
        t = i / 10
        a = t * math.pi / 2
        pts.append((-1.0 * (1 - math.cos(a)) - 0.9 * t * t, 7.4 + 0.6 * math.sin(a), 0))
    p.sweep(pts, 0.05, GALV, 8, 0.04)
    p.box((-2.15, 8.03, 0), (0.75, 0.1, 0.3), GALV)
    p.box((-2.15, 7.97, 0), (0.62, 0.02, 0.22), LAMP)
    p.box((0, 3.2, 0.09), (0.3, 0.6, 0.02), SIGN)                       # 柱の住所表示
    return p.finish(smooth_angle=50)


# ---- 電柱 ----
def denchu():
    p = Part("KitDenchu")
    p.tube_y((0, 0, 0), 0.19, 0.13, 0.0, 12.0, CON, 20)
    p.tube_y((0, 0, 0), 0.135, 0.0, 12.0, 12.15, CON, 20)
    # 腕金（上下2段）と碍子
    for y, w in ((11.3, 1.8), (10.3, 1.5)):
        p.box((0, y, 0.16), (w, 0.09, 0.09), GALV)
        for x in (-w / 2 + 0.12, -0.25, 0.25, w / 2 - 0.12):
            p.tube_y((x, 0, 0.16), 0.045, 0.035, y + 0.045, y + 0.2, INS, 10)
    # 変圧器（柱に抱かせた円筒2つ）
    for x in (-0.34, 0.34):
        p.tube_y((x, 0, -0.32), 0.26, 0.26, 7.6, 8.7, STEEL, 20)
        p.tube_y((x, 0, -0.32), 0.27, 0.0, 8.7, 8.82, STEEL, 20)
        p.tube_y((x, 0, -0.32), 0.03, 0.03, 8.82, 9.0, INS, 8)
    p.box((0, 8.2, -0.14), (0.9, 0.1, 0.12), GALV)
    p.box((0, 7.55, -0.14), (0.9, 0.08, 0.12), GALV)
    # 足場ボルト（互い違い）
    for k in range(14):
        y = 2.2 + k * 0.45
        a = (k % 2) * math.pi
        x, z = 0.2 * math.cos(a), 0.2 * math.sin(a) + 0.0
        p.box((x * 1.1, y, z), (0.24, 0.025, 0.025), GALV)
    # 巻き看板（黄色と黒の縞の下に、広告の板）
    p.tube_y((0, 0, 0), 0.188, 0.186, 0.4, 2.2, SIGN, 20, cap=False)
    p.box((0, 1.6, 0.22), (0.34, 1.2, 0.03), M("Kit_SignBlue", (0.1, 0.3, 0.7), 0, 0.5))
    return p.finish(smooth_angle=50)


# ---- 街路樹 ----
def tree():
    """街路樹：幹から枝を伸ばし、その先に小さな葉のかたまりをたくさん付ける（輪郭がでこぼこになるように）。"""
    p = Part("KitTree")
    rng = random.Random(7)
    p.tube_y((0, 0, 0), 0.17, 0.11, 0.0, 3.0, BARK, 12)
    tips = []
    for k in range(6):
        a = k * 1.05 + rng.random() * 0.4
        ln = 1.8 + rng.random() * 1.0
        up = 1.2 + rng.random() * 1.4
        mid = (math.cos(a) * ln * 0.45, 2.8 + up * 0.5, math.sin(a) * ln * 0.45)
        tip = (math.cos(a) * ln, 2.8 + up, math.sin(a) * ln)
        p.sweep([(0, 2.6, 0), mid, tip], 0.07, BARK, 6, 0.025)
        tips.append(tip)
    tips.append((0, 5.6, 0)); tips.append((0.6, 4.6, -0.5))
    n = 0
    for t in tips:
        for j in range(5):
            r = 0.6 + rng.random() * 0.5
            c = (t[0] + (rng.random() - 0.5) * 1.8, t[1] + (rng.random() - 0.4) * 1.3, t[2] + (rng.random() - 0.5) * 1.8)
            p.ico(c, r, LEAF, 1, 0.75, seed=n)
            n += 1
    return p.finish(smooth_angle=80)


for f in (pier_column, pier_cap, pier_plain, lamp_double, street_lamp, denchu, tree):
    f()

for o in bpy.context.scene.objects:
    o.select_set(o.name in COLL.objects)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={"MESH"}, apply_scale_options="FBX_SCALE_UNITS",
                         axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                         use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
print("書き出し完了:", OUT)
