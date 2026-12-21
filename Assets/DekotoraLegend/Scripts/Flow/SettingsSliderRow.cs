using UnityEngine;
using Text = UnityEngine.UI.Text;
using Slider = UnityEngine.UI.Slider;

namespace DekotoraLegend
{
    /// <summary>
    /// 設定画面の 1 行（名前・スライダー・値）。key の設定（GameSettings）を出し、動かすとすぐ変える。
    /// 行を足すときは、プレハブの行を複製して key を変えるか、SettingsUiBuilder の Items に足して「設定画面 → 足りない項目を足す」。
    /// </summary>
    public class SettingsSliderRow : MonoBehaviour
    {
        [SerializeField] SettingKey key;
        [SerializeField] Text label;
        [SerializeField] Slider slider;
        [SerializeField] Text valueText;

        public SettingKey Key { get { return key; } }
        public Slider Slider { get { return slider; } }

        void Awake()
        {
            if (slider != null) slider.onValueChanged.AddListener(OnSlider);
        }

        void OnEnable() { Refresh(); }

        /// <summary>今の設定の値をスライダーと文字に出す。</summary>
        public void Refresh()
        {
            if (slider == null) return;
            slider.minValue = GameSettings.Min(key);
            slider.maxValue = GameSettings.Max(key);
            slider.SetValueWithoutNotify(GameSettings.Get(key));
            ShowValue();
        }

        void OnSlider(float v)
        {
            GameSettings.Set(key, v);
            ShowValue();
        }

        void ShowValue()
        {
            if (valueText != null) valueText.text = GameSettings.Format(key, GameSettings.Get(key));
        }
    }
}
