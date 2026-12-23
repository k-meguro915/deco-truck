using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 本番シーン（Title・Garage・Drive）の画面表示で共通に使う文字の形・パネル・数字の書き方。
    /// 画面は 1080p 基準の座標で描き、Begin() で画面サイズに合わせて拡大縮小する。
    /// （今は IMGUI。本番の UI に作り直すときは、ここを差し替える）
    /// </summary>
    public static class FlowUI
    {
        public static GUIStyle Label, Small, Head, Title, Big, Button, Panel;
        static Font font;
        static Texture2D panelTex, white;

        public static void Ensure()
        {
            if (Label != null && font != null) return;
            font = Font.CreateDynamicFontFromOSFont(
                new[] { "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS Gothic", "Hiragino Sans", "Noto Sans CJK JP" }, 28);
            panelTex = new Texture2D(1, 1);
            panelTex.SetPixel(0, 0, new Color(0.04f, 0.06f, 0.11f, 0.9f));
            panelTex.Apply();
            white = Texture2D.whiteTexture;

            Label = new GUIStyle(GUI.skin.label) { font = font, fontSize = 26, richText = true, wordWrap = true };
            Label.normal.textColor = Color.white;
            Small = new GUIStyle(Label) { fontSize = 21 };
            Small.normal.textColor = new Color(0.8f, 0.82f, 0.88f);
            Head = new GUIStyle(Label) { fontSize = 30, fontStyle = FontStyle.Bold };
            Head.normal.textColor = new Color(1f, 0.82f, 0.45f);
            Title = new GUIStyle(Label) { fontSize = 44, fontStyle = FontStyle.Bold };
            Big = new GUIStyle(Label) { fontSize = 96, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            Button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 26, richText = true, padding = new RectOffset(18, 18, 10, 10) };
            Button.normal.background = Solid(new Color(0.07f, 0.09f, 0.16f, 0.95f));
            Button.normal.textColor = Color.white;
            Button.hover.background = Solid(new Color(0.45f, 0.08f, 0.1f, 1f));
            Button.hover.textColor = Color.white;
            Button.active.background = Solid(new Color(0.75f, 0.12f, 0.14f, 1f));
            Button.active.textColor = Color.white;
            Panel = new GUIStyle(GUI.skin.box);
            Panel.normal.background = panelTex;
        }

        static Texture2D Solid(Color c)
        {
            Texture2D t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        /// <summary>1080p 基準で描く準備。戻り値は基準座標での画面の幅と高さ。</summary>
        public static Vector2 Begin()
        {
            Ensure();
            float scale = Mathf.Min(Screen.height / 1080f, Screen.width / 1760f);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            return new Vector2(Screen.width / scale, Screen.height / scale);
        }

        public static void BeginPanel(Rect r)
        {
            GUI.Box(r, GUIContent.none, Panel);
            GUILayout.BeginArea(new Rect(r.x + 28f, r.y + 20f, r.width - 56f, r.height - 40f));
        }

        public static void EndPanel() { GUILayout.EndArea(); }

        public static bool Btn(string text, float height = 52f)
        {
            return GUILayout.Button(text, Button, GUILayout.Height(height));
        }

        /// <summary>名前・バー・数字の1行（ステータス表示用）。</summary>
        public static void StatRow(string name, float value01, string valueText, Color color)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, Label, GUILayout.Width(170f));
            Rect r = GUILayoutUtility.GetRect(220f, 36f, GUILayout.Width(220f), GUILayout.Height(36f));
            if (Event.current.type == EventType.Repaint)
            {
                Rect bar = new Rect(r.x, r.y + 11f, r.width, 16f);
                Color c = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.15f);
                GUI.DrawTexture(bar, white);
                GUI.color = color;
                GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(value01), bar.height), white);
                GUI.color = c;
            }
            GUILayout.Space(10f);
            GUILayout.Label(valueText, Small);
            GUILayout.EndHorizontal();
        }

        /// <summary>トラックのステータス6項目。</summary>
        public static void Stats(TruckStats st, PlayerState state)
        {
            StatRow("速度", st.SpeedBar, "最高 " + st.topSpeedKmh.ToString("F0") + " km/h", new Color(1f, 0.45f, 0.3f));
            StatRow("ハンドリング", st.handling / 100f, st.handling + " / 100", new Color(0.35f, 0.85f, 1f));
            StatRow("重量", st.MassBar, (st.massKg / 1000f).ToString("F2") + " t", new Color(0.75f, 0.75f, 0.8f));
            StatRow("かっこよさ", st.LooksBar, st.looks.ToString(), new Color(1f, 0.4f, 0.85f));
            StatRow("燃料", st.TankBar, state.fuel.ToString("F1") + " / " + st.tankLiters.ToString("F0") + " L", new Color(1f, 0.8f, 0.25f));
            StatRow("燃費", st.efficiency / 100f, st.efficiency + " / 100", new Color(0.4f, 1f, 0.5f));
        }

        public static string Yen(int v) { return (v < 0 ? "-" : "") + "¥" + Mathf.Abs(v).ToString("N0"); }
        public static string Signed(int v) { return (v >= 0 ? "+" : "") + v; }

        public static string Time(float sec)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(sec));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        public static string Fragility(float f)
        {
            if (f < 0.8f) return "丈夫";
            if (f < 1.5f) return "ふつう";
            return "とても壊れやすい";
        }
    }
}
