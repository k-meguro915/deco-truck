using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 丸い計器（速度計・燃料計など）の部品。画像は使わず、uGUI の図形をその場で作って描く。
    ///   GaugeDial：文字盤（影・メッキの縁・盤面・目盛り・赤い帯）
    ///   GaugeNeedle：針と中心のキャップ
    ///   AnalogGauge：値から針の向きを決める（なめらかに追いかける）
    /// 角度は「真上が 0 度、右回りが正」で数える（-135 度は左下、135 度は右下）。
    /// 数字（目盛りの文字）は Text で文字盤の子に置く（置き場所は GaugeDial.LabelPosition）。
    /// </summary>
    public static class GaugeMesh
    {
        /// <summary>角度（真上が 0、右回り）の向き。</summary>
        public static Vector2 Dir(float deg)
        {
            float r = deg * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(r), Mathf.Cos(r));
        }

        public static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a, ca, Vector4.zero);
            vh.AddVert(b, cb, Vector4.zero);
            vh.AddVert(c, cc, Vector4.zero);
            vh.AddVert(d, cd, Vector4.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }

        /// <summary>輪（r0 から r1 まで、角度 a0 から a1 まで）。内側の色 c0、外側の色 c1。r0 = 0 なら円盤。</summary>
        public static void Ring(VertexHelper vh, Vector2 o, float r0, float r1, float a0, float a1, Color c0, Color c1)
        {
            int segs = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(a1 - a0) / 3.75f));   // 3.75 度ごと（一周 96）
            for (int k = 0; k < segs; k++)
            {
                Vector2 d0 = Dir(Mathf.Lerp(a0, a1, (float)k / segs));
                Vector2 d1 = Dir(Mathf.Lerp(a0, a1, (float)(k + 1) / segs));
                Quad(vh, o + d0 * r0, o + d0 * r1, o + d1 * r1, o + d1 * r0, c0, c1, c1, c0);
            }
        }

        /// <summary>中心から外へ向かう目盛り（r0 から r1 まで、幅 w）。</summary>
        public static void Tick(VertexHelper vh, Vector2 o, float deg, float r0, float r1, float w, Color c)
        {
            Vector2 d = Dir(deg);
            Vector2 n = new Vector2(d.y, -d.x) * (w * 0.5f);
            Quad(vh, o + d * r0 - n, o + d * r1 - n, o + d * r1 + n, o + d * r0 + n, c, c, c, c);
        }

        static Color Clear(Color c) { c.a = 0f; return c; }

        /// <summary>ふちを 1.2px ぼかした円盤（ギザギザを目立たなくする）。</summary>
        public static void SoftDisc(VertexHelper vh, Vector2 o, float r, Color inner, Color outer)
        {
            Ring(vh, o, 0f, r, 0f, 360f, inner, outer);
            Ring(vh, o, r, r + 1.2f, 0f, 360f, outer, Clear(outer));
        }

        public static Color Tint(Color c, Color t) { return c * t; }
    }

    /// <summary>文字盤の色の帯（from〜to は 0〜1 で、針の範囲での位置）。</summary>
    [System.Serializable]
    public struct GaugeBand
    {
        public float from, to;
        public Color color;
        public GaugeBand(float from, float to, Color color) { this.from = from; this.to = to; this.color = color; }
    }

    /// <summary>計器の文字盤（影・メッキの縁・盤面・目盛り・赤い帯）。RectTransform の短いほうの辺が直径。</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class GaugeDial : MaskableGraphic
    {
        [Header("針の動く範囲（真上が 0 度、右回り）")]
        public float startAngle = -135f;
        public float sweep = 270f;

        [Header("盤")]
        public float shadowSize = 8f;
        public float bezelWidth = 12f;
        public Color shadowColor = new Color(0f, 0f, 0f, 0.55f);
        public Color bezelOuter = new Color(0.86f, 0.88f, 0.92f, 1f);   // メッキの縁（外側が明るい）
        public Color bezelInner = new Color(0.35f, 0.37f, 0.42f, 1f);
        public Color faceCenter = new Color(0.07f, 0.08f, 0.11f, 0.96f);
        public Color faceEdge = new Color(0.015f, 0.018f, 0.03f, 0.96f);

        [Header("目盛り")]
        [Tooltip("大きい目盛りの数（両端を含む）")]
        public int majorCount = 9;
        [Tooltip("大きい目盛りの間に入れる小さい目盛りの数")]
        public int minorPerMajor = 1;
        public Color tickColor = new Color(0.95f, 0.95f, 0.92f, 1f);
        [Tooltip("目盛りの外側の、盤のふちからの空き（盤の半径に対する割合）")]
        public float tickMargin = 0.05f;
        public float majorLength = 0.13f;
        public float majorWidth = 4f;
        public float minorLength = 0.07f;
        public float minorWidth = 2f;

        [Header("帯（赤い範囲など。0〜1 は針の範囲での位置）")]
        public float zoneFrom = 1f;
        public float zoneTo = 1f;
        public float zoneWidth = 0.06f;
        public Color zoneColor = new Color(0.9f, 0.12f, 0.08f, 1f);

        [Tooltip("赤い帯の代わりに出す、色分けの帯（速さの目安など。空なら出さない）")]
        public GaugeBand[] bands;
        public float bandWidth = 0.12f;

        /// <summary>盤面（縁の内側）の半径。</summary>
        public float FaceRadius
        {
            get
            {
                Rect r = rectTransform.rect;
                return Mathf.Min(r.width, r.height) * 0.5f - shadowSize - bezelWidth;
            }
        }

        /// <summary>針の範囲での位置 t（0〜1）の角度。</summary>
        public float AngleAt(float t) { return startAngle + sweep * t; }

        /// <summary>盤の中心から見た、角度 deg・盤面の半径の frac 倍の位置（文字を置く場所）。</summary>
        public Vector2 LabelPosition(float deg, float frac)
        {
            return rectTransform.rect.center + GaugeMesh.Dir(deg) * (FaceRadius * frac);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            Vector2 o = rect.center;
            float outer = Mathf.Min(rect.width, rect.height) * 0.5f;
            float rb = outer - shadowSize;
            float rf = rb - bezelWidth;
            if (rf <= 1f) return;
            Color t = color;

            // 影（縁のまわりにぼんやり）
            Color sh = GaugeMesh.Tint(shadowColor, t);
            Color shClear = sh; shClear.a = 0f;
            GaugeMesh.Ring(vh, o, rb - 2f, outer, 0f, 360f, sh, shClear);
            // メッキの縁（外が明るく、内が暗い）
            GaugeMesh.Ring(vh, o, rf, rb, 0f, 360f, GaugeMesh.Tint(bezelInner, t), GaugeMesh.Tint(bezelOuter, t));
            GaugeMesh.Ring(vh, o, rf + bezelWidth * 0.45f, rf + bezelWidth * 0.55f, 0f, 360f,
                GaugeMesh.Tint(Color.Lerp(bezelOuter, Color.white, 0.5f), t), GaugeMesh.Tint(Color.Lerp(bezelOuter, Color.white, 0.5f), t));
            // 盤面（真ん中が少し明るい）
            GaugeMesh.Ring(vh, o, 0f, rf, 0f, 360f, GaugeMesh.Tint(faceCenter, t), GaugeMesh.Tint(faceEdge, t));

            float r1 = rf * (1f - tickMargin);
            // 帯
            if (zoneTo > zoneFrom)
                GaugeMesh.Ring(vh, o, r1 - rf * zoneWidth, r1, AngleAt(zoneFrom), AngleAt(zoneTo), GaugeMesh.Tint(zoneColor, t), GaugeMesh.Tint(zoneColor, t));
            if (bands != null)
                foreach (GaugeBand b in bands)
                    GaugeMesh.Ring(vh, o, r1 - rf * bandWidth, r1, AngleAt(b.from), AngleAt(b.to), GaugeMesh.Tint(b.color, t), GaugeMesh.Tint(b.color, t));
            // 目盛り
            Color tc = GaugeMesh.Tint(tickColor, t);
            int majors = Mathf.Max(2, majorCount);
            int steps = (majors - 1) * (minorPerMajor + 1);
            for (int i = 0; i <= steps; i++)
            {
                bool major = i % (minorPerMajor + 1) == 0;
                float a = AngleAt((float)i / steps);
                if (major) GaugeMesh.Tick(vh, o, a, r1 - rf * majorLength, r1, majorWidth, tc);
                else GaugeMesh.Tick(vh, o, a, r1 - rf * minorLength, r1, minorWidth, tc);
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
