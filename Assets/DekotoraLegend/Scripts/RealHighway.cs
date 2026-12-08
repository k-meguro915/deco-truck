using System;
using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    // =========================================================================
    // 実在の高速道路のデータ（Tools/highway で国のデータから作る）
    //   出典：国土数値情報（高速道路時系列データ）国土交通省 / 国土地理院 標高タイル
    //   水平は約 1/20、高さは 1/10 に縮めてある。カーブはトラックで走れるようになめらかにしてある。
    // =========================================================================
    [Serializable]
    public class HighwayJson
    {
        public string name;
        public float scaleH, scaleV;
        public float[] points;
        public int stride;
        public int[] joints;
        public string[] jointNames;
        public int[] jointKinds;
        public int lateralEvery;
        public float[] offsets;
        public float[] lateral;
        public float farX0, farZ0, farCell;
        public int farNX, farNZ;
        public float[] far;
        public float[] farU;
        public int[] restIndex;
        public string[] restNames;
        public int[] restKinds;     // 1=SA 2=PA
        public int[] restDirs;      // 1=下り（データの向き） 2=上り
        public string[] landmarkNames;
        public float[] landmarkX, landmarkZ, landmarkH;
        // 首都高（実寸）の点の数と、向き別・左右別の出入口（0=なし -1=左 1=右）
        public int shutoPoints;
        public int[] jointIn1, jointIn1Side, jointOut1, jointOut1Side, jointIn2, jointIn2Side, jointOut2, jointOut2Side;
    }

    public class HighwayRoute
    {
        public class Joint
        {
            public int index;
            public string name;
            public int kind;        // 1=IC 2=スマートIC 3=JCT 4=接続部
            public float s;
            public bool shuto;      // 首都高の出入口
            // 向き別の入口・出口の位置（データの距離）と、どちら側にあるか（0=なし -1=左 1=右）。dir>0 が下り
            public float sIn1, sOut1, sIn2, sOut2;
            public int sideIn1 = -1, sideOut1 = -1, sideIn2 = -1, sideOut2 = -1;
            public float InS(float dir) { return dir > 0f ? sIn1 : sIn2; }
            public float OutS(float dir) { return dir > 0f ? sOut1 : sOut2; }
            public int InSide(float dir) { return dir > 0f ? sideIn1 : sideIn2; }
            public int OutSide(float dir) { return dir > 0f ? sideOut1 : sideOut2; }
            public bool CanEnter(float dir) { return InSide(dir) != 0; }
            public bool CanExit(float dir) { return OutSide(dir) != 0; }
            public bool Selectable { get { return (kind == 1 || kind == 2 || name.Contains("IC")) && (sideIn1 != 0 || sideIn2 != 0 || sideOut1 != 0 || sideOut2 != 0); } }
            /// <summary>表示名（「東京IC」「海老名JCT」など）</summary>
            public string Label
            {
                get
                {
                    if (name.Contains("IC") || name.Contains("JCT")) return name;
                    if (shuto && kind != 3) return name + "出入口";
                    return name + (kind == 3 ? "JCT" : "IC");
                }
            }
            /// <summary>標識の大きな文字（「IC」などを取った地名）</summary>
            public string Place
            {
                get
                {
                    string n = name;
                    foreach (string suf in new[] { "IC/JCT", "JCT/IC", "SASIC", "SIC", "JCT", "IC" })
                        if (n.EndsWith(suf)) { n = n.Substring(0, n.Length - suf.Length); break; }
                    int slash = n.IndexOf('/');
                    if (slash > 0) n = n.Substring(0, slash);
                    return n;
                }
            }
            public string Kind
            {
                get
                {
                    if (name.Contains("JCT") && !name.Contains("IC")) return "JCT";
                    if (shuto) return "出入口";
                    if (kind == 2 || name.EndsWith("SIC")) return "スマートIC";
                    return "IC";
                }
            }
        }

        public class Rest
        {
            public string name;
            public int kind;        // 1=SA（給油・休憩） 2=PA（休憩）
            public int dir;         // 1=データの向き（下り） 2=逆向き（上り）
            public float s;
            public string Label { get { return name + (kind == 1 ? "SA" : "PA"); } }
        }
        public readonly List<Rest> Rests = new List<Rest>();

        public string Name;
        public float ScaleH, ScaleV;
        public int N;
        public float[] X, Z, Y, G, U, S;
        public float[] Lanes, Km;
        public bool[] Tunnel, Bridge, Cover, Street;
        public int ShutoN;
        /// <summary>首都高（実寸）の区間の終わり（データの距離）。</summary>
        public float ShutoEnd { get { return ShutoN > 0 ? S[ShutoN - 1] : -1f; } }
        public readonly List<Joint> Joints = new List<Joint>();
        public float[] Offsets;
        public float[][] Lateral;
        public int LateralEvery;
        public HighwayJson Raw;

        public float Length { get { return S[N - 1]; } }

        static readonly Dictionary<string, HighwayRoute> cache = new Dictionary<string, HighwayRoute>();

        public static HighwayRoute Load(string resource)
        {
            HighwayRoute r;
            if (cache.TryGetValue(resource, out r)) return r;
            TextAsset ta = Resources.Load<TextAsset>(resource);
            if (ta == null) return null;
            HighwayJson j = JsonUtility.FromJson<HighwayJson>(ta.text);
            r = new HighwayRoute();
            r.Raw = j;
            r.Name = j.name;
            r.ScaleH = j.scaleH;
            r.ScaleV = j.scaleV;
            int st = j.stride;
            r.N = j.points.Length / st;
            r.X = new float[r.N]; r.Z = new float[r.N]; r.Y = new float[r.N]; r.G = new float[r.N]; r.U = new float[r.N];
            r.S = new float[r.N]; r.Tunnel = new bool[r.N]; r.Bridge = new bool[r.N];
            r.Lanes = new float[r.N]; r.Km = new float[r.N]; r.Cover = new bool[r.N]; r.Street = new bool[r.N];
            r.ShutoN = j.shutoPoints;
            for (int i = 0; i < r.N; i++)
            {
                r.X[i] = j.points[i * st];
                r.Z[i] = j.points[i * st + 1];
                r.Y[i] = j.points[i * st + 2];
                r.G[i] = j.points[i * st + 3];
                r.Tunnel[i] = j.points[i * st + 4] > 0.5f;
                r.Bridge[i] = j.points[i * st + 5] > 0.5f;
                r.U[i] = j.points[i * st + 6];
                r.Lanes[i] = st > 7 ? j.points[i * st + 7] : 3f;
                r.Cover[i] = st > 9 && j.points[i * st + 9] > 0.5f;
                r.Street[i] = st > 10 && j.points[i * st + 10] > 0.5f;
                if (i > 0) r.S[i] = r.S[i - 1] + Mathf.Sqrt((r.X[i] - r.X[i - 1]) * (r.X[i] - r.X[i - 1]) + (r.Z[i] - r.Z[i - 1]) * (r.Z[i] - r.Z[i - 1]));
                r.Km[i] = st > 8 ? j.points[i * st + 8] : r.S[i] * r.ScaleH / 1000f;
            }
            for (int k = 0; k < j.joints.Length; k++)
            {
                if (j.jointKinds[k] == 4) continue;
                Joint jt = new Joint { index = j.joints[k], name = j.jointNames[k], kind = j.jointKinds[k], s = r.S[Mathf.Clamp(j.joints[k], 0, r.N - 1)] };
                jt.sIn1 = jt.sOut1 = jt.sIn2 = jt.sOut2 = jt.s;
                if (j.jointIn1 != null && j.jointIn1.Length == j.joints.Length)
                {
                    Func<int, float> SI = idx => r.S[Mathf.Clamp(idx, 0, r.N - 1)];
                    jt.sIn1 = SI(j.jointIn1[k]); jt.sOut1 = SI(j.jointOut1[k]); jt.sIn2 = SI(j.jointIn2[k]); jt.sOut2 = SI(j.jointOut2[k]);
                    jt.sideIn1 = j.jointIn1Side[k]; jt.sideOut1 = j.jointOut1Side[k]; jt.sideIn2 = j.jointIn2Side[k]; jt.sideOut2 = j.jointOut2Side[k];
                }
                r.Joints.Add(jt);
            }
            r.Joints.Sort((a, b) => a.s.CompareTo(b.s));
            float tokyo = r.ShutoN > 0 ? r.ShutoEnd + 1f : r.JointS("東京");
            foreach (Joint jt in r.Joints) jt.shuto = jt.s < tokyo - 1f && jt.name != "東京";
            if (j.restIndex != null)
                for (int k = 0; k < j.restIndex.Length; k++)
                    r.Rests.Add(new Rest { name = j.restNames[k], kind = j.restKinds[k], dir = j.restDirs[k], s = r.S[Mathf.Clamp(j.restIndex[k], 0, r.N - 1)] });
            r.Offsets = j.offsets;
            r.LateralEvery = j.lateralEvery;
            int no = j.offsets.Length;
            int rows = j.lateral.Length / no;
            r.Lateral = new float[rows][];
            for (int k = 0; k < rows; k++)
            {
                r.Lateral[k] = new float[no];
                Array.Copy(j.lateral, k * no, r.Lateral[k], 0, no);
            }
            cache[resource] = r;
            return r;
        }

        int Seg(float s, out float t)
        {
            int lo = 0, hi = N - 1;
            if (s <= 0f) { t = 0f; return 0; }
            if (s >= S[N - 1]) { t = 1f; return N - 2; }
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (S[mid] <= s) lo = mid; else hi = mid;
            }
            float d = S[lo + 1] - S[lo];
            t = d > 1e-5f ? (s - S[lo]) / d : 0f;
            return lo;
        }

        float Lerp(float[] a, float s)
        {
            float t;
            int i = Seg(s, out t);
            return Mathf.Lerp(a[i], a[i + 1], t);
        }

        /// <summary>中心線の位置。データの端より先は、端の向きのまままっすぐ延ばす。</summary>
        public Vector3 Pos(float s)
        {
            if (s < 0f)
            {
                Vector3 d = new Vector3(X[1] - X[0], 0f, Z[1] - Z[0]).normalized;
                return new Vector3(X[0], Y[0], Z[0]) + d * s;
            }
            if (s > Length)
            {
                Vector3 d = new Vector3(X[N - 1] - X[N - 2], 0f, Z[N - 1] - Z[N - 2]).normalized;
                return new Vector3(X[N - 1], Y[N - 1], Z[N - 1]) + d * (s - Length);
            }
            float t;
            int i = Seg(s, out t);
            return new Vector3(Mathf.Lerp(X[i], X[i + 1], t), Mathf.Lerp(Y[i], Y[i + 1], t), Mathf.Lerp(Z[i], Z[i + 1], t));
        }

        public float Ground(float s) { return Lerp(G, Mathf.Clamp(s, 0f, Length)); }
        public float Urban(float s) { return Lerp(U, Mathf.Clamp(s, 0f, Length)); }
        public bool TunnelAt(float s) { float t; int i = Seg(s, out t); return t < 0.5f ? Tunnel[i] : Tunnel[i + 1]; }
        public bool BridgeAt(float s) { float t; int i = Seg(s, out t); return t < 0.5f ? Bridge[i] : Bridge[i + 1]; }

        /// <summary>中心線から右へ o（m）の地面の高さ。</summary>
        public float LateralGround(float s, float o)
        {
            s = Mathf.Clamp(s, 0f, Length);
            float t;
            int i = Seg(s, out t);
            float rowF = (i + t) / LateralEvery;
            int r0 = Mathf.Clamp(Mathf.FloorToInt(rowF), 0, Lateral.Length - 1);
            int r1 = Mathf.Min(r0 + 1, Lateral.Length - 1);
            float rt = Mathf.Clamp01(rowF - r0);
            return Mathf.Lerp(Across(Lateral[r0], o), Across(Lateral[r1], o), rt);
        }

        float Across(float[] row, float o)
        {
            if (o <= Offsets[0]) return row[0];
            int n = Offsets.Length;
            if (o >= Offsets[n - 1]) return row[n - 1];
            for (int k = 0; k < n - 1; k++)
            {
                if (o <= Offsets[k + 1])
                {
                    float a = Offsets[k], b = Offsets[k + 1];
                    // 道路をまたぐ区間（-30〜30）は両側の平均へ
                    return Mathf.Lerp(row[k], row[k + 1], (o - a) / (b - a));
                }
            }
            return row[n - 1];
        }

        /// <summary>実際の距離（km）。短い距離をその場所の縮尺で換算する（首都高は実寸）。</summary>
        public float RealKm(float ds, float at) { return Mathf.Abs(ds) * ScaleAt(at) / 1000f; }
        /// <summary>データの距離 a〜b の実際の距離（km）。</summary>
        public float RealKmBetween(float a, float b) { return Mathf.Abs(KmAt(b) - KmAt(a)); }
        public float KmAt(float s)
        {
            if (s <= 0f) return Km[0] + s * ScaleAt(0f) / 1000f;
            if (s >= Length) return Km[N - 1] + (s - Length) * ScaleH / 1000f;
            return Lerp(Km, s);
        }
        public bool IsShuto(float s) { return ShutoN > 0 && s < ShutoEnd; }
        public float ScaleAt(float s) { return IsShuto(s) ? 1f : ScaleH; }
        public float LanesAt(float s) { return Lerp(Lanes, Mathf.Clamp(s, 0f, Length)); }
        public bool CoverAt(float s) { if (s < 0f || s > Length) return false; float t; int i = Seg(s, out t); return t < 0.5f ? Cover[i] : Cover[i + 1]; }
        public bool StreetAt(float s) { if (s < 0f || s > Length) return false; float t; int i = Seg(s, out t); return t < 0.5f ? Street[i] : Street[i + 1]; }

        public float JointS(string name)
        {
            foreach (Joint j in Joints) if (j.name == name) return j.s;
            return 0f;
        }
    }

    // =========================================================================
    // 実在の高速道路の区間を組み立てる
    //   入口IC の加速車線から本線に合流 → 実在の線形で本線を走る → 出口IC の減速車線から降りて物流センターへ
    // =========================================================================
    public static class RealHighwayBuilder
    {
        const float MainHalf = 6.9f;
        const float WallLat = 7.2f;
        const float OppInner = 7.5f, OppOuter = 21.3f;
        const float AuxLat = -9.15f, AuxHalf = 2.25f;     // 加速・減速車線（路肩込みで 4.5m。トラックが壁に擦らない幅）
        const float RampOut = 28f;                         // ランプが本線から離れる量
        const float Pre = 560f;                            // 入口IC より手前に作る長さ
        const float Post = 640f;                           // 出口IC より先に作る長さ
        const float ChunkLen = 400f;
        const float TaperLen = 80f;
        // SA・PA の形（中心からの距離）
        const float RestDiverge = 210f;    // 本線から分かれる所・戻る所
        const float RestAux = 80f;         // 減速・加速車線
        const float RestTaper = 40f;
        const float RestHalf = RestDiverge + RestAux + RestTaper;
        const float RestRoad = -52f;       // 構内の通路の中心
        const float RestPark = 150f;       // 駐車場の長さの半分

        public class Result
        {
            public CourseInfo info;
            public GameObject root;
            public HighwayStreamer streamer;
            public float lengthKm;          // 実際の距離（km）
            public float gameLength;        // ゲーム内の道のり（m）
            public readonly List<RestStop> rests = new List<RestStop>();
        }

        public class RestStop
        {
            public string label;
            public bool fuel;
            public float sDiverge;          // 本線から分かれる所（この区間の距離）
            public float sMerge;            // 本線に戻る所
            // 自動運転で立ち寄るときの道順（本線の道順と途中まで同じ。停車点で速度 0）
            public Vector3[] route;
            public float[] speed, resumeSpeed;
        }

        static Font signFont;

        static float SS(float a, float b, float x) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x)); }

        public static Result Build(Transform parent, HighwayRoute R, int fromJ, int toJ, Material mainRoad, Material rampRoad)
        {
            HighwayRoute.Joint A = R.Joints[fromJ], B = R.Joints[toJ];
            float dir = B.s >= A.s ? 1f : -1f;
            // 向き別の入口・出口の位置と、左右（首都高は右側の出入口もある）
            float sIn = A.InS(dir), sOut = B.OutS(dir);
            int sideA = A.InSide(dir) == 0 ? -1 : A.InSide(dir);
            int sideB = B.OutSide(dir) == 0 ? -1 : B.OutSide(dir);
            bool shutoA = R.IsShuto(sIn), shutoB = R.IsShuto(sOut);
            float eLen = shutoA ? 430f : 300f;          // 入口ランプの長さ（首都高は下の道から上がる）
            float d0 = sIn - dir * Mathf.Max(Pre, eLen + 260f);
            float d1 = sOut + dir * Post;
            float total = Mathf.Abs(d1 - d0);

            GameObject rootGo = new GameObject("Highway_" + A.name + "_" + B.name);
            Transform root = rootGo.transform;
            root.SetParent(parent, false);
            HighwayStreamer streamer = rootGo.AddComponent<HighwayStreamer>();
            BuildTimer bt = new BuildTimer("高速の組み立て " + A.Label + " → " + B.Label);

            // ---- 中心線（10m ごとの制御点）----
            List<Vector3> ctrl = new List<Vector3>();
            int nc = Mathf.CeilToInt(total / 10f);
            for (int i = 0; i <= nc; i++) ctrl.Add(R.Pos(d0 + dir * Mathf.Min(i * 10f, total)));
            float[] lc = new float[ctrl.Count];
            for (int i = 1; i < ctrl.Count; i++) lc[i] = lc[i - 1] + Vector3.Distance(ctrl[i - 1], ctrl[i]);
            RoadPath M = new RoadPath(ctrl, 3f);

            // データ上の距離 ↔ この区間の距離
            Func<float, float> Loc = d =>
            {
                float f = Mathf.Clamp((d - d0) * dir / 10f, 0f, ctrl.Count - 1.001f);
                int i = Mathf.FloorToInt(f);
                return Mathf.Lerp(lc[i], lc[i + 1], f - i);
            };
            Func<float, float> Dat = s =>
            {
                int lo = 0, hi = lc.Length - 1;
                if (s <= 0f) return d0;
                if (s >= lc[hi]) return d0 + dir * total;
                while (hi - lo > 1) { int mid = (lo + hi) / 2; if (lc[mid] <= s) lo = mid; else hi = mid; }
                float t = (s - lc[lo]) / Mathf.Max(1e-4f, lc[lo + 1] - lc[lo]);
                return d0 + dir * Mathf.Min((lo + t) * 10f, total);
            };

            float L = M.Length;
            float sA = Loc(sIn), sB = Loc(sOut);
            // 加速・減速車線の長さ（IC どうしが近いときは短くして、重ならないようにする）
            float AccelLen = Mathf.Clamp((sB - sA - 160f) * 0.5f - TaperLen, 80f, 250f);
            float mergeA = sA + AccelLen * 0.25f, mergeB = sA + AccelLen + TaperLen * 0.4f;     // 合流で車線を移る区間
            float exitA = sB - AccelLen - TaperLen + 10f, exitB = sB - AccelLen * 0.55f;       // 出口へ車線を移る区間

            Result res = new Result();
            res.root = rootGo;
            res.lengthKm = R.RealKmBetween(sIn, sOut);
            res.gameLength = sB - sA;

            // ---- マテリアル ----
            Material concrete = Prim.MatTex(MeshGen.ConcreteTexture(3, new Color(0.42f, 0.42f, 0.44f)), Color.white, 0f, 0f, 0.25f);
            Material deck = Prim.MatTex(MeshGen.ConcreteTexture(4, new Color(0.24f, 0.24f, 0.26f)), Color.white, 0f, 0f, 0.2f);
            // トンネルの壁はナトリウム灯に照らされた色に（少し自分で光らせて、壁があると分かるように）
            Material tunnelWall = Prim.MatTex(MeshGen.ConcreteTexture(6, new Color(0.5f, 0.42f, 0.3f)), new Color(1f, 0.8f, 0.55f), 0.18f, 0f, 0.35f);
            Material soundWall = Prim.MatTex(MeshGen.SoundWallTexture(), Color.white, 0f, 0.3f, 0.75f);
            Material reflectorWhite = Prim.Mat(new Color(0.9f, 0.95f, 1f), 3.5f);
            Material reflectorAmber = Prim.Mat(new Color(1f, 0.55f, 0.05f), 3.5f);
            Material glare = Prim.Mat(new Color(0.05f, 0.16f, 0.1f), 0f, 0.1f, 0.4f);
            Material terrain = Prim.Mat(new Color(0.045f, 0.055f, 0.04f), 0f, 0f, 0.12f);
            Material steel = Prim.Mat(new Color(0.32f, 0.34f, 0.36f), 0f, 0.7f, 0.5f);
            Material lampHead = Prim.Mat(new Color(1f, 0.9f, 0.7f), 7f);
            Material sodium = Prim.Mat(new Color(1f, 0.55f, 0.15f), 6f);
            Material signGreen = Prim.Mat(new Color(0.0f, 0.32f, 0.16f), 0.35f, 0f, 0.3f);
            Material signBlue = Prim.Mat(new Color(0.02f, 0.14f, 0.42f), 0.35f, 0f, 0.3f);
            Material[] townLights =
            {
                Prim.Mat(new Color(1f, 0.82f, 0.55f), 5f), Prim.Mat(new Color(0.85f, 0.9f, 1f), 5f), Prim.Mat(new Color(1f, 0.6f, 0.25f), 5f)
            };
            // 首都高用：2車線の路面、下の一般道、建物の窓
            Material road2 = ShutoMats.Road2();
            Material streetMat = ShutoMats.Street();
            Material walkMat = Prim.Mat(new Color(0.26f, 0.26f, 0.27f), 0f, 0f, 0.2f);
            Material[] winMats = ShutoMats.Windows();
            Material roofMat = Prim.Mat(new Color(0.13f, 0.13f, 0.14f), 0f, 0f, 0.15f);
            Material carHead = Prim.Mat(new Color(1f, 0.95f, 0.85f), 4f), carTail = Prim.Mat(new Color(1f, 0.08f, 0.05f), 4f);
            CityKit.SetMaterial("Kit_Concrete", concrete);
            CityKit.SetMaterial("Kit_ConcreteDark", deck);
            CityKit.SetMaterial("Kit_Steel", steel);
            CityKit.SetMaterial("Kit_Lamp", lampHead);
            if (signFont == null)
                signFont = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS Gothic", "Hiragino Sans", "Noto Sans CJK JP" }, 64);

            // ---- 区間の性質 ----
            Func<float, float> roadY = s => M.Point(s, 0f).y;
            Func<float, bool> tunnelAt = s => R.TunnelAt(Dat(s));
            Func<float, bool> bridgeAt = s => R.BridgeAt(Dat(s));
            Func<float, float> urbanAt = s => R.Urban(Dat(s));
            Func<float, float, float> groundAt = (s, o) => R.LateralGround(Dat(s), dir * o);

            // ---- 車線の形（首都高は2車線で路肩がほとんどない。東名は3車線）----
            Func<float, float> w3 = s => Mathf.Clamp01(R.LanesAt(Dat(s)) - 2f);
            Func<float, float> cen = s => -1.3f * (1f - w3(s));
            Func<float, float> half = s => 4.2f + 2.7f * w3(s);
            Func<float, float> leftBase = s => cen(s) - half(s);
            Func<float, float> rightBase = s => cen(s) + half(s);
            Func<float, float> auxL = s => leftBase(s) - AuxHalf;
            Func<float, float> auxR = s => rightBase(s) + AuxHalf;
            Func<int, float, float> auxSide = (side, s) => side < 0 ? auxL(s) : auxR(s);
            Func<float, float> rightLane = s => Mathf.Lerp(CourseBuilder.Lane2, CourseBuilder.Lane3, w3(s));
            Func<float, bool> shutoAt = s => R.IsShuto(Dat(s));

            bt.Mark("中心線・材質・車線の形");
            // ---- この区間で立ち寄れる SA・PA（進む向きの側だけ。間が詰まりすぎる所は間引く）----
            List<float> restS = new List<float>();
            List<HighwayRoute.Rest> restInfo = new List<HighwayRoute.Rest>();
            {
                int wantDir = dir > 0f ? 1 : 2;
                List<KeyValuePair<float, HighwayRoute.Rest>> cand = new List<KeyValuePair<float, HighwayRoute.Rest>>();
                foreach (HighwayRoute.Rest r in R.Rests)
                {
                    if (r.dir != wantDir) continue;
                    float s0 = Loc(r.s);
                    if (s0 - RestHalf < sA + AccelLen + TaperLen + 120f) continue;
                    if (s0 + RestHalf > sB - AccelLen - TaperLen - 160f) continue;
                    cand.Add(new KeyValuePair<float, HighwayRoute.Rest>(s0, r));
                }
                // SA を優先して、重ならないものだけ残す
                cand.Sort((a, b) => a.Value.kind != b.Value.kind ? a.Value.kind.CompareTo(b.Value.kind) : a.Key.CompareTo(b.Key));
                foreach (KeyValuePair<float, HighwayRoute.Rest> c in cand)
                {
                    bool ok = true;
                    foreach (float o in restS) if (Mathf.Abs(o - c.Key) < RestHalf * 2f + 160f) { ok = false; break; }
                    if (!ok) continue;
                    restS.Add(c.Key);
                    restInfo.Add(c.Value);
                }
            }

            // 本線の左端（加速・減速車線の所は広がる）
            // 加速・減速車線で広がる量（0〜1）
            Func<float, bool, bool, float> widen = (s, entry, exit) =>
            {
                float k = 0f;
                if (entry)
                {
                    if (s >= sA && s <= sA + AccelLen) k = 1f;
                    else if (s > sA + AccelLen && s < sA + AccelLen + TaperLen) k = 1f - (s - sA - AccelLen) / TaperLen;
                }
                if (exit)
                {
                    if (s > sB - AccelLen - TaperLen && s < sB - AccelLen) k = Mathf.Max(k, (s - (sB - AccelLen - TaperLen)) / TaperLen);
                    else if (s >= sB - AccelLen && s <= sB) k = 1f;
                }
                return k;
            };
            Func<float, float> leftEdge = s =>
            {
                float b = leftBase(s);
                float full = auxL(s) - AuxHalf;
                float e = Mathf.Lerp(b, full, widen(s, sideA < 0, sideB < 0));
                foreach (float s0 in restS)
                {
                    float d = s0 - RestDiverge, m = s0 + RestDiverge;
                    if (s > d - RestAux - RestTaper && s < d - RestAux) e = Mathf.Min(e, Mathf.Lerp(b, full, (s - (d - RestAux - RestTaper)) / RestTaper));
                    else if (s >= d - RestAux && s <= d) e = full;
                    if (s >= m && s <= m + RestAux) e = full;
                    else if (s > m + RestAux && s < m + RestAux + RestTaper) e = Mathf.Min(e, Mathf.Lerp(full, b, (s - m - RestAux) / RestTaper));
                }
                return e;
            };
            Func<float, float> rightEdge = s => Mathf.Lerp(rightBase(s), auxR(s) + AuxHalf, widen(s, sideA > 0, sideB > 0));
            // 右側の出入口では、反対車線を外へ逃がして、ランプの通る場所を空ける
            const float OppShiftMax = 80f;
            Func<float, float> oppShift = s =>
            {
                float v = 0f;
                if (sideA > 0) v = Mathf.Max(v, SS(sA - eLen - 420f, sA - eLen - 120f, s) * (1f - SS(sA + AccelLen + TaperLen + 60f, sA + AccelLen + TaperLen + 360f, s)));
                if (sideB > 0) v = Mathf.Max(v, SS(sB - AccelLen - TaperLen - 380f, sB - AccelLen - TaperLen - 80f, s) * (1f - SS(sB + 600f, sB + 900f, s)));
                return v * OppShiftMax;
            };
            Func<float, float> oppInner = s => rightBase(s) + 0.6f + oppShift(s);
            Func<float, float> oppOuter = s => oppInner(s) + half(s) * 2f;
            Func<float, bool> medianOpen = s => (sideA > 0 && s > sA - 60f && s < sA) || (sideB > 0 && s > sB && s < sB + 60f);
            Func<float, bool> leftWallOpen = s =>
            {
                if ((sideA < 0 && s > sA - 60f && s < sA) || (sideB < 0 && s > sB && s < sB + 60f)) return true;
                foreach (float s0 in restS)
                {
                    float d = s0 - RestDiverge, m = s0 + RestDiverge;
                    if ((s > d && s < d + 60f) || (s > m - 60f && s < m)) return true;
                }
                return false;
            };
            Func<float, bool> restZone = s => { foreach (float s0 in restS) if (Mathf.Abs(s - s0) < RestHalf + 40f) return true; return false; };
            Func<float, bool> icZone = s => Mathf.Abs(s - sA) < 450f || Mathf.Abs(s - sB) < 560f || restZone(s);
            Func<float, bool> icLeft = s => (sideA < 0 && Mathf.Abs(s - sA) < 450f) || (sideB < 0 && Mathf.Abs(s - sB) < 560f) || restZone(s);

            // トンネルの区間（この区間の距離で）
            List<Vector2> tunnels = new List<Vector2>();
            {
                bool inT = false; float t0 = 0f;
                for (float s = 0f; s <= L; s += 5f)
                {
                    bool t = tunnelAt(s);
                    if (t && !inT) { inT = true; t0 = s; }
                    if (!t && inT) { inT = false; tunnels.Add(new Vector2(t0, s)); }
                }
                if (inT) tunnels.Add(new Vector2(t0, L));
            }
            // 入口・出口の加速・減速車線とランプにはトンネルを掛けない（実際の IC もトンネルの外にある）
            {
                List<Vector2> keepOut = new List<Vector2> { new Vector2(sA - 320f, sA + AccelLen + TaperLen + 60f), new Vector2(sB - AccelLen - TaperLen - 60f, sB + 420f) };
                foreach (float s0 in restS) keepOut.Add(new Vector2(s0 - RestHalf - 20f, s0 + RestHalf + 20f));
                foreach (Vector2 k in keepOut)
                {
                    List<Vector2> next = new List<Vector2>();
                    foreach (Vector2 t in tunnels)
                    {
                        if (t.y <= k.x || t.x >= k.y) { next.Add(t); continue; }
                        if (t.x < k.x - 40f) next.Add(new Vector2(t.x, k.x - 40f));
                        if (t.y > k.y + 40f) next.Add(new Vector2(k.y + 40f, t.y));
                    }
                    tunnels = next;
                }
            }
            Func<float, bool> inTunnel = s => { foreach (Vector2 t in tunnels) if (s >= t.x && s <= t.y) return true; return false; };

            // 地形の高さ（中心線から右へ o）
            Func<float, float, float> terrainY = (s, o) =>
            {
                float ry = roadY(s);
                float g = groundAt(s, o);
                float ao = Mathf.Abs(o);
                if (inTunnel(s)) return ao <= 45f ? Mathf.Max(g, ry + 9f) : Mathf.Max(g, ry + 9f * (1f - SS(45f, 90f, ao)));
                // 首都高の高架の下は、そのまま地面（下に一般道がある）
                if (shutoAt(s) && bridgeAt(s) && g < ry - 3f) return g;
                bool wideLeft = o < 0f && icLeft(s);
                bool restWide = o < 0f && restZone(s);
                bool wideRight = o > 0f && ((sideA > 0 && Mathf.Abs(s - sA) < 450f) || (sideB > 0 && Mathf.Abs(s - sB) < 560f));
                float a = restWide ? 140f : (wideLeft ? 70f : 28f), b = restWide ? 230f : (wideLeft ? 150f : 90f);
                if (wideRight) { a = 70f; b = 150f; }
                float sh = oppShift(s);
                if (o > 0f && sh > 0.5f) { a = Mathf.Max(a, sh + 40f); b = Mathf.Max(b, sh + 120f); }
                float w = SS(a, b, ao);
                if (bridgeAt(s) && g < ry - 4f) w = SS(10f, 28f, ao);
                float y = Mathf.Lerp(ry - 0.6f, g, w);
                if (ao < a) y = Mathf.Min(y, ry - 0.6f);
                return y;
            };

            bt.Mark("SA・PA の準備");
            // =================================================================
            // 入口・出口のランプ
            // =================================================================
            // ランプの横位置（左右どちらにも作れる）
            Func<float, float> eLat = s => auxSide(sideA, s) + sideA * RampOut * SS(0f, 1f, (sA - s) / 220f);
            Func<float, float> xLat = s => auxSide(sideB, s) + sideB * RampOut * SS(0f, 1f, (s - sB) / 220f);
            // 首都高のランプは、分かれ目を過ぎてから下の道へ下りる
            Func<float, float, float> dropAt = (s, lat) => Mathf.Max(0f, roadY(s) - groundAt(s, lat) - 0.2f);
            List<Vector3> ec = new List<Vector3>();
            float eStart = Mathf.Max(0f, sA - eLen);
            for (float s = eStart; s <= sA + 0.01f; s += 10f)
            {
                Vector3 p = M.Point(s, eLat(s));
                if (shutoA) p.y -= dropAt(s, eLat(s)) * SS(sA - 170f, eStart + 70f, s);
                ec.Add(p);
            }
            // 最後の点は必ず合流点ちょうどに（10m 刻みの端数で、ランプの終わりと本線の間に隙間ができていた）
            if ((sA - eStart) % 10f > 0.05f) ec.Add(M.Point(sA, eLat(sA)));
            RoadPath E = new RoadPath(ec, 3f);
            Func<float, float> eMain = es => eStart + es * (sA - eStart) / Mathf.Max(1f, E.Length);
            Func<float, float> eHalf = es => Mathf.Lerp(3.0f, AuxHalf, SS(sA - 140f, sA - 80f, eMain(es)));

            List<Vector3> xc = new List<Vector3>();
            for (float s = sB; s <= sB + 400.01f; s += 10f)
            {
                Vector3 p = M.Point(s, xLat(s));
                if (shutoB) p.y -= dropAt(s, xLat(s)) * SS(sB + 170f, sB + 360f, s);
                xc.Add(p);
            }
            RoadPath X = new RoadPath(xc, 3f);
            Func<float, float> xMain = xs => sB + xs * 400f / Mathf.Max(1f, X.Length);
            Func<float, float> xHalf = xs => Mathf.Lerp(AuxHalf, 3.0f, SS(sB + 80f, sB + 140f, xMain(xs)));

            Vector2[] barrier = MeshGen.BarrierProfile();

            // 分かれ目（ゼブラゾーン）：本線とランプの間も走れる面にしておく（はみ出しても落ちないように）
            {
                Transform t = new GameObject("Gore").transform;
                t.SetParent(root, false);
                Material gore = Prim.Mat(new Color(0.11f, 0.11f, 0.12f), 0f, 0f, 0.3f);
                if (sideA < 0)
                    StripF("GoreIn", t, M, Mathf.Max(0f, sA - 170f), sA, s => eLat(s) + AuxHalf - 0.2f, s => leftBase(s) + 0.05f, s => -0.03f, 20f, gore, true);
                else
                    StripF("GoreIn", t, M, Mathf.Max(0f, sA - 170f), sA, s => rightBase(s) - 0.05f, s => eLat(s) - AuxHalf + 0.2f, s => -0.03f, 20f, gore, true);
                if (sideB < 0)
                    StripF("GoreOut", t, M, sB, Mathf.Min(M.Length, sB + 170f), s => xLat(s) + AuxHalf - 0.2f, s => leftBase(s) + 0.05f, s => -0.03f, 20f, gore, true);
                else
                    StripF("GoreOut", t, M, sB, Mathf.Min(M.Length, sB + 170f), s => rightBase(s) - 0.05f, s => xLat(s) - AuxHalf + 0.2f, s => -0.03f, 20f, gore, true);
            }

            // SA・PA
            for (int ri = 0; ri < restS.Count; ri++)
                BuildRest(root, M, restS[ri], restInfo[ri], res, rampRoad, concrete, steel, lampHead, signGreen, streamer, barrier);

            // 入口ランプ（スタート地点の料金所から）
            {
                Transform t = new GameObject("EntryRamp").transform;
                t.SetParent(root, false);
                StripF("Entry", t, E, 0f, E.Length, es => -eHalf(es), es => eHalf(es), es => 0f, 20f, rampRoad, true);
                ExtrudeF("EntryDeck", t, E, 0f, E.Length, es => 0f, MeshGen.DeckProfile(-3.6f, 3.6f, 1.2f), deck, false, false);
                // 外側の壁は最後まで、本線側の壁は分かれ目まで
                ExtrudeF("EntryWallOut", t, E, 0f, E.Length, es => sideA * (eHalf(es) + 0.3f), barrier, concrete, true, true);
                float eGore = Mathf.Max(1f, (sA - 125f - eStart) * E.Length / Mathf.Max(1f, sA - eStart));
                ExtrudeF("EntryWallIn", t, E, 0f, eGore, es => -sideA * (eHalf(es) + 0.3f), barrier, concrete, true, true);
                EndCap(t, E, 1f, -3.2f, 3.2f, concrete);
                Tollgate(t, E, 6f, A.Place + " 料金所", steel, signGreen);
            }
            // 出口ランプと物流センター
            Vector3 yardCenter;
            {
                Transform t = new GameObject("ExitRamp").transform;
                t.SetParent(root, false);
                StripF("Exit", t, X, 0f, X.Length, xs => -xHalf(xs), xs => xHalf(xs), xs => 0f, 20f, rampRoad, true);
                ExtrudeF("ExitDeck", t, X, 0f, X.Length, xs => 0f, MeshGen.DeckProfile(-3.6f, 3.6f, 1.2f), deck, false, false);
                ExtrudeF("ExitWallOut", t, X, 0f, X.Length - 40f, xs => sideB * (xHalf(xs) + 0.3f), barrier, concrete, true, true);
                float xGore = 125f * X.Length / 400f;
                ExtrudeF("ExitWallIn", t, X, xGore, X.Length - 40f, xs => -sideB * (xHalf(xs) + 0.3f), barrier, concrete, true, true);

                // 物流センター（ランプの突き当たり）
                float ys = X.Length;
                Vector3 endPos, endTan, endRight;
                X.Sample(ys, out endPos, out endTan, out endRight);
                Quaternion rot = Quaternion.LookRotation(endTan, Vector3.up);
                yardCenter = endPos + endTan * 30f;
                Prim.Box("YardPad", t, yardCenter - Vector3.up * 3f, rot, new Vector3(56f, 6f, 76f), Prim.Mat(new Color(0.16f, 0.16f, 0.17f), 0f, 0f, 0.2f), true);
                Prim.Box("Warehouse", t, yardCenter + endTan * 30f - endRight * 6f + Vector3.up * 7f, rot, new Vector3(46f, 14f, 16f), Prim.Mat(new Color(0.55f, 0.57f, 0.6f), 0f, 0.2f, 0.3f), true);
                Prim.Box("Dock", t, yardCenter + endTan * 21.5f - endRight * 6f + Vector3.up * 0.6f, rot, new Vector3(40f, 1.2f, 1.2f), Prim.Mat(new Color(0.9f, 0.75f, 0.1f), 0.4f), false);
                Board(t, yardCenter + endTan * 21.9f - endRight * 6f + Vector3.up * 11f, rot, 22f, 3f, signBlue, new[] { B.Place + "物流センター" }, new[] { 1.6f });
                for (int i = -1; i <= 1; i += 2)
                    LampPost(t, yardCenter + endRight * (i * 24f) + endTan * 4f, rot, steel, lampHead, null);
                // 納品場所（緑の枠）
                GameObject zone = new GameObject("DeliveryZone");
                zone.transform.SetParent(t, false);
                zone.transform.SetPositionAndRotation(yardCenter + endTan * 8f + Vector3.up * 1.5f, rot);   // ランプの終わりから 38m 先
                BoxCollider bc = zone.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.size = new Vector3(8f, 3f, 16f);
                zone.AddComponent<DeliveryZone>();
                Material zoneMat = Prim.Mat(new Color(0.1f, 1f, 0.4f), 2.5f);
                Vector3 zc = yardCenter + endTan * 8f + Vector3.up * 0.03f;
                Prim.Box("ZoneLine", t, zc + endRight * 4f, rot, new Vector3(0.25f, 0.04f, 16f), zoneMat);
                Prim.Box("ZoneLine", t, zc - endRight * 4f, rot, new Vector3(0.25f, 0.04f, 16f), zoneMat);
                Prim.Box("ZoneLine", t, zc + endTan * 8f, rot, new Vector3(8f, 0.04f, 0.25f), zoneMat);
                Prim.Box("ZoneLine", t, zc - endTan * 8f, rot, new Vector3(8f, 0.04f, 0.25f), zoneMat);
            }

            bt.Mark("入口・出口のランプ");
            // =================================================================
            // 本線（400m ごとのかたまりに分け、近くだけ表示する）
            // =================================================================
            res.streamer = streamer;
            System.Random rng = new System.Random(Mathf.Abs((A.name + B.name).GetHashCode()));
            BuildingGen.Palette pal = BuildingGen.MakePalette();
            float realKm0 = R.JointS("東京");

            // 大橋JCT のループ（道路にかからない位置に置く）
            Vector3 ohashi = Vector3.zero;
            bool hasOhashi = false;
            if (R.Raw.landmarkNames != null)
                for (int k = 0; k < R.Raw.landmarkNames.Length; k++)
                {
                    if (R.Raw.landmarkNames[k] != "大橋JCT") continue;
                    Vector3 p = new Vector3(R.Raw.landmarkX[k], 0f, R.Raw.landmarkZ[k]);
                    float bs = NearestS(M, p);
                    if (Vector3.Distance(M.Point(bs, 0f), new Vector3(p.x, M.Point(bs, 0f).y, p.z)) > 1500f) break;
                    Vector3 pos, tan, rgt;
                    M.Sample(bs, out pos, out tan, out rgt);
                    float lat = Vector3.Dot(p - pos, rgt);
                    // 道の左側（反対車線の外）に寄せる
                    float clear = Mathf.Abs(bs - sA) < 600f || Mathf.Abs(bs - sB) < 800f ? 150f : 82f;   // ランプや物流センターの近くは、もっと離す
                    float want = lat < 0f ? Mathf.Min(lat, leftEdge(bs) - clear) : Mathf.Max(lat, oppOuter(bs) + clear);
                    p = pos + rgt * want;
                    p.y = groundAt(bs, want);
                    ohashi = p;
                    hasOhashi = true;
                    float yaw = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg;
                    OhashiLoop(root, p, yaw, concrete, steel);
                }

            // 沿道の実在の建物（PLATEAU）。道路・ランプ・物流センターにかかる建物は置かない
            ShutoBuildingSet shutoBld = null;
            if (R.ShutoN > 0)
            {
                Func<float, float, float, bool> blocked = (s, lat, rad) =>
                {
                    float lo = leftEdge(s) - 5f, hi = oppOuter(s) + 5f;
                    if (R.StreetAt(Dat(s)))
                    {
                        float mid = (rightEdge(s) + oppInner(s)) * 0.5f;
                        lo = Mathf.Min(lo, mid - 22f); hi = Mathf.Max(hi, mid + 22f);
                    }
                    if (lat + rad > lo && lat - rad < hi) return true;
                    if (s > eStart - 120f && s < sA + 20f)
                    {
                        float e = eLat(Mathf.Max(s, eStart));
                        if (lat + rad > Mathf.Min(0f, e - 16f) && lat - rad < Mathf.Max(0f, e + 16f)) return true;
                    }
                    if (s > sB - 20f && s < sB + 540f)
                    {
                        float x = xLat(Mathf.Min(s, sB + 400f));
                        if (lat + rad > Mathf.Min(0f, x - 48f) && lat - rad < Mathf.Max(0f, x + 48f)) return true;
                    }
                    return false;
                };
                shutoBld = ShutoBuildingSet.Create(R, M, Loc, dir, L, groundAt, blocked, hasOhashi ? ohashi : new Vector3(1e9f, 0f, 1e9f));
                if (shutoBld != null) shutoBld.BuildSkyline(root);
            }

            bt.Mark("本線の準備・首都高のビルと街並み");
            // 路面の幅が急に変わる所（ランプの合流点など）には頂点を必ず置く（斜めの隙間ができないように）
            StripBreaks.Clear();
            StripBreaks.Add(sA - 0.05f); StripBreaks.Add(sA);
            StripBreaks.Add(sB); StripBreaks.Add(sB + 0.05f);
            foreach (float r0 in restS)
            {
                float d = r0 - RestDiverge, m = r0 + RestDiverge;
                StripBreaks.Add(d); StripBreaks.Add(d + 0.05f);
                StripBreaks.Add(m - 0.05f); StripBreaks.Add(m);
            }
            // 加速・減速車線（本線の白線が引き伸ばされてずれないよう、本線とは別の路面にする）
            List<Vector2> auxRangesL = new List<Vector2>(), auxRangesR = new List<Vector2>();
            {
                Vector2 entry = new Vector2(sA, sA + AccelLen + TaperLen), exit = new Vector2(sB - AccelLen - TaperLen, sB);
                (sideA < 0 ? auxRangesL : auxRangesR).Add(entry);
                (sideB < 0 ? auxRangesL : auxRangesR).Add(exit);
                foreach (float r0 in restS)
                {
                    float d = r0 - RestDiverge, m = r0 + RestDiverge;
                    auxRangesL.Add(new Vector2(d - RestAux - RestTaper, d));
                    auxRangesL.Add(new Vector2(m, m + RestAux + RestTaper));
                }
            }
            for (float c0 = 0f; c0 < L; c0 += ChunkLen)
            {
                float c1 = Mathf.Min(L, c0 + ChunkLen);
                Transform ch = new GameObject("Chunk_" + Mathf.RoundToInt(c0)).transform;
                ch.SetParent(root, false);
                streamer.AddChunk(ch.gameObject, c0, c1);

                // 路面（首都高の2車線と東名の3車線で、白線の違う路面にする）
                foreach (Vector2 seg in Runs(c0, c1, s => w3(s) < 0.5f))
                {
                    StripF("Mainline2", ch, M, seg.x, seg.y, leftBase, rightBase, s => 0f, 20f, road2, true);
                    StripF("Opposite2", ch, M, seg.x, seg.y, oppInner, oppOuter, s => 0f, 20f, road2, false);
                }
                foreach (Vector2 seg in Runs(c0, c1, s => w3(s) >= 0.5f))
                {
                    StripF("Mainline", ch, M, seg.x, seg.y, leftBase, rightBase, s => 0f, 20f, mainRoad, true);
                    StripF("Opposite", ch, M, seg.x, seg.y, oppInner, oppOuter, s => 0f, 20f, mainRoad, false);
                }
                foreach (Vector2 r in auxRangesL)
                {
                    float a = Mathf.Max(c0, r.x), b = Mathf.Min(c1, r.y);
                    if (b - a > 0.3f) StripF("AuxLaneL", ch, M, a, b, leftEdge, leftBase, s => 0f, 20f, rampRoad, true);
                }
                foreach (Vector2 r in auxRangesR)
                {
                    float a = Mathf.Max(c0, r.x), b = Mathf.Min(c1, r.y);
                    if (b - a > 0.3f) StripF("AuxLaneR", ch, M, a, b, rightBase, rightEdge, s => 0f, 20f, rampRoad, true);
                }
                // 路面の下の床版（本線と反対車線）
                {
                    float hm = 0f;
                    for (float s = c0; s <= c1; s += 50f) hm = Mathf.Max(hm, half(s));
                    Vector2[] dp = MeshGen.DeckProfile(-hm - 0.8f, hm + 0.8f, 1.8f);
                    ExtrudeF("MainDeck", ch, M, c0, c1, cen, dp, deck, false, false, -0.02f, 6f);
                    ExtrudeF("OppDeck", ch, M, c0, c1, s => oppInner(s) + half(s), dp, deck, false, false, -0.02f, 6f);
                }

                // 左の壁（入口・出口の分かれ目だけ開ける）
                foreach (Vector2 seg in Runs(c0, c1, s => !leftWallOpen(s)))
                    ExtrudeF("WallL", ch, M, seg.x, seg.y, s => leftEdge(s) - 0.3f, barrier, concrete, true, true);
                foreach (Vector2 seg in Runs(c0, c1, s => !medianOpen(s)))
                {
                    ExtrudeF("Median", ch, M, seg.x, seg.y, s => rightEdge(s) + 0.3f, barrier, concrete, true, true);
                    if (!shutoAt(seg.x)) ExtrudeF("Glare", ch, M, seg.x, seg.y, s => rightEdge(s) + 0.3f, MeshGen.PlateProfile(1.0f, 1.75f), glare, false, false);
                }
                foreach (Vector2 seg in Runs(c0, c1, s => oppShift(s) > 1.5f))
                    ExtrudeF("WallOppIn", ch, M, seg.x, seg.y, s => oppInner(s) - 0.3f, barrier, concrete, false, false);
                ExtrudeF("WallOpp", ch, M, c0, c1, s => oppOuter(s) + 0.3f, barrier, concrete, false, false);

                // 遮音壁（街の中。首都高は街が見えるように低い壁だけ）
                foreach (Vector2 seg in Runs(c0, c1, s => urbanAt(s) > 0.6f && !icZone(s) && !inTunnel(s) && !shutoAt(s)))
                {
                    ExtrudeF("SoundWall", ch, M, seg.x, seg.y, s => leftBase(s) - 0.3f, MeshGen.PlateProfile(1.0f, 4.2f, 0.6f), soundWall, false, false);
                    ExtrudeF("SoundWall", ch, M, seg.x, seg.y, s => oppOuter(s) + 0.3f, MeshGen.PlateProfile(1.0f, 4.2f, -0.6f), soundWall, false, false);
                }
                foreach (Vector2 seg in Runs(c0, c1, s => shutoAt(s) && !leftWallOpen(s) && !icZone(s)))
                    ExtrudeF("ShutoWall", ch, M, seg.x, seg.y, s => leftEdge(s) - 0.3f, MeshGen.PlateProfile(1.0f, 2.0f, 0.1f), soundWall, false, false);

                // 首都高：下を走る一般道（国道246号・六本木通り）
                foreach (Vector2 seg in Runs(c0, c1, s => shutoAt(s) && R.StreetAt(Dat(s)) && bridgeAt(s) && oppShift(s) < 0.5f))
                    BuildStreetBelow(ch, M, seg.x, seg.y, s => (rightEdge(s) + oppInner(s)) * 0.5f, roadY, groundAt, streetMat, walkMat, steel, lampHead, carHead, carTail, streamer, rng);
                // 首都高：建物の下をくぐる所
                foreach (Vector2 seg in Runs(c0, c1, s => R.CoverAt(Dat(s))))
                    BuildCover(ch, M, seg.x, seg.y, s => leftEdge(s) - 1.5f, s => oppOuter(s) + 1.5f, winMats[0], concrete, streamer);
                // 首都高：沿道の建物（PLATEAU）
                if (shutoBld != null) shutoBld.BuildChunk(ch, c0, c1);

                // 視線誘導標
                List<MeshGen.PathBox> left = new List<MeshGen.PathBox>(), median = new List<MeshGen.PathBox>();
                Vector3 dsz = new Vector3(0.1f, 0.16f, 0.06f);
                for (float s = Mathf.Ceil(c0 / 10f) * 10f + 5f; s < c1; s += 10f)
                {
                    if (!leftWallOpen(s)) left.Add(new MeshGen.PathBox(s, leftEdge(s) - 0.2f, 1.0f, dsz));
                    if (!medianOpen(s)) median.Add(new MeshGen.PathBox(s, rightEdge(s) + 0.2f, 1.0f, dsz));
                }
                MeshGen.BoxesAlong("Delineators", ch, M, left, reflectorWhite);
                MeshGen.BoxesAlong("Delineators", ch, M, median, reflectorAmber);

                // 照明（街の中・IC の前後）
                for (float s = Mathf.Ceil(c0 / 45f) * 45f; s < c1; s += 45f)
                {
                    if (inTunnel(s)) continue;
                    bool want = urbanAt(s) > 0.42f || icZone(s);
                    if (!want) foreach (HighwayRoute.Joint j in R.Joints) if (Mathf.Abs(Loc(j.s) - s) < 320f) { want = true; break; }
                    if (!want) continue;
                    Quaternion rot = M.Rotation(s);
                    Vector3 basePos = M.Point(s, rightEdge(s) + 0.3f, 0f);
                    if (CityKit.Ready) CityKit.Place("KitLampDouble", ch, basePos, rot, Vector3.one);
                    else
                    {
                        Prim.Box("LampPole", ch, basePos + Vector3.up * 5.5f, rot, new Vector3(0.22f, 11f, 0.22f), steel);
                        Prim.Box("LampArm", ch, basePos + Vector3.up * 11f, rot, new Vector3(7.4f, 0.14f, 0.14f), steel);
                        Prim.Box("LampHead", ch, basePos + rot * new Vector3(-3.6f, 10.9f, 0f), rot, new Vector3(1.1f, 0.16f, 0.45f), lampHead);
                        Prim.Box("LampHead", ch, basePos + rot * new Vector3(3.6f, 10.9f, 0f), rot, new Vector3(1.1f, 0.16f, 0.45f), lampHead);
                    }
                    streamer.AddLamp(basePos + rot * new Vector3(-3.4f, 10.7f, 0f), new Color(1f, 0.87f, 0.66f));
                }

                // トンネル
                foreach (Vector2 tn in tunnels)
                {
                    float t0 = Mathf.Max(c0, tn.x), t1 = Mathf.Min(c1, tn.y);
                    if (shutoAt((t0 + t1) * 0.5f)) continue;
                    if (t1 <= t0) continue;
                    Vector2[] bore = { new Vector2(7.6f, 0f), new Vector2(7.6f, 4.6f), new Vector2(6.0f, 6.8f), new Vector2(3.0f, 7.8f), new Vector2(-0.2f, 8.1f), new Vector2(-3.6f, 7.8f), new Vector2(-6.6f, 6.8f), new Vector2(-8.2f, 4.6f), new Vector2(-8.2f, 0f) };
                    ExtrudeF("Tunnel", ch, M, t0, t1, s => 0f, bore, tunnelWall, true, false);
                    ExtrudeF("TunnelOpp", ch, M, t0, t1, s => 15.2f, Mirror(bore, 0f), tunnelWall, false, false);
                    StripF("TunnelCap", ch, M, t0, t1, s => -10.4f, s => 23.6f, s => Mathf.Max(9f, groundAt(s, 0f) - roadY(s)), 20f, terrain, false);
                    List<MeshGen.PathBox> tl = new List<MeshGen.PathBox>();
                    for (float s = Mathf.Ceil(t0 / 6f) * 6f; s < t1; s += 6f)
                    {
                        tl.Add(new MeshGen.PathBox(s, -5.4f, 6.55f, new Vector3(0.35f, 0.12f, 1.6f)));
                        tl.Add(new MeshGen.PathBox(s, 5.0f, 6.75f, new Vector3(0.35f, 0.12f, 1.6f)));
                        tl.Add(new MeshGen.PathBox(s, 20.6f, 6.55f, new Vector3(0.35f, 0.12f, 1.6f)));
                    }
                    MeshGen.BoxesAlong("TunnelLights", ch, M, tl, sodium);
                    for (float s = Mathf.Ceil(t0 / 36f) * 36f; s < t1; s += 36f)
                        streamer.AddLamp(M.Point(s, -1.5f, 6.4f), new Color(1f, 0.6f, 0.25f));
                    if (tn.x >= c0 && tn.x < c1) Portal(ch, M, tn.x, concrete);
                    if (tn.y > c0 && tn.y <= c1) Portal(ch, M, tn.y, concrete);
                }

                // 橋脚
                for (float s = Mathf.Ceil(c0 / 32f) * 32f; s < c1; s += 32f)
                {
                    if (!bridgeAt(s) || inTunnel(s)) continue;
                    float ry = roadY(s);
                    if (shutoAt(s) && oppShift(s) < 0.5f)
                    {
                        // 首都高らしい T 字の橋脚（一本足の上に梁）
                        float mid = (rightEdge(s) + oppInner(s)) * 0.5f;
                        Vector3 top = M.Point(s, mid, -1.8f);
                        float gg = groundAt(s, mid) - 0.5f;
                        float hh = top.y - 1.4f - gg;
                        if (hh > 1f)
                        {
                            if (CityKit.Ready)
                            {
                                // Blender の部品：面取りした柱と、両端が細くなる梁
                                CityKit.Place("KitPierColumn", ch, new Vector3(top.x, gg, top.z), M.Rotation(s), new Vector3(1f, top.y - 1.6f - gg, 1f));
                                CityKit.Place("KitPierCap", ch, top + Vector3.up * 0.1f, M.Rotation(s), new Vector3(half(s) * 4f + 1.6f, 1f, 1f));
                            }
                            else
                            {
                                Prim.Box("PierT", ch, new Vector3(top.x, gg + hh * 0.5f, top.z), M.Rotation(s), new Vector3(3.2f, hh, 2.6f), deck);
                                Prim.Box("PierBeam", ch, top + Vector3.down * 0.7f, M.Rotation(s), new Vector3(half(s) * 4f + 1.6f, 1.6f, 2.4f), deck);
                            }
                        }
                        continue;
                    }
                    for (int side = 0; side < 2; side++)
                    {
                        float lat = side == 0 ? cen(s) : oppInner(s) + half(s);
                        Vector3 top = M.Point(s, lat, -1.8f);
                        float g = Mathf.Min(groundAt(s, lat), ry - 2f) - 1f;
                        float h = top.y - g;
                        if (h < 1f) continue;
                        if (CityKit.Ready) CityKit.Place("KitPier", ch, new Vector3(top.x, g, top.z), M.Rotation(s), new Vector3(1f, h, 1f));
                        else Prim.Box("Pier", ch, new Vector3(top.x, g + h * 0.5f, top.z), M.Rotation(s), new Vector3(2.4f, h, 2.4f), deck);
                    }
                }

                // 地形
                BuildTerrain(ch, M, c0, c1, terrainY, (shutoAt(c0) || shutoAt((c0 + c1) * 0.5f) || shutoAt(c1) || shutoAt(c0 + 400f)) ? ShutoMats.CityGround(Mathf.FloorToInt(c0 / 400f)) : (TimeOfDay.IsDay ? ShutoMats.Grass() : terrain),
                    s => shutoAt(s) && bridgeAt(s) && groundAt(s, 6f) < roadY(s) - 3f);

                // 首都高の高架の脇：電柱と電線（建物を置かない帯の中。ランプ・分岐の近くは置かない）
                if (CityKit.Ready)
                {
                    List<Vector3> wv = new List<Vector3>();
                    List<int> wt = new List<int>();
                    for (int side = 0; side < 2; side++)
                    {
                        Vector3 prev = Vector3.zero;
                        bool hasPrev = false;
                        for (float s = Mathf.Ceil(c0 / 34f) * 34f + side * 17f; s < c1; s += 34f)
                        {
                            bool ok = shutoAt(s) && bridgeAt(s) && !inTunnel(s) && !R.CoverAt(Dat(s)) && !icZone(s)
                                      && !(s > eStart - 160f && s < sA + 60f) && !(s > sB - 60f && s < sB + 560f)
                                      && roadY(s) - groundAt(s, 0f) > 7f;
                            if (ok) foreach (HighwayRoute.Joint j in R.Joints) if (Mathf.Abs(Loc(j.s) - s) < 260f) { ok = false; break; }
                            if (!ok) { hasPrev = false; continue; }
                            float lat = side == 0 ? leftEdge(s) - 3.2f : oppOuter(s) + 3.2f;
                            Vector3 p = M.Point(s, lat, 0f);
                            p.y = terrainY(s, lat);
                            Quaternion rot = M.Rotation(s);
                            CityKit.Place("KitDenchu", ch, p, rot, Vector3.one);
                            if (hasPrev && Vector3.Distance(prev, p) < 45f) CityKit.Wires(ch, prev, p, rot * Vector3.right, null, wv, wt);
                            prev = p; hasPrev = true;
                            // 電柱の間に街路樹
                            float ts = s + 17f;
                            if (ts < c1 && ((int)(s / 34f)) % 2 == 0)
                            {
                                float tl = side == 0 ? leftEdge(ts) - 3.4f : oppOuter(ts) + 3.4f;
                                Vector3 tp = M.Point(ts, tl, 0f);
                                tp.y = terrainY(ts, tl);
                                CityKit.Place("KitTree", ch, tp, M.Rotation(ts) * Quaternion.Euler(0f, (ts * 53f) % 360f, 0f), Vector3.one * (0.8f + ((ts * 7f) % 5f) / 12f));
                            }
                        }
                    }
                    if (wv.Count > 0)
                    {
                        Mesh wm = new Mesh();
                        wm.name = "Wires";
                        if (wv.Count > 65000) wm.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                        wm.SetVertices(wv);
                        wm.SetTriangles(wt, 0);
                        wm.RecalculateNormals();
                        wm.RecalculateBounds();
                        GameObject wg = Make("Wires", ch, wm, Prim.Mat(new Color(0.05f, 0.05f, 0.055f), 0f, 0f, 0.3f), false);
                        wg.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }

                // 街明かり・建物
                List<Vector3> dots = new List<Vector3>();
                for (float s = c0; s < c1; s += 25f)
                {
                    if (shutoAt(s) && shutoBld != null) continue;   // 首都高は実在の建物を置く
                    float u = urbanAt(s);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int n = Mathf.RoundToInt(u * 9f + (float)rng.NextDouble() * 1.6f);
                        for (int k = 0; k < n; k++)
                        {
                            float ss = s + (float)rng.NextDouble() * 25f;
                            float o = side * (48f + (float)rng.NextDouble() * 280f);
                            if (side < 0 && icZone(ss) && o > -150f) continue;
                            if (side > 0) o += 15f;
                            Vector3 p = M.Point(ss, o);
                            p.y = terrainY(ss, o) + 0.35f;
                            dots.Add(p);
                        }
                    }
                    // 道路沿いのビル
                    if (u > 0.5f && rng.NextDouble() < (u - 0.3f))
                    {
                        int side = rng.NextDouble() < 0.5 ? -1 : 1;
                        if (side < 0 && icZone(s)) side = 1;
                        float o = side < 0 ? -(46f + (float)rng.NextDouble() * 50f) : 38f + (float)rng.NextDouble() * 60f;
                        Vector3 pos, tan, right;
                        M.Sample(s, out pos, out tan, out right);
                        if (!inTunnel(s))
                        {
                            Vector3 p = pos + right * o;
                            p.y = terrainY(s, o) - 0.4f;
                            float yaw = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg;
                            float w = 12f + (float)rng.NextDouble() * 10f, d = 12f + (float)rng.NextDouble() * 10f;
                            float h = 10f + (float)rng.NextDouble() * 22f + u * 18f;
                            BuildingGen.Build(ch, p, yaw + (float)(rng.NextDouble() - 0.5) * 8f, w, d, h, side < 0 ? 1 : -1, false, rng, pal);
                        }
                    }
                }
                Dots(ch, dots, townLights, rng);

                // キロポスト（実際の距離。東京IC から）
                for (float s = Mathf.Ceil(c0 / 100f) * 100f; s < c1; s += 100f)
                {
                    if (leftWallOpen(s) || s < sA || s > sB) continue;
                    bool sh = shutoAt(s);
                    if (!sh && Dat(s) < realKm0) continue;
                    if (sh && Mathf.RoundToInt(s) % 200 != 0) continue;
                    // 首都高は谷町からの距離、東名は東京IC からの距離
                    float km = sh ? R.KmAt(Dat(s)) : R.KmAt(Dat(s)) - R.KmAt(realKm0);
                    Quaternion rot = M.Rotation(s);
                    Vector3 p = M.Point(s, leftEdge(s) - 0.45f, 1.45f);
                    Board(ch, p, rot, 0.7f, 0.42f, signGreen, new[] { km.ToString("F1") }, new[] { 0.22f });
                }
            }

            bt.Mark("本線のかたまり " + Mathf.CeilToInt(L / ChunkLen) + " 個（路面・地面・壁など）");
            // =================================================================
            // 標識（実在の IC・JCT の名前）
            // =================================================================
            List<HighwayRoute.Joint> ahead = new List<HighwayRoute.Joint>();
            foreach (HighwayRoute.Joint j in R.Joints)
            {
                if (j == A) continue;
                if ((j.s - sIn) * dir <= 0f && j != B) continue;
                if ((j.s - sOut) * dir > 0f) continue;
                ahead.Add(j);
            }
            ahead.Sort((a, b) => Loc(a.s).CompareTo(Loc(b.s)));
            string exitWord = sideB < 0 ? "左" : "右";
            foreach (HighwayRoute.Joint j in ahead)
            {
                bool isGoal = j == B;
                bool jct = j.Kind == "JCT";
                if (!jct && !j.CanExit(dir)) continue;       // この向きに出口がない出入口は案内しない
                float js = jct ? Loc(j.s) : Loc(j.OutS(dir));
                float gs = js - 160f;
                Transform ch = streamer.ChunkAt(gs);
                if (ch == null || gs < sA + 40f) continue;
                if (j.shuto || jct && R.IsShuto(j.s))
                {
                    // 首都高の標識：路線番号のマークと、出入口番号
                    if (jct)
                        Gantry(ch, M, gs, steel, signGreen, new[] { j.name == "大橋JCT" ? "新宿・品川" : "都心環状線", j.Place + " JCT" }, new[] { 1.05f, 0.6f },
                            leftEdge(gs), rightEdge(gs) + 0.4f, j.name == "大橋JCT" ? "C2" : "C1");
                    else
                    {
                        string no = ShutoExitNo(j.name, dir);
                        int side = j.OutSide(dir);
                        Gantry(ch, M, gs, steel, isGoal ? signBlue : signGreen,
                            new[] { j.Place, "出口" + (no.Length > 0 ? " " + no : "") + "　" + (side < 0 ? "←左" : "右→") }, new[] { 1.15f, 0.6f },
                            leftEdge(gs), rightEdge(gs) + 0.4f, "3");
                    }
                }
                else if (jct)
                    Gantry(ch, M, gs, steel, signGreen, new[] { j.Place + " JCT", Mathf.RoundToInt(R.RealKm(160f, j.s)) + "km" }, new[] { 1.05f, 0.6f }, leftEdge(gs), rightEdge(gs) + 0.4f, null);
                else
                    Gantry(ch, M, gs, steel, isGoal ? signBlue : signGreen,
                        new[] { j.Place, j.Kind + "　出口 " + Mathf.RoundToInt(R.RealKm(160f, j.s)) + "km" }, new[] { 1.15f, 0.55f }, leftEdge(gs), rightEdge(gs) + 0.4f, null);
            }
            // 出口の予告と分かれ目
            {
                Transform ch = sB - 420f > mergeB + 60f ? streamer.ChunkAt(sB - 420f) : null;
                string dist = shutoB ? "400m" : Mathf.RoundToInt(R.RealKm(420f, sOut)) + "km";
                if (ch != null) Gantry(ch, M, sB - 420f, steel, signBlue, new[] { B.Place, "出口 " + dist + "　" + exitWord + "車線へ" }, new[] { 1.15f, 0.55f },
                    leftEdge(sB - 420f), rightEdge(sB - 420f) + 0.4f, shutoB ? "3" : null);
                ch = streamer.ChunkAt(sB + 80f);
                float gl = sideB < 0 ? leftBase(sB + 80f) - 2.7f : rightBase(sB + 80f) + 2.7f;
                if (ch != null) RoadsideBoard(ch, M, sB + 80f, gl, 0.9f, steel, signGreen, new[] { "出口", B.Place }, new[] { 0.32f, 0.4f }, 1.6f, 1.1f);
            }
            // 次の IC の案内（入口の先）
            {
                List<string> lines = new List<string>();
                List<float> sizes = new List<float>();
                int count = 0;
                foreach (HighwayRoute.Joint j in ahead)
                {
                    if (j.Kind == "JCT" && j != B) continue;
                    if (j != B && !j.CanExit(dir)) continue;
                    float km = R.RealKmBetween(sIn, j.OutS(dir));
                    lines.Add(j.Place + "　" + (km < 9.5f ? km.ToString("F1") : Mathf.RoundToInt(km).ToString()) + "km");
                    sizes.Add(0.6f);
                    if (++count >= 3 && j != B) break;
                }
                if (lines.Count > 0 && !lines[lines.Count - 1].StartsWith(B.Place))
                {
                    lines.Add(B.Place + "　" + (res.lengthKm < 9.5f ? res.lengthKm.ToString("F1") : Mathf.RoundToInt(res.lengthKm).ToString()) + "km");
                    sizes.Add(0.6f);
                }
                float bs = Mathf.Min(sA + 420f, (mergeB + exitA) * 0.5f);
                Transform ch = lines.Count > 0 && bs > mergeB + 20f && bs < exitA - 60f && !restZone(bs) ? streamer.ChunkAt(bs) : null;
                if (ch != null) RoadsideBoard(ch, M, bs, leftBase(bs) - 2.9f, 2.4f, steel, signGreen, lines.ToArray(), sizes.ToArray(), 5.2f, 0.9f + lines.Count * 0.75f);
            }

            bt.Mark("標識など");
            // 遠景の山なみ
            BuildFarTerrain(root, R, M);
            BuildLandmarks(root, R, M, groundAt);

            bt.Mark("遠景の山・名所");
            // =================================================================
            // 道順・ライバル・案内
            // =================================================================
            CourseInfo info = new CourseInfo();
            res.info = info;
            List<Vector3> route = new List<Vector3>();
            List<float> speed = new List<float>();
            float eFrom = 34f;
            AddRoute(route, speed, E, eFrom, E.Length - 2f, es => 0f, es => 17f);
            Func<float, float> playerLane = s =>
            {
                // 右側の出入口では、右の車線から合流・右の車線から出る
                float inLane = sideA < 0 ? CourseBuilder.Lane1 : rightLane(s);
                float outLane = sideB < 0 ? CourseBuilder.Lane1 : rightLane(s);
                float r0 = Mathf.Max(mergeB + 40f, exitA - 450f), r1 = Mathf.Max(r0 + 60f, exitA - 250f);
                float cruise = Mathf.Lerp(inLane, outLane, SS(r0, r1, s));
                if (sideA == sideB) cruise = inLane;
                if (s < mergeA) return auxSide(sideA, s);
                if (s < mergeB) return Mathf.Lerp(auxSide(sideA, s), cruise, SS(mergeA, mergeB, s));
                if (s < exitA) return cruise;
                if (s < exitB) return Mathf.Lerp(cruise, auxSide(sideB, s), SS(exitA, exitB, s));
                return auxSide(sideB, s);
            };
            int mainFrom = route.Count;
            AddRoute(route, speed, M, sA, sB, playerLane, s => Mathf.Min(s > exitA ? 17f : (s < mergeB ? 20f : 24f), shutoAt(s) ? 16.7f : 99f));   // 首都高は 60km/h
            int mainTo = route.Count;
            Func<float, int> mainIndexAt = sq => mainFrom + Mathf.Clamp(Mathf.RoundToInt((sq - sA) / Mathf.Max(1f, sB - sA) * (mainTo - mainFrom - 1)), 0, mainTo - mainFrom - 1);
            AddRoute(route, speed, X, 3f, X.Length, xs => 0f, xs => xs > X.Length - 60f ? 5f : 12f);
            // 物流センターの中の納品場所まで
            {
                Vector3 endPos, endTan, endRight;
                X.Sample(X.Length, out endPos, out endTan, out endRight);
                for (int k = 1; k <= 8; k++) { route.Add(endPos + endTan * (k * 5f)); speed.Add(k < 6 ? 6f : 2.5f); }
            }
            info.route = route.ToArray();
            info.routeSpeed = speed.ToArray();
            info.routeDist = new float[info.route.Length];
            for (int i = 1; i < info.route.Length; i++) info.routeDist[i] = info.routeDist[i - 1] + Vector3.Distance(info.route[i - 1], info.route[i]);
            // SA・PA に寄る道順（自動運転用）
            for (int ri = 0; ri < restS.Count; ri++)
            {
                float s0 = restS[ri];
                bool sa = restInfo[ri].kind == 1;
                float d = s0 - RestDiverge, m = s0 + RestDiverge;
                float stopS = sa ? s0 + 62f : s0 - 30f, stopLat = sa ? -95f : -90f;
                Func<float, float> lat = sq =>
                {
                    if (sq < d - 40f) return Mathf.Lerp(CourseBuilder.Lane1, auxL(sq), SS(d - 140f, d - 40f, sq));
                    if (sq < stopS) return Mathf.Lerp(RestLane(sq, s0), stopLat, SS(stopS - 70f, stopS - 8f, sq));
                    if (sq < m) return Mathf.Lerp(stopLat, RestLane(sq, s0), SS(stopS + 4f, stopS + 36f, sq));
                    return Mathf.Lerp(auxL(sq), CourseBuilder.Lane1, SS(m + 20f, m + 160f, sq));
                };
                int iFrom = mainIndexAt(d - 160f), iBack = mainIndexAt(m + 170f);
                List<Vector3> rr2 = new List<Vector3>();
                List<float> sp2 = new List<float>();
                for (int i = 0; i < iFrom; i++) { rr2.Add(info.route[i]); sp2.Add(info.routeSpeed[i]); }
                int stopIdx = -1;
                for (float sq = d - 155f; sq < m + 165f; sq += 5f)
                {
                    rr2.Add(M.Point(sq, lat(sq)));
                    float v = 22f;
                    if (sq > d - 40f && sq < m) v = 13f;
                    if (Mathf.Abs(sq - stopS) < 30f) v = 5f;
                    if (stopIdx < 0 && sq >= stopS) { v = 0f; stopIdx = rr2.Count - 1; }
                    sp2.Add(v);
                }
                for (int i = iBack; i < info.route.Length; i++) { rr2.Add(info.route[i]); sp2.Add(info.routeSpeed[i]); }
                RestStop stop = res.rests[ri];
                stop.sMerge = m;
                stop.route = rr2.ToArray();
                stop.speed = sp2.ToArray();
                stop.resumeSpeed = (float[])stop.speed.Clone();
                if (stopIdx >= 0) stop.resumeSpeed[stopIdx] = 5f;
            }
            info.routeStopIndex = new int[0];
            info.routeStopSignal = new TrafficSignal[0];
            info.routeStopAxis = new int[0];
            info.startPosition = E.Point(eFrom, 0f, 0.15f);
            info.startRotation = E.Rotation(eFrom);
            info.goalPosition = info.route[info.route.Length - 1];

            // ライバル：本線は中央車線。出口の手前で左へ寄る
            List<Vector3> rr = new List<Vector3>();
            List<float> rs = new List<float>();
            Func<float, float> rivalLane = s =>
            {
                float r0 = Mathf.Max(mergeB + 40f, exitA - 450f), r1 = Mathf.Max(r0 + 60f, exitA - 250f);
                float outLane = sideB < 0 ? CourseBuilder.Lane1 : rightLane(s);
                if (s < mergeA) return auxSide(sideA, s);
                if (s < mergeB + 40f) return Mathf.Lerp(auxSide(sideA, s), CourseBuilder.Lane2, SS(mergeA, mergeB + 40f, s));
                if (s < r0) return CourseBuilder.Lane2;
                if (s < r1) return Mathf.Lerp(CourseBuilder.Lane2, outLane, SS(r0, r1, s));
                if (s < exitA) return outLane;
                if (s < exitB) return Mathf.Lerp(outLane, auxSide(sideB, s), SS(exitA, exitB, s));
                return auxSide(sideB, s);
            };
            AddRoute(rr, rs, E, eFrom, E.Length - 2f, es => 0f, es => CourseInfo.RivalStartSpeed);
            AddRoute(rr, rs, M, sA, sB, rivalLane, s => Mathf.Min(s > exitA - 40f ? 18f : CourseInfo.RivalMainSpeed, shutoAt(s) ? 18f : 99f));
            AddRoute(rr, rs, X, 3f, X.Length, xs => 0f, xs => 12f);
            {
                Vector3 endPos, endTan, endRight;
                X.Sample(X.Length, out endPos, out endTan, out endRight);
                for (int k = 1; k <= 7; k++) { rr.Add(endPos + endTan * (k * 5f)); rs.Add(6f); }
                rr.Add(endPos + endTan * 38f); rs.Add(0.8f);
                info.rivalGoalIndex = rr.Count - 1;
                for (int k = 1; k <= 4; k++) { rr.Add(endPos + endTan * 40f - endRight * (k * 6f)); rs.Add(6f); }
            }
            info.rivalRoute = rr.ToArray();
            info.rivalSpeed = rs.ToArray();

            // カーナビの案内
            info.cues.Add(new NaviCue(Nearest(info.route, M.Point(mergeA, auxSide(sideA, mergeA))), "本線に合流", sideA < 0 ? NaviIcon.KeepRight : NaviIcon.KeepLeft));
            foreach (HighwayRoute.Joint j in ahead)
            {
                if (j == B) continue;
                float s = Loc(j.s);
                if (s < mergeB + 20f) continue;
                info.cues.Add(new NaviCue(Nearest(info.route, M.Point(s, CourseBuilder.Lane1)), j.Label + "　直進", NaviIcon.Straight));
            }
            info.cues.Add(new NaviCue(Nearest(info.route, M.Point(exitA, CourseBuilder.Lane1)), B.Label + " 出口　" + exitWord + "へ", sideB < 0 ? NaviIcon.KeepLeft : NaviIcon.KeepRight));
            for (int ri = 0; ri < restS.Count; ri++)
            {
                HighwayRoute.Rest r = restInfo[ri];
                float d = restS[ri] - RestDiverge;
                info.cues.Add(new NaviCue(Nearest(info.route, M.Point(d - 60f, CourseBuilder.Lane1)),
                    r.Label + (r.kind == 1 ? "　給油・休憩は左" : "　休憩は左"), NaviIcon.Straight));
            }
            info.cues.Add(new NaviCue(info.route.Length - 6, B.Place + "物流センター", NaviIcon.Goal));
            info.cues.Sort((a, b) => a.index.CompareTo(b.index));

            // 通り過ぎ判定
            {
                float s = Mathf.Min(L - 5f, sB + 300f);
                GameObject go = new GameObject("MissZone");
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(M.Point(s, cen(s), 2f), M.Rotation(s));
                BoxCollider c = go.AddComponent<BoxCollider>();
                c.isTrigger = true;
                c.size = new Vector3(half(s) * 2f, 4f, 2f);
                go.AddComponent<MissZone>();
            }

            // カーナビの地図
            NaviMap.ClearMapData();
            NaviMap.AddRoad(M.Polyline(0f, L, 12f, cen), (half(L * 0.5f)) * 2f);
            NaviMap.AddRoad(M.Polyline(0f, L, 12f, s => oppInner(s) + half(s)), half(L * 0.5f) * 2f);
            NaviMap.AddRoad(Line(E, 0f, E.Length, 0f), 6.5f);
            NaviMap.AddRoad(Line(X, 0f, X.Length, 0f), 6.5f);
            foreach (float s0 in restS)
            {
                List<Vector3> sr = new List<Vector3>();
                for (float ss = s0 - RestDiverge; ss <= s0 + RestDiverge; ss += 8f) sr.Add(M.Point(ss, RestLane(ss, s0)));
                NaviMap.AddRoad(sr.ToArray(), 6f);
                NaviMap.AddRoad(Line(M, s0 - RestPark, s0 + RestPark, -91f), 70f);
            }

            bt.Mark("道順・案内・地図");
            // 交通
            BuildTraffic(root, info, streamer, M, sA, sB, L, w3, s => oppInner(s) + 0.1f + rightBase(s), shutoA && shutoB ? 0.72f : 1f);
            streamer.Init(M, info);
            bt.Mark("交通・表示の初期化");
            bt.Log(root, "ゲーム内 " + Mathf.RoundToInt(L) + " m・実距離 " + Mathf.RoundToInt(R.RealKmBetween(sIn, sOut)) + " km");
            return res;
        }

        /// <summary>SA・PA の構内通路の位置（本線の中心から右へ。左は負）。</summary>
        static float RestLane(float s, float s0)
        {
            float d = s0 - RestDiverge, m = s0 + RestDiverge;
            if (s <= d + 90f) return Mathf.Lerp(AuxLat, RestRoad, SS(d, d + 90f, s));
            if (s >= m - 90f) return Mathf.Lerp(RestRoad, AuxLat, SS(m - 90f, m, s));
            return RestRoad;
        }

        // =====================================================================
        // SA・PA：減速車線 → 構内の通路 → 駐車場（休憩）・ガソリンスタンド（SA だけ）→ 加速車線
        // =====================================================================
        static void BuildRest(Transform root, RoadPath M, float s0, HighwayRoute.Rest r, Result res, Material roadMat,
            Material concrete, Material steel, Material lampHead, Material signMat, HighwayStreamer streamer, Vector2[] barrier)
        {
            float d = s0 - RestDiverge, m = s0 + RestDiverge;
            bool sa = r.kind == 1;
            GameObject go = new GameObject(r.Label);
            Transform t = go.transform;
            t.SetParent(root, false);
            streamer.AddChunk(go, s0 - RestHalf, s0 + RestHalf);
            res.rests.Add(new RestStop { label = r.Label, fuel = sa, sDiverge = d });

            // 構内の通路
            List<Vector3> pc = new List<Vector3>();
            for (float ss = d; ss <= m + 0.01f; ss += 10f) pc.Add(M.Point(ss, RestLane(ss, s0)));
            RoadPath P = new RoadPath(pc, 3f);
            Func<float, float> pMain = ps => d + ps * (m - d) / Mathf.Max(1f, P.Length);
            Func<float, float> pHalf = ps => Mathf.Lerp(AuxHalf, 3.0f, Mathf.Min(SS(d + 40f, d + 90f, pMain(ps)), 1f - SS(m - 90f, m - 40f, pMain(ps))));
            StripF("RestRoad", t, P, 0f, P.Length, ps => -pHalf(ps), ps => pHalf(ps), ps => 0f, 20f, roadMat, true);
            ExtrudeF("RestDeck", t, P, 0f, P.Length, ps => 0f, MeshGen.DeckProfile(-3.4f, 3.4f, 1.2f), concrete, false, false);
            float gore = 60f * P.Length / (m - d);
            ExtrudeF("RestWallR", t, P, gore, P.Length - gore, ps => pHalf(ps) + 0.3f, barrier, concrete, true, true);
            float parkFrom = (s0 - RestPark - d) * P.Length / (m - d), parkTo = (s0 + RestPark - d) * P.Length / (m - d);
            ExtrudeF("RestWallL", t, P, 0f, parkFrom, ps => -pHalf(ps) - 0.3f, barrier, concrete, true, true);
            ExtrudeF("RestWallL", t, P, parkTo, P.Length, ps => -pHalf(ps) - 0.3f, barrier, concrete, true, true);

            // 分かれ目・合流の間（はみ出しても落ちないように）
            Material goreMat = Prim.Mat(new Color(0.11f, 0.11f, 0.12f), 0f, 0f, 0.3f);
            StripF("RestGoreOut", t, M, d, d + 120f, s => RestLane(s, s0) + AuxHalf - 0.2f, s => -MainHalf + 0.05f, s => -0.03f, 20f, goreMat, true);
            StripF("RestGoreIn", t, M, m - 120f, m, s => RestLane(s, s0) + AuxHalf - 0.2f, s => -MainHalf + 0.05f, s => -0.03f, 20f, goreMat, true);

            // 駐車場
            const float parkOut = -128f;
            Material lot = Prim.Mat(new Color(0.13f, 0.13f, 0.14f), 0f, 0f, 0.35f);
            StripF("Parking", t, M, s0 - RestPark, s0 + RestPark, s => parkOut, s => RestLane(s, s0) - 2.8f, s => -0.02f, 20f, lot, true);
            ExtrudeF("ParkingDeck", t, M, s0 - RestPark, s0 + RestPark, s => 0f, MeshGen.DeckProfile(parkOut - 0.5f, RestRoad - 2.6f, 1.2f), concrete, false, false);
            ExtrudeF("ParkingWall", t, M, s0 - RestPark, s0 + RestPark, s => parkOut - 0.3f, barrier, concrete, true, true);
            foreach (float e in new[] { s0 - RestPark, s0 + RestPark })
            {
                Vector3 a = M.Point(e, parkOut), b = M.Point(e, RestRoad - 9f);   // 通路側は広めに空けておく
                GameObject w = Prim.Box("ParkingEnd", t, (a + b) * 0.5f + Vector3.up * 0.55f, M.Rotation(e), new Vector3(Vector3.Distance(a, b), 1.1f, 0.6f), concrete, true);
                w.AddComponent<Obstacle>();
            }
            // 大型車の枠線
            List<MeshGen.PathBox> bays = new List<MeshGen.PathBox>();
            for (float ss = s0 - RestPark + 10f; ss < s0 + (sa ? 25f : RestPark - 10f); ss += 5f)
                bays.Add(new MeshGen.PathBox(ss, -100f, 0.01f, new Vector3(18f, 0.03f, 0.16f)));
            MeshGen.BoxesAlong("Bays", t, M, bays, Prim.Mat(new Color(0.85f, 0.85f, 0.8f), 0.4f));

            // 建物（売店・食堂）
            Quaternion rot = M.Rotation(s0);
            Vector3 right = rot * Vector3.right;
            float bw = sa ? 90f : 40f;
            Vector3 bc = M.Point(s0 - (sa ? 20f : 0f), -137f);
            Prim.Box("RestHouse", t, bc + Vector3.up * 4f, rot, new Vector3(14f, 8f, bw), Prim.Mat(new Color(0.72f, 0.7f, 0.66f), 0f, 0.1f, 0.3f), true);
            Prim.Box("RestWindows", t, bc + right * 7.05f + Vector3.up * 3.2f, rot, new Vector3(0.1f, 3.4f, bw - 6f), Prim.Mat(new Color(1f, 0.86f, 0.6f), 2.8f));
            Prim.Box("RestEave", t, bc + right * 8f + Vector3.up * 5.4f, rot, new Vector3(3f, 0.3f, bw), Prim.Mat(new Color(0.85f, 0.85f, 0.88f), 0.6f));
            Quaternion face = Quaternion.LookRotation(-right, Vector3.up);
            Board(t, bc + right * 7.3f + Vector3.up * 10f, face, sa ? 26f : 16f, 3.2f, Prim.Mat(new Color(0.85f, 0.32f, 0.08f), 0.8f), new[] { r.Label }, new[] { 2.2f });

            // ガソリンスタンド（SA だけ）
            if (sa)
            {
                float gs = s0 + 62f;
                Vector3 gc = M.Point(gs, -95f);
                Quaternion grot = M.Rotation(gs);
                for (int i = -1; i <= 1; i += 2)
                    for (int k = -1; k <= 1; k += 2)
                        Prim.Box("GSPillar", t, gc + grot * new Vector3(i * 9f, 3.8f, k * 7f), grot, new Vector3(0.5f, 7.6f, 0.5f), steel);
                Prim.Box("GSCanopy", t, gc + Vector3.up * 8.0f, grot, new Vector3(22f, 0.8f, 18f), Prim.Mat(new Color(0.92f, 0.92f, 0.95f), 0.5f));
                Prim.Box("GSCanopyLight", t, gc + Vector3.up * 7.55f, grot, new Vector3(20f, 0.06f, 16f), Prim.Mat(new Color(1f, 1f, 0.95f), 3.2f));
                Prim.Box("GSStripe", t, gc + grot * new Vector3(0f, 8.0f, -9.05f), grot, new Vector3(22f, 0.5f, 0.1f), Prim.Mat(new Color(0.1f, 0.6f, 0.25f), 2f));
                for (int i = -1; i <= 1; i += 2)
                    Prim.Box("Pump", t, gc + grot * new Vector3(i * 4.5f, 0.9f, 0f), grot, new Vector3(1.0f, 1.8f, 2.4f), Prim.Mat(new Color(0.2f, 0.55f, 0.3f), 0.6f), true).AddComponent<Obstacle>();
                Board(t, gc + grot * new Vector3(0f, 9.8f, -9.2f), grot, 8f, 1.6f, Prim.Mat(new Color(0.1f, 0.45f, 0.2f), 0.6f), new[] { "給油所 24h" }, new[] { 0.9f });
                for (int i = -1; i <= 1; i += 2) streamer.AddLamp(gc + grot * new Vector3(i * 5f, 7.3f, 0f), new Color(1f, 1f, 0.95f));
                ServiceZone.Create(t, gc + Vector3.up * 1.5f, grot, new Vector3(14f, 3f, 16f), ServiceZone.Kind.Fuel, r.Label);
            }
            // 休憩（駐車場で停まると疲れがとれる）
            {
                float rs0 = s0 - RestPark + 4f, rs1 = sa ? s0 + 45f : s0 + RestPark - 4f;
                float rc = (rs0 + rs1) * 0.5f;
                ServiceZone.Create(t, M.Point(rc, -90f, 1.5f), M.Rotation(rc), new Vector3(72f, 3f, rs1 - rs0), ServiceZone.Kind.Rest, r.Label);
            }
            // 照明
            for (float ss = s0 - RestPark + 20f; ss < s0 + RestPark; ss += 50f)
                foreach (float lat in new[] { -70f, -112f })
                {
                    Vector3 bp = M.Point(ss, lat);
                    Prim.Box("LotPole", t, bp + Vector3.up * 6f, M.Rotation(ss), new Vector3(0.25f, 12f, 0.25f), steel);
                    Prim.Box("LotLamp", t, bp + Vector3.up * 12f, M.Rotation(ss), new Vector3(1.4f, 0.2f, 1.4f), lampHead);
                    streamer.AddLamp(bp + Vector3.up * 11.6f, new Color(1f, 0.9f, 0.75f));
                }

            // 標識：手前の予告と、分かれ目
            RoadsideBoard(t, M, d - 260f, -12.6f, 2.2f, steel, signMat,
                new[] { r.Label, Mathf.RoundToInt(260f * 20f / 1000f) + "km", sa ? "給油・休憩" : "休憩" }, new[] { 0.75f, 0.55f, 0.5f }, 4.4f, 2.8f);
            RoadsideBoard(t, M, d + 80f, -20f, 0.9f, steel, signMat, new[] { r.Label, "入口" }, new[] { 0.45f, 0.4f }, 2.4f, 1.3f);
        }

        // =====================================================================
        // 交通（近くの車だけを、前後へ入れ替えて使い回す）
        // =====================================================================
        static void BuildTraffic(Transform root, CourseInfo info, HighwayStreamer streamer, RoadPath M, float sA, float sB, float L,
            Func<float, float> w3, Func<float, float> oppBase, float speedScale)
        {
            Transform tr = new GameObject("Traffic").transform;
            tr.SetParent(root, false);
            Color[] colors =
            {
                new Color(0.85f, 0.85f, 0.88f), new Color(0.1f, 0.1f, 0.12f), new Color(0.55f, 0.08f, 0.08f),
                new Color(0.12f, 0.2f, 0.45f), new Color(0.6f, 0.6f, 0.62f), new Color(0.9f, 0.75f, 0.2f)
            };
            string[] models = { "Car_Sedan", "Car_Minivan", "Car_BoxTruck", "Car_Kei", "Car_BoxTruck", "Car_Sedan", "Car_Bus", "Car_Minivan", "Car_BoxTruck", "Car_Sedan" };
            float[] lanes = { CourseBuilder.Lane1, CourseBuilder.Lane2, CourseBuilder.Lane3 };
            float from = sA + 80f, to = Mathf.Max(from + 200f, sB - 330f);
            for (int i = 0; i < 16; i++)
            {
                float lane = lanes[i % 3];
                if (speedScale < 1f && i % 3 == 2) continue;   // 首都高だけの便は2車線ぶんだけ
                // 2車線の所（首都高）では、いちばん右の車線の車は中央の車線を走る
                Vector3[] path = M.Polyline(from, to, 6f, s => lane > 3f ? Mathf.Lerp(CourseBuilder.Lane2, lane, w3(s)) : lane);
                string model = models[i % models.Length];
                bool big = model == "Car_BoxTruck" || model == "Car_Bus";
                Color col = model == "Car_Bus" ? new Color(0.88f, 0.88f, 0.9f) : colors[(i * 7) % colors.Length];
                float spd = big ? 22.5f : (lane > 3f ? 27f : 24.5f) + (i % 3) * 0.6f;
                TrafficCar car = TrafficCar.Create(tr, "HwCar_" + i, path, spd * speedScale, true, col, model);
                car.startDistance = 120f + i * 95f;
                car.ResetCar();
                if (car.startDistance > to - from - 40f) { car.running = false; car.gameObject.SetActive(false); }
                info.traffic.Add(car);
                streamer.AddTraffic(car, from, false, to);
            }
            for (int i = 0; i < 10; i++)
            {
                float laneM = lanes[i % 3];
                // 反対車線：本線の車線を鏡に映した位置
                Vector3[] path = M.Polyline(L - 10f, 10f, 8f, s => oppBase(s) - (laneM > 3f ? Mathf.Lerp(CourseBuilder.Lane2, laneM, w3(s)) : laneM));
                string model = models[(i * 3 + 1) % models.Length];
                Color col = colors[(i + 2) % colors.Length];
                TrafficCar car = TrafficCar.Create(tr, "HwOpp_" + i, path, (25f + (i % 3) * 0.7f) * speedScale, true, col, model);
                car.startDistance = Mathf.Max(0f, L - sA - 900f - i * 140f);
                car.sensor = false;
                car.ResetCar();
                info.traffic.Add(car);
                streamer.AddTraffic(car, L - 10f, true, 10f);
            }
        }

        // =====================================================================
        // 首都高の部品
        // =====================================================================
        static float NearestS(RoadPath M, Vector3 p)
        {
            float best = float.MaxValue, bs = 0f;
            for (float s = 0f; s <= M.Length; s += 20f)
            {
                Vector3 q = M.Point(s, 0f);
                float d = (q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z);
                if (d < best) { best = d; bs = s; }
            }
            return bs;
        }

        /// <summary>高架の下の一般道（片側3車線＋歩道。街灯と車の明かり）。</summary>
        static void BuildStreetBelow(Transform ch, RoadPath M, float s0, float s1, Func<float, float> mid, Func<float, float> roadY,
            Func<float, float, float> groundAt, Material street, Material walk, Material steel, Material lampHead, Material head, Material tail,
            HighwayStreamer streamer, System.Random rng)
        {
            Func<float, float> dy = s => groundAt(s, mid(s)) - roadY(s) + 0.05f;
            StripF("Street", ch, M, s0, s1, s => mid(s) - 15f, s => mid(s) + 15f, dy, 20f, street, false, 6f);
            StripF("Walk", ch, M, s0, s1, s => mid(s) - 21f, s => mid(s) - 15f, s => dy(s) + 0.18f, 20f, walk, false, 6f);
            StripF("Walk", ch, M, s0, s1, s => mid(s) + 15f, s => mid(s) + 21f, s => dy(s) + 0.18f, 20f, walk, false, 6f);
            for (float s = Mathf.Ceil(s0 / 40f) * 40f; s < s1; s += 40f)
            {
                Quaternion rot = M.Rotation(s);
                for (int side = -1; side <= 1; side += 2)
                {
                    float lat = mid(s) + side * 15.8f;
                    Vector3 b = M.Point(s, lat, dy(s));
                    if (CityKit.Ready)
                    {
                        CityKit.Place("KitStreetLamp", ch, b, side < 0 ? rot * Quaternion.Euler(0f, 180f, 0f) : rot, Vector3.one);
                        // 歩道の街路樹（街灯の間）
                        Quaternion tr = rot * Quaternion.Euler(0f, (s * 37f) % 360f, 0f);
                        CityKit.Place("KitTree", ch, M.Point(s + 20f, mid(s + 20f) + side * 18.5f, dy(s + 20f) + 0.18f), tr, Vector3.one * (0.85f + ((s * 13f) % 7f) / 20f));
                    }
                    else
                    {
                        Prim.Box("StreetLampPole", ch, b + Vector3.up * 4f, rot, new Vector3(0.18f, 8f, 0.18f), steel);
                        Prim.Box("StreetLampHead", ch, b + Vector3.up * 8f + rot * new Vector3(-side * 1.2f, 0f, 0f), rot, new Vector3(1.6f, 0.15f, 0.4f), lampHead);
                    }
                }
                if (Mathf.RoundToInt(s / 40f) % 3 == 0) streamer.AddLamp(M.Point(s, mid(s), dy(s) + 7.5f), new Color(1f, 0.85f, 0.65f));
            }
            // 走っている車（止まって見えるが、夜は明かりの列に見える）
            for (float s = s0 + (float)rng.NextDouble() * 12f; s < s1; s += 9f + (float)rng.NextDouble() * 16f)
            {
                int lane = rng.Next(6);
                float lat = mid(s) + (lane < 3 ? -12.5f + lane * 4f : 4.5f + (lane - 3) * 4f);
                bool forward = lane < 3;   // 左側は同じ向き（テールランプが見える）
                Quaternion rot = M.Rotation(s);
                Vector3 b = M.Point(s, lat, dy(s));
                Prim.Box("StreetCar", ch, b + Vector3.up * 0.75f, rot, new Vector3(1.75f, 1.3f, 4.4f), Prim.Mat(new Color(0.08f, 0.08f, 0.09f), 0f, 0.5f, 0.6f));
                Material m = forward ? tail : head;
                float z = forward ? -2.22f : 2.22f;
                Prim.Box("CarLight", ch, b + rot * new Vector3(-0.62f, 0.75f, z), rot, new Vector3(0.3f, 0.14f, 0.05f), m);
                Prim.Box("CarLight", ch, b + rot * new Vector3(0.62f, 0.75f, z), rot, new Vector3(0.3f, 0.14f, 0.05f), m);
            }
        }

        /// <summary>首都高が建物の下をくぐる所。</summary>
        static void BuildCover(Transform ch, RoadPath M, float s0, float s1, Func<float, float> left, Func<float, float> right, Material win, Material concrete, HighwayStreamer streamer)
        {
            const float step = 12f;
            for (float s = s0; s < s1; s += step)
            {
                float sm = Mathf.Min(s + step * 0.5f, s1);
                float l = left(sm), r = right(sm);
                Quaternion rot = M.Rotation(sm);
                float len = Mathf.Min(step, s1 - s) + 0.4f;
                Prim.Box("CoverBldg", ch, M.Point(sm, (l + r) * 0.5f, 7.6f + 16f), rot, new Vector3(r - l + 14f, 32f, len), win);
                Prim.Box("CoverCeil", ch, M.Point(sm, (l + r) * 0.5f, 7.3f), rot, new Vector3(r - l, 0.6f, len), concrete);
                Prim.Box("CoverWall", ch, M.Point(sm, l - 0.4f, 3.8f), rot, new Vector3(0.8f, 7.6f, len), concrete, true);
                Prim.Box("CoverWall", ch, M.Point(sm, r + 0.4f, 3.8f), rot, new Vector3(0.8f, 7.6f, len), concrete, true);
                streamer.AddLamp(M.Point(sm, (l + r) * 0.5f, 6.8f), new Color(0.95f, 0.97f, 1f));
            }
        }

        /// <summary>大橋JCT：ループを囲むだ円の建物と、屋上の緑（目黒天空庭園）。</summary>
        static void OhashiLoop(Transform root, Vector3 c, float yaw, Material concrete, Material steel)
        {
            Transform t = new GameObject("OhashiJCT").transform;
            t.SetParent(root, false);
            const float ax = 62f, az = 88f;        // だ円の半径（長い方を道に沿わせる）
            const int n = 48;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Material green = Prim.Mat(new Color(0.07f, 0.16f, 0.07f), 0.05f, 0f, 0.2f);
            Material wallMat = Prim.Mat(new Color(0.5f, 0.5f, 0.52f), 0.08f, 0f, 0.3f);
            Func<float, float> topY = a => 12f + 23f * (0.5f + 0.5f * Mathf.Cos(a));   // 片側が高く（35m）片側が低い（12m）
            List<Vector3> v = new List<Vector3>();
            List<int> tri = new List<int>();
            for (int i = 0; i < n; i++)
            {
                float a0 = i * Mathf.PI * 2f / n, a1 = (i + 1) * Mathf.PI * 2f / n;
                Vector3 p0 = c + rot * new Vector3(Mathf.Cos(a0) * ax, 0f, Mathf.Sin(a0) * az);
                Vector3 p1 = c + rot * new Vector3(Mathf.Cos(a1) * ax, 0f, Mathf.Sin(a1) * az);
                float h = (topY(a0) + topY(a1)) * 0.5f;
                Vector3 m = (p0 + p1) * 0.5f;
                Prim.Box("OhashiWall", t, m + Vector3.up * (h * 0.5f - 2f), Quaternion.LookRotation(p1 - p0, Vector3.up), new Vector3(1.2f, h + 4f, Vector3.Distance(p0, p1) + 0.6f), wallMat, true);
                // 屋上（中心から扇形）
                int b = v.Count;
                v.Add(c + Vector3.up * 23.5f); v.Add(p0 + Vector3.up * topY(a0)); v.Add(p1 + Vector3.up * topY(a1));
                tri.Add(b); tri.Add(b + 2); tri.Add(b + 1);
            }
            Mesh mesh = new Mesh();
            mesh.name = "OhashiRoof";
            mesh.SetVertices(v);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals();
            Make("OhashiRoof", t, mesh, green, false);
            // 窓のような明かりの帯
            Material band = Prim.Mat(new Color(0.9f, 0.85f, 0.7f), 1.2f);
            for (int i = 0; i < n; i += 2)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / n;
                Vector3 p = c + rot * new Vector3(Mathf.Cos(a) * (ax + 0.7f), 0f, Mathf.Sin(a) * (az + 0.7f));
                Vector3 tg = rot * new Vector3(-Mathf.Sin(a) * ax, 0f, Mathf.Cos(a) * az);
                Prim.Box("OhashiBand", t, p + Vector3.up * (topY(a) - 3f), Quaternion.LookRotation(tg, Vector3.up), new Vector3(0.1f, 0.5f, 6f), band);
            }
        }

        // =====================================================================
        // 形を作る道具
        // =====================================================================
        static IEnumerable<Vector2> Runs(float s0, float s1, Func<float, bool> ok)
        {
            // 条件を満たす区間を返す。端は「最後に条件を満たした点」にする（はみ出すと、壁が車線に食い込む）
            float start = -1f, last = -1f;
            const float step = 1f;
            for (float s = s0; s <= s1 + 0.001f; s += step)
            {
                float ss = Mathf.Min(s, s1);
                bool o = ok(ss);
                if (o) { if (start < 0f) start = ss; last = ss; }
                if ((!o || ss >= s1) && start >= 0f)
                {
                    if (last - start > 1f) yield return new Vector2(start, last);
                    start = -1f;
                }
            }
        }

        static Vector2[] Mirror(Vector2[] p, float shift)
        {
            // 左右を反転したトンネル（反対車線用）。並びも逆にして、内側に面を向けたまま
            Vector2[] r = new Vector2[p.Length];
            for (int i = 0; i < p.Length; i++) r[i] = new Vector2(-p[p.Length - 1 - i].x + shift, p[p.Length - 1 - i].y);
            return r;
        }

        static readonly List<float> StripBreaks = new List<float>();

        static void StripF(string name, Transform parent, RoadPath path, float s0, float s1,
            Func<float, float> left, Func<float, float> right, Func<float, float> dy, float vTile, Material mat, bool collider, float step = 3f)
        {
            if (s1 - s0 < 0.5f) return;
            int n = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / step));
            List<float> ss = new List<float>();
            for (int i = 0; i <= n; i++) ss.Add(Mathf.Lerp(s0, s1, (float)i / n));
            foreach (float b in StripBreaks) if (b > s0 + 0.01f && b < s1 - 0.01f) ss.Add(b);
            ss.Sort();
            int total = ss.Count - 1;
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();
            for (int i = 0; i <= total; i++)
            {
                float s = ss[i];
                Vector3 pos, tan, rgt;
                path.Sample(s, out pos, out tan, out rgt);
                float h = dy(s);
                verts.Add(pos + rgt * left(s) + Vector3.up * h);
                verts.Add(pos + rgt * right(s) + Vector3.up * h);
                float v = s / vTile;
                uvs.Add(new Vector2(0f, v));
                uvs.Add(new Vector2(1f, v));
            }
            for (int i = 0; i < total; i++)
            {
                int a = i * 2;
                tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
            }
            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Make(name, parent, mesh, mat, collider);
        }

        static void ExtrudeF(string name, Transform parent, RoadPath path, float s0, float s1,
            Func<float, float> lateral, Vector2[] profile, Material mat, bool collider, bool obstacle, float dy = 0f, float step = 3f)
        {
            if (s1 - s0 < 0.5f) return;
            int total = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / step));
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();
            for (int k = 0; k < profile.Length - 1; k++)
            {
                int baseIndex = verts.Count;
                for (int i = 0; i <= total; i++)
                {
                    float s = Mathf.Lerp(s0, s1, (float)i / total);
                    Vector3 pos, tan, rgt;
                    path.Sample(s, out pos, out tan, out rgt);
                    Vector3 origin = pos + rgt * lateral(s) + Vector3.up * dy;
                    verts.Add(origin + rgt * profile[k].x + Vector3.up * profile[k].y);
                    verts.Add(origin + rgt * profile[k + 1].x + Vector3.up * profile[k + 1].y);
                    uvs.Add(new Vector2(0f, s * 0.25f));
                    uvs.Add(new Vector2(1f, s * 0.25f));
                }
                for (int i = 0; i < total; i++)
                {
                    int a = baseIndex + i * 2;
                    tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
                }
            }
            Mesh mesh = new Mesh();
            mesh.name = name;
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            GameObject go = Make(name, parent, mesh, mat, collider);
            if (obstacle) go.AddComponent<Obstacle>();
        }

        static GameObject Make(string name, Transform parent, Mesh mesh, Material mat, bool collider)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        static void EndCap(Transform root, RoadPath path, float s, float l, float r, Material mat)
        {
            Prim.Rail("EndCap", root, path.Point(s, l, 0f), path.Point(s, r, 0f), mat, 1.2f, 0.5f);
        }

        /// <summary>道路の両側の地形（中心線に沿った帯。外へ行くほど実際の地形の高さ）。</summary>
        static void BuildTerrain(Transform parent, RoadPath M, float c0, float c1, Func<float, float, float> terrainY, Material mat, Func<float, bool> under = null)
        {
            // 高架の真下（本線の下）の地面。ここが抜けていると、下に沈めた遠景の地形が穴のように見える
            if (under != null)
            {
                float[] midO = { -10.6f, -4f, 2f, 8f, 14f, 22.8f };
                const float mstep = 25f;
                int mrows = Mathf.Max(1, Mathf.CeilToInt((c1 - c0) / mstep));
                List<Vector3> mv = new List<Vector3>();
                List<int> mt = new List<int>();
                bool[] ok = new bool[mrows + 1];
                for (int r = 0; r <= mrows; r++)
                {
                    float s = Mathf.Lerp(c0, c1, (float)r / mrows);
                    ok[r] = under(s);
                    Vector3 pos, tan, rgt;
                    M.Sample(s, out pos, out tan, out rgt);
                    foreach (float o in midO)
                    {
                        Vector3 p = pos + rgt * o;
                        p.y = terrainY(s, o);
                        mv.Add(p);
                    }
                }
                int mn = midO.Length;
                for (int r = 0; r < mrows; r++)
                {
                    if (!ok[r] && !ok[r + 1]) continue;
                    for (int k = 0; k < mn - 1; k++)
                    {
                        int a = r * mn + k, b = a + 1, c = a + mn, d = c + 1;
                        mt.Add(a); mt.Add(c); mt.Add(b);
                        mt.Add(b); mt.Add(c); mt.Add(d);
                    }
                }
                if (mt.Count > 0)
                {
                    Mesh mm = new Mesh();
                    mm.name = "TerrainUnder";
                    mm.SetVertices(mv);
                    List<Vector2> muv = new List<Vector2>(mv.Count);
                    foreach (Vector3 q in mv) muv.Add(new Vector2(q.x, q.z) / 24f);
                    mm.SetUVs(0, muv);
                    mm.SetTriangles(mt, 0);
                    mm.RecalculateNormals();
                    mm.RecalculateBounds();
                    GameObject mg = Make("TerrainUnder", parent, mm, mat, false);
                    mg.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            float[] leftO = { -330f, -240f, -170f, -120f, -85f, -60f, -42f, -30f, -10.4f };
            float[] rightO = { 22.6f, 30f, 42f, 60f, 85f, 120f, 170f, 240f, 330f };
            const float step = 25f;
            int rows = Mathf.Max(1, Mathf.CeilToInt((c1 - c0) / step));
            for (int side = 0; side < 2; side++)
            {
                float[] offs = side == 0 ? leftO : rightO;
                List<Vector3> v = new List<Vector3>();
                List<int> t = new List<int>();
                for (int r = 0; r <= rows; r++)
                {
                    float s = Mathf.Lerp(c0, c1, (float)r / rows);
                    Vector3 pos, tan, rgt;
                    M.Sample(s, out pos, out tan, out rgt);
                    // カーブの内側で帯が裏返らないよう、曲率半径の 8 割までに抑える
                    Vector3 pa, ta, ra, pb, tb, rb;
                    M.Sample(s - 10f, out pa, out ta, out ra);
                    M.Sample(s + 10f, out pb, out tb, out rb);
                    float turn = Vector3.SignedAngle(ta, tb, Vector3.up) * Mathf.Deg2Rad;
                    float radius = Mathf.Abs(turn) > 1e-4f ? 20f / Mathf.Abs(turn) : 1e6f;
                    bool rightInner = turn > 0f;
                    foreach (float o in offs)
                    {
                        float oo = o;
                        bool inner = (o > 0f) == rightInner;
                        if (inner && Mathf.Abs(oo) > radius * 0.8f) oo = Mathf.Sign(oo) * radius * 0.8f;
                        Vector3 p = pos + rgt * oo;
                        p.y = terrainY(s, o);
                        v.Add(p);
                    }
                }
                int n = offs.Length;
                for (int r = 0; r < rows; r++)
                {
                    for (int k = 0; k < n - 1; k++)
                    {
                        int a = r * n + k, b = a + 1, c = a + n, d = c + 1;
                        // 上向きの面（左から右、手前から奥）
                        t.Add(a); t.Add(c); t.Add(b);
                        t.Add(b); t.Add(c); t.Add(d);
                    }
                }
                Mesh mesh = new Mesh();
                mesh.name = "Terrain";
                mesh.SetVertices(v);
                List<Vector2> uv = new List<Vector2>(v.Count);
                foreach (Vector3 q in v) uv.Add(new Vector2(q.x, q.z) / 24f);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(t, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                GameObject go = Make("Terrain", parent, mesh, mat, false);
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>小さな光の粒（家や街灯の明かり）。</summary>
        static void Dots(Transform parent, List<Vector3> dots, Material[] mats, System.Random rng)
        {
            if (dots.Count == 0) return;
            List<Vector3>[] v = new List<Vector3>[mats.Length];
            List<int>[] t = new List<int>[mats.Length];
            for (int m = 0; m < mats.Length; m++) { v[m] = new List<Vector3>(); t[m] = new List<int>(); }
            foreach (Vector3 c in dots)
            {
                int m = rng.Next(mats.Length);
                float s = 0.35f + (float)rng.NextDouble() * 0.35f;
                int k = v[m].Count;
                for (int n = 0; n < 8; n++)
                    v[m].Add(c + new Vector3((n & 1) == 0 ? -s : s, (n & 2) == 0 ? -s * 0.6f : s * 0.6f, (n & 4) == 0 ? -s : s));
                int[] q = { 0, 2, 3, 1, 4, 5, 7, 6, 0, 1, 5, 4, 2, 6, 7, 3, 0, 4, 6, 2, 1, 3, 7, 5 };
                for (int f = 0; f < 6; f++)
                {
                    t[m].Add(k + q[f * 4]); t[m].Add(k + q[f * 4 + 1]); t[m].Add(k + q[f * 4 + 2]);
                    t[m].Add(k + q[f * 4]); t[m].Add(k + q[f * 4 + 2]); t[m].Add(k + q[f * 4 + 3]);
                }
            }
            for (int m = 0; m < mats.Length; m++)
            {
                if (v[m].Count == 0) continue;
                Mesh mesh = new Mesh();
                mesh.name = "TownLights";
                if (v[m].Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(v[m]);
                mesh.SetTriangles(t[m], 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                GameObject go = Make("TownLights", parent, mesh, mats[m], false);
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>遠くの山なみと街明かり（霧に消えない専用の見た目）。道の近くは地形の帯に任せて沈めておく。</summary>
        static void BuildFarTerrain(Transform root, HighwayRoute R, RoadPath M)
        {
            HighwayJson j = R.Raw;
            Shader sh = Shader.Find("Dekotora/FarTerrain");
            if (sh == null) sh = Resources.Load<Shader>("Shaders/FarTerrain");
            if (sh == null) return;
            Material mat = new Material(sh);
            mat.SetColor("_SkyColor", RenderSettings.fogColor);
            // 昼は山の色と陰影を付け、遠くほど空の色に溶かす
            mat.SetFloat("_Day", TimeOfDay.Daylight > 0f ? 1f : 0f);
            mat.SetFloat("_HazeFar", TimeOfDay.IsDay ? 14000f : 7000f);
            if (RenderSettings.sun != null)
            {
                mat.SetVector("_SunDir", -RenderSettings.sun.transform.forward);
                mat.SetColor("_SunColor", RenderSettings.sun.color * Mathf.Min(1.2f, RenderSettings.sun.intensity * 0.7f));
            }
            Transform far = new GameObject("FarTerrain").transform;
            far.SetParent(root, false);

            // 区間の中心線（100m ごと）
            List<Vector3> samples = new List<Vector3>();
            for (float s = 0f; s <= M.Length; s += 60f) samples.Add(M.Point(s, 7f));
            Func<float, float, Vector2> near = (x, z) =>
            {
                float best = float.MaxValue, y = 0f;
                for (int i = 0; i < samples.Count; i++)
                {
                    float dx = samples[i].x - x, dz = samples[i].z - z;
                    float d = dx * dx + dz * dz;
                    if (d < best) { best = d; y = samples[i].y; }
                }
                return new Vector2(Mathf.Sqrt(best), y);
            };
            int nx = j.farNX, nz = j.farNZ;
            float cell = j.farCell;
            float[] hgt = new float[nx * nz];
            for (int zi = 0; zi < nz; zi++)
                for (int xi = 0; xi < nx; xi++)
                {
                    int k = zi * nx + xi;
                    float h = j.far[k];
                    float x = j.farX0 + xi * cell, z = j.farZ0 + zi * cell;
                    Vector2 nr = near(x, z);
                    if (nr.x < 380f)
                    {
                        float sink = Mathf.Min(h, nr.y - 1f) - 30f;
                        h = Mathf.Lerp(sink, h, SS(300f, 380f, nr.x));
                    }
                    hgt[k] = h;
                }
            const int block = 60;
            for (int bz = 0; bz < nz - 1; bz += block)
                for (int bx = 0; bx < nx - 1; bx += block)
                {
                    int ex = Mathf.Min(nx - 1, bx + block), ez = Mathf.Min(nz - 1, bz + block);
                    List<Vector3> v = new List<Vector3>();
                    List<Color> col = new List<Color>();
                    List<Vector2> urb = new List<Vector2>();     // x = 街の密度（昼に街の色にする）
                    List<int> t = new List<int>();
                    int w = ex - bx + 1;
                    for (int zi = bz; zi <= ez; zi++)
                        for (int xi = bx; xi <= ex; xi++)
                        {
                            float h = hgt[zi * nx + xi];
                            v.Add(new Vector3(j.farX0 + xi * cell, h, j.farZ0 + zi * cell));
                            // 標高の高い所はうっすら雪の白
                            float snow = SS(170f, 260f, h);
                            col.Add(Color.Lerp(new Color(0.03f, 0.036f, 0.034f, 0f), new Color(0.32f, 0.34f, 0.4f, 0f), snow));
                            float uu = j.farU != null && j.farU.Length > zi * nx + xi ? j.farU[zi * nx + xi] : 0f;
                            urb.Add(new Vector2(uu, 0f));
                        }
                    for (int zi = 0; zi < ez - bz; zi++)
                        for (int xi = 0; xi < ex - bx; xi++)
                        {
                            int a = zi * w + xi, b = a + 1, c = a + w, d = c + 1;
                            t.Add(a); t.Add(c); t.Add(b);
                            t.Add(b); t.Add(c); t.Add(d);
                        }
                    // 街明かり
                    System.Random rng = new System.Random(bx * 7919 + bz);
                    for (int zi = bz; zi < ez; zi++)
                        for (int xi = bx; xi < ex; xi++)
                        {
                            float u = j.farU != null && j.farU.Length > zi * nx + xi ? j.farU[zi * nx + xi] : 0f;
                            float h = hgt[zi * nx + xi];
                            bool low = h < 6f && h > 0.2f;
                            int n = Mathf.RoundToInt(u * 7f + (low ? 0.8f : 0f) + (float)rng.NextDouble() * 0.6f - 0.3f);
                            for (int q = 0; q < n; q++)
                            {
                                float fx = (float)rng.NextDouble(), fz = (float)rng.NextDouble();
                                float x = j.farX0 + (xi + fx) * cell, z = j.farZ0 + (zi + fz) * cell;
                                Vector2 nr = near(x, z);
                                if (nr.x < 340f) continue;
                                float y = Mathf.Lerp(Mathf.Lerp(hgt[zi * nx + xi], hgt[zi * nx + xi + 1], fx), Mathf.Lerp(hgt[(zi + 1) * nx + xi], hgt[(zi + 1) * nx + xi + 1], fx), fz) + 0.8f;
                                float r = 1.3f + (float)rng.NextDouble() * 1.2f;
                                float pick = (float)rng.NextDouble();
                                Color c = pick < 0.5f ? new Color(1f, 0.75f, 0.45f, 1f) : (pick < 0.8f ? new Color(0.85f, 0.9f, 1f, 1f) : new Color(1f, 0.55f, 0.2f, 1f));
                                int k0 = v.Count;
                                v.Add(new Vector3(x - r, y, z)); v.Add(new Vector3(x + r, y, z)); v.Add(new Vector3(x, y + r * 1.4f, z));
                                v.Add(new Vector3(x, y, z - r)); v.Add(new Vector3(x, y, z + r)); v.Add(new Vector3(x, y + r * 1.4f, z));
                                for (int m = 0; m < 6; m++) { col.Add(c); urb.Add(Vector2.zero); }
                                t.Add(k0); t.Add(k0 + 2); t.Add(k0 + 1); t.Add(k0); t.Add(k0 + 1); t.Add(k0 + 2);
                                t.Add(k0 + 3); t.Add(k0 + 5); t.Add(k0 + 4); t.Add(k0 + 3); t.Add(k0 + 4); t.Add(k0 + 5);
                            }
                        }
                    Mesh mesh = new Mesh();
                    mesh.name = "FarTerrain";
                    if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    mesh.SetVertices(v);
                    mesh.SetColors(col);
                    mesh.SetUVs(0, urb);
                    mesh.SetTriangles(t, 0);
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                    GameObject go = Make("FarTerrain", far, mesh, mat, false);
                    MeshRenderer mr = go.GetComponent<MeshRenderer>();
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
        }

        /// <summary>道から見える名所（東京タワーなど）。縮めた世界に合わせて少し低くしてある。</summary>
        static void BuildLandmarks(Transform root, HighwayRoute R, RoadPath M, Func<float, float, float> groundAt)
        {
            HighwayJson j = R.Raw;
            if (j.landmarkNames == null) return;
            for (int k = 0; k < j.landmarkNames.Length; k++)
            {
                if (j.landmarkNames[k] != "東京タワー") continue;
                Vector3 p = new Vector3(j.landmarkX[k], 0f, j.landmarkZ[k]);
                float bs = NearestS(M, p);
                Vector3 pos, tan, rgt;
                M.Sample(bs, out pos, out tan, out rgt);
                float d = Vector3.Distance(new Vector3(pos.x, 0f, pos.z), p);
                if (d > 8000f) continue;
                float lat = Vector3.Dot(p - new Vector3(pos.x, 0f, pos.z), rgt);
                p.y = groundAt(bs, lat) - 1f;
                float h = j.landmarkH != null && j.landmarkH.Length > k ? j.landmarkH[k] : 150f;
                TokyoTower(root, p, h);
            }
        }

        static void TokyoTower(Transform root, Vector3 basePos, float H)
        {
            Transform t = new GameObject("TokyoTower").transform;
            t.SetParent(root, false);
            t.position = basePos;
            Material orange = Prim.Mat(new Color(1f, 0.42f, 0.08f), 3.2f);
            Material white = Prim.Mat(new Color(1f, 0.9f, 0.75f), 2.4f);
            float wScale = H / 150f;
            // 4本の脚がすぼまっていく鉄塔（帯ごとに朱と白）
            int bands = 14;
            for (int i = 0; i < bands; i++)
            {
                float y0 = H * 0.8f * i / bands, y1 = H * 0.8f * (i + 1) / bands;
                float w0 = Mathf.Lerp(34f, 5f, Mathf.Pow((float)i / bands, 0.7f)) * wScale;
                float w1 = Mathf.Lerp(34f, 5f, Mathf.Pow((float)(i + 1) / bands, 0.7f)) * wScale;
                Material mat = i % 2 == 0 ? orange : white;
                for (int c = 0; c < 4; c++)
                {
                    float ax = (c & 1) == 0 ? -1f : 1f, az = (c & 2) == 0 ? -1f : 1f;
                    Vector3 a = new Vector3(ax * w0 * 0.5f, y0, az * w0 * 0.5f), b = new Vector3(ax * w1 * 0.5f, y1, az * w1 * 0.5f);
                    Vector3 pa = basePos + a, pb = basePos + b;
                    Prim.Box("Leg", t, (pa + pb) * 0.5f, Quaternion.FromToRotation(Vector3.up, (pb - pa).normalized), new Vector3(0.9f * wScale, Vector3.Distance(pa, pb) + 0.3f, 0.9f * wScale), mat);
                }
                if (i == 4 || i == 8) Prim.Box("Deck", t, basePos + Vector3.up * y1, Quaternion.identity, new Vector3(w1 + 3f, 2.2f, w1 + 3f), white);
            }
            Prim.Box("Antenna", t, basePos + Vector3.up * (H * 0.9f), Quaternion.identity, new Vector3(1.6f * wScale, H * 0.2f, 1.6f * wScale), orange);
            Prim.Box("AntennaTop", t, basePos + Vector3.up * H, Quaternion.identity, new Vector3(0.8f, 1.5f, 0.8f), Prim.Mat(new Color(1f, 0.1f, 0.1f), 6f));
        }

        // ---- 標識 ----
        static TextMesh Text(Transform parent, string text, float height, Color color)
        {
            GameObject go = new GameObject("SignText");
            go.transform.SetParent(parent, false);
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.font = signFont;
            tm.fontSize = 64;
            tm.characterSize = height / 11f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            tm.text = text;
            go.GetComponent<MeshRenderer>().sharedMaterial = signFont.material;
            return tm;
        }

        /// <summary>文字の入った板。lines は上から順。rot の前（+Z）へ走る車から読める向き。</summary>
        static void Board(Transform parent, Vector3 center, Quaternion rot, float width, float height, Material mat, string[] lines, float[] sizes)
        {
            Transform g = new GameObject("Board").transform;
            g.SetParent(parent, false);
            g.SetPositionAndRotation(center, rot);
            Prim.Box("BoardBack", g, new Vector3(0f, 0f, 0.05f), Quaternion.identity, new Vector3(width, height, 0.08f), mat);
            float sum = 0f;
            foreach (float s in sizes) sum += s * 1.25f;
            float y = sum * 0.5f;
            for (int i = 0; i < lines.Length; i++)
            {
                float h = sizes[Mathf.Min(i, sizes.Length - 1)];
                y -= h * 0.625f;
                TextMesh tm = Text(g, lines[i], h, Color.white);
                tm.transform.localPosition = new Vector3(0f, y, -0.03f);
                y -= h * 0.625f;
                // 板からはみ出さないように縮める（全角は1文字ぶん、半角は半分ほどの幅で見積もる）
                float est = 0f;
                foreach (char ch in lines[i]) est += ch < 0x2000 ? 0.56f : 1.0f;
                est *= h;
                if (est > width * 0.9f) tm.transform.localScale *= width * 0.9f / est;
            }
            // 縁取り
            Material edge = Prim.Mat(Color.white, 0.6f);
            Prim.Box("BoardEdge", g, new Vector3(0f, height * 0.5f - 0.05f, -0.01f), Quaternion.identity, new Vector3(width - 0.1f, 0.04f, 0.02f), edge);
            Prim.Box("BoardEdge", g, new Vector3(0f, -height * 0.5f + 0.05f, -0.01f), Quaternion.identity, new Vector3(width - 0.1f, 0.04f, 0.02f), edge);
        }

        /// <summary>首都高の出入口番号（放射線は都心から外へ、下りが奇数・上りが偶数）。</summary>
        static string ShutoExitNo(string name, float dir)
        {
            switch (name)
            {
                case "高樹町": return "301";
                case "渋谷": return dir > 0f ? "303" : "302";
                case "三軒茶屋": return "305";
                case "池尻": return "304";
                default: return "";
            }
        }

        static void Gantry(Transform parent, RoadPath path, float s, Material steel, Material mat, string[] lines, float[] sizes, float leftEdge, float rightPost, string routeMark)
        {
            Quaternion rot = path.Rotation(s);
            Vector3 left = path.Point(s, leftEdge - 0.9f, 0f);
            Vector3 right = path.Point(s, rightPost, 0f);
            const float beamY = 9.0f;
            Prim.Box("GantryPost", parent, left + Vector3.up * (beamY * 0.5f), rot, new Vector3(0.4f, beamY, 0.4f), steel);
            Prim.Box("GantryPost", parent, right + Vector3.up * (beamY * 0.5f), rot, new Vector3(0.4f, beamY, 0.4f), steel);
            Vector3 mid = (left + right) * 0.5f;
            float span = Vector3.Distance(left, right);
            Prim.Box("GantryBeam", parent, mid + Vector3.up * beamY, rot, new Vector3(span + 0.4f, 0.35f, 0.35f), steel);
            float lat = Mathf.Max(leftEdge + 4.4f, -2.4f);
            Vector3 center = path.Point(s, lat, beamY - 1.0f) + rot * new Vector3(0f, 0f, -0.45f);
            Board(parent, center, rot, 7.6f, 2.8f, mat, lines, sizes);
            if (!string.IsNullOrEmpty(routeMark))
            {
                // 路線番号のマーク（白地に緑の数字）を板の左上に
                Transform g = new GameObject("RouteMark").transform;
                g.SetParent(parent, false);
                g.SetPositionAndRotation(center + rot * new Vector3(-3.1f, 0.75f, -0.08f), rot);
                Prim.Box("MarkBack", g, Vector3.zero, Quaternion.identity, new Vector3(1.05f, 0.9f, 0.05f), Prim.Mat(Color.white, 0.5f));
                TextMesh tm = Text(g, routeMark, 0.85f, new Color(0f, 0.36f, 0.18f));
                tm.transform.localPosition = new Vector3(0f, 0f, -0.04f);
                if (routeMark.Length > 1) tm.transform.localScale *= 0.8f;
            }
        }

        static void RoadsideBoard(Transform parent, RoadPath path, float s, float lateral, float bottom, Material steel, Material mat, string[] lines, float[] sizes, float width, float height)
        {
            Quaternion rot = path.Rotation(s);
            Vector3 p = path.Point(s, lateral, 0f);
            Prim.Box("SignPost", parent, p + Vector3.up * ((bottom + height) * 0.5f), rot, new Vector3(0.16f, bottom + height, 0.16f), steel);
            Board(parent, p + Vector3.up * (bottom + height * 0.5f) + rot * new Vector3(0f, 0f, -0.15f), rot, width, height, mat, lines, sizes);
        }

        static void Portal(Transform parent, RoadPath path, float s, Material mat)
        {
            Quaternion rot = path.Rotation(s);
            Prim.Box("Portal", parent, path.Point(s, 7.6f, 0f) + Vector3.up * 11f, rot, new Vector3(40f, 5.6f, 1.2f), mat);
            Prim.Box("Portal", parent, path.Point(s, -11.2f, 0f) + Vector3.up * 6f, rot, new Vector3(5.6f, 14f, 1.2f), mat);
            Prim.Box("Portal", parent, path.Point(s, 26.4f, 0f) + Vector3.up * 6f, rot, new Vector3(5.6f, 14f, 1.2f), mat);
            Prim.Box("Portal", parent, path.Point(s, 7.6f, 0f) + Vector3.up * 4.5f, rot, new Vector3(0.9f, 9f, 1.2f), mat);
        }

        static void Tollgate(Transform parent, RoadPath path, float s, string name, Material steel, Material sign)
        {
            Quaternion rot = path.Rotation(s);
            Prim.Box("TollRoof", parent, path.Point(s, 0f, 6.2f), rot, new Vector3(14f, 0.8f, 8f), Prim.Mat(new Color(0.75f, 0.78f, 0.8f), 0f, 0.3f, 0.4f));
            Prim.Box("TollRoofLight", parent, path.Point(s, 0f, 5.78f), rot, new Vector3(12f, 0.05f, 6f), Prim.Mat(new Color(0.95f, 0.98f, 1f), 2.5f));
            for (int i = -1; i <= 1; i += 2)
            {
                Prim.Box("TollPillar", parent, path.Point(s, i * 6.2f, 3f), rot, new Vector3(0.5f, 6f, 0.5f), steel);
                Prim.Box("TollBooth", parent, path.Point(s, i * 4.6f, 1.2f), rot, new Vector3(1.4f, 2.4f, 4f), Prim.Mat(new Color(0.85f, 0.85f, 0.9f), 0.2f));
            }
            Board(parent, path.Point(s, 0f, 7.4f) + rot * new Vector3(0f, 0f, -4.1f), rot, 9f, 1.4f, sign, new[] { name }, new[] { 0.8f });
            GameObject lg = new GameObject("TollLight");
            lg.transform.SetParent(parent, false);
            lg.transform.position = path.Point(s, 0f, 5.5f);
            lg.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Spot; l.spotAngle = 140f; l.range = 18f; l.intensity = 40f; l.color = new Color(0.9f, 0.95f, 1f);
        }

        static void LampPost(Transform parent, Vector3 basePos, Quaternion rot, Material steel, Material head, HighwayStreamer streamer)
        {
            Prim.Box("LampPole", parent, basePos + Vector3.up * 5f, rot, new Vector3(0.2f, 10f, 0.2f), steel);
            Prim.Box("LampHead", parent, basePos + Vector3.up * 10f, rot, new Vector3(1.2f, 0.18f, 0.5f), head);
            GameObject lg = new GameObject("YardLight");
            lg.transform.SetParent(parent, false);
            lg.transform.position = basePos + Vector3.up * 9.8f;
            lg.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Spot; l.spotAngle = 150f; l.range = 30f; l.intensity = 60f; l.color = new Color(1f, 0.9f, 0.75f);
        }

        static Vector3[] Line(RoadPath path, float s0, float s1, float lateral)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(s1 - s0) / 8f) + 1);
            Vector3[] pts = new Vector3[n];
            for (int i = 0; i < n; i++) pts[i] = path.Point(Mathf.Lerp(s0, s1, (float)i / (n - 1)), lateral);
            return pts;
        }

        static void AddRoute(List<Vector3> route, List<float> speeds, RoadPath path, float s0, float s1, Func<float, float> lateral, Func<float, float> speed)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(s1 - s0) / 5f) + 1);
            for (int i = 0; i < n; i++)
            {
                float s = Mathf.Lerp(s0, s1, (float)i / (n - 1));
                route.Add(path.Point(s, lateral(s)));
                speeds.Add(speed(s));
            }
        }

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
    }

    // =========================================================================
    // 実在の高速道路の区間を走っている間の世話役
    //   近くのかたまりだけ表示・照明の光を近くの柱へ配る・車を前後へ入れ替える
    // =========================================================================
    public class HighwayStreamer : MonoBehaviour
    {
        class Chunk { public GameObject go; public float s0, s1; }
        class Traffic { public TrafficCar car; public float origin, end; public bool opposite; }

        readonly List<Chunk> chunks = new List<Chunk>();
        readonly List<Vector3> lampPos = new List<Vector3>();
        readonly List<Color> lampColor = new List<Color>();
        readonly List<Traffic> traffic = new List<Traffic>();
        readonly List<Light> pool = new List<Light>();
        Vector3[] mainPts;       // 本線の中心（20m ごと）
        float[] mainS;
        int lastIndex;
        float nextChunk, nextLamp, nextTraffic;
        public Transform Truck;
        public float PlayerS { get; private set; }
        /// <summary>街灯の光を当てるか（昼は消す）。</summary>
        public static bool LampsOn = true;
        System.Random rng = new System.Random(5);

        public void AddChunk(GameObject go, float s0, float s1) { chunks.Add(new Chunk { go = go, s0 = s0, s1 = s1 }); }
        public void AddLamp(Vector3 p, Color c) { lampPos.Add(p); lampColor.Add(c); }
        public void AddTraffic(TrafficCar car, float origin, bool opposite, float end = float.NaN) { traffic.Add(new Traffic { car = car, origin = origin, opposite = opposite, end = end }); }

        public Transform ChunkAt(float s)
        {
            foreach (Chunk c in chunks) if (s >= c.s0 && s < c.s1) return c.go.transform;
            return chunks.Count > 0 ? chunks[chunks.Count - 1].go.transform : null;
        }

        public void Init(RoadPath M, CourseInfo info)
        {
            int n = Mathf.CeilToInt(M.Length / 20f) + 1;
            mainPts = new Vector3[n];
            mainS = new float[n];
            for (int i = 0; i < n; i++)
            {
                mainS[i] = Mathf.Min(M.Length, i * 20f);
                mainPts[i] = M.Point(mainS[i], 0f);
            }
            for (int i = 0; i < 14; i++)
            {
                GameObject go = new GameObject("PoolLight");
                go.transform.SetParent(transform, false);
                Light l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.spotAngle = 140f;
                l.innerSpotAngle = 60f;
                l.range = 30f;
                l.intensity = 75f;
                l.shadows = LightShadows.None;
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                go.SetActive(false);
                pool.Add(l);
            }
            lastIndex = 0;
            // 最初はスタート付近だけ
            foreach (Chunk c in chunks) c.go.SetActive(c.s0 < 1500f);
        }

        float EstimateS(Vector3 p)
        {
            int best = lastIndex;
            float bestD = float.MaxValue;
            int from = Mathf.Max(0, lastIndex - 30), to = Mathf.Min(mainPts.Length - 1, lastIndex + 60);
            for (int i = from; i <= to; i++)
            {
                float d = (mainPts[i] - p).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            if (bestD > 400f * 400f)
            {
                for (int i = 0; i < mainPts.Length; i++)
                {
                    float d = (mainPts[i] - p).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = i; }
                }
            }
            lastIndex = best;
            return mainS[best];
        }

        void Update()
        {
            if (Truck == null || mainPts == null) return;
            float t = Time.time;
            PlayerS = EstimateS(Truck.position);

            if (t >= nextChunk)
            {
                nextChunk = t + 0.3f;
                foreach (Chunk c in chunks)
                {
                    bool on = c.s1 > PlayerS - 800f && c.s0 < PlayerS + 1500f;
                    if (c.go.activeSelf != on) c.go.SetActive(on);
                }
            }
            if (t >= nextLamp)
            {
                nextLamp = t + 0.15f;
                AssignLights();
            }
            if (t >= nextTraffic)
            {
                nextTraffic = t + 0.5f;
                RecycleTraffic();
            }
        }

        readonly List<int> picks = new List<int>();
        void AssignLights()
        {
            if (!LampsOn)
            {
                foreach (Light l in pool) if (l.gameObject.activeSelf) l.gameObject.SetActive(false);
                return;
            }
            picks.Clear();
            Vector3 p = Truck.position;
            Vector3 f = Truck.forward;
            // 前方を優先して近い柱を選ぶ
            List<KeyValuePair<float, int>> cand = new List<KeyValuePair<float, int>>();
            for (int i = 0; i < lampPos.Count; i++)
            {
                Vector3 d = lampPos[i] - p;
                float dist = d.magnitude;
                if (dist > 260f) continue;
                float ahead = Vector3.Dot(d, f);
                float score = dist - Mathf.Clamp(ahead, -40f, 120f) * 0.6f;
                cand.Add(new KeyValuePair<float, int>(score, i));
            }
            cand.Sort((a, b) => a.Key.CompareTo(b.Key));
            for (int k = 0; k < pool.Count; k++)
            {
                if (k < cand.Count)
                {
                    int i = cand[k].Value;
                    pool[k].transform.position = lampPos[i];
                    pool[k].color = StreetLight.TintLight(lampColor[i]);   // 環境の街灯の色（ナトリウム灯・LED）を混ぜる
                    if (!pool[k].gameObject.activeSelf) pool[k].gameObject.SetActive(true);
                }
                else if (pool[k].gameObject.activeSelf) pool[k].gameObject.SetActive(false);
            }
        }

        void RecycleTraffic()
        {
            foreach (Traffic tr in traffic)
            {
                if (tr.car == null || !tr.car.running) continue;
                float carS = tr.opposite ? tr.origin - tr.car.Traveled : tr.origin + tr.car.Traveled;
                float rel = carS - PlayerS;
                bool far = tr.opposite ? (rel < -250f || rel > 1900f) : (rel < -320f || rel > 1700f);
                if (!far) continue;
                float target = PlayerS + 600f + (float)rng.NextDouble() * 900f;
                float dist = tr.opposite ? tr.origin - target : target - tr.origin;
                if (dist < 0f) continue;
                // 道の終わりより先には置かない（短い区間で、行き止まりから逆向きに走る車が出ないように）
                if (!float.IsNaN(tr.end) && (tr.opposite ? target < tr.end + 40f : target > tr.end - 40f))
                {
                    tr.car.running = false;
                    tr.car.gameObject.SetActive(false);
                    continue;
                }
                tr.car.startDistance = dist;
                tr.car.ResetCar();
            }
        }
    }

    // =========================================================================
    // SA・PA の「給油」「休憩」の場所。トラックが中にいる間、GameManager が停車を見て処理する
    // =========================================================================
    public class ServiceZone : MonoBehaviour
    {
        public enum Kind { Rest, Fuel }
        public Kind kind;
        public string label;
        static ServiceZone current;
        static float lastStay = -10f;

        /// <summary>今トラックがいる給油・休憩の場所（いなければ null）。</summary>
        public static ServiceZone Current { get { return Time.time - lastStay < 0.25f ? current : null; } }

        public static ServiceZone Create(Transform parent, Vector3 center, Quaternion rot, Vector3 size, Kind kind, string label)
        {
            GameObject go = new GameObject(kind == Kind.Fuel ? "FuelZone" : "RestZone");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(center, rot);
            BoxCollider c = go.AddComponent<BoxCollider>();
            c.isTrigger = true;
            c.size = size;
            ServiceZone z = go.AddComponent<ServiceZone>();
            z.kind = kind;
            z.label = label;
            return z;
        }

        void OnTriggerStay(Collider other)
        {
            Rigidbody rb = other.attachedRigidbody;
            if (rb == null || rb.GetComponent<TruckController>() == null) return;
            // 給油の場所を優先（休憩の場所と重なっていても給油になる）
            if (current != null && current != this && current.kind == Kind.Fuel && kind == Kind.Rest && Time.time - lastStay < 0.05f) return;
            current = this;
            lastStay = Time.time;
        }
    }

    // =========================================================================
    // 首都高の材料（2車線の路面・一般道・ビルの窓）
    // =========================================================================
    public static class ShutoMats
    {
        static Material road2, street;
        static Material[] windows;
        public static Material Road2()
        {
            if (road2 != null) return road2;
            Texture2D em;
            Texture2D tex = MeshGen.RoadTextureHQ(8.4f, new[] { 0.6f, 7.8f }, new[] { 4.2f }, 5, out em);
            road2 = MeshGen.ApplyRoadSurface(Prim.MatTex(tex, Color.white, 1f, 0f, 0.22f, em), MeshGen.LastRoadNormal);
            return road2;
        }
        public static Material Street()
        {
            if (street != null) return street;
            Texture2D em;
            Texture2D tex = MeshGen.RoadTextureHQ(30f, new[] { 1.0f, 14.6f, 15.4f, 29f }, new[] { 5.5f, 10f, 20f, 24.5f }, 7, out em);
            street = MeshGen.ApplyRoadSurface(Prim.MatTex(tex, Color.white, 0.6f, 0f, 0.25f, em), MeshGen.LastRoadNormal);
            return street;
        }
        public class BuildingMats
        {
            public Material[] facade, shop, crown;
            public Material roof, unit, red;
        }
        static BuildingMats bmats;

        /// <summary>ビルの材料。壁にうっすら街の照り返しを足して、夜でも形が分かるようにする。</summary>
        public static BuildingMats Buildings()
        {
            if (bmats != null) return bmats;
            BuildingMats m = new BuildingMats();
            m.facade = new Material[8];
            // 外壁：ガラスに空が映り、窓が奥まって見える外壁（昼も夜も使える）
            for (int i = 0; i < 8; i++) m.facade[i] = FacadeKit.Make(i / 2, 101 + i * 13);
            m.shop = new Material[2];
            for (int i = 0; i < 2; i++)
            {
                Texture2D em;
                Texture2D tex = MeshGen.ShopTexture(55 + i * 31, out em);
                m.shop[i] = Prim.MatTex(tex, Color.white, 1.5f, 0f, 0.4f, em);
            }
            Texture2D ct = MeshGen.ConcreteTexture(9, new Color(0.52f, 0.52f, 0.53f));
            m.roof = Prim.MatTex(ct, Color.white, 0f, 0f, 0.15f);
            m.unit = Prim.MatTex(ct, new Color(1.2f, 1.2f, 1.22f), 0f, 0.2f, 0.45f);
            m.red = Prim.Mat(new Color(1f, 0.05f, 0.03f), 6f);
            m.crown = new[] { Prim.Mat(new Color(0.85f, 0.92f, 1f), 2.2f), Prim.Mat(new Color(1f, 0.82f, 0.55f), 2.0f) };
            bmats = m;
            return bmats;
        }

        static Material grass, cityGround;

        /// <summary>昼の地面（草地と畑と土）。</summary>
        public static Material Grass()
        {
            if (grass != null) return grass;
            grass = Prim.MatTex(GroundTexture(11, new Color(0.25f, 0.33f, 0.14f), new Color(0.38f, 0.36f, 0.22f), new Color(0.32f, 0.27f, 0.2f)), Color.white, 0f, 0f, 0.12f);
            return grass;
        }

        /// <summary>昼の街の地面（コンクリート・アスファルト・植え込み）。</summary>
        static readonly Material[] cityGrounds = new Material[3];

        /// <summary>Blender で作った下道の地面（Resources/Ground、96m 四方。道路・歩道・交差点・区画）。v = 0〜2 の模様違い。
        /// 無いときは今までの地面。</summary>
        public static Material CityGround(int v)
        {
            v = ((v % 3) + 3) % 3;
            if (cityGrounds[v] != null) return cityGrounds[v];
            Texture2D tex = Resources.Load<Texture2D>("Ground/ground_" + v);
            Texture2D nrm = Resources.Load<Texture2D>("Ground/ground_" + v + "_n");
            if (tex == null || nrm == null) return cityGrounds[v] = CityGround();
            tex.anisoLevel = 16;
            Material m = Prim.MatTex(tex, Color.white, 0f, 0f, 0.2f);
            if (m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", nrm);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (m.HasProperty("_SmoothnessTextureChannel"))
            {
                m.SetFloat("_SmoothnessTextureChannel", 1f);
                m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 1f);
            m.mainTextureScale = new Vector2(0.25f, 0.25f);      // 地形の UV は 24m ごと → 96m で 1 枚
            cityGrounds[v] = m;
            return m;
        }

        public static Material CityGround()
        {
            if (cityGround != null) return cityGround;
            // 下の街の地面：路地のアスファルト・歩道の平板・駐車場・マンホールなど（48m 四方で 1 枚）
            Texture2D tex = MeshGen.CityGroundTexture(12);
            cityGround = MeshGen.ApplyRoadSurface(Prim.MatTex(tex, Color.white, 0f, 0f, 0.18f), MeshGen.LastRoadNormal);
            cityGround.mainTextureScale = new Vector2(0.5f, 0.5f);      // 地形の UV は 24m ごとなので、半分にして 48m で 1 枚
            return cityGround;
        }

        static Texture2D GroundTexture(int seed, Color a, Color b, Color c)
        {
            const int n = 256;
            Color[] px = new Color[n * n];
            float ox = seed * 17.3f, oy = seed * 5.1f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // つなぎ目が出ないよう、周期的なノイズ（4 方向を混ぜる）
                    float u = x / (float)n, v = y / (float)n;
                    float f(float s) =>
                        Mathf.PerlinNoise(ox + u * s, oy + v * s) * (1 - u) * (1 - v) + Mathf.PerlinNoise(ox + (u - 1) * s, oy + v * s) * u * (1 - v)
                        + Mathf.PerlinNoise(ox + u * s, oy + (v - 1) * s) * (1 - u) * v + Mathf.PerlinNoise(ox + (u - 1) * s, oy + (v - 1) * s) * u * v;
                    float m1 = f(3f), m2 = f(9f), m3 = f(31f);
                    Color col = Color.Lerp(a, b, Mathf.SmoothStep(0.35f, 0.65f, m1));
                    col = Color.Lerp(col, c, Mathf.SmoothStep(0.55f, 0.75f, m2) * 0.6f);
                    float d = (m3 - 0.5f) * 0.12f;
                    px[y * n + x] = new Color(col.r + d, col.g + d, col.b + d, 1f);
                }
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            t.SetPixels(px);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;
            t.Apply(true);
            return t;
        }

        public static Material[] Windows()
        {
            if (windows != null) return windows;
            windows = new Material[3];
            for (int i = 0; i < 3; i++)
            {
                Texture2D em;
                Texture2D tex = MeshGen.WindowTexture(31 + i * 7, 0.35f + i * 0.12f, out em);
                windows[i] = Prim.MatTex(tex, Color.white, 1.3f, 0f, 0.35f, em);
            }
            return windows;
        }
    }

    // =========================================================================
    // 首都高3号沿いの実在の建物
    //   出典：3D都市モデル（Project PLATEAU）東京都23区（国土交通省）を
    //         インディゴ株式会社がベクトルタイルにしたもの（CC BY 4.0）を加工
    // =========================================================================
    [Serializable]
    public class ShutoBuildingsJson
    {
        public int count;
        public int[] idx;          // 近い道路の点
        public float[] lat, rad, h, along; // 道路からの横の距離（データの向きで右が正）・大きさ・高さ・道に沿ったずれ
        public int[] start;
        public float[] x, z;
    }

    public class ShutoBuildingSet
    {
        static ShutoBuildingsJson data;
        struct Item { public int k; public float s, lat; public bool l2; }

        // ---- PLATEAU LOD2（屋根の形まである建物。一部は外壁の写真付き）----
        // 出典：国土交通省 Project PLATEAU（港区・渋谷区・目黒区・世田谷区 建築物モデル LOD2, 2025）
        class L2B
        {
            public int idx, style, tex, nv, nWall, nRoof, nTex, nShop, vOff;
            public float along, cx, cz, h;
            public Vector2[] hull;
        }
        static List<L2B> l2;
        static byte[] l2bytes;
        static Dictionary<int, Material> l2TexMats = new Dictionary<int, Material>();

        static void LoadL2()
        {
            if (l2 != null) return;
            l2 = new List<L2B>();
            TextAsset ta = Resources.Load<TextAsset>("Highways/shuto3_lod2");
            if (ta == null) return;
            // gzip で縮めて入れてある
            using (var gz = new System.IO.Compression.GZipStream(new System.IO.MemoryStream(ta.bytes), System.IO.Compression.CompressionMode.Decompress))
            using (var ms = new System.IO.MemoryStream())
            {
                gz.CopyTo(ms);
                l2bytes = ms.ToArray();
            }
            Resources.UnloadAsset(ta);
            using (var br = new System.IO.BinaryReader(new System.IO.MemoryStream(l2bytes)))
            {
                string magic = new string(br.ReadChars(4));
                bool v3 = magic == "L2B3";        // 3 版：1 階の店舗の面がある
                if (magic != "L2B2" && !v3) return;
                int n = br.ReadInt32();
                br.ReadInt32();
                for (int i = 0; i < n; i++)
                {
                    L2B b = new L2B();
                    b.idx = br.ReadInt32(); b.along = br.ReadSingle(); b.cx = br.ReadSingle(); b.cz = br.ReadSingle(); b.h = br.ReadSingle();
                    b.style = br.ReadSByte(); b.tex = br.ReadInt16();
                    int nh = br.ReadUInt16();
                    b.hull = new Vector2[nh];
                    for (int q = 0; q < nh; q++) b.hull[q] = new Vector2(br.ReadSingle(), br.ReadSingle());
                    b.nv = br.ReadUInt16(); b.nWall = br.ReadUInt16(); b.nRoof = br.ReadUInt16(); b.nTex = br.ReadUInt16();
                    if (v3) b.nShop = br.ReadUInt16();
                    b.vOff = (int)br.BaseStream.Position;
                    br.BaseStream.Position += b.nv * 13 + (b.nWall + b.nRoof + b.nTex + b.nShop) * 2;
                    l2.Add(b);
                }
            }
        }

        // LOD2 の外壁：5 種類（事務所・マンション・ガラス張り・雑居ビル・戸建て）× 色違い 3 つ
        static Material[] l2Facades;
        static Material L2Facade(int style, int variant)
        {
            if (l2Facades == null)
            {
                l2Facades = new Material[15];
                for (int i = 0; i < 15; i++) l2Facades[i] = FacadeKit.Make(i / 3, 401 + i * 17);
            }
            return l2Facades[Mathf.Clamp(style, 0, 4) * 3 + variant % 3];
        }

        static Material L2TexMat(int id)
        {
            Material m;
            if (l2TexMats.TryGetValue(id, out m)) return m;
            Texture2D t = Resources.Load<Texture2D>("Highways/lod2tex/lod2tex_" + id.ToString("000"));
            if (t != null) { t.mipMapBias = -0.6f; t.anisoLevel = 8; }   // 遠くで隣の写真と混ざって見えないよう、少しくっきり
            m = t != null ? Prim.MatTex(t, Color.white, 0f, 0f, 0.12f) : ShutoMats.Buildings().roof;
            l2TexMats[id] = m;
            return m;
        }

        /// <summary>法線つきの入れ物（LOD2 用）。</summary>
        class Acc2
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> u = new List<Vector2>();
            public readonly List<int> t = new List<int>();
        }
        readonly List<Item> items = new List<Item>();
        Func<float, float, float> ground;

        public static ShutoBuildingSet Create(HighwayRoute R, RoadPath M, Func<float, float> loc, float dir, float L,
            Func<float, float, float> ground, Func<float, float, float, bool> blocked, Vector3 avoid)
        {
            if (data == null)
            {
                TextAsset ta = Resources.Load<TextAsset>("Highways/shuto3_buildings");
                if (ta == null) return null;
                data = JsonUtility.FromJson<ShutoBuildingsJson>(ta.text);
            }
            ShutoBuildingSet set = new ShutoBuildingSet();
            set.ground = ground;
            LoadL2();
            int l2InRange = 0, l2Placed = 0;
            // LOD2 の建物（道の近く）
            for (int k = 0; k < l2.Count; k++)
            {
                L2B lb = l2[k];
                int i = Mathf.Clamp(lb.idx, 0, R.N - 1);
                float s0 = loc(R.S[i] + lb.along);
                if (s0 < -60f || s0 > L + 60f) continue;
                l2InRange++;
                Vector3 c = new Vector3(lb.cx, 0f, lb.cz);
                if ((c.x - avoid.x) * (c.x - avoid.x) + (c.z - avoid.z) * (c.z - avoid.z) < 120f * 120f) continue;
                float s, lat;
                if (!Place(M, L, blocked, s0, c, lb.hull, out s, out lat)) continue;
                set.items.Add(new Item { k = k, s = s, lat = lat, l2 = true });
                l2Placed++;
            }
            Debug.Log("[PLATEAU LOD2] 読み込み " + l2.Count + " 棟 / 区間内 " + l2InRange + " 棟 / 配置 " + l2Placed + " 棟");
            bool hasAlong = data.along != null && data.along.Length == data.count;
            for (int k = 0; k < data.count; k++)
            {
                int i = Mathf.Clamp(data.idx[k], 0, R.N - 1);
                // 道に沿った位置の見当（データの向きで前後のずれを足す。始点より手前の建物もある）
                float ds = R.S[i] + (hasAlong ? data.along[k] : 0f);
                float s0 = loc(ds);
                if (s0 < -60f || s0 > L + 60f) continue;
                int a = data.start[k], b = data.start[k + 1];
                Vector3 c = Vector3.zero;
                for (int q = a; q < b; q++) c += new Vector3(data.x[q], 0f, data.z[q]);
                c /= Mathf.Max(1, b - a);
                if ((c.x - avoid.x) * (c.x - avoid.x) + (c.z - avoid.z) * (c.z - avoid.z) < 120f * 120f) continue;
                // 実際の走る道（ランプの手前の延長部分も含む）に対して、建物の位置を測り直す
                float s = s0, best = float.MaxValue;
                for (float t = s0 - 40f; t <= s0 + 40f; t += 2f)
                {
                    float tt = Mathf.Clamp(t, 0f, L);
                    Vector3 p = M.Point(tt, 0f);
                    float d = (p.x - c.x) * (p.x - c.x) + (p.z - c.z) * (p.z - c.z);
                    if (d < best) { best = d; s = tt; }
                }
                if (s <= 1f || s >= L - 1f) continue;
                Vector3 pos, tan, rgt;
                M.Sample(s, out pos, out tan, out rgt);
                tan.y = 0f; tan.Normalize(); rgt.y = 0f; rgt.Normalize();
                Vector3 rel = c - new Vector3(pos.x, 0f, pos.z);
                float lat = Vector3.Dot(rel, rgt);
                s += Vector3.Dot(rel, tan);
                // 建物の角と辺の中点が、道路・ランプ・物流センターにかかっていないか調べる
                bool hit = blocked(s, lat, 0f);
                for (int q = a; q < b && !hit; q++)
                {
                    int q1 = q + 1 < b ? q + 1 : a;
                    for (int m = 0; m < 2 && !hit; m++)
                    {
                        Vector3 v = m == 0 ? new Vector3(data.x[q], 0f, data.z[q]) : new Vector3((data.x[q] + data.x[q1]) * 0.5f, 0f, (data.z[q] + data.z[q1]) * 0.5f);
                        Vector3 dv = v - c;
                        hit = blocked(s + Vector3.Dot(dv, tan), lat + Vector3.Dot(dv, rgt), 0f);
                    }
                }
                if (hit) continue;
                set.items.Add(new Item { k = k, s = s, lat = lat });
            }
            set.items.Sort((p, q) => p.s.CompareTo(q.s));
            return set;
        }

        /// <summary>建物の位置を走る道に対して測り、道路・ランプにかからないか調べる（LOD2 用）。</summary>
        static bool Place(RoadPath M, float L, Func<float, float, float, bool> blocked, float s0, Vector3 c, Vector2[] ring, out float s, out float lat)
        {
            s = s0; lat = 0f;
            float best = float.MaxValue;
            for (float t = s0 - 40f; t <= s0 + 40f; t += 2f)
            {
                float tt = Mathf.Clamp(t, 0f, L);
                Vector3 p = M.Point(tt, 0f);
                float d = (p.x - c.x) * (p.x - c.x) + (p.z - c.z) * (p.z - c.z);
                if (d < best) { best = d; s = tt; }
            }
            if (s <= 1f || s >= L - 1f) return false;
            Vector3 pos, tan, rgt;
            M.Sample(s, out pos, out tan, out rgt);
            tan.y = 0f; tan.Normalize(); rgt.y = 0f; rgt.Normalize();
            Vector3 rel = c - new Vector3(pos.x, 0f, pos.z);
            lat = Vector3.Dot(rel, rgt);
            s += Vector3.Dot(rel, tan);
            if (blocked(s, lat, 0f)) return false;
            for (int q = 0; q < ring.Length; q++)
            {
                Vector2 a = ring[q], b = ring[(q + 1) % ring.Length];
                for (int m = 0; m < 3; m++)
                {
                    Vector2 v = m == 0 ? a : (m == 1 ? (a + b) * 0.5f : a * 0.75f + b * 0.25f);
                    Vector3 dv = new Vector3(v.x - c.x, 0f, v.y - c.z);
                    if (blocked(s + Vector3.Dot(dv, tan), lat + Vector3.Dot(dv, rgt), 0f)) return false;
                }
            }
            return true;
        }

        /// <summary>LOD2 の建物をまとめて作る（外壁の写真のある建物は写真、無い建物は作った外壁）。</summary>
        void BuildL2(Transform parent, List<Item> list, string name)
        {
            if (list.Count == 0 || l2bytes == null) return;
            ShutoMats.BuildingMats bm = ShutoMats.Buildings();
            Acc2[] fac = new Acc2[15];
            for (int i = 0; i < fac.Length; i++) fac[i] = new Acc2();
            Acc2[] shops = { new Acc2(), new Acc2() };
            Acc2 roof = new Acc2();
            Dictionary<int, Acc2> tex = new Dictionary<int, Acc2>();
            byte[] d = l2bytes;
            foreach (Item it in list)
            {
                L2B b = l2[it.k];
                float gy = ground(it.s, it.lat) - 0.25f;
                uint hs = (uint)(it.k * 2654435761u);
                int style = Mathf.Clamp(b.style, 0, 4);
                Acc2 wall = fac[style * 3 + (int)(hs % 3)];
                Acc2 shopAcc = shops[(int)((hs >> 4) % 2)];
                Acc2 tx = null;
                if (b.tex >= 0 && b.nTex > 0 && !tex.TryGetValue(b.tex, out tx)) { tx = new Acc2(); tex[b.tex] = tx; }
                // 頂点：位置 int16×3（2cm 単位、建物の中心と足元から）、法線 int8×3、UV half×2
                Vector3[] vv = new Vector3[b.nv];
                Vector3[] nn = new Vector3[b.nv];
                Vector2[] uu = new Vector2[b.nv];
                int o = b.vOff;
                for (int q = 0; q < b.nv; q++)
                {
                    short px = BitConverter.ToInt16(d, o), py = BitConverter.ToInt16(d, o + 2), pz = BitConverter.ToInt16(d, o + 4);
                    vv[q] = new Vector3(b.cx + px * 0.02f, gy + py * 0.02f, b.cz + pz * 0.02f);
                    nn[q] = new Vector3((sbyte)d[o + 6], (sbyte)d[o + 7], (sbyte)d[o + 8]) / 127f;
                    uu[q] = new Vector2(Mathf.HalfToFloat(BitConverter.ToUInt16(d, o + 9)), Mathf.HalfToFloat(BitConverter.ToUInt16(d, o + 11)));
                    o += 13;
                }
                int io = b.vOff + b.nv * 13;
                AddL2(wall, vv, nn, uu, d, io, b.nWall); io += b.nWall * 2;
                AddL2(roof, vv, nn, uu, d, io, b.nRoof); io += b.nRoof * 2;
                if (tx != null) AddL2(tx, vv, nn, uu, d, io, b.nTex);
                io += b.nTex * 2;
                AddL2(shopAcc, vv, nn, uu, d, io, b.nShop);
            }
            for (int i = 0; i < fac.Length; i++) Emit2(name + "Wall", parent, fac[i], L2Facade(i / 3, i % 3));
            for (int i = 0; i < shops.Length; i++) Emit2(name + "Shop", parent, shops[i], bm.shop[i]);
            Emit2(name + "Roof", parent, roof, bm.roof);
            foreach (KeyValuePair<int, Acc2> kv in tex) Emit2(name + "Photo", parent, kv.Value, L2TexMat(kv.Key));
        }

        static void AddL2(Acc2 acc, Vector3[] vv, Vector3[] nn, Vector2[] uu, byte[] d, int io, int count)
        {
            if (count == 0) return;
            // この建物で使う頂点だけを入れ物へ写す
            Dictionary<int, int> map = new Dictionary<int, int>();
            for (int q = 0; q < count; q++)
            {
                int vi = BitConverter.ToUInt16(d, io + q * 2);
                int ni;
                if (!map.TryGetValue(vi, out ni))
                {
                    ni = acc.v.Count;
                    acc.v.Add(vv[vi]); acc.n.Add(nn[vi]); acc.u.Add(uu[vi]);
                    map[vi] = ni;
                }
                acc.t.Add(ni);
            }
        }

        static void Emit2(string name, Transform parent, Acc2 acc, Material mat)
        {
            if (acc.v.Count == 0) return;
            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(acc.v);
            mesh.SetNormals(acc.n);
            mesh.SetUVs(0, acc.u);
            mesh.SetTriangles(acc.t, 0);
            mesh.RecalculateBounds();
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---- 形を作る材料ごとの入れ物 ----
        class Acc
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector2> u = new List<Vector2>();
            public readonly List<int> t = new List<int>();
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                // a=左下 b=右下 c=右上 d=左上（表から見て）
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                u.Add(ua); u.Add(ub); u.Add(uc); u.Add(ud);
                t.Add(i); t.Add(i + 3); t.Add(i + 2);
                t.Add(i); t.Add(i + 2); t.Add(i + 1);
            }
            public void Box(Vector3 c, Vector3 size, float yaw)
            {
                Quaternion r = Quaternion.Euler(0f, yaw, 0f);
                Vector3 h = size * 0.5f;
                Func<float, float, float, Vector3> P = (x, y, z) => c + r * new Vector3(x * h.x, y * h.y, z * h.z);
                Vector2 z0 = Vector2.zero, x1 = new Vector2(size.x / 4f, 0f), y1 = new Vector2(0f, size.y / 4f), xy = new Vector2(size.x / 4f, size.y / 4f);
                Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), z0, x1, xy, y1);   // 手前
                Quad(P(1, -1, 1), P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), z0, x1, xy, y1);       // 奥
                Quad(P(-1, -1, 1), P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), z0, x1, xy, y1);   // 左
                Quad(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), z0, x1, xy, y1);       // 右
                Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), z0, x1, xy, y1);       // 上
            }
        }

        /// <summary>この範囲（チャンク）の低い建物を作る。高い建物は BuildSkyline でまとめて作る。</summary>
        public void BuildChunk(Transform parent, float c0, float c1)
        {
            List<Item> list = new List<Item>();
            List<Item> l2list = new List<Item>();
            foreach (Item it in items)
            {
                if (it.s < c0) continue;
                if (it.s >= c1) break;
                if (it.l2) { if (l2[it.k].h < SkylineH) l2list.Add(it); }
                else if (data.h[it.k] < SkylineH) list.Add(it);
            }
            BuildSet(parent, list, "PlateauBldg");
            BuildL2(parent, l2list, "PlateauLod2");
        }

        /// <summary>高い建物は遠くからも見えるよう、走っている間ずっと表示しておく。</summary>
        public void BuildSkyline(Transform root)
        {
            List<Item> list = new List<Item>();
            List<Item> l2list = new List<Item>();
            foreach (Item it in items)
            {
                if (it.l2) { if (l2[it.k].h >= SkylineH) l2list.Add(it); }
                else if (data.h[it.k] >= SkylineH) list.Add(it);
            }
            Transform t = new GameObject("PlateauSkyline").transform;
            t.SetParent(root, false);
            BuildSet(t, list, "PlateauTower");
            // LOD2 の高いビルは、多いので 1000 棟ずつに分けて作る
            for (int i = 0; i < l2list.Count; i += 1000)
                BuildL2(t, l2list.GetRange(i, Mathf.Min(1000, l2list.Count - i)), "PlateauLod2Tower");
        }

        const float SkylineH = 40f;

        void BuildSet(Transform parent, List<Item> list, string name)
        {
            ShutoMats.BuildingMats bm = ShutoMats.Buildings();
            Acc[] fac = new Acc[bm.facade.Length];
            for (int i = 0; i < fac.Length; i++) fac[i] = new Acc();
            Acc[] shop = { new Acc(), new Acc() };
            Acc roof = new Acc(), unit = new Acc(), red = new Acc();
            Acc[] crown = { new Acc(), new Acc() };
            List<Vector2> poly = new List<Vector2>();
            foreach (Item it in list)
            {
                int k = it.k;
                int a = data.start[k], b = data.start[k + 1];
                int n = b - a;
                if (n < 3) continue;
                float h = data.h[k];
                uint hs = (uint)(k * 2654435761u);
                float r01 = (hs % 1000) / 1000f, r02 = ((hs / 1000) % 1000) / 1000f;
                float y0 = ground(it.s, it.lat) - 1.2f;
                float gl = y0 + 1.2f;                          // 地面の高さ
                float top = gl + h;
                float para = h >= 6f ? 0.9f : 0.3f;            // 屋上のふちの立ち上がり
                // 建物の種類（高さで変える）：0=事務所 1=マンション 2=ガラス張り 3=古い雑居ビル
                int style;
                if (h >= 60f) style = r01 < 0.65f ? 2 : 0;
                else if (h >= 25f) style = r01 < 0.35f ? 0 : (r01 < 0.65f ? 1 : 2);
                else if (h >= 10f) style = r01 < 0.45f ? 1 : (r01 < 0.8f ? 0 : 3);
                else style = r01 < 0.55f ? 3 : 1;
                Acc wall = fac[(style * 2 + (r02 < 0.5f ? 0 : 1)) % fac.Length];
                bool hasShop = h >= 7f && Mathf.Abs(it.lat) < 160f && style != 1 || (style == 1 && r02 < 0.3f && h >= 7f);
                float shopH = hasShop ? 4.2f : 0f;
                Acc sh = shop[(int)(hs % 2)];
                float uo = r02 * 7f;
                poly.Clear();
                for (int i = a; i < b; i++) poly.Add(new Vector2(data.x[i], data.z[i]));
                float run = 0f;
                for (int i = 0; i < n; i++)
                {
                    Vector2 p0 = poly[i], p1 = poly[(i + 1) % n];
                    float len = Vector2.Distance(p0, p1);
                    Vector3 A0 = new Vector3(p0.x, 0f, p0.y), A1 = new Vector3(p1.x, 0f, p1.y);
                    Func<Vector3, float, Vector3> Y = (q, y) => new Vector3(q.x, y, q.z);
                    float fy0 = gl + shopH;
                    if (hasShop)
                        sh.Quad(Y(A0, y0), Y(A1, y0), Y(A1, fy0), Y(A0, fy0),
                            new Vector2(run / 24f, -1.2f / shopH), new Vector2((run + len) / 24f, -1.2f / shopH), new Vector2((run + len) / 24f, 1f), new Vector2(run / 24f, 1f));
                    float wy0 = hasShop ? fy0 : y0;
                    // 窓の段は屋上にそろえる（一番上は腰壁で終わる）
                    float vt = 1f + 16f / 512f, vb = vt - (top + para - wy0) / 28f;
                    float u0 = run / 28.8f + uo, u1 = (run + len) / 28.8f + uo;
                    wall.Quad(Y(A0, wy0), Y(A1, wy0), Y(A1, top + para), Y(A0, top + para),
                        new Vector2(u0, vb), new Vector2(u1, vb), new Vector2(u1, vt), new Vector2(u0, vt));
                    // 屋上のふちの内側（上から見たときに穴に見えないように）
                    roof.Quad(Y(A1, top), Y(A0, top), Y(A0, top + para), Y(A1, top + para),
                        new Vector2(0f, 0f), new Vector2(len / 6f, 0f), new Vector2(len / 6f, 0.15f), new Vector2(0f, 0.15f));
                    // 高いビルの最上部の明かりの帯
                    if (h >= 80f && len > 3f)
                    {
                        Vector2 nrm = new Vector2(p1.y - p0.y, -(p1.x - p0.x)).normalized * 0.12f;
                        Vector3 o = new Vector3(nrm.x, 0f, nrm.y);
                        crown[(int)(hs / 7 % 2)].Quad(Y(A0, top - 2.4f) + o, Y(A1, top - 2.4f) + o, Y(A1, top - 1.3f) + o, Y(A0, top - 1.3f) + o,
                            Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                    }
                    run += len;
                }
                // 屋上
                int rb = roof.v.Count;
                foreach (Vector2 q in poly) { roof.v.Add(new Vector3(q.x, top, q.y)); roof.u.Add(q / 9f); }
                foreach (int ti in EarClip(poly)) roof.t.Add(rb + ti);
                // 屋上の設備（室外機・エレベーター室・給水タンク）
                float area = Area(poly);
                Vector2 cen = Vector2.zero;
                foreach (Vector2 q in poly) cen += q;
                cen /= n;
                if (h >= 8f && area > 120f)
                {
                    int count = 1 + (area > 600f ? 1 : 0) + (area > 1500f ? 1 : 0) + (h >= 40f ? 1 : 0);
                    float rad = Mathf.Sqrt(area) * 0.3f;
                    System.Random rng = new System.Random(k);
                    Vector2 e0 = poly[1] - poly[0];
                    float yaw = Mathf.Atan2(e0.x, e0.y) * Mathf.Rad2Deg;
                    for (int q = 0; q < count; q++)
                    {
                        Vector2 c = cen + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * rad;
                        float w = 2.5f + (float)rng.NextDouble() * Mathf.Min(6f, rad), d = 2f + (float)rng.NextDouble() * Mathf.Min(5f, rad);
                        float hh = q == 0 && h >= 25f ? 3.6f : 1.2f + (float)rng.NextDouble() * 1.6f;
                        if (!Inside(poly, c) || !Inside(poly, c + new Vector2(w, d) * 0.5f) || !Inside(poly, c - new Vector2(w, d) * 0.5f)) continue;
                        unit.Box(new Vector3(c.x, top + hh * 0.5f, c.y), new Vector3(w, hh, d), yaw);
                    }
                }
                // 航空障害灯（高いビルの角に赤い灯）
                if (h >= 45f)
                {
                    int ia = 0, ib = 0;
                    float best = 0f;
                    for (int i = 0; i < n; i++)
                        for (int j = i + 1; j < n; j++)
                        {
                            float d2 = (poly[i] - poly[j]).sqrMagnitude;
                            if (d2 > best) { best = d2; ia = i; ib = j; }
                        }
                    red.Box(new Vector3(poly[ia].x, top + para + 0.35f, poly[ia].y), new Vector3(0.6f, 0.6f, 0.6f), 0f);
                    red.Box(new Vector3(poly[ib].x, top + para + 0.35f, poly[ib].y), new Vector3(0.6f, 0.6f, 0.6f), 0f);
                }
            }
            for (int i = 0; i < fac.Length; i++) Emit(name + "Wall", parent, fac[i], bm.facade[i]);
            Emit(name + "Shop", parent, shop[0], bm.shop[0]);
            Emit(name + "Shop", parent, shop[1], bm.shop[1]);
            Emit(name + "Roof", parent, roof, bm.roof);
            Emit(name + "Unit", parent, unit, bm.unit);
            Emit(name + "Red", parent, red, bm.red);
            Emit(name + "Crown", parent, crown[0], bm.crown[0]);
            Emit(name + "Crown", parent, crown[1], bm.crown[1]);
        }

        static float Area(List<Vector2> p)
        {
            float a = 0f;
            for (int i = 0; i < p.Count; i++) { Vector2 q = p[i], r = p[(i + 1) % p.Count]; a += q.x * r.y - r.x * q.y; }
            return Mathf.Abs(a) * 0.5f;
        }

        static bool Inside(List<Vector2> p, Vector2 q)
        {
            bool c = false;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
                if (((p[i].y > q.y) != (p[j].y > q.y)) && (q.x < (p[j].x - p[i].x) * (q.y - p[i].y) / (p[j].y - p[i].y) + p[i].x)) c = !c;
            return c;
        }

        static void Emit(string name, Transform parent, Acc acc, Material mat)
        {
            if (acc.v.Count == 0) return;
            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(acc.v);
            mesh.SetUVs(0, acc.u);
            mesh.SetTriangles(acc.t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>反時計回り（上から見て）の多角形を三角形に分ける。返す順は上から見えるように時計回り。</summary>
        static List<int> EarClip(List<Vector2> p)
        {
            List<int> res = new List<int>();
            int n = p.Count;
            List<int> idx = new List<int>();
            for (int i = 0; i < n; i++) idx.Add(i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < n * n)
            {
                bool cut = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int ia = idx[(i + idx.Count - 1) % idx.Count], ib = idx[i], ic = idx[(i + 1) % idx.Count];
                    Vector2 A = p[ia], B = p[ib], C = p[ic];
                    float cross = (B.x - A.x) * (C.y - A.y) - (B.y - A.y) * (C.x - A.x);
                    if (cross <= 1e-6f) continue;
                    bool inside = false;
                    foreach (int o in idx)
                    {
                        if (o == ia || o == ib || o == ic) continue;
                        if (InTri(p[o], A, B, C)) { inside = true; break; }
                    }
                    if (inside) continue;
                    res.Add(ia); res.Add(ic); res.Add(ib);
                    idx.RemoveAt(i);
                    cut = true;
                    break;
                }
                if (!cut) break;
            }
            if (idx.Count == 3) { res.Add(idx[0]); res.Add(idx[2]); res.Add(idx[1]); }
            else if (idx.Count > 3)
                for (int i = 1; i + 1 < idx.Count; i++) { res.Add(idx[0]); res.Add(idx[i + 1]); res.Add(idx[i]); }
            return res;
        }

        static bool InTri(Vector2 q, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (q.x - b.x) * (a.y - b.y) - (a.x - b.x) * (q.y - b.y);
            float d2 = (q.x - c.x) * (b.y - c.y) - (b.x - c.x) * (q.y - c.y);
            float d3 = (q.x - a.x) * (c.y - a.y) - (c.x - a.x) * (q.y - a.y);
            bool neg = d1 < 0f || d2 < 0f || d3 < 0f, pos = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(neg && pos);
        }
    }
}
