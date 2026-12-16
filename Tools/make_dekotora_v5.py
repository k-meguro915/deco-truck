"""
『デコトラ・レジェンド』デコトラ生成スクリプト v5（Blender 4.2 以降 / 5.x 用）

v4（make_dekotora_v4.py）をもとに、企画資料（11・12・19 枚目：赤×メッキ×白い大波）の車に近づける。
  - 荷台の箱絵を、箱の高さいっぱい（下のメッキの腰板の上から屋根の縁の下まで）に広げる。横:縦 = 4:1
  - ウロコの腰板とマーカーの下の段を、箱絵の下の細い帯へ下げる
  - 荷台の箱の角・縁のマーカーを増やす

v3・v4 の関数の中の数字を書きかえて使う（v3・v4 のファイルはそのまま）。
使い方: blender -b -P make_dekotora_v5.py -- 出力先.fbx
"""

import inspect
import os
import sys
import textwrap

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy

import make_dekotora as md
import make_dekotora_v3 as v3
import make_dekotora_v4 as v4

# 箱絵の上下（Unity の y、m）。荷台の箱は 1.22〜3.62、長さ 7.7m なので 1.93m で 4:1
MURAL_Y0, MURAL_Y1 = 1.52, 3.45
WAIST_Y = 1.40          # 腰板（メッキ・ウロコ）の中心
WAIST_H = 0.2


def _patched(func, replacements, namespace):
    """関数の中の文字列を書きかえて、同じ名前空間で作り直す。書きかえ先が見つからなければ止める。"""
    src = textwrap.dedent(inspect.getsource(func))
    for a, b in replacements:
        if src.count(a) != 1:
            raise RuntimeError("v5: 書きかえ先が見つからない: " + a)
        src = src.replace(a, b)
    ns = dict(namespace)
    exec(compile(src, "<v5:" + func.__name__ + ">", "exec"), ns)
    return ns[func.__name__]


# ---- 電飾（v3）：箱絵の大きさ、マーカーの位置 ----
_lights_v3 = _patched(v3.build_lights, [
    ("    # 荷台の箱絵\n    y0, y1 = 1.97, 3.5\n",
     "    # 荷台の箱絵（v5：箱の高さいっぱい）\n    y0, y1 = %r, %r\n" % (MURAL_Y0, MURAL_Y1)),
    ("            l.bulb((x, 1.9, z), 0.1, \"amber\")",
     "            l.bulb((x, %r, z), 0.085, \"amber\")\n            l.bulb((x, 3.47, z + 0.15), 0.06, \"red\")" % (WAIST_Y,)),
    ("    for y in frange(2.05, 3.45, 0.28):",
     "    for y in frange(%r, 3.4, 0.2):" % (MURAL_Y0 + 0.05,)),
], vars(v3))
v4._build_lights_v3 = _lights_v3

# ---- メッキ（v4）：荷台の腰板を箱絵の下の帯へ ----
md.build_chrome = v4.build_chrome = _patched(v4.build_chrome, [
    ("        rr_box(c, (sx * 1.262, 1.62, -0.95), (0.012, 0.64, 8.12), 0.02, \"chrome\", 2, axis=\"x\")\n"
     "        uroko(c, sx, sx * 1.27, 1.32, 1.92, -5.0, 3.08, 0.12)",
     "        rr_box(c, (sx * 1.262, %r, -0.95), (0.012, %r, 8.12), 0.02, \"chrome\", 2, axis=\"x\")\n"
     "        uroko(c, sx, sx * 1.27, %r, %r, -5.0, 3.08, 0.1)" % (WAIST_Y, WAIST_H + 0.04, WAIST_Y - WAIST_H / 2, WAIST_Y + WAIST_H / 2)),
], vars(v4))

main = v4.main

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
