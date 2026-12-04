using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DekotoraLegend
{
    /// <summary>
    /// 標準の環境プリセットの値（今までコードに直書きしていた値を集めたもの）。
    /// エディタでは EnvironmentAssetGenerator がアセットに書き出し、空の材質と画面の仕上げを付ける。以後はアセットを直す。
    /// アセットが無いときだけ、ゲーム中にもここから作る。
    /// </summary>
    public static class EnvironmentDefaults
    {
        static readonly Color NightSky = new Color(0.035f, 0.04f, 0.085f);

        public static List<EnvironmentPreset> Create()
        {
            List<EnvironmentPreset> l = new List<EnvironmentPreset>();

            // ---- 時間帯（TimeOfDay と走行シーンの値）----
            l.Add(Outdoor(EnvironmentCatalog.Morning, "朝", 16f, 105f, 1.35f, new Color(1f, 0.86f, 0.7f),
                new Color(0.74f, 0.76f, 0.8f), new Color(0.55f, 0.62f, 0.75f), new Color(0.62f, 0.6f, 0.58f), new Color(0.28f, 0.26f, 0.24f), 0.18f, 0.6f));
            l.Add(Outdoor(EnvironmentCatalog.Day, "昼", 52f, 160f, 1.65f, new Color(1f, 0.97f, 0.92f),
                new Color(0.72f, 0.79f, 0.88f), new Color(0.6f, 0.68f, 0.82f), new Color(0.66f, 0.68f, 0.7f), new Color(0.32f, 0.3f, 0.27f), 0.05f, 1f));
            l.Add(Outdoor(EnvironmentCatalog.Evening, "夕方", 7f, 250f, 1.15f, new Color(1f, 0.62f, 0.36f),
                new Color(0.82f, 0.64f, 0.52f), new Color(0.5f, 0.48f, 0.6f), new Color(0.7f, 0.52f, 0.42f), new Color(0.22f, 0.18f, 0.16f), 0.6f, 0.6f));
            // 夜の環境光：青みと明るさを抑え、建物の壁が浮かないように
            l.Add(NightPreset(EnvironmentCatalog.Night, "夜", NightSky, new Color(0.105f, 0.11f, 0.15f), 48f, -35f, 0.35f, true));

            // ---- 場所（ショップの商店街・港の夜）----
            // 街灯：商店街は古いナトリウム灯（オレンジ）に寄せる。港は作ったときのナトリウム灯のまま（LED にするなら港のプリセットで）
            l.Add(StreetLights(NightPreset(EnvironmentCatalog.NightShotengai, "夜（商店街）", new Color(0.04f, 0.03f, 0.07f), new Color(0.12f, 0.1f, 0.14f), 38f, 210f, 0.18f, false),
                StreetLight.Sodium, 0.85f));
            l.Add(StreetLights(NightPreset(EnvironmentCatalog.NightPort, "夜（港）", new Color(0.025f, 0.04f, 0.08f), new Color(0.08f, 0.1f, 0.15f), 38f, 210f, 0.18f, false),
                StreetLight.Led, 0f));

            // ---- 屋内（車庫・ショールーム）----
            l.Add(Indoor(EnvironmentCatalog.IndoorGarage, "車庫の中", new Color(0.05f, 0.05f, 0.06f)));
            l.Add(Indoor(EnvironmentCatalog.IndoorShowroom, "ショールームの中", new Color(0.03f, 0.02f, 0.05f)));

            // ---- タイトル（今は画面いっぱいの UI の後ろ。3D の背景を置いたときの見え方）----
            l.Add(Indoor(EnvironmentCatalog.Title, "タイトル", new Color(0.02f, 0.025f, 0.06f)));
            return l;
        }

        static EnvironmentPreset StreetLights(EnvironmentPreset p, Color color, float tint)
        {
            p.streetLightColor = color;
            p.streetLightTint = tint;
            return p;
        }

        static EnvironmentPreset Make(string id, string name)
        {
            EnvironmentPreset p = ScriptableObject.CreateInstance<EnvironmentPreset>();
            p.name = id;
            p.displayName = name;
            p.dataVersion = EnvironmentPreset.CurrentDataVersion;
            return p;
        }

        static EnvironmentPreset Outdoor(string id, string name, float elev, float azim, float intensity, Color sun,
            Color fog, Color ambSky, Color ambEquator, Color ambGround, float cityLights, float daylight)
        {
            EnvironmentPreset p = Make(id, name);
            p.background = fog;
            p.sunEnabled = true;
            p.sunElevation = elev;
            p.sunAzimuth = azim;
            p.sunIntensity = intensity;
            p.sunColor = sun;
            p.sunShadows = LightShadows.Soft;
            p.showMoon = false;
            p.ambientMode = AmbientMode.Trilight;
            p.ambientSky = ambSky;
            p.ambientEquator = ambEquator;
            p.ambientGround = ambGround;
            p.fog = true;
            p.fogColor = fog;
            p.fogStart = 250f;
            p.fogEnd = 2400f;
            p.fogStartFar = 600f;      // 高速道路など遠くまで描くときは、遠くの山まで見えるよう薄く
            p.fogEndFar = 9000f;
            p.reflection = EnvironmentPreset.Reflection.Sky;
            p.cityLights = cityLights;
            p.daylight = daylight;
            return p;
        }

        static EnvironmentPreset NightPreset(string id, string name, Color sky, Color ambient, float moonElev, float moonAzim, float moonIntensity, bool moon)
        {
            EnvironmentPreset p = Make(id, name);
            p.background = sky;
            p.sunEnabled = true;
            p.sunElevation = moonElev;
            p.sunAzimuth = moonAzim;
            p.sunColor = new Color(0.6f, 0.7f, 1f);
            p.sunIntensity = moonIntensity;
            p.sunShadows = LightShadows.Soft;
            p.showMoon = moon;
            p.ambientMode = AmbientMode.Flat;
            p.ambientSky = ambient;
            p.ambientEquator = ambient;
            p.ambientGround = ambient * 0.5f;
            p.fog = true;
            p.fogColor = sky;
            p.fogStart = 120f;
            p.fogEnd = 900f;
            p.reflection = EnvironmentPreset.Reflection.NightCity;
            p.cityLights = 1f;
            p.daylight = 0f;
            return p;
        }

        static EnvironmentPreset Indoor(string id, string name, Color background)
        {
            EnvironmentPreset p = Make(id, name);
            p.background = background;
            p.sunEnabled = false;
            p.showMoon = false;
            p.ambientMode = AmbientMode.Flat;
            p.ambientSky = new Color(0.22f, 0.22f, 0.26f);
            p.ambientEquator = p.ambientSky;
            p.ambientGround = p.ambientSky * 0.5f;
            p.fog = false;
            p.fogColor = background;
            p.reflection = EnvironmentPreset.Reflection.None;
            p.cityLights = 1f;
            p.daylight = 0f;
            return p;
        }
    }
}
