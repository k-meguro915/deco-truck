using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 見え方を確かめるためのキー（エディタと開発用のビルドだけ。SceneEnvironment が付ける）。
    ///   F6：天気（晴れ → 雨 → 雨上がり → 霧 → 雪）　F7：時間帯（朝 → 昼 → 夕方 → 夜。ショップでは今の屋外の場所の時間帯）
    ///   F8：街灯の色（プリセットどおり → 作ったときの色 → ナトリウム灯 → LED）
    /// 保存している時間帯・今夜の天気（遊びの値）は変えない。押すと左上に今の値を少しのあいだ出す。
    /// </summary>
    public class EnvironmentDebugKeys : MonoBehaviour
    {
        SceneEnvironment env;
        WeatherKind weather;
        string message;
        float messageUntil;
        GUIStyle style;

        public static void AttachTo(SceneEnvironment env)
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            if (env.GetComponent<EnvironmentDebugKeys>() != null) return;
            env.gameObject.AddComponent<EnvironmentDebugKeys>().env = env;
        }

        void Update()
        {
            if (env == null) return;
            if (Pressed(6)) NextWeather();
            if (Pressed(7)) NextTime();
            if (Pressed(8)) NextStreetLight();
        }

        void NextWeather()
        {
            RainFX rain = Object.FindAnyObjectByType<RainFX>();
            GarageWeatherFX garage = GarageWeatherFX.Current;
            WeatherKind now = rain != null ? rain.Kind : garage != null ? garage.Kind : weather;
            weather = (WeatherKind)(((int)now + 1) % Weather.Names.Length);
            if (rain != null) rain.SetWeather(weather);   // 降るもの・ワイパー・滑りやすさも一緒に
            else if (garage != null) garage.Apply(weather);   // 車庫の外の雨・雪・濡れた地面も一緒に
            else env.SetWeather(weather);
            Show("天気：" + Weather.NameOf(weather));
        }

        void NextTime()
        {
            ShopEnvironment shop = Object.FindAnyObjectByType<ShopEnvironment>();
            if (shop != null)
            {
                ShopSpot s = shop.CurrentSpot;
                if (s != null && s.indoor) { Show("時間帯：屋内の場所では変えられません"); return; }
                shop.NextTime(1);
                Show("時間帯：" + TimeOfDay.Names[(int)shop.CurrentTime]);
                return;
            }
            TimeOfDay.Current = (TimeOfDay.Mode)(((int)TimeOfDay.Current + 1) % TimeOfDay.Names.Length);   // 保存はしない
            env.TransitionTo(TimeOfDay.Preset);
            Show("時間帯：" + TimeOfDay.Names[(int)TimeOfDay.Current]);
        }

        void NextStreetLight()
        {
            StreetLight.DebugOverride = (StreetLight.Override)(((int)StreetLight.DebugOverride + 1) % StreetLight.OverrideNames.Length);
            env.Weather = env.Weather;   // かけ直して、街灯の色を読む部品に知らせる
            Show("街灯の色：" + StreetLight.OverrideNames[(int)StreetLight.DebugOverride]);
        }

        void OnDestroy()
        {
            StreetLight.DebugOverride = StreetLight.Override.None;   // 次のシーンに持ち越さない
        }

        void Show(string text)
        {
            message = text + "　（F6 天気・F7 時間帯・F8 街灯の色）";
            messageUntil = Time.unscaledTime + 3f;
            Debug.Log("[EnvironmentDebugKeys] " + text);
        }

        void OnGUI()
        {
            if (Time.unscaledTime > messageUntil || string.IsNullOrEmpty(message)) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.box) { fontSize = 22, alignment = TextAnchor.MiddleLeft };
                style.normal.textColor = Color.white;
            }
            GUI.Box(new Rect(20f, 20f, 820f, 44f), message, style);
        }

        static bool Pressed(int f)
        {
#if ENABLE_INPUT_SYSTEM
            UnityEngine.InputSystem.Keyboard k = UnityEngine.InputSystem.Keyboard.current;
            if (k == null) return false;
            switch (f)
            {
                case 6: return k.f6Key.wasPressedThisFrame;
                case 7: return k.f7Key.wasPressedThisFrame;
                default: return k.f8Key.wasPressedThisFrame;
            }
#else
            return Input.GetKeyDown(f == 6 ? KeyCode.F6 : f == 7 ? KeyCode.F7 : KeyCode.F8);
#endif
        }
    }
}
