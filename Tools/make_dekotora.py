"""
『デコトラ・レジェンド』デコトラ生成スクリプト v2（Blender 4.2 LTS 以降 / 5.x 用）

使い方:
  1. Blender を開く → 上部タブ「Scripting」→「開く」でこのファイルを選ぶ →「スクリプト実行」(▶)
  2. デスクトップに DekotoraTruck.fbx が書き出される（保存先は下の OUTPUT で変更可）
  3. その FBX を Unity の Assets/DekotoraLegend/Resources/ に入れる

オブジェクト名は Unity 側と対応している（変えると装飾の ON/OFF が効かなくなる）:
  Body                      素の車体
  Part_Aero / Part_Chrome / Part_Lights / Part_Side   装飾4種
  Proto_WheelFront / Proto_WheelRear                  Unity がタイヤ表示に使う原型（原点に置いてある）
  Wheel_*                                             Blender での確認用タイヤ（Unity では非表示）

マテリアル名 (DT_〜) も Unity 側が見ている。色や質感は Unity 側で付け直すので、
ここでの色は Blender 上での確認用。

寸法は Unity 側の当たり判定と同じ（全長10m・全幅2.5m・全高3.6m、原点は接地面の中心）。
座標は「Unity の向き」(x=右, y=上, z=前) で書き、Blender の向き (-Y が前, Z が上) に変換している。
"""

import math
import os
import sys

import bpy
import bmesh

# ---- 書き出し先 ----
_home = os.path.expanduser("~")
_desktop = os.path.join(_home, "Desktop")
OUTPUT = os.path.join(_desktop if os.path.isdir(_desktop) else _home, "DekotoraTruck.fbx")
if "--" in sys.argv:  # コマンドライン実行時:  blender -b -P make_dekotora.py -- 出力先.fbx
    _args = sys.argv[sys.argv.index("--") + 1:]
    if _args:
        OUTPUT = os.path.abspath(_args[0])

COLLECTION_NAME = "DekotoraTruck"
TEXTURE_DIR = os.path.dirname(OUTPUT)  # DekotoraMural.png などがあれば Blender 上でも貼る


