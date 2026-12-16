using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 盤の無い、扇の形の小さなメーター（帯・赤い範囲・目盛り）。車庫の燃料計などで、アイコンの横に置く。
    /// 角度は GaugeMesh と同じく「真上が 0 度、右回り」。既定は右に開く縦の扇（下が始まり、上が終わり）。
    /// 扇の軸は RectTransform の左のふち寄りの、高さの真ん中。目盛りの先まで RectTransform の高さに収まる大きさで描く。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class FanMeter : MaskableGraphic
    {
        [Header("範囲（真上が 0 度、右回り）")]
        [Tooltip("値が 0 のときの角度（165 は右下）")]
        public float startAngle = 165f;
        [Tooltip("値が 0 から 1 までに回る角度（マイナスは左回り＝下から上へ）")]
        public float sweep = -150f;

        [Header("帯")]
        public float bandWidth = 5f;
        public Color bandColor = new Color(1f, 1f, 1f, 0.28f);
        [Tooltip("赤い範囲の終わり（0〜1。0 からここまでを赤く）")]
        public float zoneTo = 0.15f;
        public Color zoneColor = new Color(0.9f, 0.18f, 0.16f, 1f);

        [Header("目盛り（帯の外側）")]
        public int tickCount = 5;
        public float tickGap = 2f;
        public float tickLength = 5f;
        public float tickWidth = 1.6f;
        public Color tickColor = new Color(0.85f, 0.87f, 0.9f, 1f);

        [Tooltip("扇の軸の、左のふちからの空き（針の中心のキャップの分）")]
        public float hubInset = 6f;

        /// <summary>扇の軸（RectTransform の中の位置）。</summary>
        public Vector2 Center
        {
            get
            {
                Rect r = rectTransform.rect;
                return new Vector2(r.xMin + hubInset, r.center.y);
            }
        }

        /// <summary>帯の外側の半径（目盛りの先まで高さに収まるように）。</summary>
        public float Radius
        {
            get
            {
                Rect r = rectTransform.rect;
                // 扇の両端の高さが一番高い。そこで目盛りの先が上下のふちに届くまで
                float reach = 0f;
                for (int i = 0; i <= 1; i++)
                    reach = Mathf.Max(reach, Mathf.Abs(GaugeMesh.Dir(AngleAt(i)).y));
                float outer = r.height * 0.5f / Mathf.Max(0.2f, reach);
                return Mathf.Max(4f, outer - tickGap - tickLength);
            }
        }

        public float AngleAt(float t) { return startAngle + sweep * t; }

        /// <summary>軸から角度 deg・帯の半径の frac 倍の位置（文字を置く場所）。</summary>
        public Vector2 PointAt(float deg, float frac) { return Center + GaugeMesh.Dir(deg) * (Radius * frac); }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Vector2 o = Center;
            float r = Radius;
            Color t = color;
            float a0 = AngleAt(0f), a1 = AngleAt(1f);
            GaugeMesh.Ring(vh, o, r - bandWidth, r, Mathf.Min(a0, a1), Mathf.Max(a0, a1), GaugeMesh.Tint(bandColor, t), GaugeMesh.Tint(bandColor, t));
            if (zoneTo > 0f)
            {
                float z = AngleAt(zoneTo);
                GaugeMesh.Ring(vh, o, r - bandWidth, r, Mathf.Min(a0, z), Mathf.Max(a0, z), GaugeMesh.Tint(zoneColor, t), GaugeMesh.Tint(zoneColor, t));
            }
            Color tc = GaugeMesh.Tint(tickColor, t);
            int n = Mathf.Max(2, tickCount);
            for (int i = 0; i < n; i++)
                GaugeMesh.Tick(vh, o, AngleAt((float)i / (n - 1)), r + tickGap, r + tickGap + tickLength, tickWidth, tc);
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            SetVerticesDirty();
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            SetVerticesDirty();
        }
#endif
    }
}
