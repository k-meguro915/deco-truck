using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 車体の損傷：横から見たトラックの線画に、損傷が増えるほどひびが入る。画像は使わず、uGUI の図形で描く。
    /// cracks（0〜1）でひびの量。ひびは決まった順に 1 本ずつ伸びる（途中の 1 本は途中まで）。
    /// 絵は 84×52 の升目で決め、RectTransform に収まるように縮める。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class TruckCracks : MaskableGraphic
    {
        [Range(0f, 1f)] public float cracks;

        [Header("色（color を掛ける）")]
        public Color lineColor = new Color(0.92f, 0.93f, 0.95f, 1f);
        public Color crackColor = new Color(1f, 0.72f, 0.2f, 1f);
        public Color wheelFill = new Color(0.08f, 0.08f, 0.1f, 1f);

        [Header("太さ（升目 84×52 での値）")]
        public float lineWidth = 3f;
        public float crackWidth = 2f;

        const float GridW = 84f, GridH = 52f;

        // ひび（出る順）。升目の座標（左上が 0,0、下向きが +）
        static readonly Vector2[][] CrackPaths =
        {
            new[] { new Vector2(20, 12), new Vector2(26, 20), new Vector2(22, 26), new Vector2(29, 34) },
            new[] { new Vector2(40, 12), new Vector2(35, 21), new Vector2(41, 27), new Vector2(37, 37) },
            new[] { new Vector2(60, 23), new Vector2(66, 29), new Vector2(63, 37) },
            new[] { new Vector2(10, 21), new Vector2(15, 27), new Vector2(11, 35) },
            new[] { new Vector2(47, 25), new Vector2(52, 31), new Vector2(48, 37) },
            new[] { new Vector2(30, 12), new Vector2(32, 18), new Vector2(28, 23) },
        };

        Vector2 origin;
        float scale;

        Vector2 P(float x, float y) { return origin + new Vector2(x * scale, -y * scale); }
        Vector2 P(Vector2 g) { return P(g.x, g.y); }

        static void Line(VertexHelper vh, Vector2 a, Vector2 b, float w, Color c)
        {
            Vector2 d = b - a;
            if (d.sqrMagnitude < 1e-6f) return;
            Vector2 n = new Vector2(-d.y, d.x).normalized * (w * 0.5f);
            Vector2 e = d.normalized * (w * 0.5f);   // 端を少し伸ばして、角のすき間をふさぐ
            GaugeMesh.Quad(vh, a - e - n, a - e + n, b + e + n, b + e - n, c, c, c, c);
        }

        void Poly(VertexHelper vh, Vector2[] g, float w, Color c, bool closed)
        {
            for (int i = 0; i + 1 < g.Length; i++) Line(vh, P(g[i]), P(g[i + 1]), w, c);
            if (closed) Line(vh, P(g[g.Length - 1]), P(g[0]), w, c);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            scale = Mathf.Min(r.width / GridW, r.height / GridH);
            origin = new Vector2(r.center.x - GridW * scale * 0.5f, r.center.y + GridH * scale * 0.5f);
            Color t = color;
            Color line = GaugeMesh.Tint(lineColor, t);
            float lw = lineWidth * scale;

            // 荷台と運転席
            Poly(vh, new[] { new Vector2(4, 10), new Vector2(54, 10), new Vector2(54, 40), new Vector2(4, 40) }, lw, line, true);
            Poly(vh, new[] { new Vector2(57, 20), new Vector2(72, 20), new Vector2(80, 30), new Vector2(80, 40), new Vector2(57, 40) }, lw, line, true);

            // ひび（荷台・運転席の線より上、タイヤより下）
            float k = Mathf.Clamp01(cracks) * CrackPaths.Length;
            Color cc = GaugeMesh.Tint(crackColor, t);
            float cw = crackWidth * scale;
            for (int i = 0; i < CrackPaths.Length && k > 0f; i++, k -= 1f)
            {
                Vector2[] path = CrackPaths[i];
                float part = Mathf.Clamp01(k);
                float total = 0f;
                for (int j = 0; j + 1 < path.Length; j++) total += Vector2.Distance(path[j], path[j + 1]);
                float left = total * part;
                for (int j = 0; j + 1 < path.Length && left > 0f; j++)
                {
                    float seg = Vector2.Distance(path[j], path[j + 1]);
                    Vector2 end = seg <= left ? path[j + 1] : Vector2.Lerp(path[j], path[j + 1], left / seg);
                    Line(vh, P(path[j]), P(end), cw, cc);
                    left -= seg;
                }
            }

            // タイヤ（中を塗って、下の線を隠す）
            float wr = 5f * scale;
            foreach (Vector2 g in new[] { new Vector2(16, 44), new Vector2(66, 44) })
            {
                Vector2 c = P(g);
                GaugeMesh.Ring(vh, c, 0f, wr, 0f, 360f, GaugeMesh.Tint(wheelFill, t), GaugeMesh.Tint(wheelFill, t));
                GaugeMesh.Ring(vh, c, wr - lw * 0.5f, wr + lw * 0.5f, 0f, 360f, line, line);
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