# =============================================================================
# マテリアル
# =============================================================================
def make_material(name, color, metallic=0.0, roughness=0.5, emission=0.0, texture=None):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    mat.diffuse_color = (color[0], color[1], color[2], 1.0)
    bsdf = None
    for node in mat.node_tree.nodes:
        if node.type == "BSDF_PRINCIPLED":
            bsdf = node
            break
    if bsdf is None:
        return mat
    bsdf.inputs["Base Color"].default_value = (color[0], color[1], color[2], 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    emission_key = None
    for key in ("Emission Color", "Emission"):  # 入力名は Blender のバージョンで違う
        if key in bsdf.inputs:
            emission_key = key
            break
    if emission > 0.0 and emission_key is not None:
        bsdf.inputs[emission_key].default_value = (color[0], color[1], color[2], 1.0)
        if "Emission Strength" in bsdf.inputs:
            bsdf.inputs["Emission Strength"].default_value = emission
    if texture is not None:
        path = os.path.join(TEXTURE_DIR, texture)
        if os.path.exists(path):
            tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
            tex.image = bpy.data.images.load(path, check_existing=True)
            mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
            if emission > 0.0 and emission_key is not None:
                mat.node_tree.links.new(tex.outputs["Color"], bsdf.inputs[emission_key])
    return mat


def build_materials():
    return {
        "chassis": make_material("DT_Chassis", (0.03, 0.03, 0.035), 0.2, 0.6),
        "cab": make_material("DT_CabPaint", (0.50, 0.02, 0.04), 0.5, 0.2),
        "cargo": make_material("DT_Cargo", (0.62, 0.64, 0.68), 0.7, 0.35),
        "alu": make_material("DT_Aluminum", (0.45, 0.47, 0.50), 0.8, 0.4),
        "glass": make_material("DT_Glass", (0.02, 0.04, 0.07), 0.3, 0.05),
        "chrome": make_material("DT_Chrome", (0.92, 0.92, 0.95), 1.0, 0.05),
        "head": make_material("DT_HeadLight", (1.0, 0.95, 0.8), 0.0, 0.3, 5.0),
        "tail": make_material("DT_TailLight", (1.0, 0.06, 0.03), 0.0, 0.3, 3.0),
        "amber": make_material("DT_BulbAmber", (1.0, 0.55, 0.08), 0.0, 0.3, 8.0),
        "red": make_material("DT_BulbRed", (1.0, 0.08, 0.06), 0.0, 0.3, 8.0),
        "blue": make_material("DT_BulbBlue", (0.2, 0.45, 1.0), 0.0, 0.3, 8.0),
        "neon": make_material("DT_Neon", (0.45, 0.25, 1.0), 0.0, 0.3, 6.0),
        "side": make_material("DT_SidePaint", (0.60, 0.05, 0.07), 0.8, 0.15),
        "mural": make_material("DT_Mural", (0.9, 0.9, 0.9), 0.0, 0.4, 0.6, "DekotoraMural.png"),
        "mural_rear": make_material("DT_MuralRear", (0.9, 0.9, 0.9), 0.0, 0.4, 0.6, "DekotoraMuralRear.png"),
        "andon": make_material("DT_Andon", (1.0, 0.9, 0.8), 0.0, 0.4, 2.0, "DekotoraAndon.png"),
        "tire": make_material("DT_Tire", (0.015, 0.015, 0.015), 0.0, 0.9),
        # ---- 運転席 ----
        "glass_cab": make_material("DT_GlassCab", (0.05, 0.08, 0.12), 0.2, 0.05),
        "kinkazan": make_material("DT_Kinkazan", (0.6, 0.05, 0.1), 0.2, 0.45, 0.0, "Kinkazan.png"),
        "gold": make_material("DT_Gold", (1.0, 0.75, 0.3), 1.0, 0.2),
        "dash": make_material("DT_Dash", (0.04, 0.04, 0.045), 0.1, 0.5),
        "rubber": make_material("DT_Rubber", (0.03, 0.03, 0.03), 0.0, 0.9),
        "leather": make_material("DT_Leather", (0.3, 0.02, 0.03), 0.1, 0.35),
        "red": make_material("DT_Red", (0.8, 0.05, 0.05), 0.1, 0.4),
        "gauge_speed": make_material("DT_GaugeSpeed", (1, 1, 1), 0.0, 0.4, 1.0, "GaugeSpeed.png"),
        "gauge_tach": make_material("DT_GaugeTach", (1, 1, 1), 0.0, 0.4, 1.0, "GaugeTach.png"),
        "gauge_fuel": make_material("DT_GaugeFuel", (1, 1, 1), 0.0, 0.4, 1.0, "GaugeFuel.png"),
        "needle": make_material("DT_Needle", (1.0, 0.15, 0.05), 0.0, 0.3, 4.0),
        "display": make_material("DT_Display", (0.2, 1.0, 0.5), 0.0, 0.3, 3.0),
        "lamp_green": make_material("DT_LampGreen", (0.2, 1.0, 0.3), 0.0, 0.3, 4.0),
        "lamp_amber": make_material("DT_LampAmber", (1.0, 0.6, 0.1), 0.0, 0.3, 4.0),
        "lamp_red": make_material("DT_LampRed", (1.0, 0.1, 0.05), 0.0, 0.3, 4.0),
        "lamp_blue": make_material("DT_LampBlue", (0.2, 0.5, 1.0), 0.0, 0.3, 4.0),
        "crystal": make_material("DT_Crystal", (0.85, 0.9, 1.0), 0.0, 0.0, 1.0),
        "crystal_pink": make_material("DT_CrystalPink", (1.0, 0.25, 0.75), 0.0, 0.0, 1.2),
        "knob_crystal": make_material("DT_KnobCrystal", (0.9, 0.95, 1.0), 0.0, 0.02),
        "mirror": make_material("DT_Mirror", (0.75, 0.77, 0.8), 1.0, 0.02),
        "dome_lens": make_material("DT_DomeLens", (1.0, 0.9, 0.75), 0.0, 0.3, 1.2),
        "yellow": make_material("DT_Yellow", (0.95, 0.72, 0.08), 0.0, 0.4),
        "knob_core": make_material("DT_KnobCore", (0.75, 0.85, 1.0), 0.0, 0.2, 0.4),
        "knob_bubble": make_material("DT_KnobBubble", (1.0, 1.0, 1.0), 0.0, 0.1, 0.6),
        "leopard": make_material("DT_Leopard", (0.8, 0.55, 0.25), 0.0, 0.6, 0.0, "Leopard.png"),
        "sakura": make_material("DT_Sakura", (0.95, 0.65, 0.75), 0.0, 0.7, 0.0, "Sakura.png"),
        "botan": make_material("DT_Botan", (0.3, 0.08, 0.4), 0.0, 0.5, 0.0, "Botan.png"),
        "floormat": make_material("DT_FloorMat", (0.15, 0.1, 0.08), 0.0, 0.9, 0.0, "FloorMat.png"),
        "suede": make_material("DT_Suede", (0.6, 0.6, 0.58), 0.0, 0.85, 0.0, "Suede.png"),
        "nav": make_material("DT_Nav", (1, 1, 1), 0.0, 0.1, 1.2, "NavScreen.png"),
        "navmenu": make_material("DT_NavMenu", (1, 1, 1), 0.0, 0.1, 1.2, "NavMenu.png"),
        "frame": make_material("DT_Frame", (1, 1, 1), 0.0, 0.4, 0.2, "FrameOoiri.png"),
        "petal": make_material("DT_Petal", (1.0, 0.5, 0.72), 0.0, 0.6, 0.2),
        "petal_light": make_material("DT_PetalLight", (1.0, 0.72, 0.84), 0.0, 0.6, 0.2),
        "plush": make_material("DT_Plush", (0.04, 0.04, 0.05), 0.0, 0.95),
        "white": make_material("DT_White", (0.95, 0.95, 0.92), 0.0, 0.5),
        "gel": make_material("DT_Gel", (0.2, 0.5, 1.0), 0.0, 0.1, 1.0),
        "flower": make_material("DT_Flower", (1.0, 0.3, 0.7), 0.0, 0.2, 3.0),
        "velvet": make_material("DT_Velvet", (0.55, 0.03, 0.05), 0.0, 0.7, 0.0, "Velvet.png"),
        "wood": make_material("DT_Wood", (0.3, 0.13, 0.06), 0.0, 0.15, 0.0, "Wood.png"),
        "marble": make_material("DT_Marble", (0.25, 0.16, 0.11), 0.0, 0.05, 0.0, "Marble.png"),
        "crystal_gold": make_material("DT_CrystalGold", (1.0, 0.78, 0.4), 0.0, 0.0, 1.2),
        "bulb_warm": make_material("DT_BulbWarm", (1.0, 0.85, 0.6), 0.0, 0.3, 6.0),
    }


# =============================================================================
# メッシュの組み立て（Unity の向きで指定 → Blender の向きへ変換）
# =============================================================================
def to_blender(p):
    """Unity (x=右, y=上, z=前) → Blender (X, Y, Z)。FBX 経由で Unity に戻ると元の向きになる。"""
    return (-p[0], -p[2], p[1])


class MeshBuilder:
    def __init__(self, name, bevel=0.0, smooth=True, bevel_segments=2, smooth_angle=38.0):
        self.name = name
        self.bevel = bevel
        self.bevel_segments = bevel_segments
        self.smooth = smooth                  # 角度でなめらか / 角をつけ分ける
        self.smooth_angle = smooth_angle
        self.verts = []
        self.faces = []
        self.face_mats = []
        self.face_uvs = []
        self.mat_names = []
        self.bulbs = []                       # (頂点の開始, 終わり, 中心)。電飾の点灯パターン用

    def _mat_index(self, mat_name):
        if mat_name not in self.mat_names:
            self.mat_names.append(mat_name)
        return self.mat_names.index(mat_name)

    def _add(self, unity_points, faces, mat_name, uvs=None):
        base = len(self.verts)
        self.verts.extend(to_blender(p) for p in unity_points)
        names = mat_name if isinstance(mat_name, (list, tuple)) else [mat_name] * len(faces)
        for i, (f, name) in enumerate(zip(faces, names)):
            self.faces.append(tuple(base + v for v in f))
            self.face_mats.append(self._mat_index(name))
            self.face_uvs.append(uvs[i] if uvs is not None else None)

    # ---- 箱 ----
    def box(self, center, size, mat_name):
        cx, cy, cz = center
        hx, hy, hz = size[0] / 2.0, size[1] / 2.0, size[2] / 2.0
        pts = [
            (cx - hx, cy - hy, cz - hz), (cx + hx, cy - hy, cz - hz),
            (cx + hx, cy + hy, cz - hz), (cx - hx, cy + hy, cz - hz),
            (cx - hx, cy - hy, cz + hz), (cx + hx, cy - hy, cz + hz),
            (cx + hx, cy + hy, cz + hz), (cx - hx, cy + hy, cz + hz),
        ]
        faces = [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6), (1, 2, 6, 5), (0, 3, 7, 4)]
        self._add(pts, faces, mat_name)

    def both(self, center, size, mat_name):
        """左右対称に2つ置く箱（center の x は正の値で指定）。"""
        self.box((center[0], center[1], center[2]), size, mat_name)
        self.box((-center[0], center[1], center[2]), size, mat_name)

    # ---- 側面形状 (z, y) を左右 (x) に押し出した柱 ----
    def prism(self, profile, x0, x1, mat_name):
        n = len(profile)
        pts = [(x0, y, z) for (z, y) in profile] + [(x1, y, z) for (z, y) in profile]
        faces = [tuple(range(n)), tuple(range(n, 2 * n))]
        for i in range(n):
            j = (i + 1) % n
            faces.append((i, j, n + j, n + i))
        self._add(pts, faces, mat_name)

    # ---- 円柱（axis = 'x' / 'y' / 'z'）----
    def cyl(self, axis, center, radius, length, mat_name, segments=20):
        self.lathe(axis, center, [(-length / 2.0, 0.0), (-length / 2.0, radius), (length / 2.0, radius), (length / 2.0, 0.0)],
                   [mat_name] * 3, segments)

    # ---- 回転体。profile = [(軸方向の位置, 半径)]。半径0の点は軸上の1点になる ----
    def lathe(self, axis, center, profile, mats, segments=20):
        cx, cy, cz = center

        def place(t, r, a):
            u, v = r * math.cos(a), r * math.sin(a)
            if axis == "x":
                return (cx + t, cy + u, cz + v)
            if axis == "y":
                return (cx + u, cy + t, cz + v)
            return (cx + u, cy + v, cz + t)

        pts = []
        rings = []
        for (t, r) in profile:
            if r <= 1e-6:
                rings.append([len(pts)])
                pts.append(place(t, 0.0, 0.0))
            else:
                ring = []
                for i in range(segments):
                    ring.append(len(pts))
                    pts.append(place(t, r, 2.0 * math.pi * i / segments))
                rings.append(ring)
        faces = []
        face_mats = []
        for k in range(len(rings) - 1):
            a, b = rings[k], rings[k + 1]
            for i in range(segments):
                j = (i + 1) % segments
                if len(a) == 1 and len(b) == 1:
                    continue
                if len(a) == 1:
                    faces.append((a[0], b[i], b[j]))
                elif len(b) == 1:
                    faces.append((a[i], a[j], b[0]))
                else:
                    faces.append((a[i], a[j], b[j], b[i]))
                face_mats.append(mats[k])
        self._add(pts, faces, face_mats)

    # ---- 絵を貼る板。p0→p1 が絵の左下→右下、p3 が左上（外から見た向き）----
    def panel(self, p0, p1, p2, p3, mat_name):
        self._add([p0, p1, p2, p3], [(0, 1, 2, 3)], mat_name, uvs=[[(0, 0), (1, 0), (1, 1), (0, 1)]])

    # ---- 電球：メッキの台座と丸いレンズ。normal = 光る向き（'x','-x','y','-y','z','-z'）----
    def bulb(self, center, diameter, mat_name, normal=None, segments=10):
        r = diameter / 2.0
        if normal is None:
            # 向きの指定が無いときは、車体の外側を向く（x が大きければ横、それ以外は前後）
            cx, cy, cz = center
            if abs(cx) > 1.2:
                normal = "x" if cx > 0 else "-x"
            elif cz > 4.5:
                normal = "z"
            elif cz < -4.5:
                normal = "-z"
            else:
                normal = "y"
        axis = normal[-1]
        sg = -1.0 if normal.startswith("-") else 1.0
        t0 = -r * 0.25
        prof = [(t0, 0.0), (t0, r * 1.25), (t0 + r * 0.22, r * 1.25), (t0 + r * 0.3, r * 1.0)]
        mats = ["chrome", "chrome", "chrome"]
        steps = 4
        for i in range(1, steps + 1):
            a = (math.pi / 2.0) * i / steps
            prof.append((t0 + r * 0.3 + r * 0.85 * math.sin(a), r * 1.0 * math.cos(a)))
            mats.append(mat_name)
        prof = [(sg * t, rr) for (t, rr) in prof]
        if "chrome" not in self.mat_names:
            self.mat_names.append("chrome")
        v0 = len(self.verts)
        self.lathe(axis, center, prof, mats, segments)
        self.bulbs.append((v0, len(self.verts), tuple(center)))

    def _bulb_data(self):
        """電球ごとの値を、2つ目のUV（BulbData）に入れる。Unity の電飾シェーダーが読む。
        u = 流れる順番（前→後ろ、中央→外側。メートル）、v = 電球ごとの乱数(0〜1) + 交互点灯の組 × 2。
        電球でない頂点は v = -1。"""
        data = [(0.0, -1.0)] * len(self.verts)
        cs = [b[2] for b in self.bulbs]
        for i, (v0, v1, c) in enumerate(self.bulbs):
            x, y, z = c
            flow = (5.3 - z) + abs(x) * 0.8
            rnd = (math.sin(x * 12.9898 + y * 78.233 + z * 37.719) * 43758.5453) % 1.0
            # 交互点灯：いちばん近い電球の方向を「列の向き」とし、その向きの番号の偶奇で2組に分ける
            best, bd = None, 1e9
            for j, o in enumerate(cs):
                if j == i:
                    continue
                d = (o[0] - x) ** 2 + (o[1] - y) ** 2 + (o[2] - z) ** 2
                if d < bd:
                    bd, best = d, o
            parity = 0
            if best is not None:
                dist = math.sqrt(bd)
                diff = [abs(best[k] - c[k]) for k in range(3)]
                ax = diff.index(max(diff))
                parity = int(round(c[ax] / max(dist, 0.01))) % 2
            for v in range(v0, v1):
                data[v] = (flow, rnd + 2.0 * parity)
        return data

    # ---- 向きを指定した箱。axes = 3本の単位ベクトル（Unity の向き）、half = 半分の長さ ----
    def obox(self, center, axes, half, mat_name):
        c = center
        pts = []
        for k in range(8):
            sx = 1 if k & 1 else -1
            sy = 1 if k & 2 else -1
            sz = 1 if k & 4 else -1
            pts.append(tuple(c[i] + axes[0][i] * half[0] * sx + axes[1][i] * half[1] * sy + axes[2][i] * half[2] * sz for i in range(3)))
        faces = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
        self._add(pts, faces, mat_name)

    # ---- 断面 (z, y) の列を x 方向へつないだ形（左右の端で断面を変えられる）----
    def loft_x(self, stations, mat_name, cap_mat=None):
        """stations = [(x, [(z, y), ...])]。断面の点の数はすべて同じにすること。"""
        n = len(stations[0][1])
        pts = []
        for x, sec in stations:
            pts.extend((x, y, z) for (z, y) in sec)
        faces, mats = [], []
        for i in range(len(stations) - 1):
            a, b = i * n, (i + 1) * n
            for k in range(n):
                j = (k + 1) % n
                faces.append((a + k, a + j, b + j, b + k))
                mats.append(mat_name(i, k) if callable(mat_name) else mat_name)
        last = (len(stations) - 1) * n
        faces.append(tuple(range(n)))
        faces.append(tuple(range(last, last + n)))
        cm = cap_mat or (mat_name if not callable(mat_name) else "chassis")
        mats += [cm, cm]
        self._add(pts, faces, mats)

    def create(self, collection, materials, parent=None, fix_normals=True):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata(self.verts, [], self.faces)
        for mat_name in self.mat_names:
            mesh.materials.append(materials[mat_name])
        for poly, idx in zip(mesh.polygons, self.face_mats):
            poly.material_index = idx
        uv_layer = mesh.uv_layers.new(name="UVMap")
        for poly, uvs in zip(mesh.polygons, self.face_uvs):
            if uvs is None:
                continue
            for k, loop_index in enumerate(poly.loop_indices):
                uv_layer.data[loop_index].uv = uvs[k]
        if self.bulbs:
            bd = self._bulb_data()
            bl = mesh.uv_layers.new(name="BulbData")
            for loop in mesh.loops:
                bl.data[loop.index].uv = bd[loop.vertex_index]
            mesh.uv_layers.active = uv_layer
            uv_layer.active_render = True
        mesh.update()
        mesh.validate()

        # 面の向きを外向きにそろえ、角を少し丸める（ハイライトが乗って金属らしく見える）
        bm = bmesh.new()
        bm.from_mesh(mesh)
        if fix_normals:
            # 絵の板（UV付きの1枚板）は指定した向きを保つため、閉じた形だけ対象にする
            closed = [f for f in bm.faces if all(len(e.link_faces) == 2 for e in f.edges)]
            if closed:
                bmesh.ops.recalc_face_normals(bm, faces=closed)
        if self.bevel > 0.0:
            edges = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > math.radians(40)]
            if edges:
                bmesh.ops.bevel(bm, geom=edges, offset=self.bevel, offset_type="OFFSET", segments=self.bevel_segments,
                                profile=0.5, affect="EDGES", clamp_overlap=True)
        # 5角形以上の面は Blender 側で三角形に分ける（Unity で捨てられないように）
        ngons = [f for f in bm.faces if len(f.verts) > 4]
        if ngons:
            bmesh.ops.triangulate(bm, faces=ngons, quad_method="BEAUTY", ngon_method="BEAUTY")
        if self.smooth:
            # なめらかに見せ、折れ目の強い所だけ角を立てる
            limit = math.radians(self.smooth_angle)
            for f in bm.faces:
                f.smooth = True
            for e in bm.edges:
                if len(e.link_faces) == 2 and e.calc_face_angle(0.0) > limit:
                    e.smooth = False
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()

        obj = bpy.data.objects.new(self.name, mesh)
        collection.objects.link(obj)
        if self.smooth:
            # 面の広さで法線を重みづけ（面取りした箱の平らな面がゆがんで見えないように）
            mod = obj.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
            mod.mode = "FACE_AREA"
            mod.weight = 50
            mod.keep_sharp = True
        if parent is not None:
            obj.parent = parent
        return obj


