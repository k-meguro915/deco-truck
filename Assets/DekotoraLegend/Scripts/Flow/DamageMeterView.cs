using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 車庫のハブの右下の車体：トラックの線画に、損傷が増えるほどひびが入る。下に「車体：○○%」（100 − 損傷）。
    /// 部品はメニュー（GarageSceneBuilder）でシーンに置き、ここは値からひび・色・点滅を決めるだけ。
    /// 黄色・赤の境目は、出発前の確認カードと同じ（30%、エンジン警告の 60%）。
    /// </summary>
    public class DamageMeterView : MonoBehaviour
    {
        [SerializeField] TruckCracks truck;
        [SerializeField] Text valueText;

        [Header("色")]
        public Color normalColor = new Color(0.92f, 0.93f, 0.95f, 1f);
        public Color cautionColor = new Color(1f, 0.72f, 0.2f, 1f);
        public Color badColor = new Color(1f, 0.25f, 0.2f, 1f);
        [Tooltip("損傷がこの値（%）以上で黄色")]
        public float cautionDamage = 30f;
        [Tooltip("ひびが全部入る損傷（%）")]
        public float fullCrackDamage = 90f;

        float damage;
        bool shown;

        /// <summary>損傷（0〜100）を出す。</summary>
        public void Show(float damagePercent)
        {
            damage = Mathf.Clamp(damagePercent, 0f, 100f);
            shown = true;
            if (valueText != null) valueText.text = "車体：" + Mathf.RoundToInt(100f - damage) + "%";
            Apply();
        }

        void Update()
        {
            if (shown && damage >= DriveMeters.EngineWarnDamage) Apply();   // 点滅
        }

        void Apply()
        {
            bool bad = damage >= DriveMeters.EngineWarnDamage;
            bool caution = damage >= cautionDamage;
            float blink = bad ? 0.55f + 0.45f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f * 0.9f) : 1f;
            if (truck != null)
            {
                truck.cracks = fullCrackDamage > 0f ? Mathf.Clamp01(damage / fullCrackDamage) : 0f;
                truck.crackColor = bad ? badColor : cautionColor;
                truck.lineColor = bad ? Color.Lerp(normalColor, badColor, 0.5f + 0.5f * blink) : normalColor;
                truck.SetVerticesDirty();
            }
            if (valueText != null)
                valueText.color = bad ? badColor * new Color(1f, 1f, 1f, 0.45f + 0.55f * blink) : caution ? cautionColor : normalColor;
        }
    }
}
