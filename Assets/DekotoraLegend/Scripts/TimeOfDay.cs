using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// プレイヤーが選ぶ時間帯（朝・昼・夕方・夜）。
    /// 見え方（空・太陽・霧・映り込み・画面の仕上げ・街の明かり）は時間帯ごとの環境プリセット（EnvironmentCatalog.ForTime）が持ち、
    /// シーンの SceneEnvironment がかける。ここは「今どの時間帯か」と、プリセットの値の読み出しだけ。
    /// </summary>
    public static class TimeOfDay
    {
        public enum Mode { Morning, Day, Evening, Night }
        public static readonly string[] Names = { "朝", "昼", "夕方", "夜" };
        public static Mode Current = Mode.Night;

        const string PrefsKey = "TimeOfDay";

        /// <summary>保存してある時間帯を読む（無ければ夜）。</summary>
        public static Mode Load()
        {
            Current = (Mode)Mathf.Clamp(PlayerPrefs.GetInt(PrefsKey, (int)Mode.Night), 0, 3);
            return Current;
        }

        /// <summary>時間帯を変えて保存する。</summary>
        public static void Save(Mode m)
        {
            Current = m;
            PlayerPrefs.SetInt(PrefsKey, (int)m);
        }

        /// <summary>今の時間帯の環境プリセット。</summary>
        public static EnvironmentPreset Preset { get { return EnvironmentCatalog.ForTime(Current); } }

        /// <summary>昼の明るさ（夜 0、朝・夕方 0.6、昼 1。プリセットの値）。</summary>
        public static float Daylight { get { return DaylightOf(Current); } }

        /// <summary>その時間帯の昼の明るさ（プリセットの値）。</summary>
        public static float DaylightOf(Mode m)
        {
            EnvironmentPreset p = EnvironmentCatalog.ForTime(m);
            return p != null ? p.daylight : (m == Mode.Night ? 0f : (m == Mode.Day ? 1f : 0.6f));
        }

        /// <summary>その時間帯の街の明かり（窓・看板・街灯）の倍率（プリセットの値）。</summary>
        public static float CityLightsOf(Mode m)
        {
            EnvironmentPreset p = EnvironmentCatalog.ForTime(m);
            return p != null ? p.cityLights : 1f;
        }

        public static bool IsDay { get { return Current != Mode.Night; } }

        /// <summary>夜用の暗い色と、昼用の色を時間帯で混ぜる。</summary>
        public static Color Pick(Color night, Color day)
        {
            return Color.Lerp(night, day, Daylight);
        }
    }
}
