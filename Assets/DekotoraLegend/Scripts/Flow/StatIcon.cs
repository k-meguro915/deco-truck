using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 数字の横に付ける小さい印（盾＝信頼度・星＝人気度）。絵の素材を使わず、枠の大きさに合わせて描く。
    /// 盾の中のチェックは markColor（下地と同じ暗い色）で描く。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class StatIcon : MaskableGraphic
    {
        public enum Kind { Shield, Star }

        public Kind kind = Kind.Shield;
        [Tooltip("盾の中のチェックの色")]
        public Color markColor = new Color(0.07f, 0.08f, 0.115f, 1f);

        // 盾の右半分（上の真ん中 → 下の先。左は折り返す）。24×24 の枠で、y は下向き
        static readonly Vector2[] ShieldRight =
        {
            new Vector2(12f, 2f), new Vector2(21f, 5f), new Vector2(21f, 12f), new Vector2(20f, 15.5f),
            new Vector2(18f, 18.5f), new Vector2(15.3f, 20.6f), new Vector2(12f, 22f),
        };

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Vector2 center = new Vector2(12f, 12f);
            if (kind == Kind.Star)
            {
                Vector2[] p = new Vector2[10];
                Vector2 c = new Vector2(12f, 12.6f);
                for (int i = 0; i < 10; i++)
                {
                    float a = Mathf.PI * i / 5f, r = i % 2 == 0 ? 11.5f : 5.2f;
                    p[i] = c + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * r;
                }
                Fan(vh, c, p);
                return;
            }
            int n = ShieldRight.Length;
            Vector2[] s = new Vector2[n * 2 - 2];
            for (int i = 0; i < n; i++) s[i] = ShieldRight[i];
            for (int i = 1; i < n - 1; i++) s[n - 1 + i] = new Vector2(24f - ShieldRight[n - 1 - i].x, ShieldRight[n - 1 - i].y);
            Fan(vh, center, s);
            Line(vh, new Vector2(7f, 11.6f), new Vector2(11.2f, 15.8f), 2.6f);
            Line(vh, new Vector2(10.4f, 15.6f), new Vector2(17f, 8.8f), 2.6f);
        }

        void Fan(VertexHelper vh, Vector2 c, Vector2[] p)
        {
            int first = vh.currentVertCount;
            Add(vh, c, color);
            foreach (Vector2 v in p) Add(vh, v, color);
            for (int i = 0; i < p.Length; i++) vh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % p.Length);
        }

        void Line(VertexHelper vh, Vector2 a, Vector2 b, float w)
        {
            Vector2 d = (b - a).normalized * w * 0.5f, side = new Vector2(-d.y, d.x);
            int first = vh.currentVertCount;
            Color c = markColor;
            c.a *= color.a;
            Add(vh, a + side, c);
            Add(vh, b + side, c);
            Add(vh, b - side, c);
            Add(vh, a - side, c);
            vh.AddTriangle(first, first + 1, first + 2);
            vh.AddTriangle(first, first + 2, first + 3);
        }

        /// <summary>24×24 の枠（y は下向き）の点を、この部品の枠に合わせて足す。</summary>
        void Add(VertexHelper vh, Vector2 p, Color c)
        {
            Rect r = GetPixelAdjustedRect();
            float s = Mathf.Min(r.width, r.height) / 24f;
            vh.AddVert(new Vector3(r.center.x + (p.x - 12f) * s, r.center.y - (p.y - 12f) * s), c, Vector4.zero);
        }
    }
}
