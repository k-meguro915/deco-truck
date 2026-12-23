using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 依頼一覧の荷物の絵（箱・魚・精密機器・割れ物・冷凍）と鍵。絵の素材を使わず、線で描く。
    /// 線の外側を半透明にぼかして、ギザギザを目立たなくしている。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class CargoIcon : MaskableGraphic
    {
        [SerializeField] CargoKind kind = CargoKind.Box;
        [Tooltip("線の太さ（24×24 の枠での大きさ）")]
        public float lineWidth = 1.8f;

        public CargoKind Kind
        {
            get { return kind; }
            set { if (kind == value) return; kind = value; SetVerticesDirty(); }
        }

        // 24×24 の枠（y は下向き）の折れ線。x,y を順に並べる
        static readonly float[] BoxOuter = { 3, 7.5f, 12, 2.5f, 21, 7.5f, 21, 16.5f, 12, 21.5f, 3, 16.5f };
        static readonly float[] Fish = { 2, 12, 4.5f, 8.8f, 8, 7.2f, 11.5f, 7.4f, 14.5f, 8.9f, 17, 11, 22, 7, 22, 17, 17, 13, 14.5f, 15.1f, 11.5f, 16.6f, 8, 16.8f, 4.5f, 15.2f };
        static readonly float[] ChipOuter = { 6, 6, 18, 6, 18, 18, 6, 18 };
        static readonly float[] ChipInner = { 10, 10, 14, 10, 14, 14, 10, 14 };
        static readonly float[] Cup = { 7, 3, 17, 3, 16.2f, 10, 14.6f, 12.8f, 12, 14, 9.4f, 12.8f, 7.8f, 10 };
        static readonly float[] LockBody = { 5, 11, 19, 11, 19, 21, 5, 21 };
        static readonly float[] LockArch = { 8, 11, 8, 7, 9.2f, 4.2f, 12, 3, 14.8f, 4.2f, 16, 7, 16, 11 };

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            switch (kind)
            {
                case CargoKind.Fish:
                    Path(vh, true, Fish);
                    Path(vh, false, 6.3f, 11.2f, 7.5f, 11.2f);
                    break;
                case CargoKind.Precision:
                    Path(vh, true, ChipOuter);
                    Path(vh, true, ChipInner);
                    for (int i = 0; i < 2; i++)
                    {
                        float p = i == 0 ? 9.2f : 14.8f;
                        Path(vh, false, p, 2, p, 5.1f);
                        Path(vh, false, p, 18.9f, p, 22);
                        Path(vh, false, 2, p, 5.1f, p);
                        Path(vh, false, 18.9f, p, 22, p);
                    }
                    break;
                case CargoKind.Fragile:
                    Path(vh, true, Cup);
                    Path(vh, false, 12, 14.9f, 12, 20.1f);
                    Path(vh, false, 7.5f, 21, 16.5f, 21);
                    break;
                case CargoKind.Frozen:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = Mathf.PI * i / 3f;
                        Vector2 d = new Vector2(Mathf.Sin(a), -Mathf.Cos(a)), n = new Vector2(-d.y, d.x), c = new Vector2(12f, 12f);
                        Vector2 tip = c + d * 10f, fork = c + d * 6.2f, l = c + d * 8.8f + n * 2.8f, r = c + d * 8.8f - n * 2.8f;
                        Path(vh, false, 12, 12, tip.x, tip.y);
                        Path(vh, false, l.x, l.y, fork.x, fork.y, r.x, r.y);
                    }
                    break;
                case CargoKind.Lock:
                    Path(vh, true, LockBody);
                    Path(vh, false, LockArch);
                    break;
                default:
                    Path(vh, true, BoxOuter);
                    Path(vh, false, 3.6f, 7.9f, 12, 12.5f, 20.4f, 7.9f);
                    Path(vh, false, 12, 12.5f, 12, 20.6f);
                    break;
            }
        }

        /// <summary>折れ線を1本描く（角はとがらせてつなぐ。closed なら輪にする）。</summary>
        void Path(VertexHelper vh, bool closed, params float[] xy)
        {
            Rect rect = GetPixelAdjustedRect();
            float s = Mathf.Min(rect.width, rect.height) / 24f;
            if (s <= 0f) return;
            int n = xy.Length / 2;
            Vector2[] p = new Vector2[n];
            for (int i = 0; i < n; i++) p[i] = new Vector2(rect.center.x + (xy[i * 2] - 12f) * s, rect.center.y - (xy[i * 2 + 1] - 12f) * s);

            float half = lineWidth * s * 0.5f, soft = Mathf.Min(0.6f, half);
            Color clear = color;
            clear.a = 0f;
            int first = vh.currentVertCount;
            for (int i = 0; i < n; i++)
            {
                Vector2 into = closed || i > 0 ? (p[i] - p[(i + n - 1) % n]).normalized : Vector2.zero;
                Vector2 away = closed || i < n - 1 ? (p[(i + 1) % n] - p[i]).normalized : Vector2.zero;
                if (into == Vector2.zero) into = away;
                if (away == Vector2.zero) away = into;
                Vector2 n0 = new Vector2(-into.y, into.x), n1 = new Vector2(-away.y, away.x);
                Vector2 m = (n0 + n1).sqrMagnitude > 0.0001f ? (n0 + n1).normalized : n0;
                float stretch = 1f / Mathf.Max(0.4f, Vector2.Dot(m, n1));   // 鋭い角は伸ばしすぎない
                Add(vh, p[i] - m * (half + soft) * stretch, clear);
                Add(vh, p[i] - m * (half - soft) * stretch, color);
                Add(vh, p[i] + m * (half - soft) * stretch, color);
                Add(vh, p[i] + m * (half + soft) * stretch, clear);
            }
            for (int i = 0; i < (closed ? n : n - 1); i++)
            {
                int a = first + i * 4, b = first + (i + 1) % n * 4;
                for (int k = 0; k < 3; k++)
                {
                    vh.AddTriangle(a + k, a + k + 1, b + k + 1);
                    vh.AddTriangle(a + k, b + k + 1, b + k);
                }
            }
        }

        static void Add(VertexHelper vh, Vector2 v, Color c) { vh.AddVert(v, c, Vector4.zero); }
    }
}
