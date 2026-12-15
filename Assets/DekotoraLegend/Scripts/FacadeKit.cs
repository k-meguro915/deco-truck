using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// ビルの外壁（昼も夜も使える）。1枚 = 横 8 区画（1区画 3.6m）× 縦 8 階（1階 3.5m）。
    ///  ・色の画像：壁・サッシ・ガラス。a にツヤ（ガラスはツルツル、壁はザラザラ）を入れる → 昼は空がガラスに映る
    ///  ・凹凸の画像：窓は奥まり、ベランダや手すりは手前に出る → 光の当たり方で立体に見える
    ///  ・光の画像：夜に点く部屋の明かり（昼は TimeOfDay が弱める）
    /// 種類：0 事務所（横長の窓）／1 マンション（ベランダ）／2 ガラス張り／3 古い雑居ビル／4 戸建ての家（サイディング・小さな窓）
    /// </summary>
    public static class FacadeKit
    {
        const int Size = 512, Cells = 8, Cp = Size / Cells;

        public static Material Make(int style, int seed)
        {
            Texture2D nrm, em;
            // Blender で立体を作って描いた外壁（Resources/Facades）があれば、それを使う
            string bn = "Facades/facade_" + Mathf.Clamp(style, 0, 4) + "_" + (((seed % 3) + 3) % 3);
            Texture2D alb = Resources.Load<Texture2D>(bn);
            nrm = Resources.Load<Texture2D>(bn + "_n");
            em = Resources.Load<Texture2D>(bn + "_e");
            if (alb == null || nrm == null || em == null) alb = Build(style, seed, out nrm, out em);
            else { alb.anisoLevel = 8; nrm.anisoLevel = 8; }
            Material m = Prim.MatTex(alb, Color.white, 1.4f, style == 2 ? 0.35f : 0.05f, 1f, em);
            if (m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", nrm);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (m.HasProperty("_SmoothnessTextureChannel"))
            {
                m.SetFloat("_SmoothnessTextureChannel", 1f);
                m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            }
            AddGrime(m, Vector2.one, Vector2.zero);
            return m;
        }

        static Texture2D grime;

        /// <summary>
        /// 外壁の汚れ（Resources/Facades/facade_grime：屋上のふちから垂れる雨だれ・階ごとの短い雨だれ・まだらなくすみ）を
        /// 詳細マップとして重ねる。汚れの画像 1 枚 = 約 93m 四方。外壁の UV は 横 28.8m・縦 28m で 1、窓の段の上端（v = 1 + 16/512）が屋上のふち。
        /// URP の詳細マップは素材の拡大・ずらし（baseScale・baseOffset）をかけた後の UV に効くので、その分を打ち消す。
        /// </summary>
        public static void AddGrime(Material m, Vector2 baseScale, Vector2 baseOffset)
        {
            if (m == null || !m.HasProperty("_DetailAlbedoMap")) return;
            if (grime == null) grime = Resources.Load<Texture2D>("Facades/facade_grime");
            if (grime == null) return;
            grime.anisoLevel = 4;
            Vector2 t = new Vector2(28.8f / 93f, 28f / 93f);
            Vector2 tt = new Vector2(t.x / baseScale.x, t.y / baseScale.y);
            float topV = 1f + 16f / 512f;
            m.SetTexture("_DetailAlbedoMap", grime);
            m.SetTextureScale("_DetailAlbedoMap", tt);
            m.SetTextureOffset("_DetailAlbedoMap", new Vector2(0f, 1f - topV * t.y - baseOffset.y * tt.y));
            if (m.HasProperty("_DetailAlbedoMapScale")) m.SetFloat("_DetailAlbedoMapScale", 1f);
            m.EnableKeyword("_DETAIL_MULX2");
        }

        /// <summary>
        /// 実写の外壁素材（ambientCG, CC0）。Resources/Facades/acg_名前.png（a = ツヤ）・_n（凹凸）・_e（夜の明かり）。
        /// 素材 1 枚に横 bays 区画・縦 floors 階が入っている。いつもの外壁（1 枚 = 8 区画 × 8 階）と同じ大きさで見えるよう伸ばし、
        /// 窓の段が屋上のふちにそろうよう上下をずらす（vwin = 素材の中で窓の真ん中がくる高さ）。
        /// </summary>
        public static Material MakeAcg(string name, int bays, int floors, float vwin)
        {
            string bn = "Facades/acg_" + name;
            Texture2D alb = Resources.Load<Texture2D>(bn);
            Texture2D nrm = Resources.Load<Texture2D>(bn + "_n");
            Texture2D em = Resources.Load<Texture2D>(bn + "_e");
            if (alb == null) return null;
            alb.anisoLevel = 8;
            if (nrm != null) nrm.anisoLevel = 8;
            Material m = Prim.MatTex(alb, Color.white, 1.4f, 0.05f, 1f, em);
            if (nrm != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", nrm);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (m.HasProperty("_SmoothnessTextureChannel"))
            {
                m.SetFloat("_SmoothnessTextureChannel", 1f);
                m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            }
            Vector2 sc = new Vector2(Cells / (float)bays, Cells / (float)floors);
            // いつもの外壁では窓の真ん中は 1 階分の下から 0.59 の高さ
            float off = vwin - 0.59f / floors;
            m.SetTextureScale("_BaseMap", sc);
            m.SetTextureOffset("_BaseMap", new Vector2(0f, off));
            m.mainTextureScale = sc;
            m.mainTextureOffset = new Vector2(0f, off);
            AddGrime(m, sc, new Vector2(0f, off));
            return m;
        }

        static float Hash(int x, int y, int s)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + s * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
        }

        public static Texture2D Build(int style, int seed, out Texture2D normal, out Texture2D emission)
        {
            System.Random rng = new System.Random(seed * 31 + style);
            Color[] col = new Color[Size * Size];
            float[] hgt = new float[Size * Size];
            Color[] emi = new Color[Size * Size];
            Color R(float r, float g, float b) { return new Color(r, g, b); }
            float Rnd() { return (float)rng.NextDouble(); }

            // 壁の色
            Color wall;
            if (style == 0) wall = new[] { R(0.66f, 0.64f, 0.6f), R(0.56f, 0.57f, 0.59f), R(0.72f, 0.69f, 0.62f), R(0.48f, 0.47f, 0.46f) }[rng.Next(4)];
            else if (style == 1) wall = new[] { R(0.8f, 0.77f, 0.7f), R(0.84f, 0.82f, 0.78f), R(0.62f, 0.44f, 0.34f), R(0.7f, 0.62f, 0.5f) }[rng.Next(4)];
            else if (style == 2) wall = new[] { R(0.09f, 0.14f, 0.2f), R(0.09f, 0.16f, 0.15f), R(0.16f, 0.13f, 0.1f), R(0.12f, 0.14f, 0.17f) }[rng.Next(4)];
            else if (style == 3) wall = new[] { R(0.48f, 0.37f, 0.29f), R(0.5f, 0.5f, 0.47f), R(0.58f, 0.52f, 0.44f), R(0.42f, 0.4f, 0.4f) }[rng.Next(4)];
            else wall = new[] { R(0.86f, 0.84f, 0.78f), R(0.78f, 0.76f, 0.7f), R(0.62f, 0.66f, 0.7f), R(0.72f, 0.6f, 0.48f), R(0.9f, 0.9f, 0.88f), R(0.55f, 0.5f, 0.45f) }[rng.Next(6)];
            Color frame = style == 2 ? R(0.36f, 0.38f, 0.4f) : R(0.62f, 0.63f, 0.64f);
            Color glassLo = style == 2 ? wall : R(0.07f, 0.09f, 0.12f);
            Color glassHi = style == 2 ? wall * 1.9f : R(0.16f, 0.2f, 0.26f);

            for (int cy = 0; cy < Cells; cy++)
                for (int cx = 0; cx < Cells; cx++)
                {
                    bool lit = Rnd() < (style == 2 ? 0.5f : style == 3 ? 0.3f : 0.4f);
                    double kind = rng.NextDouble();
                    Color light = style == 1 ? (kind < 0.75 ? R(1f, 0.78f, 0.5f) : R(0.86f, 0.92f, 1f))
                        : style == 3 ? (kind < 0.6 ? R(1f, 0.76f, 0.48f) : kind < 0.8 ? R(1f, 0.4f, 0.55f) : R(0.45f, 0.9f, 1f))
                        : (kind < 0.75 ? R(0.8f, 0.9f, 1f) : R(1f, 0.86f, 0.62f));
                    light *= 0.55f + Rnd() * 0.45f;
                    bool blinds = Rnd() < 0.35f;
                    bool curtain = style == 1 && Rnd() < 0.6f;
                    Color curtainCol = new[] { R(0.85f, 0.8f, 0.7f), R(0.7f, 0.75f, 0.8f), R(0.8f, 0.7f, 0.6f), R(0.9f, 0.88f, 0.84f) }[rng.Next(4)];
                    bool ac = style == 1 && Rnd() < 0.45f;
                    int acX = 6 + rng.Next(30);
                    bool sign = style == 3 && Rnd() < 0.18f;
                    Color signCol = new[] { R(0.9f, 0.2f, 0.2f), R(0.95f, 0.8f, 0.2f), R(0.2f, 0.5f, 0.9f), R(0.95f, 0.95f, 0.9f) }[rng.Next(4)];
                    float dirt = Rnd() * 0.08f;

                    for (int y = 0; y < Cp; y++)
                        for (int x = 0; x < Cp; x++)
                        {
                            int gx = cx * Cp + x, gy = cy * Cp + y;
                            int i = gy * Size + gx;
                            float n = (Hash(gx, gy, seed) - 0.5f) * 0.05f + (Hash(gx / 4, gy / 4, seed + 3) - 0.5f) * 0.04f;
                            Color c = new Color(wall.r + n, wall.g + n, wall.b + n);
                            float sm = 0.18f, h = 1f;
                            Color e = Color.black;
                            float fy = 0f;
                            bool glass = false;

                            if (style == 0)
                            {
                                // 横長の窓（腰壁は下 16px）。パネルの目地
                                if (y < 2 || x % 32 == 0) { c *= 0.82f; h = 0.92f; }
                                if (y >= 18 && y < 58)
                                {
                                    bool mull = x % 32 < 3 || x % 32 > 61 || y < 20 || y > 55;
                                    if (mull) { c = frame; sm = 0.55f; h = 0.86f; }
                                    else { glass = true; fy = (y - 20) / 36f; }
                                }
                            }
                            else if (style == 1)
                            {
                                if (y < 3) { c = R(0.74f, 0.73f, 0.7f) + R(n, n, n); h = 1.35f; }                       // 床の先端
                                else if (y < 15)
                                {
                                    bool rail = y >= 12 || x % 5 == 0;                                                // 手すり
                                    if (rail) { c = R(0.85f, 0.86f, 0.86f); sm = 0.5f; h = 1.3f; }
                                    else
                                    {
                                        c = R(0.2f, 0.2f, 0.21f); h = 0.7f;                                         // ベランダの奥（影）
                                        if (ac && x >= acX && x < acX + 14 && y < 11) { c = R(0.7f, 0.7f, 0.68f); h = 0.95f; }
                                    }
                                }
                                else if (x >= 6 && x < 58 && y >= 17 && y < 58)
                                {
                                    bool mull = x < 8 || x > 55 || y < 19 || y > 55 || (x >= 31 && x <= 32);
                                    if (mull) { c = frame; sm = 0.5f; h = 0.8f; }
                                    else
                                    {
                                        glass = true; fy = (y - 19) / 36f;
                                        if (curtain && (x < 14 || x > 49)) { c = curtainCol * 0.75f; glass = false; h = 0.55f; sm = 0.2f; }
                                    }
                                }
                            }
                            else if (style == 2)
                            {
                                bool mull = x % 16 < 2;
                                bool band = y < 7;
                                if (mull) { c = frame; sm = 0.7f; h = 1.05f; }
                                else if (band) { c = wall * 0.6f; sm = 0.9f; h = 1f; }
                                else { glass = true; fy = (y - 7) / 57f; }
                            }
                            else if (style == 4)
                            {
                                // 戸建て：横張りのサイディング。窓は小さめで、ある部屋とない部屋がある。雨戸や面格子も
                                if (y % 6 == 0) { c *= 0.86f; h = 0.9f; }
                                bool hasWin = (cx * 7 + cy * 3 + seed) % 5 < 3;
                                bool wide = (cx + cy + seed) % 3 == 0;
                                int x0 = wide ? 10 : 20, x1 = wide ? 54 : 44;
                                if (hasWin && x >= x0 && x < x1 && y >= 20 && y < 50)
                                {
                                    bool mull = x < x0 + 2 || x >= x1 - 2 || y < 22 || y >= 48 || (wide && x >= 31 && x <= 32);
                                    if (mull) { c = R(0.78f, 0.78f, 0.76f); sm = 0.5f; h = 0.82f; }
                                    else if (blinds && !wide) { c = R(0.6f, 0.6f, 0.58f) * (0.9f + 0.1f * ((y % 4) / 4f)); h = 0.85f; }     // 雨戸
                                    else { glass = true; fy = (y - 22) / 26f; if (curtain || Rnd() < 0f) { } }
                                    if (!mull && !wide && x % 5 == 0 && y < 47) { c = R(0.7f, 0.7f, 0.68f); glass = false; h = 0.95f; }      // 面格子
                                }
                                if (hasWin && x >= x0 - 2 && x < x1 + 2 && y >= 50 && y < 53) { c = R(0.5f, 0.5f, 0.5f); h = 1.2f; }        // 庇
                            }
                            else
                            {
                                // タイルの目地と、窓の下の雨だれ
                                if (x % 8 == 0 || y % 6 == 0) { c *= 0.88f; h = 0.95f; }
                                if (x >= 14 && x < 50 && y < 20) c *= 1f - dirt * (1f - y / 20f);
                                if (x >= 14 && x < 50 && y >= 20 && y < 52)
                                {
                                    bool mull = x < 16 || x > 47 || y < 22 || y > 49 || (x >= 31 && x <= 32);
                                    if (mull) { c = frame * 0.85f; sm = 0.45f; h = 0.82f; }
                                    else if (sign) { c = signCol; sm = 0.5f; h = 0.9f; e = signCol * 0.8f; }
                                    else { glass = true; fy = (y - 22) / 28f; }
                                }
                            }

                            if (glass)
                            {
                                // ガラス：上ほど空が映って明るい。部屋の奥が少し見える
                                c = Color.Lerp(glassLo, glassHi, fy * fy);
                                if (blinds && style != 2 && (y % 3) == 0) c = Color.Lerp(c, R(0.55f, 0.55f, 0.52f), 0.5f);
                                sm = 0.93f; h = 0.45f;
                                if (lit)
                                {
                                    Color room = light * (0.7f + 0.4f * fy);
                                    if (blinds && (y % 3) == 0) room *= 0.5f;
                                    e = room;
                                }
                            }
                            col[i] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), sm);
                            hgt[i] = h;
                            emi[i] = e;
                        }
                }

            // 凹凸 → 向きの画像
            Color[] nr = new Color[Size * Size];
            const float strength = 3.2f;
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float hl = hgt[y * Size + (x + Size - 1) % Size], hr = hgt[y * Size + (x + 1) % Size];
                    float hd = hgt[((y + Size - 1) % Size) * Size + x], hu = hgt[((y + 1) % Size) * Size + x];
                    Vector3 v = new Vector3((hl - hr) * strength, (hd - hu) * strength, 1f).normalized;
                    nr[y * Size + x] = new Color(v.x * 0.5f + 0.5f, v.y * 0.5f + 0.5f, v.z * 0.5f + 0.5f, 1f);
                }

            Texture2D alb = new Texture2D(Size, Size, TextureFormat.RGBA32, true);
            alb.SetPixels(col); Setup(alb); alb.Apply(true);
            normal = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true);
            normal.SetPixels(nr); Setup(normal); normal.Apply(true);
            emission = new Texture2D(Size, Size, TextureFormat.RGBA32, true);
            emission.SetPixels(emi); Setup(emission); emission.Apply(true);
            return alb;
        }

        static void Setup(Texture2D t)
        {
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;
        }
    }
}
