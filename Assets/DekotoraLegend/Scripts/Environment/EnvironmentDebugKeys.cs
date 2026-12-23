using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 見え方を確かめるための確認ツール（エディタと開発用のビルドだけ。SceneEnvironment が付ける）。
    ///   F9：天気・時間帯・街灯の色を選ぶパネル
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
        GUIStyle panelStyle, headStyle, btnStyle, btnOnStyle;
        bool panelOpen;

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
            if (Pressed(9)) panelOpen = !panelOpen;
        }

        WeatherKind CurrentWeather
        {
            get
            {
                RainFX rain = Object.FindAnyObjectByType<RainFX>();
                GarageWeatherFX garage = GarageWeatherFX.Current;
                return rain != null ? rain.Kind : garage != null ? garage.Kind : weather;
            }
        }

        void NextWeather() { SetWeather((WeatherKind)(((int)CurrentWeather + 1) % Weather.Names.Length)); }

        void SetWeather(WeatherKind kind)
        {
            weather = kind;
            RainFX rain = Object.FindAnyObjectByType<RainFX>();
            GarageWeatherFX garage = GarageWeatherFX.Current;
            if (rain != null) rain.SetWeather(weather);   // 降るもの・ワイパー・滑りやすさも一緒に
            else if (garage != null) garage.Apply(weather);   // 車庫の外の雨・雪・濡れた地面も一緒に
            else env.SetWeather(weather);
            Show("天気：" + Weather.NameOf(weather));
        }

        TimeOfDay.Mode CurrentTime
        {
            get
            {
                ShopEnvironment shop = Object.FindAnyObjectByType<ShopEnvironment>();
                return shop != null ? shop.CurrentTime : TimeOfDay.Current;
            }
        }

        void NextTime() { SetTime((TimeOfDay.Mode)(((int)CurrentTime + 1) % TimeOfDay.Names.Length)); }

        void SetTime(TimeOfDay.Mode mode)
        {
            ShopEnvironment shop = Object.FindAnyObjectByType<ShopEnvironment>();
            if (shop != null)
            {
                ShopSpot s = shop.CurrentSpot;
                if (s != null && s.indoor) { Show("時間帯：屋内の場所では変えられません"); return; }
                shop.SetTime(mode);
                Show("時間帯：" + TimeOfDay.Names[(int)shop.CurrentTime]);
                return;
            }
            TimeOfDay.Current = mode;   // 保存はしない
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
            message = text + "　（F9 確認パネル・F6 天気・F7 時間帯・F8 街灯の色）";
            messageUntil = Time.unscaledTime + 3f;
            Debug.Log("[EnvironmentDebugKeys] " + text);
        }

        void OnGUI()
        {
            EnsureStyles();
            if (panelOpen) DrawPanel();
            if (Time.unscaledTime <= messageUntil && !string.IsNullOrEmpty(message))
                GUI.Box(new Rect(20f, Screen.height - 64f, 900f, 44f), message, style);
        }

        void EnsureStyles()
        {
            if (style != null) return;
            style = new GUIStyle(GUI.skin.box) { fontSize = 22, alignment = TextAnchor.MiddleLeft };
            style.normal.textColor = Color.white;
            panelStyle = new GUIStyle(GUI.skin.box) { fontSize = 22, alignment = TextAnchor.UpperLeft };
            panelStyle.normal.textColor = Color.white;
            headStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            headStyle.normal.textColor = new Color(1f, 0.82f, 0.45f);
            btnStyle = new GUIStyle(GUI.skin.button) { fontSize = 20 };
            btnOnStyle = new GUIStyle(btnStyle) { fontStyle = FontStyle.Bold };
            btnOnStyle.normal.textColor = new Color(1f, 0.82f, 0.45f);
        }

        void DrawPanel()
        {
            float x = 16f, y = 16f, w = 560f;
            GUI.Box(new Rect(x, y, w, 252f), "", panelStyle);
            GUILayout.BeginArea(new Rect(x + 16f, y + 10f, w - 32f, 232f));
            GUILayout.BeginHorizontal();
            GUILayout.Label("確認ツール", headStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("閉じる", btnStyle, GUILayout.Width(90f))) panelOpen = false;
            GUILayout.EndHorizontal();

            GUILayout.Label("天気", headStyle);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < Weather.Names.Length; i++)
            {
                WeatherKind kind = (WeatherKind)i;
                if (GUILayout.Button(Weather.Names[i], kind == CurrentWeather ? btnOnStyle : btnStyle, GUILayout.Height(40f)))
                    SetWeather(kind);
            }
            GUILayout.EndHorizontal();

            GUILayout.Label("時間帯", headStyle);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < TimeOfDay.Names.Length; i++)
            {
                TimeOfDay.Mode mode = (TimeOfDay.Mode)i;
                if (GUILayout.Button(TimeOfDay.Names[i], mode == CurrentTime ? btnOnStyle : btnStyle, GUILayout.Height(40f)))
                    SetTime(mode);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("街灯の色：" + StreetLight.OverrideNames[(int)StreetLight.DebugOverride], headStyle);
            if (GUILayout.Button("切り替え", btnStyle, GUILayout.Width(120f), GUILayout.Height(36f))) NextStreetLight();
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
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
                case 8: return k.f8Key.wasPressedThisFrame;
                default: return k.f9Key.wasPressedThisFrame;
            }
#else
            return Input.GetKeyDown(f == 6 ? KeyCode.F6 : f == 7 ? KeyCode.F7 : f == 8 ? KeyCode.F8 : KeyCode.F9);
#endif
        }
    }
}
