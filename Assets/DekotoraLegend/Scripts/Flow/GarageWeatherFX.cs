using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 車庫の外の天気。拠点（いつものエリア：AreaCatalog.HomeId。はじめは東京）の今夜の天気に合わせる。
    ///   ・雨：車庫の外にだけ雨が降る（屋根の下には降らない）。地面が濡れて水たまりができ、屋根のふちから雫が落ち、雨音が鳴る
    ///   ・雨上がり：地面が濡れて水たまりが残る。屋根のふちから少し雫が落ちる
    ///   ・霧：空と遠くがかすむ（環境 SceneEnvironment の天気）　・雪：外に雪が降り、地面がうっすら白くなる　・晴れ：そのまま
    /// 空・霧・遠くの見え方は SceneEnvironment.SetWeather にまかせる。雨・雪の粒はゲーム中にここで作る。
    /// 水たまり・雨音・濡れる地面は、エディターのメニュー（GarageDecorBuilder）がシーンに置いてつなぐ。
    /// </summary>
    public class GarageWeatherFX : MonoBehaviour
    {
        public GameObject puddles;
        public AudioSource rain;
        [Tooltip("雨・雪で見た目が変わる地面（前庭・敷地・歩道・道路）")]
        public Renderer[] wet = new Renderer[0];

        /// <summary>今の車庫の天気（確認ツールから切り替えるため）。</summary>
        public static GarageWeatherFX Current { get; private set; }
        public WeatherKind Kind { get; private set; }

        // 雨・雪を降らせる所（x0, x1, z0, z1）。車庫の屋根の下は外す
        static Vector4[] Areas
        {
            get
            {
                float ox = GarageInterior.HalfW + GarageInterior.Wall + 0.8f;   // 横に流れる分のすき間
                float fz = GarageInterior.FrontZ + 0.25f, bz = GarageInterior.BackZ - GarageInterior.Wall - 0.4f;
                return new[]
                {
                    new Vector4(-35f, 35f, fz, 32f),     // 前庭・道路
                    new Vector4(-35f, -ox, -18f, fz),    // 左
                    new Vector4(ox, 35f, -18f, fz),      // 右
                    new Vector4(-ox, ox, -18f, bz),      // 奥
                };
            }
        }

        readonly List<ParticleSystem> rainPs = new List<ParticleSystem>(), snowPs = new List<ParticleSystem>();
        ParticleSystem drips;
        Material[] wetMats;
        Color[] dryColor;
        float[] drySmooth;

        void Awake() { Current = this; }
        void OnDestroy() { if (Current == this) Current = null; }

        void Start()
        {
            MainGameManager gm = MainGameManager.Instance;
            WeatherKind w = gm != null && gm.State != null ? gm.State.AreaWeather(AreaCatalog.HomeId) : WeatherKind.Clear;
            Apply(w);
        }

        /// <summary>天気を出す（今のものは止めて入れ替える）。</summary>
        public void Apply(WeatherKind w)
        {
            Kind = w;
            SceneEnvironment env = SceneEnvironment.Active;
            if (env != null) env.SetWeather(w);

            bool raining = w == WeatherKind.Rain, snowing = w == WeatherKind.Snow;
            if (puddles != null) puddles.SetActive(raining || w == WeatherKind.AfterRain);
            if (rain != null && rain.clip != null)
            {
                if (raining && !rain.isPlaying) rain.Play();
                if (!raining && rain.isPlaying) rain.Stop();
            }

            if (raining && rainPs.Count == 0) BuildFalling(rainPs, false);
            if (snowing && snowPs.Count == 0) BuildFalling(snowPs, true);
            foreach (ParticleSystem p in rainPs) Run(p, raining);
            foreach (ParticleSystem p in snowPs) Run(p, snowing);
            if ((raining || w == WeatherKind.AfterRain) && drips == null) drips = BuildDrips();
            if (drips != null)
            {
                var em = drips.emission;
                em.rateOverTime = raining ? 16f : 3f;
                Run(drips, raining || w == WeatherKind.AfterRain);
            }

            Ground(w);
        }

        static void Run(ParticleSystem p, bool on)
        {
            if (on && !p.isPlaying) p.Play();
            if (!on) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        // ---------------------------------------------------------------------
        /// <summary>地面：雨・雨上がりは暗く艶やかに（濡れ）、雪はうっすら白く、ほかは元のまま。</summary>
        void Ground(WeatherKind w)
        {
            if (wetMats == null)
            {
                wetMats = new Material[wet.Length];
                dryColor = new Color[wet.Length];
                drySmooth = new float[wet.Length];
                for (int i = 0; i < wet.Length; i++)
                {
                    if (wet[i] == null) continue;
                    wetMats[i] = wet[i].material;   // この地面だけの材質にする
                    dryColor[i] = wetMats[i].color;
                    drySmooth[i] = wetMats[i].HasProperty("_Smoothness") ? wetMats[i].GetFloat("_Smoothness") : 0.3f;
                }
            }
            float wetness = w == WeatherKind.Rain ? 1f : w == WeatherKind.AfterRain ? 0.75f : 0f;
            for (int i = 0; i < wetMats.Length; i++)
            {
                Material m = wetMats[i];
                if (m == null) continue;
                Color c = dryColor[i];
                float s = drySmooth[i];
                if (w == WeatherKind.Snow)
                {
                    c = Color.Lerp(c, new Color(0.8f, 0.82f, 0.86f), 0.55f);
                    s = 0.15f;
                }
                else if (wetness > 0f)
                {
                    c = Color.Lerp(c, c * 0.55f, wetness);
                    s = Mathf.Lerp(s, 0.9f, wetness);
                }
                m.color = c;
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", s);
            }
        }

        /// <summary>外に降る雨（細長い光のすじ）か雪（ふわふわ落ちる粒）。降らせる所ごとに 1 つ。</summary>
        void BuildFalling(List<ParticleSystem> list, bool snow)
        {
            Shader add = Shader.Find("Dekotora/ParticleAdd");
            Material mat = null;
            if (add != null)
            {
                mat = new Material(add);
                mat.SetFloat("_Intensity", snow ? 1.2f : 1.0f);
            }
            const float top = 14f;
            foreach (Vector4 a in Areas)
            {
                float w = a.y - a.x, d = a.w - a.z;
                GameObject go = new GameObject(snow ? "GarageSnow" : "GarageRainFall");
                go.transform.SetParent(transform, false);
                go.transform.position = new Vector3((a.x + a.y) * 0.5f, top, (a.z + a.w) * 0.5f);
                ParticleSystem ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.loop = true;
                main.prewarm = true;
                main.startSpeed = 0f;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.playOnAwake = false;
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.World;
                var em = ps.emission;
                var sh = ps.shape;
                sh.shapeType = ParticleSystemShapeType.Box;
                sh.scale = new Vector3(w, 0.5f, d);
                ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pr.receiveShadows = false;
                if (mat != null) pr.sharedMaterial = mat;
                if (!snow)
                {
                    main.startLifetime = 0.66f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.022f);
                    main.startColor = new Color(0.75f, 0.8f, 0.9f, 0.24f);
                    main.maxParticles = Mathf.CeilToInt(w * d * 1.4f);
                    vel.x = new ParticleSystem.MinMaxCurve(-1.2f, -0.6f);
                    vel.y = new ParticleSystem.MinMaxCurve(-24f, -20f);
                    vel.z = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
                    em.rateOverTime = w * d * 1.35f;
                    pr.renderMode = ParticleSystemRenderMode.Stretch;
                    pr.velocityScale = 0.045f;
                    pr.lengthScale = 1f;
                }
                else
                {
                    main.startLifetime = 12f;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.065f);
                    main.startColor = new Color(0.9f, 0.93f, 1f, 0.75f);
                    main.maxParticles = Mathf.CeilToInt(w * d * 0.7f);
                    vel.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
                    vel.y = new ParticleSystem.MinMaxCurve(-1.3f, -0.9f);
                    vel.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
                    em.rateOverTime = w * d * 0.055f;
                    var noise = ps.noise;
                    noise.enabled = true;
                    noise.strength = 0.35f;
                    noise.frequency = 0.3f;
                    noise.scrollSpeed = 0.2f;
                    pr.renderMode = ParticleSystemRenderMode.Billboard;
                    pr.maxParticleSize = 0.02f;
                }
                list.Add(ps);
            }
        }

        /// <summary>屋根の前のふち（雨どい）から落ちる雫。</summary>
        ParticleSystem BuildDrips()
        {
            GameObject go = new GameObject("GarageDrips");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, GarageInterior.RoofTop - 0.15f, GarageInterior.FrontZ + 0.22f);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startSpeed = 0f;
            main.startLifetime = 0.62f;
            main.gravityModifier = 3f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.03f);
            main.startColor = new Color(0.8f, 0.85f, 0.95f, 0.5f);
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3((GarageInterior.HalfW + GarageInterior.Wall) * 2f, 0.01f, 0.04f);
            ParticleSystemRenderer pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.velocityScale = 0.05f;
            pr.lengthScale = 1.5f;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            Shader add = Shader.Find("Dekotora/ParticleAdd");
            if (add != null)
            {
                Material m = new Material(add);
                m.SetFloat("_Intensity", 1.3f);
                pr.sharedMaterial = m;
            }
            return ps;
        }
    }
}
