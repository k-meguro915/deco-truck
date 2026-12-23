using System;
using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 昭和の路面商店街（屋根なし）。道の両側に 2〜3 階建ての店を並べ、軒先テント・帯看板・袖看板・のぼり旗、
    /// 電柱と電線、すずらん灯、通りに渡した売り出しの三角旗、入口のアーチを置く。
    /// 町のコース（TownBuilder の夜街道商店街）と、高速の依頼の出発地・到着地の一般道（RealHighway）で使う。
    ///
    /// 道は「距離 s → 道の中心（路面の高さ）」と「距離 s → 進む向き（水平）」で渡す（曲がった道でもよい）。
    /// 店の正面は 歩道の外側（roadHalf + walk）。canPlace で、交差点・ほかの建物・高速にかかる所を外す。
    /// </summary>
    public static class ShotengaiKit
    {
        public class Options
        {
            public string name = "銀座商店街";   // 入口のアーチとすずらん灯の旗の名前
            public float roadHalf = 5f;           // 車道の半幅
            public float walk = 3f;               // 歩道の幅
            public int seed = 1;
            public bool gateStart = true, gateEnd = false;   // 入口のアーチ（始まり・終わり）
            public bool pennants = true;          // 通りに渡す売り出しの三角旗
            public bool poles = true;             // 電柱と電線
            public int lightEvery = 3;            // すずらん灯の何本に 1 本、本物の灯りを入れるか（0 なら入れない）
            /// <summary>(s, side) で、その所に置ける店の奥行きの上限（m）。side は -1 = 左、1 = 右。null なら 10m。</summary>
            public Func<float, int, float> room;
            /// <summary>(店の正面の中央, 道の向き, side, 間口, 奥行き) で、置いてよいか。null ならどこでも。</summary>
            public Func<Vector3, Vector3, int, float, float, bool> canPlace;
            /// <summary>建てた店の敷地（正面の中央, 道の向き, side, 間口, 奥行き）を知らせる（地図・重なりの記録用）。</summary>
            public Action<Vector3, Vector3, int, float, float> placed;
        }

        // 店の名前（作りもの）。帯看板と袖看板・のれんに使う
        static readonly string[] ShopNames =
        {
            "八百正", "魚辰", "肉のまるや", "喫茶ポエム", "理容ヨシダ", "金物山田", "おもちゃのたのしや", "パンの小麦堂",
            "呉服さかえ", "酒のかね吉", "ヤマモト薬局", "米穀中村", "ひかり電器", "たばこ", "花のはなや", "時計めがね光堂",
            "中華来々", "そば長寿庵", "文林堂書店", "はきもの松屋", "布団の丸十", "茶舗一休", "お菓子のみよし", "スナック港",
            "写真のフジモト", "洋品ローズ", "豆腐の大豆屋", "クリーニング白鳩", "コロッケの肉福", "鮮魚かもめ",
        };
        static readonly string[] Banners = { "大売出し", "本日特売", "うまいよ", "歳末謝恩", "毎度おおきに", "商店街祭り", "新鮮野菜", "コロッケ" };

        static Font font;
        static Material textMat;

        /// <summary>道に沿って商店街を建てる。parent の下に「Shotengai」をまとめて作る。</summary>
        public static Transform Build(Transform parent, Func<float, Vector3> center, Func<float, Vector3> tangent, float s0, float s1, Options o)
        {
            Transform root = new GameObject("Shotengai_" + o.name).transform;
            root.SetParent(parent, false);
            if (s1 - s0 < 20f) return root;
            System.Random rng = new System.Random(o.seed);
            float front = o.roadHalf + o.walk;

            // ---- 店（両側）----
            for (int side = -1; side <= 1; side += 2)
            {
                float s = s0 + 3f + (float)rng.NextDouble() * 2f;
                while (s < s1 - 4f)
                {
                    float w = 5.2f + (float)rng.NextDouble() * 3.4f;
                    if (s + w > s1 - 2f) break;
                    float mid = s + w * 0.5f;
                    float d = 7.5f + (float)rng.NextDouble() * 3f;
                    if (o.room != null) d = Mathf.Min(d, o.room(mid, side));
                    Vector3 dir = Flat(tangent(mid)), right = Vector3.Cross(Vector3.up, dir).normalized;
                    Vector3 face = center(mid) + right * side * front;
                    bool ok = d >= 4.5f && (o.canPlace == null || o.canPlace(face, dir, side, w, d));
                    if (ok)
                    {
                        Shop(root, face, Quaternion.LookRotation(-right * side, Vector3.up), w, d, rng);
                        if (o.placed != null) o.placed(face, dir, side, w, d);
                    }
                    s += w + ((float)rng.NextDouble() < 0.15f ? 1.5f + (float)rng.NextDouble() * 2.5f : 0.15f);   // ときどき路地
                }
            }

            // ---- 歩道の物：すずらん灯（両側、互い違い）・のぼり旗 ----
            Material steelGreen = Prim.Mat(new Color(0.18f, 0.32f, 0.26f), 0f, 0.5f, 0.45f);
            Material globe = Prim.Mat(new Color(1f, 0.93f, 0.78f), 2.2f);
            Material flagMat = Prim.Mat(new Color(0.85f, 0.12f, 0.1f), 0.25f);
            int k = 0;
            for (float s = s0 + 8f; s < s1 - 4f; s += 18f, k++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float ss = s + (side > 0 ? 9f : 0f);
                    if (ss > s1 - 4f) continue;
                    Vector3 dir = Flat(tangent(ss)), right = Vector3.Cross(Vector3.up, dir).normalized;
                    Vector3 p = center(ss) + right * side * (o.roadHalf + 0.55f) + Vector3.up * 0.15f;
                    SuzuranLamp(root, p, dir, right * side, steelGreen, globe, flagMat, o.name, o.lightEvery > 0 && k % o.lightEvery == 0);
                    // のぼり旗（店の前の歩道の外寄り）
                    if (rng.NextDouble() < 0.6)
                        Nobori(root, center(ss + 4.5f) + right * side * (front - 0.5f) + Vector3.up * 0.15f, dir, rng);
                }
            }

            // ---- 電柱と電線（片側。少し先で反対側へ渡る）----
            if (o.poles)
            {
                Material conc = Prim.Mat(new Color(0.62f, 0.61f, 0.58f), 0f, 0f, 0.25f);
                Material wire = Prim.Mat(new Color(0.06f, 0.06f, 0.06f), 0f, 0f, 0.2f);
                Vector3 prevTop = Vector3.zero;
                bool have = false;
                for (float s = s0 + 5f; s < s1; s += 30f)
                {
                    Vector3 dir = Flat(tangent(s)), right = Vector3.Cross(Vector3.up, dir).normalized;
                    Vector3 b = center(s) + right * (o.roadHalf + o.walk - 0.45f) + Vector3.up * 0.15f;
                    Vector3 top = UtilityPole(root, b, dir, right, conc, steelGreen, rng);
                    if (have) for (int wi = 0; wi < 3; wi++) Wire(root, prevTop + right * (wi * 0.5f - 0.5f), top + right * (wi * 0.5f - 0.5f), wire);
                    // 向かいの店へ引き込み線
                    Wire(root, top + Vector3.down * 0.6f, center(s + 3f) - right * (front + 0.2f) + Vector3.up * 6.2f, wire);
                    prevTop = top;
                    have = true;
                }
            }

            // ---- 通りに渡す売り出しの三角旗 ----
            if (o.pennants)
            {
                Material wire = Prim.Mat(new Color(0.1f, 0.1f, 0.1f), 0f, 0f, 0.2f);
                Color[] cols = { new Color(0.9f, 0.15f, 0.12f), new Color(1f, 0.85f, 0.15f), new Color(0.15f, 0.55f, 0.9f), new Color(0.2f, 0.75f, 0.3f), Color.white };
                for (float s = s0 + 20f; s < s1 - 10f; s += 26f)
                {
                    Vector3 dir = Flat(tangent(s)), right = Vector3.Cross(Vector3.up, dir).normalized;
                    Vector3 a = center(s) - right * (front + 0.1f) + Vector3.up * 6.0f, b = center(s) + right * (front + 0.1f) + Vector3.up * 6.0f;
                    Wire(root, a, b, wire);
                    int n = Mathf.FloorToInt(Vector3.Distance(a, b) / 0.7f);
                    for (int i = 1; i < n; i++)
                    {
                        float t = i / (float)n;
                        Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (0.55f * 4f * t * (1f - t));   // たるみ
                        Prim.Box("Pennant", root, p + Vector3.down * 0.22f, Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, 45f),
                            new Vector3(0.32f, 0.32f, 0.01f), Prim.Mat(cols[(i + Mathf.RoundToInt(s)) % cols.Length], 0.03f));
                    }
                }
            }

            // ---- 入口のアーチ ----
            if (o.gateStart) Gate(root, center(s0 + 1.5f), Flat(tangent(s0 + 1.5f)), front, o.name);
            if (o.gateEnd) Gate(root, center(s1 - 1.5f), -Flat(tangent(s1 - 1.5f)), front, o.name);
            return root;
        }

        static Color Dim(Color c, float k) { return new Color(c.r * k, c.g * k, c.b * k, 1f); }
        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 1e-6f ? Vector3.forward : v.normalized; }

        // =====================================================================
        // 店 1 軒（正面の中央・地面の高さが原点。+Z が道の方）
        // =====================================================================
        static readonly Color[] Walls =
        {
            new Color(0.62f, 0.57f, 0.47f), new Color(0.5f, 0.44f, 0.37f), new Color(0.56f, 0.56f, 0.53f), new Color(0.44f, 0.48f, 0.44f),
            new Color(0.66f, 0.62f, 0.56f), new Color(0.39f, 0.31f, 0.24f), new Color(0.53f, 0.5f, 0.55f), new Color(0.59f, 0.53f, 0.42f),
        };
        static readonly Color[] Tents =
        {
            new Color(0.62f, 0.11f, 0.09f), new Color(0.09f, 0.34f, 0.18f), new Color(0.11f, 0.23f, 0.5f), new Color(0.74f, 0.44f, 0.09f),
            new Color(0.68f, 0.6f, 0.13f), new Color(0.37f, 0.11f, 0.29f), new Color(0.17f, 0.44f, 0.48f), new Color(0.48f, 0.25f, 0.13f),
        };

        static void Shop(Transform root, Vector3 face, Quaternion rot, float w, float d, System.Random rng)
        {
            Transform g = new GameObject("Shop").transform;
            g.SetParent(root, false);
            g.SetPositionAndRotation(face, rot);
            int floors = rng.NextDouble() < 0.2 ? 3 : 2;
            float g1 = 3.4f, up = 2.8f, h = g1 + up * (floors - 1);
            Color wallC = Walls[rng.Next(Walls.Length)];
            Material wall = Prim.Mat(wallC, 0f, 0f, 0.2f);
            Color tentC = Tents[rng.Next(Tents.Length)];
            string shopName = ShopNames[rng.Next(ShopNames.Length)];
            bool closed = rng.NextDouble() < 0.15;   // シャッターが下りた店

            // 建物（後ろへ d。路面から少し沈めて、坂でも浮かない）
            // 開店中は1階正面を実際に凹ませ、店内の明かりと奥行きが見えるようにする。
            if (closed)
            {
                Prim.Box("ShopBody", g, new Vector3(0f, h * 0.5f - 0.3f, -d * 0.5f), new Vector3(w, h + 0.6f, d), wall, true);
            }
            else
            {
                float upperBottom = g1 - 0.1f;
                Prim.Box("ShopBody", g, new Vector3(0f, (upperBottom + h) * 0.5f, -d * 0.5f), new Vector3(w, h - upperBottom, d), wall, true);
                Prim.Box("ShopCeiling", g, new Vector3(0f, 3.28f, -0.8f), new Vector3(w - 0.6f, 0.08f, 1.7f), Prim.Mat(new Color(0.3f, 0.24f, 0.18f)));
                // 店内奥の壁（明るい面の後ろを塞ぎ、横から見ても箱の内側が透けない）
                Prim.Box("ShopBackWall", g, new Vector3(0f, 1.65f, -1.68f), new Vector3(w - 0.5f, 3.3f, 0.08f), wall, true);
            }
            // 正面の柱型と巾木で、平らな箱に影の線を付ける
            Material trim = Prim.Mat(Dim(wallC, 0.62f), 0f, 0f, 0.25f);
            for (int sx = -1; sx <= 1; sx += 2)
                Prim.Box("ShopPilaster", g, new Vector3(sx * (w * 0.5f - 0.12f), h * 0.5f, 0.05f), new Vector3(0.24f, h, 0.12f), trim);
            Prim.Box("ShopSkirting", g, new Vector3(0f, 0.1f, 0.04f), new Vector3(w - 0.1f, 0.2f, 0.08f), Prim.Mat(new Color(0.22f, 0.17f, 0.13f)));
            // 屋根：陸屋根の笠木か、瓦の片流れ
            if (rng.NextDouble() < 0.5)
                Prim.Box("Parapet", g, new Vector3(0f, h + 0.15f, -0.15f), new Vector3(w + 0.1f, 0.3f, 0.4f), Prim.Mat(Dim(wallC, 0.8f), 0f, 0f, 0.2f));
            else
                Prim.Box("Kawara", g, new Vector3(0f, h + 0.35f, -d * 0.5f + 0.3f), Quaternion.Euler(-14f, 0f, 0f), new Vector3(w + 0.3f, 0.2f, d + 0.8f), Prim.Mat(new Color(0.22f, 0.24f, 0.28f), 0f, 0.2f, 0.4f));

            // 1 階の店先
            if (closed)
            {
                Material sh = Prim.Mat(new Color(0.6f, 0.62f, 0.64f), 0f, 0.5f, 0.45f);
                Prim.Box("Shutter", g, new Vector3(0f, 1.45f, 0.03f), new Vector3(w - 0.6f, 2.9f, 0.06f), sh);
                for (float y = 0.35f; y < 2.9f; y += 0.45f)
                    Prim.Box("ShutterLine", g, new Vector3(0f, y, 0.07f), new Vector3(w - 0.6f, 0.02f, 0.02f), Prim.Mat(new Color(0.45f, 0.46f, 0.48f)));
            }
            else
            {
                // 奥が明るい店の中と、手前の台・品物
                Color inside = Color.Lerp(new Color(1f, 0.88f, 0.68f), tentC, 0.12f);
                Prim.Quad("ShopInside", g, new Vector3(0f, 1.6f, -1.6f), Quaternion.Euler(0f, 180f, 0f), w - 0.6f, 3.2f, Prim.Mat(inside, 1.25f));
                Prim.Box("ShopFloor", g, new Vector3(0f, 0.02f, -0.8f), new Vector3(w - 0.6f, 0.04f, 1.6f), Prim.Mat(new Color(0.26f, 0.24f, 0.21f)));
                for (int side = -1; side <= 1; side += 2)
                    Prim.Box("ShopJamb", g, new Vector3(side * (w * 0.5f - 0.15f), 1.5f, -0.8f), new Vector3(0.3f, 3f, 1.6f), wall);
                // 明るい店内に対する棚のシルエット
                Material shelf = Prim.Mat(new Color(0.15f, 0.11f, 0.08f));
                Prim.Box("ShopShelf", g, new Vector3(-w * 0.08f, 0.95f, -1.42f), new Vector3(w * 0.62f, 0.08f, 0.18f), shelf);
                Prim.Box("ShopShelf", g, new Vector3(-w * 0.08f, 1.75f, -1.42f), new Vector3(w * 0.62f, 0.08f, 0.18f), shelf);
                Prim.Box("ShopShelf", g, new Vector3(-w * 0.08f, 2.5f, -1.42f), new Vector3(w * 0.62f, 0.08f, 0.18f), shelf);
                // 入口側の暖簾（陳列台と反対側に余白を作る）
                if (rng.NextDouble() < 0.55)
                    Prim.Box("Noren", g, new Vector3(w * 0.31f, 2.28f, -0.3f), new Vector3(1.0f, 0.55f, 0.03f), Prim.Mat(Dim(tentC, 0.72f), 0.03f));
                // 店先の陳列台と品物（木箱＋落ち着いた色の商品の塊）
                Prim.Box("Stand", g, new Vector3(-w * 0.1f, 0.45f, 0.35f), new Vector3(w * 0.56f, 0.9f, 0.8f), Prim.Mat(new Color(0.36f, 0.26f, 0.17f)));
                Prim.Box("StandApron", g, new Vector3(-w * 0.1f, 0.42f, 0.76f), new Vector3(w * 0.56f, 0.72f, 0.03f), Prim.Mat(Dim(tentC, 0.55f), 0.02f));
                Color[][] palettes =
                {
                    new[] { new Color(0.2f, 0.38f, 0.16f), new Color(0.55f, 0.62f, 0.2f), new Color(0.78f, 0.42f, 0.12f) },
                    new[] { new Color(0.82f, 0.74f, 0.58f), new Color(0.45f, 0.28f, 0.16f), new Color(0.55f, 0.16f, 0.12f) },
                    new[] { new Color(0.55f, 0.65f, 0.72f), new Color(0.88f, 0.86f, 0.8f), new Color(0.82f, 0.62f, 0.58f) },
                    new[] { new Color(0.62f, 0.48f, 0.3f), new Color(0.42f, 0.46f, 0.24f), new Color(0.58f, 0.3f, 0.18f) },
                };
                Color[] palette = palettes[rng.Next(palettes.Length)];
                Material crate = Prim.Mat(new Color(0.48f, 0.36f, 0.22f));
                int gi = 0;
                for (float x = -w * 0.3f; x <= w * 0.1f; x += 0.78f, gi++)
                {
                    Quaternion gr = Quaternion.Euler(0f, (float)(rng.NextDouble() - 0.5) * 8f, 0f);
                    Prim.Box("Crate", g, new Vector3(x, 1.06f, 0.35f), gr, new Vector3(0.68f, 0.32f, 0.55f), crate);
                    Prim.Box("Goods", g, new Vector3(x, 1.29f, 0.35f), gr, new Vector3(0.54f, 0.14f + (float)rng.NextDouble() * 0.1f, 0.42f), Prim.Mat(palette[gi % palette.Length]));
                }
            }

            // 軒先テント（店先の上に、手前へ下がる。のれんのような垂れ付き）
            Material tent = Prim.Mat(tentC, 0.03f, 0f, 0.35f);
            float tw = w - 0.2f, depth = 1.5f + (float)rng.NextDouble() * 0.5f;
            Prim.Box("Tent", g, new Vector3(0f, 3.0f, depth * 0.5f), Quaternion.Euler(18f, 0f, 0f), new Vector3(tw, 0.06f, depth + 0.1f), tent);
            Prim.Box("TentValance", g, new Vector3(0f, 2.55f, depth + 0.02f), new Vector3(tw, 0.38f, 0.04f), tent);
            if (rng.NextDouble() < 0.5)   // 白い縞
                for (float x = -tw * 0.5f + 0.45f; x < tw * 0.5f; x += 1.1f)
                    Prim.Box("TentStripe", g, new Vector3(x, 3.0f, depth * 0.5f + 0.005f), Quaternion.Euler(18f, 0f, 0f), new Vector3(0.45f, 0.07f, depth + 0.11f), Prim.Mat(new Color(0.85f, 0.85f, 0.81f), 0.02f));
            Text(g, shopName, 0.26f, Color.white, new Vector3(0f, 2.55f, depth + 0.05f), Quaternion.Euler(0f, 180f, 0f), tw * 0.9f);

            // 帯看板（1 階と 2 階の間。店の名前）
            Color boardC = rng.NextDouble() < 0.5 ? new Color(0.95f, 0.93f, 0.86f) : tentC;
            Color textC = boardC.grayscale > 0.6f ? new Color(0.1f, 0.1f, 0.12f) : Color.white;
            Prim.Box("FasciaSign", g, new Vector3(0f, g1 + 0.35f, 0.12f), new Vector3(w - 0.3f, 0.75f, 0.2f), Prim.Mat(boardC, 0.28f));
            Text(g, shopName, 0.52f, textC, new Vector3(0f, g1 + 0.35f, 0.235f), Quaternion.Euler(0f, 180f, 0f), (w - 0.6f));

            // 2 階・3 階の窓（窓枠と、夜はところどころ明るい窓）
            for (int f = 1; f < floors; f++)
            {
                float y = g1 + up * (f - 1) + 1.55f;
                int nw = w > 6.5f ? 2 : 1;
                for (int i = 0; i < nw; i++)
                {
                    float x = nw == 1 ? 0f : (i == 0 ? -w * 0.22f : w * 0.22f);
                    bool lit = rng.NextDouble() < 0.45;
                    Material frame = Prim.Mat(new Color(0.16f, 0.15f, 0.14f), 0f, 0.2f, 0.4f);
                    Prim.Quad("WindowFrame", g, new Vector3(x, y, 0.008f), Quaternion.Euler(0f, 180f, 0f), 1.86f, 1.36f, frame);
                    Color litC = rng.NextDouble() < 0.25 ? new Color(0.82f, 0.92f, 0.95f) : new Color(1f, 0.84f, 0.58f);
                    Prim.Quad("Window", g, new Vector3(x, y, 0.016f), Quaternion.Euler(0f, 180f, 0f), 1.7f, 1.2f,
                        lit ? Prim.Mat(litC, 0.55f + (float)rng.NextDouble() * 0.45f) : Prim.Mat(new Color(0.07f, 0.1f, 0.14f), 0f, 0.3f, 0.9f));
                    if (lit && rng.NextDouble() < 0.4)
                        Prim.Quad("WindowCurtain", g, new Vector3(x - 0.42f, y, 0.022f), Quaternion.Euler(0f, 180f, 0f), 0.82f, 1.18f, Prim.Mat(new Color(0.78f, 0.72f, 0.62f), 0.08f));
                    Prim.Box("WindowMullionV", g, new Vector3(x, y, 0.03f), new Vector3(0.05f, 1.24f, 0.03f), frame);
                    Prim.Box("WindowMullionH", g, new Vector3(x, y, 0.03f), new Vector3(1.74f, 0.05f, 0.03f), frame);
                    Prim.Box("WindowSill", g, new Vector3(x, y - 0.66f, 0.08f), new Vector3(1.9f, 0.08f, 0.16f), Prim.Mat(Dim(wallC, 0.7f)));
                }
                // ベランダの手すり・物干し（ときどき）
                if (rng.NextDouble() < 0.3)
                {
                    Material rail = Prim.Mat(new Color(0.38f, 0.4f, 0.39f), 0f, 0.4f, 0.4f);
                    Prim.Box("BalconySlab", g, new Vector3(0f, y - 1.18f, 0.35f), new Vector3(w * 0.8f, 0.08f, 0.7f), rail);
                    Prim.Box("BalconyRail", g, new Vector3(0f, y - 0.35f, 0.68f), new Vector3(w * 0.8f, 0.06f, 0.05f), rail);
                    for (float bx = -w * 0.36f; bx <= w * 0.36f; bx += 0.45f)
                        Prim.Box("BalconyBar", g, new Vector3(bx, y - 0.76f, 0.68f), new Vector3(0.035f, 0.82f, 0.035f), rail);
                }
            }

            // 袖看板（道に突き出す縦長の看板。縦書きの名前。夜は光る）
            if (rng.NextDouble() < 0.55)
            {
                string vn = shopName.Length > 5 ? shopName.Substring(0, 5) : shopName;
                float sh = 0.55f * vn.Length + 0.5f;
                float sx = (rng.NextDouble() < 0.5 ? -1f : 1f) * (w * 0.5f - 0.35f);
                Vector3 c = new Vector3(sx, g1 + 0.9f + sh * 0.5f, 0.75f);
                Color sc = Tents[rng.Next(Tents.Length)];
                Prim.Box("SodeSign", g, c, new Vector3(0.18f, sh, 1.1f), Prim.Mat(new Color(0.94f, 0.9f, 0.82f), 0.8f));
                Prim.Box("SodeSignCap", g, c + Vector3.up * (sh * 0.5f + 0.04f), new Vector3(0.22f, 0.08f, 1.16f), Prim.Mat(sc, 0.4f));
                Prim.Box("SodeSignCap", g, c - Vector3.up * (sh * 0.5f + 0.04f), new Vector3(0.22f, 0.08f, 1.16f), Prim.Mat(sc, 0.4f));
                Prim.Box("SodeSignArm", g, c + new Vector3(0f, sh * 0.5f + 0.06f, -0.55f), new Vector3(0.06f, 0.06f, 1.3f), Prim.Mat(new Color(0.3f, 0.3f, 0.3f), 0f, 0.6f, 0.4f));
                string vt = string.Join("\n", Array.ConvertAll(vn.ToCharArray(), ch => ch.ToString()));
                Text(g, vt, 0.42f, sc, c + new Vector3(0.1f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f), 0f);
                Text(g, vt, 0.42f, sc, c - new Vector3(0.1f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), 0f);
            }

            // エアコンの室外機・植木鉢（ときどき）
            if (rng.NextDouble() < 0.35)
                Prim.Box("AcUnit", g, new Vector3(w * 0.5f - 0.6f, g1 + up * 0.5f, 0.25f), new Vector3(0.8f, 0.6f, 0.3f), Prim.Mat(new Color(0.85f, 0.85f, 0.82f)));
            if (rng.NextDouble() < 0.4)
                Prim.Box("Plant", g, new Vector3(-w * 0.5f + 0.4f, 0.35f, 0.4f), new Vector3(0.5f, 0.7f, 0.5f), Prim.Mat(new Color(0.18f, 0.42f, 0.18f)));
        }

        // =====================================================================
        // 歩道の物
        // =====================================================================
        static void SuzuranLamp(Transform root, Vector3 p, Vector3 dir, Vector3 outward, Material steel, Material globe, Material flag, string name, bool light)
        {
            Prim.Cylinder("SuzuranPole", root, p + Vector3.up * 2.4f, 0.12f, 4.8f, steel);
            Prim.Box("SuzuranArm", root, p + Vector3.up * 4.55f, Quaternion.LookRotation(dir, Vector3.up), new Vector3(1.1f, 0.06f, 0.06f), steel);
            for (int i = -1; i <= 1; i += 2)
            {
                Vector3 gp = p + Vector3.up * 4.2f + Vector3.Cross(Vector3.up, dir).normalized * (i * 0.5f);
                Prim.Box("SuzuranHook", root, gp + Vector3.up * 0.25f, new Vector3(0.04f, 0.35f, 0.04f), steel);
                Prim.Sphere("SuzuranGlobe", root, gp, 0.34f, globe);
            }
            Prim.Sphere("SuzuranTop", root, p + Vector3.up * 4.85f, 0.18f, steel);
            // 商店街の名前の小旗（道の方を向く）
            Quaternion fr = Quaternion.LookRotation(outward, Vector3.up);
            Vector3 fc = p + Vector3.up * 3.3f - outward * 0.32f;
            Prim.Box("SuzuranFlag", root, fc, fr, new Vector3(0.5f, 1.1f, 0.02f), flag);
            string vt = name.Length > 4 ? name.Substring(0, 4) : name;
            vt = string.Join("\n", Array.ConvertAll(vt.ToCharArray(), ch => ch.ToString()));
            Text(root, vt, 0.2f, Color.white, fc - outward * 0.015f, fr, 0f);
            Text(root, vt, 0.2f, Color.white, fc + outward * 0.015f, fr * Quaternion.Euler(0f, 180f, 0f), 0f);
            if (light)
            {
                GameObject go = new GameObject("SuzuranLight");
                go.transform.SetParent(root, false);
                go.transform.localPosition = p + Vector3.up * 4.0f;
                Light l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 13f;
                l.intensity = 16f;
                l.color = new Color(1f, 0.86f, 0.62f);
                l.shadows = LightShadows.None;
            }
        }

        static void Nobori(Transform root, Vector3 p, Vector3 dir, System.Random rng)
        {
            Material pole = Prim.Mat(new Color(0.85f, 0.85f, 0.85f), 0f, 0.3f, 0.4f);
            Color c = Tents[rng.Next(Tents.Length)];
            Prim.Cylinder("NoboriPole", root, p + Vector3.up * 1.4f, 0.04f, 2.8f, pole);
            Quaternion r = Quaternion.LookRotation(dir, Vector3.up);
            Vector3 fc = p + Vector3.up * 1.6f + dir * 0.3f;
            Prim.Box("Nobori", root, fc, r * Quaternion.Euler(0f, 90f, 0f), new Vector3(0.55f, 1.9f, 0.01f), Prim.Mat(c, 0.05f));
            string t = Banners[rng.Next(Banners.Length)];
            string vt = string.Join("\n", Array.ConvertAll(t.ToCharArray(), ch => ch.ToString()));
            Vector3 n = Vector3.Cross(Vector3.up, dir).normalized;
            Color tc = c.grayscale > 0.55f ? new Color(0.1f, 0.1f, 0.1f) : Color.white;
            Text(root, vt, 0.27f, tc, fc + n * 0.012f, Quaternion.LookRotation(-n, Vector3.up), 0f);
            Text(root, vt, 0.27f, tc, fc - n * 0.012f, Quaternion.LookRotation(n, Vector3.up), 0f);
        }

        /// <summary>電柱。腕木・碍子と、ときどき変圧器。電線をつなぐ高さ（真ん中）を返す。</summary>
        static Vector3 UtilityPole(Transform root, Vector3 b, Vector3 dir, Vector3 right, Material conc, Material dark, System.Random rng)
        {
            const float H = 10.5f;
            Prim.Cylinder("UtilityPole", root, b + Vector3.up * (H * 0.5f), 0.32f, H, conc);
            Quaternion r = Quaternion.LookRotation(dir, Vector3.up);
            Vector3 top = b + Vector3.up * (H - 0.6f);
            Prim.Box("CrossArm", root, top, Quaternion.LookRotation(right, Vector3.up), new Vector3(0.12f, 0.12f, 1.8f), dark);
            for (int i = -1; i <= 1; i++)
                Prim.Box("Insulator", root, top + right * (i * 0.5f) + Vector3.up * 0.12f, new Vector3(0.1f, 0.16f, 0.1f), Prim.Mat(new Color(0.9f, 0.9f, 0.85f)));
            if (rng.NextDouble() < 0.35)
                Prim.Cylinder("Transformer", root, b + Vector3.up * (H - 2.6f) - right * 0.45f, 0.55f, 1.1f, Prim.Mat(new Color(0.55f, 0.58f, 0.6f), 0f, 0.3f, 0.4f));
            // 足元の黄色と黒の巻き（反射材）
            Prim.Cylinder("PoleBand", root, b + Vector3.up * 1.4f, 0.34f, 0.8f, Prim.Mat(new Color(0.95f, 0.8f, 0.1f), 0.2f));
            return top;
        }

        static void Wire(Transform root, Vector3 a, Vector3 b, Material m)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            Prim.Box("Wire", root, (a + b) * 0.5f, Quaternion.LookRotation(d / len, Vector3.up), new Vector3(0.025f, 0.025f, len), m);
        }

        /// <summary>入口のアーチ（道をまたぐ門と、商店街の名前の看板。dir は門をくぐって入る向き）。</summary>
        static void Gate(Transform root, Vector3 c, Vector3 dir, float half, string name)
        {
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            Quaternion r = Quaternion.LookRotation(dir, Vector3.up);
            Material frame = Prim.Mat(new Color(0.12f, 0.32f, 0.55f), 0.1f, 0.5f, 0.5f);
            Material board = Prim.Mat(new Color(0.97f, 0.95f, 0.88f), 0.8f);
            for (int side = -1; side <= 1; side += 2)
                Prim.Cylinder("GatePost", root, c + right * side * (half - 0.4f) + Vector3.up * 3.6f, 0.4f, 7.2f, frame);
            Vector3 bc = c + Vector3.up * 7.6f;
            Prim.Box("GateFrame", root, bc, r, new Vector3(half * 2f, 1.9f, 0.4f), frame);
            Prim.Box("GateBoard", root, bc, r, new Vector3(half * 2f - 0.6f, 1.4f, 0.46f), board);
            // 名前（入る車から読める面と、出る車から読める面）
            Text(root, name, 0.95f, new Color(0.75f, 0.1f, 0.1f), bc - dir * 0.25f, r, half * 2f - 1.2f);
            Text(root, name, 0.95f, new Color(0.75f, 0.1f, 0.1f), bc + dir * 0.25f, r * Quaternion.Euler(0f, 180f, 0f), half * 2f - 1.2f);
            // 門の上の飾りの電球
            Material bulb = Prim.Mat(new Color(1f, 0.85f, 0.4f), 3f);
            for (float x = -half + 0.6f; x <= half - 0.6f; x += 0.8f)
                Prim.Sphere("GateBulb", root, bc + right * x + Vector3.up * 1.05f - dir * 0.1f, 0.18f, bulb);
        }

        // =====================================================================
        // 文字（OS の日本語フォント。手前の物に隠れる材質 Resources/SignText）
        // =====================================================================
        static void Text(Transform parent, string text, float height, Color color, Vector3 pos, Quaternion rot, float maxWidth)
        {
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS Gothic", "Hiragino Sans", "Noto Sans CJK JP" }, 64);
                font.material.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
            }
            GameObject go = new GameObject("ShopText");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = 64;
            tm.characterSize = height / 11f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.lineSpacing = 0.95f;
            tm.color = color;
            tm.text = text;
            go.GetComponent<MeshRenderer>().sharedMaterial = TextMat();
            // 板からはみ出さないように縮める（全角 1 文字ぶん、半角は半分ほどの幅で見積もる）
            if (maxWidth > 0f && !text.Contains("\n"))
            {
                float est = 0f;
                foreach (char ch in text) est += ch < 0x2000 ? 0.56f : 1.0f;
                est *= height;
                if (est > maxWidth) go.transform.localScale *= maxWidth / est;
            }
        }

        static Material TextMat()
        {
            if (textMat != null) return textMat;
            Shader sh = Resources.Load<Shader>("SignText");
            if (sh == null || !sh.isSupported) return font.material;
            textMat = new Material(sh);
            textMat.mainTexture = font.material.mainTexture;
            Font.textureRebuilt += f => { if (f == font && textMat != null) textMat.mainTexture = font.material.mainTexture; };
            return textMat;
        }
    }
}
