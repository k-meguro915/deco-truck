using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 道筋を「直進」と「円弧」で描く道具。一定間隔の点と、各点の目安速度、
    /// 途中の停止線（信号）を記録する。
    /// yaw は北 (+Z) が 0、東 (+X) が 90 の向き。
    /// </summary>
    public class LanePath
    {
        public readonly List<Vector3> points = new List<Vector3>();
        public readonly List<float> speeds = new List<float>();
        public readonly List<float> stopDist = new List<float>();
        public readonly List<int> stopIndex = new List<int>();
        public readonly List<TrafficSignal> stopSignal = new List<TrafficSignal>();
        public readonly List<int> stopAxis = new List<int>();

        Vector3 pos;
        float yaw;
        float dist;
        readonly float step;
        float sinceLast;

        public LanePath(Vector3 start, float yawDeg, float speed, float step)
        {
            pos = start;
            yaw = yawDeg;
            this.step = step;
            points.Add(start);
            speeds.Add(speed);
        }

        Vector3 Dir { get { float r = yaw * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r)); } }

        void Advance(Vector3 p, float d, float speed)
        {
            dist += d;
            sinceLast += d;
            pos = p;
            if (sinceLast >= step - 1e-3f)
            {
                points.Add(p);
                speeds.Add(speed);
                sinceLast = 0f;
            }
        }

        public LanePath Straight(float length, float speed)
        {
            Vector3 dir = Dir;
            int n = Mathf.Max(1, Mathf.RoundToInt(length / 0.5f));
            float d = length / n;
            for (int i = 0; i < n; i++) Advance(pos + dir * d, d, speed);
            return this;
        }

        /// <summary>angleDeg がプラスなら右折、マイナスなら左折。</summary>
        public LanePath Arc(float radius, float angleDeg, float speed)
        {
            float sign = Mathf.Sign(angleDeg);
            Vector3 right = Vector3.Cross(Vector3.up, Dir).normalized;
            Vector3 center = pos + right * radius * sign;
            float arcLen = radius * Mathf.Abs(angleDeg) * Mathf.Deg2Rad;
            int n = Mathf.Max(2, Mathf.RoundToInt(arcLen / 0.5f));
            float startYaw = yaw;
            for (int i = 1; i <= n; i++)
            {
                float a = startYaw + angleDeg * i / n;
                float r = a * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
                Vector3 rgt = Vector3.Cross(Vector3.up, dir).normalized;
                Vector3 p = center - rgt * radius * sign;
                yaw = a;
                Advance(p, arcLen / n, speed);
            }
            yaw = startYaw + angleDeg;
            return this;
        }

        /// <summary>今いる場所を、信号の停止線として記録する。</summary>
        public LanePath Stop(TrafficSignal signal, int axis)
        {
            if (signal == null) return this;
            if (sinceLast > 0.01f)
            {
                // 停止線ちょうどの位置にも点を置く（自動運転が止まる位置を正確にするため）
                points.Add(pos);
                speeds.Add(speeds[speeds.Count - 1]);
                sinceLast = 0f;
            }
            stopDist.Add(dist);
            stopIndex.Add(points.Count - 1);
            stopSignal.Add(signal);
            stopAxis.Add(axis);
            return this;
        }

        public LanePath End()
        {
            if (sinceLast > 0.01f)
            {
                points.Add(pos);
                speeds.Add(speeds[speeds.Count - 1]);
                sinceLast = 0f;
            }
            return this;
        }
    }

    /// <summary>
    /// 高速を降りた先の「下道」と、納品先の商店街（夜街道商店街は ShotengaiKit の昭和の路面商店街）。
    ///
    ///   出口ランプの下 → 北へ（I1：T字路、信号）→ I2（信号）を左折して西へ
    ///   → I3・I4（信号）→ I5（信号）を右折して北へ → 夜街道商店街のアーチ
    ///   → まるかわ商店の荷捌き場で納品
    ///
    /// 道路は片側1車線（車線幅3.5m、路肩1.5m、歩道3m）。左側通行。制限速度は時速50〜60km。
    /// 一般車は信号を守り、前の車がいれば止まる。
    /// </summary>
    public static class TownBuilder
    {
        internal const float RoadHalf = 5f;          // 車道の半幅
        const float Walk = 3f;              // 歩道の幅
        internal const float LaneOff = 1.75f;        // 車線の中心（道路中心から）
        const float FrontSetback = RoadHalf + Walk + 0.5f;

        // 道路の中心線
        internal const float XA = 146.3f;            // 出口から北へ向かう通り
        internal const float XB = -93.7f;            // 商店街の通り
        internal const float ZW = 2720f;             // 西へ向かう通り
        internal const float Z1 = 2620f;             // I1 の横道
        internal const float Z6 = 3000f;             // 商店街の北端の横道
        public const float StartZ = 2522f;  // 出口ランプが地面に降りきる所
        public const float GoalZ = 2850f;
        // ご当地の届け先
        public const float PortRoadZ = Z1;  // 漁港へ向かう道（I1 を右折して東へ。高速の高架の下をくぐる）
        internal const float PortEndX = 305f;        // 漁港の道の突き当たり（この先は岸壁と海）
        const float PortGoalX = 255f;       // 魚市場の前
        internal const float OnsenEndX = -330f;      // 温泉街の通りの突き当たり（I5 を直進して西へ）
        const float OnsenGoalX = -262f;     // 湯けむり旅館の前

        const float CitySpeed = 14.5f;      // 一般車の速さ（約52km/h）。車ごとに少しずらす
        const float PlayerStraight = 13.5f; // 自動運転の目安（約49km/h）
        const float PlayerTurn = 5.2f;

        struct Junction
        {
            public Vector3 c;
            public float half;
            public bool n, s, e, w;
            public TrafficSignal signal;
            public Junction(float x, float z, float half, bool n, bool s, bool e, bool w)
            {
                c = new Vector3(x, 0f, z); this.half = half; this.n = n; this.s = s; this.e = e; this.w = w; signal = null;
            }
        }

        public class Result
        {
            public Vector3[] route;
            public float[] routeSpeed;
            public int[] stopIndex;
            public TrafficSignal[] stopSignal;
            public int[] stopAxis;
            public Vector3 goal;
            public Material roadMaterial;
            public Material plainMaterial;
            public Dest[] dests;            // 届け先ごとの道筋（Destination の順）
            public GameObject shopZone;
        }

        /// <summary>届け先ひとつぶんの、下道の道筋と案内とライバルの去り方。</summary>
        public class Dest
        {
            public Vector3[] route;
            public float[] routeSpeed;
            public int[] stopIndex;
            public TrafficSignal[] stopSignal;
            public int[] stopAxis;
            public Vector3 goal;
            public GameObject zone;          // 納品の判定（選んだ届け先のものだけ有効にする）
            public readonly List<int> cueIndex = new List<int>();     // 下道の道筋の中の点の番号
            public readonly List<string> cueText = new List<string>();
            public readonly List<NaviIcon> cueIcon = new List<NaviIcon>();
            public Vector3[] rivalTail;       // 納品のあと、ライバルが走り去る道（最初の点は goal）
            public float[] rivalTailSpeed;
            public void Cue(int i, string t, NaviIcon icon) { cueIndex.Add(i); cueText.Add(t); cueIcon.Add(icon); }
        }

        public static Result Build(Transform parent, CourseInfo info, Material steel)
        {
            Result res = new Result();
            Transform root = new GameObject("Town").transform;
            root.SetParent(parent, false);

            // ---- マテリアル ----
            Texture2D roadEm, roadNrm;
            Texture2D roadTex = BakedTextures.Road("town_road", out roadEm, out roadNrm);
            Material road = MeshGen.ApplyRoadSurface(Prim.MatTex(roadTex, Color.white, 1f, 0f, 0.22f, roadEm), roadNrm);
            RealHighwayBuilder.AsphaltDetail(road, "asphalt_st", 2.8f, 5.7f, 1.5f);
            Texture2D plainEm, plainNrm;
            Texture2D plainTex = BakedTextures.Road("town_plain", out plainEm, out plainNrm);
            Material plain = MeshGen.ApplyRoadSurface(Prim.MatTex(plainTex, Color.white, 1f, 0f, 0.22f, plainEm), plainNrm);
            RealHighwayBuilder.AsphaltDetail(plain, "asphalt_st", 2.8f, 5.7f, 1.5f);
            res.roadMaterial = road;
            res.plainMaterial = plain;
            Material walk = Prim.MatTex(MeshGen.ConcreteTexture(21, new Color(0.27f, 0.26f, 0.25f)), Color.white, 0f, 0f, 0.35f);
            Material curb = Prim.Mat(new Color(0.42f, 0.42f, 0.4f), 0f, 0f, 0.3f);
            Material paint = Prim.Mat(new Color(0.85f, 0.85f, 0.82f), 0.25f, 0f, 0.4f);
            Material lot = new Material(ShutoMats.CityLot());
            Color lotTint = TimeOfDay.IsDay ? new Color(0.72f, 0.74f, 0.77f) : new Color(0.18f, 0.21f, 0.27f);
            lot.color = lotTint;
            if (lot.HasProperty("_BaseColor")) lot.SetColor("_BaseColor", lotTint);
            lot.mainTextureScale = new Vector2(420f / 24f, 600f / 24f);
            if (lot.HasProperty("_BaseMap")) lot.SetTextureScale("_BaseMap", lot.mainTextureScale);

            // 町の地面（道路より少し下）
            Prim.Box("TownGround", root, new Vector3(-20f, -0.25f, 2800f), new Vector3(420f, 0.4f, 600f), lot, true);

            // ---- 交差点 ----
            Junction[] js =
            {
                new Junction(XA, Z1, 9f, true, true, true, true),        // I1：十字路（西へ横道、東は漁港へ）
                new Junction(XA, ZW, 15f, true, true, false, true),      // I2：左折
                new Junction(66.3f, ZW, 9f, true, true, true, true),     // I3
                new Junction(-13.7f, ZW, 9f, true, true, true, true),    // I4
                new Junction(XB, ZW, 15f, true, true, true, true),       // I5：右折
                new Junction(XB, Z6, 9f, false, true, true, false),      // I6：商店街の北端（信号なし）
                new Junction(SideStreets.TownX, Z1, 9f, false, true, true, true),   // I7：高速沿いの下道（SideStreets）が南から入る所（信号なし）
            };
            float[] offsets = { 0f, 21f, 9f, 16f, 23f };
            for (int i = 0; i < js.Length; i++)
            {
                Junction j = js[i];
                Prim.Box("Junction", root, j.c + Vector3.down * 0.01f, new Vector3(j.half * 2f, 0.02f, j.half * 2f), plain, true);
                if (i < 5)
                {
                    GameObject go = new GameObject("Signal_I" + (i + 1));
                    go.transform.SetParent(root, false);
                    TrafficSignal sig = go.AddComponent<TrafficSignal>();
                    sig.offset = offsets[i];
                    j.signal = sig;
                    // 各方向の灯器（交差点の向こう側の左の角に立てる）
                    if (j.s) AddHeads(sig, j, Vector3.forward, TrafficSignal.NS);
                    if (j.n) AddHeads(sig, j, Vector3.back, TrafficSignal.NS);
                    if (j.w) AddHeads(sig, j, Vector3.right, TrafficSignal.EW);
                    if (j.e) AddHeads(sig, j, Vector3.left, TrafficSignal.EW);
                }
                // 横断歩道と停止線
                if (j.s) Crosswalk(root, j, Vector3.forward, paint, i < 5);
                if (j.n) Crosswalk(root, j, Vector3.back, paint, i < 5);
                if (j.w) Crosswalk(root, j, Vector3.right, paint, i < 5);
                if (j.e) Crosswalk(root, j, Vector3.left, paint, i < 5);
                js[i] = j;
            }
            Junction I1 = js[0], I2 = js[1], I3 = js[2], I4 = js[3], I5 = js[4], I6 = js[5];

            // ---- 道路（交差点と交差点の間）----
            // (始点, 終点) はどちらも道路の中心。左右の建物を並べるかどうかも指定する
            // 夜街道商店街の通り（I5 から北の I6 まで）。昭和の路面商店街にする
            Street shopStreet = new Street(new Vector3(XB, 0f, ZW + I5.half), new Vector3(XB, 0f, Z6 - I6.half), true, true, 0f);
            List<Street> streets = new List<Street>
            {
                new Street(new Vector3(XA, 0f, StartZ), new Vector3(XA, 0f, Z1 - I1.half), true, true, 9f),
                new Street(new Vector3(XA, 0f, Z1 + I1.half), new Vector3(XA, 0f, ZW - I2.half), true, true, 9f),
                new Street(new Vector3(XA, 0f, ZW + I2.half), new Vector3(XA, 0f, 2830f), true, true, 9f),
                new Street(new Vector3(XA - I1.half, 0f, Z1), new Vector3(SideStreets.TownX + 9f, 0f, Z1), true, true, 0f),
                new Street(new Vector3(XA - I2.half, 0f, ZW), new Vector3(66.3f + I3.half, 0f, ZW), true, true, 0f),
                new Street(new Vector3(66.3f - I3.half, 0f, ZW), new Vector3(-13.7f + I4.half, 0f, ZW), true, true, 0f),
                new Street(new Vector3(-13.7f - I4.half, 0f, ZW), new Vector3(XB + I5.half, 0f, ZW), true, true, 0f),
                new Street(new Vector3(XB - I5.half, 0f, ZW), new Vector3(-175f, 0f, ZW), true, true, 0f),
                new Street(new Vector3(66.3f, 0f, ZW + I3.half), new Vector3(66.3f, 0f, 2805f), true, true, 0f),
                new Street(new Vector3(66.3f, 0f, ZW - I3.half), new Vector3(66.3f, 0f, 2635f), true, true, 0f),
                new Street(new Vector3(-13.7f, 0f, ZW + I4.half), new Vector3(-13.7f, 0f, 2805f), true, true, 0f),
                new Street(new Vector3(-13.7f, 0f, ZW - I4.half), new Vector3(-13.7f, 0f, 2635f), true, true, 0f),
                new Street(new Vector3(XB, 0f, ZW - I5.half), new Vector3(XB, 0f, 2635f), true, true, 0f),
                shopStreet,
                new Street(new Vector3(XB + I6.half, 0f, Z6), new Vector3(-10f, 0f, Z6), true, true, 0f),
                // ご当地の届け先へ：漁港（東）と温泉街（西）。建物はそれぞれの町並みとして別に建てる
                new Street(new Vector3(XA + I1.half, 0f, Z1), new Vector3(PortEndX, 0f, Z1), false, false, 0f),
                new Street(new Vector3(-175f, 0f, ZW), new Vector3(OnsenEndX, 0f, ZW), false, false, 0f),
                // 高速沿いの下道（SideStreets）とのつなぎ
                new Street(new Vector3(SideStreets.TownX - 9f, 0f, Z1), new Vector3(40f, 0f, Z1), true, true, 0f),
                new Street(new Vector3(SideStreets.TownX, 0f, SideStreets.TownZ), new Vector3(SideStreets.TownX, 0f, Z1 - 9f), true, true, 0f),
            };
            foreach (Street st in streets)
            {
                BuildStreet(root, st, road, walk, curb);
                NaviMap.AddRoad(new[] { st.a, st.b }, RoadHalf * 2f);
            }
            // 下道の路面の汚れ・補修跡・マンホール（全街道で1オブジェクト）
            {
                RoadDecals dec = new RoadDecals();
                System.Random rngD = new System.Random(1957);
                foreach (Street st in streets)
                {
                    RoadPath path = new RoadPath(new[] { st.a, st.b }, 2f);
                    for (float s = 14f; s < path.Length - 14f; s += 11f + (float)rngD.NextDouble() * 13f)
                        dec.AddRandom(path, s, -RoadHalf + 0.8f, RoadHalf - 0.8f, x => 0.02f, rngD, true);
                }
                dec.Build("TownRoadDecals", root, RealHighwayBuilder.DecalMat());
            }
            // 下道の歩道まわり（電柱・電線・ガードパイプ・植え込み・自販機・のぼり）
            TownStreetDress(root, streets, shopStreet);
            foreach (Junction j in js)
                NaviMap.AddRoad(new[] { j.c - Vector3.forward * j.half, j.c + Vector3.forward * j.half }, j.half * 2f);
            Prim.Box("WalkEnd", root, new Vector3(SideStreets.TownX, 0.075f, Z1 + 9f - Walk * 0.5f - 0.5f), new Vector3(18f, 0.15f, Walk + 1f), walk, true);   // I7 の北側
            // I6 の北側と I1 の東側は行き止まり：歩道でふさぐ
            Prim.Box("WalkEnd", root, new Vector3(XB, 0.075f, Z6 + I6.half + Walk * 0.5f), new Vector3(I6.half * 2f + Walk * 2f, 0.15f, Walk), walk, true);
            Prim.Box("WalkEnd", root, new Vector3(XA + I2.half + Walk * 0.5f, 0.075f, ZW), new Vector3(Walk, 0.15f, I2.half * 2f + Walk * 2f), walk, true);
            // 出口ランプの右側（対向車線の行き止まり）は導流帯の島
            Prim.Box("Island", root, new Vector3(XA + 4.2f, 0.075f, StartZ - 16f), new Vector3(7.6f, 0.15f, 32f), walk, true);

            // ---- 街並み ----
            BuildingGen.Palette pal = BuildingGen.MakePalette();
            System.Random rng = new System.Random(2026);
            Transform blocks = new GameObject("TownBlocks").transform;
            blocks.SetParent(root, false);
            Vector3 shopCenter = new Vector3(XB - FrontSetback - 9f, 0f, GoalZ);
            List<Rect> used = new List<Rect>();
            used.Add(new Rect(shopCenter.x - 9.5f, shopCenter.z - 15.5f, 19f, 31f));
            // 北端の突き当たり（I6 の北）に大きめのビル。道路は南側（yaw 90 の建物の +X 側）
            Vector3 endB = new Vector3(XB - 6f, -0.4f, Z6 + I6.half + Walk + 9f);
            BuildingGen.Build(blocks, endB, 90f, 16f, 40f, 34f, 1, true, rng, pal);
            used.Add(new Rect(endB.x - 20f, endB.z - 8f, 40f, 16f));
            // 夜街道商店街：通りの両側に店（まるかわ商店と交差点・高架にかかる所は外す）。ほかの通りの建物より先に建てる
            {
                Vector3 sd = shopStreet.Dir, sa = shopStreet.a;
                ShotengaiKit.Options so = new ShotengaiKit.Options
                {
                    name = "夜街道商店街", roadHalf = RoadHalf, walk = Walk, seed = 1957,
                    gateStart = false, gateEnd = false,   // 南の入口のアーチと、吊り提灯は BuildShoppingStreet にある
                    pennants = false, lightEvery = 3,
                    canPlace = (face, dir, side, w, d) =>
                    {
                        Vector3 rgt = Vector3.Cross(Vector3.up, dir).normalized;
                        Vector3 bc = face + rgt * side * (d * 0.5f);
                        Rect foot = new Rect(bc.x - d * 0.5f, bc.z - w * 0.5f, d, w);
                        if (NearJunction(face, js, w * 0.5f + 2f)) return false;
                        if (CourseBuilder.HitsHighway(bc, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, d, w)) return false;
                        foreach (Rect u in used) if (u.Overlaps(foot)) return false;
                        return true;
                    },
                    placed = (face, dir, side, w, d) =>
                    {
                        Vector3 rgt = Vector3.Cross(Vector3.up, dir).normalized;
                        Vector3 bc = face + rgt * side * (d * 0.5f);
                        used.Add(new Rect(bc.x - d * 0.5f, bc.z - w * 0.5f, d, w));
                    },
                };
                ShotengaiKit.Build(blocks, s => sa + sd * s, s => sd, 0f, shopStreet.Length, so);
            }
            foreach (Street st in streets)
                if (st != shopStreet) LineBuildings(blocks, st, js, rng, pal, used);
            foreach (Rect u in used) NaviMap.AddBlock(u);

            // ---- 街灯（温泉街の通りは提灯にするので除く）----
            foreach (Street st in streets)
                if (st.b.x > OnsenEndX + 1f && st != shopStreet) StreetLamps(root, st, steel);   // 商店街はすずらん灯

            // ---- 商店街のアーチと納品先 ----
            BuildShoppingStreet(root, steel, shopCenter, res, info);

            // ---- ご当地の届け先の町並み ----
            Dest[] dests = { new Dest(), new Dest(), new Dest() };
            dests[0].zone = res.shopZone;
            dests[0].goal = res.goal;
            BuildPort(root, steel, dests[1]);
            BuildOnsen(root, steel, dests[2]);

            // ---- プレイヤーの道筋（自動運転・残り距離に使う。点は5m間隔）----
            float x0 = XA - LaneOff - 13f;
            float stop5 = XB + I5.half + 1.5f;
            float arcStart = ZW - LaneOff - 13f;
            {
                // 商店街：I2 を左折 → I5 を右折 → まるかわ商店
                LanePath p = new LanePath(new Vector3(XA - LaneOff, 0f, StartZ), 0f, PlayerStraight, 5f);
                p.Straight(Z1 - I1.half - 1.5f - StartZ, PlayerStraight).Stop(I1.signal, TrafficSignal.NS);
                p.Straight((ZW - I2.half - 1.5f) - (Z1 - I1.half - 1.5f), PlayerStraight).Stop(I2.signal, TrafficSignal.NS);
                p.Straight(arcStart - (ZW - I2.half - 1.5f), PlayerTurn).Arc(13f, -90f, PlayerTurn);
                p.Straight(x0 - (66.3f + I3.half + 1.5f), PlayerStraight).Stop(I3.signal, TrafficSignal.EW);
                p.Straight(80f, PlayerStraight).Stop(I4.signal, TrafficSignal.EW);
                p.Straight((-13.7f + I4.half + 1.5f) - stop5, PlayerStraight).Stop(I5.signal, TrafficSignal.EW);
                float arc5 = XB - LaneOff + 13f;
                p.Straight(stop5 - arc5, PlayerTurn).Arc(13f, 90f, PlayerTurn);
                p.Straight(GoalZ - (ZW - LaneOff + 13f), PlayerStraight).End();
                Dest d = dests[0];
                Fill(d, p);
                d.Cue(d.stopIndex[1] + 2, "信号を左折", NaviIcon.Left);
                d.Cue(d.stopIndex[4] + 2, "信号を右折", NaviIcon.Right);
                d.Cue(d.route.Length - 1, "目的地　左側　まるかわ商店", NaviIcon.Goal);
                // ライバル：納品のあと北端の交差点（I6）を右折して、建物の陰で見えなくなってから消える
                Vector3 g = d.route[d.route.Length - 1];
                LanePath tail = new LanePath(g, 0f, 12f, 5f);
                tail.Straight(2993.75f - g.z, 12f).Arc(8f, 90f, 6f).Straight(70f, 12f).End();
                d.rivalTail = tail.points.ToArray();
                d.rivalTailSpeed = tail.speeds.ToArray();
            }
            {
                // 漁港：I1 を右折して東へ → 高架の下をくぐって漁港の門 → 魚市場の前
                LanePath p = new LanePath(new Vector3(XA - LaneOff, 0f, StartZ), 0f, PlayerStraight, 5f);
                p.Straight(Z1 - I1.half - 1.5f - StartZ, PlayerStraight).Stop(I1.signal, TrafficSignal.NS);
                const float r = 10.5f;
                float zArc = Z1 + LaneOff - r;
                p.Straight(zArc - (Z1 - I1.half - 1.5f), PlayerTurn).Arc(r, 90f, PlayerTurn);
                float xs = XA - LaneOff + r;
                p.Straight(PortGoalX - xs, PlayerStraight).End();
                Dest d = dests[1];
                Fill(d, p);
                d.Cue(d.stopIndex[0] + 2, "信号を右折　漁港方面", NaviIcon.Right);
                d.Cue(d.route.Length - 1, "目的地　左側　漁港の魚市場", NaviIcon.Goal);
                // ライバル：岸壁の手前を左へ曲がり、北の船着き場へ走り去る
                Vector3 g = d.route[d.route.Length - 1];
                LanePath tail = new LanePath(g, 90f, 12f, 5f);
                tail.Straight(44f, 10f).Arc(8f, -90f, 6f).Straight(60f, 11f).End();
                d.rivalTail = tail.points.ToArray();
                d.rivalTailSpeed = tail.speeds.ToArray();
            }
            {
                // 温泉街：I2 を左折 → I5 を直進して西へ → 温泉街の門 → 湯けむり旅館の前
                LanePath p = new LanePath(new Vector3(XA - LaneOff, 0f, StartZ), 0f, PlayerStraight, 5f);
                p.Straight(Z1 - I1.half - 1.5f - StartZ, PlayerStraight).Stop(I1.signal, TrafficSignal.NS);
                p.Straight((ZW - I2.half - 1.5f) - (Z1 - I1.half - 1.5f), PlayerStraight).Stop(I2.signal, TrafficSignal.NS);
                p.Straight(arcStart - (ZW - I2.half - 1.5f), PlayerTurn).Arc(13f, -90f, PlayerTurn);
                p.Straight(x0 - (66.3f + I3.half + 1.5f), PlayerStraight).Stop(I3.signal, TrafficSignal.EW);
                p.Straight(80f, PlayerStraight).Stop(I4.signal, TrafficSignal.EW);
                p.Straight((-13.7f + I4.half + 1.5f) - stop5, PlayerStraight).Stop(I5.signal, TrafficSignal.EW);
                p.Straight(stop5 - (-175f), PlayerStraight);
                p.Straight(-175f - OnsenGoalX, 10f).End();      // 温泉街の中はゆっくり
                Dest d = dests[2];
                Fill(d, p);
                d.Cue(d.stopIndex[1] + 2, "信号を左折", NaviIcon.Left);
                d.Cue(d.stopIndex[4] + 2, "信号を直進　温泉街方面", NaviIcon.Straight);
                d.Cue(d.route.Length - 1, "目的地　左側　湯けむり旅館", NaviIcon.Goal);
                // ライバル：旅館の先の駐車場へ左折して、建物の陰に消える
                Vector3 g = d.route[d.route.Length - 1];
                LanePath tail = new LanePath(g, 270f, 10f, 5f);
                tail.Straight(28f, 9f).Arc(8f, -90f, 5f).Straight(32f, 8f).End();
                d.rivalTail = tail.points.ToArray();
                d.rivalTailSpeed = tail.speeds.ToArray();
            }
            res.dests = dests;
            Dest d0 = dests[0];
            res.route = d0.route;
            res.routeSpeed = d0.routeSpeed;
            res.stopIndex = d0.stopIndex;
            res.stopSignal = d0.stopSignal;
            res.stopAxis = d0.stopAxis;

            // ---- 一般車 ----
            BuildTraffic(root, info, I1, I2, I3, I4, I5);
            return res;
        }

        // =====================================================================
        // 道路
        // =====================================================================
        class Street
        {
            public Vector3 a, b;
            public bool leftBuildings, rightBuildings;
            public float maxDepth;       // 建物の奥行きの上限（0 なら制限なし）。高架の下に入らないように
            public Street(Vector3 a, Vector3 b, bool l, bool r, float maxDepth)
            {
                this.a = a; this.b = b; leftBuildings = l; rightBuildings = r; this.maxDepth = maxDepth;
            }
            public Vector3 Dir { get { return (b - a).normalized; } }
            public Vector3 Right { get { return Vector3.Cross(Vector3.up, Dir).normalized; } }
            public float Length { get { return Vector3.Distance(a, b); } }
        }

        static void BuildStreet(Transform root, Street st, Material road, Material walk, Material curb)
        {
            RoadPath path = new RoadPath(new[] { st.a, st.b }, 2f);
            float len = path.Length;
            MeshGen.Strip("TownRoad", root, path, 0f, len, -RoadHalf, RoadHalf, -RoadHalf, RoadHalf, 0f, 20f, road, true);
            Quaternion rot = Quaternion.LookRotation(st.Dir, Vector3.up);
            Vector3 mid = (st.a + st.b) * 0.5f;
            // 歩道のコンクリート絵が街道の長さ方向へ引き伸ばされないよう、街道ごとに複製して縮尺を合わせる
            Material walkScaled = new Material(walk);
            walkScaled.mainTextureScale = new Vector2(0.75f, len / 4f);
            if (walkScaled.HasProperty("_BaseMap")) walkScaled.SetTextureScale("_BaseMap", walkScaled.mainTextureScale);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 c = mid + st.Right * side * (RoadHalf + Walk * 0.5f) + Vector3.up * 0.075f;
                Prim.Box("Sidewalk", root, c, rot, new Vector3(Walk, 0.15f, len), walkScaled, true);
                Vector3 k = mid + st.Right * side * (RoadHalf + 0.08f) + Vector3.up * 0.09f;
                Prim.Box("Curb", root, k, rot, new Vector3(0.16f, 0.18f, len), curb);
            }
        }

        static void Crosswalk(Transform root, Junction j, Vector3 forward, Material paint, bool stopLine)
        {
            // forward：交差点へ入ってくる車の向き。横断歩道は交差点の手前の端の内側
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 edge = j.c - forward * j.half;
            Quaternion rot = Quaternion.LookRotation(forward, Vector3.up);
            for (float x = -RoadHalf + 0.45f; x <= RoadHalf - 0.3f; x += 0.9f)
                Prim.Box("Zebra", root, edge + forward * 2.6f + right * x + Vector3.up * 0.006f, rot, new Vector3(0.45f, 0.012f, 3.6f), paint);
            if (stopLine)
                Prim.Box("StopLine", root, edge - forward * 1.5f + right * (-LaneOff) + Vector3.up * 0.006f, rot, new Vector3(3.4f, 0.012f, 0.45f), paint);
        }

        static void AddHeads(TrafficSignal sig, Junction j, Vector3 forward, int axis)
        {
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            // 向こう側の左の歩道に柱を立て、車線の上まで腕を伸ばす
            Vector3 basePos = j.c + forward * (j.half + 1.2f) - right * (RoadHalf + 1.2f) + Vector3.up * 0.15f;
            sig.AddHead(axis, basePos, forward, RoadHalf + 1.2f - LaneOff - 0.3f);
        }

        // =====================================================================
        // 建物・街灯
        // =====================================================================
        static bool NearJunction(Vector3 p, Junction[] js, float margin)
        {
            foreach (Junction j in js)
                if (Mathf.Abs(p.x - j.c.x) < j.half + margin && Mathf.Abs(p.z - j.c.z) < j.half + margin) return true;
            return false;
        }

        /// <summary>プレイヤーが通る信号の交差点（I1〜I5）の中か、その手前・先 margin（m）以内か。</summary>
        internal static bool NearCrossing(Vector3 p, float margin)
        {
            return At(p, XA, Z1, 9f + margin) || At(p, XA, ZW, 15f + margin) || At(p, 66.3f, ZW, 9f + margin)
                || At(p, -13.7f, ZW, 9f + margin) || At(p, XB, ZW, 15f + margin);
        }

        static bool At(Vector3 p, float x, float z, float half) { return Mathf.Abs(p.x - x) < half && Mathf.Abs(p.z - z) < half; }

        static void LineBuildings(Transform parent, Street st, Junction[] js, System.Random rng, BuildingGen.Palette pal, List<Rect> used)
        {
            Vector3 dir = st.Dir, right = st.Right;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            for (int side = -1; side <= 1; side += 2)
            {
                if (side < 0 && !st.leftBuildings) continue;
                if (side > 0 && !st.rightBuildings) continue;
                float s = 2f;
                float len = st.Length;
                while (s < len - 4f)
                {
                    float frontage = 9f + (float)rng.NextDouble() * 9f;
                    float depth = 11f + (float)rng.NextDouble() * 8f;
                    if (st.maxDepth > 0f && side > 0) depth = Mathf.Min(depth, st.maxDepth);
                    float center = s + frontage * 0.5f;
                    if (center + frontage * 0.5f > len) break;
                    float setback = FrontSetback + ((Mathf.RoundToInt(center * 10f) * 37 + (side > 0 ? 17 : 0)) % 5) * 0.35f;
                    Vector3 front = st.a + dir * center + right * side * setback;
                    Vector3 basePos = front + right * side * (depth * 0.5f);
                    // 道路はすべて東西か南北なので、建物の敷地は x-z の長方形で重なりを調べる
                    bool alongZ = Mathf.Abs(dir.z) > 0.5f;
                    float sx = alongZ ? depth : frontage, sz = alongZ ? frontage : depth;
                    Rect foot = new Rect(basePos.x - sx * 0.5f, basePos.z - sz * 0.5f, sx, sz);
                    bool skip = NearJunction(front, js, frontage * 0.5f + 3f);
                    // 高速の高架・出口ランプにかかる所には建てない（建物が高架を突き抜けないように）
                    if (!skip && CourseBuilder.HitsHighway(basePos, yaw, depth, frontage))
                    {
                        skip = true;
                        CourseBuilder.SkippedBuildings++;
                        Debug.Log("[TownBuilder] 高速にかかるので建物を置かなかった：" + basePos.ToString("F0"));
                    }
                    foreach (Rect u in used)
                        if (!skip && u.Overlaps(foot)) skip = true;
                    if (!skip)
                    {
                        float h = 8f + (float)rng.NextDouble() * 16f;
                        if (rng.NextDouble() < 0.18) h += 12f + (float)rng.NextDouble() * 22f;
                        // 道路側が建物のどちら側か：右側の建物は道路が -X 側、左側は +X 側（建物の向き yaw 基準）
                        int roadSide = side > 0 ? -1 : 1;
                        BuildingGen.Build(parent, new Vector3(basePos.x, -0.4f, basePos.z), yaw, depth, frontage, h, roadSide, true, rng, pal);
                        used.Add(foot);
                    }
                    s += frontage + 0.4f + (float)rng.NextDouble() * 1.2f;
                }
            }
        }


        /// <summary>
        /// 下道が寂しくならないよう、歩道まわりに日本の生活感のある物を置く。
        /// 電柱・電線・ガードパイプ・植え込み・木箱は材質ごとに1メッシュへまとめ、
        /// 自販機とのぼり・立て看板は実在高速側の部品を流用する。
        /// </summary>
        static void TownStreetDress(Transform root, List<Street> streets, Street shopStreet)
        {
            BoxBatch concrete = new BoxBatch();
            BoxBatch dark = new BoxBatch();
            BoxBatch guard = new BoxBatch();
            BoxBatch green = new BoxBatch();
            BoxBatch crate = new BoxBatch();
            System.Random rng = new System.Random(777);

            for (int si = 0; si < streets.Count; si++)
            {
                Street st = streets[si];
                if (st == shopStreet) continue;   // 商店街は ShotengaiKit 側に電柱・のぼりがある
                Vector3 dir = st.Dir, right = st.Right;
                Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
                float len = st.Length;
                RoadPath path = new RoadPath(new[] { st.a, st.b }, 2f);

                // 自販機と街灯の光だまり、のぼり旗と立て看板
                RealHighwayBuilder.NightDress(root, path, 0f, len,
                    s => -(RoadHalf + Walk - 0.6f), s => RoadHalf + Walk - 0.6f,
                    s => 0.15f, s => side => side * (RoadHalf + 0.6f), new System.Random(4000 + si));
                RealHighwayBuilder.ShopFronts(root, path, 0f, len, s => -3.4f, s => 3.4f, s => 0.15f);

                // 電柱と電線（片側。通りごとに反対側へ）
                int poleSide = si % 2 == 0 ? 1 : -1;
                Vector3 prevTop = Vector3.zero;
                bool havePrev = false;
                for (float s = 16f; s < len - 8f; s += 30f)
                {
                    Vector3 b = st.a + dir * s + right * poleSide * (RoadHalf + Walk - 0.45f) + Vector3.up * 0.15f;
                    concrete.Add(b + Vector3.up * 5.25f, rot, new Vector3(0.34f, 10.5f, 0.34f));
                    concrete.Add(b + Vector3.up * 9.9f, rot, new Vector3(1.8f, 0.12f, 0.12f));
                    if (rng.NextDouble() < 0.45)
                        dark.Add(b - right * poleSide * 0.5f + Vector3.up * 8.2f, rot, new Vector3(0.55f, 1.1f, 0.55f));
                    Vector3 top = b + Vector3.up * 9.9f;
                    if (havePrev)
                    {
                        for (int wi = -1; wi <= 1; wi++)
                        {
                            Vector3 p0 = prevTop + right * (wi * 0.5f);
                            Vector3 p1 = top + right * (wi * 0.5f);
                            Vector3 q0 = p0;
                            for (int seg = 1; seg <= 3; seg++)
                            {
                                float t = seg / 3f;
                                Vector3 q1 = Vector3.Lerp(p0, p1, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * 0.45f);
                                Vector3 mid = (q0 + q1) * 0.5f;
                                dark.Add(mid, Quaternion.LookRotation(q1 - q0, Vector3.up),
                                    new Vector3(0.03f, 0.03f, Vector3.Distance(q0, q1) + 0.05f));
                                q0 = q1;
                            }
                        }
                    }
                    prevTop = top;
                    havePrev = true;
                }

                // ガードパイプ（区間を空けながら両側に）
                for (int side = -1; side <= 1; side += 2)
                {
                    float start = 10f + ((si + (side > 0 ? 7 : 0)) % 9);
                    for (float s = start; s < len - 14f; s += 21f)
                    {
                        float segLen = Mathf.Min(12f, len - 10f - s);
                        if (segLen < 5f) break;
                        Vector3 c = st.a + dir * (s + segLen * 0.5f) + right * side * (RoadHalf + 0.35f);
                        guard.Add(c + Vector3.up * 0.72f, rot, new Vector3(0.06f, 0.06f, segLen));
                        guard.Add(c + Vector3.up * 0.42f, rot, new Vector3(0.05f, 0.05f, segLen));
                        for (float ps = s; ps <= s + segLen + 0.1f; ps += 3f)
                        {
                            Vector3 p = st.a + dir * ps + right * side * (RoadHalf + 0.35f);
                            guard.Add(p + Vector3.up * 0.43f, rot, new Vector3(0.07f, 0.62f, 0.07f));
                        }
                    }
                }

                // 植え込みと木箱（建物側の歩道に、ときどき）
                int k = 0;
                for (float s = 22f + (si % 5) * 3f; s < len - 10f; s += 34f, k++)
                {
                    int side = (k + si) % 2 == 0 ? 1 : -1;
                    Vector3 p = st.a + dir * s + right * side * (RoadHalf + Walk - 0.55f) + Vector3.up * 0.15f;
                    if (rng.NextDouble() < 0.55)
                    {
                        crate.Add(p + Vector3.up * 0.25f, rot, new Vector3(0.65f, 0.5f, 1.7f));
                        green.Add(p + Vector3.up * 0.68f, rot, new Vector3(0.55f, 0.38f, 1.55f));
                    }
                    else
                    {
                        crate.Add(p + Vector3.up * 0.28f, rot, new Vector3(0.7f, 0.55f, 0.9f));
                        crate.Add(p + dir * 0.15f + Vector3.up * 0.82f, rot, new Vector3(0.6f, 0.5f, 0.75f));
                    }
                }
            }

            concrete.Build("TownPoles", root, Prim.Mat(new Color(0.5f, 0.49f, 0.46f), 0f, 0f, 0.3f));
            dark.Build("TownWires", root, Prim.Mat(new Color(0.05f, 0.05f, 0.05f), 0f, 0f, 0.25f));
            guard.Build("TownGuardPipe", root, Prim.Mat(new Color(0.72f, 0.74f, 0.72f), 0f, 0.35f, 0.5f));
            green.Build("TownPlanters", root, Prim.Mat(new Color(0.13f, 0.3f, 0.14f), 0f, 0f, 0.25f));
            crate.Build("TownCrates", root, Prim.Mat(new Color(0.42f, 0.31f, 0.19f), 0f, 0f, 0.3f));
        }

        static void StreetLamps(Transform root, Street st, Material steel)
        {
            Material head = Prim.Mat(new Color(1f, 0.93f, 0.8f), 6f);
            Color warm = new Color(1f, 0.9f, 0.74f);
            Vector3 dir = st.Dir, right = st.Right;
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
            int k = 0;
            for (float s = 12f; s < st.Length - 6f; s += 32f, k++)
            {
                int side = (k % 2 == 0) ? -1 : 1;
                Vector3 basePos = st.a + dir * s + right * side * (RoadHalf + 0.6f) + Vector3.up * 0.15f;
                Prim.Box("TownLampPole", root, basePos + Vector3.up * 3.6f, rot, new Vector3(0.14f, 7.2f, 0.14f), steel);
                Vector3 h = basePos + right * (-side) * 1.3f + Vector3.up * 7.1f;
                Prim.Box("TownLampArm", root, basePos + right * (-side) * 0.65f + Vector3.up * 7.2f, Quaternion.LookRotation(right, Vector3.up), new Vector3(0.08f, 0.08f, 1.3f), steel);
                Prim.Box("TownLampHead", root, h, rot, new Vector3(0.45f, 0.12f, 0.8f), head);
                SpotLamp(root, h - Vector3.up * 0.2f, warm, 18f, 34f);
            }
        }

        static Light SpotLamp(Transform root, Vector3 position, Color color, float range, float intensity)
        {
            GameObject go = new GameObject("TownLampLight");
            go.transform.SetParent(root, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 140f;
            l.innerSpotAngle = 70f;
            l.range = range;
            l.intensity = intensity;
            l.color = color;
            l.shadows = LightShadows.None;
            return l;
        }

        // =====================================================================
        // 夜街道商店街：入口のアーチ、まるかわ商店、荷捌き場（納品場所）
        // =====================================================================
        static void BuildShoppingStreet(Transform root, Material steel, Vector3 shopCenter, Result res, CourseInfo info)
        {
            Material archMat = Prim.Mat(new Color(0.75f, 0.1f, 0.12f), 0.15f, 0.3f, 0.6f);
            Material gold = Prim.Mat(new Color(1f, 0.76f, 0.3f), 0.3f, 1f, 0.8f);

            // ---- アーチ（商店街の入口）----
            float az = ZW + 26f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 pp = new Vector3(XB + side * (RoadHalf + 1.4f), 0.15f, az);
                Prim.Box("ArchPost", root, pp + Vector3.up * 3.6f, new Vector3(0.5f, 7.2f, 0.5f), archMat);
                Prim.Box("ArchPostCap", root, pp + Vector3.up * 7.25f, new Vector3(0.7f, 0.15f, 0.7f), gold);
            }
            Prim.Box("ArchBeam", root, new Vector3(XB, 7.9f, az), new Vector3(RoadHalf * 2f + 4.4f, 1.8f, 0.5f), archMat);
            Prim.Box("ArchTrim", root, new Vector3(XB, 8.85f, az), new Vector3(RoadHalf * 2f + 4.8f, 0.12f, 0.6f), gold);
            Prim.Box("ArchTrim", root, new Vector3(XB, 6.95f, az), new Vector3(RoadHalf * 2f + 4.8f, 0.12f, 0.6f), gold);
            Texture2D archTex = Resources.Load<Texture2D>("Signs/shotengai");
            if (archTex != null)
            {
                Material m = Prim.MatTex(archTex, Color.white, 1.5f, 0f, 0.3f);
                Prim.Quad("ArchSign", root, new Vector3(XB, 7.9f, az - 0.27f), Quaternion.identity, RoadHalf * 2f + 3.6f, 1.55f, m);
                Prim.Quad("ArchSign", root, new Vector3(XB, 7.9f, az + 0.27f), Quaternion.Euler(0f, 180f, 0f), RoadHalf * 2f + 3.6f, 1.55f, m);
            }
            // アーチから下がる提灯
            Material lantern = Prim.Mat(new Color(1f, 0.35f, 0.15f), 3f);
            for (float x = -RoadHalf - 1f; x <= RoadHalf + 1f; x += 2.2f)
                Prim.Sphere("ArchLantern", root, new Vector3(XB + x, 6.45f, az), 0.55f, lantern);
            SpotLamp(root, new Vector3(XB, 6.6f, az - 2f), new Color(1f, 0.6f, 0.35f), 16f, 30f);

            // 商店街の吊り提灯（通りの上に張ったワイヤー）
            for (float z = az + 16f; z < Z6 - 20f; z += 16f)
            {
                Prim.Box("Wire", root, new Vector3(XB, 6.2f, z), new Vector3(RoadHalf * 2f + 6f, 0.03f, 0.03f), steel);
                for (float x = -RoadHalf; x <= RoadHalf; x += 2.5f)
                    Prim.Sphere("StreetLantern", root, new Vector3(XB + x, 5.85f, z), 0.42f, lantern);
            }

            // ---- まるかわ商店（荷捌き場のある2階建て）----
            float faceX = XB - FrontSetback;               // 店の正面（道路側）の x
            Material wall = Prim.Mat(new Color(0.55f, 0.5f, 0.42f), 0f, 0f, 0.3f);
            Material roof = Prim.Mat(new Color(0.18f, 0.2f, 0.25f), 0f, 0.4f, 0.5f);
            Material shutter = Prim.MatTex(MeshGen.SoundWallTexture(), new Color(0.75f, 0.76f, 0.78f), 0f, 0.5f, 0.5f);
            Material lit = Prim.Mat(new Color(1f, 0.92f, 0.75f), 1.6f);
            Vector3 sc = shopCenter;
            Prim.Box("Shop", root, new Vector3(sc.x, 4.2f, sc.z), new Vector3(18f, 8.4f, 30f), wall);
            Prim.Box("ShopRoof", root, new Vector3(sc.x, 8.55f, sc.z), new Vector3(18.6f, 0.3f, 30.6f), roof);
            // 店頭（明るいガラス）と、荷捌き場の大きなシャッター（開いていて中が明るい）
            Prim.Quad("ShopFront", root, new Vector3(faceX - 0.02f, 1.9f, sc.z + 9f), Quaternion.Euler(0f, 270f, 0f), 10f, 3.2f, lit);
            Prim.Quad("LoadingDoor", root, new Vector3(faceX - 0.02f, 2.3f, sc.z - 5f), Quaternion.Euler(0f, 270f, 0f), 9f, 4.2f, Prim.Mat(new Color(0.9f, 0.85f, 0.7f), 0.9f));
            Prim.Box("Shutter", root, new Vector3(faceX - 0.1f, 4.8f, sc.z - 5f), new Vector3(0.2f, 0.8f, 9.4f), shutter);
            // ひさし
            Prim.Box("Awning", root, new Vector3(faceX + 1.4f, 3.7f, sc.z + 2f), new Vector3(2.8f, 0.15f, 28f), Prim.Mat(new Color(0.1f, 0.35f, 0.2f), 0.2f, 0f, 0.4f));
            Texture2D shopTex = Resources.Load<Texture2D>("Signs/marukawa");
            if (shopTex != null)
                Prim.Quad("ShopSign", root, new Vector3(faceX + 0.05f, 6.2f, sc.z), Quaternion.Euler(0f, 270f, 0f), 16f, 2.6f, Prim.MatTex(shopTex, Color.white, 1.4f, 0f, 0.3f));
            Texture2D bayTex = Resources.Load<Texture2D>("Signs/nisabaki");
            if (bayTex != null)
            {
                // 通りを北上する車から見える袖看板
                Vector3 bp = new Vector3(faceX + 1.5f, 5.1f, sc.z - 13f);
                Prim.Box("BaySignPost", root, bp + new Vector3(-0.75f, 0f, 0f), new Vector3(1.5f, 0.08f, 0.08f), steel);
                Material bm = Prim.MatTex(bayTex, Color.white, 1.5f, 0f, 0.3f);
                Prim.Quad("BaySign", root, bp, Quaternion.identity, 2.4f, 2.4f, bm);
                Prim.Quad("BaySign", root, bp, Quaternion.Euler(0f, 180f, 0f), 2.4f, 2.4f, bm);
            }
            SpotLamp(root, new Vector3(faceX + 2f, 6.5f, sc.z - 5f), new Color(0.85f, 1f, 0.9f), 20f, 45f);
            SpotLamp(root, new Vector3(faceX + 2f, 6.5f, sc.z + 9f), new Color(1f, 0.9f, 0.75f), 18f, 35f);

            // ---- 納品場所（荷捌き場の前の左車線）----
            Vector3 g = new Vector3(XB - LaneOff, 0f, GoalZ);
            res.goal = g;
            info.goalPosition = g;
            Material goalMat = Prim.Mat(new Color(0.1f, 0.6f, 0.3f), 0.8f);
            Prim.Box("GoalMark", root, g + Vector3.up * 0.012f, new Vector3(3.3f, 0.02f, 16f), goalMat);
            Material goalLine = Prim.Mat(new Color(0.1f, 0.95f, 0.45f), 2.5f);
            Prim.Box("GoalLine", root, g + new Vector3(-1.6f, 0.015f, 0f), new Vector3(0.12f, 0.02f, 16f), goalLine);
            Prim.Box("GoalLine", root, g + new Vector3(1.6f, 0.015f, 0f), new Vector3(0.12f, 0.02f, 16f), goalLine);
            Prim.Box("GoalLine", root, g + new Vector3(0f, 0.015f, 8f), new Vector3(3.3f, 0.02f, 0.12f), goalLine);
            Prim.Box("GoalLine", root, g + new Vector3(0f, 0.015f, -8f), new Vector3(3.3f, 0.02f, 0.12f), goalLine);
            GameObject goal = new GameObject("DeliveryZone");
            goal.transform.SetParent(root, false);
            goal.transform.localPosition = g + Vector3.up * 2f;
            BoxCollider gc = goal.AddComponent<BoxCollider>();
            gc.isTrigger = true;
            gc.size = new Vector3(4.6f, 4f, 16f);
            goal.AddComponent<DeliveryZone>();
            res.shopZone = goal;
        }

        static void Fill(Dest d, LanePath p)
        {
            d.route = p.points.ToArray();
            d.routeSpeed = p.speeds.ToArray();
            d.stopIndex = p.stopIndex.ToArray();
            d.stopSignal = p.stopSignal.ToArray();
            d.stopAxis = p.stopAxis.ToArray();
        }

        // =====================================================================
        // ご当地の届け先：漁港（東）と温泉街（西）
        // =====================================================================
        /// <summary>東西に走る道の上の納品場所（緑の枠と、判定の箱）。</summary>
        static GameObject GoalAlongX(Transform root, Vector3 g, string name)
        {
            Material goalMat = Prim.Mat(new Color(0.1f, 0.6f, 0.3f), 0.8f);
            Material goalLine = Prim.Mat(new Color(0.1f, 0.95f, 0.45f), 2.5f);
            Prim.Box("GoalMark", root, g + Vector3.up * 0.012f, new Vector3(16f, 0.02f, 3.3f), goalMat);
            Prim.Box("GoalLine", root, g + new Vector3(0f, 0.015f, -1.6f), new Vector3(16f, 0.02f, 0.12f), goalLine);
            Prim.Box("GoalLine", root, g + new Vector3(0f, 0.015f, 1.6f), new Vector3(16f, 0.02f, 0.12f), goalLine);
            Prim.Box("GoalLine", root, g + new Vector3(8f, 0.015f, 0f), new Vector3(0.12f, 0.02f, 3.3f), goalLine);
            Prim.Box("GoalLine", root, g + new Vector3(-8f, 0.015f, 0f), new Vector3(0.12f, 0.02f, 3.3f), goalLine);
            GameObject zone = new GameObject(name);
            zone.transform.SetParent(root, false);
            zone.transform.localPosition = g + Vector3.up * 2f;
            BoxCollider c = zone.AddComponent<BoxCollider>();
            c.isTrigger = true;
            c.size = new Vector3(16f, 4f, 4.6f);
            zone.AddComponent<DeliveryZone>();
            return zone;
        }

        static Material SignMat(string tex, float emission)
        {
            Texture2D t = Resources.Load<Texture2D>("Signs/" + tex);
            return t != null ? Prim.MatTex(t, Color.white, emission, 0f, 0.3f) : Prim.Mat(new Color(0.9f, 0.9f, 0.9f), emission);
        }

        /// <summary>湯けむり（白い湯気がゆっくり立ちのぼる）。</summary>
        static void Steam(Transform root, Vector3 at, float strength)
        {
            GameObject go = new GameObject("Steam");
            go.transform.SetParent(root, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.85f, 0.85f, 0.88f, 0.55f);
            main.maxParticles = 120;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 5f * strength;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 12f; sh.radius = 0.6f;
            var col = ps.colorOverLifetime; col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.8f, 0.8f, 0.85f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.6f, 0.15f), new GradientAlphaKey(0.25f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 3.5f));
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Shader sm = Shader.Find("Dekotora/ParticleSmoke");
            if (sm != null) r.sharedMaterial = new Material(sm);
            ps.Play();
        }

        static Light PointLamp(Transform root, Vector3 at, Color c, float range, float intensity)
        {
            GameObject go = new GameObject("LocalLight");
            go.transform.SetParent(root, false);
            go.transform.localPosition = at;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        // ---------------------------------------------------------------------
        // 漁港
        //   I1 を右折して東へ。高速の高架をくぐると「夜街道漁港」の門。
        //   道の左（北）が魚市場、右（南）が冷凍倉庫。突き当たりは岸壁で、集魚灯をつけた漁船が並ぶ。
        // ---------------------------------------------------------------------
        static void BuildPort(Transform parent, Material steel, Dest dest)
        {
            Transform root = new GameObject("Port").transform;
            root.SetParent(parent, false);
            float z = Z1;
            Material ground = Prim.MatTex(MeshGen.ConcreteTexture(31, new Color(0.3f, 0.3f, 0.3f)), Color.white, 0f, 0f, 0.4f);
            Material white = Prim.Mat(new Color(0.85f, 0.86f, 0.88f), 0f, 0f, 0.35f);
            Material roof = Prim.Mat(new Color(0.22f, 0.36f, 0.48f), 0f, 0.3f, 0.45f);
            Material dark = Prim.Mat(new Color(0.08f, 0.09f, 0.1f), 0f, 0.2f, 0.3f);
            Material blue = Prim.Mat(new Color(0.1f, 0.3f, 0.65f), 0f, 0f, 0.35f);
            Material yellow = Prim.Mat(new Color(0.95f, 0.7f, 0.05f), 0f, 0f, 0.4f);
            Material red = Prim.Mat(new Color(0.75f, 0.08f, 0.06f), 0f, 0f, 0.4f);
            Material sea = Prim.Mat(new Color(0.01f, 0.025f, 0.05f), 0f, 0.1f, 0.96f);
            Material warmGlow = Prim.Mat(new Color(1f, 0.85f, 0.55f), 4f);
            Material fishLamp = Prim.Mat(new Color(0.85f, 1f, 0.9f), 9f);

            // 地面・岸壁・海
            Prim.Box("PortGround", root, new Vector3(255f, -0.25f, 2630f), new Vector3(130f, 0.4f, 160f), ground, true);
            Prim.Box("Quay", root, new Vector3(321f, -1.5f, 2630f), new Vector3(2f, 3f, 160f), Prim.Mat(new Color(0.4f, 0.4f, 0.42f), 0f, 0f, 0.3f), true);
            Prim.Box("QuayStop", root, new Vector3(319.4f, 0.12f, 2630f), new Vector3(0.6f, 0.25f, 160f), yellow, true);
            Prim.Box("Sea", root, new Vector3(560f, -2.6f, 2700f), new Vector3(480f, 0.2f, 900f), sea);
            for (float zz = 2560f; zz <= 2700f; zz += 14f)
                Prim.Cylinder("Bollard", root, new Vector3(318.6f, 0.35f, zz), 0.45f, 0.7f, dark);
            NaviMap.AddBlock(new Rect(322f, 2400f, 400f, 600f));

            // 門
            float gx = 206f;
            Material post = Prim.Mat(new Color(0.12f, 0.25f, 0.5f), 0.1f, 0.4f, 0.6f);
            for (int s = -1; s <= 1; s += 2)
                Prim.Box("PortGatePost", root, new Vector3(gx, 3.8f, z + s * 7.6f), new Vector3(0.6f, 7.6f, 0.6f), post, true);
            Prim.Box("PortGateBeam", root, new Vector3(gx, 8.1f, z), new Vector3(0.5f, 1.8f, 16.4f), post);
            Material gate = SignMat("port_gate", 1.4f);
            Prim.Quad("PortGateSign", root, new Vector3(gx - 0.27f, 8.1f, z), Quaternion.Euler(0f, 90f, 0f), 14.6f, 2.3f, gate);
            Prim.Quad("PortGateSign", root, new Vector3(gx + 0.27f, 8.1f, z), Quaternion.Euler(0f, 270f, 0f), 14.6f, 2.3f, gate);

            // 魚市場（北側）：柱と大屋根だけの吹き抜け。中に発泡スチロールの箱と青いかご
            float mx0 = 218f, mx1 = 300f, mz0 = z + RoadHalf + Walk + 4f, mz1 = mz0 + 30f;
            Prim.Box("MarketFloor", root, new Vector3((mx0 + mx1) * 0.5f, 0.15f, (mz0 + mz1) * 0.5f), new Vector3(mx1 - mx0, 0.3f, mz1 - mz0), white, true);
            for (float x = mx0 + 1f; x <= mx1 - 1f; x += 9f)
            {
                Prim.Box("MarketPillar", root, new Vector3(x, 3.6f, mz0 + 0.5f), new Vector3(0.5f, 7.2f, 0.5f), white, true);
                Prim.Box("MarketPillar", root, new Vector3(x, 3.6f, mz1 - 0.5f), new Vector3(0.5f, 7.2f, 0.5f), white, true);
            }
            Prim.Box("MarketRoof", root, new Vector3((mx0 + mx1) * 0.5f, 7.4f, (mz0 + mz1) * 0.5f), new Vector3(mx1 - mx0 + 3f, 0.4f, mz1 - mz0 + 4f), roof, true);
            Prim.Box("MarketRidge", root, new Vector3((mx0 + mx1) * 0.5f, 8.4f, (mz0 + mz1) * 0.5f), Quaternion.Euler(0f, 0f, 0f), new Vector3(mx1 - mx0 + 3f, 1.6f, 8f), roof);
            Prim.Box("MarketBack", root, new Vector3((mx0 + mx1) * 0.5f, 3.6f, mz1 + 0.2f), new Vector3(mx1 - mx0, 7.2f, 0.4f), white, true);
            Prim.Box("MarketFascia", root, new Vector3((mx0 + mx1) * 0.5f, 6.4f, mz0 - 1.8f), new Vector3(mx1 - mx0 + 3f, 1.6f, 0.3f), white);
            Prim.Quad("MarketSign", root, new Vector3(PortGoalX, 6.4f, mz0 - 1.96f), Quaternion.identity, 13f, 2.5f, SignMat("fish_market", 1.2f));
            System.Random rng = new System.Random(77);
            for (int i = 0; i < 26; i++)
            {
                float x = mx0 + 4f + (float)rng.NextDouble() * (mx1 - mx0 - 8f);
                float zz = mz0 + 4f + (float)rng.NextDouble() * (mz1 - mz0 - 8f);
                int h = 1 + rng.Next(4);
                Material m = rng.NextDouble() < 0.65 ? white : blue;
                Prim.Box("FishBoxes", root, new Vector3(x, 0.3f + h * 0.2f, zz), new Vector3(1.6f, h * 0.4f, 1.1f), m, true);
            }
            for (int i = 0; i < 5; i++)
            {
                float x = mx0 + 8f + i * 16f;
                Prim.Box("MarketLamp", root, new Vector3(x, 7.0f, (mz0 + mz1) * 0.5f), new Vector3(0.6f, 0.15f, 3f), warmGlow);
                if (i % 2 == 0) PointLamp(root, new Vector3(x, 6.2f, (mz0 + mz1) * 0.5f - 6f), new Color(1f, 0.9f, 0.75f), 26f, 7f);
            }
            // フォークリフト
            for (int i = 0; i < 2; i++)
            {
                Vector3 f = new Vector3(232f + i * 41f, 0.3f, mz0 + 6f + i * 9f);
                Prim.Box("Forklift", root, f + new Vector3(0f, 0.7f, 0f), new Vector3(1.2f, 1.1f, 2.2f), yellow, true);
                Prim.Box("ForkliftMast", root, f + new Vector3(0f, 1.4f, -1.2f), new Vector3(1f, 2.6f, 0.15f), dark);
                Prim.Box("ForkliftRoof", root, f + new Vector3(0f, 2.3f, 0.2f), new Vector3(1.2f, 0.08f, 1.4f), dark);
            }
            NaviMap.AddBlock(new Rect(mx0 - 1.5f, mz0 - 2f, mx1 - mx0 + 3f, mz1 - mz0 + 4f));

            // 冷凍倉庫と製氷工場（南側）
            float sz1 = z - RoadHalf - Walk - 3f;
            Prim.Box("ColdStorage", root, new Vector3(252f, 6f, sz1 - 15f), new Vector3(64f, 12f, 30f), white, true);
            Prim.Box("ColdStorageBand", root, new Vector3(252f, 9.6f, sz1 + 0.02f), new Vector3(64f, 1.2f, 0.1f), blue);
            for (int i = 0; i < 6; i++)
            {
                Prim.Box("DockDoor", root, new Vector3(228f + i * 9.5f, 2.4f, sz1 + 0.03f), new Vector3(4.2f, 4.2f, 0.1f), Prim.Mat(new Color(0.55f, 0.57f, 0.6f), 0f, 0.4f, 0.5f));
                Prim.Box("DockLamp", root, new Vector3(228f + i * 9.5f, 5.0f, sz1 + 0.3f), new Vector3(0.8f, 0.2f, 0.4f), warmGlow);
            }
            Prim.Box("IcePlant", root, new Vector3(298f, 9f, sz1 - 10f), new Vector3(14f, 18f, 14f), Prim.Mat(new Color(0.6f, 0.62f, 0.64f), 0f, 0f, 0.3f), true);
            Prim.Cylinder("IceTank", root, new Vector3(298f, 21f, sz1 - 10f), 6f, 6f, white);
            NaviMap.AddBlock(new Rect(220f, sz1 - 30f, 64f, 30f));
            NaviMap.AddBlock(new Rect(291f, sz1 - 17f, 14f, 14f));
            PointLamp(root, new Vector3(250f, 6f, sz1 + 3f), new Color(1f, 0.85f, 0.6f), 22f, 5f);

            // 岸壁の照明（ナトリウム灯のオレンジ）
            Material sodium = Prim.Mat(new Color(1f, 0.6f, 0.2f), 6f);
            for (int i = 0; i < 4; i++)
            {
                Vector3 b = new Vector3(312f, 0f, 2575f + i * 36f);
                Prim.Box("QuayLampPole", root, b + Vector3.up * 6f, new Vector3(0.25f, 12f, 0.25f), steel, true);
                Prim.Box("QuayLampHead", root, b + new Vector3(0f, 12f, 0f), new Vector3(1.4f, 0.3f, 1.4f), sodium);
                PointLamp(root, b + new Vector3(0f, 11f, 0f), new Color(1f, 0.62f, 0.3f), 30f, 6f);
            }

            // 漁船：集魚灯をずらりと吊るした船が岸壁に並ぶ
            for (int b = 0; b < 4; b++)
            {
                Vector3 c = new Vector3(328f + (b % 2) * 9f, -1.4f, 2572f + b * 34f);
                Material hull = b % 2 == 0 ? white : blue;
                Prim.Box("BoatHull", root, c, new Vector3(5.5f, 2.6f, 20f), hull);
                Prim.Box("BoatDeck", root, c + new Vector3(0f, 1.35f, 0f), new Vector3(5.2f, 0.12f, 19.6f), Prim.Mat(new Color(0.5f, 0.45f, 0.4f), 0f, 0f, 0.3f));
                Prim.Box("BoatStripe", root, c + new Vector3(0f, 0.6f, 0f), new Vector3(5.6f, 0.35f, 20.1f), red);
                Prim.Box("BoatCabin", root, c + new Vector3(0f, 2.8f, -5f), new Vector3(3.6f, 2.8f, 4.5f), white);
                Prim.Box("BoatWindow", root, c + new Vector3(0f, 3.2f, -2.74f), new Vector3(3f, 0.8f, 0.05f), warmGlow);
                Prim.Box("BoatMast", root, c + new Vector3(0f, 6.5f, -1f), new Vector3(0.2f, 10f, 0.2f), steel);
                Prim.Box("BoatWire", root, c + new Vector3(0f, 6.2f, 3.5f), new Vector3(0.05f, 0.05f, 18f), dark);
                for (int k = 0; k < 14; k++)
                {
                    float zz = c.z - 7.5f + k * 1.15f;
                    Prim.Sphere("FishLamp", root, new Vector3(c.x - 1.6f, c.y + 5.2f, zz), 0.45f, fishLamp);
                    Prim.Sphere("FishLamp", root, new Vector3(c.x + 1.6f, c.y + 5.2f, zz), 0.45f, fishLamp);
                }
                PointLamp(root, c + new Vector3(0f, 6f, 0f), new Color(0.85f, 1f, 0.92f), 34f, 9f);
            }
            // 防波堤の先の灯台（赤）
            Prim.Box("Breakwater", root, new Vector3(420f, -1.2f, 2790f), new Vector3(8f, 3f, 120f), Prim.Mat(new Color(0.35f, 0.35f, 0.37f), 0f, 0f, 0.3f));
            Prim.Cylinder("Lighthouse", root, new Vector3(420f, 5f, 2845f), 3f, 12f, red);
            Prim.Sphere("LighthouseLamp", root, new Vector3(420f, 11.6f, 2845f), 1.6f, Prim.Mat(new Color(1f, 0.3f, 0.2f), 8f));

            Vector3 g = new Vector3(PortGoalX, 0f, z + LaneOff);
            dest.goal = g;
            dest.zone = GoalAlongX(root, g, "DeliveryZone_Port");
        }

        // ---------------------------------------------------------------------
        // 温泉街
        //   I5 を直進して西へ。「湯けむり温泉街」の門をくぐると、木造の旅館が並び、
        //   提灯の列が道をまたぎ、あちこちから湯けむりが上がる。左側の湯けむり旅館で納品。
        // ---------------------------------------------------------------------
        static void BuildOnsen(Transform parent, Material steel, Dest dest)
        {
            Transform root = new GameObject("Onsen").transform;
            root.SetParent(parent, false);
            float z = ZW;
            Material ground = Prim.MatTex(MeshGen.ConcreteTexture(41, new Color(0.24f, 0.22f, 0.2f)), Color.white, 0f, 0f, 0.35f);
            Material wood = Prim.Mat(new Color(0.24f, 0.13f, 0.07f), 0f, 0f, 0.35f);
            Material woodLight = Prim.Mat(new Color(0.42f, 0.27f, 0.15f), 0f, 0f, 0.35f);
            Material plaster = Prim.Mat(new Color(0.78f, 0.74f, 0.66f), 0f, 0f, 0.3f);
            Material roof = Prim.Mat(new Color(0.12f, 0.13f, 0.15f), 0f, 0.3f, 0.55f);
            Material shoji = Prim.Mat(new Color(1f, 0.82f, 0.55f), 2.2f);
            Material lantern = Prim.Mat(new Color(1f, 0.25f, 0.12f), 5f);
            Material vermilion = Prim.Mat(new Color(0.8f, 0.16f, 0.08f), 0.1f, 0.1f, 0.5f);
            Material hill = Prim.Mat(new Color(0.02f, 0.04f, 0.03f), 0f, 0f, 0.1f);
            Material noren = SignMat("noren", 0.6f);

            Prim.Box("OnsenGround", root, new Vector3(-290f, -0.25f, 2720f), new Vector3(120f, 0.4f, 180f), ground, true);
            // 奥の山（黒いシルエット）
            Prim.Sphere("Hill", root, new Vector3(-420f, -30f, 2700f), 170f, hill);
            Prim.Sphere("Hill", root, new Vector3(-380f, -45f, 2820f), 150f, hill);
            Prim.Sphere("Hill", root, new Vector3(-390f, -50f, 2590f), 140f, hill);

            // 朱色の門
            float gx = -190f;
            for (int s = -1; s <= 1; s += 2)
                Prim.Box("OnsenGatePost", root, new Vector3(gx, 3.9f, z + s * 7.6f), new Vector3(0.7f, 7.8f, 0.7f), vermilion, true);
            Prim.Box("OnsenGateBeam", root, new Vector3(gx, 8.5f, z), new Vector3(0.6f, 2f, 17f), vermilion);
            Prim.Box("OnsenGateTop", root, new Vector3(gx, 9.7f, z), new Vector3(1.4f, 0.4f, 19f), roof);
            Material gate = SignMat("onsen_gate", 1.6f);
            Prim.Quad("OnsenGateSign", root, new Vector3(gx + 0.32f, 8.5f, z), Quaternion.Euler(0f, 270f, 0f), 14.6f, 2.55f, gate);
            Prim.Quad("OnsenGateSign", root, new Vector3(gx - 0.32f, 8.5f, z), Quaternion.Euler(0f, 90f, 0f), 14.6f, 2.55f, gate);
            PointLamp(root, new Vector3(gx + 4f, 7f, z), new Color(1f, 0.6f, 0.3f), 22f, 6f);

            // 旅館の並び（道の両側）。左（南）の真ん中が湯けむり旅館
            float front = RoadHalf + Walk + 0.5f;
            System.Random rng = new System.Random(19);
            float[] southX = { -212f, -236f, -262f, -297f, -318f };
            float[] southW = { 20f, 22f, 30f, 0f, 20f };          // 0 は駐車場（ライバルが入っていく）
            float[] northX = { -210f, -233f, -256f, -281f, -306f };
            float[] northW = { 18f, 22f, 22f, 24f, 22f };
            for (int i = 0; i < southX.Length; i++)
                if (southW[i] > 0f) Ryokan(root, new Vector3(southX[i], 0f, z - front), -1, southW[i], i == 2 ? 3 : 2 + rng.Next(2), i == 2,
                    wood, woodLight, plaster, roof, shoji, lantern, noren, rng);
            for (int i = 0; i < northX.Length; i++)
                Ryokan(root, new Vector3(northX[i], 0f, z + front), 1, northW[i], 2 + rng.Next(2), false,
                    wood, woodLight, plaster, roof, shoji, lantern, noren, rng);
            // 突き当たりの大きな旅館
            Ryokan(root, new Vector3(OnsenEndX - 4f, 0f, z), 0, 34f, 4, false, wood, woodLight, plaster, roof, shoji, lantern, noren, rng);

            // 道をまたぐ提灯の列
            for (float x = -200f; x >= OnsenEndX + 8f; x -= 14f)
            {
                Prim.Box("LanternWire", root, new Vector3(x, 6.4f, z), new Vector3(0.04f, 0.04f, RoadHalf * 2f + Walk * 2f), Prim.Mat(new Color(0.1f, 0.1f, 0.1f)));
                for (int k = 0; k < 7; k++)
                {
                    float zz = z - 6f + k * 2f;
                    Prim.Sphere("Chochin", root, new Vector3(x, 6.05f - 0.25f * Mathf.Sin(k / 6f * Mathf.PI), zz), 0.55f, lantern);
                }
            }
            for (float x = -205f; x >= OnsenEndX + 5f; x -= 28f)
                PointLamp(root, new Vector3(x, 5.5f, z), new Color(1f, 0.55f, 0.3f), 20f, 5f);

            // 湯けむり：側溝や屋根の湯抜きから
            for (float x = -198f; x >= OnsenEndX; x -= 19f)
            {
                Steam(root, new Vector3(x, 0.1f, z - RoadHalf - 0.6f), 1f);
                Steam(root, new Vector3(x - 9f, 0.1f, z + RoadHalf + 0.6f), 0.8f);
            }
            Steam(root, new Vector3(-262f, 12f, z - front - 10f), 2.2f);     // 旅館の大浴場の湯気
            Steam(root, new Vector3(OnsenEndX - 20f, 15f, z + 6f), 2.5f);

            // 駐車場（ライバルが入る）
            Prim.Box("Parking", root, new Vector3(-297f, 0.005f, z - front - 15f), new Vector3(14f, 0.01f, 30f), Prim.Mat(new Color(0.07f, 0.07f, 0.075f), 0f, 0f, 0.2f));

            Vector3 g = new Vector3(OnsenGoalX, 0f, z - LaneOff);
            dest.goal = g;
            dest.zone = GoalAlongX(root, g, "DeliveryZone_Onsen");
        }

        /// <summary>木造の旅館。facing：1 なら道は南、-1 なら道は北、0 なら道は東。</summary>
        static void Ryokan(Transform root, Vector3 frontMid, int facing, float width, int floors, bool goal,
            Material wood, Material woodLight, Material plaster, Material roof, Material shoji, Material lantern, Material noren, System.Random rng)
        {
            float depth = 16f, fh = 3.4f;
            float h = floors * fh;
            Vector3 inward = facing == 0 ? Vector3.left : (facing > 0 ? Vector3.forward : Vector3.back);
            Vector3 along = facing == 0 ? Vector3.forward : Vector3.right;
            Quaternion rot = Quaternion.LookRotation(inward, Vector3.up);     // 正面は -inward（道の方）
            Vector3 c = frontMid + inward * (depth * 0.5f);
            Prim.Box("RyokanBody", root, c + Vector3.up * (h * 0.5f), rot, new Vector3(width, h, depth), wood, true);
            // 各階の屋根の庇と、明かりの灯った障子窓
            for (int f = 0; f < floors; f++)
            {
                float y = (f + 1) * fh;
                Prim.Box("RyokanEave", root, frontMid - inward * 0.9f + Vector3.up * (y - 0.1f), rot, new Vector3(width + 1.2f, 0.25f, 1.8f), roof);
                int n = Mathf.Max(2, Mathf.RoundToInt(width / 3.4f));
                for (int k = 0; k < n; k++)
                {
                    if (f == 0 && Mathf.Abs(k - (n - 1) * 0.5f) < 0.8f) continue;      // 1階の真ん中は玄関
                    if (rng.NextDouble() < 0.18) continue;                               // ところどころ消灯
                    float t = (k + 0.5f) / n - 0.5f;
                    Vector3 wpos = frontMid + along * (t * width) - inward * 0.04f + Vector3.up * (f * fh + 1.6f);
                    Prim.Box("Shoji", root, wpos, rot, new Vector3(width / n * 0.7f, 1.4f, 0.06f), shoji);
                    Prim.Box("ShojiFrame", root, wpos - inward * 0.01f, rot, new Vector3(0.06f, 1.4f, 0.07f), woodLight);
                }
            }
            // 屋根
            Prim.Box("RyokanRoof", root, c + Vector3.up * (h + 0.5f), rot, new Vector3(width + 1.6f, 1f, depth + 1.6f), roof);
            Prim.Box("RyokanRidge", root, c + Vector3.up * (h + 1.4f), rot, new Vector3(width + 1f, 0.8f, depth * 0.4f), roof);
            // 玄関：のれんと提灯
            Vector3 door = frontMid - inward * 0.08f + Vector3.up * 1.3f;
            Prim.Box("Genkan", root, door + inward * 0.06f, rot, new Vector3(3.2f, 2.6f, 0.08f), shoji);
            Prim.Quad("Noren", root, door - inward * 0.05f + Vector3.up * 0.7f, Quaternion.LookRotation(-inward, Vector3.up) * Quaternion.Euler(0f, 180f, 0f), 2.6f, 1.2f, noren);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 lp = frontMid + along * (s * 2.4f) - inward * 0.5f + Vector3.up * 2.4f;
                Prim.Sphere("GenkanChochin", root, lp, 0.75f, lantern);
            }
            if (goal)
            {
                Material sign = SignMat("ryokan", 1.3f);
                Prim.Quad("RyokanSign", root, frontMid - inward * 1.1f + Vector3.up * (fh + 1.0f), Quaternion.LookRotation(-inward, Vector3.up) * Quaternion.Euler(0f, 180f, 0f), 9f, 2.3f, sign);
                PointLamp(root, frontMid - inward * 3f + Vector3.up * 3f, new Color(1f, 0.75f, 0.45f), 18f, 6f);
            }
            Vector3 a = c - along * (width * 0.5f) - inward * (depth * 0.5f);
            Vector3 b = c + along * (width * 0.5f) + inward * (depth * 0.5f);
            NaviMap.AddBlock(Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z)));
        }

        // =====================================================================
        // 一般車（信号を守る）
        // =====================================================================
        static void BuildTraffic(Transform root, CourseInfo info, Junction I1, Junction I2, Junction I3, Junction I4, Junction I5)
        {
            Transform t = new GameObject("TownTraffic").transform;
            t.SetParent(root, false);

            // 同じ向き：I1 の横道から出てきて、プレイヤーと同じ道を商店街の北端まで
            float sp = CitySpeed;
            LanePath a = new LanePath(new Vector3(40f, 0f, Z1 + LaneOff), 90f, sp, 2f);
            a.Straight((XA - I1.half - 1.5f) - 40f, sp).Stop(I1.signal, TrafficSignal.EW);
            a.Straight((XA - LaneOff - 6f) - (XA - I1.half - 1.5f), sp).Arc(6f, -90f, sp);
            a.Straight((ZW - I2.half - 1.5f) - (Z1 + LaneOff + 6f), sp).Stop(I2.signal, TrafficSignal.NS);
            a.Straight((ZW - LaneOff - 13f) - (ZW - I2.half - 1.5f), sp).Arc(13f, -90f, sp);
            a.Straight((XA - LaneOff - 13f) - (66.3f + I3.half + 1.5f), sp).Stop(I3.signal, TrafficSignal.EW);
            a.Straight(80f, sp).Stop(I4.signal, TrafficSignal.EW);
            a.Straight((-13.7f + I4.half + 1.5f) - (XB + I5.half + 1.5f), sp).Stop(I5.signal, TrafficSignal.EW);
            a.Straight((XB + I5.half + 1.5f) - (XB - LaneOff + 13f), sp).Arc(13f, 90f, sp);
            a.Straight((Z6 + LaneOff - 8f) - (ZW - LaneOff + 13f), sp).Arc(8f, 90f, sp);
            a.Straight(-15f - (XB - LaneOff + 8f), sp).End();

            // 対向：商店街の北端から南へ、I5 を左折して東へ、I2 を右折して南へ、I1 を右折して西の横道へ
            LanePath b = new LanePath(new Vector3(-15f, 0f, Z6 - LaneOff), 270f, sp, 2f);
            b.Straight(-15f - (XB + LaneOff + 6f), sp).Arc(6f, -90f, sp);
            b.Straight((Z6 - LaneOff - 6f) - (ZW + I5.half + 1.5f), sp).Stop(I5.signal, TrafficSignal.NS);
            b.Straight((ZW + I5.half + 1.5f) - (ZW + LaneOff + 6f), sp).Arc(6f, -90f, sp);
            b.Straight((-13.7f - I4.half - 1.5f) - (XB + LaneOff + 6f), sp).Stop(I4.signal, TrafficSignal.EW);
            b.Straight(80f, sp).Stop(I3.signal, TrafficSignal.EW);
            b.Straight((XA - I2.half - 1.5f) - (66.3f - I3.half - 1.5f), sp).Stop(I2.signal, TrafficSignal.EW);
            b.Straight((XA + LaneOff - 13f) - (XA - I2.half - 1.5f), sp).Arc(13f, 90f, sp);
            // I1 の右折は東西の青で（南北が青の間は、北上するプレイヤーの前を横切らないよう待つ）
            b.Straight((ZW + LaneOff - 13f) - (Z1 + I1.half + 1.5f), sp).Stop(I1.signal, TrafficSignal.EW);
            b.Straight((Z1 + I1.half + 1.5f) - (Z1 - LaneOff + 6f), sp).Arc(6f, 90f, sp);
            b.Straight((XA + LaneOff - 6f) - 40f, sp).End();

            // 車種・性格・色は交通の顔ぶれ（TrafficProfile）から。車は生成役が、見えない所に出し入れする。
            // 道の終わり（横道・商店街の北端）に着いた車は、見えなくなってから片付ける
            TrafficSpawner spawner = TrafficSpawner.Create(t, info, TrafficCatalog.Profile(), 303);
            spawner.hiddenMinDistance = 40f;
            spawner.visibleMinDistance = 220f;
            spawner.spawnSpacing = 25f;
            spawner.AddStream(TownStream(a));
            spawner.AddStream(TownStream(b));
            spawner.BuildPool(t, info, "Town_");
        }

        static TrafficSpawner.Stream TownStream(LanePath lp)
        {
            return new TrafficSpawner.Stream
            {
                route = new PolylineRoute(lp.points.ToArray()),   // 同じ道の車どうしは前の車を見合う
                laneSpeed = new[] { CitySpeed },                   // 約52〜60km/h。トラックが遅いのは車種カテゴリの補正で
                speedJitter = 2.2f,
                count = 6,
                windowed = false,
                stopDist = lp.stopDist.ToArray(),
                stopSignal = lp.stopSignal.ToArray(),
                stopAxis = lp.stopAxis.ToArray(),
            };
        }
    }
}
