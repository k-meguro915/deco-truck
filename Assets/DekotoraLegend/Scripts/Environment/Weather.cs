using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>天気の種類。</summary>
    public enum WeatherKind { Clear, Rain, AfterRain, Fog, Snow }

    /// <summary>
    /// 天気の見え方（環境プリセットの値に重ねる。0〜1）。
    ///   precipitation：降る量　snow：降るのが雪か　wet：路面の濡れ（照り返し）
    ///   fog：霧の濃さ（霧を近く・明るく、空を霧の色に）　overcast：曇り（まわりを暗く、星・太陽を隠す）
    /// </summary>
    [System.Serializable]
    public struct WeatherLook
    {
        public float precipitation;
        public bool snow;
        public float wet;
        public float fog;
        public float overcast;

        public static WeatherLook Lerp(WeatherLook a, WeatherLook b, float t)
        {
            return new WeatherLook
            {
                precipitation = Mathf.Lerp(a.precipitation, b.precipitation, t),
                snow = t < 0.5f ? a.snow : b.snow,
                wet = Mathf.Lerp(a.wet, b.wet, t),
                fog = Mathf.Lerp(a.fog, b.fog, t),
                overcast = Mathf.Lerp(a.overcast, b.overcast, t),
            };
        }
    }

    /// <summary>
    /// 天気の決まり（名前・見え方・遊びへの効き方・その夜の天気の決め方）。
    /// 遊びで効くのは「降っている」天気（雨・雪）だけ：報酬が上がり、路面が滑り、荷崩れしやすい。雨上がり・霧は見え方だけ。
    /// </summary>
    public static class Weather
    {
        public static readonly string[] Names = { "晴れ", "雨", "雨上がり", "霧", "雪" };

        // その夜の天気の決め方：まず雨（Tuning.RainChance）、雨でなければ下の割合で雨上がり・霧・雪、残りは晴れ
        public const float AfterRainChance = 0.15f, FogChance = 0.1f, SnowChance = 0.05f;

        public static string NameOf(WeatherKind k) { return Names[(int)k]; }

        /// <summary>曜日（ゲームの1日目が月曜。エリアの週間の天気はこの順に持つ）。</summary>
        public static readonly string[] Weekdays = { "月", "火", "水", "木", "金", "土", "日" };

        /// <summary>その日（0 から数える）の曜日の番号（0 が月曜）。</summary>
        public static int WeekdayOf(int day) { return ((day % 7) + 7) % 7; }

        public static string WeekdayName(int day) { return Weekdays[WeekdayOf(day)]; }

        /// <summary>雨・雪が降っているか（遊びに効く天気）。</summary>
        public static bool Falls(WeatherKind k) { return k == WeatherKind.Rain || k == WeatherKind.Snow; }

        /// <summary>その夜の天気を決める。</summary>
        public static WeatherKind Roll()
        {
            if (Random.value < Tuning.RainChance) return WeatherKind.Rain;
            float r = Random.value;
            if (r < SnowChance) return WeatherKind.Snow;
            if (r < SnowChance + FogChance) return WeatherKind.Fog;
            if (r < SnowChance + FogChance + AfterRainChance) return WeatherKind.AfterRain;
            return WeatherKind.Clear;
        }

        /// <summary>天気の見え方。</summary>
        public static WeatherLook Look(WeatherKind k)
        {
            switch (k)
            {
                // 雨の霧（0.25）とまわりの暗さ（曇り 1）は、前の雨の見え方（霧 0.75〜0.82 倍、まわり 0.85 倍）に合わせてある
                case WeatherKind.Rain: return new WeatherLook { precipitation = 1f, wet = 1f, fog = 0.25f, overcast = 1f };
                case WeatherKind.AfterRain: return new WeatherLook { wet = 0.85f, fog = 0.15f, overcast = 0.4f };
                case WeatherKind.Fog: return new WeatherLook { wet = 0.25f, fog = 1f, overcast = 0.6f };
                case WeatherKind.Snow: return new WeatherLook { precipitation = 1f, snow = true, wet = 0.35f, fog = 0.45f, overcast = 0.9f };
                default: return new WeatherLook();
            }
        }
    }
}