def frange(start, stop, step):
    v = start
    while v <= stop + 1e-6:
        yield v
        v += step


def arc_profile(cz, cy, r_in, r_out, a0_deg, a1_deg, n=24):
    """フェンダー用の弧。(z, y) の閉じた輪郭を返す。"""
    outer = []
    inner = []
    for i in range(n + 1):
        a = math.radians(a0_deg + (a1_deg - a0_deg) * i / n)
        outer.append((cz + r_out * math.cos(a), cy + r_out * math.sin(a)))
        inner.append((cz + r_in * math.cos(a), cy + r_in * math.sin(a)))
    return outer + inner[::-1]


# =============================================================================
# タイヤ
# =============================================================================
def add_wheel(mb, center, outward, rear):
    """outward = +1 なら車の右側（外側が +x）、-1 なら左側。rear = True でダブルタイヤ。
    デコトラらしく、メッキのホイールキャップとナットキャップを付ける。"""
    o = outward
    cx, cy, cz = center
    tire_w = 0.30
    R = 0.5
    offsets = [0.0] if not rear else [-0.16, 0.16]
    hw = tire_w / 2
    for off in offsets:
        c = (cx + o * off, cy, cz)
        # タイヤ：ふくらんだ側面、肩の丸み、トレッドの縦溝
        prof = [(-hw * 0.82, 0.29), (-hw * 0.95, 0.33), (-hw * 1.02, 0.40), (-hw * 0.98, 0.46), (-hw * 0.85, 0.49), (-hw * 0.7, 0.5)]
        for g in (-0.45, -0.15, 0.15, 0.45):     # 溝
            prof += [(hw * (g - 0.06), 0.5), (hw * (g - 0.05), 0.485), (hw * (g + 0.05), 0.485), (hw * (g + 0.06), 0.5)]
        prof += [(hw * 0.7, 0.5), (hw * 0.85, 0.49), (hw * 0.98, 0.46), (hw * 1.02, 0.40), (hw * 0.95, 0.33), (hw * 0.82, 0.29)]
        prof = [(o * t, r) for (t, r) in prof]
        mb.lathe("x", c, prof, ["tire"] * (len(prof) - 1), 32)
    c = (cx, cy, cz)
    face = hw + (0.16 if rear else 0.0)            # 外側のタイヤの外面
    if not rear:
        # 前輪：リムのメッキの縁 → 鉄の皿 → 大きなメッキのハブキャップ
        rim = [(face * 0.84, 0.295), (face * 0.84 + 0.012, 0.29), (face * 0.84 + 0.004, 0.272), (face * 0.84 - 0.03, 0.262),
               (face * 0.84 - 0.045, 0.2), (face * 0.84 - 0.04, 0.17)]
        mb.lathe("x", c, [(o * t, r) for (t, r) in rim], ["chrome", "chrome", "chrome", "alu", "alu"], 32)
        f0 = face * 0.84 - 0.04
        cap = [(f0, 0.17), (f0 + 0.015, 0.168), (f0 + 0.03, 0.15), (f0 + 0.05, 0.11), (f0 + 0.075, 0.07), (f0 + 0.09, 0.03), (f0 + 0.095, 0.0)]
        mb.lathe("x", c, [(o * t, r) for (t, r) in cap], ["chrome"] * 6, 32)
        nut_r, nut_x, n_nut = 0.215, f0 - 0.005, 8
    else:
        # 後輪：深いお皿型のメッキカバーと、突き出たハブ
        rim = [(face * 0.92, 0.295), (face * 0.92 + 0.01, 0.29), (face * 0.92, 0.27), (face * 0.92 - 0.06, 0.25),
               (face * 0.92 - 0.12, 0.2), (face * 0.92 - 0.13, 0.15)]
        mb.lathe("x", c, [(o * t, r) for (t, r) in rim], ["chrome"] * 5, 32)
        f0 = face * 0.92 - 0.13
        hub = [(f0, 0.15), (f0 + 0.01, 0.15), (f0 + 0.03, 0.13), (f0 + 0.03, 0.11), (f0 + 0.06, 0.1), (f0 + 0.1, 0.08), (f0 + 0.12, 0.05),
               (f0 + 0.13, 0.0)]
        mb.lathe("x", c, [(o * t, r) for (t, r) in hub], ["chrome"] * 7, 32)
        nut_r, nut_x, n_nut = 0.125, f0 + 0.03, 8
    # ナットキャップ（メッキの砲弾形）
    for i in range(n_nut):
        a = 2 * math.pi * i / n_nut + math.pi / n_nut
        p = (cx + o * nut_x, cy + nut_r * math.cos(a), cz + nut_r * math.sin(a))
        mb.lathe("x", p, [(0.0, 0.0), (0.0, 0.022), (o * 0.02, 0.022), (o * 0.04, 0.016), (o * 0.055, 0.008), (o * 0.06, 0.0)],
                 ["chrome"] * 5, 10)
    # 内側のふた
    inner = -(hw + (0.16 if rear else 0.0))
    mb.lathe("x", c, [(o * inner * 0.85, 0.29), (o * inner * 0.85, 0.0)], ["chassis"], 24)


