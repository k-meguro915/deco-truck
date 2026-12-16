using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 1 杯のコーヒー（体力の残り）。画像は使わず、uGUI の図形で描く：カップの線・中のコーヒー・取っ手・受け皿・湯気。
    /// level（0〜1）がコーヒーの量。steam（0〜1）で湯気の濃さ。湯気はゆらゆら動く。
    /// カップは RectTransform の下のほうに、湯気はその上に描く。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class CoffeeCup : MaskableGraphic
    {
        [Range(0f, 1f)] public float level = 1f;
        [Range(0f, 1f)] public float steam = 1f;

        [Header("色（color を掛ける）")]
        public Color lineColor = new Color(0.92f, 0.93f, 0.95f, 1f);
        public Color coffeeColor = new Color(0.7f, 0.42f, 0.18f, 1f);
        public Color steamColor = new Color(0.85f, 0.87f, 0.9f, 0.7f);

        [Header("形")]
        public float lineWidth = 3f;
        [Tooltip("カップ（受け皿まで）が占める高さの割合。残りが湯気")]
        [Range(0.4f, 1f)] public float cupHeight = 0.66f;

        float phase;

        void Update()
        {
            if (steam <= 0.01f) return;
            phase += Time.unscaledDeltaTime;
            SetVerticesDirty();   // 湯気をゆらす
        }

        /// <summary>線（a から b、太さ w）。</summary>
        static void Line(VertexHelper vh, Vector2 a, Vector2 b, float w, Color c)
        {
            Vector2 d = b - a;
            if (d.sqrMagnitude < 1e-6f) return;
            Vector2 n = new Vector2(-d.y, d.x).normalized * (w * 0.5f);
            GaugeMesh.Quad(vh, a - n, a + n, b + n, b - n, c, c, c, c);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            Color t = color;
            Color line = GaugeMesh.Tint(lineColor, t);
            Color coffee = GaugeMesh.Tint(coffeeColor, t);

            float lw = lineWidth;
            float cupH = r.height * cupHeight;
            float handle = cupH * 0.2f;                       // 取っ手の出っ張り
            float topW = Mathf.Min(r.width - handle * 2f - lw * 2f, cupH * 1.05f);
            float botW = topW * 0.8f;
            float cx = r.center.x - handle * 0.5f;
            float saucerY = r.yMin + lw * 0.5f;
            float y0 = r.yMin + lw * 2.2f;                    // カップの底
            float y1 = r.yMin + cupH;                         // カップのふち

            Vector2 bl = new Vector2(cx - botW * 0.5f, y0), br = new Vector2(cx + botW * 0.5f, y0);
            Vector2 tl = new Vector2(cx - topW * 0.5f, y1), tr = new Vector2(cx + topW * 0.5f, y1);

            // 中のコーヒー（線の内側。底から level の高さまで）
            float inset = lw * 0.5f;
            float inner0 = y0 + inset, inner1 = y1 - inset * 0.2f;
            if (level > 0.001f)
            {
                float yl = Mathf.Lerp(inner0, inner1, Mathf.Clamp01(level));
                float wAt0 = Mathf.Lerp(botW, topW, Mathf.InverseLerp(y0, y1, inner0)) - lw * 1.6f;
                float wAtL = Mathf.Lerp(botW, topW, Mathf.InverseLerp(y0, y1, yl)) - lw * 1.6f;
                GaugeMesh.Quad(vh, new Vector2(cx - wAt0 * 0.5f, inner0), new Vector2(cx - wAtL * 0.5f, yl),
                    new Vector2(cx + wAtL * 0.5f, yl), new Vector2(cx + wAt0 * 0.5f, inner0), coffee, coffee, coffee, coffee);
                // 面のつや（上のふちに少し明るい線）
                Color hi = Color.Lerp(coffee, Color.white, 0.25f);
                Line(vh, new Vector2(cx - wAtL * 0.5f, yl - 1f), new Vector2(cx + wAtL * 0.5f, yl - 1f), 2f, hi);
            }

            // カップの線（左・右・底）
            Line(vh, bl, tl, lw, line);
            Line(vh, br, tr, lw, line);
            Line(vh, bl - new Vector2(lw * 0.5f, 0f), br + new Vector2(lw * 0.5f, 0f), lw, line);
            // 取っ手（右の半分の輪）
            Vector2 hc = new Vector2(Mathf.Lerp(br.x, tr.x, 0.55f), Mathf.Lerp(y0, y1, 0.55f));
            float hr = handle;
            GaugeMesh.Ring(vh, hc, hr - lw * 0.5f, hr + lw * 0.5f, 0f, 180f, line, line);
            // 受け皿
            float sw = topW * 1.25f;
            Line(vh, new Vector2(cx - sw * 0.5f, saucerY), new Vector2(cx + sw * 0.5f, saucerY), lw, line);

            // 湯気（2 本のゆらゆらした線）
            if (steam > 0.01f)
            {
                Color sc = GaugeMesh.Tint(steamColor, t);
                sc.a *= steam;
                float sy0 = y1 + lw * 1.5f, sy1 = r.yMax - 1f;
                for (int k = 0; k < 2; k++)
                {
                    float sx = cx + (k == 0 ? -0.18f : 0.18f) * topW;
                    const int segs = 10;
                    Vector2 prev = Vector2.zero;
                    for (int i = 0; i <= segs; i++)
                    {
                        float u = (float)i / segs;
                        float y = Mathf.Lerp(sy0, sy1, u);
                        float x = sx + Mathf.Sin(u * 6.2f + phase * 2.4f + k * 1.7f) * topW * 0.08f;
                        Vector2 p = new Vector2(x, y);
                        Color c = sc;
                        c.a *= Mathf.Sin(u * Mathf.PI);   // 根元と先は薄く
                        if (i > 0) Line(vh, prev, p, 2f, c);
                        prev = p;
                    }
                }
            }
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
