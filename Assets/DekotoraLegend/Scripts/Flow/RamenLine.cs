using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// デジタコの下（カセットの行のさらに下）の、出前ラーメンの液晶：
    ///   1段目「出前 → 海老名SA　3.2km」、2段目「揺れ」と 10 個の目盛り（緑 4・黄 3・赤 3）。
    /// 揺れが 7 割を超えると、点いている目盛りが点滅する。運び終えた・こぼしたときは、しばらくその結果を出して消える。
    /// 中身は DriveEvents（RamenShown・RamenStop・RamenKm・RamenShake）を見る。events は DriveScene が入れる。
    /// 組み立ては「シーンツール → 走行（町） → UI を作る」（DriveSceneBuilder.BuildRamenLine）。
    /// </summary>
    public class RamenLine : MonoBehaviour
    {
        [HideInInspector] public DriveEvents events;

        [Tooltip("中身（運んでいないときはこれごと隠す）")]
        public GameObject body;
        [Tooltip("「→ 海老名SA」。運び終えた・こぼしたときは結果の文")]
        public Text routeText;
        [Tooltip("運ぶ先までの残り（km）")]
        public Text kmText;
        [Tooltip("揺れの目盛り（左から 10 個）")]
        public Graphic[] segments;

        [Header("色")]
        public Color green = new Color(0.31f, 0.88f, 0.49f, 1f);
        public Color amber = new Color(0.94f, 0.69f, 0.19f, 1f);
        public Color red = new Color(1f, 0.3f, 0.25f, 1f);
        [Tooltip("点いていない目盛り")]
        public Color off = new Color(0.16f, 0.09f, 0.07f, 1f);
        public Color text = new Color(0.79f, 0.96f, 0.81f, 1f);

        [Tooltip("目盛りの色の分かれ目（この数までが緑、次の分かれ目までが黄、残りが赤）")]
        public int greenCount = 4, amberCount = 3;
        [Tooltip("これより揺れると、点いている目盛りが点滅する（0〜1）")]
        public float blinkFrom = 0.7f;

        void LateUpdate()
        {
            DriveEvents.RamenView v = events != null ? events.RamenShown : DriveEvents.RamenView.None;
            if (body != null && body.activeSelf != (v != DriveEvents.RamenView.None)) body.SetActive(v != DriveEvents.RamenView.None);
            if (v == DriveEvents.RamenView.None) return;

            if (v == DriveEvents.RamenView.Carrying)
            {
                Set(routeText, "→ " + events.RamenStop, text);
                Set(kmText, events.RamenKm.ToString("F1") + "km", Color.white);
                ShowShake(events.RamenShake);
            }
            else if (v == DriveEvents.RamenView.Done)
            {
                Set(routeText, "運びきった！", green);
                Set(kmText, "", Color.white);
                ShowShake(0f);
            }
            else
            {
                Set(routeText, "こぼれた…", red);
                Set(kmText, "", Color.white);
                ShowShake(1f);
            }
        }

        void ShowShake(float f)
        {
            if (segments == null) return;
            int n = segments.Length;
            int lit = Mathf.Clamp(Mathf.CeilToInt(f * n - 0.001f), 0, n);
            bool blinkOff = f > blinkFrom && f < 1f && Mathf.Repeat(Time.unscaledTime * 4f, 1f) < 0.35f;
            for (int i = 0; i < n; i++)
            {
                if (segments[i] == null) continue;
                Color c = i < greenCount ? green : i < greenCount + amberCount ? amber : red;
                segments[i].color = i < lit && !blinkOff ? c : off;
            }
        }

        static void Set(Text t, string s, Color c)
        {
            if (t == null) return;
            if (t.text != s) t.text = s;
            t.color = c;
        }
    }
}