# =============================================================================
# デコトラ本体（寸法は Unity 側の TruckController と同じ）
# =============================================================================
WHEELS = [(-1.05, 3.6, False), (1.05, 3.6, False), (-1.05, -2.4, True), (1.05, -2.4, True), (-1.05, -3.7, True), (1.05, -3.7, True)]
FRONT_WHEEL_X = 1.05
REAR_WHEEL_X = 0.93   # ダブルタイヤの中心（外端がおよそ 1.24）


def build_body(collection, materials, root):
    b = MeshBuilder("Body", bevel=0.012)

    # ---- フレーム・足回り ----
    b.both((0.45, 0.72, -0.4), (0.16, 0.26, 9.0), "chassis")
    for z in (3.6, -2.4, -3.7):
        b.cyl("x", (0, 0.5, z), 0.11, 1.9, "chassis", 10)
    b.box((0, 0.55, -3.05), (0.5, 0.4, 0.5), "chassis")
    b.cyl("z", (0, 0.6, 0.5), 0.06, 5.2, "chassis", 8)  # プロペラシャフト

    # ---- キャブ：外板・ガラス・運転席は make_cabin.py で作る ----
    b.prism([(5.03, 2.0), (5.05, 2.0), (5.047, 2.06), (5.027, 2.06)], -1.12, 1.12, "chassis")  # ガラス下の縁
    for x in (-0.48, 0.48):                                      # ワイパー
        b.box((x, 2.1, 5.06), (0.78, 0.022, 0.025), "chassis")
        b.box((x + 0.36, 2.07, 5.05), (0.06, 0.04, 0.04), "chassis")
    # ドア
    b.both((1.228, 1.9, 3.78), (0.012, 2.1, 0.02), "chassis")   # ドアの見切り
    b.both((1.228, 1.9, 4.82), (0.012, 2.1, 0.02), "chassis")
    b.both((1.24, 1.95, 3.95), (0.03, 0.05, 0.16), "alu")       # ドアハンドル
    b.both((1.16, 0.62, 4.3), (0.3, 0.06, 0.6), "alu")          # ステップ
    b.both((1.16, 0.95, 4.3), (0.3, 0.05, 0.6), "alu")
    # ミラー（純正）
    b.both((1.36, 2.55, 4.95), (0.08, 0.42, 0.18), "chassis")
    b.both((1.29, 2.7, 4.92), (0.14, 0.03, 0.03), "chassis")
    # フロントパネル・グリル
    b.box((0, 1.5, 5.035), (2.0, 0.62, 0.04), "chassis")
    for y in frange(1.28, 1.72, 0.11):
        b.box((0, y, 5.06), (1.8, 0.035, 0.02), "alu")
    b.box((0, 1.9, 5.04), (0.5, 0.1, 0.03), "alu")              # エンブレム台
    # 純正バンパーとライト
    b.box((0, 0.74, 5.1), (2.44, 0.34, 0.24), "chassis")
    b.both((0.84, 1.04, 5.06), (0.66, 0.24, 0.1), "chassis")
    for x in (0.68, 0.94):
        for sx in (-1, 1):
            b.bulb((sx * x, 1.04, 5.1), 0.15, "head", "z", 20)
    b.both((1.14, 1.04, 5.1), (0.08, 0.14, 0.04), "amber")
    b.both((0.6, 0.74, 5.225), (0.22, 0.1, 0.02), "head")       # フォグ
    # キャブ上のマーカー（純正の速度表示灯）
    for x in (-0.3, 0.0, 0.3):
        b.box((x, 3.08, 4.6), (0.12, 0.06, 0.08), "amber")
    # キャブ背面とエアクリーナー
    b.box((0, 1.9, 3.2), (2.2, 2.0, 0.08), "chassis")
    b.cyl("y", (-1.0, 2.3, 3.14), 0.09, 1.8, "chassis", 10)

    # ---- フェンダー ----
    b.prism(arc_profile(3.6, 0.5, 0.58, 0.63, 15, 165), 0.82, 1.25, "chassis")
    b.prism(arc_profile(3.6, 0.5, 0.58, 0.63, 15, 165), -1.25, -0.82, "chassis")
    b.both((1.03, 1.1, -3.05), (0.62, 0.04, 2.7), "chassis")
    b.both((1.03, 0.62, -4.42), (0.6, 0.62, 0.03), "chassis")   # 泥よけ
    b.both((1.03, 0.4, -4.44), (0.5, 0.08, 0.02), "tail")
    b.both((1.03, 0.75, -1.72), (0.6, 0.7, 0.03), "chassis")

    # ---- 燃料タンク・バッテリー・エアタンク ----
    tank_lathe(b, (-0.98, 0.72, 1.4), 0.3, 1.3, "alu")
    for z in (0.95, 1.85):
        b.cyl("z", (-0.98, 0.72, z), 0.31, 0.05, "chassis", 24)
    b.box((0.98, 0.76, 1.6), (0.5, 0.5, 0.9), "chassis")
    b.cyl("z", (0.95, 0.62, 0.5), 0.13, 0.9, "chassis", 10)
    b.both((1.2, 0.6, -0.4), (0.04, 0.1, 2.4), "alu")           # サイドガード
    b.both((1.2, 0.85, -0.4), (0.04, 0.1, 2.4), "alu")

    # ---- 荷台 ----
    b.box((0, 1.14, -0.95), (2.3, 0.18, 8.0), "chassis")
    b.box((0, 2.42, -0.95), (2.5, 2.4, 8.1), "cargo")
    for z in frange(-4.8, 2.9, 0.385):                           # 側面のリブ
        b.both((1.256, 2.42, z), (0.014, 2.24, 0.05), "cargo")
    b.both((1.255, 3.56, -0.95), (0.03, 0.1, 8.1), "alu")       # 上下のレール
    b.both((1.255, 1.27, -0.95), (0.03, 0.1, 8.1), "alu")
    for z in (3.07, -4.97):                                      # コーナーポスト
        b.both((1.235, 2.42, z), (0.07, 2.4, 0.07), "alu")
    # 後ろ扉
    b.box((0, 2.42, -5.01), (0.03, 2.3, 0.03), "chassis")
    for x in (-0.9, -0.3, 0.3, 0.9):
        b.cyl("y", (x, 2.42, -5.03), 0.02, 2.3, "alu", 8)
        b.box((x, 1.9, -5.045), (0.12, 0.05, 0.03), "alu")
    for y in (1.6, 2.4, 3.2):
        b.both((1.2, y, -5.02), (0.1, 0.12, 0.03), "alu")       # ヒンジ
    # リアバンパーとテール
    b.box((0, 0.62, -4.96), (2.3, 0.14, 0.12), "chassis")
    b.both((0.82, 0.92, -5.02), (0.62, 0.2, 0.06), "chassis")
    for x, m in ((0.62, "head"), (0.82, "amber"), (1.02, "tail")):
        b.box((x, 0.92, -5.055), (0.16, 0.14, 0.02), m)
        b.box((-x, 0.92, -5.055), (0.16, 0.14, 0.02), m)
    b.create(collection, materials, root)


