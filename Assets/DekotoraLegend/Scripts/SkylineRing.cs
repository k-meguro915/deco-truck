using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 遠景の街並み。カメラを囲む大きな筒の内側に、ビルのシルエットと窓明かりを描いて
    /// 地平線まで街が続いているように見せる。筒はカメラの水平位置に付いていく。
    /// 空の部分は透明にして本物の空を見せ、ビルの色と窓明かりは時間帯（昼の明るさ）に合わせる。
    /// </summary>
    public class SkylineRing : MonoBehaviour
    {
        const float Radius = 680f;
        const float Bottom = -20f, Top = 260f;
        const int Segments = 64;
        const float Repeats = 5f;

        Material mat;

        public static SkylineRing Create(Transform parent, Color skyColor)
        {
            GameObject go = new GameObject("SkylineRing");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = BuildMesh();
            Texture2D emission;
            Texture2D tex = BuildTexture(skyColor, out emission);
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            Material m = Prim.MatTex(tex, Color.white, 3.5f, 0f, 0f, emission);
            // 空の部分（透明）を切り抜いて、本物の空（スカイボックス）を見せる
            if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", 1f);
            if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            SkylineRing ring = go.AddComponent<SkylineRing>();
            ring.mat = m;
            ring.ApplyEnvironment(SceneEnvironment.Active != null ? SceneEnvironment.Active.Current : null);
            return ring;
        }

        SceneEnvironment subscribed;

        void OnEnable() { Subscribe(); }
        void OnDisable()
        {
            if (subscribed != null) subscribed.Changed -= ApplyEnvironment;
            subscribed = null;
        }

        void Subscribe()
        {
            SceneEnvironment env = SceneEnvironment.Active;
            if (env == null || env == subscribed) return;
            if (subscribed != null) subscribed.Changed -= ApplyEnvironment;
            subscribed = env;
            subscribed.Changed += ApplyEnvironment;
            ApplyEnvironment(subscribed.Current);
        }

        /// <summary>時間帯に合わせる：昼は霞んだ青灰色のビルで窓明かりなし、夜は暗いシルエットに窓明かり。</summary>
        void ApplyEnvironment(EnvironmentPreset preset)
        {
            if (mat == null) return;
            float day = preset != null ? Mathf.Clamp01(preset.daylight) : 0f;
            Color night = new Color(0.16f, 0.17f, 0.22f);
            Color noon = new Color(0.95f, 1f, 1.08f);
            mat.color = Color.Lerp(night, noon, day);
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", Color.white * (3.5f * (1f - day) + 0.05f));
        }

        static Mesh BuildMesh()
        {
            List<Vector3> v = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<int> t = new List<int>();
            for (int i = 0; i <= Segments; i++)
            {
                float a = Mathf.PI * 2f * i / Segments;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Radius;
                float u = (float)i / Segments * Repeats;
                v.Add(dir + Vector3.up * Bottom); uv.Add(new Vector2(u, 0f));
                v.Add(dir + Vector3.up * Top); uv.Add(new Vector2(u, 1f));
            }
            for (int i = 0; i < Segments; i++)
            {
                int k = i * 2;
                // 内側から見える向き
                t.Add(k); t.Add(k + 2); t.Add(k + 1);
                t.Add(k + 1); t.Add(k + 2); t.Add(k + 3);
            }
            Mesh m = new Mesh();
            m.name = "SkylineRing";
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.bounds = new Bounds(Vector3.zero, Vector3.one * Radius * 3f);
            return m;
        }

        static Texture2D BuildTexture(Color sky, out Texture2D emission)
        {
            const int w = 2048, h = 512;
            System.Random rng = new System.Random(808);
            float[] heights = new float[w];
            int x = 0;
            while (x < w)
            {
                int bw = 12 + rng.Next(40);
                float bh = 0.12f + (float)rng.NextDouble() * 0.35f;
                if (rng.NextDouble() < 0.12) bh += 0.2f + (float)rng.NextDouble() * 0.25f;   // ときどき高層ビル
                for (int i = 0; i < bw && x < w; i++, x++) heights[x] = bh;
            }
            Color32[] px = new Color32[w * h];
            Color32[] em = new Color32[w * h];
            // 空の部分は透明（切り抜き）。時間帯が変わっても本物の空が見える
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 black = new Color32(0, 0, 0, 255);
            for (int yy = 0; yy < h; yy++)
            {
                float fy = (float)yy / h;
                for (int xx = 0; xx < w; xx++)
                {
                    int idx = yy * w + xx;
                    if (fy > heights[xx])
                    {
                        px[idx] = clear;
                        em[idx] = clear;
                        continue;
                    }
                    // ビル：中間の青灰色（時間帯の色はマテリアル側で掛ける）に小さな窓明かり
                    px[idx] = new Color32(96, 106, 124, 255);
                    em[idx] = black;
                    bool windowCell = (xx % 4) < 2 && (yy % 6) < 3;
                    if (windowCell)
                    {
                        int cx = xx / 4, cy = yy / 6;
                        uint hsh = (uint)(cx * 73856093 ^ cy * 19349663 ^ 0x5bd1e995);
                        hsh ^= hsh >> 13; hsh *= 0x5bd1e995; hsh ^= hsh >> 15;
                        float r = (hsh & 0xFFFF) / 65535f;
                        if (r < 0.28f)
                        {
                            Color32 c = r < 0.2f ? new Color32(255, 200, 130, 255) : r < 0.26f ? new Color32(190, 215, 255, 255) : new Color32(255, 90, 140, 255);
                            float k = 0.35f + ((hsh >> 16) & 0xFF) / 255f * 0.65f;
                            c = new Color32((byte)(c.r * k), (byte)(c.g * k), (byte)(c.b * k), 255);
                            px[idx] = c;
                            em[idx] = c;
                        }
                    }
                    // 屋上の赤い航空障害灯
                    if (heights[xx] > 0.5f && Mathf.Abs(fy - heights[xx]) < 0.006f && xx % 23 == 0)
                    {
                        px[idx] = new Color32(255, 30, 20, 255);
                        em[idx] = new Color32(255, 30, 20, 255);
                    }
                }
            }
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            tex.SetPixels32(px);
            tex.wrapModeU = TextureWrapMode.Repeat;
            tex.wrapModeV = TextureWrapMode.Clamp;
            tex.Apply(true);
            emission = new Texture2D(w, h, TextureFormat.RGBA32, true);
            emission.SetPixels32(em);
            emission.wrapModeU = TextureWrapMode.Repeat;
            emission.wrapModeV = TextureWrapMode.Clamp;
            emission.Apply(true);
            return tex;
        }

        void LateUpdate()
        {
            if (subscribed == null) Subscribe();
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 p = cam.transform.position;
            transform.position = new Vector3(p.x, 0f, p.z);
        }
    }
}
