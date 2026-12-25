using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DekotoraLegend
{
    /// <summary>
    /// 環境プリセットをシーンにかける（空・太陽・月・まわりの明るさ・霧・映り込み・画面の仕上げ）。
    /// 前の設定を覚えて戻すことはしない（夜も昼も、ただのプリセットの1つ）。SceneEnvironment から呼ぶ。
    /// preview が true のとき（エディタで見た目を確かめるとき）は、再生時に作る映り込みの絵は使わない。
    /// 天気（WeatherLook）は、プリセットの値に重ねる（霧を近く・明るく、曇りでまわりを暗く、路面を濡らす）。かける順番に左右されない。
    /// 空のシェーダー（Dekotora/Sky）には、太陽の向き・色と、霧・曇りの強さをシェーダーの共通の値で渡す（材質のアセットは書き換えない）。
    /// </summary>
    public static class EnvironmentApplier
    {
        static Cubemap nightCity;                                   // 夜の街明かりの映り込み（1回だけ作って使い回す）
        static Cubemap black;                                       // 何も映さない映り込み（空の無い屋内用）
        static readonly Dictionary<Material, Cubemap> skyCaptures = new Dictionary<Material, Cubemap>();

        /// <summary>霧の濃さ 1 のとき、霧の始まり・終わりにかける倍率。曇り 1 のとき、まわりの明るさにかける倍率。</summary>
        public const float DenseFogStart = 0.15f, DenseFogEnd = 0.3f, OvercastAmbient = 0.85f;
        /// <summary>曇り 1 のとき、太陽の強さ・影の濃さにかける倍率と、まわりの明るさを灰色にそろえる量（雲が光を散らすので、影が薄く、まわりの光が均一になる）。</summary>
        public const float OvercastSun = 0.3f, OvercastShadow = 0.35f, OvercastFlatten = 0.5f;

        static readonly int SunDirId = Shader.PropertyToID("_DekoSunDir");
        static readonly int SunColorId = Shader.PropertyToID("_DekoSunColor");
        static readonly int SkyFogId = Shader.PropertyToID("_DekoSkyFog");
        static readonly int SkyOvercastId = Shader.PropertyToID("_DekoSkyOvercast");
        static readonly int DaylightId = Shader.PropertyToID("_DekoDaylight");

        /// <summary>天気で変えた霧の色（濃い霧ほど、まわりの光を散らして少し明るい灰色に寄る）。</summary>
        public static Color FogColor(EnvironmentPreset p, WeatherLook w)
        {
            Color c = p.fogColor;
            float g = c.grayscale;
            Color mist = new Color(g + 0.05f, g + 0.05f, g + 0.06f);
            return Color.Lerp(c, mist, Mathf.Clamp01(w.fog) * 0.6f);
        }

        /// <param name="keepReflection">true なら映り込みは今のまま（移り変わりの途中や、天気だけ変えるとき）</param>
        public static void Apply(EnvironmentPreset p, Camera cam, Light sun, GameObject moon, Volume post, bool preview,
            WeatherLook w = default(WeatherLook), bool keepReflection = false)
        {
            if (p == null) return;
            float fog = Mathf.Clamp01(w.fog);
            float overcast = Mathf.Clamp01(w.overcast);
            float dim = Mathf.Lerp(1f, OvercastAmbient, overcast);
            float sunScale = Mathf.Lerp(1f, OvercastSun, overcast);
            Color fogColor = FogColor(p, w);

            // ---- 空 ----
            RenderSettings.skybox = p.skybox;
            ApplyBackground(p, cam, w);
            // ミラーなど、目印を付けたカメラも一緒に切り替える
            foreach (EnvironmentSkyCamera s in Object.FindObjectsByType<EnvironmentSkyCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                ApplyBackground(p, s.GetComponent<Camera>(), w);

            // ---- 太陽・月明かり ----
            if (sun != null)
            {
                sun.enabled = p.sunEnabled;
                if (p.sunEnabled)
                {
                    sun.transform.rotation = Quaternion.Euler(p.sunElevation, p.sunAzimuth, 0f);
                    sun.color = p.sunColor;
                    sun.intensity = p.sunIntensity * sunScale;
                    sun.shadows = p.sunShadows;
                    sun.shadowStrength = Mathf.Lerp(1f, OvercastShadow, overcast);
                }
            }
            RenderSettings.sun = sun != null && p.sunEnabled ? sun : null;
            if (moon != null) moon.SetActive(p.showMoon && w.overcast < 0.5f);   // 曇り・雨・霧の夜は月を隠す

            // 空のシェーダーへ：太陽（夜は月明かり）の向きと色、霧・曇りの強さ
            Vector3 toSun = Quaternion.Euler(p.sunElevation, p.sunAzimuth, 0f) * Vector3.back;
            Shader.SetGlobalVector(SunDirId, p.sunEnabled ? (Vector4)toSun : new Vector4(0f, -1f, 0f, 0f));
            Shader.SetGlobalColor(SunColorId, p.sunEnabled ? p.sunColor * (p.sunIntensity * sunScale) : Color.black);
            Shader.SetGlobalFloat(DaylightId, p.daylight);   // 遠くの山（FarTerrain）が昼・夜の色を決める
            Shader.SetGlobalFloat(SkyFogId, fog);
            Shader.SetGlobalFloat(SkyOvercastId, Mathf.Clamp01(w.overcast));

            // ---- まわりの明るさ ----
            RenderSettings.ambientMode = p.ambientMode;
            // 曇りは空・横・地面の明るさの差を縮める（雲の下では、どの向きからも同じような灰色の光が来る）
            Color flat = (p.ambientSky + p.ambientEquator + p.ambientGround) / 3f;
            flat = new Color(flat.grayscale, flat.grayscale, flat.grayscale * 1.02f);
            float fl = overcast * OvercastFlatten;
            RenderSettings.ambientSkyColor = Color.Lerp(p.ambientSky, flat, fl) * dim;
            RenderSettings.ambientEquatorColor = Color.Lerp(p.ambientEquator, flat, fl) * dim;
            RenderSettings.ambientGroundColor = Color.Lerp(p.ambientGround, flat, fl) * dim;

            // ---- 霧 ----
            RenderSettings.fog = p.fog;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogStartDistance = p.FogStartFor(cam) * Mathf.Lerp(1f, DenseFogStart, fog);   // 高速道路など遠くまで描くカメラなら、遠くの霧の値
            RenderSettings.fogEndDistance = p.FogEndFor(cam) * Mathf.Lerp(1f, DenseFogEnd, fog);
            if (!p.fog && fog > 0f)
            {
                // 霧の無いプリセット（屋内など）でも、天気の霧は遠くから入れる
                RenderSettings.fog = true;
                RenderSettings.fogStartDistance = Mathf.Lerp(5000f, 60f, fog);
                RenderSettings.fogEndDistance = Mathf.Lerp(8000f, 600f, fog);
            }

            // ---- 映り込み ----
            if (!keepReflection) ApplyReflection(p, preview);
            NightVisuals.SetDaylight(p.daylight, p.HasSky, Background(p, w));   // トラックの反射プローブの背景・濡れた路面の照り返し
            NightVisuals.SetCityLevel(p.cityLights);   // 夕方にトラックの光を点ける
            NightVisuals.SetWetness(Mathf.Clamp01(w.wet));
            StreetLight.Publish(p);   // 街灯の色（CityLights・ショップの場所・高速道路の照明が読む）

            // ---- 画面の仕上げ ----
            if (post != null)
            {
                post.sharedProfile = p.post;
                post.enabled = p.post != null;
            }

            if (!preview) DynamicGI.UpdateEnvironment();   // まわりの明るさを変えたので、物に当たる環境の光も作り直す
        }

        static void ApplyReflection(EnvironmentPreset p, bool preview)
        {
            Cubemap reflection = null;
            if (!preview)
            {
                switch (p.reflection)
                {
                    case EnvironmentPreset.Reflection.Sky: reflection = SkyCapture(p.skybox); break;
                    case EnvironmentPreset.Reflection.NightCity:
                        if (nightCity == null) nightCity = MeshGen.NightReflection();
                        reflection = nightCity;
                        break;
                    case EnvironmentPreset.Reflection.Cubemap: reflection = p.cubemap; break;
                }
            }
            else if (p.reflection == EnvironmentPreset.Reflection.Cubemap) reflection = p.cubemap;   // アセットならエディタでも使える
            // 映り込みも空も無い（屋内）なら、真っ黒を映す。何もしないと、シーンに残っている Unity の最初の空（明るい水色）が
            // 反射プローブの外（と、プローブの縁）のつやのある床やメッキに映り、床が白っぽい水色に見える
            if (reflection == null && p.skybox == null && !preview) reflection = Black();
            RenderSettings.defaultReflectionMode = reflection != null ? DefaultReflectionMode.Custom : DefaultReflectionMode.Skybox;
            RenderSettings.customReflectionTexture = reflection;
            RenderSettings.reflectionIntensity = p.reflectionIntensity;
        }

        static Cubemap Black()
        {
            if (black != null) return black;
            black = new Cubemap(4, TextureFormat.RGBA32, false) { name = "BlackReflection" };
            Color[] px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = Color.black;
            for (int f = 0; f < 6; f++) black.SetPixels(px, (CubemapFace)f);
            black.Apply(false, true);
            return black;
        }

        /// <summary>カメラの背景を、空（skybox）かプリセットの色の塗りつぶしにする（濃い霧なら塗りつぶしの色を霧の色に寄せる）。</summary>
        public static void ApplyBackground(EnvironmentPreset p, Camera c, WeatherLook w = default(WeatherLook))
        {
            if (p == null || c == null) return;
            c.clearFlags = p.HasSky ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            c.backgroundColor = Background(p, w);
        }

        static Color Background(EnvironmentPreset p, WeatherLook w)
        {
            return Color.Lerp(p.background, FogColor(p, w), Mathf.Clamp01(w.fog) * 0.8f);
        }

        /// <summary>空の材質を写した映り込みの絵（材質ごとに1回だけ作る）。</summary>
        static Cubemap SkyCapture(Material sky)
        {
            if (sky == null) return null;
            Cubemap cube;
            if (skyCaptures.TryGetValue(sky, out cube) && cube != null) return cube;
            GameObject go = new GameObject("SkyReflectionCapture");
            Camera c = go.AddComponent<Camera>();
            c.enabled = false;
            c.cullingMask = 0;
            c.clearFlags = CameraClearFlags.Skybox;
            c.nearClipPlane = 0.1f;
            c.farClipPlane = 10f;
            cube = new Cubemap(128, TextureFormat.RGBAHalf, true);
            bool ok;
            try { ok = c.RenderToCubemap(cube); }
            catch (System.Exception) { ok = false; }
            Object.Destroy(go);
            if (!ok) { Object.Destroy(cube); return null; }
            skyCaptures[sky] = cube;
            return cube;
        }
    }
}