def tank_lathe(mb, center, r, length, mat):
    """角の丸い円筒（燃料タンク）。"""
    h = length / 2
    prof = [(-h, 0.0), (-h, r * 0.7), (-h + r * 0.08, r * 0.92), (-h + r * 0.25, r), (h - r * 0.25, r), (h - r * 0.08, r * 0.92), (h, r * 0.7), (h, 0.0)]
    mb.lathe("z", center, prof, [mat] * 7, 32)


def angled_k(x, inner, outer, k_end):
    """左右の端を斜めに落とす割合（inner までは 1、outer で k_end）。"""
    ax = abs(x)
    if ax <= inner:
        return 1.0
    t = min(1.0, (ax - inner) / (outer - inner))
    return 1.0 - (1.0 - k_end) * t


def bumper_front(a):
    """舟形バンパー：端を斜めに落とした大きなバンパー。上面・前面は赤、角の帯はメッキ。"""
    z0 = 5.08
    prof = [(0.0, 0.2), (0.62, 0.2), (0.80, 0.29), (0.87, 0.40), (0.87, 0.64), (0.80, 0.76), (0.62, 0.86), (0.0, 0.86)]
    mats = ["chrome", "chrome", "cab", "cab", "chrome", "cab", "cab", "chassis"]
    xs = [-1.26, -1.2, -1.1, -0.98, -0.5, 0.0, 0.5, 0.98, 1.1, 1.2, 1.26]
    st = []
    for x in xs:
        k = angled_k(x, 0.98, 1.26, 0.45)
        st.append((x, [(z0 + dz * k, y) for (dz, y) in prof]))
    a.loft_x(st, lambda i, kk: mats[kk], "chrome")
    return z0, prof


