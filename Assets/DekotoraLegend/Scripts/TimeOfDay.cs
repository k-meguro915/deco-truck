using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DekotoraLegend
{
    /// <summary>
    /// 時間帯（朝・昼・夕方・夜）。空・太陽・まわりの明るさ・霧・映り込みをまとめて切り替える。
    /// 昼は街の窓明かりや街灯を消し（弱め）、遠くの山まで見えるように霧を薄くする。
    /// </summary>
    public static class TimeOfDay
    {
        public enum Mode { Morning, Day, Evening, Night }
        public static readonly string[] Names = { "朝", "昼", "夕方", "夜" };
        public static Mode Current = Mode.Night;

        /// <summary>昼の明るさ（夜 0、朝・夕方 0.6、昼 1）。</summary>
        public static float Daylight
        {
            get { return Current == Mode.Night ? 0f : (Current == Mode.Day ? 1f : 0.6f); }
        }
        public static bool IsDay { get { return Current != Mode.Night; } }

        struct Look
        {
            public float sunElev, sunAzim, sunIntensity;
            public Color sun, skyTint, ground, fog, ambSky, ambEquator, ambGround;
            public float atmosphere, exposure;
            public float emission;     // 街の明かり（窓・看板・街灯の光り方）の倍率
        }

        static Look Get(Mode m)
        {
            switch (m)
            {
                case Mode.Morning:
                    return new Look
                    {
                        sunElev = 16f, sunAzim = 105f, sunIntensity = 1.35f,
                        sun = new Color(1f, 0.86f, 0.7f), skyTint = new Color(0.55f, 0.6f, 0.7f), ground = new Color(0.42f, 0.4f, 0.38f),
                        fog = new Color(0.74f, 0.76f, 0.8f), ambSky = new Color(0.55f, 0.62f, 0.75f), ambEquator = new Color(0.62f, 0.6f, 0.58f), ambGround = new Color(0.28f, 0.26f, 0.24f),
                        atmosphere = 1.1f, exposure = 1.15f, emission = 0.18f,
                    };
                case Mode.Day:
                    return new Look
                    {
                        sunElev = 52f, sunAzim = 160f, sunIntensity = 1.65f,
                        sun = new Color(1f, 0.97f, 0.92f), skyTint = new Color(0.5f, 0.55f, 0.62f), ground = new Color(0.4f, 0.4f, 0.38f),
                        fog = new Color(0.72f, 0.79f, 0.88f), ambSky = new Color(0.6f, 0.68f, 0.82f), ambEquator = new Color(0.66f, 0.68f, 0.7f), ambGround = new Color(0.32f, 0.3f, 0.27f),
                        atmosphere = 0.9f, exposure = 1.25f, emission = 0.05f,
                    };
                case Mode.Evening:
                    return new Look
                    {
                        sunElev = 7f, sunAzim = 250f, sunIntensity = 1.15f,
                        sun = new Color(1f, 0.62f, 0.36f), skyTint = new Color(0.62f, 0.5f, 0.48f), ground = new Color(0.36f, 0.3f, 0.28f),
                        fog = new Color(0.82f, 0.64f, 0.52f), ambSky = new Color(0.5f, 0.48f, 0.6f), ambEquator = new Color(0.7f, 0.52f, 0.42f), ambGround = new Color(0.22f, 0.18f, 0.16f),
                        atmosphere = 1.6f, exposure = 1.1f, emission = 0.6f,
                    };
                default:
                    return new Look { emission = 1f };
            }
        }

        // ---- 夜の設定（元の値）を覚えておく ----
        static bool saved;
        static Color nightAmbient, nightFog, nightCamBg;
        static AmbientMode nightAmbientMode;
        static Texture nightReflection;
        static Quaternion nightLightRot;
        static Color nightLightColor;
        static float nightLightIntensity;
        static Material sky;
        static Cubemap dayReflection;
        static Mode reflectionFor = Mode.Night;

        /// <summary>空・太陽・霧・映り込み・画面の仕上げを今の時間帯にする。</summary>
        static readonly List<Camera> skyCams = new List<Camera>();

        public static void Apply(Camera cam, Light mainLight, GameObject moon)
        {
            // ミラーなど、夜空の色で塗りつぶしているカメラも一緒に切り替える
            Color nb = !saved && cam != null ? cam.backgroundColor : nightCamBg;
            foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (skyCams.Contains(c)) continue;
                Color b = c.backgroundColor;
                if (Mathf.Abs(b.r - nb.r) + Mathf.Abs(b.g - nb.g) + Mathf.Abs(b.b - nb.b) < 0.01f) skyCams.Add(c);
            }
            if (!saved)
            {
                saved = true;
                nightAmbient = RenderSettings.ambientLight;
                nightAmbientMode = RenderSettings.ambientMode;
                nightFog = RenderSettings.fogColor;
                nightCamBg = cam != null ? cam.backgroundColor : Color.black;
                nightReflection = RenderSettings.customReflectionTexture;
                if (mainLight != null)
                {
                    nightLightRot = mainLight.transform.rotation;
                    nightLightColor = mainLight.color;
                    nightLightIntensity = mainLight.intensity;
                }
            }
            if (Current == Mode.Night)
            {
                RenderSettings.skybox = null;
                RenderSettings.ambientMode = nightAmbientMode;
                RenderSettings.ambientLight = nightAmbient;
                RenderSettings.fogColor = nightFog;
                RenderSettings.customReflectionTexture = nightReflection;
                foreach (Camera c in skyCams) if (c != null) { c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = nightCamBg; }
                if (mainLight != null)
                {
                    mainLight.transform.rotation = nightLightRot;
                    mainLight.color = nightLightColor;
                    mainLight.intensity = nightLightIntensity;
                }
                if (moon != null) moon.SetActive(true);
                NightVisuals.SetDaylight(0f, nightCamBg);
                ApplyFog(cam);
                return;
            }

            Look k = Get(Current);
            if (sky == null)
            {
                Shader s = Shader.Find("Skybox/Procedural");
                if (s != null) sky = new Material(s);
            }
            if (sky != null)
            {
                sky.SetFloat("_SunDisk", 2f);
                sky.SetFloat("_SunSize", 0.035f);
                sky.SetFloat("_SunSizeConvergence", 6f);
                sky.SetFloat("_AtmosphereThickness", k.atmosphere);
                sky.SetColor("_SkyTint", k.skyTint);
                sky.SetColor("_GroundColor", k.ground);
                sky.SetFloat("_Exposure", k.exposure);
                RenderSettings.skybox = sky;
            }
            if (mainLight != null)
            {
                mainLight.transform.rotation = Quaternion.Euler(k.sunElev, k.sunAzim, 0f);
                mainLight.color = k.sun;
                mainLight.intensity = k.sunIntensity;
                mainLight.shadows = LightShadows.Soft;
                RenderSettings.sun = mainLight;
            }
            if (moon != null) moon.SetActive(false);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = k.ambSky;
            RenderSettings.ambientEquatorColor = k.ambEquator;
            RenderSettings.ambientGroundColor = k.ambGround;
            RenderSettings.fogColor = k.fog;
            foreach (Camera c in skyCams) if (c != null) { c.clearFlags = CameraClearFlags.Skybox; c.backgroundColor = k.fog; }
            ApplyFog(cam);
            UpdateReflection(cam);
            NightVisuals.SetDaylight(Daylight, k.fog);
        }

        /// <summary>霧の距離。昼は遠くの山まで見えるよう薄く、夜は今までどおり。</summary>
        public static void ApplyFog(Camera cam)
        {
            float far = cam != null ? cam.farClipPlane : 1400f;
            if (Current == Mode.Night)
            {
                RenderSettings.fogStartDistance = 120f;
                RenderSettings.fogEndDistance = 900f;
                return;
            }
            RenderSettings.fogStartDistance = far > 2000f ? 600f : 250f;
            RenderSettings.fogEndDistance = far > 2000f ? 9000f : 2400f;
        }

        /// <summary>空を映した映り込み用の画像（ビルのガラスやトラックのメッキに空が映る）。</summary>
        static void UpdateReflection(Camera cam)
        {
            if (reflectionFor == Current && dayReflection != null)
            {
                RenderSettings.customReflectionTexture = dayReflection;
                return;
            }
            GameObject go = new GameObject("SkyReflectionCapture");
            Camera c = go.AddComponent<Camera>();
            c.enabled = false;
            c.cullingMask = 0;
            c.clearFlags = CameraClearFlags.Skybox;
            c.nearClipPlane = 0.1f;
            c.farClipPlane = 10f;
            if (dayReflection == null) dayReflection = new Cubemap(128, TextureFormat.RGBAHalf, true);
            bool ok = false;
            try { ok = c.RenderToCubemap(dayReflection); }
            catch (System.Exception) { ok = false; }
            Object.Destroy(go);
            if (ok)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = dayReflection;
                reflectionFor = Current;
            }
        }

        // =====================================================================
        // 昼は街の明かり（窓・看板・街灯）を弱める。トラックの電飾はそのまま
        // =====================================================================
        static readonly Dictionary<Material, Color> baseEmission = new Dictionary<Material, Color>();
        static readonly Dictionary<Light, bool> baseLight = new Dictionary<Light, bool>();

        public static void ApplyCityLights(Transform root, params Transform[] keep)
        {
            if (root == null) return;
            float f = Get(Current).emission;
            HashSet<Material> skip = new HashSet<Material>();
            foreach (Transform t in keep)
            {
                if (t == null) continue;
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                    foreach (Material m in r.sharedMaterials) if (m != null) skip.Add(m);
            }
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (IsUnder(r.transform, keep)) continue;
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || skip.Contains(m) || !m.HasProperty("_EmissionColor")) continue;
                    if (!m.IsKeywordEnabled("_EMISSION") && !baseEmission.ContainsKey(m)) continue;
                    Color b;
                    if (!baseEmission.TryGetValue(m, out b)) { b = m.GetColor("_EmissionColor"); baseEmission[m] = b; }
                    m.SetColor("_EmissionColor", b * f);
                }
            }
            foreach (Light l in root.GetComponentsInChildren<Light>(true))
            {
                if (l.type == LightType.Directional || IsUnder(l.transform, keep)) continue;
                bool b;
                if (!baseLight.TryGetValue(l, out b)) { b = l.enabled; baseLight[l] = b; }
                l.enabled = b && f > 0.3f;
            }
            HighwayStreamer.LampsOn = f > 0.3f;
        }

        static bool IsUnder(Transform t, Transform[] roots)
        {
            foreach (Transform r in roots)
                if (r != null && (t == r || t.IsChildOf(r))) return true;
            return false;
        }

        /// <summary>夜用の暗い色と、昼用の色を時間帯で混ぜる。</summary>
        public static Color Pick(Color night, Color day)
        {
            return Color.Lerp(night, day, Daylight);
        }
    }
}
