using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 雨の夜。降る雨（カメラのまわりだけ）、フロントガラスの雨粒とワイパー、雨音、濡れて光る路面、
    /// 滑りやすいタイヤ。SetWeather（晴れ・雨・雨上がり・霧・雪）で切り替える。雪は白い粒がゆっくり舞い、ガラスの雨粒と雨音は無い。
    /// 霧・まわりの明るさ・路面の濡れは、シーンの SceneEnvironment の Weather に渡す（環境プリセットの値に重ねるので、かける順番に左右されない）。
    /// </summary>
    public class RainFX : MonoBehaviour
    {
        TruckController truck;
        Camera cam;
        ParticleSystem rain;
        GameObject glass;
        Material glassMat;
        AudioSource rainSrc;

        /// <summary>雨か雪が降っているか。</summary>
        public bool Raining { get; private set; }
        /// <summary>今の天気。</summary>
        public WeatherKind Kind { get; private set; }
        bool snowMode;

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
                mf.sharedMesh = WindshieldMesh(truck.GetComponent<TruckController>() != null && truck.GetComponent<TruckController>().Is4t);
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
        static Mesh WindshieldMesh(bool is4t)
        {
            float x = is4t ? 0.86f : 1.08f, y0 = is4t ? 1.51f : 2.04f, y1 = is4t ? 2.19f : 2.96f;
            const int ny = 6;
            Vector3[] v = new Vector3[(ny + 1) * 2];
            Vector2[] uv = new Vector2[v.Length];
            for (int j = 0; j <= ny; j++)
            {
                float t = j / (float)ny;
                float y = Mathf.Lerp(y0, y1, t);
                float z = is4t ? Mathf.Lerp(3.86f, 3.56f, t) : 5.03f - (y - 1.95f) * (0.17f / 1.1f) - 0.032f;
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

        /// <summary>雨か晴れにする（前の呼び方。SetWeather を使う）。</summary>
        public void SetRain(bool on) { SetWeather(on ? WeatherKind.Rain : WeatherKind.Clear); }

        public void SetWeather(WeatherKind kind)
        {
            Kind = kind;
            WeatherLook look = Weather.Look(kind);
            bool falls = look.precipitation > 0f;
            bool wetFall = falls && !look.snow;
            Raining = falls;
            if (falls && look.snow != snowMode) { rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); Configure(look.snow); }
            if (falls) { if (!rain.isPlaying) rain.Play(); }
            else rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (glass != null) glass.SetActive(wetFall);
            if (wetFall) { if (!rainSrc.isPlaying) rainSrc.Play(); }
            else rainSrc.Stop();
            // 霧・まわりの暗さ・路面の濡れは環境に重ねる（シーンに SceneEnvironment が無ければ、路面の濡れだけ）
            if (SceneEnvironment.Active != null) SceneEnvironment.Active.Weather = look;
            else NightVisuals.SetWetness(look.wet);
            truck.SetGrip(Weather.Falls(kind) ? Tuning.RainGrip : 1f);
        }

        /// <summary>降るものの見た目を、雨（速い光のすじ）か雪（ゆっくり舞う白い粒）にする。</summary>
        void Configure(bool snow)
        {
            snowMode = snow;
            var main = rain.main;
            var vel = rain.velocityOverLifetime;
            var em = rain.emission;
            var sh = rain.shape;
            ParticleSystemRenderer pr = rain.GetComponent<ParticleSystemRenderer>();
            if (snow)
            {
                main.startLifetime = 7f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
                main.startColor = new Color(0.95f, 0.97f, 1f, 0.55f);
                vel.x = new ParticleSystem.MinMaxCurve(-0.7f, 0.5f);
                vel.y = new ParticleSystem.MinMaxCurve(-2.4f, -1.4f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.6f);
                em.rateOverTime = 1200f;
                main.maxParticles = 9000;
                sh.scale = new Vector3(40f, 1f, 40f);
                pr.renderMode = ParticleSystemRenderMode.Billboard;
                var noise = rain.noise;
                noise.enabled = true;          // ふわふわ揺れながら落ちる
                noise.strength = 0.6f;
                noise.frequency = 0.35f;
            }
            else
            {
                main.startLifetime = 1.1f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.022f);
                main.startColor = new Color(0.75f, 0.8f, 0.9f, 0.22f);
                vel.x = new ParticleSystem.MinMaxCurve(-1.2f, -0.6f);
                vel.y = new ParticleSystem.MinMaxCurve(-24f, -20f);
                vel.z = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
                em.rateOverTime = 7000f * Strength;
                main.maxParticles = 4000;
                sh.scale = new Vector3(46f, 1f, 46f);
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                var noise = rain.noise;
                noise.enabled = false;
            }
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
            bool cabin = cam != null && truck != null && (cam.transform.position - truck.transform.TransformPoint(truck.GetComponent<TruckController>() != null ? truck.GetComponent<TruckController>().EyePoint : TruckController.CabEye)).sqrMagnitude < 1f;
            rainSrc.volume = Mathf.MoveTowards(rainSrc.volume, cabin ? 0.14f : 0.24f, Time.deltaTime);
        }

        public static AudioClip MakeRainClip()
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
