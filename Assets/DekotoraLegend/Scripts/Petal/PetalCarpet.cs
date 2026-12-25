using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 道に敷かれた花びら（見た目だけ。得点には関わらない）。路面の上に、透けた花びらの絵を 2 種類重ねる。
    ///   ・道の全体に薄く散った花びら
    ///   ・柵ぎわに吹き寄せられて、濃く積もった花びら（道の中ほどへ向かって薄くなる）
    /// 2 種類は繰り返しの長さが違うので、同じ模様が続いて見えにくい。
    /// </summary>
    public static class PetalCarpet
    {
        // ---- 調整 ----
        const int ScatterPetals = 2600;     // 6m 四方あたりの枚数。増やすと、道の全体が濃くなる
        const int DriftPetals = 15000;      // 柵ぎわ 4.5m × 18m あたり（中ほどでは間引く）
        const float Glow = 0.2f;            // 夜でも見えるように、ごく弱く光らせる

        const float ScatterSize = 6f, DriftWidth = 4.5f, DriftLength = 18f, DriftEdge = 7.2f;
        static readonly Color Deep = new Color(1f, 0.55f, 0.7f), Pale = new Color(1f, 0.84f, 0.9f);
        static Material scatter, driftLeft, driftRight;

        public static void Build(Transform parent, RoadPath path)
        {
            if (scatter == null)
            {
                scatter = Mat(Paint(1024, 1024, ScatterSize, ScatterPetals, false), 2984);
                Texture2D drift = Paint(512, 2048, DriftWidth, DriftPetals, true);
                driftLeft = Mat(drift, 2985);
                driftRight = Mat(drift, 2985);
                driftRight.mainTextureScale = new Vector2(-1f, 1f);     // 右の柵ぎわは、左右を裏返す
            }
            Transform root = new GameObject("PetalCarpet").transform;
            root.SetParent(parent, false);
            float half = PetalCourse.RoadHalf;
            MeshGen.Strip("Scatter", root, path, 0f, path.Length, -half, 0f, -half, 0f, 0.012f, ScatterSize, scatter, false);
            MeshGen.Strip("Scatter", root, path, 0f, path.Length, 0f, half, 0f, half, 0.012f, ScatterSize, scatter, false);
            float inner = DriftEdge - DriftWidth;
            MeshGen.Strip("Drift", root, path, 0f, path.Length, -DriftEdge, -inner, -DriftEdge, -inner, 0.018f, DriftLength, driftLeft, false);
            MeshGen.Strip("Drift", root, path, 0f, path.Length, inner, DriftEdge, inner, DriftEdge, 0.018f, DriftLength, driftRight, false);
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>())
            {
                r.gameObject.layer = NightVisuals.RoadLayer;     // 路面の映り込みには写さない
                r.renderingLayerMask |= NightVisuals.PaleRoadLightMask;     // トラックの光を、弱めて当てる
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Loose(root, path);
        }

        /// <summary>道の端に、立体の花びらも少し散らす（近くで見たときの厚み）。</summary>
        static void Loose(Transform root, RoadPath path)
        {
            System.Random rng = new System.Random(415);
            Material mat = PetalMesh.DoubleSided(Deep, 0.4f);
            for (float s0 = 0f; s0 < path.Length - 1f; s0 += 72f)
            {
                PetalMesh m = new PetalMesh();
                float end = Mathf.Min(s0 + 72f, path.Length);
                for (int i = 0; i < 520; i++)
                {
                    float edge = R(rng);
                    float lat = (rng.Next(2) == 0 ? -1f : 1f) * (7.1f - 6.2f * edge * edge * R(rng));
                    m.Petal(path.Point(Mathf.Lerp(s0, end, R(rng)), lat, 0.03f), Quaternion.Euler(0f, R(rng) * 360f, 0f), 0.1f + 0.08f * R(rng));
                }
                m.Build("LoosePetals", root, mat);
            }
        }

        static float R(System.Random rng) { return (float)rng.NextDouble(); }

        static Material Mat(Texture2D tex, int queue)
        {
            Material m = Prim.MatGlass(Color.white, 0f);
            m.mainTexture = tex;
            // 花びらの無い所に照り返しが乗らないように、ふつうの半透明にする
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.white * Glow);
                if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", tex);
            }
            m.renderQueue = queue;      // 透明の物の中では先に
            return m;
        }

        /// <summary>
        /// 花びらを散らした絵（上下左右につながる）。metres は絵の横幅が何 m か。
        /// drift なら、左の端ほど濃く、右の端で無くなる（濃さは長さの向きにも波打つ）。
        /// </summary>
        static Texture2D Paint(int w, int h, float metres, int petals, bool drift)
        {
            System.Random rng = new System.Random(drift ? 87 : 53);
            Color[] px = new Color[w * h];
            Color clear = Color.Lerp(Deep, Pale, 0.5f);
            clear.a = 0f;
            for (int i = 0; i < px.Length; i++) px[i] = clear;
            float perMetre = w / metres;
            for (int i = 0; i < petals; i++)
            {
                float u = R(rng), v = R(rng);
                if (drift)
                {
                    float t = v * Mathf.PI * 2f;
                    float reach = 0.62f + 0.17f * Mathf.Sin(t * 2f + 0.7f) + 0.12f * Mathf.Sin(t * 5f + 2f) + 0.07f * Mathf.Sin(t * 11f);
                    if (u > 0.94f || R(rng) > Mathf.Pow(Mathf.Clamp01(1f - u / reach), 1.3f)) continue;
                }
                Color c = Color.Lerp(Deep, Pale, R(rng)) * Mathf.Lerp(0.82f, 1f, R(rng));
                Stamp(px, w, h, u * w, v * h, Mathf.Lerp(0.045f, 0.07f, R(rng)) * perMetre, R(rng) * Mathf.PI * 2f, c, drift);
            }
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = drift ? "PetalDrift" : "PetalScatter" };
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>花びら 1 枚。half は長さの半分（画素）。先が割れた、しずく形。clampX なら左右の端で折り返さない。</summary>
        static void Stamp(Color[] px, int w, int h, float cx, float cy, float half, float angle, Color c, bool clampX)
        {
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            int r = Mathf.CeilToInt(half) + 1, x0 = Mathf.RoundToInt(cx), y0 = Mathf.RoundToInt(cy);
            for (int y = y0 - r; y <= y0 + r; y++)
                for (int x = x0 - r; x <= x0 + r; x++)
                {
                    if (clampX && (x < 0 || x >= w)) continue;
                    float dx = x - cx, dy = y - cy;
                    float a = (dx * cos + dy * sin) / half, b = Mathf.Abs(-dx * sin + dy * cos) / half;
                    if (a < -1f || a > 1f) continue;
                    float width = 0.72f * Mathf.Sqrt(1f - a * a) * (0.72f + 0.34f * a);
                    float cover = Mathf.Clamp01((width - b) * half);
                    if (a > 0.6f) cover *= Mathf.Clamp01((b - (a - 0.6f) * 0.5f) * half + 0.5f);     // 先の割れ目
                    if (cover <= 0f) continue;
                    int k = ((y % h) + h) % h * w + ((x % w) + w) % w;
                    Color shade = c * Mathf.Lerp(0.86f, 1f, (a + 1f) * 0.5f);
                    float alpha = px[k].a;
                    Color mixed = alpha <= 0f ? shade : Color.Lerp(px[k], shade, cover);
                    mixed.a = cover + alpha * (1f - cover);
                    px[k] = mixed;
                }
        }
    }
}
