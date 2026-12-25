using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 「夜街道」の高速沿いの下道。ビルの列に沿って走る通りを高速の左右に2本ずつ通し、横道でつなぐ。
    ///
    ///   左の裏通り(0)  左の表通り(1)  ＝高速＝  右の表通り(2)  右の裏通り(3)
    ///
    /// ・表通りは高架のすぐ脇。裏通りは、手前のビルの列をはさんだ1本奥（街区の幅は BlockGap）
    /// ・横道は橋脚の間を通り、高架の下をくぐる。入口・出口のランプが地面に近い所では、左右それぞれの側だけに通す
    /// ・左の裏通りは北の端で、出口の先の町（TownBuilder の I1 の西の横道）につながる
    /// ・ビルは CourseBuilder.BuildCity が、この通りに正面をそろえて建てる（FrontLat・HitsCross を使う）
    ///
    /// 道の置き方（位置・間隔）を変えたら、橋脚とランプにかからないか確かめること（Crosses の s は橋脚の中間）。
    /// </summary>
    public static class SideStreets
    {
        const float RoadHalf = TownBuilder.RoadHalf;   // 車道の半幅
        const float Walk = 3f;                         // 歩道の幅
        const float JHalf = RoadHalf + Walk;           // 交差点の半幅（歩道の外側の端までで、角がそろう）
        const float LaneOff = 1.75f;
        const float BlockGap = 45f;                    // 表通りと裏通りの間隔
        const float RightFront = 33f;                  // 右の表通り（本線の中心から）
        const float Setback = RoadHalf + Walk + 1.6f;  // 通りの中心から建物の正面まで
        const float GroundY = -0.4f;                   // 街の地面の高さ
        /// <summary>左の裏通りが町へ入る所の x（TownBuilder が続きの道を作る）。</summary>
        public const float TownX = 85.5f;
        /// <summary>左の裏通りを町へ渡す z。</summary>
        public const float TownZ = 2505f;

        /// <summary>左の表通りの横位置（z, 本線の中心からの距離）。入口・出口のランプをよける。</summary>
        static readonly Vector2[] LeftKeys =
        {
            new Vector2(118f, -44f), new Vector2(162f, -41.5f), new Vector2(210f, -36.5f), new Vector2(256f, -30f),
            new Vector2(300f, -25.8f), new Vector2(342f, -24.4f), new Vector2(420f, -24.4f), new Vector2(520f, -18.2f),
            new Vector2(1960f, -18.2f), new Vector2(2030f, -24.4f), new Vector2(2160f, -24.4f), new Vector2(2210f, -25.7f),
            new Vector2(2260f, -29.2f), new Vector2(2310f, -33.7f), new Vector2(2360f, -38.2f), new Vector2(2410f, -41.7f),
            new Vector2(2455f, -44f), new Vector2(2500f, -44.5f),
        };

        struct Cross
        {
            public float s;       // 本線に沿った距離
            public bool under;    // 高架の下をくぐって左右をつなぐか
            public Cross(float s, bool under) { this.s = s; this.under = under; }
        }

        /// <summary>横道。橋脚は s = 20 + 45n にあるので、その中間を通す。</summary>
        static readonly Cross[] Crosses =
        {
            new Cross(357.5f, false), new Cross(515f, false), new Cross(672.5f, true), new Cross(897.5f, true),
            new Cross(1077.5f, true), new Cross(1257.5f, true), new Cross(1437.5f, true), new Cross(1617.5f, true),
            new Cross(1797.5f, true), new Cross(1977.5f, true), new Cross(2157.5f, true), new Cross(2337.5f, true),
            new Cross(2507f, true), new Cross(2677f, false), new Cross(2848.5f, false),
        };

        static RoadPath main;

        /// <summary>本線の中心線を渡す（建物を建てる前に呼ぶ）。</summary>
        public static void Plan(RoadPath mainPath) { main = mainPath; }

        /// <summary>この距離 s の所で、建物を通りにそろえるか。</summary>
        public static bool Covers(float s) { return s > Crosses[0].s - 20f && s < Crosses[Crosses.Length - 1].s + 12f; }

        /// <summary>通り i（0〜3）の横位置。z は本線の中心の z。</summary>
        static float Lat(int i, float z)
        {
            if (i >= 2) return RightFront + (i == 3 ? BlockGap : 0f);
            float l = LeftKeys[LeftKeys.Length - 1].y;
            if (z <= LeftKeys[0].x) l = LeftKeys[0].y;
            else
                for (int k = 1; k < LeftKeys.Length; k++)
                    if (z <= LeftKeys[k].x)
                    {
                        l = Mathf.Lerp(LeftKeys[k - 1].y, LeftKeys[k].y, Mathf.InverseLerp(LeftKeys[k - 1].x, LeftKeys[k].x, z));
                        break;
                    }
            return l - (i == 0 ? BlockGap : 0f);
        }

        /// <summary>道の高さ。街の地面のすぐ上から、町の手前で町の道の高さ（0）へ上がる。</summary>
        static float RoadY(float z) { return Mathf.Lerp(-0.3f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2415f, 2465f, z))); }

        static Vector3 At(float s, int i)
        {
            float z = main.Point(s, 0f).z;
            Vector3 p = main.Point(s, Lat(i, z));
            p.y = RoadY(p.z);
            return p;
        }

        /// <summary>
        /// 建物の正面の横位置。side：本線の右が +1・左が -1。row：高速に近い方から 0・1・2 列目。
        /// 0列目は表通り、1列目は裏通りに面し、2列目はその後ろに建つ。
        /// </summary>
        public static float FrontLat(float z, int side, int row)
        {
            int i = side > 0 ? (row == 0 ? 2 : 3) : (row == 0 ? 1 : 0);
            return Lat(i, z) + side * (Setback + (row == 2 ? 29f : 0f));
        }

        /// <summary>敷地（中心・向き・横幅 w・奥行き d）が、通りか横道にかかるか。</summary>
        public static bool HitsStreet(Vector3 center, float yaw, float w, float d)
        {
            if (main == null) return false;
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            float margin = RoadHalf + Walk + 0.8f;
            for (int ix = -1; ix <= 1; ix++)
                for (int iz = -1; iz <= 1; iz++)
                {
                    Vector3 p = center + q * new Vector3(ix * w * 0.5f, 0f, iz * d * 0.5f);
                    foreach (Cross c in Crosses)
                    {
                        Vector3 pos, tan, right;
                        main.Sample(c.s, out pos, out tan, out right);
                        Vector3 r = p - pos;
                        float along = r.x * tan.x + r.z * tan.z, lat = r.x * right.x + r.z * right.z;
                        if (Mathf.Abs(along) > d * 0.5f + margin) continue;
                        float outL = Lat(0, pos.z) - margin, outR = Lat(3, pos.z) + margin;
                        // 角だけでなく、建物の辺が横道をまたぐ所も見る（角の間隔の半分まで広げる）
                        if (lat > outL && lat < outR && Mathf.Abs(along) < margin + (ix == 0 || iz == 0 ? 0f : 0.01f)) return true;
                    }
                }
            return false;
        }

        // =====================================================================
        // 組み立て
        // =====================================================================
        class Junction
        {
            public Vector3 c, fwd, right;
            public bool n, s, e, w;     // 道がつながる向き（n：高速の進む向き、e：右）
            public TrafficSignal signal; // 表通りと、高架をくぐる横道の交差点だけ
        }

        public static void Build(Transform parent, CourseInfo info, Material road, Material plain)
        {
            if (main == null) return;
            Transform root = new GameObject("SideStreets").transform;
            root.SetParent(parent, false);
            Material walk = Prim.MatTex(MeshGen.ConcreteTexture(21, new Color(0.27f, 0.26f, 0.25f)), Color.white, 0f, 0f, 0.35f);
            Material curb = Prim.Mat(new Color(0.42f, 0.42f, 0.4f), 0f, 0f, 0.3f);
            Material gutter = Prim.Mat(new Color(0.33f, 0.33f, 0.32f), 0f, 0f, 0.25f);
            Material paint = Prim.Mat(new Color(0.85f, 0.85f, 0.82f), 0.25f, 0f, 0.4f);
            LampGlow.Builder glow = new LampGlow.Builder();
            RoadDecals decals = new RoadDecals();
            System.Random rng = new System.Random(4649);
            int last = Crosses.Length - 1;

            // ---- 交差点 ----
            Junction[,] js = new Junction[Crosses.Length, 4];
            RoadPath[] avenues = new RoadPath[4];
            for (int c = 0; c <= last; c++)
            {
                Transform jr = new GameObject("Cross_" + c).transform;
                jr.SetParent(root, false);
                BoxBatch marks = new BoxBatch();
                Vector3 pos, tan, right;
                main.Sample(Crosses[c].s, out pos, out tan, out right);
                tan.y = 0f; tan.Normalize();
                for (int i = 0; i < 4; i++)
                {
                    bool under = Crosses[c].under;
                    Junction j = new Junction { c = At(Crosses[c].s, i), fwd = tan, right = right };
                    j.n = c < last || i == 0;
                    j.s = c > 0;
                    j.e = i == 0 || i == 2 || (i == 1 && under);
                    j.w = i == 1 || i == 3 || (i == 2 && under);
                    js[c, i] = j;
                    BuildJunction(jr, j, plain, walk, curb, marks);
                }
                marks.Build("CrossMarks", jr, paint);
                if (Crosses[c].under)
                {
                    Transform props = SideStreetCuller.Group(jr, pos, RightFront);
                    AddSignal(props, js[c, 1], (c * 11) % 32);
                    AddSignal(props, js[c, 2], (c * 11 + 16) % 32);
                }
            }

            // ---- 高速に沿った通り ----
            for (int i = 0; i < 4; i++)
            {
                float s0 = Crosses[0].s, s1 = Crosses[last].s;
                List<Vector3> pts = new List<Vector3>();
                for (float s = s0; s < s1; s += 15f) pts.Add(At(s, i));
                pts.Add(At(s1, i));
                if (i == 0) pts.Add(new Vector3(TownX, 0f, TownZ));   // 町へ
                RoadPath P = new RoadPath(pts, 3f);
                avenues[i] = P;
                NaviMap.AddRoad(pts.ToArray(), RoadHalf * 2f);
                bool front = i == 1 || i == 2;
                for (int c = 0; c <= last; c++)
                {
                    if (c == last && i != 0) break;
                    float a = P.SAtZ(js[c, i].c.z) + JHalf;
                    float b = c < last ? P.SAtZ(js[c + 1, i].c.z) - JHalf : P.Length;
                    if (b - a < 3f) continue;
                    Transform t = new GameObject("Avenue" + i + "_" + c).transform;
                    t.SetParent(root, false);
                    BuildStreet(t, P, a, b, road, walk, curb, gutter);
                    Dress(t, P, a, b, front, i < 2 ? -1 : 1, 7000 + i * 100 + c, glow, decals, rng);
                }
            }

            // ---- 横道 ----
            for (int c = 0; c <= last; c++)
                for (int i = 0; i < 3; i++)
                {
                    bool below = i == 1;
                    if (below && !Crosses[c].under) continue;
                    Vector3 a = js[c, i].c, b = js[c, i + 1].c;
                    RoadPath P = new RoadPath(new[] { a, b }, 3f);
                    NaviMap.AddRoad(new[] { a, b }, RoadHalf * 2f);
                    if (P.Length < JHalf * 2f + 3f) continue;
                    Transform t = new GameObject("Side" + c + "_" + i).transform;
                    t.SetParent(root, false);
                    BuildStreet(t, P, JHalf, P.Length - JHalf, road, walk, curb, gutter);
                    if (!below) Dress(t, P, JHalf, P.Length - JHalf, false, 0, 8000 + c * 10 + i, glow, decals, rng);
                }

            BuildLots(root, paint);
            glow.Build(root);
            decals.Build("SideStreetDecals", root, RealHighwayBuilder.DecalMat());
            BuildTraffic(root, info, avenues, js);
        }

        // =====================================================================
        // 信号と車
        // =====================================================================
        /// <summary>信号機を立てる。NS は高速に沿った向き、EW は横道の向き。</summary>
        static void AddSignal(Transform t, Junction j, float offset)
        {
            GameObject go = new GameObject("Signal");
            go.transform.SetParent(t, false);
            TrafficSignal sig = go.AddComponent<TrafficSignal>();
            sig.offset = offset;
            j.signal = sig;
            if (j.s) Head(sig, j, j.fwd, TrafficSignal.NS);
            if (j.n) Head(sig, j, -j.fwd, TrafficSignal.NS);
            if (j.w) Head(sig, j, j.right, TrafficSignal.EW);
            if (j.e) Head(sig, j, -j.right, TrafficSignal.EW);
        }

        /// <summary>交差点の向こう側の左の歩道に柱を立て、車線の上まで腕を伸ばす（町の信号と同じ置き方）。</summary>
        static void Head(TrafficSignal sig, Junction j, Vector3 forward, int axis)
        {
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            sig.AddHead(axis, j.c + forward * (JHalf + 1.2f) - right * (RoadHalf + 1.2f) + Vector3.up * 0.15f, forward, RoadHalf + 1.2f - LaneOff - 0.3f);
        }

        /// <summary>
        /// 下道の車。左右それぞれ、表通りと裏通りを南の端の横道でつないだ道を、両向きに走る。
        /// 高速と同じで、プレイヤーの前後の見えない所に出し入れする（数を増やさずに、いつも近くを走っているように見せる）。
        /// </summary>
        static void BuildTraffic(Transform root, CourseInfo info, RoadPath[] avenues, Junction[,] js)
        {
            Transform t = new GameObject("SideTraffic").transform;
            t.SetParent(root, false);
            TrafficSpawner spawner = TrafficSpawner.Create(t, info, TrafficCatalog.Profile(), 505);
            spawner.spawnAheadMin = 250f;
            spawner.spawnAheadMax = 560f;
            spawner.spawnBehindMin = 60f;
            spawner.spawnBehindMax = 220f;
            spawner.despawnAhead = 640f;
            spawner.despawnBehind = 270f;
            spawner.hiddenMinDistance = 45f;
            spawner.visibleMinDistance = 240f;
            spawner.spawnSpacing = 28f;
            // {北から下りてくる通り, 南の端で移って北へ上る通り}
            int[,] pairs = { { 1, 0 }, { 0, 1 }, { 2, 3 }, { 3, 2 } };
            for (int k = 0; k < 4; k++)
            {
                int down = pairs[k, 0], up = pairs[k, 1];
                List<Vector3> pts = new List<Vector3>();
                List<float> stops = new List<float>();
                List<TrafficSignal> signals = new List<TrafficSignal>();
                int last = Crosses.Length - 1;
                RoadPath D = avenues[down], U = avenues[up];
                float d0 = D.SAtZ(js[0, down].c.z), d1 = D.SAtZ(js[last, down].c.z);
                float u0 = U.SAtZ(js[0, up].c.z), u1 = U.SAtZ(js[last, up].c.z);
                // 左側通行：下り（南向き）は道の右側、上り（北向き）は道の左側
                pts.AddRange(D.Polyline(d1 - 12f, d0 + 12f, 3f, s => LaneOff));
                Vector3 a = js[0, down].c, b = js[0, up].c;
                Vector3 along = (b - a).normalized, left = -Vector3.Cross(Vector3.up, along).normalized;
                Vector3 h0 = a + along * 12f + left * LaneOff, h1 = b - along * 12f + left * LaneOff;
                Corner(pts, h0, along);
                Corner(pts, U.Point(u0 + 12f, -LaneOff), (U.Point(u0 + 13f, 0f) - U.Point(u0 + 12f, 0f)).normalized, h1);
                pts.AddRange(U.Polyline(u0 + 15f, u1 - 12f, 3f, s => -LaneOff));

                Vector3[] arr = pts.ToArray();
                float[] cum = new float[arr.Length];
                for (int i = 1; i < arr.Length; i++) cum[i] = cum[i - 1] + Vector3.Distance(arr[i - 1], arr[i]);
                for (int pass = 0; pass < 2; pass++)
                {
                    int av = pass == 0 ? down : up;
                    for (int c = 0; c <= last; c++)
                    {
                        Junction j = js[c, av];
                        if (j.signal == null) continue;
                        Vector3 line = j.c + j.fwd * ((JHalf + 1.8f) * (pass == 0 ? 1f : -1f));
                        int best = 0;
                        float bd = float.MaxValue;
                        for (int i = 0; i < arr.Length; i++)
                        {
                            float dd = (arr[i] - line).sqrMagnitude;
                            if (dd < bd) { bd = dd; best = i; }
                        }
                        // いちばん近い点から停止線までの端数も足す
                        Vector3 dir = pass == 0 ? -j.fwd : j.fwd;
                        stops.Add(cum[best] + Vector3.Dot(line - arr[best], dir));
                        signals.Add(j.signal);
                    }
                }
                bool front = down == 1 || down == 2;
                spawner.AddStream(new TrafficSpawner.Stream
                {
                    route = new StreetRoute(arr),
                    laneSpeed = new[] { 13.2f },   // 約48〜55km/h
                    speedJitter = 2f,
                    count = 6,
                    opposite = front,              // 高速を北へ走るプレイヤーから見て、表通りを下ってくる車は対向
                    stopDist = stops.ToArray(),
                    stopSignal = signals.ToArray(),
                    stopAxis = new int[stops.Count],   // 全部 NS（0）
                });
            }
            spawner.BuildPool(t, info, "Side_");
        }

        /// <summary>点の列の終わりから、（via まで真っすぐ進んでから）to へ、向き toDir に入るようになめらかに曲がる。</summary>
        static void Corner(List<Vector3> pts, Vector3 to, Vector3 toDir, Vector3? via = null)
        {
            if (via.HasValue)
            {
                Vector3 s0 = pts[pts.Count - 1], s1 = via.Value;
                int m = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(s0, s1) / 3f));
                for (int i = 1; i <= m; i++) pts.Add(Vector3.Lerp(s0, s1, (float)i / m));
            }
            Vector3 p0 = pts[pts.Count - 1], dir = (p0 - pts[pts.Count - 2]).normalized;
            // 2 本の直線の交わる所を曲がりの頂点にする
            float den = dir.x * toDir.z - dir.z * toDir.x;
            Vector3 mid = (p0 + to) * 0.5f;
            if (Mathf.Abs(den) > 0.1f)
            {
                float u = ((to.x - p0.x) * toDir.z - (to.z - p0.z) * toDir.x) / den;
                mid = p0 + dir * u;
                mid.y = (p0.y + to.y) * 0.5f;
            }
            const int n = 12;
            for (int i = 1; i <= n; i++)
            {
                float k = (float)i / n;
                pts.Add(Vector3.Lerp(Vector3.Lerp(p0, mid, k), Vector3.Lerp(mid, to, k), k));
            }
        }

        /// <summary>下道の車の道。高架の上や隣の通りにいるプレイヤーも「この道の近く」とみなして、その前後に車を出す。</summary>
        class StreetRoute : PolylineRoute
        {
            const float Reach = 140f;
            public StreetRoute(Vector3[] points) : base(points) { }

            public override bool Project(Vector3 p, float guess, out float d, out float lateral)
            {
                base.Project(p, guess, out d, out lateral);
                Vector3 pos, fwd;
                Sample(d, 0f, out pos, out fwd);
                pos -= p;
                pos.y = 0f;
                return pos.sqrMagnitude < Reach * Reach;
            }
        }

        /// <summary>高架の下と、入口のランプの脇の空き地：舗装して、ところどころ駐車場にする。</summary>
        static void BuildLots(Transform root, Material paint)
        {
            Material pave = Prim.MatTex(MeshGen.ConcreteTexture(23, new Color(0.2f, 0.2f, 0.205f)), Color.white, 0f, 0f, 0.2f);
            Material stop = Prim.Mat(new Color(0.55f, 0.55f, 0.53f), 0f, 0f, 0.25f);
            string[] models = { "Car_Sedan", "Car_Minivan", "Car_Kei", "Car_Compact", "Car_BoxTruck", "Car_KeiVan", "Car_KeiTruck", "Car_VanCargo", "Car_Compact" };
            Color[] colors =
            {
                new Color(0.8f, 0.8f, 0.8f), new Color(0.06f, 0.06f, 0.07f), new Color(0.4f, 0.42f, 0.45f),
                new Color(0.1f, 0.16f, 0.35f), new Color(0.45f, 0.06f, 0.06f), new Color(0.75f, 0.72f, 0.62f),
            };
            System.Random rng = new System.Random(8931);
            float from = 285f;
            for (int c = 0; c < Crosses.Length; c++)
            {
                float to = Crosses[c].s;
                Transform t = new GameObject("Lot_" + c).transform;
                t.SetParent(root, false);
                // 舗装：左右の表通りの歩道の間を埋める（道より低いので、道やランプの下に隠れる）
                List<Vector3> v = new List<Vector3>();
                List<Vector2> uv = new List<Vector2>();
                List<int> tri = new List<int>();
                int n = Mathf.Max(1, Mathf.CeilToInt((to - from) / 12f));
                for (int i = 0; i < n; i++)
                {
                    Vector3 a0 = Edge(Mathf.Lerp(from, to, (float)i / n), 1), a1 = Edge(Mathf.Lerp(from, to, (float)i / n), 2);
                    Vector3 b0 = Edge(Mathf.Lerp(from, to, (float)(i + 1) / n), 1), b1 = Edge(Mathf.Lerp(from, to, (float)(i + 1) / n), 2);
                    Face(v, uv, tri, a0, b0, b1, Vector3.up);
                    Face(v, uv, tri, a0, b1, a1, Vector3.up);
                }
                Mesh mesh = new Mesh { name = "Lot" };
                for (int i = 0; i < uv.Count; i++) uv[i] = new Vector2(uv[i].x * 0.31f + uv[i].y * 0.09f, uv[i].y * 0.31f - uv[i].x * 0.09f);   // 模様を大きく、少し斜めにして、繰り返しを目立たせない
                mesh.SetVertices(v);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(tri, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                GameObject go = new GameObject("Lot");
                go.transform.SetParent(t, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = pave;

                // 駐車場：高架の下の両脇に、車を頭から入れる区画
                if (c > 0 && c % 2 == 1)
                {
                    Transform props = SideStreetCuller.Group(t, main.Point((from + to) * 0.5f, 7f), (to - from) * 0.5f);
                    BoxBatch lines = new BoxBatch(), stops = new BoxBatch();
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float inner = side < 0 ? 1.2f : 12.8f, outerLat = side < 0 ? -4f : 18f;
                        int k = 0;
                        for (float s = from + 16f; s < to - 14f; s += 2.7f, k++)
                        {
                            Quaternion rot = main.Rotation(s);
                            Vector3 p = Low(s, (inner + outerLat) * 0.5f, 0.012f);
                            lines.Add(p, rot, new Vector3(5.2f, 0.012f, 0.12f));
                            if (s + 2.7f >= to - 14f) break;
                            stops.Add(Low(s + 1.35f, inner + side * 0.7f, 0.06f), rot, new Vector3(0.15f, 0.12f, 1.7f));
                            if (rng.NextDouble() < 0.16)
                            {
                                Color col = colors[rng.Next(colors.Length)];
                                TrafficCarFactory.Body body = TrafficCarFactory.BuildBody(props, "Parked", col, models[rng.Next(4)], false);
                                body.go.transform.SetPositionAndRotation(Low(s + 1.35f, (inner + outerLat) * 0.5f, 0.01f), rot * Quaternion.Euler(0f, -side * 90f, 0f));
                                LightsOff(body.go);
                            }
                        }
                    }
                    lines.Build("LotLines", props, paint);
                    stops.Build("LotStops", props, stop);
                }
                from = to;
            }
        }

        static Vector3 Low(float s, float lat, float up)
        {
            Vector3 p = main.Point(s, lat);
            p.y = GroundY + 0.05f + up;
            return p;
        }

        /// <summary>表通り i（1・2）の、高速側の歩道の外の端。</summary>
        static Vector3 Edge(float s, int i)
        {
            float z = main.Point(s, 0f).z;
            return Low(s, Lat(i, z) + (i == 1 ? 1f : -1f) * (RoadHalf + Walk - 0.1f), 0f);
        }

        /// <summary>停めてある車：ライトとテールランプを消す。</summary>
        internal static void LightsOff(GameObject car)
        {
            foreach (MeshRenderer r in car.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] ms = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null || !ms[i].HasProperty("_EmissionColor") || ms[i].GetColor("_EmissionColor").maxColorComponent < 0.05f) continue;
                    ms[i] = new Material(ms[i]);
                    ms[i].SetColor("_EmissionColor", Color.black);
                    changed = true;
                }
                if (changed) r.sharedMaterials = ms;
            }
            foreach (Light l in car.GetComponentsInChildren<Light>(true)) l.enabled = false;
        }

        static void BuildStreet(Transform t, RoadPath P, float a, float b, Material road, Material walk, Material curb, Material gutter)
        {
            // 交差点の板の下へ少しもぐらせて、すき間を見せない
            MeshGen.Strip("TownRoad", t, P, Mathf.Max(0f, a - 1f), Mathf.Min(P.Length, b + 1f), -RoadHalf, RoadHalf, -RoadHalf, RoadHalf, 0f, 20f, road, true);
            const float bottom = -0.45f;
            for (int side = -1; side <= 1; side += 2)
            {
                float l = side < 0 ? -RoadHalf - Walk : RoadHalf + 0.16f, r = side < 0 ? -RoadHalf - 0.16f : RoadHalf + Walk;
                MeshGen.Extrude("Sidewalk", t, P, a, b, 0f, 0f, new[]
                {
                    new Vector2(l, bottom), new Vector2(l, 0.15f), new Vector2(r, 0.15f), new Vector2(r, bottom),
                }, walk, true, false);
                // 縁石：車道側の角を落とした形
                float k0 = side < 0 ? -RoadHalf - 0.18f : RoadHalf, k1 = side < 0 ? -RoadHalf : RoadHalf + 0.18f;
                Vector2[] cp = side < 0
                    ? new[] { new Vector2(k0, 0.1f), new Vector2(k0, 0.18f), new Vector2(k1 - 0.05f, 0.18f), new Vector2(k1, 0.12f), new Vector2(k1, -0.1f) }
                    : new[] { new Vector2(k0, -0.1f), new Vector2(k0, 0.12f), new Vector2(k0 + 0.05f, 0.18f), new Vector2(k1, 0.18f), new Vector2(k1, 0.1f) };
                MeshGen.Extrude("Curb", t, P, a, b, 0f, 0f, cp, curb, false, false);
                // 側溝（L形のコンクリート）
                float g0 = side < 0 ? -RoadHalf : RoadHalf - 0.45f, g1 = side < 0 ? -RoadHalf + 0.45f : RoadHalf;
                MeshGen.Strip("Gutter", t, P, a, b, g0, g1, g0, g1, 0.008f, 5f, gutter, false);
            }
        }

        static void BuildJunction(Transform t, Junction j, Material plain, Material walk, Material curb, BoxBatch marks)
        {
            Quaternion rot = Quaternion.LookRotation(j.fwd, Vector3.up);
            Prim.Box("Junction", t, j.c - Vector3.up * 0.09f, rot, new Vector3(JHalf * 2f, 0.2f, JHalf * 2f), plain, true);

            // 歩道の角：車が曲がれるよう、車道側を丸くえぐる。道の無い側はまっすぐふさぐ
            const float inner = RoadHalf, bottom = -0.45f, top = 0.15f;
            float size = JHalf - inner;
            List<Vector3> v = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<int> tri = new List<int>();
            bool[] arm = { j.n, j.e, j.s, j.w };
            Vector3[] dir = { j.fwd, j.right, -j.fwd, -j.right };
            for (int k = 0; k < 4; k++)
            {
                if (!arm[k])
                {
                    Vector3 side = Vector3.Cross(Vector3.up, dir[k]);
                    Prim.Box("Sidewalk", t, j.c + dir[k] * (inner + size * 0.5f) + Vector3.up * ((top + bottom) * 0.5f),
                        Quaternion.LookRotation(side, Vector3.up), new Vector3(size, top - bottom, JHalf * 2f), walk, true);
                    Prim.Box("Curb", t, j.c + dir[k] * (inner + 0.08f) + Vector3.up * 0.09f,
                        Quaternion.LookRotation(side, Vector3.up), new Vector3(0.18f, 0.18f, JHalf * 2f), curb);
                    continue;
                }
                Crosswalk(marks, j.c, dir[k]);
            }
            for (int k = 0; k < 4; k++)
            {
                int m = (k + 1) % 4;
                if (!arm[k] || !arm[m]) continue;
                Vector3 far = j.c + (dir[k] + dir[m]) * JHalf;   // 扇の中心（街区の角）
                const int seg = 8;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = Mathf.PI * 0.5f * i / seg, a1 = Mathf.PI * 0.5f * (i + 1) / seg;
                    Vector3 p0 = far - (dir[k] * Mathf.Cos(a0) + dir[m] * Mathf.Sin(a0)) * size;
                    Vector3 p1 = far - (dir[k] * Mathf.Cos(a1) + dir[m] * Mathf.Sin(a1)) * size;
                    Face(v, uv, tri, far + Vector3.up * top, p0 + Vector3.up * top, p1 + Vector3.up * top, Vector3.up);
                    Vector3 outward = ((p0 + p1) * 0.5f - far).normalized;
                    Vector3 up = Vector3.up * top, dn = Vector3.up * -0.1f;
                    Face(v, uv, tri, p0 + dn, p1 + dn, p1 + up, outward);
                    Face(v, uv, tri, p0 + dn, p1 + up, p0 + up, outward);
                }
            }
            if (v.Count > 0)
            {
                Mesh mesh = new Mesh { name = "Corner" };
                mesh.SetVertices(v);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(tri, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                GameObject go = new GameObject("Corner");
                go.transform.SetParent(t, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = walk;
                go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }

        /// <summary>三角形を1枚足す（normal の向きが表になるように頂点の順を選ぶ）。</summary>
        static void Face(List<Vector3> v, List<Vector2> uv, List<int> tri, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f) { Vector3 x = b; b = c; c = x; }
            int n = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            uv.Add(new Vector2(a.x, a.z) * 0.25f); uv.Add(new Vector2(b.x, b.z) * 0.25f); uv.Add(new Vector2(c.x, c.z) * 0.25f);
            tri.Add(n); tri.Add(n + 1); tri.Add(n + 2);
        }

        /// <summary>横断歩道と停止線。d：交差点の中心から出ていく向き。</summary>
        static void Crosswalk(BoxBatch b, Vector3 c, Vector3 d)
        {
            Vector3 right = Vector3.Cross(Vector3.up, -d).normalized;   // 入ってくる車から見て右
            Quaternion rot = Quaternion.LookRotation(d, Vector3.up);
            for (float x = -RoadHalf + 0.9f; x <= RoadHalf - 0.6f; x += 0.9f)
                b.Add(c + d * (JHalf - 2.4f) + right * x + Vector3.up * 0.017f, rot, new Vector3(0.45f, 0.012f, 3f));
            b.Add(c + d * (JHalf + 1.8f) - right * LaneOff + Vector3.up * 0.011f, rot, new Vector3(3.1f, 0.012f, 0.45f));
        }

        // =====================================================================
        // 歩道まわり
        // =====================================================================
        /// <summary>front：表通り（街路樹とガードパイプ）。裏通りは電柱と電線。outer：高速から離れる側（右 +1・左 -1）。</summary>
        static void Dress(Transform street, RoadPath P, float a, float b, bool front, int outer, int seed, LampGlow.Builder glow, RoadDecals decals, System.Random rng)
        {
            const float y = 0.15f;
            Transform t = SideStreetCuller.Group(street, P.Point((a + b) * 0.5f, 0f), (b - a) * 0.5f);   // 遠いときは描かない
            RealHighwayBuilder.NightDress(t, P, a + 3f, b - 3f, s => -(RoadHalf + Walk - 0.6f), s => RoadHalf + Walk - 0.6f,
                s => y, s => side => side * (RoadHalf + 0.6f), new System.Random(seed));
            for (float s = a + 6f; s < b - 6f; s += 11f + (float)rng.NextDouble() * 13f)
                decals.AddRandom(P, s, -RoadHalf + 0.8f, RoadHalf - 0.8f, x => 0.02f, rng, true);

            Color warm = new Color(1f, 0.87f, 0.66f);
            // 街灯：左右交互
            int n = 0;
            for (float s = a + 10f; s < b - 4f; s += 24f, n++)
            {
                int side = n % 2 == 0 ? 1 : -1;
                Quaternion rot = P.Rotation(s);
                Vector3 p = P.Point(s, side * (RoadHalf + 0.6f), y);
                if (CityKit.Ready) CityKit.Place("KitStreetLamp", t, p, side < 0 ? rot * Quaternion.Euler(0f, 180f, 0f) : rot, Vector3.one);
                glow.Add(P.Point(s, side * (RoadHalf - 0.9f), 7.6f), warm, 0.6f);
            }
            if (outer == 0) return;

            if (front)
            {
                // 街路樹：建物の側だけ（高架の側は影になるので植えない）
                if (CityKit.Ready)
                    for (float s = a + 18f; s < b - 8f; s += 16f)
                        CityKit.Place("KitTree", t, P.Point(s, outer * (RoadHalf + 1.1f), y), P.Rotation(s) * Quaternion.Euler(0f, (s * 37f) % 360f, 0f),
                            Vector3.one * (0.75f + (float)rng.NextDouble() * 0.2f));
                // ガードパイプ：高架の側
                BoxBatch g = new BoxBatch();
                for (float s = a + 8f; s < b - 16f; s += 21f)
                    for (float u = 0f; u < 12f; u += 2f)
                    {
                        Quaternion rot = P.Rotation(s + u + 1f);
                        float lat = -outer * (RoadHalf + 0.42f);
                        g.Add(P.Point(s + u, lat, y + 0.42f), rot, new Vector3(0.07f, 0.84f, 0.07f));
                        g.Add(P.Point(s + u + 1f, lat, y + 0.8f), rot, new Vector3(0.05f, 0.05f, 2.02f));
                        g.Add(P.Point(s + u + 1f, lat, y + 0.45f), rot, new Vector3(0.05f, 0.05f, 2.02f));
                    }
                g.Build("GuardPipe", t, Prim.Mat(new Color(0.82f, 0.83f, 0.82f), 0f, 0.3f, 0.5f));
            }
            else
            {
                // 裏通り：電柱と電線
                List<Vector3> v = new List<Vector3>();
                List<int> tri = new List<int>();
                Material wire = Prim.Mat(new Color(0.04f, 0.04f, 0.045f), 0f, 0.1f, 0.4f);
                bool have = false;
                Vector3 prev = Vector3.zero;
                for (float s = a + 5f; s < b - 2f && CityKit.Ready; s += 30f)
                {
                    Vector3 p = P.Point(s, outer * (RoadHalf + Walk - 0.4f), y);
                    CityKit.Place("KitDenchu", t, p, P.Rotation(s), Vector3.one);
                    if (have) CityKit.Wires(t, prev, p, P.Rotation(s) * Vector3.right, wire, v, tri);
                    prev = p;
                    have = true;
                }
                if (v.Count > 0)
                {
                    Mesh m = new Mesh { name = "Wires" };
                    m.SetVertices(v);
                    m.SetTriangles(tri, 0);
                    m.RecalculateNormals();
                    m.RecalculateBounds();
                    GameObject go = new GameObject("Wires");
                    go.transform.SetParent(t, false);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    MeshRenderer mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = wire;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }
    }

    /// <summary>下道の小物（街灯・木・電柱・駐車中の車など）を、カメラから遠いときは描かない（描画の回数を減らす）。光の玉と路面は別なので残る。</summary>
    public class SideStreetCuller : MonoBehaviour
    {
        const float Near = 330f;

        Vector3 center;
        float radius;
        GameObject props;
        float next;

        /// <summary>street の下に、まとめて出し入れする入れ物を作る。</summary>
        public static Transform Group(Transform street, Vector3 center, float radius)
        {
            SideStreetCuller c = street.gameObject.AddComponent<SideStreetCuller>();
            c.center = center;
            c.radius = radius;
            c.props = new GameObject("Props");
            c.props.transform.SetParent(street, false);
            return c.props.transform;
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.4f + Random.value * 0.2f;   // みんな同じ瞬間に調べない
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 d = cam.transform.position - center;
            d.y = 0f;
            float dist = d.magnitude - radius;
            bool on = props.activeSelf ? dist < Near + 20f : dist < Near;
            if (on != props.activeSelf) props.SetActive(on);
        }
    }
}
