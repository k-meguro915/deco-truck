using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>案内の向き（画面のアイコン）</summary>
    public enum NaviIcon { Straight, Left, Right, KeepLeft, KeepRight, Goal }

    /// <summary>道順の中の「ここで曲がる」などの案内ポイント。</summary>
    public struct NaviCue
    {
        public int index;          // 道順（CourseInfo.route）の点の番号
        public string text;
        public NaviIcon icon;
        public NaviCue(int index, string text, NaviIcon icon) { this.index = index; this.text = text; this.icon = icon; }
    }

    /// <summary>
    /// カーナビの地図。道路網を平らな帯で地下（NavY）に描き、真上から見下ろすカメラで
    /// 画面右上用のテクスチャに写す。進行方向が上（ヘディングアップ）。
    /// 残りの道順はオレンジ、自車は白い矢印、目的地は赤い印。
    /// </summary>
    public class NaviMap : MonoBehaviour
    {
        public const int NaviLayer = 12;          // ナビ専用（ほかのカメラには写さない）
        public const float NavY = -300f;

        // ---- コースを組み立てるときに登録する道路と街区 ----
        static readonly List<Vector3[]> roadLines = new List<Vector3[]>();
        static readonly List<float> roadWidths = new List<float>();
        static readonly List<Rect> blocks = new List<Rect>();

        public static void ClearMapData() { roadLines.Clear(); roadWidths.Clear(); blocks.Clear(); }
        public static void AddRoad(Vector3[] centerline, float width) { roadLines.Add(centerline); roadWidths.Add(width); }
        public static void AddBlock(Rect xzRect) { blocks.Add(xzRect); }

        /// <summary>登録した道路と街区の写し（コースを切り替えるときに取っておく）。</summary>
        public class MapData
        {
            public List<Vector3[]> lines = new List<Vector3[]>();
            public List<float> widths = new List<float>();
            public List<Rect> blocks = new List<Rect>();
        }
        public static MapData Capture()
        {
            MapData d = new MapData();
            d.lines.AddRange(roadLines); d.widths.AddRange(roadWidths); d.blocks.AddRange(blocks);
            return d;
        }
        public static void Restore(MapData d)
        {
            ClearMapData();
            if (d == null) return;
            roadLines.AddRange(d.lines); roadWidths.AddRange(d.widths); blocks.AddRange(d.blocks);
        }

        Camera cam;
        RenderTexture rt;
        Transform truck;
        CourseInfo course;
        Mesh routeMesh;
        Transform marker;
        Transform rivalMarker;
        Transform rival;
        Material routeMat;
        float size = 90f;
        float shownYaw;
        bool yawInit;
        int builtFrom = -1;
        bool showRoute = true;

        public int CurrentIndex { get; private set; }
        public string DebugState { get { return cam == null ? "-" : string.Format("idx {0} built {1} cam ({2:F2},{3:F2},{4:F2}) yaw {5:F2} size {6:F2} verts {7}", CurrentIndex, builtFrom, cam.transform.position.x, cam.transform.position.y, cam.transform.position.z, cam.transform.eulerAngles.y, size, routeMesh != null ? routeMesh.vertexCount : -1); } }

        /// <summary>地図にライバルの位置（赤い矢印）を出す。</summary>
        public void SetRival(Transform t) { rival = t; }
        public Texture MapTexture { get { return rt; } }

        public bool Active
        {
            set
            {
                if (cam != null) cam.enabled = value;
                if (value) { builtFrom = -1; CurrentIndex = 0; yawInit = false; }
            }
        }

        /// <summary>showRoute が false なら、道順の線と目的地の印を出さない（地図と自車だけ。宣伝走行）。</summary>
        public static NaviMap Create(Transform parent, CourseInfo course, Transform truck, bool showRoute = true)
        {
            GameObject go = new GameObject("NaviMap");
            go.transform.SetParent(parent, false);
            NaviMap n = go.AddComponent<NaviMap>();
            n.course = course;
            n.truck = truck;
            n.showRoute = showRoute;
            n.Build();
            return n;
        }

        static Material Unlit(Color c)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            Material m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            return m;
        }

        GameObject MeshObject(string name, Mesh mesh, Material mat)
        {
            GameObject go = new GameObject(name);
            go.layer = NaviLayer;
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go;
        }

        void Build()
        {
            // 街区（建物のある所）
            Material blockMat = Unlit(new Color(0.13f, 0.15f, 0.21f));
            if (blocks.Count > 0)
            {
                List<Vector3> v = new List<Vector3>();
                List<int> tri = new List<int>();
                foreach (Rect b in blocks)
                {
                    int i0 = v.Count;
                    v.Add(new Vector3(b.xMin, NavY, b.yMin));
                    v.Add(new Vector3(b.xMin, NavY, b.yMax));
                    v.Add(new Vector3(b.xMax, NavY, b.yMax));
                    v.Add(new Vector3(b.xMax, NavY, b.yMin));
                    tri.AddRange(new[] { i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3 });
                }
                MeshObject("NaviBlocks", MakeMesh(v, tri), blockMat);
            }

            // 道路
            Material roadMat = Unlit(new Color(0.42f, 0.47f, 0.58f));
            Material edgeMat = Unlit(new Color(0.75f, 0.8f, 0.9f));
            for (int i = 0; i < roadLines.Count; i++)
            {
                MeshObject("NaviRoadEdge", Ribbon(roadLines[i], roadWidths[i] + 2f, NavY + 0.05f), edgeMat);
                MeshObject("NaviRoad", Ribbon(roadLines[i], roadWidths[i], NavY + 0.1f), roadMat);
            }

            // 道順（残りの部分だけを毎回作り直す）
            routeMat = Unlit(new Color(1f, 0.55f, 0.08f));
            routeMesh = new Mesh();
            routeMesh.MarkDynamic();
            MeshObject("NaviRoute", routeMesh, routeMat);

            // 目的地の印
            if (showRoute && course.route != null && course.route.Length > 0)
            {
                Vector3 g = course.route[course.route.Length - 1];
                GameObject pin = MeshObject("NaviGoal", Disc(9f, 24), Unlit(new Color(0.95f, 0.15f, 0.2f)));
                pin.transform.localPosition = new Vector3(g.x, NavY + 0.3f, g.z);
                GameObject dot = MeshObject("NaviGoalDot", Disc(4f, 20), Unlit(Color.white));
                dot.transform.localPosition = new Vector3(g.x, NavY + 0.35f, g.z);
            }

            // 自車の矢印（縁取り付き）
            GameObject mk = new GameObject("NaviTruck");
            mk.layer = NaviLayer;
            mk.transform.SetParent(transform, false);
            marker = mk.transform;
            GameObject outline = MeshObject("NaviTruckOutline", Arrow(1.25f), Unlit(new Color(0.05f, 0.1f, 0.2f)));
            outline.transform.SetParent(marker, false);
            GameObject arrow = MeshObject("NaviTruckArrow", Arrow(1f), Unlit(new Color(0.55f, 0.95f, 1f)));
            arrow.transform.SetParent(marker, false);
            arrow.transform.localPosition = Vector3.up * 0.05f;

            // ライバルの矢印（赤）
            GameObject rm = new GameObject("NaviRival");
            rm.layer = NaviLayer;
            rm.transform.SetParent(transform, false);
            rivalMarker = rm.transform;
            GameObject ro = MeshObject("NaviRivalOutline", Arrow(1.25f), Unlit(new Color(0.05f, 0.05f, 0.1f)));
            ro.transform.SetParent(rivalMarker, false);
            GameObject ra = MeshObject("NaviRivalArrow", Arrow(1f), Unlit(new Color(1f, 0.25f, 0.3f)));
            ra.transform.SetParent(rivalMarker, false);
            ra.transform.localPosition = Vector3.up * 0.05f;
            rivalMarker.gameObject.SetActive(false);

            // 真上から見るカメラ
            rt = new RenderTexture(1024, 1024, 16);
            rt.name = "NaviMap";
            rt.antiAliasing = 4;
            rt.useMipMap = true;
            rt.autoGenerateMips = true;
            rt.filterMode = FilterMode.Trilinear;
            rt.anisoLevel = 4;
            GameObject cg = new GameObject("NaviCamera");
            cg.transform.SetParent(transform, false);
            cam = cg.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = size;
            cam.cullingMask = 1 << NaviLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.08f, 0.13f);
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 60f;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            cam.targetTexture = rt;
            cam.enabled = false;
        }

        void LateUpdate()
        {
            if (cam == null || !cam.enabled || truck == null || course.route == null) return;

            // 道順の中で一番近い点（戻らないよう、少し手前からだけ探す）
            Vector3 p = truck.position;
            int best = CurrentIndex;
            float bestSqr = float.MaxValue;
            int from = Mathf.Max(0, CurrentIndex - 5);
            int to = Mathf.Min(course.route.Length - 1, CurrentIndex + 60);
            if (builtFrom < 0) { from = 0; to = course.route.Length - 1; }
            for (int i = from; i <= to; i++)
            {
                float d = (course.route[i] - p).sqrMagnitude;
                if (d < bestSqr) { bestSqr = d; best = i; }
            }
            CurrentIndex = best;
            if (best != builtFrom)
            {
                builtFrom = best;
                if (showRoute) BuildRoute(best, p);
            }

            // ヘディングアップ。速いほど広く見せる
            Vector3 fwd = truck.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            float rawYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
            // 車体の細かい揺れで地図が震えないよう、向きはなめらかに追いかける
            if (!yawInit) { shownYaw = rawYaw; yawInit = true; }
            shownYaw += Mathf.DeltaAngle(shownYaw, rawYaw) * (1f - Mathf.Exp(-6f * Time.deltaTime));
            float yaw = shownYaw;
            fwd = new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));
            Rigidbody rb = truck.GetComponent<Rigidbody>();
            float speed = rb != null ? rb.linearVelocity.magnitude : 0f;
            float want = Mathf.Lerp(80f, 170f, Mathf.InverseLerp(8f, 30f, speed));
            size = Mathf.Lerp(size, want, 1.5f * Time.deltaTime);
            cam.orthographicSize = size;

            Vector3 flat = new Vector3(p.x, NavY, p.z);
            cam.transform.position = flat + fwd * (size * 0.4f) + Vector3.up * 40f;
            cam.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            marker.position = flat + Vector3.up * 0.5f;
            marker.rotation = Quaternion.Euler(0f, yaw, 0f);
            float ms = size * 0.075f;
            marker.localScale = new Vector3(ms, 1f, ms);

            bool showRival = rival != null && rival.gameObject.activeInHierarchy;
            rivalMarker.gameObject.SetActive(showRival);
            if (showRival)
            {
                Vector3 rf = rival.forward;
                rf.y = 0f;
                float ryaw = rf.sqrMagnitude > 1e-4f ? Mathf.Atan2(rf.x, rf.z) * Mathf.Rad2Deg : 0f;
                rivalMarker.position = new Vector3(rival.position.x, NavY + 0.45f, rival.position.z);
                rivalMarker.rotation = Quaternion.Euler(0f, ryaw, 0f);
                rivalMarker.localScale = new Vector3(ms * 0.9f, 1f, ms * 0.9f);
            }
        }

        void BuildRoute(int from, Vector3 truckPos)
        {
            // 線の始まりはトラックの少し後ろの道順の点から（トラックの位置から引くと、
            // 近い点が切り替わるたびに線の端が前後に跳ねて、地図がピクピク動いて見えた）
            List<Vector3> pts = new List<Vector3>();
            // 地図の下の端（トラックの後ろ）より外から引き始めるので、切り替わっても画面の中の線は動かない
            int start = from;
            float back = 0f;
            while (start > 0 && back < 320f) { back += Vector3.Distance(course.route[start], course.route[start - 1]); start--; }
            for (int i = start; i < course.route.Length; i++) pts.Add(course.route[i]);
            if (pts.Count < 2) { routeMesh.Clear(); return; }
            Mesh m = Ribbon(pts.ToArray(), 7f, NavY + 0.2f);
            routeMesh.Clear();
            routeMesh.vertices = m.vertices;
            routeMesh.triangles = m.triangles;
            routeMesh.RecalculateBounds();
            Destroy(m);
        }

        // =====================================================================
        // 形を作る
        // =====================================================================
        static Mesh MakeMesh(List<Vector3> v, List<int> tri)
        {
            Mesh m = new Mesh();
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>中心線に沿った平らな帯（上から見えるよう、表を上に向ける）。</summary>
        static Mesh Ribbon(Vector3[] pts, float width, float y)
        {
            List<Vector3> v = new List<Vector3>();
            List<int> tri = new List<int>();
            float half = width * 0.5f;
            for (int i = 0; i < pts.Length; i++)
            {
                Vector3 a = pts[Mathf.Max(0, i - 1)], b = pts[Mathf.Min(pts.Length - 1, i + 1)];
                Vector3 t = b - a;
                t.y = 0f;
                if (t.sqrMagnitude < 1e-6f) t = Vector3.forward;
                t.Normalize();
                Vector3 r = new Vector3(t.z, 0f, -t.x);
                Vector3 c = new Vector3(pts[i].x, y, pts[i].z);
                v.Add(c - r * half);
                v.Add(c + r * half);
                if (i > 0)
                {
                    int k = v.Count - 4;
                    tri.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
                }
            }
            return MakeMesh(v, tri);
        }

        static Mesh Disc(float radius, int seg)
        {
            List<Vector3> v = new List<Vector3> { Vector3.zero };
            List<int> tri = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                v.Add(new Vector3(Mathf.Sin(a) * radius, 0f, Mathf.Cos(a) * radius));
                if (i > 0) tri.AddRange(new[] { 0, i, i + 1 });
            }
            return MakeMesh(v, tri);
        }

        /// <summary>前（+Z）を向いた矢印。大きさ 1 で長さ約2。</summary>
        static Mesh Arrow(float s)
        {
            List<Vector3> v = new List<Vector3>
            {
                new Vector3(0f, 0f, 1.2f) * s, new Vector3(0.85f, 0f, -0.85f) * s,
                new Vector3(0f, 0f, -0.35f) * s, new Vector3(-0.85f, 0f, -0.85f) * s
            };
            List<int> tri = new List<int> { 0, 1, 2, 0, 2, 3 };
            return MakeMesh(v, tri);
        }

        void OnDestroy()
        {
            if (rt != null) rt.Release();
        }
    }
}
