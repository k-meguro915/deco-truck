using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>値から針の向きを決める。針は本物のように少し遅れてなめらかに追いかける。</summary>
    public class AnalogGauge : MonoBehaviour
    {
        [Tooltip("針（回す RectTransform。中心が回る中心）")]
        public RectTransform needle;
        public float min = 0f;
        public float max = 1f;
        [Tooltip("min のときの針の角度（真上が 0 度、右回り）")]
        public float startAngle = -135f;
        [Tooltip("min から max までに針が回る角度")]
        public float sweep = 270f;
        [Tooltip("針が値に追いつく速さ（大きいほど速い）")]
        public float response = 8f;

        float target, shown;
        bool started;

        /// <summary>今の針が指している値。</summary>
        public float Shown { get { return shown; } }

        /// <summary>針が指す値を変える（instant なら追いかけずにすぐその値に）。</summary>
        public void Set(float value, bool instant = false)
        {
            target = value;
            if (instant || !started)
            {
                shown = value;
                started = true;
                Apply();
            }
        }

        void Update()
        {
            if (!started) return;
            shown = Mathf.Lerp(shown, target, 1f - Mathf.Exp(-response * Time.unscaledDeltaTime));
            Apply();
        }

        void Apply()
        {
            if (needle == null) return;
            float t = Mathf.Clamp01(Mathf.InverseLerp(min, max, shown));
            needle.localRotation = Quaternion.Euler(0f, 0f, -(startAngle + sweep * t));
        }

        void OnValidate()
        {
            shown = Mathf.Clamp(shown, Mathf.Min(min, max), Mathf.Max(min, max));
            Apply();
        }
    }
}
