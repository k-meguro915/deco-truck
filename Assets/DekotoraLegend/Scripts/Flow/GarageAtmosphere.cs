using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 車庫の空気感（エディターのメニューで車庫のシーンに置く：GarageDecorBuilder。ゲーム中には作らない）。
    ///   ・照明の下の光の筋（ほこりに光が当たって見える柱。シェーダー Dekotora/LightShaft）
    ///   ・照明の中をゆっくり漂うほこり（パーティクル）
    ///   ・今夜の天気：雨・雨上がりなら、前庭に水たまり（外灯と街灯が映る）。雨なら雨音
    ///     水たまりと雨音はシーンに置いておき、ゲーム中は GarageWeatherFX が出す・鳴らす（外に降る雨・雪もそちらで作る）
    /// 照明器具の位置は GarageLighting と同じ。
    /// </summary>
    public static class GarageAtmosphere
    {
        static readonly float[] FixtureX = GarageLighting.FixtureX;
        static readonly float[] FixtureZ = GarageLighting.FixtureZ;
        const float FixtureY = GarageLighting.FixtureY - 0.1f;
        static readonly Color Air = new Color(1f, 0.96f, 0.9f);

        public static void Build(Transform parent, AudioClip rainClip)
        {
            Transform root = new GameObject("GarageAtmosphere").transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            Shafts(root);
            Dust(root);
            GarageWeatherFX fx = root.gameObject.AddComponent<GarageWeatherFX>();
            fx.puddles = Puddles(root);
            fx.rain = RainSound(root, rainClip);
        }

        // ---------------------------------------------------------------------
        /// <summary>照明器具の下に、上がせまく下が広い楕円の筒（円すい台）を置く。全部を 1 つのメッシュにまとめる。</summary>
        static void Shafts(Transform root)
        {
            Shader sh = Shader.Find("Dekotora/LightShaft");
            if (sh == null) return;
            const int seg = 20;
            const float h = FixtureY - 0.2f;                   // 床の少し上まで
            Vector2 top = new Vector2(0.22f, 1.5f), bot = new Vector2(1.3f, 2.3f);   // 半径（x・z）
            int n = FixtureX.Length * FixtureZ.Length;
            Vector3[] v = new Vector3[n * (seg + 1) * 2];
            Vector3[] nm = new Vector3[v.Length];
            Vector2[] uv = new Vector2[v.Length];
            int[] tri = new int[n * seg * 6];
            int vi = 0, ti = 0;
            foreach (float fx in FixtureX)
                foreach (float fz in FixtureZ)
                {
                    int b = vi;
                    for (int s = 0; s <= seg; s++)
                    {
                        float a = s * Mathf.PI * 2f / seg;
                        float c = Mathf.Cos(a), sn = Mathf.Sin(a);
                        Vector3 pt = new Vector3(fx + c * top.x, FixtureY, fz + sn * top.y);
                        Vector3 pb = new Vector3(fx + c * bot.x, FixtureY - h, fz + sn * bot.y);
                        // 楕円の外向きの法線（縦の傾きも入れる）
                        Vector3 side = new Vector3(c / bot.x, 0f, sn / bot.y).normalized;
                        Vector3 slope = pb - pt;
                        Vector3 tangent = new Vector3(-sn * bot.x, 0f, c * bot.y);
                        Vector3 normal = Vector3.Cross(tangent, slope).normalized;
                        if (Vector3.Dot(normal, side) < 0f) normal = -normal;
                        v[vi] = pt; nm[vi] = normal; uv[vi] = new Vector2(s / (float)seg, 0f); vi++;
                        v[vi] = pb; nm[vi] = normal; uv[vi] = new Vector2(s / (float)seg, 1f); vi++;
                    }
                    for (int s = 0; s < seg; s++)
                    {
                        int i0 = b + s * 2;
                        tri[ti++] = i0; tri[ti++] = i0 + 2; tri[ti++] = i0 + 1;
                        tri[ti++] = i0 + 1; tri[ti++] = i0 + 2; tri[ti++] = i0 + 3;
                    }
                }
            Mesh mesh = new Mesh { name = "GarageShafts" };
            mesh.vertices = v;
            mesh.normals = nm;
            mesh.uv = uv;
            mesh.triangles = tri;
            mesh.RecalculateBounds();

            GameObject go = new GameObject("GarageShafts");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            Material m = new Material(sh);
            m.SetColor("_Color", Air);
            m.SetFloat("_Intensity", 0.09f);
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>照明の中をゆっくり漂うほこり。小さい光の粒が、ふわふわ上下する。</summary>
        static void Dust(Transform root)
        {
            Shader sh = Shader.Find("Dekotora/ParticleAdd");
            if (sh == null) return;
            GameObject go = new GameObject("GarageDust");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, 2.5f, -0.4f);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 10f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 16f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.035f);
            main.startColor = new Color(Air.r, Air.g, Air.b, 0.5f);
            main.maxParticles = 120;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true;

            var em = ps.emission;
            em.rateOverTime = 9f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(6.4f, 4.4f, 12.6f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.025f, 0.015f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.06f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.05f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
            Material m = new Material(sh);
            m.SetFloat("_Intensity", 1.6f);
            pr.sharedMaterial = m;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            pr.minParticleSize = 0.0008f;   // 遠くの粒は点のまま（大きくしない）
            pr.maxParticleSize = 0.003f;    // カメラのすぐ前の粒が雪のように大きく見えないように

            main.playOnAwake = true;
        }

        /// <summary>前庭の水たまりと、口の内側にトラックが落とした水。外灯と街灯が映る。</summary>
        static GameObject Puddles(Transform parent)
        {
            Transform root = new GameObject("GarageWet").transform;
            root.SetParent(parent, false);
            Texture2D mask = PuddleMask();
            Material m = Prim.MatGlass(new Color(0.03f, 0.032f, 0.035f, 0.85f), 0.96f);
            m.mainTexture = mask;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            Vector4[] spots =
            {
                new Vector4(-1.8f, 8.0f, 3.2f, 2.2f),    // x, z, 幅, 奥行き
                new Vector4(2.2f, 10.3f, 4.2f, 2.6f),
                new Vector4(-0.4f, 13.4f, 5.5f, 3.2f),
                new Vector4(-4.6f, 11.6f, 2.6f, 1.8f),
                new Vector4(5.8f, 8.8f, 2.6f, 1.6f),
                new Vector4(8.5f, 16.5f, 6f, 3.5f),
                new Vector4(0.6f, 5.6f, 1.8f, 1.1f),
            };
            for (int i = 0; i < spots.Length; i++)
            {
                Vector4 s = spots[i];
                GameObject q = Prim.Quad("GPuddle", root, new Vector3(s.x, 0.012f + i * 0.001f, s.y), Quaternion.Euler(90f, i * 37f, 0f), s.z, s.w, m);
                Renderer r = q.GetComponent<Renderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            root.gameObject.SetActive(false);   // 雨・雨上がりの夜だけ GarageWeatherFX が出す
            return root.gameObject;
        }

        /// <summary>水たまりの形（a が濃さ）。まわりがにじんで、ところどころ切れた形。</summary>
        static Texture2D PuddleMask()
        {
            const int N = 256;
            Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, true);
            t.name = "GaragePuddle";
            t.wrapMode = TextureWrapMode.Clamp;
            Color32[] px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (float)x / N * 2f - 1f, v = (float)y / N * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float n = Mathf.PerlinNoise(x * 0.025f + 3.1f, y * 0.025f + 7.7f) * 0.7f + Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.3f;
                    float k = Mathf.Clamp01((n - r * 0.75f - 0.05f) * 6f);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(k * 255f));
                }
            t.SetPixels32(px);
            t.Apply(true, Application.isPlaying);   // エディターではアセットに保存するので読める形のまま
            return t;
        }

        /// <summary>雨の音（シャッターが開いているので、外の雨がそのまま聞こえる。少しだけこもらせる）。</summary>
        static AudioSource RainSound(Transform root, AudioClip clip)
        {
            GameObject go = new GameObject("GarageRain");
            go.transform.SetParent(root, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;            // 雨の夜だけ GarageWeatherFX が鳴らす
            src.spatialBlend = 0f;
            src.volume = 0.28f;
            AudioLowPassFilter lp = go.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = 4200f;
            return src;
        }
    }
}
