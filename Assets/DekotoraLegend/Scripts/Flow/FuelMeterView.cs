using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 車庫のハブの右下の燃料計：縦の扇のメーター（下が E、上が F）と針、そのすぐ右に小さい給油機、下に「今 / 上限」。
    /// 部品はメニュー（GarageSceneBuilder）でシーンに置き、ここは値から針・色・点滅を決めるだけ。
    /// 針と E・F の文字の位置は、扇の大きさ（FanMeter）に合わせてここで置く。
    /// </summary>
    public class FuelMeterView : MonoBehaviour
    {
        [SerializeField] Image icon;
        [SerializeField] FanMeter meter;
        [Tooltip("針（GaugeNeedle。回す中心は RectTransform の真ん中）")]
        [SerializeField] GaugeNeedle needle;
        [SerializeField] AnalogGauge gauge;
        [SerializeField] Text valueText;
        [SerializeField] Text emptyLabel;
        [SerializeField] Text fullLabel;

        [Header("色")]
        public Color iconColor = new Color(0.92f, 0.93f, 0.95f, 1f);
        public Color okColor = new Color(0.3f, 0.85f, 0.55f, 1f);
        public Color lowColor = new Color(1f, 0.72f, 0.2f, 1f);
        public Color emptyColor = new Color(1f, 0.25f, 0.2f, 1f);
        [Tooltip("この割合より多いと緑")]
        [Range(0f, 1f)] public float okAbove = 0.5f;
        [Tooltip("この割合より少ないと赤く点滅（メーターの赤い範囲と同じにする）")]
        [Range(0f, 1f)] public float emptyBelow = 0.15f;

        float ratio = 1f;
        bool placed;

        void Awake()
        {
            // アイコンは画像の形だけ使い、色で塗る（画像は直さない）
            if (icon != null)
            {
                Shader s = Resources.Load<Shader>("Shaders/UIIconTint");
                if (s == null) s = Shader.Find("Dekotora/UIIconTint");
                if (s != null) icon.material = new Material(s);
            }
        }

        void OnEnable() { Place(); }

        /// <summary>針と E・F の文字を、扇に合わせて置く。</summary>
        void Place()
        {
            if (meter == null) return;
            Canvas.ForceUpdateCanvases();
            float r = meter.Radius;
            if (r <= 0f) return;
            RectTransform mrt = meter.rectTransform;
            if (needle != null)
            {
                RectTransform nrt = needle.rectTransform;
                nrt.SetParent(mrt, false);
                nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 0.5f);
                nrt.pivot = new Vector2(0.5f, 0.5f);
                nrt.anchoredPosition = meter.Center - mrt.rect.center;
                nrt.sizeDelta = new Vector2(r * 2f, r * 2f);
                needle.length = Mathf.Max(0.3f, (r - meter.bandWidth - 2f) / r);
                needle.SetVerticesDirty();
            }
            if (gauge != null)
            {
                gauge.min = 0f;
                gauge.max = 1f;
                gauge.startAngle = meter.startAngle;
                gauge.sweep = meter.sweep;
            }
            PlaceLabel(emptyLabel, meter.AngleAt(0f) - meter.sweep * 0.12f);
            PlaceLabel(fullLabel, meter.AngleAt(1f) + meter.sweep * 0.12f);
            placed = true;
        }

        void PlaceLabel(Text t, float deg)
        {
            if (t == null) return;
            RectTransform mrt = meter.rectTransform;
            RectTransform rt = t.rectTransform;
            rt.SetParent(mrt, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = meter.PointAt(deg, 0.58f) - mrt.rect.center;
        }

        /// <summary>燃料を出す（今の量・タンクの大きさ L）。instant なら針を追いかけさせずにすぐ合わせる。</summary>
        public void Show(float liters, float tank, bool instant = false)
        {
            if (!placed) Place();
            ratio = tank > 0f ? Mathf.Clamp01(liters / tank) : 0f;
            if (gauge != null) gauge.Set(ratio, instant);
            if (valueText != null)
                valueText.text = liters.ToString("F1") + "<size=" + Mathf.RoundToInt(valueText.fontSize * 0.75f) + "><color=#aab0bb> / "
                    + tank.ToString("F0") + "L</color></size>";
            Tint();
        }

        void Update()
        {
            if (ratio < emptyBelow) Tint();   // 点滅
        }

        void Tint()
        {
            Color c = ratio >= okAbove ? okColor : ratio >= emptyBelow ? lowColor : emptyColor;
            bool empty = ratio < emptyBelow;
            float blink = empty ? 0.55f + 0.45f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f * 0.9f) : 1f;
            if (needle != null) needle.needleColor = c;
            if (needle != null) needle.SetVerticesDirty();
            if (icon != null) icon.color = empty ? Color.Lerp(iconColor, emptyColor, 0.5f + 0.5f * blink) * new Color(1f, 1f, 1f, 0.45f + 0.55f * blink) : iconColor;
            if (valueText != null) valueText.color = empty ? emptyColor : iconColor;
        }
    }
}