def build_aero(collection, materials, root):
    a = MeshBuilder("Part_Aero", bevel=0.012)
    z0, prof = bumper_front(a)
    zf = z0 + 0.87
    # 前面のメッキの帯とライト
    a.box((0, 0.52, zf + 0.004), (1.96, 0.035, 0.012), "chrome")
    for x in (-0.85, -0.6, 0.6, 0.85):
        a.bulb((x, 0.52, zf), 0.17, "head", "z", 20)
    for x in (-0.36, 0.36):
        a.bulb((x, 0.52, zf), 0.12, "amber", "z", 16)
    a.box((0, 0.33, zf + 0.008), (0.42, 0.2, 0.012), "chassis")       # ナンバー
    a.box((0, 0.33, zf + 0.014), (0.36, 0.17, 0.01), "white")
    # 上面の前縁のマーカー列
    for x in frange(-0.9, 0.9, 0.18):
        a.bulb((x, 0.8, z0 + 0.735), 0.07, "amber", "z", 10)
    # 斜めの角のライト
    for s in (-1, 1):
        for y in (0.42, 0.62):
            x = s * 1.12
            k = angled_k(x, 0.98, 1.26, 0.45)
            a.bulb((x, y, z0 + 0.87 * k + 0.02), 0.1, "amber", "z", 12)
    # バイザー：メッキのひさし、端は斜め
    vprof = [(4.72, 3.04), (5.55, 2.73), (5.67, 2.73), (5.71, 2.78), (5.63, 2.84), (4.72, 3.2)]
    vm = ["chassis", "chrome", "chrome", "chrome", "chrome", "chrome"]
    st = []
    for x in [-1.27, -1.2, -1.1, 0.0, 1.1, 1.2, 1.27]:
        k = angled_k(x, 1.1, 1.27, 0.55)
        st.append((x, [(4.72 + (z - 4.72) * k, y) for (z, y) in vprof]))
    a.loft_x(st, lambda i, kk: vm[kk], "chrome")
    for x in frange(-1.0, 1.0, 0.2):
        a.bulb((x, 2.74, 5.6), 0.07, "amber", "-y", 10)
    # シートキャリア（キャブ上の荷台）
    a.box((0, 3.1, 4.0), (2.3, 0.05, 1.3), "alu")
    for x in (-1.15, 1.15):
        a.cyl("z", (x, 3.36, 4.0), 0.025, 1.3, "chrome", 12)
        for z in (3.4, 4.0, 4.6):
            a.cyl("y", (x, 3.23, z), 0.02, 0.26, "chrome", 12)
    a.cyl("x", (0, 3.36, 3.38), 0.025, 2.3, "chrome", 12)
    # ヤンキーホーン（屋根の上のラッパ）
    for x in (-0.32, 0.32):
        horn = [(-0.3, 0.0), (-0.3, 0.035), (-0.1, 0.03), (0.1, 0.04), (0.2, 0.06), (0.26, 0.09), (0.29, 0.11), (0.3, 0.115), (0.3, 0.0)]
        a.lathe("z", (x, 3.24, 4.15), horn, ["chrome"] * 8, 20)
        a.box((x, 3.15, 4.0), (0.05, 0.1, 0.05), "chrome")
    # ミラーステー（大型）
    for s in (-1, 1):
        a.cyl("y", (s * 1.5, 2.45, 5.0), 0.022, 1.3, "chrome", 12)
        a.cyl("x", (s * 1.37, 3.08, 5.0), 0.022, 0.3, "chrome", 12)
        a.cyl("x", (s * 1.37, 1.82, 5.0), 0.022, 0.3, "chrome", 12)
        a.box((s * 1.56, 2.55, 5.0), (0.1, 0.62, 0.3), "chrome")
        a.box((s * 1.56, 2.55, 4.848), (0.08, 0.56, 0.01), "glass")
        a.bulb((s * 1.56, 2.9, 5.15), 0.07, "amber", "z", 10)
    # リアの箱型バンパー：メッキ、角型テールを2段
    rprof = [(-5.0, 0.3), (-5.0, 0.82), (-5.32, 0.82), (-5.42, 0.73), (-5.42, 0.38), (-5.34, 0.3)]
    st = []
    for x in [-1.26, -1.18, -1.05, 0.0, 1.05, 1.18, 1.26]:
        k = angled_k(x, 1.05, 1.26, 0.5)
        st.append((x, [(-5.0 + (z + 5.0) * k, y) for (z, y) in rprof]))
    a.loft_x(st, "chrome", "chrome")
    for row, y in enumerate((0.47, 0.64)):
        for i, x in enumerate(frange(-0.99, 0.99, 0.18)):
            m = "tail" if (i + row) % 3 else "amber"
            a.box((x, y, -5.425), (0.15, 0.12, 0.012), "chassis")
            a.box((x, y, -5.432), (0.13, 0.1, 0.01), m)
    a.box((0, 0.3, -5.2), (2.52, 0.04, 0.45), "chrome")
    a.create(collection, materials, root)


