using System;
using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 新しくモデリングした建物の型（家・店・マンション・事務所）。Tools/town/bld.py が Resources/Towns/bldkit.bytes に書き出す。
    /// 高速の沿道・夜街道・練習コースの建物は、敷地の大きさと高さに近い型を選び、少しだけ伸び縮みさせて置く。
    /// 本物の地図の下道（RealTown）は、同じ部品で敷地の形どおりに作ったものがデータに入っている。
    /// </summary>
    public static class BuildingKit
    {
        class Item { public float w, d, h, top; public Mesh mesh; public Material[] mats; }

        static List<Item> items;

        static void Load()
        {
            if (items != null && (items.Count == 0 || items[0].mesh != null)) return;
            items = new List<Item>();
            TextAsset ta = Resources.Load<TextAsset>("Towns/bldkit");
            if (ta == null) { Debug.LogWarning("[BuildingKit] Resources/Towns/bldkit.bytes がありません。前の建物で組みます。"); return; }
            byte[] b = ta.bytes;
            int o = 4, nm = BitConverter.ToInt32(b, o), n = BitConverter.ToInt32(b, o + 4);
            o += 8;
            string[] names = new string[nm];
            for (int i = 0; i < nm; i++) { int len = b[o++]; names[i] = System.Text.Encoding.ASCII.GetString(b, o, len); o += len; }
            for (int k = 0; k < n; k++)
            {
                Item it = new Item { w = F(b, o), d = F(b, o + 4), h = F(b, o + 8), top = F(b, o + 12) };
                int subs = BitConverter.ToInt32(b, o + 16);
                o += 20;
                List<Vector3> v = new List<Vector3>();
                List<Vector2> uv = new List<Vector2>();
                List<int[]> tris = new List<int[]>();
                it.mats = new Material[subs];
                for (int s = 0; s < subs; s++)
                {
                    it.mats[s] = RealTown.Mat(names[BitConverter.ToInt32(b, o)]);
                    int nv = BitConverter.ToInt32(b, o + 4), ni = BitConverter.ToInt32(b, o + 8), at = v.Count;
                    o += 12;
                    for (int i = 0; i < nv; i++, o += 12) v.Add(new Vector3(F(b, o), F(b, o + 4), F(b, o + 8)));
                    for (int i = 0; i < nv; i++, o += 8) uv.Add(new Vector2(F(b, o), F(b, o + 4)));
                    int[] t = new int[ni];
                    Buffer.BlockCopy(b, o, t, 0, ni * 4);
                    o += ni * 4;
                    for (int i = 0; i < ni; i++) t[i] += at;
                    tris.Add(t);
                }
                Mesh m = new Mesh { name = "BuildingKit" + k, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.SetVertices(v);
                m.SetUVs(0, uv);
                m.subMeshCount = subs;
                for (int s = 0; s < subs; s++) m.SetTriangles(tris[s], s);
                m.RecalculateNormals();
                m.RecalculateTangents();
                m.RecalculateBounds();
                m.UploadMeshData(true);
                it.mesh = m;
                items.Add(it);
            }
        }

        static float F(byte[] b, int o) { return BitConverter.ToSingle(b, o); }

        /// <summary>parent の原点に、w（x 向き）×d（z 向き）×h（高さ）の敷地に合う建物を置く。正面は roadSide の側（+x か −x）。屋上の高さを返す（型が無ければ 0）。</summary>
        public static float Place(Transform parent, Vector3 seedPos, float w, float d, float h, int roadSide)
        {
            Load();
            if (items.Count == 0) return 0f;
            // 大きさの近い順に 3 つまで選び、場所で決まる値でその中から選ぶ（同じ形が並ばないように）
            int[] best = { -1, -1, -1 };
            float[] cost = { 1e9f, 1e9f, 1e9f };
            for (int i = 0; i < items.Count; i++)
            {
                Item it = items[i];
                float c = Mathf.Abs(Mathf.Log(w / it.w)) + Mathf.Abs(Mathf.Log(d / it.d)) + 1.6f * Mathf.Abs(Mathf.Log(h / it.h));
                for (int k = 0; k < 3; k++)
                {
                    if (c >= cost[k]) continue;
                    for (int j = 2; j > k; j--) { cost[j] = cost[j - 1]; best[j] = best[j - 1]; }
                    cost[k] = c; best[k] = i;
                    break;
                }
            }
            int n = 1;
            while (n < 3 && best[n] >= 0 && cost[n] < cost[0] + 0.28f) n++;
            int pick = best[(Mathf.Abs(Mathf.RoundToInt(seedPos.x * 7.3f) + Mathf.RoundToInt(seedPos.z * 3.7f))) % n];
            Item b = items[pick];
            Vector3 sc = new Vector3(Mathf.Clamp(w / b.w, 0.7f, 1.35f), Mathf.Clamp(h / b.h, 0.82f, 1.5f), Mathf.Clamp(d / b.d, 0.7f, 1.35f));
            GameObject go = new GameObject("Kit");
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(0f, roadSide >= 0 ? 0f : 180f, 0f);
            go.transform.localScale = sc;
            go.AddComponent<MeshFilter>().sharedMesh = b.mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = b.mats;
            return b.h * sc.y + 0.95f;
        }
    }
}
