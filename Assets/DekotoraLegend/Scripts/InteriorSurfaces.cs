using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 内装の質感を実物に近づけるための、凹凸（ノーマルマップ）を起動時に作る。
    /// 生地ごとに、織り目・縮緬（ちりめん）のしぼ・起毛・カーペットのループ・革のしぼ などを
    /// 周期的なノイズで作るので、テクスチャの継ぎ目は出ない。
    /// </summary>
    public static class InteriorSurfaces
    {
        public enum Kind { Kinkazan, Brocade, Velour, Crepe, Suede, Carpet, Leather, Plastic, Paint, Brushed, Rubber }

        const int N = 256;

        static readonly System.Collections.Generic.Dictionary<Kind, Texture2D> cache =
            new System.Collections.Generic.Dictionary<Kind, Texture2D>();

        /// <summary>m に凹凸を付ける（m は呼び出し側で複製したもの）。</summary>
        public static void Apply(Material m, Kind kind, float strength)
        {
            if (m == null || !m.HasProperty("_BumpMap")) return;
            Texture2D nm = Normal(kind);
            m.SetTexture("_BumpMap", nm);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", strength);
            m.EnableKeyword("_NORMALMAP");
        }

        static Texture2D grime;

        /// <summary>うっすらした汚れ（水あか・すす）。灰色 0.5 が「変化なし」、暗いところが汚れ（URP の detail ×2）。</summary>
        public static Texture2D Grime()
        {
            if (grime != null) return grime;
            grime = new Texture2D(N, N, TextureFormat.RGBA32, true, true);
            grime.wrapMode = TextureWrapMode.Repeat;
            grime.name = "Grime";
            Color32[] px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (float)x / N, v = (float)y / N;
                    float blot = Fbm(u, v, 4, 4, 61);
                    float streak = Fbm(u * 1f, v, 32, 2, 63) * Fbm(0.5f, v, 8, 2, 65);
                    float dirt = Mathf.Clamp01((blot - 0.45f) * 2.2f) * 0.7f + streak * 0.3f;
                    float g = 0.5f * (1f - 0.32f * dirt);
                    byte b = (byte)Mathf.RoundToInt(g * 255f);
                    px[y * N + x] = new Color32(b, b, (byte)Mathf.RoundToInt(g * 0.97f * 255f), 255);
                }
            grime.SetPixels32(px);
            grime.Apply(true);
            return grime;
        }

        /// <summary>材質に汚れを重ねる（tile = 1m あたりの繰り返し数）。</summary>
        public static void ApplyGrime(Material m, float tile)
        {
            if (m == null || !m.HasProperty("_DetailAlbedoMap")) return;
            m.SetTexture("_DetailAlbedoMap", Grime());
            m.SetTextureScale("_DetailAlbedoMap", new Vector2(tile, tile));
            if (m.HasProperty("_DetailAlbedoMapScale")) m.SetFloat("_DetailAlbedoMapScale", 1f);
            m.EnableKeyword("_DETAIL_MULX2");
        }

        public static Texture2D Normal(Kind kind)
        {
            Texture2D t;
            if (cache.TryGetValue(kind, out t) && t != null) return t;
            float[] h = Height(kind);
            t = ToNormal(h, kind == Kind.Kinkazan ? 6f : 3f);
            t.name = "Normal_" + kind;
            cache[kind] = t;
            return t;
        }

        // =====================================================================
        // 高さ（0〜1）
        // =====================================================================
        static float[] Height(Kind kind)
        {
            float[] h = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (float)x / N, v = (float)y / N;
                    float val;
                    switch (kind)
                    {
                        case Kind.Kinkazan:
                        {
                            // 金華山の織り（ジャカード）の細かい凹凸。ふくらみ（ボタン留め）は形そのもので作っているので、ここでは付けない
                            val = Weave(u, v, 96) * 0.7f + Fbm(u, v, 8, 3, 41) * 0.3f;
                            break;
                        }
                        case Kind.Brocade:     // 牡丹の織物：細かい綾織り＋柄のわずかな盛り上がり
                            val = Weave(u, v, 96) * 0.5f + Fbm(u, v, 8, 3, 5) * 0.5f;
                            break;
                        case Kind.Velour:      // 豹柄の起毛：細かい毛並み（少し流れのあるノイズ）
                            val = Fbm(u * 1f, v * 1f, 64, 3, 7) * 0.7f + Fbm(u, v, 16, 2, 9) * 0.3f;
                            break;
                        case Kind.Crepe:       // 桜ちりめん：しぼ（細かいシワ）
                        {
                            float a = Ridge(Fbm(u, v, 24, 3, 11));
                            float b = Ridge(Fbm(u + 0.31f, v, 48, 2, 17));
                            val = a * 0.65f + b * 0.35f;
                            break;
                        }
                        case Kind.Suede:       // スエード：ごく細かい起毛
                            val = Fbm(u, v, 96, 2, 21) * 0.8f + Fbm(u, v, 12, 2, 23) * 0.2f;
                            break;
                        case Kind.Carpet:      // 床のマット：ループ状のパイル
                        {
                            float loops = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 2f * 48f) * Mathf.Sin(v * Mathf.PI * 2f * 48f);
                            val = loops * 0.6f + Fbm(u, v, 32, 2, 29) * 0.4f;
                            break;
                        }
                        case Kind.Leather:     // 革：しぼ（細胞状の小さな凹凸）
                            val = Cellular(u, v, 40, 31) * 0.75f + Fbm(u, v, 64, 2, 33) * 0.25f;
                            break;
                        case Kind.Paint:       // 車体の塗装：ゆず肌（ごく浅いうねり）＋メタリックの粒
                            val = Fbm(u, v, 48, 3, 43) * 0.7f + Fbm(u, v, 128, 1, 47) * 0.3f;
                            break;
                        case Kind.Brushed:     // アルミのヘアライン：一方向の細い筋
                            val = Fbm(0.37f, v, 256, 2, 51) * 0.75f + Fbm(u, v, 24, 2, 53) * 0.25f;
                            break;
                        case Kind.Rubber:      // タイヤのゴム：細かいざらつき
                            val = Fbm(u, v, 128, 2, 57) * 0.6f + Cellular(u, v, 48, 59) * 0.4f;
                            break;
                        default:               // 樹脂：細かいシボ加工
                            val = Cellular(u, v, 72, 37) * 0.6f + Fbm(u, v, 96, 2, 39) * 0.4f;
                            break;
                    }
                    h[y * N + x] = val;
                }
            return h;
        }

        static float Weave(float u, float v, int count)
        {
            // 縦糸と横糸が交互に上下する綾織り
            float fu = u * count, fv = v * count;
            int iu = Mathf.FloorToInt(fu), iv = Mathf.FloorToInt(fv);
            float su = Mathf.Sin((fu - iu) * Mathf.PI), sv = Mathf.Sin((fv - iv) * Mathf.PI);
            bool over = ((iu + iv) & 1) == 0;
            return over ? su * 0.8f + sv * 0.2f : sv * 0.8f + su * 0.2f;
        }

        static float Ridge(float n) { return 1f - Mathf.Abs(n * 2f - 1f); }

        static float Fbm(float u, float v, int period, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int p = period;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * ValueNoise(u * p, v * p, p, seed + o * 19);
                norm += amp;
                amp *= 0.5f;
                p *= 2;
            }
            return sum / norm;
        }

        static float ValueNoise(float x, float y, int period, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            float sx = fx * fx * (3f - 2f * fx), sy = fy * fy * (3f - 2f * fy);
            float a = Hash(xi, yi, period, seed), b = Hash(xi + 1, yi, period, seed);
            float c = Hash(xi, yi + 1, period, seed), d = Hash(xi + 1, yi + 1, period, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, sx), Mathf.Lerp(c, d, sx), sy);
        }

        static float Hash(int x, int y, int period, int seed)
        {
            x = ((x % period) + period) % period;
            y = ((y % period) + period) % period;
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xffffff) / 16777215f;
            }
        }

        /// <summary>周期的なセルノイズ（一番近い点までの距離）。0〜1</summary>
        static float Cellular(float u, float v, int cells, int seed)
        {
            float fx = u * cells, fy = v * cells;
            int ix = Mathf.FloorToInt(fx), iy = Mathf.FloorToInt(fy);
            float best = 9f;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int cx = ix + dx, cy = iy + dy;
                    float px = cx + Hash(cx, cy, cells, seed), py = cy + Hash(cx, cy, cells, seed + 101);
                    float d = (px - fx) * (px - fx) + (py - fy) * (py - fy);
                    if (d < best) best = d;
                }
            return Mathf.Clamp01(Mathf.Sqrt(best));
        }

        // =====================================================================
        // 高さ → ノーマルマップ（線形色空間。R=x, G=y, B=z, A=1：URP はどちらの形式でも読める）
        // =====================================================================
        static Texture2D ToNormal(float[] h, float strength)
        {
            Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, true, true);
            Color32[] px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float l = h[y * N + (x + N - 1) % N], r = h[y * N + (x + 1) % N];
                    float d = h[((y + N - 1) % N) * N + x], u = h[((y + 1) % N) * N + x];
                    Vector3 n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                    px[y * N + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255f), (byte)((n.y * 0.5f + 0.5f) * 255f),
                        (byte)((n.z * 0.5f + 0.5f) * 255f), 255);
                }
            t.SetPixels32(px);
            t.Apply(true);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            return t;
        }
    }
}
