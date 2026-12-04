using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>ステータス1項目（名前・バー・数字。プレハブ StatRow）。</summary>
    public class StatRowView : MonoBehaviour
    {
        public UnityEngine.UI.Text nameText;
        [Tooltip("バーの中身。横の長さ（右端のアンカー）を値に合わせて変える")]
        public RectTransform fill;
        public UnityEngine.UI.Text valueText;

        public void Set(float value01, string valueLabel)
        {
            if (fill != null)
            {
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = new Vector2(Mathf.Clamp01(value01), 1f);
                fill.offsetMin = Vector2.zero;
                fill.offsetMax = Vector2.zero;
            }
            if (valueText != null) valueText.text = valueLabel;
        }
    }
}
