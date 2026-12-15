using System;
using UnityEngine;
using Text = UnityEngine.UI.Text;
using Slider = UnityEngine.UI.Slider;

namespace DekotoraLegend
{
    /// <summary>
    /// リプレイの画面（下の帯：再生バー・時間・速さ・視点・操作説明）。
    /// シーンに置いた UI（メニュー「デコトラ・レジェンド → 走行（町）の UI を作る」で作る）に値を入れるだけ。
    /// 再生バーを動かすと Seeked（0〜1）を出す。
    /// </summary>
    public class ReplayView : MonoBehaviour
    {
        [SerializeField] Slider seek;
        [SerializeField] Text timeText;
        [SerializeField] Text stateText;
        [SerializeField] Text viewText;
        [SerializeField] Text helpText;
        [Tooltip("再生・一時停止のボタンの文字")]
        [SerializeField] Text playLabel;

        public event Action<float> Seeked;

        const string PadHelp = "A：再生・一時停止　十字←/→：5秒戻す・進める　十字↑/↓：速さ　X：視点　＋：撮影モード　B：終わる\n右スティック：回す　ZR/ZL：画角";

        void Awake()
        {
            if (seek != null) seek.onValueChanged.AddListener(v => { if (Seeked != null) Seeked(v); });
        }

        /// <summary>adjust は画角・傾き・ぼかしの値、keyHelp はキーボードの操作説明（視点ごとに変わる）。</summary>
        public void Show(float time, float duration, bool playing, float speed, string view, string adjust, string keyHelp)
        {
            if (seek != null) seek.SetValueWithoutNotify(duration > 0f ? time / duration : 0f);
            SetText(timeText, FlowUI.Time(time) + " / " + FlowUI.Time(duration));
            string sp = speed < 1f ? "1/" + Mathf.RoundToInt(1f / speed) : speed.ToString("0");
            SetText(stateText, (playing ? "再生中" : "一時停止") + "　×" + sp + "　　<size=20><color=#c8ccd8>" + adjust + "</color></size>");
            SetText(playLabel, playing ? "一時停止" : "再生");
            SetText(viewText, "視点：" + view);
            SetText(helpText, GameInput.PadConnected ? PadHelp : keyHelp);
        }

        static void SetText(Text t, string s)
        {
            if (t != null && t.text != s) t.text = s;
        }
    }
}
