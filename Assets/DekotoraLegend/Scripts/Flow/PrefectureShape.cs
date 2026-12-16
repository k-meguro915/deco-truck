using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 依頼一覧の地図の、エリア1つの形（塗りと縁取り）。形は AreaData.outline の多角形。
    /// points は地図の板（AreaMapView.map）の左上を原点にした座標（y は下向き）で、この RectTransform を地図の板いっぱいに広げて描く。
    /// 作るのも色を決めるのも AreaMapView。
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class PrefectureShape : MaskableGraphic
    {
        public string areaId = "";
        public Vector2[] points = new Vector2[0];
        public Color fill = new Color(0.09f, 0.1f, 0.15f, 1f);
        public Color line = new Color(0.21f, 0.23f, 0.31f, 1f);
        public float lineWidth = 2f;

        // 三角形の分け方は形が変わったときだけ作り直す（色・太さだけの描き直しでは使い回す。ズーム中は毎フレーム描き直すため）
        readonly List<int> tris = new List<int>();
        bool trisValid;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        public void SetPoints(Vector2[] p)
        {
            points = p;
            trisValid = false;
            SetVerticesDirty();
        }

        public void SetLook(Color fillColor, Color lineColor, float width)
        {
            fill = fillColor;
            line = lineColor;
            lineWidth = width;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (points == null || points.Length < 3) return;
            Rect r = rectTransform.rect;
            Vector2[] p = new Vector2[points.Length];
            for (int i = 0; i < points.Length; i++)
                p[i] = new Vector2(r.xMin + points[i].x, r.yMax - points[i].y);

            // ---- 塗り（耳を切り落として三角形に分ける）----
            Color32 fc = fill * color;
            for (int i = 0; i < p.Length; i++) vh.AddVert(p[i], fc, Vector2.zero);
            if (!trisValid)
            {
                Triangulate(p, tris);
                trisValid = true;
            }
            for (int i = 0; i + 2 < tris.Count; i += 3) vh.AddTriangle(tris[i], tris[i + 1], tris[i + 2]);

            // ---- 縁取り（辺ごとの帯。角のすき間が出ないよう、両端を少し伸ばす）----
            if (lineWidth <= 0f) return;
            Color32 lc = line * color;
            float h = lineWidth * 0.5f;
            for (int i = 0; i < p.Length; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Length];
                Vector2 d = b - a;
                if (d.sqrMagnitude < 0.0001f) continue;
                d.Normalize();
                Vector2 n = new Vector2(-d.y, d.x) * h;
                a -= d * h;
                b += d * h;
                int k = vh.currentVertCount;
                vh.AddVert(a + n, lc, Vector2.zero);
                vh.AddVert(b + n, lc, Vector2.zero);
                vh.AddVert(b - n, lc, Vector2.zero);
                vh.AddVert(a - n, lc, Vector2.zero);
                vh.AddTriangle(k, k + 1, k + 2);
                vh.AddTriangle(k, k + 2, k + 3);
            }
        }

        /// <summary>単純な多角形（辺が交わらない）を三角形に分ける。out に頂点の番号を3つずつ入れる。</summary>
        static void Triangulate(Vector2[] p, List<int> outTris)
        {
            outTris.Clear();
            int n = p.Length;
            List<int> idx = new List<int>(n);
            float area = 0f;
            for (int i = 0; i < n; i++)
            {
                idx.Add(i);
                Vector2 a = p[i], b = p[(i + 1) % n];
                area += a.x * b.y - b.x * a.y;
            }
            float sign = area >= 0f ? 1f : -1f;   // 頂点の回り方（左回りなら +）
            int guard = n * n;
            while (idx.Count > 3 && guard-- > 0)
            {
                bool cut = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int i0 = idx[(i + idx.Count - 1) % idx.Count], i1 = idx[i], i2 = idx[(i + 1) % idx.Count];
                    Vector2 a = p[i0], b = p[i1], c = p[i2];
                    if (Cross(a, b, c) * sign <= 0f) continue;   // へこんだ角は耳にならない
                    bool inside = false;
                    foreach (int j in idx)
                    {
                        if (j == i0 || j == i1 || j == i2) continue;
                        if (InTriangle(p[j], a, b, c, sign)) { inside = true; break; }
                    }
                    if (inside) continue;
                    outTris.Add(i0); outTris.Add(i1); outTris.Add(i2);
                    idx.RemoveAt(i);
                    cut = true;
                    break;
                }
                if (!cut) break;   // 形がおかしい（辺が交わる）。描ける分だけ描く
            }
            if (idx.Count == 3) { outTris.Add(idx[0]); outTris.Add(idx[1]); outTris.Add(idx[2]); }
        }

        static float Cross(Vector2 a, Vector2 b, Vector2 c)
        {
            return (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
        }

        static bool InTriangle(Vector2 q, Vector2 a, Vector2 b, Vector2 c, float sign)
        {
            return Cross(a, b, q) * sign >= 0f && Cross(b, c, q) * sign >= 0f && Cross(c, a, q) * sign >= 0f;
        }
    }
}
