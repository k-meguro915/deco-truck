using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 車庫の建物の絵（エディターで作ってアセットに保存する：GarageDecorBuilder。一度作ったら使い回す）。
    ///   Floor：コンクリートの床（8m 四方。4m ごとの継ぎ目・油染み・タイヤの跡）
    ///   Corrugated：波板（2m 四方。縦の山が 25cm ごと）　Shutter：シャッター（2m 四方。横の板が 10cm ごと）
    ///   Wainscot：塗装したコンクリートの腰壁（4m 四方。汚れ・こすれ）　Hazard：黄色と黒の斜めの縞（柱の根元）
    /// 凹凸（_n）は法線マップ（xy を rg に入れる。a は 1）。
    /// </summary>
    public static class GarageTextures
    {
        static Texture2D floor, floorN, corr, corrN, shutter, shutterN, wains, hazard;

        public static Texture2D Floor { get { if (floor == null) MakeFloor(); return floor; } }
        public static Texture2D FloorNormal { get { if (floorN == null) MakeFloor(); return floorN; } }
        public static Texture2D Corrugated { get { if (corr == null) MakeCorrugated(); return corr; } }
        public static Texture2D CorrugatedNormal { get { if (corrN == null) MakeCorrugated(); return corrN; } }
        public static Texture2D Shutter { get { if (shutter == null) MakeShutter(); return shutter; } }
        public static Texture2D ShutterNormal { get { if (shutterN == null) MakeShutter(); return shutterN; } }
        public static Texture2D Wainscot { get { if (wains == null) MakeWainscot(); return wains; } }
        public static Texture2D Hazard { get { if (hazard == null) MakeHazard(); return hazard; } }

        // ---------------------------------------------------------------------
        static void MakeFloor()
        {
            const int N = 1024;           // 8m 四方 → 1 ピクセル 8mm
            const float M = 8f;
            Color32[] px = new Color32[N * N];
            float[] h = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (float)x / N, v = (float)y / N;
                    // 打ちっぱなしのムラ（大きい雲と細かいざらつき）
                    float mott = Fbm(u, v, 3, 4, 11) * 0.6f + Fbm(u, v, 24, 3, 13) * 0.4f;
                    float k = 0.86f + (mott - 0.5f) * 0.32f + (Hash(x, y, 7) - 0.5f) * 0.05f;
                    // 油染み：ところどころ濃い染み
                    float oil = Mathf.Clamp01((Fbm(u, v, 5, 3, 21) - 0.62f) * 5f);
                    k *= 1f - oil * 0.45f;
                    // タイヤの跡：前後（v）方向の薄い筋。車の通る幅の所に
                    float lane = Mathf.Abs(Frac(u * 2f) - 0.5f);
                    float tire = (Mathf.Abs(lane - 0.13f) < 0.03f ? 1f : 0f) * Fbm(u * 40f, v * 2f, 1, 2, 31);
                    k *= 1f - tire * 0.18f;
                    // 継ぎ目（4m ごとのカッター目地）
                    float jx = Mathf.Abs(Frac(u * M / 4f + 0.5f) - 0.5f) * 4f;   // 目地からの距離(m)
                    float jy = Mathf.Abs(Frac(v * M / 4f + 0.5f) - 0.5f) * 4f;
                    float j = Mathf.Min(jx, jy);
                    float groove = j < 0.006f ? 1f : (j < 0.014f ? 0.4f : 0f);
                    k *= 1f - groove * 0.55f;
                    h[y * N + x] = -groove * 0.6f + (mott - 0.5f) * 0.05f;
                    Color c = new Color(0.36f, 0.355f, 0.345f) * k;
                    float gloss = 0.32f + oil * 0.35f - groove * 0.2f;   // 油染みは少しつやが出る
                    px[y * N + x] = new Color32(B(c.r), B(c.g), B(c.b), B(gloss));
                }
            floor = Tex("GarageFloor", N, px, false);
            floorN = NormalFrom("GarageFloor_n", N, h, 2.2f);
        }

        static void MakeCorrugated()
        {
            const int N = 256;            // 2m 四方。縦の山が 25cm ごと（8 本）
            Color32[] px = new Color32[N * N];
            float[] h = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (float)x / N, v = (float)y / N;
                    float wave = Mathf.Sin(u * 8f * Mathf.PI * 2f);
                    float hh = Mathf.Sign(wave) * Mathf.Pow(Mathf.Abs(wave), 0.6f);   // 台形に近い山
                    h[y * N + x] = hh;
                    float shade = 0.92f + hh * 0.04f + (Fbm(u, v, 4, 3, 41) - 0.5f) * 0.1f;
                    float streak = Fbm(u * 2f, v * 0.25f, 8, 2, 43);                     // 上から垂れた汚れ
                    shade *= 1f - Mathf.Clamp01(streak - 0.55f) * 0.35f;
                    px[y * N + x] = new Color32(B(shade), B(shade), B(shade * 0.98f), 255);
                }
            corr = Tex("GarageCorrugated", N, px, false);
            corrN = NormalFrom("GarageCorrugated_n", N, h, 3.5f);
        }

        static void MakeShutter()
        {
            const int N = 256;            // 2m 四方。横の板が 10cm ごと（20 枚）
            Color32[] px = new Color32[N * N];
            float[] h = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (float)x / N, v = (float)y / N;
                    float s = Frac(v * 20f);
                    float hh = Mathf.Sin(s * Mathf.PI);                 // 1 枚ずつ丸くふくらむ
                    bool seam = s < 0.06f;
                    h[y * N + x] = seam ? -0.5f : hh;
                    float shade = (seam ? 0.55f : 0.86f + hh * 0.08f) + (Fbm(u, v, 3, 3, 51) - 0.5f) * 0.1f;
                    px[y * N + x] = new Color32(B(shade), B(shade), B(shade), 255);
                }
            shutter = Tex("GarageShutter", N, px, false);
            shutterN = NormalFrom("GarageShutter_n", N, h, 2.5f);
        }

        static void MakeWainscot()
        {
            const int N = 256;            // 4m 四方
            Color32[] px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (float)x / N, v = (float)y / N;
                    float k = 0.9f + (Fbm(u, v, 4, 4, 61) - 0.5f) * 0.18f;
                    float scuff = Mathf.Clamp01((Fbm(u * 3f, v, 6, 3, 63) - 0.6f) * 4f) * (1f - v) ;  // 下のほうのこすれ・はね
                    k *= 1f - scuff * 0.3f;
                    px[y * N + x] = new Color32(B(k), B(k), B(k), 255);
                }
            wains = Tex("GarageWainscot", N, px, false);
        }

        static void MakeHazard()
        {
            const int N = 128;
            Color32[] px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (float)x / N, v = (float)y / N;
                    bool yellow = Frac((u + v) * 4f) < 0.5f;
                    float wear = 0.85f + (Fbm(u, v, 6, 3, 71) - 0.5f) * 0.3f;
                    Color c = yellow ? new Color(0.62f, 0.48f, 0.06f) : new Color(0.05f, 0.05f, 0.05f);
                    c *= wear;
                    px[y * N + x] = new Color32(B(c.r), B(c.g), B(c.b), 255);
                }
            hazard = Tex("GarageHazard", N, px, false);
        }

        // ---------------------------------------------------------------------
        static Texture2D Tex(string name, int n, Color32[] px, bool linear)
        {
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, true, linear);
            t.name = name;
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;
            t.SetPixels32(px);
            t.Apply(true, Application.isPlaying);   // ゲーム中なら読み出し用の写しは捨てる。エディターではアセットに保存するので残す
            return t;
        }

        /// <summary>高さから法線マップを作る（xy を rg、a は 1）。</summary>
        static Texture2D NormalFrom(string name, int n, float[] h, float strength)
        {
            Color32[] px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = h[y * n + (x + 1) % n] - h[y * n + (x + n - 1) % n];
                    float dy = h[((y + 1) % n) * n + x] - h[((y + n - 1) % n) * n + x];
                    Vector3 nv = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                    px[y * n + x] = new Color32(B(nv.x * 0.5f + 0.5f), B(nv.y * 0.5f + 0.5f), B(nv.z * 0.5f + 0.5f), 255);
                }
            return Tex(name, n, px, true);
        }

        static byte B(float v) { return (byte)Mathf.RoundToInt(Mathf.Clamp01(v) * 255f); }
        static float Frac(float v) { return v - Mathf.Floor(v); }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>くり返す値のノイズ（u, v は 0〜1。freq ごとに端がつながる）。</summary>
        static float Noise(float u, float v, int freq, int seed)
        {
            float x = u * freq, y = v * freq;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int xa = ((x0 % freq) + freq) % freq, xb = (xa + 1) % freq;
            int ya = ((y0 % freq) + freq) % freq, yb = (ya + 1) % freq;
            float a = Hash(xa, ya, seed), b = Hash(xb, ya, seed), c = Hash(xa, yb, seed), d = Hash(xb, yb, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Fbm(float u, float v, int freq, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Noise(u, v, freq, seed + i * 17) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2;
            }
            return sum / norm;
        }
    }
}
