"""
『デコトラ・レジェンド』車種（荷台の長さ違い）のモデルを作る（Blender 4.2 以降 / 5.x 用）

v5（make_dekotora_v5.py）で標準の大型を組み、荷台の部分だけを前後に伸び縮みさせて、車種ごとの FBX を書き出す。
  - キャブ（z ≥ ZF）はそのまま。内装・運転席・顔の座標は標準と同じなので、Unity 側の運転席の視点などはそのまま合う
  - 後ろの車軸から後ろ（z ≤ ZR）は形を変えずに前後へずらす（タイヤ・フェンダー・泥よけ・テール・後ろ扉）
  - その間（荷台の中ほど）を伸び縮みさせる。長い部品（荷台の箱・レール・箱絵・フレーム）は伸び縮みし、
    小さい部品（電球・リブ・マーカー・金具）は形を変えずに位置だけ動かす（電球がつぶれない）
  - 床下の小物（燃料タンク・バッテリー・エアタンク）のうち前半分にあるものは動かさない（車種で重ならないように）
Unity 側の TruckTypePart（extendM）と同じ数字で、Unity の部品（マーカー・泥除け・形違いのパーツ）も合わせて動く。

使い方: blender -b -P make_dekotora_types.py -- 出力フォルダ
       （出力フォルダに DekotoraTruck_Short.fbx・DekotoraTruck_Long.fbx ができる）
"""

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy

import make_dekotora as md
import make_dekotora_v5 as v5

import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

# 伸び縮みさせる範囲（Unity の z、m）。Unity の TruckTypePart.ZFront / ZRear と同じにする
ZF = 2.95
ZR = -1.55
RIGID_MAX = 1.5      # これより短い部品は形を変えない
UNDER_FLOOR_Y = 1.05 # これより下にある小物は床下の部品とみなす

# 車種：名前（FBX のファイル名）と、標準より何 m 長いか（マイナスは短い）
TYPES = [
    ("DekotoraTruck_Short", -1.5),
    ("DekotoraTruck_Long", 1.8),
]

SKIP = ("Proto_WheelFront", "Proto_WheelRear")


def map_z(z, extend):
    """Unity の z を、車種の z に写す（Unity の TruckTypePart.MapZ と同じ式）。"""
    k = (ZF - ZR + extend) / (ZF - ZR)
    return np.where(z >= ZF, z, np.where(z <= ZR, z - extend, ZF + (z - ZF) * k))


def morph_object(obj, extend):
    me = obj.data
    n = len(me.vertices)
    if n == 0:
        return
    co = np.empty(n * 3)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    uz = -co[:, 1]          # Blender の -Y が Unity の +Z
    uy = co[:, 2]

    # つながっている頂点のまとまり（部品）を求める
    ne = len(me.edges)
    ed = np.empty(ne * 2, dtype=np.int64)
    me.edges.foreach_get("vertices", ed)
    ed = ed.reshape(-1, 2)
    g = coo_matrix((np.ones(ne), (ed[:, 0], ed[:, 1])), shape=(n, n))
    nc, label = connected_components(g, directed=False)

    zmin = np.full(nc, np.inf); zmax = np.full(nc, -np.inf); ymax = np.full(nc, -np.inf)
    np.minimum.at(zmin, label, uz)
    np.maximum.at(zmax, label, uz)
    np.maximum.at(ymax, label, uy)
    center = (zmin + zmax) * 0.5
    rigid = (zmax - zmin) < RIGID_MAX
    keep = rigid & (ymax < UNDER_FLOOR_Y) & (center > 0.0) & (center < ZF)

    shift_c = map_z(center, extend) - center           # 小さい部品は真ん中の動きだけずらす
    new_z = np.where(rigid[label], uz + shift_c[label], map_z(uz, extend))
    new_z = np.where(keep[label], uz, new_z)

    co[:, 1] = -new_z
    me.vertices.foreach_set("co", co.ravel())

    # 電飾の流れる順番（BulbData の u = 前からの距離）を、動いた分だけ直す
    if "BulbData" in me.uv_layers:
        bl = me.uv_layers["BulbData"]
        nl = len(me.loops)
        uv = np.empty(nl * 2)
        bl.data.foreach_get("uv", uv)
        uv = uv.reshape(-1, 2)
        lv = np.empty(nl, dtype=np.int64)
        me.loops.foreach_get("vertex_index", lv)
        bulb = uv[:, 1] >= 0.0
        uv[bulb, 0] += (uz - new_z)[lv[bulb]]
        bl.data.foreach_set("uv", uv.ravel())
    me.update()


def export(collection, root, path):
    for obj in bpy.context.scene.objects:
        obj.select_set(False)
    for obj in collection.objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"EMPTY", "MESH"}, apply_scale_options="FBX_SCALE_UNITS",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="OFF",
                             use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
    print("書き出し完了: " + path)


if __name__ == "__main__":
    out_dir = os.path.dirname(md.OUTPUT)
    if "--" in sys.argv:
        args = sys.argv[sys.argv.index("--") + 1:]
        if args:
            out_dir = os.path.abspath(args[0])
    os.makedirs(out_dir, exist_ok=True)
    for name, extend in TYPES:
        # 車種ごとに組み直す（伸び縮みは元の形から）
        # 前の車種の物・材質を全部消す（名前に .001 が付かないように）
        bpy.ops.wm.read_factory_settings(use_empty=True)
        collection, root = v5.main()
        for obj in collection.objects:
            if obj.type == "MESH" and obj.name not in SKIP:
                morph_object(obj, extend)
        export(collection, root, os.path.join(out_dir, name + ".fbx"))
