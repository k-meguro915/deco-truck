using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 桜の絵（画像は使わず、uGUI の図形で描く）。
    ///   branch オン：枝と 18 輪の花。Open が 0 から 1 へ進むと、左のつぼみから順に開いていく
    ///   branch オフ：花 1 輪（目標の段階の印）。Open が 1 で開き、0 でつぼみの色のまま
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class PetalBlossoms : MaskableGraphic
    {
        [Tooltip("枝に並んだ花（オフなら花 1 輪）")]
        public bool branch = true;
        [Range(0f, 1f)] [SerializeField] float open;

        public Color petalColor = new Color(1f, 0.76f, 0.87f);
        public Color coreColor = new Color(0.85f, 0.28f, 0.5f);
        public Color budColor = new Color(0.79f, 0.42f, 0.58f);
        public Color woodColor = new Color(0.42f, 0.28f, 0.27f);

        // 下絵の大きさ（横 560・縦 140、左上が原点）での、花の位置
        const float ArtW = 560f, ArtH = 140f, FlowerRadius = 27f;
        static readonly Vector2[] Flowers =
        {
            new Vector2(24, 40), new Vector2(62, 62), new Vector2(98, 36), new Vector2(138, 74), new Vector2(176, 54), new Vector2(212, 92),
            new Vector2(238, 60), new Vector2(276, 104), new Vector2(304, 66), new Vector2(326, 118), new Vector2(352, 86), new Vector2(388, 52),
            new Vector2(420, 80), new Vector2(450, 30), new Vector2(478, 64), new Vector2(506, 28), new Vector2(530, 88), new Vector2(536, 54),
        };

        /// <summary>咲き具合（0〜1）。見た目が変わるときだけ描き直す。</summary>
        public float Open
        {
            get { return open; }
            set
            {
                float v = Mathf.Round(Mathf.Clamp01(value) * 360f) / 360f;
                if (v == open) return;
                open = v;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            if (!branch)
            {
                Flower(vh, r.center, Mathf.Min(r.width, r.height) * 0.5f, open);
                return;
            }
            float k = Mathf.Min(r.width / ArtW, r.height / ArtH);
            Vector2 o = new Vector2(r.xMin, r.yMax);
            Wood(vh, o, k, 13f, 6f, new Vector2(0, 46), new Vector2(110, 34), new Vector2(200, 92), new Vector2(300, 74));
            Wood(vh, o, k, 9f, 4f, new Vector2(300, 74), new Vector2(410, 54), new Vector2(480, 44), new Vector2(556, 78));
            Wood(vh, o, k, 8f, 3f, new Vector2(190, 70), new Vector2(230, 120), new Vector2(270, 124), new Vector2(326, 122));
            Wood(vh, o, k, 7f, 3f, new Vector2(390, 60), new Vector2(420, 34), new Vector2(450, 26), new Vector2(506, 24));
            for (int i = 0; i < Flowers.Length; i++)
                Flower(vh, At(o, k, Flowers[i]), FlowerRadius * k, Mathf.Clamp01(open * Flowers.Length - i));
        }

        static Vector2 At(Vector2 o, float k, Vector2 p) { return new Vector2(o.x + p.x * k, o.y - p.y * k); }

        /// <summary>枝 1 本（4 点の曲線。w0 から w1 へ細くなる）。</summary>
        void Wood(VertexHelper vh, Vector2 o, float k, float w0, float w1, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            const int n = 14;
            Color col = woodColor * color;
            Vector2 p0 = Vector2.zero, n0 = Vector2.zero;
            for (int i = 0; i <= n; i++)
            {
                float t = (float)i / n, u = 1f - t;
                Vector2 p = At(o, k, a * (u * u * u) + b * (3f * u * u * t) + c * (3f * u * t * t) + d * (t * t * t));
                Vector2 v = (b - a) * (u * u) + (c - b) * (2f * u * t) + (d - c) * (t * t);
                Vector2 side = new Vector2(v.y, v.x).normalized * (Mathf.Lerp(w0, w1, t) * 0.5f * k);
                if (i > 0) GaugeMesh.Quad(vh, p0 - n0, p - side, p + side, p0 + n0, col, col, col, col);
                p0 = p;
                n0 = side;
            }
        }

        /// <summary>花 1 輪。bloom が 0 ならつぼみ、1 なら満開。</summary>
        void Flower(VertexHelper vh, Vector2 c, float r, float bloom)
        {
            float s = Mathf.SmoothStep(0f, 1f, bloom);
            Color petal = Color.Lerp(budColor, petalColor, s) * color;
            for (int i = 0; i < 5; i++)
                Disc(vh, c + GaugeMesh.Dir(i * 72f) * (r * Mathf.Lerp(0.14f, 0.55f, s)), r * Mathf.Lerp(0.24f, 0.45f, s), petal);
            Disc(vh, c, r * 0.22f, Color.Lerp(budColor, coreColor, s) * color);
        }

        /// <summary>ふちを少しぼかした丸。</summary>
        static void Disc(VertexHelper vh, Vector2 c, float r, Color col)
        {
            const int n = 14;
            Color clear = col;
            clear.a = 0f;
            int first = vh.currentVertCount;
            vh.AddVert(c, col, Vector4.zero);
            for (int i = 0; i < n; i++)
            {
                Vector2 d = GaugeMesh.Dir(i * 360f / n);
                vh.AddVert(c + d * r, col, Vector4.zero);
                vh.AddVert(c + d * (r + 1.2f), clear, Vector4.zero);
            }
            for (int i = 0; i < n; i++)
            {
                int a = first + 1 + i * 2, b = first + 1 + (i + 1) % n * 2;
                vh.AddTriangle(first, a, b);
                vh.AddTriangle(a, a + 1, b + 1);
                vh.AddTriangle(a, b + 1, b);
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