def build_chrome(collection, materials, root):
    c = MeshBuilder("Part_Chrome", bevel=0.01)
    # フロントグリル：黒い奥に、メッキの枠と縦の格子、中央のエンブレム
    c.box((0, 1.5, 5.045), (2.06, 0.7, 0.02), "chassis")
    for (y, h) in ((1.84, 0.05), (1.16, 0.05)):
        c.box((0, y, 5.065), (2.1, h, 0.05), "chrome")
    for x in (-1.03, 1.03):
        c.box((x, 1.5, 5.065), (0.05, 0.73, 0.05), "chrome")
    for x in frange(-0.95, 0.95, 0.1):
        c.cyl("y", (x, 1.5, 5.07), 0.014, 0.64, "chrome", 10)
    for y in (1.36, 1.64):
        c.box((0, y, 5.085), (1.96, 0.02, 0.02), "chrome")
    c.obox((0, 1.5, 5.11), ((0.7071, 0.7071, 0), (-0.7071, 0.7071, 0), (0, 0, 1)), (0.11, 0.11, 0.02), "chrome")
    c.obox((0, 1.5, 5.125), ((0.7071, 0.7071, 0), (-0.7071, 0.7071, 0), (0, 0, 1)), (0.08, 0.08, 0.01), "cab")
    c.box((0, 0.74, 5.225), (2.46, 0.38, 0.03), "chrome")
    c.box((0, 2.0, 5.045), (2.3, 0.06, 0.03), "chrome")
    c.both((1.228, 1.35, 4.3), (0.014, 0.9, 1.0), "chrome")     # ドア下のメッキパネル
    c.both((1.228, 1.9, 3.36), (0.014, 2.2, 0.18), "chrome")    # キャブ後ろの柱（小窓にかからない幅）
    # マフラー（キャブ後ろの縦出し）
    for s in (-1, 1):
        c.cyl("y", (s * 1.08, 2.4, 3.16), 0.075, 2.9, "chrome", 12)
        c.cyl("y", (s * 1.08, 3.92, 3.16), 0.09, 0.2, "chrome", 12)
    # タンク・バッテリーのカバー
    tank_lathe(c, (-0.98, 0.72, 1.4), 0.312, 1.24, "chrome")
    for z in (1.0, 1.4, 1.8):
        c.cyl("z", (-0.98, 0.72, z), 0.318, 0.03, "chrome", 32)
    c.box((0.98, 0.76, 1.6), (0.52, 0.52, 0.86), "chrome")
    # 荷台：ウロコ風の腰板、上下レール、コーナー、扉枠
    c.both((1.265, 1.62, -0.95), (0.012, 0.62, 8.12), "chrome")
    c.box((0, 3.64, -0.95), (2.56, 0.05, 8.16), "chrome")
    c.both((1.262, 1.27, -0.95), (0.03, 0.12, 8.14), "chrome")
    for z in (3.08, -4.98):
        c.both((1.24, 2.42, z), (0.08, 2.42, 0.08), "chrome")
    c.box((0, 3.58, -5.03), (2.5, 0.1, 0.03), "chrome")
    c.box((0, 1.26, -5.03), (2.5, 0.1, 0.03), "chrome")
    c.box((0, 0.62, -5.03), (2.34, 0.18, 0.04), "chrome")
    # フェンダーのメッキ
    c.prism(arc_profile(3.6, 0.5, 0.63, 0.65, 15, 165), 0.84, 1.26, "chrome")
    c.prism(arc_profile(3.6, 0.5, 0.63, 0.65, 15, 165), -1.26, -0.84, "chrome")
    c.both((1.03, 1.125, -3.05), (0.64, 0.02, 2.72), "chrome")
    # はしご（荷台前面の左）
    for x in (-0.95, -0.55):
        c.cyl("y", (x, 2.4, 3.14), 0.02, 2.4, "chrome", 8)
    for y in frange(1.4, 3.4, 0.4):
        c.cyl("x", (-0.75, y, 3.14), 0.016, 0.4, "chrome", 8)
    # 鳥居（キャブの後ろに立つメッキの飾り枠）と電球
    zt = 3.19
    for x in (-1.2, 1.2):
        c.box((x, 3.6, zt), (0.07, 1.16, 0.07), "chrome")
        c.box((x, 3.04, zt), (0.12, 0.05, 0.12), "chrome")
    st = []
    for x in [v * 0.1 for v in range(-14, 15)]:
        lift = 0.1 * (abs(x) / 1.4) ** 3
        y = 4.18 + lift
        st.append((x, [(zt - 0.07, y - 0.05), (zt + 0.07, y - 0.05), (zt + 0.09, y + 0.04), (zt - 0.09, y + 0.04)]))
    c.loft_x(st, "chrome", "chrome")
    c.box((0, 3.95, zt), (2.5, 0.07, 0.06), "chrome")
    c.box((0, 4.06, zt + 0.0), (0.42, 0.16, 0.05), "chrome")
    c.box((0, 4.06, zt + 0.028), (0.36, 0.12, 0.01), "cab")
    for x in frange(-1.3, 1.3, 0.2):
        lift = 0.1 * (abs(x) / 1.4) ** 3
        c.bulb((x, 4.27 + lift, zt + 0.02), 0.07, "amber", "y", 10)
        c.bulb((x, 3.95, zt + 0.04), 0.06, "blue", "z", 10)
    for x in (-1.2, 1.2):
        for y in frange(3.15, 3.85, 0.14):
            c.bulb((x, y, zt + 0.04), 0.06, "red", "z", 10)
    # 泥よけのメッキ板
    for s in (-1, 1):
        c.box((s * 1.03, 0.9, -4.45), (0.6, 0.18, 0.02), "chrome")
        for x in (0.82, 1.03, 1.24):
            c.bulb((s * x, 0.9, -4.47), 0.05, "red", "-z", 8)
    c.create(collection, materials, root)


