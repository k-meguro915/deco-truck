using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 計器盤のメーターフード：下の帯（高さ midHeight）と、左右の大きい計器を囲む丸い山をつないだ形。
    /// メッキの縁（border の太さ）と、内側の暗い盤を描く。真ん中を低くして、トラックの後ろの路面を見せる。
    /// 丸い山の中心は、RectTransform の左下の隅から測る（大きい計器の中心と同じ位置にする）。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class MeterHood : MaskableGraphic
    {
        [Tooltip("下の帯の高さ")]
        public float midHeight = 195f;
        [Tooltip("丸い山の中心（左下の隅から）")]
        public Vector2 leftCenter = new Vector2(175f, 150f);
        public Vector2 rightCenter = new Vector2(805f, 150f);
        [Tooltip("丸い山の半径")]
        public float radius = 150f;
        [Tooltip("メッキの縁の太さ")]
        public float border = 6f;
        public Color chromeColor = new Color(0.72f, 0.74f, 0.8f, 1f);
        public Color faceColor = new Color(0.03f, 0.035f, 0.05f, 1f);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            Vector2 o = r.min;   // 左下の隅
            Color chrome = chromeColor * color;
            Color face = faceColor * color;
            Shape(vh, o, r.width, 0f, chrome);
            Shape(vh, o, r.width, border, face);
        }

        /// <summary>帯と2つの丸い山（inset だけ内側に縮めた形）。重なるところは同じ色で塗るので、色は不透明にしておく。</summary>
        void Shape(VertexHelper vh, Vector2 o, float width, float inset, Color c)
        {
            Vector2 a = o + new Vector2(inset, inset);
            Vector2 b = o + new Vector2(width - inset, midHeight - inset);
            GaugeMesh.Quad(vh, a, new Vector2(a.x, b.y), b, new Vector2(b.x, a.y), c, c, c, c);
            float rr = radius - inset;
            if (rr <= 0f) return;
            // 帯より下にはみ出さないよう、山は上半分と、帯の高さまでの下の部分だけ描く
            foreach (Vector2 center in new[] { leftCenter, rightCenter })
            {
                Vector2 p = o + center;
                float below = Mathf.Clamp01((center.y - inset) / rr);           // 中心から帯の下の端までの高さ（半径に対する割合）
                float cut = Mathf.Acos(-below) * Mathf.Rad2Deg;               // 真上から測って、ここまで描けば下の端に届く
                GaugeMesh.Ring(vh, p, 0f, rr, -cut, cut, c, c);
            }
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
