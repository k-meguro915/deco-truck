using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 雨の夜。降る雨（カメラのまわりだけ）、フロントガラスの雨粒とワイパー、雨音、濡れて光る路面、
    /// 滑りやすいタイヤ、少し深い霧。SetRain(true/false) で切り替える。
    /// </summary>
    public class RainFX : MonoBehaviour
    {
        TruckController truck;
        Camera cam;
        ParticleSystem rain;
        GameObject glass;
        Material glassMat;
        AudioSource rainSrc;
        float baseFogStart, baseFogEnd;
        Color baseAmbient;
        bool saved;

        public bool Raining { get; private set; }

        // 雨の強さ（0〜1）。1 が以前の土砂降り。ふだんは「しとしと〜普通の雨」くらい
        public const float Strength = 0.4f;

        public static RainFX Attach(GameObject host, TruckController truck, Camera cam)
        {
            RainFX r = host.AddComponent<RainFX>();
            r.truck = truck;
            r.cam = cam;
            r.Build();
            r.SetRain(false);
            return r;
        }

        void Build()
        {
            // ---- 降る雨：カメラの上の箱から、細長い光のすじを落とす ----
            GameObject go = new GameObject("Rain");
            go.transform.SetParent(transform, false);
            rain = go.AddComponent<ParticleSystem>();
            rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = rain.main;
            main.loop = true;
            main.startLifetime = 1.1f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.022f);
            main.startColor = new Color(0.75f, 0.8f, 0.9f, 0.22f);
            main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var vel = rain.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-1.2f, -0.6f);
            vel.y = new ParticleSystem.MinMaxCurve(-24f, -20f);
            vel.z = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            var em = rain.emission; em.rateOverTime = 7000f * Strength;
            var sh = rain.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(46f, 1f, 46f);
            ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.velocityScale = 0.045f;
            pr.lengthScale = 1f;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            Shader add = Shader.Find("Dekotora/ParticleAdd");
            if (add != null)
            {
                Material m = new Material(add);
                m.SetFloat("_Intensity", 1.0f);
                pr.sharedMaterial = m;
            }

            // ---- フロントガラスの雨粒とワイパー（ガラスのすぐ内側に貼る板）----
            Shader gs = Shader.Find("Dekotora/RainGlass");
            if (gs != null)
            {
                glass = new GameObject("RainGlass");
                glass.transform.SetParent(truck.transform, false);
                glass.layer = truck.gameObject.layer;
                MeshFilter mf = glass.AddComponent<MeshFilter>();
                MeshRenderer mr = glass.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                glassMat = new Material(gs);
                glassMat.SetVector("_GlassSize", new Vector4(2.16f, 0.92f, 0f, 0f));
                glassMat.SetFloat("_Rain", 0.45f);          // ガラスの雨粒を薄く
                glassMat.SetFloat("_WiperPeriod", 2.4f);    // 普通の雨なのでワイパーはゆっくり
                mr.sharedMaterial = glassMat;
                mf.sharedMesh = WindshieldMesh();
            }

            // ---- 雨音（さーっという雑音をくり返す）----
            rainSrc = gameObject.AddComponent<AudioSource>();
            rainSrc.clip = MakeRainClip();
            rainSrc.loop = true;
            rainSrc.playOnAwake = false;
            rainSrc.spatialBlend = 0f;
            rainSrc.volume = 0.32f;
        }

        /// <summary>フロントガラス（make_cabin.py の WS_*）の形の板。外板の傾きに合わせ、ガラスの 3cm 内側。</summary>
        static Mesh WindshieldMesh()
        {
            const float x = 1.08f, y0 = 2.04f, y1 = 2.96f;
            const int ny = 6;
            Vector3[] v = new Vector3[(ny + 1) * 2];
            Vector2[] uv = new Vector2[v.Length];
            for (int j = 0; j <= ny; j++)
            {
                float t = j / (float)ny;
                float y = Mathf.Lerp(y0, y1, t);
                float z = 5.03f - (y - 1.95f) * (0.17f / 1.1f) - 0.032f;
                v[j * 2] = new Vector3(-x, y, z);
                v[j * 2 + 1] = new Vector3(x, y, z);
                uv[j * 2] = new Vector2(0f, t);
                uv[j * 2 + 1] = new Vector2(1f, t);
            }
            int[] tri = new int[ny * 6];
            for (int j = 0; j < ny; j++)
            {
                int a = j * 2;
                tri[j * 6 + 0] = a; tri[j * 6 + 1] = a + 2; tri[j * 6 + 2] = a + 1;
                tri[j * 6 + 3] = a + 1; tri[j * 6 + 4] = a + 2; tri[j * 6 + 5] = a + 3;
            }
            Mesh m = new Mesh { name = "RainGlass" };
            m.vertices = v;
            m.uv = uv;
            m.triangles = tri;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>時間帯などで霧・明るさの元の値が変わったとき、覚え直す。</summary>
        public void Rebase()
        {
            if (saved && Raining)
            {
                // いったん元へ戻してから覚え直す
                RenderSettings.ambientLight = baseAmbient;
            }
            saved = false;
        }

        public void SetRain(bool on)
        {
            if (!saved)
            {
                saved = true;
                baseFogStart = RenderSettings.fogStartDistance;
                baseFogEnd = RenderSettings.fogEndDistance;
                baseAmbient = RenderSettings.ambientLight;
            }
            Raining = on;
            if (on) { if (!rain.isPlaying) rain.Play(); }
            else rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (glass != null) glass.SetActive(on);
            if (on) { if (!rainSrc.isPlaying) rainSrc.Play(); }
            else rainSrc.Stop();
            RenderSettings.fogStartDistance = on ? baseFogStart * 0.75f : baseFogStart;
            RenderSettings.fogEndDistance = on ? baseFogEnd * 0.82f : baseFogEnd;
            RenderSettings.ambientLight = on ? baseAmbient * 0.85f : baseAmbient;
            NightVisuals.SetWetness(on ? 1f : 0f);
            truck.SetGrip(on ? Tuning.RainGrip : 1f);
        }

        void LateUpdate()
        {
            if (!Raining) return;
            if (cam != null)
            {
                // 雨はカメラの少し前・上から降らせる（遠くまで降らせると重いので）
                Vector3 p = cam.transform.position + Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized * 10f + Vector3.up * 14f;
                rain.transform.position = p;
            }
            if (glassMat != null) glassMat.SetFloat("_RainTime", Time.time);
            // 車内では雨音が少しこもる
            bool cabin = cam != null && truck != null && (cam.transform.position - truck.transform.TransformPoint(TruckController.CabEye)).sqrMagnitude < 1f;
            rainSrc.volume = Mathf.MoveTowards(rainSrc.volume, cabin ? 0.14f : 0.24f, Time.deltaTime);
        }

        static AudioClip MakeRainClip()
        {
            const int rate = 44100;
            int n = rate * 2;
            float[] d = new float[n];
            System.Random rnd = new System.Random(3);
            float lp1 = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
                lp1 += (noise - lp1) * 0.6f;
                lp2 += (lp1 - lp2) * 0.08f;
                float patter = rnd.NextDouble() < 0.002 ? (float)(rnd.NextDouble() * 0.6) : 0f;   // ぱらぱらと当たる粒
                d[i] = Mathf.Clamp((lp1 - lp2) * 0.7f + lp2 * 0.5f + patter, -1f, 1f);
            }
            int fade = 4000;
            for (int i = 0; i < fade; i++)
            {
                float a = i / (float)fade;
                d[i] = d[i] * a + d[n - fade + i] * (1f - a);
            }
            float[] o = new float[n - fade];
            System.Array.Copy(d, o, o.Length);
            AudioClip c = AudioClip.Create("Rain", o.Length, 1, rate, false);
            c.SetData(o, 0);
            return c;
        }
    }
}