def build_lights(collection, materials, root):
    l = MeshBuilder("Part_Lights")
    # アンドン（行灯）：キャブ上の電飾看板
    l.box((0, 3.5, 4.98), (1.9, 0.5, 0.14), "chassis")
    for (y, h) in ((3.255, 0.03), (3.745, 0.03)):
        l.box((0, y, 5.0), (1.96, h, 0.16), "chrome")
    for x in (-0.965, 0.965):
        l.box((x, 3.5, 5.0), (0.03, 0.52, 0.16), "chrome")
    l.panel((0.9, 3.28, 5.052), (-0.9, 3.28, 5.052), (-0.9, 3.72, 5.052), (0.9, 3.72, 5.052), "andon")
    # 荷台の箱絵（左右と後ろ）。外から見て文字が正しく読める向き
    y0, y1 = 1.97, 3.5
    l.panel((-1.272, y0, 2.9), (-1.272, y0, -4.8), (-1.272, y1, -4.8), (-1.272, y1, 2.9), "mural")   # 左側面
    l.panel((1.272, y0, -4.8), (1.272, y0, 2.9), (1.272, y1, 2.9), (1.272, y1, -4.8), "mural")       # 右側面
    l.panel((-1.12, 1.36, -5.05), (1.12, 1.36, -5.05), (1.12, 3.5, -5.05), (-1.12, 3.5, -5.05), "mural_rear")
    # マーカーランプ：荷台の上下の縁
    for z in frange(-4.85, 2.95, 0.3):
        for x in (-1.285, 1.285):
            l.bulb((x, 3.58, z), 0.1, "amber")
            l.bulb((x, 1.9, z), 0.1, "amber")
    # 荷台前後の縦の列
    for y in frange(2.05, 3.45, 0.28):
        for x in (-1.285, 1.285):
            l.bulb((x, y, 3.0), 0.09, "blue")
            l.bulb((x, y, -4.9), 0.09, "red")
    # キャブ：屋根の前縁、アンドンの枠、グリルまわり
    for x in frange(-1.1, 1.1, 0.2):
        l.bulb((x, 3.1, 4.88), 0.1, "amber")
        l.bulb((x, 3.78, 5.02), 0.08, "amber")
        l.bulb((x, 0.94, 5.24), 0.09, "amber")
    for x in frange(-0.9, 0.9, 0.3):
        l.bulb((x, 2.0, 5.07), 0.07, "blue")
    for y in frange(1.2, 2.9, 0.34):
        l.bulb((-1.235, y, 4.95), 0.08, "amber")
        l.bulb((1.235, y, 4.95), 0.08, "amber")
    # 後ろ：上下の列
    for x in frange(-1.1, 1.1, 0.2):
        l.bulb((x, 3.6, -5.06), 0.1, "red")
        l.bulb((x, 1.28, -5.06), 0.1, "red")
    # 屋根のロケットランプ
    for x in (-0.7, 0.0, 0.7):
        l.lathe("z", (x, 3.86, 4.7), [(-0.2, 0.0), (-0.2, 0.02), (-0.12, 0.05), (0.0, 0.07), (0.16, 0.075), (0.18, 0.08), (0.18, 0.0)],
                ["chrome"] * 6, 20)
        l.lathe("z", (x, 3.86, 4.88), [(0.0, 0.07), (0.04, 0.068), (0.08, 0.05), (0.1, 0.0)], ["red"] * 3, 20)
        l.box((x, 3.79, 4.7), (0.04, 0.06, 0.2), "chrome")
    # 車体下のネオン
    l.both((1.16, 1.0, -0.95), (0.04, 0.04, 7.8), "neon")
    l.box((0, 0.5, 5.2), (2.2, 0.03, 0.03), "neon")
    l.create(collection, materials, root, fix_normals=True)


def build_side(collection, materials, root):
    s = MeshBuilder("Part_Side", bevel=0.01)
    for sign in (-1, 1):
        # サイドバンパー：3段のパイプと化粧板
        s.box((sign * 1.3, 0.62, 0.6), (0.05, 0.56, 4.7), "side")
        for y in (0.42, 0.62, 0.82):
            s.cyl("z", (sign * 1.38, y, 0.6), 0.05, 4.8, "chrome", 10)
        for z in (-1.75, -0.6, 0.6, 1.8, 2.95):
            s.box((sign * 1.36, 0.62, z), (0.1, 0.62, 0.06), "chrome")
        for z in frange(-1.4, 2.6, 0.5):
            s.bulb((sign * 1.445, 0.62, z), 0.09, "amber")
        # 後輪上のフェンダー飾り
        s.box((sign * 1.33, 1.14, -3.05), (0.12, 0.06, 2.7), "chrome")
        for z in frange(-4.2, -1.9, 0.46):
            s.bulb((sign * 1.4, 1.14, z), 0.08, "red")
    s.create(collection, materials, root)


def build_wheels(collection, materials, root):
    # Unity がタイヤ表示に使う原型（右側用。左側は Unity で反転する）
    front = MeshBuilder("Proto_WheelFront")
    add_wheel(front, (0, 0, 0), 1, False)
    obj = front.create(collection, materials, root)
    obj.hide_render = True
    rear = MeshBuilder("Proto_WheelRear")
    add_wheel(rear, (0, 0, 0), 1, True)
    obj = rear.create(collection, materials, root)
    obj.hide_render = True
    # Blender での確認用
    for i, (x, z, is_rear) in enumerate(WHEELS):
        w = MeshBuilder("Wheel_%d" % i)
        cx = (REAR_WHEEL_X if is_rear else FRONT_WHEEL_X) * (1 if x > 0 else -1)
        add_wheel(w, (cx, 0.5, z), 1 if x > 0 else -1, is_rear)
        w.create(collection, materials, root)


def build_truck(collection, materials):
    root = bpy.data.objects.new("DekotoraTruck", None)
    collection.objects.link(root)
    build_body(collection, materials, root)
    # 運転席（別ファイル。make_dekotora.py と同じフォルダに置いておくこと）
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import make_cabin
    make_cabin.build_cab(collection, materials, root)
    build_aero(collection, materials, root)
    build_chrome(collection, materials, root)
    build_lights(collection, materials, root)
    build_side(collection, materials, root)
    build_wheels(collection, materials, root)
    return root


# =============================================================================
# 実行
# =============================================================================
def main():
    # 前回このスクリプトで作った物だけを消す（他のオブジェクトには触らない）
    old = bpy.data.collections.get(COLLECTION_NAME)
    if old is not None:
        for obj in list(old.objects):
            bpy.data.objects.remove(obj, do_unlink=True)
        bpy.data.collections.remove(old)

    collection = bpy.data.collections.new(COLLECTION_NAME)
    bpy.context.scene.collection.children.link(collection)

    materials = build_materials()
    root = build_truck(collection, materials)

    # このコレクションの物だけを選択して書き出す
    for obj in bpy.context.scene.objects:
        obj.select_set(False)
    for obj in collection.objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root

    bpy.ops.export_scene.fbx(
        filepath=OUTPUT,
        use_selection=True,
        object_types={"EMPTY", "MESH"},
        apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        mesh_smooth_type="OFF",
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="STRIP",
    )
    print("書き出し完了: " + OUTPUT)


if __name__ == "__main__":
    main()
