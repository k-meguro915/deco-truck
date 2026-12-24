using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    public class CourseInfo
    {
        public Vector3 startPosition;
        public Quaternion startRotation;
        public Vector3 goalPosition;
        public readonly List<TrafficCar> traffic = new List<TrafficCar>();
        /// <summary>一般車の生成役（車は traffic にも入っている）。</summary>
        public readonly List<TrafficSpawner> spawners = new List<TrafficSpawner>();

        /// <summary>一般車を走らせ始める（生成役のいない車は、決められた位置から走り直す）。</summary>
        public void StartTraffic()
        {
            foreach (TrafficCar car in traffic)
            {
                if (car == null || car.Spawner != null) continue;
                car.ResetCar();
                car.running = true;
            }
            foreach (TrafficSpawner s in spawners) if (s != null) s.Begin();
        }

        /// <summary>一般車を止める（出し入れもやめる）。</summary>
        public void StopTraffic()
        {
            foreach (TrafficSpawner s in spawners) if (s != null) s.Stop();
            foreach (TrafficCar car in traffic) if (car != null) car.running = false;
            ThoughtBubbles.ClearAll();
        }

        // プレイヤーが通る道筋（残り距離の計算用）
        public Vector3[] route;
        public float[] routeDist;
        public float[] routeSpeed;                 // 各点の目安速度 (m/s)。テスト用の自動運転が使う
        public int[] routeStopIndex;               // 信号の停止線がある点
        public TrafficSignal[] routeStopSignal;
        public int[] routeStopAxis;
        public List<NaviCue> cues = new List<NaviCue>();
        // ライバル「銀河丸」の道筋：高速は主に中央車線を走り、出口の手前で左車線へ。下道はプレイヤーと同じ。
        // 信号の停止線の点番号はプレイヤーの道筋と同じ（高速部分の点の数が同じため）
        public Vector3[] rivalRoute;
        public float[] rivalSpeed;
        /// <summary>ライバルの出だしの速さ（m/s）。約90km/h</summary>
        public const float RivalStartSpeed = 25f;
        /// <summary>ライバルの本線の速さ（m/s）。約108km/h</summary>
        public const float RivalMainSpeed = 30f;
        public int rivalGoalIndex;
        /// <summary>ライバルの道筋の点ごとに、追い越しで横へ出られる幅（m。右が正、左が負、0 は出ない）。高速だけ。</summary>
        public float[] rivalPassRoom;

        /// <summary>届け先ひとつぶんの道筋。Select で上の route などに入れ替える。</summary>
        public class DestCourse
        {
            public Vector3[] route;
            public float[] routeDist;
            public float[] routeSpeed;
            public int[] routeStopIndex;
            public TrafficSignal[] routeStopSignal;
            public int[] routeStopAxis;
            public List<NaviCue> cues = new List<NaviCue>();
            public Vector3[] rivalRoute;
            public float[] rivalSpeed;
            public int rivalGoalIndex;
            public Vector3 goal;
            public GameObject zone;
        }
        public readonly List<DestCourse> destinations = new List<DestCourse>();
        public int selected = -1;

        /// <summary>届け先を選ぶ。道筋・案内・ライバルの道を入れ替え、納品場所はその届け先だけを有効にする。</summary>
        public void Select(int dest)
        {
            if (destinations.Count == 0) return;
            dest = Mathf.Clamp(dest, 0, destinations.Count - 1);
            selected = dest;
            DestCourse d = destinations[dest];
            route = d.route;
            routeDist = d.routeDist;
            routeSpeed = d.routeSpeed;
            routeStopIndex = d.routeStopIndex;
            routeStopSignal = d.routeStopSignal;
            routeStopAxis = d.routeStopAxis;
            cues = d.cues;
            rivalRoute = d.rivalRoute;
            rivalSpeed = d.rivalSpeed;
            rivalGoalIndex = d.rivalGoalIndex;
            goalPosition = d.goal;
            for (int i = 0; i < destinations.Count; i++)
                if (destinations[i].zone != null) destinations[i].zone.SetActive(i == dest);
        }

        /// <summary>p に一番近い道順の点の番号。</summary>
        public int NearestIndex(Vector3 p)
        {
            int best = 0;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < route.Length; i++)
            {
                float d = (route[i] - p).sqrMagnitude;
                if (d < bestSqr) { bestSqr = d; best = i; }
            }
            return best;
        }

        public float Remaining(Vector3 p)
        {
            if (route == null || route.Length == 0) return 0f;
            int best = 0;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < route.Length; i++)
            {
                float d = (route[i] - p).sqrMagnitude;
                if (d < bestSqr) { bestSqr = d; best = i; }
            }
            return Mathf.Max(0f, routeDist[route.Length - 1] - routeDist[best]);
        }
    }

    /// <summary>
    /// 章1のコース「夜街道（都市高速）」を組み立てる。
    ///
    ///   車庫前の道（段差2か所）→ 入口ランプ（上り坂）→ 本線へ合流
    ///   → 工事の車線規制（左2車線が閉鎖、右車線だけの狭路）
    ///   → S字カーブ → 出口（左車線から分岐。通り過ぎると失敗）
    ///   → 出口ランプ（下り坂）→ 下道（信号のある交差点が5か所。TownBuilder）→ 商店街で納品
    ///
    /// 日本と同じ左側通行。本線は片側3車線で、右が追い越し車線。
    /// 道路・壁はすべて中心線（RoadPath）に沿ってメッシュを生成している。
    /// </summary>
    public static class CourseBuilder
    {
        // ---- 本線の横方向の寸法（中心線からの距離。右がプラス）----
        internal const float MainHalf = 6.9f;                  // 路肩2.0 + 3.6×3 + 路肩1.0 = 13.8m
        public const float Lane1 = -3.1f, Lane2 = 0.5f, Lane3 = 4.1f;
        const float WallLat = 7.2f;
        const float OppInner = 7.5f, OppOuter = 21.3f;
        internal const float RampHalf = 3.25f;
        const float RampWall = 3.55f;
        const float DeckHeight = 8f;

        // ---- 主な地点（ワールドの z 座標）----
        const float MergeOpenZ = 322f, MergeTaperZ = 420f, MergeEndZ = 500f;
        const float WorkTaperZ = 800f, WorkNarrowZ = 900f, WorkNarrowEndZ = 980f, WorkOpenZ = 1020f;
        const float ExitOpenZ = 1990f, ExitTaperEndZ = 2030f, ExitGoreZ = 2175f;
        const float MissZ = 2350f;
        const float RampFootZ = 2500f;   // 出口ランプの壁が終わる所。この先は下道（TownBuilder）

        static RoadPath mainPath, entryPath, exitPath;
        static readonly List<float> gantryS = new List<float>();        // 本線の門型標識の位置（距離 s）
        static readonly List<Vector3> signSpots = new List<Vector3>();  // 路側標識の支柱の位置

        /// <summary>路面のマテリアル（濡れた路面の反射を重ねる相手）</summary>
        public static Material[] RoadMaterials = new Material[0];

        public static CourseInfo Build(Transform parent)
        {
            CourseInfo info = new CourseInfo();
            Transform root = new GameObject("Course").transform;
            root.SetParent(parent, false);

            BuildTimer bt = new BuildTimer("町のコース（CourseBuilder）");
            BuildPaths();
            SideStreets.Plan(mainPath);
            bt.Mark("道筋の計算");
            gantryS.Clear();
            signSpots.Clear();
            RoadPath M = mainPath, E = entryPath, X = exitPath;

            // ---- マテリアル ----
            Texture2D roadEm, rampEm, roadNrm, rampNrm;
            Texture2D roadTex = BakedTextures.Road("course_main", out roadEm, out roadNrm);
            Texture2D rampTex = BakedTextures.Road("course_ramp", out rampEm, out rampNrm);
            // 路面：艶は場所ごと（タイヤの通り道・白線・補修跡）、細かい凹凸付き
            Material mainRoad = MeshGen.ApplyRoadSurface(Prim.MatTex(roadTex, Color.white, 1f, 0f, 0.22f, roadEm), roadNrm);
            Material rampRoad = MeshGen.ApplyRoadSurface(Prim.MatTex(rampTex, Color.white, 1f, 0f, 0.22f, rampEm), rampNrm);
            // 実在高速で使っているアスファルトの細かい模様を、章1の高速にも重ねる
            RealHighwayBuilder.AsphaltDetail(mainRoad, "asphalt_hw", 4.2f, 5.7f, 1.55f);
            RealHighwayBuilder.AsphaltDetail(rampRoad, "asphalt_hw", 2.0f, 5.7f, 1.55f);
            RoadMaterials = new[] { mainRoad, rampRoad };
            Material concrete = Prim.MatTex(MeshGen.ConcreteTexture(3, new Color(0.42f, 0.42f, 0.44f)), Color.white, 0f, 0f, 0.25f);
            Material deck = Prim.MatTex(MeshGen.ConcreteTexture(4, new Color(0.24f, 0.24f, 0.26f)), Color.white, 0f, 0f, 0.2f);
            Material soundWall = Prim.MatTex(MeshGen.SoundWallTexture(), Color.white, 0f, 0.3f, 0.75f);
            Material reflectorWhite = Prim.Mat(new Color(0.9f, 0.95f, 1f), 3.5f);
            Material reflectorAmber = Prim.Mat(new Color(1f, 0.55f, 0.05f), 3.5f);
            Material joint = Prim.Mat(new Color(0.18f, 0.18f, 0.2f), 0f, 0.9f, 0.6f);
            Material glare = Prim.Mat(new Color(0.05f, 0.16f, 0.1f), 0f, 0.1f, 0.4f);
            Material ground = new Material(ShutoMats.CityLot());
            Color groundTint = TimeOfDay.IsDay ? new Color(0.8f, 0.82f, 0.85f) : new Color(0.19f, 0.22f, 0.29f);
            ground.color = groundTint;
            if (ground.HasProperty("_BaseColor")) ground.SetColor("_BaseColor", groundTint);
            ground.mainTextureScale = new Vector2(3000f / 24f, 4600f / 24f);
            if (ground.HasProperty("_BaseMap")) ground.SetTextureScale("_BaseMap", ground.mainTextureScale);
            Material workBarrier = Prim.Mat(new Color(1f, 0.38f, 0.05f), 0.9f, 0f, 0.4f);
            Material bumpMat = Prim.Mat(new Color(0.95f, 0.8f, 0.1f), 0.6f);
            Material steel = Prim.Mat(new Color(0.32f, 0.34f, 0.36f), 0f, 0.7f, 0.5f);

            bt.Mark("道路・コンクリートの絵（材質）");
            // ---- 地面 ----
            Prim.Box("Ground", root, new Vector3(100f, -0.9f, 1250f), new Vector3(3000f, 1f, 4600f), ground, true);

            // =================================================================
            // 本線
            // =================================================================
            float mLen = M.Length;
            MeshGen.Strip("Mainline", root, M, 0f, mLen, -MainHalf, MainHalf, -MainHalf, MainHalf, 0f, 20f, mainRoad, true);
            MeshGen.Strip("Opposite", root, M, 0f, mLen, OppInner, OppOuter, OppInner, OppOuter, 0f, 20f, mainRoad, false);
            MeshGen.Extrude("MainDeck", root, M, 0f, mLen, 0f, 0f, MeshGen.DeckProfile(-7.7f, 21.9f, 1.8f), deck, false, false, -0.02f, 6f);

            float sMergeOpen = M.SAtZ(MergeOpenZ), sMergeEnd = M.SAtZ(MergeEndZ);
            float sExitOpen = M.SAtZ(ExitOpenZ), sExitGore = M.SAtZ(ExitGoreZ);
            Vector2[] barrier = MeshGen.BarrierProfile();

            // 左の壁（入口と出口の部分は開ける）
            MeshGen.Extrude("WallL", root, M, 0f, sMergeOpen, -WallLat, -WallLat, barrier, concrete, true, true);
            MeshGen.Extrude("WallL", root, M, sMergeEnd, sExitOpen, -WallLat, -WallLat, barrier, concrete, true, true);
            MeshGen.Extrude("WallL", root, M, sExitGore, mLen, -WallLat, -WallLat, barrier, concrete, true, true);
            // 中央分離帯と対向車線の外壁
            MeshGen.Extrude("Median", root, M, 0f, mLen, WallLat, WallLat, barrier, concrete, true, true);
            MeshGen.Extrude("Glare", root, M, 0f, mLen, WallLat, WallLat, MeshGen.PlateProfile(1.0f, 1.75f), glare, false, false);
            MeshGen.Extrude("WallOpp", root, M, 0f, mLen, OppOuter + 0.3f, OppOuter + 0.3f, barrier, concrete, false, false);
            // 遮音壁（街中の区間）
            Vector2[] plate = MeshGen.PlateProfile(1.0f, 4.2f, 0.6f);
            MeshGen.Extrude("SoundWall", root, M, 0f, sMergeOpen, -WallLat, -WallLat, plate, soundWall, false, false);
            MeshGen.Extrude("SoundWall", root, M, M.SAtZ(1120f), M.SAtZ(1900f), -WallLat, -WallLat, plate, soundWall, false, false);
            Vector2[] plateOpp = MeshGen.PlateProfile(1.0f, 4.2f, -0.6f);
            MeshGen.Extrude("SoundWall", root, M, M.SAtZ(250f), M.SAtZ(1150f), OppOuter + 0.3f, OppOuter + 0.3f, plateOpp, soundWall, false, false);
            MeshGen.Extrude("SoundWall", root, M, M.SAtZ(2200f), mLen, OppOuter + 0.3f, OppOuter + 0.3f, plateOpp, soundWall, false, false);
            // 橋脚
            for (float s = 20f; s < mLen; s += 45f)
            {
                Vector3 p = M.Point(s, 7f, -1.8f);
                if (Mathf.Abs(p.z - TownBuilder.PortRoadZ) < 10f) continue;   // 漁港へ向かう道が高架の下をくぐる所
                Prim.Box("Pier", root, new Vector3(p.x, (p.y - 0.4f) * 0.5f, p.z), M.Rotation(s), new Vector3(9f, p.y + 0.4f, 2.2f), deck);
            }
            // 視線誘導標（防護柵の上の反射板）：左は白、中央分離帯はオレンジ。10m ごと
            {
                List<MeshGen.PathBox> left = new List<MeshGen.PathBox>();
                List<MeshGen.PathBox> median = new List<MeshGen.PathBox>();
                Vector3 size = new Vector3(0.1f, 0.16f, 0.06f);
                for (float s = 5f; s < mLen; s += 10f)
                {
                    bool gap = (s > sMergeOpen && s < sMergeEnd) || (s > sExitOpen && s < sExitGore);
                    if (!gap) left.Add(new MeshGen.PathBox(s, -WallLat + 0.1f, 1.0f, size));   // 遮音壁の足元を避けて道路側へ
                    median.Add(new MeshGen.PathBox(s, WallLat - 0.1f, 1.0f, size));
                }
                MeshGen.BoxesAlong("Delineators", root, M, left, reflectorWhite);
                MeshGen.BoxesAlong("Delineators", root, M, median, reflectorAmber);
                // 伸縮継手（橋脚の上で路面を横切る金属の帯）
                List<MeshGen.PathBox> joints = new List<MeshGen.PathBox>();
                for (float s = 20f; s < mLen; s += 45f)
                {
                    joints.Add(new MeshGen.PathBox(s, 0f, 0.002f, new Vector3(MainHalf * 2f, 0.012f, 0.35f)));
                    joints.Add(new MeshGen.PathBox(s, (OppInner + OppOuter) * 0.5f, 0.002f, new Vector3(OppOuter - OppInner, 0.012f, 0.35f)));
                }
                MeshGen.BoxesAlong("Joints", root, M, joints, joint);
            }

            // 端のふた
            EndCap(root, M, 2f, -MainHalf, MainHalf, concrete);
            EndCap(root, M, mLen - 2f, -MainHalf, MainHalf, concrete);

            // =================================================================
            // 入口：車庫前の道 → ランプ → 加速車線
            // =================================================================
            float eLen = E.Length;
            float eRampUp = E.SAtZ(150f);
            float eTaper = E.SAtZ(MergeTaperZ);
            // 路面と桁は、加速車線の終わり（左の壁が本線側へ寄る所）で壁に合わせて細くする。
            // 細くしないと、壁の外に路面と桁がはみ出し、本線の横に要らない地面があるように見える
            MeshGen.Strip("Entry", root, E, 0f, eTaper, -RampHalf, RampHalf, -RampHalf, RampHalf, 0.0f, 20f, rampRoad, true);
            MeshGen.Strip("Entry", root, E, eTaper, eLen, -RampHalf, RampHalf, TaperEdge, RampHalf, 0.0f, 20f, rampRoad, true);
            MeshGen.Extrude("EntryDeck", root, E, eRampUp, eTaper, 0f, 0f, MeshGen.DeckProfile(-3.7f, 3.4f, 1.1f), deck, false, false, -0.02f, 6f);
            TaperDeck(root, E, eTaper, eLen, -3.7f, TaperEdge - 0.45f, deck);
            // 右の壁は本線に並ぶところまで
            MeshGen.Extrude("EntryWallR", root, E, 0f, E.SAtZ(318f), RampWall, RampWall, barrier, concrete, true, true);
            // 左の壁は加速車線の終わりで本線側へ寄せて閉じる
            MeshGen.Extrude("EntryWallL", root, E, 0f, eTaper, -RampWall, -RampWall, barrier, concrete, true, true);
            MeshGen.Extrude("EntryWallL", root, E, eTaper, eLen, -RampWall, 2.95f, barrier, concrete, true, true);
            EndCap(root, E, 1f, -RampHalf, RampHalf, concrete);
            {
                List<MeshGen.PathBox> studs = new List<MeshGen.PathBox>();
                Vector3 size = new Vector3(0.1f, 0.16f, 0.06f);
                for (float s = 5f; s < E.SAtZ(318f); s += 8f)
                {
                    studs.Add(new MeshGen.PathBox(s, RampWall, 1.0f, size));
                    if (s < eTaper) studs.Add(new MeshGen.PathBox(s, -RampWall, 1.0f, size));
                }
                MeshGen.BoxesAlong("Delineators", root, E, studs, reflectorWhite);
            }
            for (float z = 200f; z <= 480f; z += 46f)
            {
                float s = E.SAtZ(z);
                Vector3 p = E.Point(s, 0f, -1.1f);
                if (p.y > 1.5f) Prim.Box("Pier", root, new Vector3(p.x, (p.y - 0.4f) * 0.5f, p.z), E.Rotation(s), new Vector3(2.4f, p.y + 0.4f, 1.6f), deck);
            }
            // 段差2か所と坂の入口
            Bump(root, E, E.SAtZ(10f), "段差", 10f, 30f, 0.45f, bumpMat, true);
            Bump(root, E, E.SAtZ(60f), "段差", 10f, 30f, 0.45f, bumpMat, true);
            Bump(root, E, E.SAtZ(120f), "坂の入口", 25f, 200f, 0f, bumpMat, false);

            // =================================================================
            // 出口：減速車線 → ランプ → 市場前の道
            // =================================================================
            float xOpen = X.SAtZ(ExitOpenZ);
            float xEnd = X.SAtZ(TownBuilder.StartZ);
            float xFoot = X.SAtZ(RampFootZ);
            float xFlat = X.SAtZ(2440f);
            float xTaperEnd = X.SAtZ(ExitTaperEndZ);
            // 減速車線の始まりは、左の壁（本線の端から斜めに開く）に合わせて路面と桁を細くする（入口と同じ理由）
            MeshGen.Strip("Exit", root, X, xOpen, xTaperEnd, TaperEdge, RampHalf, -RampHalf, RampHalf, 0.0f, 20f, rampRoad, true);
            MeshGen.Strip("Exit", root, X, xTaperEnd, xEnd, -RampHalf, RampHalf, -RampHalf, RampHalf, 0.0f, 20f, rampRoad, true);
            // 路面の補修跡・ひび・タイヤ跡（実在高速の部品を流用し、全体で1オブジェクトにまとめる）
            {
                RoadDecals dec = new RoadDecals();
                System.Random rngD = new System.Random(771);
                for (float s = 10f; s < mLen - 10f; s += 12f + (float)rngD.NextDouble() * 14f)
                {
                    bool opp = rngD.NextDouble() < 0.4;
                    dec.AddRandom(M, s, opp ? OppInner + 0.8f : -MainHalf + 0.8f, opp ? OppOuter - 0.8f : MainHalf - 0.8f, x => 0.02f, rngD, false);
                }
                for (float s = 10f; s < eLen - 10f; s += 14f + (float)rngD.NextDouble() * 16f)
                    dec.AddRandom(E, s, -2.4f, 2.4f, x => 0.02f, rngD, false);
                for (float s = xOpen + 10f; s < xEnd - 10f; s += 14f + (float)rngD.NextDouble() * 16f)
                    dec.AddRandom(X, s, -2.4f, 2.4f, x => 0.02f, rngD, false);
                dec.Build("RoadDecals", root, RealHighwayBuilder.DecalMat());
            }
            TaperDeck(root, X, xOpen, xTaperEnd, TaperEdge - 0.45f, -3.7f, deck);
            MeshGen.Extrude("ExitDeck", root, X, xTaperEnd, xFlat, 0f, 0f, MeshGen.DeckProfile(-3.7f, 3.4f, 1.1f), deck, false, false, -0.02f, 6f);
            MeshGen.Extrude("ExitWallL", root, X, xOpen, xTaperEnd, 2.95f, -RampWall, barrier, concrete, true, true);
            MeshGen.Extrude("ExitWallL", root, X, xTaperEnd, xFoot, -RampWall, -RampWall, barrier, concrete, true, true);
            MeshGen.Extrude("ExitWallR", root, X, X.SAtZ(ExitGoreZ), xFoot, RampWall, RampWall, barrier, concrete, true, true);
            {
                List<MeshGen.PathBox> studs = new List<MeshGen.PathBox>();
                Vector3 size = new Vector3(0.1f, 0.16f, 0.06f);
                for (float s = xTaperEnd + 4f; s < xFoot - 4f; s += 8f)
                {
                    studs.Add(new MeshGen.PathBox(s, -RampWall, 1.0f, size));
                    if (s > X.SAtZ(ExitGoreZ)) studs.Add(new MeshGen.PathBox(s, RampWall, 1.0f, size));
                }
                MeshGen.BoxesAlong("Delineators", root, X, studs, reflectorWhite);
            }
            for (float z = 2060f; z <= 2420f; z += 46f)
            {
                float s = X.SAtZ(z);
                Vector3 p = X.Point(s, 0f, -1.1f);
                if (p.y > 1.5f) Prim.Box("Pier", root, new Vector3(p.x, (p.y - 0.4f) * 0.5f, p.z), X.Rotation(s), new Vector3(2.4f, p.y + 0.4f, 1.6f), deck);
            }
            Bump(root, X, X.SAtZ(2462f), "坂の出口", 25f, 200f, 0f, bumpMat, false);

            // =================================================================
            // 工事の車線規制（左2車線を閉鎖。右車線だけが通れる）
            // =================================================================
            float sTaper = M.SAtZ(WorkTaperZ), sNarrow = M.SAtZ(WorkNarrowZ), sNarrowEnd = M.SAtZ(WorkNarrowEndZ), sOpen = M.SAtZ(WorkOpenZ);
            Vector2[] workProfile = MeshGen.BarrierProfile(1.05f);
            MeshGen.Extrude("WorkBarrier", root, M, sTaper, sNarrow, -6.5f, 1.9f, workProfile, workBarrier, true, true);
            MeshGen.Extrude("WorkBarrier", root, M, sNarrow, sNarrowEnd, 1.9f, 1.9f, workProfile, workBarrier, true, true);
            MeshGen.Extrude("WorkBarrier", root, M, sNarrowEnd, sOpen, 1.9f, -6.5f, workProfile, workBarrier, true, true);
            MeshGen.Extrude("WorkBarrier", root, M, sNarrow - 20f, sNarrowEnd + 10f, 6.4f, 6.4f, workProfile, workBarrier, true, true);
            // 矢印板（右へ寄れ）
            for (int i = 0; i < 5; i++)
            {
                float t = (i + 0.5f) / 5f;
                float s = Mathf.Lerp(sTaper, sNarrow, t);
                float lat = Mathf.Lerp(-6.5f, 1.9f, t) - 0.9f;
                SignBoard(root, M, s, lat, 1.2f, "Signs/arrow_right", 1.6f, 1.6f, steel, 1.6f);
            }
            // 工事区間の投光器
            for (float s = sNarrow; s <= sNarrowEnd; s += 26f) WorkLight(root, M.Point(s, -1.5f, 0f), steel);

            // =================================================================
            // 標識
            // =================================================================
            SignBoard(root, E, E.SAtZ(-12f), -4.6f, 3.2f, "Signs/entry", 4.2f, 1.6f, steel, 1.0f);
            SignBoard(root, E, E.SAtZ(250f), -4.4f, 2.6f, "Signs/merge", 1.8f, 1.8f, steel, 1.0f);
            Gantry(root, M, M.SAtZ(560f), "Signs/work_ahead", 7.5f, 2.4f, -1.5f, steel);
            Gantry(root, M, M.SAtZ(1300f), "Signs/exit_800", 7.5f, 2.4f, -2.5f, steel);
            Gantry(root, M, M.SAtZ(1620f), "Signs/exit_500", 7.5f, 2.4f, -2.5f, steel);
            Gantry(root, M, M.SAtZ(1940f), "Signs/exit_now", 7.5f, 2.4f, -2.5f, steel);
            SignBoard(root, M, M.SAtZ(ExitGoreZ + 4f), -7.6f, 2.2f, "Signs/exit_gore", 2.4f, 2.4f, steel, 1.2f);
            Gantry(root, M, M.SAtZ(2290f), "Signs/next_exit", 7.5f, 2.4f, 0f, steel);

            // =================================================================
            // 通り過ぎ判定・納品場所
            // =================================================================
            {
                float s = M.SAtZ(MissZ);
                GameObject go = new GameObject("MissZone");
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(M.Point(s, 0f, 2f), M.Rotation(s));
                BoxCollider c = go.AddComponent<BoxCollider>();
                c.isTrigger = true;
                c.size = new Vector3(MainHalf * 2f, 4f, 2f);
                go.AddComponent<MissZone>();
            }
            // 納品場所は下道の先の商店街（TownBuilder が置く）

            // =================================================================
            // 車庫（スタート地点）
            // =================================================================
            info.startPosition = new Vector3(0f, 0.15f, -40f);
            info.startRotation = Quaternion.identity;
            {
                Material depotWall = Prim.Mat(new Color(0.2f, 0.21f, 0.25f), 0f, 0f, 0.2f);
                Prim.Box("Depot", root, new Vector3(-17f, 4f, -42f), new Vector3(24f, 8.8f, 44f), depotWall);
                Texture2D dp = Resources.Load<Texture2D>("Signs/depot");
                if (dp != null)
                    Prim.Quad("DepotSign", root, new Vector3(-4.95f, 7f, -42f), Quaternion.Euler(0f, 270f, 0f), 12f, 2f, Prim.MatTex(dp, Color.white, 1.4f, 0f, 0.3f));
                SpotLamp(root, new Vector3(-3.8f, 7.5f, -50f), new Color(0.8f, 0.9f, 1f), 24f, 50f);
                SpotLamp(root, new Vector3(-3.8f, 7.5f, -30f), new Color(0.8f, 0.9f, 1f), 24f, 50f);
            }

            // =================================================================
            // 照明・街並み・交通
            // =================================================================
            bt.Mark("架空の高速（路面・壁・標識・車庫）");
            BuildLamps(root, steel);
            bt.Mark("街灯");
            BuildCity(root);
            bt.Mark("高速沿いの街（BuildCity）");
            BuildTraffic(root, info, sTaper, sNarrowEnd);
            bt.Mark("高速の車");
            // カーナビの地図に載せる道路（高速の上下線・入口・出口）。下道は TownBuilder が載せる
            NaviMap.AddRoad(Line(M, 0f, M.Length, 0f), MainHalf * 2f);
            NaviMap.AddRoad(Line(M, 0f, M.Length, (OppInner + OppOuter) * 0.5f), OppOuter - OppInner);
            NaviMap.AddRoad(Line(E, 0f, E.Length, 0f), RampHalf * 2f);
            NaviMap.AddRoad(Line(X, X.SAtZ(ExitOpenZ), X.SAtZ(TownBuilder.StartZ), 0f), RampHalf * 2f);
            bt.Mark("ナビの道");
            TownBuilder.Result town = TownBuilder.Build(root, info, steel);
            bt.Mark("下道の町（TownBuilder）");
            SideStreets.Build(root, info, town.roadMaterial, town.plainMaterial);
            bt.Mark("高速沿いの下道（SideStreets）");
            RoadMaterials = new[] { mainRoad, rampRoad, town.roadMaterial, town.plainMaterial };

            // ---- 高速の部分の道筋（届け先によらず同じ）----
            List<Vector3> hw = new List<Vector3>();
            List<float> hws = new List<float>();
            // 合流・分岐は、壁が車線を斜めに閉じる（開く）区間を避けて車線を移る
            AddRoute(hw, hws, E, E.SAtZ(-40f), E.SAtZ(400f), s => 0f, s => s - E.SAtZ(-40f) < 165f ? 6.5f : 16f);
            AddRoute(hw, hws, M, M.SAtZ(460f), M.SAtZ(2045f), s => LaneShift(s, Lane1, sTaper, sNarrowEnd),
                s => (s > sTaper - 170f && s < sNarrowEnd + 150f) ? 16f : 22f);
            AddRoute(hw, hws, X, X.SAtZ(2105f), X.SAtZ(TownBuilder.StartZ - 4f), s => 0f, s => 12f);

            // ライバル「銀河丸」：車庫を出た瞬間から約90km/h、本線は約108km/h。車線規制と出口は手堅く
            List<Vector3> rhw = new List<Vector3>();
            List<float> rhws = new List<float>();
            {
                float sMerge = M.SAtZ(460f), sPrep = M.SAtZ(1650f);
                System.Func<float, float> rivalLane = s =>
                {
                    float k1 = Mathf.SmoothStep(0f, 1f, (s - (sMerge + 60f)) / 160f);
                    float lane = LaneShift(s, Mathf.Lerp(Lane1, Lane2, k1), sTaper, sNarrowEnd);
                    float k2 = Mathf.SmoothStep(0f, 1f, (s - sPrep) / 180f);
                    return Mathf.Lerp(lane, Lane1, k2);
                };
                AddRoute(rhw, rhws, E, E.SAtZ(-40f), E.SAtZ(400f), s => 0f, s => CourseInfo.RivalStartSpeed);
                AddRoute(rhw, rhws, M, M.SAtZ(460f), M.SAtZ(2045f), rivalLane,
                    s => (s > sTaper - 170f && s < sNarrowEnd + 150f) ? 19f : CourseInfo.RivalMainSpeed);
                AddRoute(rhw, rhws, X, X.SAtZ(2105f), X.SAtZ(TownBuilder.StartZ - 4f), s => 0f, s => 14f);
            }

            // ---- 届け先ごとの道筋・案内・ライバル ----
            int offset = hw.Count;
            for (int di = 0; di < town.dests.Length; di++)
            {
                TownBuilder.Dest td = town.dests[di];
                CourseInfo.DestCourse dc = new CourseInfo.DestCourse();
                List<Vector3> route = new List<Vector3>(hw);
                List<float> speeds = new List<float>(hws);
                route.AddRange(td.route);
                speeds.AddRange(td.routeSpeed);
                dc.route = route.ToArray();
                dc.routeSpeed = speeds.ToArray();
                dc.routeStopIndex = new int[td.stopIndex.Length];
                for (int i = 0; i < td.stopIndex.Length; i++) dc.routeStopIndex[i] = td.stopIndex[i] + offset;
                dc.routeStopSignal = td.stopSignal;
                dc.routeStopAxis = td.stopAxis;
                dc.routeDist = new float[dc.route.Length];
                for (int i = 1; i < dc.route.Length; i++)
                    dc.routeDist[i] = dc.routeDist[i - 1] + Vector3.Distance(dc.route[i - 1], dc.route[i]);
                dc.goal = td.goal;
                dc.zone = td.zone;

                // ライバル：高速（自分の車線）→ 下道はプレイヤーと同じ → 納品でいったん止まり、走り去って消える
                List<Vector3> rr = new List<Vector3>(rhw);
                List<float> rs = new List<float>(rhws);
                rr.AddRange(td.route);
                rs.AddRange(td.routeSpeed);
                int goal = rr.Count - 1;
                rs[goal] = 0.8f;
                for (int k = 1; k < td.rivalTail.Length; k++)
                {
                    rr.Add(td.rivalTail[k]);
                    rs.Add(td.rivalTailSpeed[k]);
                }
                dc.rivalRoute = rr.ToArray();
                dc.rivalSpeed = rs.ToArray();
                dc.rivalGoalIndex = goal;

                // カーナビの案内
                dc.cues.Add(new NaviCue(Nearest(dc.route, M.Point(M.SAtZ(470f), Lane1)), "本線に合流", NaviIcon.KeepRight));
                dc.cues.Add(new NaviCue(Nearest(dc.route, M.Point(sTaper - 160f, Lane1)), "工事規制　右車線へ", NaviIcon.KeepRight));
                dc.cues.Add(new NaviCue(Nearest(dc.route, M.Point(sNarrowEnd + 140f, Lane1)), "左車線に戻る", NaviIcon.KeepLeft));
                dc.cues.Add(new NaviCue(Nearest(dc.route, X.Point(X.SAtZ(2105f), 0f)), "市場出口　左へ", NaviIcon.KeepLeft));
                for (int c = 0; c < td.cueIndex.Count; c++)
                    dc.cues.Add(new NaviCue(td.cueIndex[c] + offset, td.cueText[c], td.cueIcon[c]));
                dc.cues.Sort((a, b) => a.index.CompareTo(b.index));
                info.destinations.Add(dc);
            }
            info.Select(0);

            bt.Mark("届け先ごとの道順");
            // 動かない物（町の建物・道・看板・柵など）を、まとめて描けるようにする（描画の回数を減らす）
            int merged = StaticMerge.Combine(root);
            bt.Mark("まとめて描く準備（" + merged + " 個）");
            bt.Log(root);
            return info;
        }

        /// <summary>加速車線の終わり・減速車線の始まりで、左の壁が寄る横位置（壁の中心 2.95 の少し内側）。</summary>
        const float TaperEdge = 2.65f;

        /// <summary>左の端が leftStart → leftEnd と変わる桁（右の端は 3.4 のまま）。短く刻んで、少しずつ幅の違う断面を並べる。</summary>
        static void TaperDeck(Transform root, RoadPath path, float s0, float s1, float leftStart, float leftEnd, Material mat)
        {
            const int pieces = 8;
            for (int i = 0; i < pieces; i++)
            {
                float a = Mathf.Lerp(s0, s1, (float)i / pieces), b = Mathf.Lerp(s0, s1, (float)(i + 1) / pieces);
                float l = Mathf.Min(Mathf.Lerp(leftStart, leftEnd, (i + 0.5f) / pieces), 3.4f - 0.6f);
                // 幅が狭い所は、面取りのない四角い断面にする（面取りの分より狭いと断面が裏返る）
                Vector2[] profile = 3.4f - l >= 2.6f ? MeshGen.DeckProfile(l, 3.4f, 1.1f)
                    : new[] { new Vector2(3.4f, 0f), new Vector2(3.4f, -0.66f), new Vector2(l, -0.66f), new Vector2(l, 0f) };
                MeshGen.Extrude("RampDeckTaper", root, path, a, b, 0f, 0f, profile, mat, false, false, -0.02f, 3f);
            }
        }

        /// <summary>
        /// 建物の敷地（中心 center・向き yaw・横幅 w・奥行き d）が、高速の本線（対向車線を含む）・入口・出口の道路にかかるか。
        /// 壁・標識・建物の看板のはみ出しの分、margin だけ広めに調べる。出口は地面に降りきる所まで（その先は下道）。
        /// </summary>
        internal static bool HitsHighway(Vector3 center, float yaw, float w, float d, float margin = 2.5f)
        {
            if (mainPath == null) return false;
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 ax = q * Vector3.right, az = q * Vector3.forward;
            float hw = w * 0.5f + margin, hd = d * 0.5f + margin;
            int nx = Mathf.Max(2, Mathf.CeilToInt(hw * 2f / 3f)), nz = Mathf.Max(2, Mathf.CeilToInt(hd * 2f / 3f));
            float exitS0 = exitPath.SAtZ(ExitOpenZ), exitS1 = exitPath.SAtZ(TownBuilder.StartZ);
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= nz; j++)
                {
                    Vector3 p = center + ax * Mathf.Lerp(-hw, hw, (float)i / nx) + az * Mathf.Lerp(-hd, hd, (float)j / nz);
                    if (mainPath.Covers(p, -7.7f, OppOuter + 0.6f)) return true;
                    if (entryPath.Covers(p, -RampWall - 0.3f, RampWall + 0.3f)) return true;
                    if (exitPath.Covers(p, -RampWall - 0.3f, RampWall + 0.3f, exitS0, exitS1)) return true;
                }
            return false;
        }

        /// <summary>道路にかかって建てなかった建物の数（確かめ用にログへ出す）。</summary>
        internal static int SkippedBuildings;

        static Vector3[] Line(RoadPath path, float s0, float s1, float lateral)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(s1 - s0) / 8f) + 1);
            Vector3[] pts = new Vector3[n];
            for (int i = 0; i < n; i++) pts[i] = path.Point(Mathf.Lerp(s0, s1, (float)i / (n - 1)), lateral);
            return pts;
        }

        static void AddRoute(List<Vector3> route, List<float> speeds, RoadPath path, float s0, float s1,
            System.Func<float, float> lateral, System.Func<float, float> speed)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(s1 - s0) / 5f) + 1);
            for (int i = 0; i < n; i++)
            {
                float s = Mathf.Lerp(s0, s1, (float)i / (n - 1));
                route.Add(path.Point(s, lateral(s)));
                speeds.Add(speed(s));
            }
        }

        // =====================================================================
        // 中心線
        // =====================================================================
        static int Nearest(Vector3[] route, Vector3 p)
        {
            int best = 0;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < route.Length; i++)
            {
                float d = (route[i] - p).sqrMagnitude;
                if (d < bestSqr) { bestSqr = d; best = i; }
            }
            return best;
        }

        static void BuildPaths()
        {
            float h = DeckHeight;
            List<Vector3> m = new List<Vector3>();
            for (float z = -350f; z <= 1150f; z += 150f) m.Add(new Vector3(30f, h, z));
            m.Add(new Vector3(50f, h, 1300f));
            m.Add(new Vector3(95f, h, 1450f));
            m.Add(new Vector3(140f, h, 1600f));
            m.Add(new Vector3(165f, h, 1750f));
            m.Add(new Vector3(175f, h, 1880f));
            m.Add(new Vector3(175f, h, 1960f));
            for (float z = 2050f; z <= 2800f; z += 150f) m.Add(new Vector3(175f, h, z));
            m.Add(new Vector3(175f, h, 2900f));
            mainPath = new RoadPath(m);

            // 加速車線は本線の左端にぴったり付く位置（30 - 6.9 - 3.25）
            float ex = 30f - MainHalf - RampHalf;
            entryPath = new RoadPath(new[]
            {
                new Vector3(0f, 0f, -70f), new Vector3(0f, 0f, -20f), new Vector3(0f, 0f, 30f), new Vector3(0f, 0f, 80f),
                new Vector3(0f, 0f, 118f), new Vector3(2.5f, 1.3f, 162f), new Vector3(8f, 4.2f, 210f),
                new Vector3(14.5f, 7.0f, 256f), new Vector3(18.8f, h, 300f), new Vector3(ex, h, 342f),
                new Vector3(ex, h, 420f), new Vector3(ex, h, 500f)
            });

            float xx = 175f - MainHalf - RampHalf;
            exitPath = new RoadPath(new[]
            {
                new Vector3(xx, h, 1990f), new Vector3(xx, h, 2040f), new Vector3(xx, h, 2100f), new Vector3(xx, h, 2160f),
                new Vector3(xx - 1.3f, 7.6f, 2210f), new Vector3(xx - 4.8f, 6.4f, 2260f), new Vector3(xx - 9.3f, 4.6f, 2310f),
                new Vector3(xx - 13.8f, 2.7f, 2360f), new Vector3(xx - 17.3f, 1.1f, 2410f), new Vector3(xx - 19.6f, 0.2f, 2455f),
                new Vector3(xx - 20.3f, 0f, 2500f), new Vector3(xx - 20.3f, 0f, 2560f), new Vector3(xx - 20.3f, 0f, 2620f),
                new Vector3(xx - 20.3f, 0f, 2700f)
            });
        }

        // =====================================================================
        // 部品
        // =====================================================================
        static void EndCap(Transform root, RoadPath path, float s, float l, float r, Material mat)
        {
            Vector3 a = path.Point(s, l, 0f);
            Vector3 b = path.Point(s, r, 0f);
            Prim.Rail("EndCap", root, a, b, mat, 1.2f, 0.5f);
        }

        /// <summary>段差・坂の出入口の判定を置くか（テストのため一旦なし。true に戻せば復活）</summary>
        public static bool BumpsEnabled = false;

        static void Bump(Transform root, RoadPath path, float s, string label, float lowCarSafeKmh, float cargoSafeKmh, float kick, Material mat, bool visual)
        {
            if (!BumpsEnabled) return;
            Vector3 p = path.Point(s, 0f, 0f);
            Quaternion rot = path.Rotation(s);
            if (visual) Prim.Box("BumpVisual", root, p + Vector3.up * 0.04f, rot, new Vector3(RampHalf * 2f - 0.2f, 0.09f, 0.7f), mat);
            GameObject go = new GameObject("BumpZone_" + label);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(p + Vector3.up * 1.5f, rot);
            BoxCollider c = go.AddComponent<BoxCollider>();
            c.isTrigger = true;
            c.size = new Vector3(RampHalf * 2f, 3f, 1.0f);
            BumpZone z = go.AddComponent<BumpZone>();
            z.label = label;
            z.requiredClearance = 0.25f;
            z.lowCarSafeKmh = lowCarSafeKmh;
            z.cargoSafeKmh = cargoSafeKmh;
            z.kick = kick;
        }

        static Material SignMaterial(string resource)
        {
            Texture2D tex = Resources.Load<Texture2D>(resource);
            if (tex == null) return Prim.Mat(new Color(0.05f, 0.35f, 0.2f), 0.6f);
            return Prim.MatTex(tex, Color.white, 1.1f, 0f, 0.3f);
        }

        /// <summary>路側の標識（支柱1本）。lateral は中心線からの横位置、bottom は板の下端の高さ。</summary>
        static void SignBoard(Transform root, RoadPath path, float s, float lateral, float bottom, string resource, float width, float height, Material steel, float emissionScale)
        {
            Vector3 p = path.Point(s, lateral, 0f);
            Quaternion rot = path.Rotation(s);
            signSpots.Add(p);
            Prim.Box("SignPost", root, p + Vector3.up * (bottom * 0.5f), rot, new Vector3(0.14f, bottom, 0.14f), steel);
            Vector3 center = p + Vector3.up * (bottom + height * 0.5f);
            Prim.Box("SignBack", root, center + rot * new Vector3(0f, 0f, 0.05f), rot, new Vector3(width, height, 0.06f), steel);
            Prim.Quad("Sign", root, center, rot, width, height, SignMaterial(resource));
        }

        /// <summary>本線をまたぐ門型の案内標識。</summary>
        static void Gantry(Transform root, RoadPath path, float s, string resource, float width, float height, float lateralCenter, Material steel)
        {
            Quaternion rot = path.Rotation(s);
            Vector3 left = path.Point(s, -WallLat - 0.6f, 0f);
            Vector3 right = path.Point(s, WallLat + 0.1f, 0f);
            const float beamY = 8.2f;
            Prim.Box("GantryPost", root, left + Vector3.up * (beamY * 0.5f), rot, new Vector3(0.4f, beamY, 0.4f), steel);
            Prim.Box("GantryPost", root, right + Vector3.up * (beamY * 0.5f), rot, new Vector3(0.4f, beamY, 0.4f), steel);
            Vector3 mid = (left + right) * 0.5f;
            float span = Vector3.Distance(left, right);
            Prim.Box("GantryBeam", root, mid + Vector3.up * beamY, rot, new Vector3(span + 0.4f, 0.35f, 0.35f), steel);
            Prim.Box("GantryBeam", root, mid + Vector3.up * (beamY - 1.2f), rot, new Vector3(span + 0.4f, 0.2f, 0.2f), steel);
            gantryS.Add(s);
            // 梁（奥行き ±0.18m）より手前に看板を吊る。手前＝走ってくる車の側（-Z）
            Vector3 center = path.Point(s, lateralCenter, beamY - 0.7f);
            const float panelZ = -0.42f;
            Prim.Box("SignBack", root, center + rot * new Vector3(0f, 0f, panelZ + 0.05f), rot, new Vector3(width + 0.2f, height + 0.2f, 0.08f), steel);
            Prim.Quad("Sign", root, center + rot * new Vector3(0f, 0f, panelZ), rot, width, height, SignMaterial(resource));
            // 取付金具：看板の裏から梁へ
            for (int i = -1; i <= 1; i += 2)
            {
                Vector3 bracket = path.Point(s, lateralCenter + i * width * 0.3f, beamY - 0.6f);
                Prim.Box("SignBracket", root, bracket + rot * new Vector3(0f, 0f, -0.2f), rot, new Vector3(0.12f, 1.5f, 0.3f), steel);
            }
        }

        static Light SpotLamp(Transform root, Vector3 position, Color color, float range, float intensity)
        {
            GameObject go = new GameObject("LampLight");
            go.transform.SetParent(root, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 140f;
            l.innerSpotAngle = 60f;
            l.range = range;
            l.intensity = intensity;
            l.color = color;
            l.shadows = LightShadows.None;
            return l;
        }

        static void WorkLight(Transform root, Vector3 basePos, Material steel)
        {
            Prim.Box("WorkLightPole", root, basePos + Vector3.up * 2f, new Vector3(0.1f, 4f, 0.1f), steel);
            Prim.Box("WorkLightHead", root, basePos + Vector3.up * 4.1f, new Vector3(0.9f, 0.4f, 0.3f), Prim.Mat(new Color(1f, 0.97f, 0.9f), 6f));
            SpotLamp(root, basePos + Vector3.up * 4f, new Color(1f, 0.97f, 0.9f), 20f, 45f);
        }

        static bool NearAny(float s, List<float> list, float range)
        {
            for (int i = 0; i < list.Count; i++)
                if (Mathf.Abs(list[i] - s) < range) return true;
            return false;
        }

        static void BuildLamps(Transform root, Material steel)
        {
            Material head = Prim.Mat(new Color(1f, 0.9f, 0.7f), 7f);
            Color warm = new Color(1f, 0.87f, 0.66f);
            LampGlow.Builder glow = new LampGlow.Builder();   // 照明灯の光の玉（遠くの照明も光の列に見せる）

            // 本線：中央分離帯から両側へ腕を出す照明柱
            for (float s = 10f; s < mainPath.Length; s += 45f)
            {
                if (NearAny(s, gantryS, 10f)) continue;
                Quaternion rot = mainPath.Rotation(s);
                Vector3 basePos = mainPath.Point(s, WallLat, 0f);
                Prim.Box("LampPole", root, basePos + Vector3.up * 5.5f, rot, new Vector3(0.22f, 11f, 0.22f), steel);
                Prim.Box("LampArm", root, basePos + Vector3.up * 11f, rot, new Vector3(7.4f, 0.14f, 0.14f), steel);
                Prim.Box("LampHead", root, basePos + rot * new Vector3(-3.6f, 10.9f, 0f), rot, new Vector3(1.1f, 0.16f, 0.45f), head);
                Prim.Box("LampHead", root, basePos + rot * new Vector3(3.6f, 10.9f, 0f), rot, new Vector3(1.1f, 0.16f, 0.45f), head);
                SpotLamp(root, basePos + rot * new Vector3(-3.4f, 10.7f, 0f), warm, 30f, 75f);
                glow.Add(basePos + rot * new Vector3(-3.6f, 10.8f, 0f), warm);
                glow.Add(basePos + rot * new Vector3(3.6f, 10.8f, 0f), warm);
            }
            // ランプと一般道
            RampLamps(root, entryPath, 15f, entryPath.Length - 20f, steel, head, warm, glow);
            RampLamps(root, exitPath, exitPath.SAtZ(ExitOpenZ) + 20f, exitPath.SAtZ(RampFootZ), steel, head, warm, glow);
            glow.Build(root);
        }

        static void RampLamps(Transform root, RoadPath path, float s0, float s1, Material steel, Material head, Color color, LampGlow.Builder glow)
        {
            for (float s = s0; s < s1; s += 40f)
            {
                Quaternion rot = path.Rotation(s);
                Vector3 basePos = path.Point(s, -RampWall - 0.35f, 0f);
                bool blocked = false;
                foreach (Vector3 spot in signSpots)
                {
                    Vector3 d = spot - basePos;
                    d.y = 0f;
                    if (d.magnitude < 5f) { blocked = true; break; }
                }
                if (blocked) continue;
                Prim.Box("LampPole", root, basePos + Vector3.up * 4f, rot, new Vector3(0.18f, 8f, 0.18f), steel);
                Prim.Box("LampArm", root, basePos + rot * new Vector3(1.4f, 8f, 0f), rot, new Vector3(2.8f, 0.12f, 0.12f), steel);
                Prim.Box("LampHead", root, basePos + rot * new Vector3(2.8f, 7.9f, 0f), rot, new Vector3(0.9f, 0.14f, 0.4f), head);
                SpotLamp(root, basePos + rot * new Vector3(2.8f, 7.7f, 0f), color, 24f, 55f);
                glow.Add(basePos + rot * new Vector3(2.8f, 7.8f, 0f), color, 0.75f);
            }
        }

        // =====================================================================
        // 街並み：窓明かりのあるビルを高速の両側に並べる
        // =====================================================================
        static void BuildCity(Transform root)
        {
            Transform city = new GameObject("City").transform;
            city.SetParent(root, false);
            System.Random rng = new System.Random(57);

            BuildingGen.Palette pal = BuildingGen.MakePalette();

            RoadPath M = mainPath;
            for (float s = 0f; s < M.Length; s += 30f)
            {
                Vector3 pos, tan, right;
                M.Sample(s, out pos, out tan, out right);
                float yaw = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg;
                float z = pos.z;
                bool nearEntry = z > -100f && z < 540f;
                bool nearExit = z > 1980f && z < 2760f;

                bool lined = SideStreets.Covers(s);   // 高速沿いの下道（SideStreets）に正面をそろえる区間

                for (int row = 0; row < 3; row++)
                {
                    if (lined)
                    {
                        Vector3 shift = tan * (Mathf.Sin(s * 0.37f + row * 2.1f) * 4f);
                        for (int side = 1; side >= -1; side -= 2)
                        {
                            float off = (float)rng.NextDouble() * 1.5f;
                            if (side < 0 && z > 2470f) continue;   // 出口の先は下道の町並み（TownBuilder）
                            PlaceBuilding(city, rng, pal, pos + shift * side + right * (SideStreets.FrontLat(z, side, row) + side * off), yaw, row, -side, true);
                        }
                        continue;
                    }
                    // 配置の規則性を崩す前後のずらし（乱数の並びは変えない）
                    Vector3 jitter = tan * (Mathf.Sin(s * 0.37f + row * 2.1f) * 4f);
                    // 右側（対向車線の向こう）
                    PlaceBuilding(city, rng, pal, pos + jitter + right * (40f + row * 36f + (float)rng.NextDouble() * 12f), yaw, row, -1);
                    // 左側。出口の道がある区間は手前の列を空ける。入口側は合流の景色が空かないよう寄せる
                    bool nearRoad = nearEntry || nearExit;
                    if (z > 2420f) continue;   // 出口の先は下道の町並み（TownBuilder）
                    if (row == 0 && nearExit) continue;
                    if (row == 0 && nearEntry && z < 20f) continue;   // 車庫・デポと重ねない
                    float leftBase = nearEntry ? 44f + row * 36f : nearRoad ? 78f + (row - 1) * 36f : 26f + row * 36f;
                    PlaceBuilding(city, rng, pal, pos - jitter - right * (leftBase + (float)rng.NextDouble() * 12f), yaw, row, 1);
                }
            }
        }

        /// <summary>roadSide：建物から見て道路がある側（+1 = 建物の +X 側、-1 = -X 側）。</summary>
        static void PlaceBuilding(Transform city, System.Random rng, BuildingGen.Palette pal, Vector3 where, float yaw, int row, int roadSide, bool whereIsFront = false)
        {
            float w = 14f + (float)rng.NextDouble() * 12f;
            float d = 14f + (float)rng.NextDouble() * 12f;
            float hgt = 14f + (float)rng.NextDouble() * 26f;
            if (rng.NextDouble() < 0.22) hgt += 30f + (float)rng.NextDouble() * 50f;   // ときどき高層ビル
            hgt += row * 8f;
            if (whereIsFront)
            {
                // where は道に面した正面の中央。奥行きを街区に収めて、敷地の中心へずらす
                w = 17f + (w - 14f) / 12f * 7f;
                where -= Quaternion.Euler(0f, yaw, 0f) * Vector3.right * (roadSide * w * 0.5f);
            }
            // 漁港（高架の東、I1 の先）には建てない。乱数の並びは変えないよう、決めてから捨てる
            if (where.x > 186f && where.z > 2525f && where.z < 2735f) return;
            Vector3 basePos = new Vector3(where.x, -0.4f, where.z);
            float by = yaw + (float)(rng.NextDouble() - 0.5) * 8f;
            if (whereIsFront && SideStreets.HitsStreet(basePos, by, w, d)) return;   // 横道の通る所は空ける
            // 高速（本線・入口・出口）にかかる所には建てない（高架を建物が突き抜けないように）
            if (HitsHighway(basePos, by, w, d))
            {
                SkippedBuildings++;
                Debug.Log("[CourseBuilder] 高速にかかるので建物を置かなかった：" + basePos.ToString("F0"));
                return;
            }
            BuildingGen.Build(city, basePos, by, w, d, hgt, roadSide, row == 0, rng, pal);
        }

        /// <summary>工事区間の手前で右車線へ寄り、過ぎたら元の車線へ戻る横位置。</summary>
        static float LaneShift(float s, float baseLane, float sTaper, float sNarrowEnd)
        {
            const float open = Lane3 + 0.1f;
            if (s < sTaper - 160f) return baseLane;
            if (s < sTaper - 40f) return Mathf.Lerp(baseLane, open, Mathf.SmoothStep(0f, 1f, (s - (sTaper - 160f)) / 120f));
            if (s < sNarrowEnd + 20f) return open;
            if (s < sNarrowEnd + 140f) return Mathf.Lerp(open, baseLane, Mathf.SmoothStep(0f, 1f, (s - (sNarrowEnd + 20f)) / 120f));
            return baseLane;
        }

        // =====================================================================
        // 交通
        // =====================================================================
        static void BuildTraffic(Transform root, CourseInfo info, float sTaper, float sNarrowEnd)
        {
            Transform trafficRoot = new GameObject("Traffic").transform;
            trafficRoot.SetParent(root, false);
            RoadPath M = mainPath;
            float[] lanes = { Lane1, Lane2, Lane3 };

            // 車種・性格・色は交通の顔ぶれ（TrafficProfile）から。車は生成役が、プレイヤーの前後の見えない所に出し入れする
            TrafficSpawner spawner = TrafficSpawner.Create(trafficRoot, info, TrafficCatalog.Profile(), 101);

            // 同じ向き：3 車線の道。車は車線を変えながら走る（工事区間で閉じる車線は LaneRoute が見分ける）
            const float sFrom = 30f;
            float sTo = M.Length - 40f;
            LaneRoute road = new LaneRoute(M, sFrom, sTo, lanes, (s, baseLane) => LaneShift(s, baseLane, sTaper, sNarrowEnd));
            spawner.AddStream(new TrafficSpawner.Stream
            {
                route = road,
                lanes = new[] { 0, 1, 2 },
                laneSpeed = new[] { 25f, 25f, 25f },   // 高速道路の制限速度（時速100km）まで。大型が遅いのは車種カテゴリの補正で
                speedJitter = 2.7f,
                count = TrafficSpawner.HighwayCount(20),
            });

            // 対向車線（見た目だけ。分離帯の向こうなので接触しない）。車線ごとに 1 本の道
            float[] oppLanes = { 10.4f, 14f, 17.6f };
            for (int k = 0; k < oppLanes.Length; k++)
            {
                float lat = oppLanes[k];
                spawner.AddStream(new TrafficSpawner.Stream
                {
                    route = new PolylineRoute(M.Polyline(M.Length - 20f, 20f, 8f, s => lat)),
                    laneSpeed = new[] { 26.5f + k * 0.6f },
                    speedJitter = 0.5f,
                    count = 3,
                    opposite = true,
                    sensor = false,
                });
            }

            spawner.BuildPool(trafficRoot, info, "Car_");
        }
    }
}
