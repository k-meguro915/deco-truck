using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 道路・壁・ビルのメッシュと、路面・窓明かりのテクスチャをプログラムで作る。
    /// </summary>
    public static class MeshGen
    {
        const int ChunkSamples = 16;

        static GameObject MakeObject(string name, Transform parent, Mesh mesh, Material mat, bool collider)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        // =====================================================================
        // 路面：中心線に沿った帯。左右の端は s0→s1 で直線的に変えられる
        // =====================================================================
        public static void Strip(string name, Transform parent, RoadPath path, float s0, float s1,
            float left0, float right0, float left1, float right1, float dy, float vTile, Material mat, bool collider, float step = 3f)
        {
            int total = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / step));
            for (int start = 0; start < total; start += ChunkSamples)
            {
                int end = Mathf.Min(start + ChunkSamples, total);
                List<Vector3> verts = new List<Vector3>();
                List<Vector2> uvs = new List<Vector2>();
                List<int> tris = new List<int>();
                for (int i = start; i <= end; i++)
                {
                    float t = (float)i / total;
                    float s = Mathf.Lerp(s0, s1, t);
                    Vector3 pos, tan, right;
                    path.Sample(s, out pos, out tan, out right);
                    float l = Mathf.Lerp(left0, left1, t);
                    float r = Mathf.Lerp(right0, right1, t);
                    verts.Add(pos + right * l + Vector3.up * dy);
                    verts.Add(pos + right * r + Vector3.up * dy);
                    float v = s / vTile;
                    uvs.Add(new Vector2(0f, v));
                    uvs.Add(new Vector2(1f, v));
                }
                for (int i = 0; i < end - start; i++)
                {
                    int a = i * 2;
                    tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
                }
                Mesh mesh = new Mesh();
                mesh.name = name;
                mesh.SetVertices(verts);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                MakeObject(name, parent, mesh, mat, collider);
            }
        }

        // =====================================================================
        // 壁・桁：断面 (x=右, y=上) を中心線に沿って押し出す。
        // 断面は「後ろから見て時計回り」に並べる（上面は左→右）。
        // =====================================================================
        public static void Extrude(string name, Transform parent, RoadPath path, float s0, float s1,
            float lateral0, float lateral1, Vector2[] profile, Material mat, bool collider, bool obstacle, float dy = 0f, float step = 3f)
        {
            int total = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / step));
            for (int start = 0; start < total; start += ChunkSamples)
            {
                int end = Mathf.Min(start + ChunkSamples, total);
                List<Vector3> verts = new List<Vector3>();
                List<Vector2> uvs = new List<Vector2>();
                List<int> tris = new List<int>();
                for (int k = 0; k < profile.Length - 1; k++)
                {
                    int baseIndex = verts.Count;
                    for (int i = start; i <= end; i++)
                    {
                        float t = (float)i / total;
                        float s = Mathf.Lerp(s0, s1, t);
                        Vector3 pos, tan, right;
                        path.Sample(s, out pos, out tan, out right);
                        float lat = Mathf.Lerp(lateral0, lateral1, t);
                        Vector3 origin = pos + right * lat + Vector3.up * dy;
                        verts.Add(origin + right * profile[k].x + Vector3.up * profile[k].y);
                        verts.Add(origin + right * profile[k + 1].x + Vector3.up * profile[k + 1].y);
                        uvs.Add(new Vector2(0f, s * 0.25f));
                        uvs.Add(new Vector2(1f, s * 0.25f));
                    }
                    for (int i = 0; i < end - start; i++)
                    {
                        int a = baseIndex + i * 2;
                        tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
                        tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
                    }
                }
                Mesh mesh = new Mesh();
                mesh.name = name;
                mesh.SetVertices(verts);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                GameObject go = MakeObject(name, parent, mesh, mat, collider);
                if (obstacle) go.AddComponent<Obstacle>();
            }
        }

        // ---- よく使う断面 ----
        /// <summary>コンクリート防護柵（高さ約1m）。</summary>
        public static Vector2[] BarrierProfile(float height = 1.0f)
        {
            return new[]
            {
                new Vector2(-0.3f, 0f), new Vector2(-0.14f, 0.28f), new Vector2(-0.09f, height),
                new Vector2(0.09f, height), new Vector2(0.14f, 0.28f), new Vector2(0.3f, 0f)
            };
        }

        /// <summary>薄い板（遮音壁の上部・眩光防止板など）。y0〜y1 の高さに立つ。</summary>
        public static Vector2[] PlateProfile(float y0, float y1, float lean = 0f, float thickness = 0.08f)
        {
            float h = thickness * 0.5f;
            return new[]
            {
                new Vector2(-h, y0), new Vector2(-h + lean, y1), new Vector2(h + lean, y1), new Vector2(h, y0)
            };
        }

        /// <summary>高架の桁（路面の下の箱）。左右の端 l〜r、厚さ depth。</summary>
        public static Vector2[] DeckProfile(float l, float r, float depth)
        {
            return new[]
            {
                new Vector2(r, 0f), new Vector2(r, -depth * 0.4f), new Vector2(r - 1.2f, -depth),
                new Vector2(l + 1.2f, -depth), new Vector2(l, -depth * 0.4f), new Vector2(l, 0f)
            };
        }

        // =====================================================================
        // ビル：窓テクスチャが実寸で並ぶよう UV を付けた箱
        // =====================================================================
        public static GameObject Building(string name, Transform parent, Vector3 baseCenter, Vector3 size, float yaw, Material mat, System.Random rng)
        {
            const float cell = 3.2f;      // 窓1つ分の実寸
            const float cellsPerTile = 8f; // テクスチャ1枚に並ぶ窓の数
            float hx = size.x * 0.5f, hz = size.z * 0.5f, hy = size.y;
            Vector3[] corners =
            {
                new Vector3(-hx, 0f, -hz), new Vector3(hx, 0f, -hz), new Vector3(hx, 0f, hz), new Vector3(-hx, 0f, hz)
            };
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();
            float uOff = rng.Next(8) / cellsPerTile;
            float vOff = rng.Next(8) / cellsPerTile;
            for (int f = 0; f < 4; f++)
            {
                Vector3 a = corners[f];
                Vector3 b = corners[(f + 1) % 4];
                float width = Vector3.Distance(a, b);
                float u = Mathf.Round(width / cell) / cellsPerTile;
                float v = Mathf.Round(hy / cell) / cellsPerTile;
                int i0 = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(b + Vector3.up * hy); verts.Add(a + Vector3.up * hy);
                uvs.Add(new Vector2(uOff, vOff)); uvs.Add(new Vector2(uOff + u, vOff));
                uvs.Add(new Vector2(uOff + u, vOff + v)); uvs.Add(new Vector2(uOff, vOff + v));
                tris.Add(i0); tris.Add(i0 + 2); tris.Add(i0 + 1);
                tris.Add(i0); tris.Add(i0 + 3); tris.Add(i0 + 2);
                uOff += 0.125f * (f + 1);
            }
            // 屋上（テクスチャの暗い隅を使う）
            int t0 = verts.Count;
            for (int i = 0; i < 4; i++)
            {
                verts.Add(corners[i] + Vector3.up * hy);
                uvs.Add(new Vector2(0.002f, 0.002f));
            }
            tris.Add(t0); tris.Add(t0 + 3); tris.Add(t0 + 2);
            tris.Add(t0); tris.Add(t0 + 2); tris.Add(t0 + 1);

            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            GameObject go = MakeObject(name, parent, mesh, mat, false);
            go.transform.localPosition = baseCenter;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        // =====================================================================
        // テクスチャ
        // =====================================================================
        /// <summary>
        /// 路面テクスチャ。横方向が道路幅 (width m)、縦方向が 20m で繰り返す。
        /// solid / dashed は左端からの距離 (m) で指定する白線。破線は 8m 線 + 12m 空き。
        /// </summary>
        public static Texture2D RoadTexture(float width, float[] solid, float[] dashed, int seed)
        {
            const int w = 512, h = 512;
            const float tileLength = 20f;
            const float lineWidth = 0.2f;
            System.Random rng = new System.Random(seed);
            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float along = (float)y / h * tileLength;
                for (int x = 0; x < w; x++)
                {
                    float across = (x + 0.5f) / w * width;
                    float g = 0.085f + (float)rng.NextDouble() * 0.035f;
                    bool line = false;
                    for (int i = 0; i < solid.Length; i++)
                        if (Mathf.Abs(across - solid[i]) < lineWidth * 0.5f) line = true;
                    if (along < 8f)
                        for (int i = 0; i < dashed.Length; i++)
                            if (Mathf.Abs(across - dashed[i]) < lineWidth * 0.5f) line = true;
                    if (line) g = 0.78f + (float)rng.NextDouble() * 0.12f;
                    byte b = (byte)(Mathf.Clamp01(g) * 255f);
                    px[y * w + x] = new Color32(b, b, (byte)Mathf.Min(255, b + 3), 255);
                }
            }
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            tex.SetPixels32(px);
            tex.wrapModeU = TextureWrapMode.Clamp;
            tex.wrapModeV = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;
            tex.Apply(true);
            return tex;
        }

        /// <summary>ビルの窓。8×8 の窓が並び、一部が点灯している。emission に点灯部分だけを返す。</summary>
        public static Texture2D WindowTexture(int seed, float litRatio, out Texture2D emission)
        {
            const int size = 256, cells = 8, cellPx = size / cells;
            System.Random rng = new System.Random(seed);
            Color32[] baseTex = new Color32[size * size];
            Color32[] emis = new Color32[size * size];
            Color32 wall = new Color32((byte)(26 + rng.Next(14)), (byte)(28 + rng.Next(14)), (byte)(34 + rng.Next(14)), 255);
            for (int i = 0; i < baseTex.Length; i++) { baseTex[i] = wall; emis[i] = new Color32(0, 0, 0, 255); }
            for (int cy = 0; cy < cells; cy++)
            {
                for (int cx = 0; cx < cells; cx++)
                {
                    bool lit = rng.NextDouble() < litRatio;
                    Color32 glass = new Color32(10, 14, 22, 255);
                    Color32 glow = new Color32(0, 0, 0, 255);
                    if (lit)
                    {
                        double kind = rng.NextDouble();
                        float k = 0.55f + (float)rng.NextDouble() * 0.45f;
                        if (kind < 0.6) glow = new Color32((byte)(255 * k), (byte)(205 * k), (byte)(130 * k), 255);       // 電球色
                        else if (kind < 0.9) glow = new Color32((byte)(200 * k), (byte)(225 * k), (byte)(255 * k), 255);  // 蛍光灯
                        else glow = new Color32((byte)(255 * k), (byte)(90 * k), (byte)(140 * k), 255);                   // ネオン
                        glass = glow;
                    }
                    for (int y = 6; y < cellPx - 6; y++)
                    {
                        for (int x = 5; x < cellPx - 5; x++)
                        {
                            int index = (cy * cellPx + y) * size + (cx * cellPx + x);
                            baseTex[index] = glass;
                            emis[index] = glow;
                        }
                    }
                }
            }
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.SetPixels32(baseTex);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            tex.Apply(true);
            emission = new Texture2D(size, size, TextureFormat.RGBA32, true);
            emission.SetPixels32(emis);
            emission.wrapMode = TextureWrapMode.Repeat;
            emission.filterMode = FilterMode.Trilinear;
            emission.anisoLevel = 4;
            emission.Apply(true);
            return tex;
        }

        // =====================================================================
        // ノイズ（テクスチャ生成用）
        // =====================================================================
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>周期 period で繰り返すなめらかなノイズ（タイル状に並べても継ぎ目が出ない）。</summary>
        static float ValueNoise(float x, float y, int period, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int x0 = ((xi % period) + period) % period, y0 = ((yi % period) + period) % period;
            int x1 = (x0 + 1) % period, y1 = (y0 + 1) % period;
            float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed), c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>u, v は 0〜1。周期的な fBm ノイズ（0〜1）。</summary>
        static float Fbm(float u, float v, int baseFreq, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int f = baseFreq;
            for (int o = 0; o < octaves; o++)
            {
                sum += ValueNoise(u * f, v * f, f, seed + o * 31) * amp;
                norm += amp;
                amp *= 0.5f;
                f *= 2;
            }
            return sum / norm;
        }

        static Texture2D MakeTex(int w, int h, Color32[] px, TextureWrapMode wrapU, TextureWrapMode wrapV, int aniso)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            tex.SetPixels32(px);
            tex.wrapModeU = wrapU;
            tex.wrapModeV = wrapV;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = aniso;
            tex.Apply(true);
            return tex;
        }

        static Color32 C32(float r, float g, float b)
        {
            return new Color32((byte)(Mathf.Clamp01(r) * 255f), (byte)(Mathf.Clamp01(g) * 255f), (byte)(Mathf.Clamp01(b) * 255f), 255);
        }

        // =====================================================================
        // 路面（高解像度版）
        // =====================================================================
        /// <summary>
        /// 路面テクスチャ。横が道路幅 width (m)、縦が 20m で繰り返す。
        /// 骨材の粒、タイヤの通り道の黒ずみ、補修跡、かすれた白線。白線はわずかに光らせる（emission）。
        /// </summary>
        /// <summary>直前に RoadTextureHQ で作った路面の法線マップ（凹凸）。</summary>
        public static Texture2D LastRoadNormal;

        /// <summary>
        /// 路面の絵。アスファルトの粒・タイヤの通り道の黒ずみと磨り減った艶・補修跡・ひび割れの補修（黒い筋）・白線のかすれ。
        /// アルファは艶（スムースネス）。凹凸は LastRoadNormal に入れる（ApplyRoadSurface で材質に付ける）。
        /// </summary>
        public static Texture2D RoadTextureHQ(float width, float[] solid, float[] dashed, int seed, out Texture2D emission)
        {
            const int w = 1024, h = 2048;
            const float tileLength = 20f, lineWidth = 0.18f;
            System.Random rng = new System.Random(seed);

            // 車線の中央 → タイヤの通り道
            List<float> lines = new List<float>(solid);
            lines.AddRange(dashed);
            lines.Sort();
            List<float> tracks = new List<float>();
            List<float> centers = new List<float>();
            for (int i = 0; i < lines.Count - 1; i++)
            {
                if (lines[i + 1] - lines[i] > 3f)
                {
                    float c = (lines[i] + lines[i + 1]) * 0.5f;
                    centers.Add(c);
                    tracks.Add(c - 0.9f);
                    tracks.Add(c + 0.9f);
                }
            }
            // 補修跡（四角いつぎはぎ。新しいものは黒く、古いものは白っぽい）
            List<Rect> patches = new List<Rect>();
            List<float> patchTone = new List<float>();
            for (int i = 0; i < 5; i++)
            {
                float pw = 0.8f + (float)rng.NextDouble() * 2.8f, pl = 1.2f + (float)rng.NextDouble() * 5f;
                patches.Add(new Rect((float)rng.NextDouble() * (width - pw), (float)rng.NextDouble() * (tileLength - pl), pw, pl));
                patchTone.Add(rng.NextDouble() < 0.5 ? -0.02f : 0.012f);
            }
            float[] height = new float[w * h];
            float[] crack = new float[w * h];
            // ひび割れの補修（黒いアスファルトの筋）：くねくね進む線
            for (int c = 0; c < 7; c++)
            {
                float cx = (float)rng.NextDouble() * w, cy = (float)rng.NextDouble() * h;
                float dir = (float)rng.NextDouble() * Mathf.PI * 2f;
                int len = 200 + rng.Next(700);
                for (int k = 0; k < len; k++)
                {
                    dir += ((float)rng.NextDouble() - 0.5f) * 0.5f;
                    cx += Mathf.Cos(dir) * 1.2f; cy += Mathf.Sin(dir) * 1.2f;
                    for (int oy = -2; oy <= 2; oy++)
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            int xx = Mathf.RoundToInt(cx) + ox, yy = (Mathf.RoundToInt(cy) + oy + h * 4) % h;
                            if (xx < 0 || xx >= w) continue;
                            float f = 1f - Mathf.Abs(ox) * 0.35f - Mathf.Abs(oy) * 0.2f;
                            if (f > crack[yy * w + xx]) crack[yy * w + xx] = f;
                        }
                }
            }

            Color32[] px = new Color32[w * h];
            Color32[] em = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float along = (float)y / h * tileLength;
                float v = (float)y / h;
                for (int x = 0; x < w; x++)
                {
                    float across = (x + 0.5f) / w * width;
                    float u = (float)x / w;
                    float big = Fbm(u, v, 4, 4, seed);
                    float g = 0.072f + 0.035f * big;
                    float grain = Hash(x, y, seed + 7);
                    float grain2 = Hash(x / 2, y / 4, seed + 13);
                    g += (grain - 0.5f) * 0.035f + (grain2 - 0.5f) * 0.02f;
                    float hgt = grain * 0.6f + grain2 * 0.4f;            // 骨材の粒の凹凸
                    if (grain > 0.982f) { g += 0.07f; hgt += 0.6f; }     // 骨材の白い粒
                    float sm = 0.16f + (grain2 - 0.5f) * 0.06f;
                    for (int t = 0; t < tracks.Count; t++)
                    {
                        float dd = Mathf.Abs(across - tracks[t]);
                        if (dd < 0.5f)
                        {
                            float k = 1f - dd / 0.5f;
                            g -= 0.022f * k;                // タイヤの通り道は黒ずむ
                            sm += 0.16f * k;                // 磨り減って少し艶が出る
                            hgt -= 0.35f * k;               // 粒が削れて平ら
                        }
                    }
                    // 車線の真ん中にオイルのしみ
                    for (int ci = 0; ci < centers.Count; ci++)
                    {
                        float dd = Mathf.Abs(across - centers[ci]);
                        if (dd < 0.35f)
                        {
                            float oil = Mathf.Clamp01(Fbm(u * 3f, v * 6f, 8, 3, seed + 31) * 1.6f - 0.75f) * (1f - dd / 0.35f);
                            g -= 0.03f * oil; sm += 0.25f * oil;
                        }
                    }
                    for (int p = 0; p < patches.Count; p++)
                    {
                        Rect r = patches[p];
                        if (r.Contains(new Vector2(across, along)))
                        {
                            g += patchTone[p];
                            sm -= 0.03f;
                            float edge = Mathf.Min(Mathf.Min(across - r.xMin, r.xMax - across), Mathf.Min(along - r.yMin, r.yMax - along));
                            if (edge < 0.04f) { g -= 0.02f; hgt -= 0.5f; }      // つぎ目の段差
                        }
                    }
                    float cr = crack[y * w + x];
                    if (cr > 0f) { g = Mathf.Lerp(g, 0.035f, cr * 0.85f); sm = Mathf.Lerp(sm, 0.45f, cr); hgt = Mathf.Lerp(hgt, 0.2f, cr); }

                    float lineAmt = 0f;
                    for (int i = 0; i < solid.Length; i++)
                        if (Mathf.Abs(across - solid[i]) < lineWidth * 0.5f) lineAmt = 1f;
                    if (along < 8f)
                        for (int i = 0; i < dashed.Length; i++)
                            if (Mathf.Abs(across - dashed[i]) < lineWidth * 0.5f) lineAmt = 1f;
                    float e = 0f;
                    if (lineAmt > 0f)
                    {
                        float wear = Fbm(u * 2f, v * 2f, 16, 3, seed + 99);
                        float k = Mathf.Clamp01(0.95f - wear * 0.5f);
                        // 白線は粒の間に塗料が残る（細かいかすれ）
                        if (grain > 0.8f) k *= 0.55f;
                        g = Mathf.Lerp(g, 0.8f, k);
                        sm = Mathf.Lerp(sm, 0.32f, k);
                        hgt = Mathf.Lerp(hgt, 1.1f, k);              // 塗料の厚み
                        e = 0.14f * k;
                    }
                    height[y * w + x] = hgt;
                    float tint = (big - 0.5f) * 0.01f;
                    px[y * w + x] = new Color32((byte)(Mathf.Clamp01(g + tint) * 255f), (byte)(Mathf.Clamp01(g) * 255f), (byte)(Mathf.Clamp01(g * 1.04f - tint) * 255f), (byte)(Mathf.Clamp01(sm) * 255f));
                    em[y * w + x] = C32(e, e, e * 0.95f);
                }
            }
            // 凹凸 → 法線（横は 1 画素 ≒ width/1024 m、縦は 1 画素 ≒ 2cm）
            Color32[] nm = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float hl = height[y * w + Mathf.Max(0, x - 1)], hr = height[y * w + Mathf.Min(w - 1, x + 1)];
                    float hd = height[((y - 1 + h) % h) * w + x], hu = height[((y + 1) % h) * w + x];
                    Vector3 n = new Vector3((hl - hr) * 0.9f, (hd - hu) * 0.9f, 1f).normalized;
                    nm[y * w + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255f), (byte)((n.y * 0.5f + 0.5f) * 255f), (byte)((n.z * 0.5f + 0.5f) * 255f), 255);
                }
            Texture2D ntex = new Texture2D(w, h, TextureFormat.RGBA32, true, true);
            ntex.SetPixels32(nm);
            ntex.wrapModeU = TextureWrapMode.Clamp; ntex.wrapModeV = TextureWrapMode.Repeat;
            ntex.filterMode = FilterMode.Trilinear; ntex.anisoLevel = 8;
            ntex.Apply(true);
            LastRoadNormal = ntex;
            emission = MakeTex(w, h, em, TextureWrapMode.Clamp, TextureWrapMode.Repeat, 8);
            return MakeTex(w, h, px, TextureWrapMode.Clamp, TextureWrapMode.Repeat, 8);
        }

        /// <summary>
        /// 下の街の地面（建物のすき間・高架の下）。1 枚 = 48m 四方。
        /// アスファルトの路地と駐車場（白線・タイヤ止め）、歩道の平板ブロック、側溝のふた、マンホール、植え込み、しみ。
        /// アルファは艶。凹凸は LastRoadNormal に入れる。
        /// </summary>
        public static Texture2D CityGroundTexture(int seed)
        {
            const int n = 1024;
            const float tile = 48f, mpp = tile / n;   // 1 画素 ≒ 4.7cm
            System.Random rng = new System.Random(seed);
            float[] height = new float[n * n];
            Color32[] px = new Color32[n * n];
            // 区画：歩道の帯（縦横）、駐車場の区画、植え込み
            float walkX = 6f + (float)rng.NextDouble() * 4f, walkZ = 30f + (float)rng.NextDouble() * 6f;
            Rect park = new Rect(14f, 4f, 22f, 18f);
            Rect green = new Rect(38f, 36f, 6f, 9f);
            List<Vector2> manholes = new List<Vector2>();
            for (int i = 0; i < 4; i++) manholes.Add(new Vector2((float)rng.NextDouble() * tile, (float)rng.NextDouble() * tile));
            for (int y = 0; y < n; y++)
            {
                float z = y * mpp, v = (float)y / n;
                for (int x = 0; x < n; x++)
                {
                    float xm = x * mpp, u = (float)x / n;
                    float big = Fbm(u, v, 6, 4, seed);
                    float grain = Hash(x, y, seed + 7), g2 = Hash(x / 2, y / 2, seed + 11);
                    // 既定：路地のアスファルト
                    float r = 0.16f + 0.05f * big + (grain - 0.5f) * 0.04f, gg = r, b = r * 1.03f;
                    float sm = 0.18f + (g2 - 0.5f) * 0.05f, hgt = grain * 0.5f + g2 * 0.3f;
                    bool walk = Mathf.Abs(xm - walkX) < 1.6f || Mathf.Abs(z - walkZ) < 1.6f;
                    if (walk)
                    {
                        // 歩道：30cm 角の平板ブロック。縁石は少し高い
                        int bx = Mathf.FloorToInt(xm / 0.3f), bz = Mathf.FloorToInt(z / 0.3f);
                        float t = 0.42f + Hash(bx, bz, seed + 21) * 0.08f + (big - 0.5f) * 0.06f;
                        bool joint = (xm % 0.3f) < 0.015f || (z % 0.3f) < 0.015f;
                        r = t * 1.02f; gg = t; b = t * 0.96f;
                        if (joint) { r *= 0.7f; gg *= 0.7f; b *= 0.7f; hgt = 0.2f; } else hgt = 0.9f;
                        bool curb = Mathf.Abs(Mathf.Abs(xm - walkX) - 1.6f) < 0.12f || Mathf.Abs(Mathf.Abs(z - walkZ) - 1.6f) < 0.12f;
                        if (curb) { r = gg = b = 0.55f; hgt = 1.4f; }
                        sm = 0.12f;
                    }
                    else if (park.Contains(new Vector2(xm, z)))
                    {
                        // 駐車場：新しめの黒いアスファルト、白線（2.5m 間隔）とタイヤ止め
                        r = gg = 0.11f + 0.03f * big + (grain - 0.5f) * 0.03f; b = r * 1.04f;
                        float lx = (xm - park.xMin) % 2.5f;
                        bool line = lx < 0.1f && (z - park.yMin) % 9f < 5f;
                        if (line) { float k = grain > 0.85f ? 0.5f : 1f; r = gg = b = Mathf.Lerp(r, 0.78f, k); hgt = 1f; sm = 0.3f; }
                        float sz = (z - park.yMin) % 9f;
                        if (sz > 0.6f && sz < 0.75f && lx > 0.7f && lx < 1.8f) { r = 0.6f; gg = 0.55f; b = 0.5f; hgt = 1.6f; }   // タイヤ止め
                        // 車の下のオイルじみ
                        if (sz > 2f && sz < 3.5f && lx > 0.6f && lx < 1.9f) { float oil = Mathf.Clamp01(Fbm(u * 4f, v * 4f, 8, 2, seed + 5) * 1.8f - 0.9f); r -= 0.04f * oil; gg -= 0.04f * oil; b -= 0.04f * oil; sm += 0.2f * oil; }
                    }
                    else if (green.Contains(new Vector2(xm, z)))
                    {
                        // 植え込み：低い木と土
                        float leaf = Fbm(u * 8f, v * 8f, 16, 3, seed + 41);
                        r = 0.08f + leaf * 0.07f; gg = 0.16f + leaf * 0.12f; b = 0.06f + leaf * 0.04f;
                        hgt = 1f + leaf * 1.5f; sm = 0.1f;
                    }
                    else
                    {
                        // 路地：補修跡としみ、側溝のふた（グレーチング）
                        float patch = Fbm(u * 2f, v * 2f, 6, 2, seed + 3);
                        if (patch > 0.62f) { r -= 0.035f; gg -= 0.035f; b -= 0.03f; }
                        float stain = Fbm(u * 3f, v * 3f, 12, 3, seed + 9);
                        if (stain > 0.66f) { r -= 0.025f; gg -= 0.02f; b -= 0.02f; sm += 0.08f; }
                        float gx = Mathf.Abs(xm - (walkX + 2.0f));
                        if (gx < 0.2f && (z % 1f) < 0.97f)
                        {
                            bool bar = (z * 20f) % 1f < 0.35f;
                            r = gg = b = bar ? 0.3f : 0.05f; hgt = bar ? 0.9f : 0f; sm = 0.5f;
                        }
                    }
                    foreach (Vector2 mh in manholes)
                    {
                        float d = Vector2.Distance(new Vector2(xm, z), mh);
                        if (d < 0.32f)
                        {
                            float ring = d > 0.28f ? 0.6f : 1f;
                            bool pat = ((Mathf.FloorToInt(xm * 25f) + Mathf.FloorToInt(z * 25f)) & 1) == 0;
                            r = gg = b = (pat ? 0.24f : 0.17f) * ring; hgt = pat ? 0.9f : 0.6f; sm = 0.55f;
                        }
                    }
                    height[y * n + x] = hgt;
                    px[y * n + x] = new Color32((byte)(Mathf.Clamp01(r) * 255f), (byte)(Mathf.Clamp01(gg) * 255f), (byte)(Mathf.Clamp01(b) * 255f), (byte)(Mathf.Clamp01(sm) * 255f));
                }
            }
            Color32[] nm = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float hl = height[y * n + (x + n - 1) % n], hr = height[y * n + (x + 1) % n];
                    float hd = height[((y + n - 1) % n) * n + x], hu = height[((y + 1) % n) * n + x];
                    Vector3 nv = new Vector3((hl - hr) * 0.8f, (hd - hu) * 0.8f, 1f).normalized;
                    nm[y * n + x] = new Color32((byte)((nv.x * 0.5f + 0.5f) * 255f), (byte)((nv.y * 0.5f + 0.5f) * 255f), (byte)((nv.z * 0.5f + 0.5f) * 255f), 255);
                }
            Texture2D ntex = new Texture2D(n, n, TextureFormat.RGBA32, true, true);
            ntex.SetPixels32(nm);
            ntex.wrapMode = TextureWrapMode.Repeat; ntex.filterMode = FilterMode.Trilinear; ntex.anisoLevel = 8;
            ntex.Apply(true);
            LastRoadNormal = ntex;
            return MakeTex(n, n, px, TextureWrapMode.Repeat, TextureWrapMode.Repeat, 8);
        }

        /// <summary>路面の材質に、艶（絵のアルファ）と凹凸を付ける。</summary>
        public static Material ApplyRoadSurface(Material m, Texture2D normal)
        {
            if (m == null) return m;
            if (m.HasProperty("_SmoothnessTextureChannel"))
            {
                m.SetFloat("_SmoothnessTextureChannel", 1f);
                m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 1f);    // 絵のアルファがそのまま艶になる
            if (normal != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            return m;
        }

        /// <summary>コンクリート（防護柵・橋脚・ビルの縁）。</summary>
        public static Texture2D ConcreteTexture(int seed, Color baseColor)
        {
            const int size = 256;
            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float n = Fbm(u, v, 4, 5, seed);
                    float stain = Fbm(u, v * 0.5f, 2, 3, seed + 5);
                    float k = 0.8f + n * 0.4f - Mathf.Max(0f, stain - 0.55f) * 0.6f + (Hash(x, y, seed) - 0.5f) * 0.06f;
                    px[y * size + x] = C32(baseColor.r * k, baseColor.g * k, baseColor.b * k);
                }
            }
            return MakeTex(size, size, px, TextureWrapMode.Repeat, TextureWrapMode.Repeat, 4);
        }

        /// <summary>遮音壁。横（u）が壁の高さ方向、縦（v）が道路方向 4m 分。2m ごとに H 形鋼の支柱。</summary>
        public static Texture2D SoundWallTexture()
        {
            const int size = 256;
            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float r = 0.07f + 0.04f * u, g = 0.15f + 0.06f * u, b = 0.17f + 0.06f * u;   // 上ほど明るい半透明パネル風
                    float n = Fbm(u, v, 4, 3, 41) * 0.03f;
                    r += n; g += n; b += n;
                    bool post = (y % 128) < 9;                         // 支柱（2m ごと）
                    bool frame = x < 6 || x > size - 7 || Mathf.Abs(x - size * 0.5f) < 2f;
                    if (post) { r = g = b = 0.22f; }
                    else if (frame) { r = g = b = 0.3f; }
                    px[y * size + x] = C32(r, g, b);
                }
            }
            return MakeTex(size, size, px, TextureWrapMode.Repeat, TextureWrapMode.Repeat, 4);
        }

        // =====================================================================
        // ビルの外壁（窓）。8×8 の窓が並ぶ。style: 0 オフィス / 1 マンション / 2 ガラス張り / 3 雑居ビル
        // =====================================================================
        public static Texture2D FacadeTexture(int seed, int style, out Texture2D emission)
        {
            const int size = 512, cells = 8, cp = size / cells;
            System.Random rng = new System.Random(seed);
            Color32[] px = new Color32[size * size];
            Color32[] em = new Color32[size * size];

            Color wall;
            if (style == 0) wall = new Color(0.2f, 0.21f, 0.23f);
            else if (style == 1) wall = new Color(0.27f, 0.24f, 0.21f);
            else if (style == 2) wall = new Color(0.05f, 0.08f, 0.12f);
            else wall = new Color(0.18f, 0.14f, 0.12f);
            float tint = (float)rng.NextDouble() * 0.06f - 0.03f;
            wall = new Color(wall.r + tint, wall.g + tint, wall.b + tint);

            // ガラス張りは、フロアごとにまとめて点灯させる
            bool[] rowLit = new bool[cells];
            for (int i = 0; i < cells; i++) rowLit[i] = rng.NextDouble() < 0.45;

            for (int cy = 0; cy < cells; cy++)
            {
                for (int cx = 0; cx < cells; cx++)
                {
                    bool lit;
                    if (style == 2) lit = rowLit[cy] && rng.NextDouble() < 0.85;
                    else if (style == 3) lit = rng.NextDouble() < 0.3;
                    else lit = rng.NextDouble() < (style == 0 ? 0.42 : 0.38);
                    float k = 0.55f + (float)rng.NextDouble() * 0.45f;
                    Color light;
                    double kind = rng.NextDouble();
                    if (style == 0 || style == 2) light = kind < 0.75 ? new Color(0.78f, 0.88f, 1f) : new Color(1f, 0.86f, 0.62f);   // 蛍光灯が多い
                    else if (style == 1) light = kind < 0.8 ? new Color(1f, 0.78f, 0.48f) : new Color(0.85f, 0.92f, 1f);              // 電球色が多い
                    else light = kind < 0.6 ? new Color(1f, 0.75f, 0.45f) : kind < 0.8 ? new Color(1f, 0.35f, 0.55f) : new Color(0.4f, 0.9f, 1f);
                    light *= k;
                    bool blinds = rng.NextDouble() < 0.3;
                    bool curtain = style == 1 && rng.NextDouble() < 0.35;
                    Color curtainCol = new Color(0.9f, 0.7f, 0.5f) * (0.5f + (float)rng.NextDouble() * 0.4f);

                    // 窓の範囲（セル内のピクセル）
                    int wx0, wx1, wy0, wy1;
                    if (style == 0) { wx0 = 4; wx1 = cp - 4; wy0 = 12; wy1 = cp - 6; }
                    else if (style == 1) { wx0 = 9; wx1 = cp - 9; wy0 = 16; wy1 = cp - 8; }
                    else if (style == 2) { wx0 = 1; wx1 = cp - 1; wy0 = 9; wy1 = cp - 1; }
                    else { wx0 = 12; wx1 = cp - 12; wy0 = 14; wy1 = cp - 10; }

                    for (int y = 0; y < cp; y++)
                    {
                        for (int x = 0; x < cp; x++)
                        {
                            int idx = (cy * cp + y) * size + (cx * cp + x);
                            float n = (Hash(cx * cp + x, cy * cp + y, seed) - 0.5f) * 0.03f;
                            Color c = new Color(wall.r + n, wall.g + n, wall.b + n);
                            Color e = Color.black;
                            bool inWindow = x >= wx0 && x < wx1 && y >= wy0 && y < wy1;
                            if (style == 1 && y < 12)
                            {
                                // ベランダの手すり
                                c = (x % 6 < 2 || y > 9) ? new Color(0.36f, 0.35f, 0.33f) : new Color(wall.r * 0.6f, wall.g * 0.6f, wall.b * 0.6f);
                            }
                            if (inWindow)
                            {
                                float fy = (float)(y - wy0) / (wy1 - wy0);
                                bool mullion = (style == 0 && Mathf.Abs(x - cp / 2) < 1.5f) || (style == 2 && (x % 32 < 1));
                                if (mullion)
                                {
                                    c = style == 2 ? new Color(0.12f, 0.14f, 0.16f) : new Color(0.32f, 0.33f, 0.35f);
                                }
                                else if (lit)
                                {
                                    Color room = light * (0.75f + 0.35f * fy);           // 天井の照明側が明るい
                                    if (blinds && (y % 4) == 0) room *= 0.55f;
                                    if (curtain && (x < wx0 + 8 || x > wx1 - 9)) room = curtainCol * k;
                                    c = room;
                                    e = room;
                                }
                                else
                                {
                                    float r = 0.04f + 0.03f * fy;
                                    c = style == 2 ? new Color(0.06f + 0.05f * fy, 0.1f + 0.06f * fy, 0.16f + 0.08f * fy) : new Color(r, r * 1.1f, r * 1.4f);
                                }
                            }
                            px[idx] = C32(c.r, c.g, c.b);
                            em[idx] = C32(e.r, e.g, e.b);
                        }
                    }
                }
            }
            emission = MakeTex(size, size, em, TextureWrapMode.Repeat, TextureWrapMode.Repeat, 4);
            return MakeTex(size, size, px, TextureWrapMode.Repeat, TextureWrapMode.Repeat, 4);
        }

        /// <summary>1階の店舗。横に4区画（1区画 6m）：コンビニ / 飲食店 / シャッター / ビルの玄関。</summary>
        public static Texture2D ShopTexture(int seed, out Texture2D emission)
        {
            const int w = 512, h = 128, bay = w / 4;
            System.Random rng = new System.Random(seed);
            Color32[] px = new Color32[w * h];
            Color32[] em = new Color32[w * h];
            Color[] signCols = { new Color(0.1f, 0.6f, 0.3f), new Color(0.9f, 0.3f, 0.1f), new Color(0.2f, 0.4f, 0.9f), new Color(0.9f, 0.75f, 0.2f) };
            for (int i = 0; i < 4; i++)
            {
                int type = i;
                Color sign = signCols[rng.Next(signCols.Length)];
                for (int y = 0; y < h; y++)
                {
                    float fy = (float)y / h;
                    for (int x = 0; x < bay; x++)
                    {
                        int idx = y * w + i * bay + x;
                        Color c = new Color(0.12f, 0.12f, 0.13f);
                        Color e = Color.black;
                        bool pillar = x < 6 || x >= bay - 6;
                        bool signBand = fy > 0.78f && fy < 0.95f;
                        if (pillar || fy >= 0.95f)
                        {
                            c = new Color(0.2f, 0.2f, 0.21f);
                        }
                        else if (signBand)
                        {
                            if (type == 2) c = new Color(0.25f, 0.25f, 0.26f);
                            else
                            {
                                bool stripe = type == 0 && (fy < 0.82f || fy > 0.91f);
                                c = stripe ? new Color(0.95f, 0.95f, 0.95f) : sign;
                                e = c * 0.9f;
                            }
                        }
                        else if (fy < 0.06f)
                        {
                            c = new Color(0.16f, 0.16f, 0.17f);              // 足元
                        }
                        else
                        {
                            switch (type)
                            {
                                case 0: // コンビニ：明るい店内と棚
                                    c = new Color(0.95f, 0.97f, 1f) * (0.85f + 0.15f * fy);
                                    if (fy < 0.5f && (x / 10) % 2 == 0 && fy > 0.15f) c = new Color(0.55f, 0.5f, 0.45f);
                                    if (x % 40 < 2) c = new Color(0.3f, 0.3f, 0.32f);
                                    e = c;
                                    break;
                                case 1: // 飲食店：暖色の灯りとのれん
                                    c = new Color(1f, 0.7f, 0.4f) * (0.6f + 0.3f * fy);
                                    if (fy > 0.58f && fy < 0.75f && x > 30 && x < 98) c = (x % 12 < 10) ? new Color(0.15f, 0.12f, 0.35f) : new Color(1f, 0.7f, 0.4f) * 0.7f;
                                    if (x % 32 < 2) c = new Color(0.25f, 0.18f, 0.12f);
                                    e = c;
                                    break;
                                case 2: // シャッター（閉店）
                                    float rib = (y % 4 < 1) ? 0.22f : 0.3f;
                                    c = new Color(rib, rib, rib + 0.01f);
                                    break;
                                default: // ビルの玄関：落ち着いた照明
                                    c = new Color(0.55f, 0.5f, 0.42f) * (0.5f + 0.4f * fy);
                                    if (x > 40 && x < 88 && fy < 0.7f) c = new Color(0.85f, 0.8f, 0.7f);
                                    e = c * 0.8f;
                                    break;
                            }
                        }
                        px[idx] = C32(c.r, c.g, c.b);
                        em[idx] = C32(e.r, e.g, e.b);
                    }
                }
            }
            emission = MakeTex(w, h, em, TextureWrapMode.Repeat, TextureWrapMode.Clamp, 4);
            return MakeTex(w, h, px, TextureWrapMode.Repeat, TextureWrapMode.Clamp, 4);
        }

        // =====================================================================
        // 道路に沿って小さな箱をたくさん並べる（1つのメッシュにまとめる）
        // =====================================================================
        public struct PathBox
        {
            public float s, lateral, y;
            public Vector3 size;
            public PathBox(float s, float lateral, float y, Vector3 size) { this.s = s; this.lateral = lateral; this.y = y; this.size = size; }
        }

        public static void BoxesAlong(string name, Transform parent, RoadPath path, List<PathBox> boxes, Material mat)
        {
            const int perChunk = 400;
            for (int start = 0; start < boxes.Count; start += perChunk)
            {
                int end = Mathf.Min(boxes.Count, start + perChunk);
                List<Vector3> v = new List<Vector3>();
                List<int> t = new List<int>();
                for (int i = start; i < end; i++)
                {
                    PathBox b = boxes[i];
                    Vector3 pos, tan, right;
                    path.Sample(b.s, out pos, out tan, out right);
                    Vector3 c = pos + right * b.lateral + Vector3.up * (b.y + b.size.y * 0.5f);
                    Vector3 ax = right * (b.size.x * 0.5f), ay = Vector3.up * (b.size.y * 0.5f), az = tan * (b.size.z * 0.5f);
                    int k = v.Count;
                    for (int n = 0; n < 8; n++)
                        v.Add(c + ((n & 1) == 0 ? -ax : ax) + ((n & 2) == 0 ? -ay : ay) + ((n & 4) == 0 ? -az : az));
                    int[] q =
                    {
                        0, 2, 3, 1,  4, 5, 7, 6,  0, 1, 5, 4,  2, 6, 7, 3,  0, 4, 6, 2,  1, 3, 7, 5
                    };
                    for (int f = 0; f < 6; f++)
                    {
                        int a = k + q[f * 4], bb = k + q[f * 4 + 1], cc = k + q[f * 4 + 2], d = k + q[f * 4 + 3];
                        t.Add(a); t.Add(bb); t.Add(cc);
                        t.Add(a); t.Add(cc); t.Add(d);
                    }
                }
                Mesh mesh = new Mesh();
                mesh.name = name;
                mesh.SetVertices(v);
                mesh.SetTriangles(t, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                MakeObject(name, parent, mesh, mat, false);
            }
        }

        /// <summary>
        /// 夜の街の映り込み用キューブマップ。メッキパーツが真っ黒にならないよう、
        /// 地平線近くに街明かりの帯と光の粒を置く。
        /// </summary>
        public static Cubemap NightReflection()
        {
            const int size = 64;
            Cubemap cube = new Cubemap(size, TextureFormat.RGBAHalf, true);
            System.Random rng = new System.Random(11);
            CubemapFace[] faces =
            {
                CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY,
                CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ
            };
            foreach (CubemapFace face in faces)
            {
                Color[] px = new Color[size * size];
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) / size * 2f - 1f;
                        float v = (y + 0.5f) / size * 2f - 1f;
                        Vector3 dir;
                        switch (face)
                        {
                            case CubemapFace.PositiveX: dir = new Vector3(1f, -v, -u); break;
                            case CubemapFace.NegativeX: dir = new Vector3(-1f, -v, u); break;
                            case CubemapFace.PositiveY: dir = new Vector3(u, 1f, v); break;
                            case CubemapFace.NegativeY: dir = new Vector3(u, -1f, -v); break;
                            case CubemapFace.PositiveZ: dir = new Vector3(u, -v, 1f); break;
                            default: dir = new Vector3(-u, -v, -1f); break;
                        }
                        dir.Normalize();
                        float elev = dir.y;
                        Color c;
                        if (elev < -0.05f)
                        {
                            c = new Color(0.03f, 0.03f, 0.035f);                      // 路面
                        }
                        else
                        {
                            float band = Mathf.Exp(-Mathf.Pow((elev - 0.08f) / 0.16f, 2f)); // 街明かりの帯
                            c = new Color(0.03f, 0.04f, 0.09f) + new Color(0.9f, 0.6f, 0.35f) * band * 0.55f;
                            if (elev < 0.45f && rng.NextDouble() < 0.06)
                            {
                                float k = 1.5f + (float)rng.NextDouble() * 5f;
                                c += new Color(1f, 0.85f, 0.6f) * k;                   // 窓や街灯の粒
                            }
                            if (elev > 0.75f) c += new Color(0.9f, 0.9f, 1f) * 0.6f;   // 真上の照明灯
                        }
                        px[y * size + x] = c;
                    }
                }
                cube.SetPixels(px, face);
            }
            cube.Apply(true);
            return cube;
        }
    }
}
