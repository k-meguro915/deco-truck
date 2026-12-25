using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 街のビルを1棟ずつ組み立てる。1棟を1つのメッシュ（マテリアル4種）にまとめて描画を軽くしている。
    ///   0: 外壁（窓）  1: 縁・パラペット（コンクリート）  2: 1階の店舗  3: 屋上設備
    /// 低層には店舗、段々に細くなる高層部、屋上の手すり・貯水槽・室外機・アンテナ、
    /// 道路側には袖看板（ネオン）や屋上広告を付ける。
    /// </summary>
    public static class BuildingGen
    {
        const float FloorH = 3.2f;        // 1フロアの高さ（窓1つ分の実寸）
        const float CellsPerTile = 8f;    // 外壁テクスチャ1枚に並ぶ窓の数
        const float PodiumH = 4.6f;       // 1階（店舗）の高さ
        const float ShopBay = 6f;         // 店舗テクスチャの1区画の幅

        public class Palette
        {
            public Material[] facades;
            public Material trim;
            public Material shop;
            public Material roofGear;
            public Material beacon;
            public Material signBack;
            public Material[] neon;
            public Material[] ads;
        }

        public static Palette MakePalette()
        {
            Palette p = new Palette();
            List<Material> facades = new List<Material>();
            for (int i = 0; i < 8; i++) facades.Add(FacadeKit.Make(i % 4, 200 + i));
            // 実在高速で使っている実写系ファサードも混ぜ、窓の繰り返し感を減らす
            Material acg;
            if ((acg = FacadeKit.MakeAcg("f021", 23, 24, 0.0212f)) != null) facades.Add(acg);
            if ((acg = FacadeKit.MakeAcg("office_g", 6, 6, 0.0136f)) != null) facades.Add(acg);
            if ((acg = FacadeKit.MakeAcg("f023", 8, 8, 0.0574f)) != null) facades.Add(acg);
            if ((acg = FacadeKit.MakeAcg("tile_w", 6, 6, 0.1648f)) != null) facades.Add(acg);
            // 棟ごとの色味の差（発光マップはそのまま）
            Color[] tints =
            {
                Color.white, new Color(1f, 0.94f, 0.86f), new Color(0.88f, 0.93f, 1f), new Color(0.92f, 0.9f, 0.84f),
                new Color(0.96f, 0.88f, 0.82f), new Color(0.86f, 0.9f, 0.88f), Color.white, new Color(0.9f, 0.92f, 0.98f),
                new Color(1f, 0.96f, 0.9f), new Color(0.9f, 0.94f, 1f), new Color(0.94f, 0.9f, 0.86f), new Color(0.88f, 0.88f, 0.84f),
            };
            for (int i = 0; i < facades.Count; i++)
            {
                Color tint = tints[i % tints.Length];
                facades[i].color = tint;
                if (facades[i].HasProperty("_BaseColor")) facades[i].SetColor("_BaseColor", tint);
            }
            p.facades = facades.ToArray();
            p.trim = Prim.MatTex(MeshGen.ConcreteTexture(31, new Color(0.26f, 0.26f, 0.28f)), Color.white, 0f, 0f, 0.2f);
            Texture2D shopEmission;
            Texture2D shopTex = MeshGen.ShopTexture(77, out shopEmission);
            p.shop = Prim.MatTex(shopTex, Color.white, 1.6f, 0f, 0.5f, shopEmission);
            p.roofGear = Prim.Mat(new Color(0.42f, 0.43f, 0.45f), 0f, 0.4f, 0.4f);
            p.beacon = Prim.Mat(new Color(1f, 0.1f, 0.05f), 6f);
            p.signBack = Prim.Mat(new Color(0.08f, 0.08f, 0.09f), 0f, 0.3f, 0.4f);

            List<Material> neon = new List<Material>();
            for (int i = 0; i < 10; i++)
            {
                Texture2D t = Resources.Load<Texture2D>("City/neon_" + i);
                if (t != null) neon.Add(Prim.MatTex(t, Color.white, 2.4f, 0f, 0.3f));
            }
            p.neon = neon.ToArray();
            List<Material> ads = new List<Material>();
            for (int i = 0; i < 6; i++)
            {
                Texture2D t = Resources.Load<Texture2D>("City/ad_" + i);
                if (t != null) ads.Add(Prim.MatTex(t, Color.white, 1.3f, 0f, 0.3f));
            }
            p.ads = ads.ToArray();
            return p;
        }

        // =====================================================================
        // メッシュの組み立て
        // =====================================================================
        class Builder
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int>[] tris = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, int sub)
            {
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
                tris[sub].Add(i); tris[sub].Add(i + 2); tris[sub].Add(i + 1);
                tris[sub].Add(i); tris[sub].Add(i + 3); tris[sub].Add(i + 2);
            }

            /// <summary>壁4面。uvMode 0 = 外壁（窓の実寸）、1 = 店舗、2 = 単純（メートル単位）。</summary>
            public void Walls(Vector3 center, float w, float d, float y0, float y1, int sub, int uvMode, float uOff, float vOff)
            {
                float hx = w * 0.5f, hz = d * 0.5f;
                Vector3[] c =
                {
                    center + new Vector3(-hx, 0f, -hz), center + new Vector3(hx, 0f, -hz),
                    center + new Vector3(hx, 0f, hz), center + new Vector3(-hx, 0f, hz)
                };
                for (int f = 0; f < 4; f++)
                {
                    Vector3 a = c[f], b = c[(f + 1) % 4];
                    float width = Vector3.Distance(a, b);
                    float u0, u1, v0, v1;
                    if (uvMode == 0)
                    {
                        u0 = uOff + f * 0.375f;
                        u1 = u0 + Mathf.Max(1f, Mathf.Round(width / FloorH)) / CellsPerTile;
                        // 窓の段は壁の上端にそろえる（上が窓の途中で切れて見えないよう、上端は腰壁）
                        v1 = 1f + 16f / 512f;
                        v0 = v1 - (y1 - y0) / FloorH / CellsPerTile;
                    }
                    else if (uvMode == 1)
                    {
                        u0 = uOff + f * 0.25f;
                        u1 = u0 + Mathf.Max(1f, Mathf.Round(width / ShopBay)) / 4f;
                        v0 = 0f; v1 = 1f;
                    }
                    else
                    {
                        u0 = 0f; u1 = width * 0.25f; v0 = y0 * 0.25f; v1 = y1 * 0.25f;
                    }
                    Quad(new Vector3(a.x, y0, a.z), new Vector3(b.x, y0, b.z), new Vector3(b.x, y1, b.z), new Vector3(a.x, y1, a.z),
                        new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1), sub);
                }
            }

            public void Top(Vector3 center, float w, float d, float y, int sub)
            {
                float hx = w * 0.5f, hz = d * 0.5f;
                Quad(center + new Vector3(-hx, y, -hz), center + new Vector3(hx, y, -hz), center + new Vector3(hx, y, hz), center + new Vector3(-hx, y, hz),
                    new Vector2(0f, 0f), new Vector2(w * 0.25f, 0f), new Vector2(w * 0.25f, d * 0.25f), new Vector2(0f, d * 0.25f), sub);
            }

            public void Box(Vector3 center, float w, float d, float y0, float y1, int sub)
            {
                Walls(center, w, d, y0, y1, sub, 2, 0f, 0f);
                Top(center, w, d, y1, sub);
            }

            /// <summary>八角柱（貯水槽など）。</summary>
            public void Tank(Vector3 center, float radius, float y0, float y1, int sub)
            {
                const int n = 8;
                for (int i = 0; i < n; i++)
                {
                    float a0 = Mathf.PI * 2f * i / n, a1 = Mathf.PI * 2f * (i + 1) / n;
                    Vector3 p0 = center + new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                    Vector3 p1 = center + new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                    Quad(new Vector3(p0.x, y0, p0.z), new Vector3(p1.x, y0, p1.z), new Vector3(p1.x, y1, p1.z), new Vector3(p0.x, y1, p0.z),
                        Vector2.zero, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 1f), sub);
                    Vector3 top = new Vector3(center.x, y1 + radius * 0.3f, center.z);
                    int k = v.Count;
                    v.Add(new Vector3(p0.x, y1, p0.z)); v.Add(new Vector3(p1.x, y1, p1.z)); v.Add(top);
                    uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.up);
                    tris[sub].Add(k); tris[sub].Add(k + 2); tris[sub].Add(k + 1);
                }
            }

            public Mesh ToMesh(string name)
            {
                Mesh m = new Mesh();
                m.name = name;
                if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(v);
                m.SetUVs(0, uv);
                m.subMeshCount = 4;
                for (int i = 0; i < 4; i++) m.SetTriangles(tris[i], i);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        /// <summary>
        /// 1棟を建てる。basePos は地面の中心、yaw は向き、roadSide は道路がある側（建物から見て +1 = +X、-1 = -X）。
        /// signs = true なら道路側に袖看板や屋上広告を付けることがある。
        /// </summary>
        public static GameObject Build(Transform parent, Vector3 basePos, float yaw, float w, float d, float h, int roadSide, bool signs, System.Random rng, Palette pal)
        {
            Builder b = new Builder();
            float uOff = rng.Next(8) / CellsPerTile;
            float vOff = rng.Next(8) / CellsPerTile;

            // ---- 1階の店舗（低めのビルだけ。高層は1階もオフィス）----
            bool shops = h < 60f || rng.NextDouble() < 0.4;
            float y = 0f;
            if (shops)
            {
                b.Walls(Vector3.zero, w, d, 0f, PodiumH, 2, 1, rng.Next(4) * 0.25f, 0f);
                // 1階の上のひさし
                b.Box(Vector3.zero, w + 0.8f, d + 0.8f, PodiumH, PodiumH + 0.35f, 1);
                y = PodiumH + 0.35f;
            }

            // ---- 段々の高層部 ----
            int tiers = h > 70f ? 3 : h > 35f ? 2 : 1;
            float cw = w, cd = d;
            float remaining = h - y;
            for (int t = 0; t < tiers; t++)
            {
                float tierH = (t == tiers - 1) ? remaining : remaining * (0.55f + (float)rng.NextDouble() * 0.15f);
                tierH = Mathf.Max(FloorH, Mathf.Round(tierH / FloorH) * FloorH);
                float y1 = y + tierH;
                b.Walls(Vector3.zero, cw, cd, y, y1, 0, 0, uOff, vOff);
                // 段の上の縁
                b.Box(Vector3.zero, cw + 0.5f, cd + 0.5f, y1, y1 + 0.45f, 1);
                remaining -= tierH;
                y = y1 + 0.45f;
                if (t < tiers - 1)
                {
                    cw *= 0.62f + (float)rng.NextDouble() * 0.15f;
                    cd *= 0.62f + (float)rng.NextDouble() * 0.15f;
                }
            }
            float roofY = y;

            // ---- 屋上 ----
            float px = cw * 0.5f, pz = cd * 0.5f;
            const float parapetT = 0.3f, parapetH = 1.1f;
            b.Box(new Vector3(0f, 0f, -pz + parapetT * 0.5f), cw, parapetT, roofY, roofY + parapetH, 1);
            b.Box(new Vector3(0f, 0f, pz - parapetT * 0.5f), cw, parapetT, roofY, roofY + parapetH, 1);
            b.Box(new Vector3(-px + parapetT * 0.5f, 0f, 0f), parapetT, cd, roofY, roofY + parapetH, 1);
            b.Box(new Vector3(px - parapetT * 0.5f, 0f, 0f), parapetT, cd, roofY, roofY + parapetH, 1);
            // 階段室
            Vector3 stair = new Vector3((float)(rng.NextDouble() - 0.5) * cw * 0.4f, 0f, (float)(rng.NextDouble() - 0.5) * cd * 0.4f);
            b.Box(stair, 3.2f, 4f, roofY, roofY + 3f, 1);
            // 貯水槽
            if (rng.NextDouble() < 0.7)
            {
                Vector3 tank = new Vector3(-stair.x * 0.8f, 0f, -stair.z * 0.8f + 1f);
                b.Box(tank, 2.6f, 2.6f, roofY, roofY + 1.2f, 3);
                b.Tank(tank, 1.2f, roofY + 1.2f, roofY + 3.4f, 3);
            }
            // 室外機
            int units = 2 + rng.Next(4);
            for (int i = 0; i < units; i++)
            {
                Vector3 u = new Vector3((float)(rng.NextDouble() - 0.5) * (cw - 3f), 0f, (float)(rng.NextDouble() - 0.5) * (cd - 3f));
                b.Box(u, 1.6f, 1.0f, roofY, roofY + 1.2f, 3);
            }

            GameObject go = new GameObject("Building");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = basePos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Material facade = pal.facades[rng.Next(pal.facades.Length)];
            // 新しくモデリングした建物（窓・ベランダ・店先・瓦屋根つき）。乱数の並びは変えない（ほかの物の置き場所が動かないように）
            float kitTop = BuildingKit.Place(go.transform, basePos, w, d, h, roadSide);
            if (kitTop > 0f)
            {
                roofY = kitTop - parapetH;
                stair = Vector3.zero;
                px = w * 0.5f;
                pz = d * 0.5f;
                cd = d;
            }
            else
            {
                go.AddComponent<MeshFilter>().sharedMesh = b.ToMesh("Building");
                go.AddComponent<MeshRenderer>().sharedMaterials = new[] { facade, pal.trim, pal.shop, pal.roofGear };
            }

            // ---- アンテナと航空障害灯 ----
            if (roofY > 45f)
            {
                float mastH = 6f + (float)rng.NextDouble() * 8f;
                Prim.Box("Mast", go.transform, new Vector3(stair.x, roofY + 3f + mastH * 0.5f, stair.z), new Vector3(0.25f, mastH, 0.25f), pal.roofGear);
                Prim.Sphere("Beacon", go.transform, new Vector3(stair.x, roofY + 3f + mastH + 0.4f, stair.z), 0.9f, pal.beacon);
                Prim.Sphere("Beacon", go.transform, new Vector3(px - 0.4f, roofY + parapetH + 0.4f, pz - 0.4f), 0.6f, pal.beacon);
            }

            // ---- 道路側の看板 ----
            if (signs)
            {
                float faceX = roadSide * (w * 0.5f);
                // 袖看板：外壁から道路側へ突き出し、走ってくる車の方を向く
                if (pal.neon.Length > 0 && shops && rng.NextDouble() < 0.55)
                {
                    int count = 1 + (rng.NextDouble() < 0.4 ? 1 : 0);
                    for (int i = 0; i < count; i++)
                    {
                        float z = -d * 0.5f + 2f + (float)rng.NextDouble() * (d - 4f);
                        float sh = 6f + (float)rng.NextDouble() * 3f;
                        float y0 = PodiumH + 1f + (float)rng.NextDouble() * 4f;
                        Vector3 c = new Vector3(faceX + roadSide * 1.0f, y0 + sh * 0.5f, z);
                        Prim.Box("NeonBack", go.transform, c + new Vector3(0f, 0f, 0.12f), new Vector3(1.7f, sh + 0.2f, 0.22f), pal.signBack);
                        Prim.Quad("Neon", go.transform, c, Quaternion.identity, 1.6f, sh, pal.neon[rng.Next(pal.neon.Length)]);
                    }
                }
                // 屋上広告：中低層の屋上に、道路と走ってくる車の両方へ向けて立てる
                if (pal.ads.Length > 0 && roofY < 45f && rng.NextDouble() < 0.3)
                {
                    float bw = Mathf.Min(16f, cd * 0.9f), bh = bw / 3f;
                    Quaternion rot = Quaternion.Euler(0f, -roadSide * 50f, 0f);
                    Vector3 c = new Vector3(roadSide * px * 0.4f, roofY + 2.2f + bh * 0.5f, 0f);
                    Prim.Box("AdFrame", go.transform, c + rot * new Vector3(0f, 0f, 0.25f), rot, new Vector3(bw + 0.4f, bh + 0.4f, 0.3f), pal.signBack);
                    Prim.Box("AdLeg", go.transform, c + new Vector3(0f, -bh * 0.5f - 1.1f, 0f), new Vector3(0.3f, 2.2f, 0.3f), pal.roofGear);
                    Prim.Quad("Ad", go.transform, c, rot, bw, bh, pal.ads[rng.Next(pal.ads.Length)]);
                    // 看板を照らす灯り（見た目だけ）
                    Prim.Box("AdLamp", go.transform, c + rot * new Vector3(0f, -bh * 0.5f - 0.1f, -0.5f), rot, new Vector3(bw * 0.8f, 0.12f, 0.12f), Prim.Mat(new Color(1f, 0.95f, 0.85f), 4f));
                }
            }
            return go;
        }
    }
}
