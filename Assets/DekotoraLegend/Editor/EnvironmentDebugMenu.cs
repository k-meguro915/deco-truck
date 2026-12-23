// 天気と時間帯の確認用の道具（エディタ専用。確認ツールのウィンドウに出る）
// ・再生中に押すと、今のシーンの空・霧・雨雪・街灯がその場で切り替わる
// ・保存している時間帯・今夜の天気（遊びの値）は変えない
using DekotoraLegend;
using UnityEngine;

public static class EnvironmentDebugMenu
{
    static WeatherKind lastWeather = WeatherKind.Clear;
    static bool weatherSet;

    // ---- 天気 ----
    [DekoTool(DekoToolKind.Debug, "天気・時間帯", "天気：晴れ", 100, "今のシーンの天気を晴れにする", PlayOnly = true, Checked = nameof(IsClear))]
    static void WeatherClear() { SetWeather(WeatherKind.Clear); }
    [DekoTool(DekoToolKind.Debug, "天気・時間帯", "天気：雨", 101, "雨を降らせ、路面を濡らす", PlayOnly = true, Checked = nameof(IsRain))]
    static void WeatherRain() { SetWeather(WeatherKind.Rain); }
    [DekoTool(DekoToolKind.Debug, "天気・時間帯", "天気：雨上がり", 102, "雨は止み、路面だけ濡れている", PlayOnly = true, Checked = nameof(IsAfterRain))]
    static void WeatherAfterRain() { SetWeather(WeatherKind.AfterRain); }
    [DekoTool(DekoToolKind.Debug, "天気・時間帯", "天気：霧", 103, "霧で遠くがかすむ", PlayOnly = true, Checked = nameof(IsFog))]
    static void WeatherFog() { SetWeather(WeatherKind.Fog); }
    [DekoTool(DekoToolKind.Debug, "天気・時間帯", "天気：雪", 104, "雪を降らせる", PlayOnly = true, Checked = nameof(IsSnow))]
    static void WeatherSnow() { SetWeather(WeatherKind.Snow); }

    // ---- 時間帯 ----
    [DekoTool(DekoToolKind.Debug, "天気・時間帯", "時間帯：朝", 110, "空を朝焼けに切り替える", PlayOnly = true, Checked = nameof(IsMorning))]
    static void TimeMorning() { SetTime(TimeOfDay.Mode.Morning); }
    [DekoTool(DekoToolKind.Debug, "天気・時間帯", "時間帯：昼", 111, "空を昼に切り替える", PlayOnly = true, Checked = nameof(IsDay))]
    static void TimeDay() { SetTime(TimeOfDay.Mode.Day); }
    [DekoTool(DekoToolKind.Debug, "天気・時間帯", "時間帯：夕方", 112, "空を夕焼けに切り替える", PlayOnly = true, Checked = nameof(IsEvening))]
    static void TimeEvening() { SetTime(TimeOfDay.Mode.Evening); }
    [DekoTool(DekoToolKind.Debug, "天気・時間帯", "時間帯：夜", 113, "空を夜に切り替える", PlayOnly = true, Checked = nameof(IsNight))]
    static void TimeNight() { SetTime(TimeOfDay.Mode.Night); }

    static bool IsClear() { return CurrentWeather == WeatherKind.Clear; }
    static bool IsRain() { return CurrentWeather == WeatherKind.Rain; }
    static bool IsAfterRain() { return CurrentWeather == WeatherKind.AfterRain; }
    static bool IsFog() { return CurrentWeather == WeatherKind.Fog; }
    static bool IsSnow() { return CurrentWeather == WeatherKind.Snow; }
    static bool IsMorning() { return CurrentTime == TimeOfDay.Mode.Morning; }
    static bool IsDay() { return CurrentTime == TimeOfDay.Mode.Day; }
    static bool IsEvening() { return CurrentTime == TimeOfDay.Mode.Evening; }
    static bool IsNight() { return CurrentTime == TimeOfDay.Mode.Night; }

    static WeatherKind CurrentWeather
    {
        get
        {
            RainFX rain = Object.FindAnyObjectByType<RainFX>();
            if (rain != null) return rain.Kind;
            GarageWeatherFX garage = GarageWeatherFX.Current;
            if (garage != null) return garage.Kind;
            return weatherSet ? lastWeather : WeatherKind.Clear;
        }
    }

    static TimeOfDay.Mode CurrentTime
    {
        get
        {
            ShopEnvironment shop = Object.FindAnyObjectByType<ShopEnvironment>();
            return shop != null ? shop.CurrentTime : TimeOfDay.Current;
        }
    }

    static void SetWeather(WeatherKind kind)
    {
        lastWeather = kind;
        weatherSet = true;
        RainFX rain = Object.FindAnyObjectByType<RainFX>();
        GarageWeatherFX garage = GarageWeatherFX.Current;
        SceneEnvironment env = SceneEnvironment.Active;
        if (rain != null) rain.SetWeather(kind);
        else if (garage != null) garage.Apply(kind);
        else if (env != null) env.SetWeather(kind);
        else { Debug.LogWarning("[EnvironmentDebugMenu] SceneEnvironment がありません。"); return; }
        Debug.Log("[EnvironmentDebugMenu] 天気：" + Weather.NameOf(kind));
    }

    static void SetTime(TimeOfDay.Mode mode)
    {
        ShopEnvironment shop = Object.FindAnyObjectByType<ShopEnvironment>();
        if (shop != null)
        {
            ShopSpot spot = shop.CurrentSpot;
            if (spot != null && spot.indoor)
            {
                Debug.LogWarning("[EnvironmentDebugMenu] 屋内の場所では時間帯を変えられません。");
                return;
            }
            shop.SetTime(mode);
        }
        else
        {
            SceneEnvironment env = SceneEnvironment.Active;
            if (env == null) { Debug.LogWarning("[EnvironmentDebugMenu] SceneEnvironment がありません。"); return; }
            TimeOfDay.Current = mode;   // 保存はしない
            env.TransitionTo(TimeOfDay.Preset);
        }
        Debug.Log("[EnvironmentDebugMenu] 時間帯：" + TimeOfDay.Names[(int)mode]);
    }
}
