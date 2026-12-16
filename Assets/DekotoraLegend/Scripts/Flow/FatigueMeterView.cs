using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 車庫のハブの右下の体力：1 杯のコーヒーが減っていく（量 = 100 − 疲労）。下に「体力：残り○○%」。
    /// 部品はメニュー（GarageSceneBuilder）でシーンに置き、ここは値から量・湯気・色・点滅を決めるだけ。
    /// </summary>
    public class FatigueMeterView : MonoBehaviour
    {
        [SerializeField] CoffeeCup cup;
        [SerializeField] Text valueText;

        [Header("色")]
        public Color normalColor = new Color(0.92f, 0.93f, 0.95f, 1f);
        public Color tiredColor = new Color(1f, 0.72f, 0.2f, 1f);
        public Color limitColor = new Color(1f, 0.25f, 0.2f, 1f);
        [Tooltip("体力がこの割合より多いと湯気が立つ")]
        [Range(0f, 1f)] public float steamAbove = 0.6f;
        [Tooltip("疲労がこの値（%）以上で赤く点滅")]
        public float limitFatigue = 80f;
        [Tooltip("コーヒーの量が変わる速さ（大きいほど速い）")]
        public float response = 5f;

        float target = 1f, shown = 1f, fatigue;
        bool started;

        /// <summary>疲労（0〜100）を出す。instant なら量を追いかけさせずにすぐ合わせる。</summary>
        public void Show(float fatiguePercent, bool instant = false)
        {
            fatigue = Mathf.Clamp(fatiguePercent, 0f, 100f);
            target = 1f - fatigue / 100f;
            if (instant || !started)
            {
                shown = target;
                started = true;
            }
            if (valueText != null)
                valueText.text = "体力：残り" + Mathf.RoundToInt(100f - fatigue) + "%";
            Apply();
        }

        void Update()
        {
            if (!started) return;
            if (Mathf.Abs(shown - target) > 0.001f)
                shown = Mathf.Lerp(shown, target, 1f - Mathf.Exp(-response * Time.unscaledDeltaTime));
            Apply();
        }

        void Apply()
        {
            bool limit = fatigue >= limitFatigue;
            bool tired = fatigue >= Tuning.FatigueEffectStart;
            float blink = limit ? 0.55f + 0.45f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f * 0.9f) : 1f;
            if (cup != null)
            {
                bool dirty = Mathf.Abs(cup.level - shown) > 0.0005f;
                cup.level = shown;
                float s = Mathf.Clamp01((shown - steamAbove) / 0.15f);
                if (Mathf.Abs(cup.steam - s) > 0.001f) { cup.steam = s; dirty = true; }
                Color line = limit ? Color.Lerp(normalColor, limitColor, 0.5f + 0.5f * blink) : normalColor;
                if (cup.lineColor != line) { cup.lineColor = line; dirty = true; }
                if (dirty) cup.SetVerticesDirty();
            }
            if (valueText != null)
                valueText.color = limit ? limitColor * new Color(1f, 1f, 1f, 0.45f + 0.55f * blink) : tired ? tiredColor : normalColor;
        }
    }
}
