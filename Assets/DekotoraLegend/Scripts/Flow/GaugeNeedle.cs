using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>計器の針（中心から上向きに描く。向きは RectTransform を回して変える）と中心のキャップ。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class GaugeNeedle : MaskableGraphic
    {
        [Tooltip("針の長さ（RectTransform の短いほうの辺の半分に対する割合）")]
        public float length = 0.8f;
        [Tooltip("中心から後ろに出る長さ（同じ割合）")]
        public float tail = 0.14f;
        public float width = 7f;
        public float hubRadius = 15f;
        public Color needleColor = new Color(1f, 0.36f, 0.12f, 1f);
        public Color hubColor = new Color(0.1f, 0.1f, 0.12f, 1f);
        public Color capColor = new Color(0.7f, 0.72f, 0.76f, 1f);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            Vector2 o = rect.center;
            float r = Mathf.Min(rect.width, rect.height) * 0.5f;
            Color t = color;
            Color nc = GaugeMesh.Tint(needleColor, t);
            Color tip = Color.Lerp(nc, Color.white, 0.25f);
            float w = width * 0.5f;
            // 根元が太く、先が細い針
            GaugeMesh.Quad(vh, o + new Vector2(-w, -tail * r), o + new Vector2(-w * 0.3f, length * r),
                o + new Vector2(w * 0.3f, length * r), o + new Vector2(w, -tail * r), nc, tip, tip, nc);
            GaugeMesh.SoftDisc(vh, o, hubRadius, GaugeMesh.Tint(hubColor, t), GaugeMesh.Tint(hubColor, t));
            GaugeMesh.SoftDisc(vh, o, hubRadius * 0.5f, GaugeMesh.Tint(Color.Lerp(capColor, Color.white, 0.4f), t), GaugeMesh.Tint(capColor, t));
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
