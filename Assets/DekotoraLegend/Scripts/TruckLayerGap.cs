using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// トラックのモデルで、ほとんど同じ位置に重なっている面（メッキと下地・ネオンと台・後ろの絵と荷台など）の間を少し空ける。
    /// すき間が 1mm ほどしか無いと、離れて見たときや走っているときに、どちらが手前か決まらず、ちらつく（Z ファイティング）。
    /// モデルのファイルはそのままで、読み込んだ形を1回だけ作り直して使い回す。
    /// </summary>
    public static class TruckLayerGap
    {
        struct Rule
        {
            public string part, slot;
            public float mm;   // プラスで外へ、マイナスで内へ
            public Rule(string part, string slot, float mm) { this.part = part; this.slot = slot; this.mm = mm; }
        }

        static readonly Rule[] Rules =
        {
            new Rule("CabShell", "DT_CabPaint", -1.5f),      // キャブの塗装（下地）
            new Rule("Part_Chrome", "DT_Chrome", 3f),        // メッキ（荷台の屋根・グリル・側面）
            new Rule("Body", "DT_Aluminum", 2.5f),           // メッキの上に載るアルミの縁
            new Rule("Part_Lights", "DT_Neon", 6f),          // 側面のネオン（メッキの上）
            new Rule("Part_Lights", "DT_Andon", 4f),         // 行灯の絵
            new Rule("Part_Lights", "DT_MuralRear", 3f),     // 後ろの扉の絵
            new Rule("Part_Aero", "DT_CabPaint", 2f),        // エアロの塗装とメッキの縁
            new Rule("BodyFace", "DT_Aluminum", 5.5f),
            new Rule("BodyFace", "DT_BulbAmber", 2f),
            new Rule("CabDetails", "DT_Mirror", 2f),         // 車内のミラー
            new Rule("InteriorProps", "DT_Display", 2f),
            new Rule("InteriorProps", "DT_White", 3f),
            new Rule("InteriorProps", "DT_Andon", 1.5f),
            new Rule("DashBody", "DT_Leopard", 2f),
        };

        static readonly Dictionary<Mesh, Mesh> done = new Dictionary<Mesh, Mesh>();

        /// <summary>材質を付け替える前（材質の名前が DT_… のとき）に呼ぶ。</summary>
        public static void Apply(GameObject model)
        {
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh src = mf.sharedMesh;
                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (src == null || mr == null) continue;
                Mesh made;
                if (done.TryGetValue(src, out made) && made != null) { mf.sharedMesh = made; continue; }
                Material[] mats = mr.sharedMaterials;
                Vector3[] v = null, n = null;
                // 形の中の長さの単位は車種で違う（cm のものは、倍率 100 がモデルの根元に付いている）。根元の倍率も含めて測る
                float outer = model.transform.parent != null ? model.transform.parent.lossyScale.x : 1f;
                float scale = Mathf.Max(1e-4f, mf.transform.lossyScale.x / Mathf.Max(1e-4f, outer));
                foreach (Rule r in Rules)
                {
                    if (mf.name != r.part) continue;
                    for (int i = 0; i < mats.Length && i < src.subMeshCount; i++)
                    {
                        if (mats[i] == null || !SlotIs(mats[i].name, r.slot) || !src.isReadable) continue;
                        if (v == null) { v = src.vertices; n = src.normals; }
                        if (n.Length == v.Length) Push(v, n, src.GetTriangles(i), r.mm * 0.001f / scale);
                    }
                }
                if (v == null) continue;
                made = Object.Instantiate(src);
                made.name = src.name;
                made.vertices = v;
                made.RecalculateBounds();
                done[src] = made;
                mf.sharedMesh = made;
            }
        }

        /// <summary>DT_Mural と DT_MuralRear のように、頭が同じ別の材質を取り違えない。</summary>
        static bool SlotIs(string name, string slot)
        {
            return name.StartsWith(slot) && (name.Length == slot.Length || !char.IsLetterOrDigit(name[slot.Length]));
        }

        /// <summary>
        /// 面を法線の向きへ動かす。同じ位置にある点は、向きの平均で一緒に動かす（箱の角が割れないように）。
        /// </summary>
        static void Push(Vector3[] v, Vector3[] n, int[] tri, float d)
        {
            HashSet<int> used = new HashSet<int>(tri);
            Dictionary<Vector3, Vector4> sum = new Dictionary<Vector3, Vector4>();
            foreach (int i in used)
            {
                Vector4 s;
                sum.TryGetValue(v[i], out s);
                sum[v[i]] = s + new Vector4(n[i].x, n[i].y, n[i].z, 1f);
            }
            foreach (int i in used)
            {
                Vector4 s = sum[v[i]];
                Vector3 a = new Vector3(s.x, s.y, s.z) / s.w;
                float q = a.sqrMagnitude;
                v[i] += q < 0.05f ? n[i] * d : a / Mathf.Max(0.25f, q) * d;
            }
        }
    }
}
