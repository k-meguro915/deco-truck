using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 丸の中にブランドのマークを描く（画像は使わず、uGUI の図形で描く）。
    /// ブランドにロゴの画像があるときは、丸だけを描いて、子の logoImage に画像を出す。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class BrandIcon : MaskableGraphic
    {
        public BrandMark mark;
        public Color discColor = Color.white, markColor = Color.black;
        [Tooltip("丸のふちの色と太さ（0 ならふちなし）")]
        public Color rimColor = Color.black;
        public float rimWidth;
        public Image logoImage;

        // マークの下絵は、丸の半径を 50 とした大きさで書く（中心が原点、下が正）
        const float ArtRadius = 50f;
        const float Soft = 1.2f;   // ふちのぼかし

        readonly List<Vector2> line = new List<Vector2>();
        VertexHelper mesh;
        Vector2 center;
        float scale;

        bool HasLogo { get { return logoImage != null && logoImage.sprite != null; } }

        public void SetBrand(BrandData b)
        {
            mark = b.mark;
            if (logoImage != null)
            {
                logoImage.sprite = b.logo;
                logoImage.enabled = b.logo != null;
            }
            SetVerticesDirty();
        }

        /// <summary>丸・ふち・マークの色を替える。</summary>
        public void Paint(Color disc, Color rim, Color markTint)
        {
            discColor = disc;
            rimColor = rim;
            markColor = markTint;
            if (logoImage != null) logoImage.color = markTint;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = rectTransform.rect;
            float radius = Mathf.Min(r.width, r.height) * 0.5f - Soft;
            if (radius <= rimWidth) return;
            mesh = vh;
            center = r.center;
            scale = radius / ArtRadius;
            Color disc = discColor * color, rim = rimColor * color;
            if (rimWidth > 0f)
            {
                GaugeMesh.SoftDisc(vh, center, radius, rim, rim);
                GaugeMesh.SoftDisc(vh, center, radius - rimWidth, disc, disc);
            }
            else GaugeMesh.SoftDisc(vh, center, radius, disc, disc);
            if (HasLogo) return;

            switch (mark)
            {
                case BrandMark.Bowl:
                    Begin(-31, -4); To(31, -4); Curve(31, 18, 16, 28, 0, 28); Curve(-16, 28, -31, 18, -31, -4); Fill(0, 8);
                    Steam(-14); Steam(2); Steam(18);
                    break;
                case BrandMark.Shirt:
                    Begin(-17, 28); To(-17, 0); To(-14, -26); Curve(-9, -18, 9, -18, 14, -26); To(17, 0); To(17, 28); Fill(0, 6);
                    Begin(-14, -26); To(-34, -12); To(-24, 4); To(-16, 0); Fill(-22, -9);
                    Begin(14, -26); To(34, -12); To(24, 4); To(16, 0); Fill(22, -9);
                    break;
                case BrandMark.Cup:
                    Begin(-27, -6); To(15, -6); To(11, 26); To(-23, 26); Fill(-6, 10);
                    Begin(14, 0); Curve(32, -4, 32, 18, 12, 16); Stroke(5);
                    Steam(-13); Steam(3);
                    break;
                default:
                    Begin(-24, -9); To(24, -9); To(28, 28); To(-28, 28); Fill(0, 10);
                    Begin(-12, -8); Curve(-12, -34, 12, -34, 12, -8); Stroke(5);
                    break;
            }
            mesh = null;
        }

        void Steam(float x)
        {
            Begin(x, -11);
            Curve(x - 6, -18, x + 6, -21, x + 1, -29);
            Stroke(5);
        }

        void Begin(float x, float y) { line.Clear(); To(x, y); }
        void To(float x, float y) { line.Add(new Vector2(x, y)); }

        void Curve(float bx, float by, float cx, float cy, float dx, float dy)
        {
            Vector2 a = line[line.Count - 1], b = new Vector2(bx, by), c = new Vector2(cx, cy), d = new Vector2(dx, dy);
            const int n = 8;
            for (int i = 1; i <= n; i++)
            {
                float t = (float)i / n, u = 1f - t;
                line.Add(a * (u * u * u) + b * (3f * u * u * t) + c * (3f * u * t * t) + d * (t * t * t));
            }
        }

        Vector2 At(Vector2 p) { return new Vector2(center.x + p.x * scale, center.y - p.y * scale); }

        /// <summary>輪郭の中を塗る。(x, y) は、輪郭のどこからも見える中の点。</summary>
        void Fill(float x, float y)
        {
            Color c = markColor * color, clear = c;
            clear.a = 0f;
            Vector2 o = At(new Vector2(x, y));
            int first = mesh.currentVertCount, n = line.Count;
            mesh.AddVert(o, c, Vector4.zero);
            foreach (Vector2 p in line)
            {
                Vector2 q = At(p);
                mesh.AddVert(q, c, Vector4.zero);
                mesh.AddVert(q + (q - o).normalized * Soft, clear, Vector4.zero);
            }
            for (int i = 0; i < n; i++)
            {
                int a = first + 1 + i * 2, b = first + 1 + (i + 1) % n * 2;
                mesh.AddTriangle(first, a, b);
                mesh.AddTriangle(a, a + 1, b + 1);
                mesh.AddTriangle(a, b + 1, b);
            }
        }

        /// <summary>輪郭を、太さ width の線でなぞる。</summary>
        void Stroke(float width)
        {
            Color c = markColor * color, clear = c;
            clear.a = 0f;
            float half = width * 0.5f * scale;
            for (int i = 0; i < line.Count; i++)
            {
                Vector2 p = At(line[i]);
                Vector2 dir = At(line[Mathf.Min(i + 1, line.Count - 1)]) - At(line[Mathf.Max(i - 1, 0)]);
                Vector2 side = new Vector2(-dir.y, dir.x).normalized;
                int v = mesh.currentVertCount;
                mesh.AddVert(p - side * (half + Soft), clear, Vector4.zero);
                mesh.AddVert(p - side * half, c, Vector4.zero);
                mesh.AddVert(p + side * half, c, Vector4.zero);
                mesh.AddVert(p + side * (half + Soft), clear, Vector4.zero);
                if (i == 0) continue;
                for (int k = 0; k < 3; k++)
                {
                    mesh.AddTriangle(v - 4 + k, v - 3 + k, v + 1 + k);
                    mesh.AddTriangle(v - 4 + k, v + 1 + k, v + k);
                }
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
