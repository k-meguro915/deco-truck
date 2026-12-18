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
        // つないだ路線（Tools/highway/c2_composite.py）：沿道の建物（PLATEAU）の点の番号のずらし（bldLo〜bldHi の点だけ）と、
        // 反対車線を作る所（この番号より前の点には作らない）
        public int bldIdxOffset, bldLo, bldHi, oppFrom;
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
        /// <summary>読み込んだ Resources の名前（分かれ道のデータを引くのに使う）。</summary>
        public string Resource;

        public float Length { get { return S[N - 1]; } }

        /// <summary>データの距離 s に反対車線があるか（つないだ路線のループ・C2 には作らない）。</summary>
        public bool OppAt(float s) { return Raw == null || Raw.oppFrom <= 0 || s >= S[Mathf.Clamp(Raw.oppFrom, 0, N - 1)] - 0.5f; }

        /// <summary>沿道の建物のデータの点の番号を、この路線の番号にする（この路線に無い所なら -1）。</summary>
        public int BuildingIndex(int idx)
        {
            if (Raw == null || Raw.bldHi <= 0) return Mathf.Clamp(idx, 0, N - 1);
            if (idx < Raw.bldLo || idx > Raw.bldHi) return -1;
            return Mathf.Clamp(idx + Raw.bldIdxOffset, 0, N - 1);
        }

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
            r.Resource = resource;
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
        const float CityLift = 1.2f;                       // 街の中で、道が地面よりこれ以上高ければ地面を持ち上げず橋脚で支える
        const float Pre = 560f;                            // 入口IC より手前に作る長さ
        const float Post = 820f;                           // 出口IC より先に作る長さ
        const float ChunkLen = 400f;
        // 照明柱：位置を決める刻み（首都高はこの 5 倍 = 30m、東名は 6 倍 = 36m おき）・照明を付ける街の度合い・JCT の前後の距離
        const float LampStep = 6f;
        const float LampUrban = 0.3f;
        const float LampNearJoint = 500f;
        static readonly Color LampWarm = new Color(1f, 0.87f, 0.66f);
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
            public int tollYen;             // 高速料金（大型車・ETC。出口の料金所で精算）
            public float jamDelaySec;       // 事故・渋滞で遅れるぶん（秒）。届け先が納期を延ばしてくれる
            public readonly List<RestStop> rests = new List<RestStop>();
            public readonly List<JctInfo> jcts = new List<JctInfo>();   // この区間の、分かれ道のある JCT（走る順）
        }

        /// <summary>分かれ道のある JCT（走行イベント「新人の道案内」などに使う）。</summary>
        public class JctInfo
        {
            public string name;             // 「海老名JCT」など
            public float s;                 // 分かれ目（この区間の距離）
            public int side;                // 分かれる側（-1 = 左、1 = 右）
            public string mainText;         // まっすぐ行く方面（「東名 名古屋」など）
            public string wrongText;        // 分かれていく方面（「圏央道 八王子・茅ヶ崎」など）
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

        /// <summary>
        /// 高速料金（大型車・ETC）のめやす。首都高は距離制（上限あり）、東名・名神は「150円＋24.6円/km」に大型車の 1.65 倍と消費税。
        /// </summary>
        /// <summary>テスト用：0 以上なら事故・渋滞の種類を固定する（-1 でふだんどおり）。</summary>
        public static int DebugIncident = -1;

        static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();
        /// <summary>一度作った模様は覚えておく（2 便目からは作り直さない）。</summary>
        static Texture2D CachedTex(string key, Func<Texture2D> make)
        {
            Texture2D tx;
            if (texCache.TryGetValue(key, out tx) && tx != null) return tx;
            tx = make();
            texCache[key] = tx;
            return tx;
        }

        public static int TollYen(HighwayRoute R, int fromJ, int toJ)
        {
            HighwayRoute.Joint A = R.Joints[fromJ], B = R.Joints[toJ];
            float dir = B.s >= A.s ? 1f : -1f;
            float sIn = A.InS(dir), sOut = B.OutS(dir);
            float lo = Mathf.Min(sIn, sOut), hi = Mathf.Max(sIn, sOut);
            float shutoEnd = R.ShutoN > 0 ? R.ShutoEnd : lo;
            float kmShuto = R.ShutoN > 0 && lo < shutoEnd ? R.RealKmBetween(lo, Mathf.Min(hi, shutoEnd)) : 0f;
            float kmNexco = hi > shutoEnd ? R.RealKmBetween(Mathf.Max(lo, shutoEnd), hi) : 0f;
            int fee = 0;
            if (kmShuto > 0.01f) fee += Mathf.Clamp(Mathf.RoundToInt((500f + 55f * kmShuto) / 10f) * 10, 650, 2600);
            if (kmNexco > 0.01f) fee += Mathf.RoundToInt((150f + 24.6f * kmNexco) * 1.65f * 1.1f / 10f) * 10;
            return fee;
        }

        public static Result Build(Transform parent, HighwayRoute R, int fromJ, int toJ, Material mainRoad, Material rampRoad)
        {
            HighwayRoute.Joint A = R.Joints[fromJ], B = R.Joints[toJ];
            float dir = B.s >= A.s ? 1f : -1f;
            // 向き別の入口・出口の位置と、左右（首都高は右側の出入口もある）
            float sIn = A.InS(dir), sOut = B.OutS(dir);
            int sideA = A.InSide(dir) == 0 ? -1 : A.InSide(dir);
            int sideB = B.OutSide(dir) == 0 ? -1 : B.OutSide(dir);
            bool shutoA = R.IsShuto(sIn), shutoB = R.IsShuto(sOut);
            float eLen = 430f;                          // 入口ランプの長さ（下の道から上がる）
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
            // データのつなぎ目（首都高と東名の境の東京IC など）に急な折れ目があると、ランプの終わりで道が急に向きを変え、
            // 自動運転のトラックが壁に当たっていた。折れ目のまわりだけをならす
            SmoothKinks(ctrl, 60f, "本線");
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
            res.tollYen = TollYen(R, fromJ, toJ);

            // ---- マテリアル ----
            bt.Mark("中心線");
            Material concrete = Prim.MatTex(CachedTex("concrete3", () => MeshGen.ConcreteTexture(3, new Color(0.42f, 0.42f, 0.44f))), Color.white, 0f, 0f, 0.25f);
            Material deck = Prim.MatTex(CachedTex("concrete4", () => MeshGen.ConcreteTexture(4, new Color(0.24f, 0.24f, 0.26f))), Color.white, 0f, 0f, 0.2f);
            // トンネルの壁はナトリウム灯に照らされた色に（少し自分で光らせて、壁があると分かるように）
            Material tunnelWall = Prim.MatTex(CachedTex("concrete6", () => MeshGen.ConcreteTexture(6, new Color(0.5f, 0.42f, 0.3f))), new Color(1f, 0.8f, 0.55f), 0.18f, 0f, 0.35f);
            Material soundWall = Prim.MatTex(CachedTex("soundwall", () => MeshGen.SoundWallTexture()), Color.white, 0f, 0.3f, 0.75f);
            bt.Mark("壁・床の模様");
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
            // 実写のアスファルトの細かい粒（ambientCG・CC0）を、路面に重ねる（白線や継ぎ目の模様はそのまま）
            AsphaltDetail(mainRoad, "asphalt_hw", 4.2f, 5.7f, 1.55f);
            AsphaltDetail(road2, "asphalt_hw", 2.4f, 5.7f, 1.55f);
            AsphaltDetail(rampRoad, "asphalt_hw", 2.0f, 5.7f, 1.55f);
            AsphaltDetail(streetMat, "asphalt_st", 8.5f, 5.7f, 1.5f);
            bt.Mark("首都高の路面");
            Material walkMat = Prim.Mat(new Color(0.26f, 0.26f, 0.27f), 0f, 0f, 0.2f);
            Material[] winMats = ShutoMats.Windows();
            bt.Mark("窓の模様");
            Material roofMat = Prim.Mat(new Color(0.13f, 0.13f, 0.14f), 0f, 0f, 0.15f);
            Material carHead = Prim.Mat(new Color(1f, 0.95f, 0.85f), 4f), carTail = Prim.Mat(new Color(1f, 0.08f, 0.05f), 4f);
            CityKit.SetMaterial("Kit_Concrete", concrete);
            CityKit.SetMaterial("Kit_ConcreteDark", deck);
            CityKit.SetMaterial("Kit_Steel", steel);
            CityKit.SetMaterial("Kit_Lamp", lampHead);
            if (signFont == null)
                signFont = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS Gothic", "Hiragino Sans", "Noto Sans CJK JP" }, 64);
            // URP では文字の材質が奥行きを無視して建物の向こうから透けて見えるので、手前の物に隠れるようにする
            signFont.material.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.LessEqual);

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
            // 分かれ道を作る JCT の所（道を縮めてあるので、実際は数 km 離れた SA・PA と JCT が重なる。重なる SA・PA は使わず、ほかを選ぶ）
            List<float> jctSpots = new List<float>();
            foreach (HighwayRoute.Joint j in R.Joints)
            {
                if (SynthWrong(R, j, (int)dir, A, B) == null) continue;
                float sj = Loc(j.s);
                if (sj - 320f >= sA + AccelLen + TaperLen + 420f && sj + SynthLen + 40f <= sB - AccelLen - TaperLen - 760f) jctSpots.Add(sj);
            }
            {
                int wantDir = dir > 0f ? 1 : 2;
                List<KeyValuePair<float, HighwayRoute.Rest>> cand = new List<KeyValuePair<float, HighwayRoute.Rest>>();
                foreach (HighwayRoute.Rest r in R.Rests)
                {
                    if (r.dir != wantDir) continue;
                    float s0 = Loc(r.s);
                    if (s0 - RestHalf < sA + AccelLen + TaperLen + 120f) continue;
                    if (s0 + RestHalf > sB - AccelLen - TaperLen - 160f) continue;
                    bool onJct = false;
                    foreach (float js in jctSpots) if (s0 + RestHalf + 30f > js - 310f && s0 - RestHalf - 30f < js + SynthLen + 40f) { onJct = true; break; }
                    if (onJct) continue;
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
            // JCT の分かれ道（選ばなかった方の道）。分かれ目の側の壁は、道が離れるまで開ける
            List<BranchUse> branches = PrepareBranches(R, M, Loc, (int)dir, sA + AccelLen + TaperLen + 80f, sB - 260f, leftEdge, rightEdge);
            // 形のデータが無い JCT（東名・名神の海老名・豊田・小牧・吹田など）は、本線の形から分かれ道を作る
            AddSynthBranches(branches, R, M, Loc, (int)dir, sA + AccelLen + TaperLen + 420f, sB - AccelLen - TaperLen - 760f,
                leftEdge, rightEdge, restS, tunnelAt, A, B);
            Func<float, bool> branchOpenL = s => { foreach (BranchUse b in branches) if (b.item.side < 0 && s > b.s + b.openFrom && s < b.s + b.openLen) return true; return false; };
            Func<float, bool> branchOpenR = s => { foreach (BranchUse b in branches) if (b.item.side > 0 && s > b.s + b.openFrom && s < b.s + b.openLen) return true; return false; };
            // 作った分かれ道のまわり（左の地面を平らに広げ、左に建物・遮音壁を置かない）
            Func<float, bool> synthZone = s => { foreach (BranchUse b in branches) if (b.synth && s > b.s - 40f && s < b.s + b.path.Length + 60f) return true; return false; };
            Func<float, bool> oppAt = s => R.OppAt(Dat(s));
            // 地下（山手トンネルなど）の出口：本線はトンネルのまま。ランプが本線から離れきるまで、本線の横の壁を開けて天井を広げる
            bool xUnder = shutoB && sideB != 0 && roadY(sB) < groundAt(sB, 0f) - 3f;
            float xSep = 0f, xEndRef = 0f;                  // ランプが本線から離れきる所・出口の区間の終わり（ランプを作ってから決める）
            RoadPath xPathRef = null;
            Func<float, float> xRoadLatRef = null;
            Func<float, bool> xOpen = s => xUnder && s > sB - 2f && s < xSep;
            // 大橋JCT のループの建物（実際の位置・形。中の底まで地面を下げ、壁と屋根で囲む）
            JctBranchFile loopF = branches.Count > 0 ? JctBranches.Loop() : null;
            if (loopF != null && NearestDist(M, new Vector3(loopF.loopX, 0f, loopF.loopZ)) > 600f) loopF = null;
            Func<float, bool> inLoop = s => loopF != null && LoopR(loopF, M.Point(s, 0f)) < 1f;
            Func<float, bool> medianOpen = s => (sideA > 0 && s > sA - 60f && s < sA) || (sideB > 0 && s > sB && s < sB + 60f) || branchOpenR(s) || (sideB > 0 && xOpen(s));
            // 入口・出口のゼブラ（ランプと本線の間の面）の端。ランプの位置が決まってから計算する（下の「分かれ目」）。
            // 本線の左の壁は、ここまでは閉じておく（ランプの壁と本線の壁の間に、落ちるすき間を作らない）
            float goreA = sA - 60f, goreB = sB + 60f;
            Func<float, bool> leftWallOpen = s =>
            {
                if ((sideA < 0 && s > Mathf.Max(sA - 60f, goreA) && s < sA) || (sideB < 0 && s > sB && s < Mathf.Min(sB + 60f, goreB))) return true;
                if (branchOpenL(s) || (sideB < 0 && xOpen(s))) return true;
                foreach (float s0 in restS)
                {
                    float d = s0 - RestDiverge, m = s0 + RestDiverge;
                    if ((s > d && s < d + 60f) || (s > m - 60f && s < m)) return true;
                }
                return false;
            };
            Func<float, bool> restZone = s => { foreach (float s0 in restS) if (Mathf.Abs(s - s0) < RestHalf + 40f) return true; return false; };
            Func<float, bool> icZone = s => Mathf.Abs(s - sA) < 450f || Mathf.Abs(s - sB) < 560f || restZone(s) || synthZone(s);
            Func<float, bool> icLeft = s => (sideA < 0 && Mathf.Abs(s - sA) < 450f) || (sideB < 0 && Mathf.Abs(s - sB) < 560f) || restZone(s) || synthZone(s);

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
                List<Vector2> keepOut = new List<Vector2> { new Vector2(sA - 320f, sA + AccelLen + TaperLen + 60f) };
                // 地下の出口（初台南など）は、本線をトンネルのままにする（ランプがトンネルの中で分かれて地上へ上がる）
                if (!xUnder) keepOut.Add(new Vector2(sB - AccelLen - TaperLen - 60f, sB + 420f));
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

            // 物流センターの敷地（地形が敷地の床より上に出て、床が草に埋もれないよう、敷地の所は地形を床の下まで下げる）
            Vector3 yardC = Vector3.zero, yardT = Vector3.forward, yardR = Vector3.right;
            float yardS0 = 0f, yardS1 = -1f;
            Func<float, float, float> terrainY0 = null;
            Func<float, float, float> terrainY = (s, o) =>
            {
                float y = terrainY0(s, o);
                // 大橋JCT のループの建物の中は、中を通るいちばん低い道の下まで地面を下げる（建物の壁と、まわりの地面の輪で囲む）
                if (loopF != null && LoopR(loopF, M.Point(s, o)) < 1.06f) y = Mathf.Min(y, loopF.loopFloor);
                if (s < yardS0 || s > yardS1) return y;
                Vector3 d = M.Point(s, o) - yardC;
                // 敷地（前後 ±40m）と、そこへ入る一般道の最後の 190m（道の幅と歩道の分 ±30m）
                float lt = Vector3.Dot(d, yardT);
                float outside = Mathf.Max(Mathf.Max(lt - 40f, -190f - lt), Mathf.Abs(Vector3.Dot(d, yardR)) - 30f);
                return Mathf.Min(y, yardC.y - 0.3f + Mathf.Max(0f, outside) * 0.4f);
            };
            // 地形の高さ（中心線から右へ o）
            terrainY0 = (s, o) =>
            {
                float ry = roadY(s);
                float g = groundAt(s, o);
                float ao = Mathf.Abs(o);
                if (shutoAt(s) && ry < g - 0.3f)
                {
                    // 地下の首都高：上は地面のまま（トンネル）。地上へ上がる出口ランプの浅い所（掘割）だけ、ランプの所の地面を下げる
                    if (xUnder && xPathRef != null && s > sB && s < xEndRef && Mathf.Abs(o - xRoadLatRef(s)) < 16f)
                    {
                        float ryr = xPathRef.Point((s - sB) * xPathRef.Length / Mathf.Max(1f, xEndRef - sB), 0f).y;
                        if (g - ryr > 0.3f && g - ryr < ShutoCover) return ryr - 0.6f;
                    }
                    return g;
                }
                if (inTunnel(s) && !shutoAt(s)) return ao <= 45f ? Mathf.Max(g, ry + 9f) : Mathf.Max(g, ry + 9f * (1f - SS(45f, 90f, ao)));
                // 街の中（首都高の区間）で道が地面より高い所は、地面をそのまま残す（下に一般道や建物がある）。
                // 前は橋のデータが無い所（東京IC のまわり）で、地面を道の高さまで 70〜150m の幅で持ち上げていて、
                // 街の真ん中に丘ができ、実際の地面の高さに建てた建物や下道と合っていなかった。道は橋脚と桁で支える
                if (shutoAt(s) && g < ry - CityLift) return g;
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
            // 地下（山手トンネルなど）の出口は、負の値（下の道へ上がる）
            Func<float, float, float> dropAt = (s, lat) =>
            {
                float d = roadY(s) - groundAt(s, lat) - 0.2f;
                return d > 0f ? d : (d < -3f && tunnelAt(s) ? d : 0f);
            };
            List<Vector3> ec = new List<Vector3>();
            float eStart = Mathf.Max(0f, sA - eLen);
            // 入口：ランプの手前に、下の一般道を走る区間を付ける（一般道から料金所を通って高速に入る）
            float ePre = Mathf.Clamp(eStart - 60f, 0f, 170f);
            float eS0 = eStart - ePre;
            // 出口：ランプを下りたら料金所を通り、下の一般道を少し走って物流センターへ
            const float XPost = 170f;
            // 地下から上がるランプは、上り坂が 7% ほどに収まる長さにする（初台南は地下 36m から地上へ）
            float XRamp = 400f;
            if (xUnder) XRamp = Mathf.Clamp(-dropAt(sB, xLat(sB)) * 1.5f / 0.07f + 60f, 400f, 900f);
            float xEnd = sB + XRamp + XPost;
            Func<float, float> xRoadLat = s => xLat(Mathf.Min(s, sB + XRamp)) + sideB * 22f * SS(sB + XRamp, sB + XRamp + 80f, s);
            // 下の一般道を作る所：データで一般道がある所と、首都高の入口・出口ランプの上がり口（データの一般道の外でも、ランプは下の道から上がる）
            Func<float, bool> streetAt = s => R.StreetAt(Dat(s)) || (shutoA && s > eS0 - 60f && s < sA + 40f) || (shutoB && s > sB - 40f && s < xEnd + 200f);
            // 一般道の幅：ふだんは高架の真下に片側 15m。ランプが道の外に出る所は、ランプの上がり口まで道を広げる
            Func<float, float> streetMid = s => (rightEdge(s) + oppInner(s)) * 0.5f;
            Func<float, float> rampW = s => (shutoA ? SS(eS0 - 60f, eS0 - 10f, s) * (1f - SS(sA - 60f, sA + 30f, s)) : 0f)
                + (shutoB ? SS(xUnder ? sB + XRamp - 90f : sB - 30f, xUnder ? sB + XRamp - 30f : sB + 60f, s) * (1f - SS(sB + XRamp + 20f, sB + XRamp + 70f, s)) : 0f);   // 地下から上がるランプは、地上に出る所から
            Func<float, float> rampLatAt = s => s < (sA + sB) * 0.5f ? eLat(Mathf.Clamp(s, eStart, sA)) : xLat(Mathf.Clamp(s, sB, sB + 400f));
            Func<float, float> streetLo = s => { float m = streetMid(s) - 15f; return Mathf.Min(m, Mathf.Lerp(m, rampLatAt(s) - 9f, Mathf.Clamp01(rampW(s)))); };
            Func<float, float> streetHi = s => { float m = streetMid(s) + 15f; return Mathf.Max(m, Mathf.Lerp(m, rampLatAt(s) + 9f, Mathf.Clamp01(rampW(s)))); };
            // 下の道の車がよける所（ランプの上がり口・下り口）
            Func<float, float> streetRampLat = s => s > eS0 - 40f && s < sA + 20f ? eLat(Mathf.Max(s, eStart)) : (s > sB - 20f && s < sB + XRamp + 60f ? xRoadLat(s) : float.NaN);
            for (float s = eS0; s < eStart - 0.01f; s += 10f)
            {
                Vector3 p = M.Point(s, eLat(eStart));
                p.y -= dropAt(s, eLat(eStart));
                ec.Add(p);
            }
            for (float s = eStart; s <= sA + 0.01f; s += 10f)
            {
                Vector3 p = M.Point(s, eLat(s));
                p.y -= dropAt(s, eLat(s)) * SS(sA - 170f, eStart + 70f, s);
                ec.Add(p);
            }
            // 最後の点は必ず合流点ちょうどに（10m 刻みの端数で、ランプの終わりと本線の間に隙間ができていた）
            // ただし、10m 刻みの最後の点が合流点のすぐ手前（数 m 以内）にあるときは、その点を合流点に置きかえる。
            // ほとんど同じ所に 2 点並ぶと、そこで線の向きが乱れて急な折れ目になり、自動運転が壁に当たっていた（東京IC）
            {
                Vector3 pEnd = M.Point(sA, eLat(sA));
                Vector3 dl = pEnd - ec[ec.Count - 1]; dl.y = 0f;
                if (dl.magnitude < 4f) ec[ec.Count - 1] = pEnd;
                else ec.Add(pEnd);
            }
            // 本線の線に折れ曲がりがあると、横へ大きくずらしたランプの線が輪になって折り返し、路面が裏返る。輪をほどいてならす
            ec.Reverse();
            CleanOffsetPath(ec, Mathf.Max(0, ec.Count - 1 - Mathf.CeilToInt((sA - 170f - eS0) / 10f)), "入口");
            ec.Reverse();
            RoadPath E = new RoadPath(ec, 3f);
            Func<float, float> eMain = es => eS0 + es * (sA - eS0) / Mathf.Max(1f, E.Length);
            float eFoot = ePre * E.Length / Mathf.Max(1f, sA - eS0);   // ランプの上がり口（E の上の距離）
            Func<float, float> eHalf = es => Mathf.Lerp(3.0f, AuxHalf, SS(sA - 140f, sA - 80f, eMain(es)));

            List<Vector3> xc = new List<Vector3>();
            for (float s = sB; s <= xEnd + 0.01f; s += 10f)
            {
                float xl = xRoadLat(s);
                Vector3 p = M.Point(s, xl);
                float dr = dropAt(s, xl);
                // 地下から上がるランプは、上り坂がきつくならないよう、分かれ目のすぐ先から長くかけて上がる
                p.y -= dr * (dr < 0f ? SS(sB + 40f, sB + XRamp - 10f, s) : SS(sB + 170f, sB + 360f, s));
                xc.Add(p);
            }
            // 本線の線に折れ曲がりがあると、横へ大きくずらした出口の線が輪になって折り返し、路面が裏返って
            // タイヤが路面を突き抜け、トラックが空へはね飛ばされていた（用賀の出口の先）。輪をほどいてならす
            CleanOffsetPath(xc, 17, "出口");
            RoadPath X = new RoadPath(xc, 3f);
            Func<float, float> xMain = xs => sB + xs * (xEnd - sB) / Mathf.Max(1f, X.Length);
            float xFoot = XRamp * X.Length / Mathf.Max(1f, xEnd - sB);   // ランプを下りきった所（X の上の距離）
            Func<float, float> xHalf = xs => Mathf.Lerp(AuxHalf, 3.0f, SS(sB + 80f, sB + 140f, xMain(xs)));
            xPathRef = X; xEndRef = xEnd; xRoadLatRef = xRoadLat;
            if (xUnder)
            {
                xSep = sB + 60f;
                for (float s = sB + 10f; s < sB + XRamp; s += 2f)
                {
                    float gap = sideB > 0 ? (xRoadLat(s) - 3.6f) - (rightEdge(s) + 1.6f) : (leftEdge(s) - 1.6f) - (xRoadLat(s) + 3.6f);
                    if (gap > 0f) { xSep = s; break; }
                }
            }

            Vector2[] barrier = MeshGen.BarrierProfile();

            // 分かれ目（ゼブラゾーン）：本線とランプの間も走れる面にしておく（はみ出しても落ちないように）。
            // ランプと本線のすき間がほとんど無くなった所（GoreGap 以下）からだけ敷き、そこまではランプの本線側の壁と
            // 本線の左の壁を両方延ばす。（前は合流の 170m 手前から敷いていて、壁の外に広い板が浮いていた。
            // すき間 7m から敷くと、今度は幅 7m の板が途中から急に現れて見えたので、細い所からにした）
            const float GoreGap = 0.8f;
            Func<float, float> gapIn = s => sideA < 0 ? leftBase(s) - (eLat(s) + AuxHalf) : (eLat(s) - AuxHalf) - rightBase(s);
            Func<float, float> gapOut = s => sideB < 0 ? leftBase(s) - (xLat(s) + AuxHalf) : (xLat(s) - AuxHalf) - rightBase(s);
            goreA = sA - 125f;          // 入口：ゼブラの始まり（＝ランプの本線側の壁の終わり）
            for (float s = Mathf.Max(0f, sA - 125f); s < sA; s += 1f) { goreA = s; if (gapIn(s) < GoreGap) break; }
            goreB = sB + 125f;          // 出口：ゼブラの終わり（＝ランプの本線側の壁の始まり）
            for (float s = Mathf.Min(M.Length, sB + 125f); s > sB; s -= 1f) { goreB = s; if (gapOut(s) < GoreGap) break; }
            {
                Transform t = new GameObject("Gore").transform;
                t.SetParent(root, false);
                Material gore = Prim.Mat(new Color(0.11f, 0.11f, 0.12f), 0f, 0f, 0.3f);
                if (sideA < 0)
                    StripF("GoreIn", t, M, Mathf.Max(0f, goreA), sA, s => eLat(s) + AuxHalf - 0.2f, s => leftBase(s) + 0.05f, s => -0.03f, 20f, gore, true);
                else
                    StripF("GoreIn", t, M, Mathf.Max(0f, goreA), sA, s => rightBase(s) - 0.05f, s => eLat(s) - AuxHalf + 0.2f, s => -0.03f, 20f, gore, true);
                if (sideB < 0)
                    StripF("GoreOut", t, M, sB, Mathf.Min(M.Length, goreB), s => xLat(s) + AuxHalf - 0.2f, s => leftBase(s) + 0.05f, s => -0.03f, 20f, gore, true);
                else
                    StripF("GoreOut", t, M, sB, Mathf.Min(M.Length, goreB), s => rightBase(s) - 0.05f, s => xLat(s) - AuxHalf + 0.2f, s => -0.03f, 20f, gore, true);
            }

            // SA・PA
            for (int ri = 0; ri < restS.Count; ri++)
                BuildRest(root, M, restS[ri], restInfo[ri], res, rampRoad, concrete, steel, lampHead, signGreen, streamer, barrier);

            // 料金所の位置（ランプの上の距離）
            float eToll = ePre > 1f ? eFoot + 6f : 70f;
            float xToll = xFoot - 12f;
            // 入口ランプ（スタート地点の料金所から）
            {
                Transform t = new GameObject("EntryRamp").transform;
                t.SetParent(root, false);
                StripF("Entry", t, E, 0f, E.Length, es => -eHalf(es), es => eHalf(es), es => 0f, 20f, rampRoad, true);
                // 一般道を走る区間：はみ出しても落ちないよう、一般道の幅で走れる面を敷く
                if (ePre > 1f)
                {
                    float sw = shutoA ? 13f : 7.5f;
                    StripF("EntryStreet", t, E, 0f, eFoot + 8f, es => -sw, es => sw, es => -0.04f, 20f, streetMat, true);
                    if (!shutoA) DressStreet(t, E, 0f, eFoot - 10f, sw, walkMat, streamer, sideA);
                }
                ExtrudeF("EntryDeck", t, E, eFoot, E.Length, es => 0f, MeshGen.DeckProfile(-3.6f, 3.6f, 1.2f), deck, false, false);
                // 街の中では地面を持ち上げないので、地面より高い所はランプも橋脚で支える
                RampPiers(t, E, eFoot + 8f, E.Length - 6f, es => eMain(es), es => eLat(Mathf.Clamp(eMain(es), eStart, sA)), shutoAt, groundAt, deck);
                // 外側の壁は最後まで、本線側の壁は分かれ目まで（一般道の区間には壁を作らない）
                ExtrudeF("EntryWallOut", t, E, eFoot, E.Length, es => sideA * (eHalf(es) + 0.3f), barrier, concrete, true, true);
                float eGore = Mathf.Max(eFoot + 1f, (goreA - eS0) * E.Length / Mathf.Max(1f, sA - eS0));
                ExtrudeF("EntryWallIn", t, E, eFoot, eGore, es => -sideA * (eHalf(es) + 0.3f), barrier, concrete, true, true);
                if (ePre <= 1f) EndCap(t, E, 1f, -3.2f, 3.2f, concrete);
                // 料金所はランプの上がり口。スタートはその少し手前
                Tollgate(t, E, eToll, A.Place + " 料金所", steel, signGreen, false);
                // 照明柱は料金所の先から（一般道の区間と料金所には立てない）
                RampLamps(t, E, eToll + 30f, E.Length - 10f, es => sideA * (eHalf(es) + 0.6f), -sideA, steel, lampHead, streamer);
            }
            // 出口ランプと物流センター
            Vector3 yardCenter;
            {
                Transform t = new GameObject("ExitRamp").transform;
                t.SetParent(root, false);
                StripF("Exit", t, X, 0f, X.Length, xs => -xHalf(xs), xs => xHalf(xs), xs => 0f, 20f, rampRoad, true);
                ExtrudeF("ExitDeck", t, X, 0f, xFoot, xs => 0f, MeshGen.DeckProfile(-3.6f, 3.6f, 1.2f), deck, false, false);
                RampPiers(t, X, 6f, xFoot - 8f, xs => xMain(xs), xs => xLat(Mathf.Clamp(xMain(xs), sB, sB + 400f)), shutoAt, groundAt, deck);
                ExtrudeF("ExitWallOut", t, X, 0f, xFoot - 30f, xs => sideB * (xHalf(xs) + 0.3f), barrier, concrete, true, true);
                float xGore = (goreB - sB) * X.Length / (xEnd - sB);
                ExtrudeF("ExitWallIn", t, X, xGore, xFoot - 30f, xs => -sideB * (xHalf(xs) + 0.3f), barrier, concrete, true, true);
                // 下りきった所に料金所。その先は一般道（はみ出しても落ちないよう、道の幅で走れる面を敷く）
                {
                    float sw = shutoB ? 13f : 7.5f;
                    StripF("ExitStreet", t, X, xFoot - 30f, X.Length, xs => -sw, xs => sw, xs => -0.04f, 20f, streetMat, true);
                    DressStreet(t, X, xFoot + 10f, X.Length - 4f, sw, walkMat, streamer, shutoB ? 0 : sideB);
                }
                Tollgate(t, X, xToll, B.Place + " 料金所", steel, signGreen, true);
                // 照明柱はランプの上だけ（下りた先の一般道は DressStreet の街灯）
                RampLamps(t, X, 20f, xFoot - 30f, xs => sideB * (xHalf(xs) + 0.6f), -sideB, steel, lampHead, streamer);

                // 物流センター（ランプの突き当たり）
                float ys = X.Length;
                Vector3 endPos, endTan, endRight;
                X.Sample(ys, out endPos, out endTan, out endRight);
                Quaternion rot = Quaternion.LookRotation(endTan, Vector3.up);
                yardCenter = endPos + endTan * 30f;
                yardC = yardCenter; yardT = endTan; yardR = endRight;
                yardS0 = xEnd - 200f; yardS1 = xEnd + 300f;
                Prim.Box("YardPad", t, yardCenter - Vector3.up * 3f, rot, new Vector3(56f, 6f, 76f), Prim.Mat(new Color(0.16f, 0.16f, 0.17f), 0f, 0f, 0.2f), true);
                Prim.Box("Warehouse", t, yardCenter + endTan * 30f - endRight * 6f + Vector3.up * 7f, rot, new Vector3(46f, 14f, 16f), Prim.Mat(new Color(0.55f, 0.57f, 0.6f), 0f, 0.2f, 0.3f), true);
                Prim.Box("Dock", t, yardCenter + endTan * 21.5f - endRight * 6f + Vector3.up * 0.6f, rot, new Vector3(40f, 1.2f, 1.2f), Prim.Mat(new Color(0.9f, 0.75f, 0.1f), 0.4f), false);
                Board(t, yardCenter + endTan * 21.9f - endRight * 6f + Vector3.up * 10f, rot, 22f * SignK, 3f * SignK, signBlue, new[] { B.Place + "物流センター" }, new[] { 1.6f * SignK });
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
            Vector3 loopC;
            if (loopF != null)
            {
                // 分かれ道があるときは、ループの建物を実際の位置・形で置く（道が中を通る所だけ、壁をその高さで開ける）
                loopC = new Vector3(loopF.loopX, 0f, loopF.loopZ);
                float bs = NearestS(M, loopC);
                Vector3 pos, tan, rgt;
                M.Sample(bs, out pos, out tan, out rgt);
                loopC.y = groundAt(bs, Vector3.Dot(loopC - pos, rgt));
                List<Vector3> roads = new List<Vector3>();
                if (loopF.loopPts != null) for (int i = 0; i + 2 < loopF.loopPts.Length; i += 3) roads.Add(new Vector3(loopF.loopPts[i], loopF.loopPts[i + 1], loopF.loopPts[i + 2]));
                for (float s = Mathf.Max(0f, bs - 900f); s <= Mathf.Min(L, bs + 900f); s += 4f) roads.Add(M.Point(s, 0f));
                roads.AddRange(JctBranches.AllBranchPoints());
                foreach (BranchUse b in branches) roads.AddRange(b.path.points);
                OhashiLoopReal(root, loopF, loopC.y, roads, ShutoMats.CityGround(0));
                ohashi = loopC;
                hasOhashi = true;
            }
            else if (R.Raw.landmarkNames != null)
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
                    if (streetAt(s))
                    {
                        lo = Mathf.Min(lo, streetLo(s) - 7f); hi = Mathf.Max(hi, streetHi(s) + 7f);
                    }
                    if (lat + rad > lo && lat - rad < hi) return true;
                    if (s > eS0 - 40f && s < sA + 20f)
                    {
                        float e = eLat(Mathf.Max(s, eStart));
                        if (lat + rad > Mathf.Min(0f, e - 16f) && lat - rad < Mathf.Max(0f, e + 16f)) return true;
                    }
                    if (s > sB - 20f && s < xEnd + 140f)
                    {
                        float x = xRoadLat(s);
                        if (lat + rad > Mathf.Min(0f, x - 48f) && lat - rad < Mathf.Max(0f, x + 48f)) return true;
                    }
                    return false;
                };
                // すき間を埋める建物用：ランプは路面の幅だけをよける（本線とランプの間の空き地にも建物を置く）
                Func<float, float, float, bool> blockedTight = (s, lat, rad) =>
                {
                    // 上下線が離れている所は、2 本の高架の間（中央の空き）にも建物を置く
                    if (lat + rad > leftEdge(s) - 5f && lat - rad < rightEdge(s) + 5f) return true;
                    if (lat + rad > oppInner(s) - 5f && lat - rad < oppOuter(s) + 5f) return true;
                    if (oppInner(s) - rightEdge(s) < 40f && lat + rad > rightEdge(s) && lat - rad < oppInner(s)) return true;
                    if (streetAt(s))   // 下の一般道（国道246号など）
                    {
                        if (lat + rad > streetLo(s) - 7f && lat - rad < streetHi(s) + 7f) return true;
                    }
                    if (s > eS0 - 40f && s < sA + 20f)
                    {
                        float e = eLat(Mathf.Max(s, eStart));
                        if (lat + rad > e - 14f && lat - rad < e + 14f) return true;
                    }
                    if (s > sB - 20f && s < xEnd + 140f)
                    {
                        float x = xRoadLat(s);
                        if (lat + rad > Mathf.Min(0f, x - 48f) && lat - rad < Mathf.Max(0f, x + 48f)) return true;   // 出口の先は物流センター
                    }
                    return false;
                };
                shutoBld = ShutoBuildingSet.Create(R, M, Loc, dir, L, groundAt, blocked, hasOhashi ? ohashi : new Vector3(1e9f, 0f, 1e9f), blockedTight);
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
                LampGlow.Builder glow = new LampGlow.Builder();   // このかたまりの照明灯の光の玉

                // 路面（首都高の2車線と東名の3車線で、白線の違う路面にする）
                // 2車線（首都高）と3車線（東名）の路面は、切りかわる所でぴったりつなぐ。
                // Runs は区間の端を「最後に条件を満たした点」にするので、そのままだと 1m の隙間ができ、
                // 道路が横一文字に切れて、下の街が見えていた（東京IC の先）。区間の終わりを次の区間の始まりまで延ばす
                foreach (Vector2 seg in Runs(c0, c1, s => w3(s) < 0.5f))
                {
                    float e = seg.y < c1 - 0.01f ? Mathf.Min(c1, seg.y + 1f) : seg.y;
                    StripF("Mainline2", ch, M, seg.x, e, leftBase, rightBase, s => 0f, 20f, road2, true);
                }
                foreach (Vector2 seg in Runs(c0, c1, s => w3(s) < 0.5f && oppAt(s)))
                {
                    // 反対車線は、2車線と3車線が切りかわる所だけ延ばす（反対車線が途切れる所は延ばさない）
                    float e = seg.y < c1 - 0.01f && oppAt(Mathf.Min(c1, seg.y + 1f)) ? Mathf.Min(c1, seg.y + 1f) : seg.y;
                    StripF("Opposite2", ch, M, seg.x, e, oppInner, oppOuter, s => 0f, 20f, road2, false);
                }
                foreach (Vector2 seg in Runs(c0, c1, s => w3(s) >= 0.5f))
                {
                    float e = seg.y < c1 - 0.01f ? Mathf.Min(c1, seg.y + 1f) : seg.y;
                    StripF("Mainline", ch, M, seg.x, e, leftBase, rightBase, s => 0f, 20f, mainRoad, true);
                }
                foreach (Vector2 seg in Runs(c0, c1, s => w3(s) >= 0.5f && oppAt(s)))
                {
                    float e = seg.y < c1 - 0.01f && oppAt(Mathf.Min(c1, seg.y + 1f)) ? Mathf.Min(c1, seg.y + 1f) : seg.y;
                    StripF("Opposite", ch, M, seg.x, e, oppInner, oppOuter, s => 0f, 20f, mainRoad, false);
                }
                // 路面の汚れ・補修跡・ひび・タイヤの跡（本線と反対車線。首都高は古いので多め）
                {
                    RoadDecals dec = new RoadDecals();
                    for (float s = c0 + (float)rng.NextDouble() * 10f; s < c1; s += (shutoAt(s) ? 7f : 12f) + (float)rng.NextDouble() * 14f)
                    {
                        bool opp = rng.NextDouble() < 0.4 && oppAt(s);
                        float l0 = opp ? oppInner(s) : leftBase(s), l1 = opp ? oppOuter(s) : rightBase(s);
                        dec.AddRandom(M, s, l0 + 0.8f, l1 - 0.8f, s2 => 0.02f, rng, false);
                    }
                    dec.Build("RoadDecals", ch, DecalMat());
                }
                foreach (Vector2 r in auxRangesL)
                {
                    float a = Mathf.Max(c0, r.x), b = Mathf.Min(c1, r.y);
                    if (b - a > 0.3f) StripF("AuxLaneL", ch, M, a, b, leftEdge, leftBase, s => 0f, 20f, rampRoad, true);
                    if (b - a > 0.3f) AuxDeck(ch, M, a, b, leftEdge, leftBase, deck);
                }
                foreach (Vector2 r in auxRangesR)
                {
                    float a = Mathf.Max(c0, r.x), b = Mathf.Min(c1, r.y);
                    if (b - a > 0.3f) StripF("AuxLaneR", ch, M, a, b, rightBase, rightEdge, s => 0f, 20f, rampRoad, true);
                    if (b - a > 0.3f) AuxDeck(ch, M, a, b, rightBase, rightEdge, deck);
                }
                // 路面の下の床版（本線と反対車線）
                {
                    float hm = 0f;
                    for (float s = c0; s <= c1; s += 50f) hm = Mathf.Max(hm, half(s));
                    Vector2[] dp = MeshGen.DeckProfile(-hm - 0.8f, hm + 0.8f, 1.8f);
                    ExtrudeF("MainDeck", ch, M, c0, c1, cen, dp, deck, false, false, -0.02f, 6f);
                    foreach (Vector2 seg in Runs(c0, c1, oppAt))
                        ExtrudeF("OppDeck", ch, M, seg.x, seg.y, s => oppInner(s) + half(s), dp, deck, false, false, -0.02f, 6f);
                }

                // 左の壁（入口・出口の分かれ目だけ開ける）
                foreach (Vector2 seg in Runs(c0, c1, s => !leftWallOpen(s)))
                    ExtrudeF("WallL", ch, M, seg.x, seg.y, s => leftEdge(s) - 0.3f, barrier, concrete, true, true);
                foreach (Vector2 seg in Runs(c0, c1, s => !medianOpen(s)))
                {
                    ExtrudeF("Median", ch, M, seg.x, seg.y, s => rightEdge(s) + 0.3f, barrier, concrete, true, true);
                    if (!shutoAt(seg.x)) ExtrudeF("Glare", ch, M, seg.x, seg.y, s => rightEdge(s) + 0.3f, MeshGen.PlateProfile(1.0f, 1.75f), glare, false, false);
                }
                foreach (Vector2 seg in Runs(c0, c1, s => oppShift(s) > 1.5f && oppAt(s)))
                    ExtrudeF("WallOppIn", ch, M, seg.x, seg.y, s => oppInner(s) - 0.3f, barrier, concrete, false, false);
                foreach (Vector2 seg in Runs(c0, c1, oppAt))
                    ExtrudeF("WallOpp", ch, M, seg.x, seg.y, s => oppOuter(s) + 0.3f, barrier, concrete, false, false);

                // 遮音壁（街の中。首都高は街が見えるように低い壁だけ）
                foreach (Vector2 seg in Runs(c0, c1, s => urbanAt(s) > 0.6f && !icZone(s) && !inTunnel(s) && !shutoAt(s)))
                {
                    ExtrudeF("SoundWall", ch, M, seg.x, seg.y, s => leftBase(s) - 0.3f, MeshGen.PlateProfile(1.0f, 4.2f, 0.6f), soundWall, false, false);
                    ExtrudeF("SoundWall", ch, M, seg.x, seg.y, s => oppOuter(s) + 0.3f, MeshGen.PlateProfile(1.0f, 4.2f, -0.6f), soundWall, false, false);
                }
                foreach (Vector2 seg in Runs(c0, c1, s => shutoAt(s) && !leftWallOpen(s) && !icZone(s)))
                    ExtrudeF("ShutoWall", ch, M, seg.x, seg.y, s => leftEdge(s) - 0.3f, MeshGen.PlateProfile(1.0f, 2.0f, 0.1f), soundWall, false, false);

                // 首都高：下を走る一般道（国道246号・六本木通り）
                //   上下線が離れている入口の前後も作る（ランプは一般道の真ん中から上がっていく。そこには車を置かない）
                foreach (Vector2 seg in Runs(c0, c1, s => shutoAt(s) && streetAt(s) && bridgeAt(s)))
                    BuildStreetBelow(ch, M, seg.x, seg.y, streetMid, streetLo, streetHi, roadY, groundAt, streetMat, walkMat, steel, lampHead, carHead, carTail, streamer, rng,
                        streetRampLat);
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

                // 照明（街の中・IC の前後）：中央分離帯の両腕の照明柱。首都高は間を詰め、左の壁にも片腕の照明柱を互い違いに立てる
                for (float s = Mathf.Ceil(c0 / LampStep) * LampStep; s < c1; s += LampStep)
                {
                    if (inTunnel(s) || R.CoverAt(Dat(s))) continue;   // 建物の下をくぐる所は天井の照明だけ
                    bool sh = shutoAt(s);
                    bool want = sh || urbanAt(s) > LampUrban || icZone(s);
                    if (!want) foreach (HighwayRoute.Joint j in R.Joints) if (Mathf.Abs(Loc(j.s) - s) < LampNearJoint) { want = true; break; }
                    if (!want) continue;
                    // 首都高は 30m おき、東名は 36m おき（LampStep = 6m の刻みで間引く）
                    int k = Mathf.RoundToInt(s / LampStep);
                    if (k % (sh ? 5 : 6) != 0) continue;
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
                    glow.Add(basePos + rot * new Vector3(-3.6f, 10.8f, 0f), LampWarm);
                    glow.Add(basePos + rot * new Vector3(3.6f, 10.8f, 0f), LampWarm);
                    // 首都高：左の壁の片腕の照明柱（中央分離帯の柱と柱の真ん中）
                    float sl = s + (sh ? 15f : 0f);
                    if (sh && sl < c1 && shutoAt(sl) && !leftWallOpen(sl) && !inTunnel(sl) && !R.CoverAt(Dat(sl)))
                    {
                        Quaternion rl = M.Rotation(sl);
                        Vector3 bl = M.Point(sl, leftEdge(sl) - 0.5f, 0f);
                        Prim.Box("LampPole", ch, bl + Vector3.up * 5f, rl, new Vector3(0.2f, 10f, 0.2f), steel);
                        Prim.Box("LampArm", ch, bl + rl * new Vector3(1.3f, 10f, 0f), rl, new Vector3(2.6f, 0.13f, 0.13f), steel);
                        Prim.Box("LampHead", ch, bl + rl * new Vector3(2.6f, 9.9f, 0f), rl, new Vector3(1.0f, 0.15f, 0.42f), lampHead);
                        streamer.AddLamp(bl + rl * new Vector3(2.6f, 9.7f, 0f), new Color(1f, 0.87f, 0.66f));
                        glow.Add(bl + rl * new Vector3(2.6f, 9.8f, 0f), LampWarm);
                    }
                }

                // トンネル
                foreach (Vector2 tn in tunnels)
                {
                    float t0 = Mathf.Max(c0, tn.x), t1 = Mathf.Min(c1, tn.y);
                    if (t1 <= t0) continue;
                    if (shutoAt((t0 + t1) * 0.5f))
                    {
                        // 首都高の地下：深い所は四角い箱のトンネル（上は地面）、浅い所は屋根のない掘割（両側に地面までの壁）。
                        // 大橋JCT のループの中は、建物の中なので、高さによらず箱で囲む。分かれ道・出口ランプの所は横の壁を開ける
                        Material gmat = ShutoMats.CityGround(Mathf.FloorToInt(c0 / 400f));
                        Func<float, float> coverAt = s => groundAt(s, 0f) - roadY(s);
                        Func<float, bool> boxed = s => inLoop(s) || coverAt(s) >= ShutoCover;
                        Func<float, float> outerR = s => (oppAt(s) ? oppOuter(s) : rightEdge(s)) + 0.7f;
                        Func<float, float> roofR = s => xOpen(s) && sideB > 0 ? Mathf.Max(outerR(s), xRoadLat(s) + 4.3f) : outerR(s);
                        Func<float, float> roofL = s => xOpen(s) && sideB < 0 ? Mathf.Min(leftEdge(s) - 0.7f, xRoadLat(s) - 4.3f) : leftEdge(s) - 0.7f;
                        foreach (Vector2 bx in Runs(t0, t1, boxed))
                        {
                            foreach (Vector2 seg in Runs(bx.x, bx.y, s => !leftWallOpen(s)))
                                ExtrudeF("ShutoTunnelL", ch, M, seg.x, seg.y, s => leftEdge(s) - 0.7f, MeshGen.PlateProfile(0.9f, 7.4f, 0f, 0.5f), tunnelWall, false, false);
                            foreach (Vector2 seg in Runs(bx.x, bx.y, s => !medianOpen(s)))
                                ExtrudeF("ShutoTunnelR", ch, M, seg.x, seg.y, outerR, MeshGen.PlateProfile(0.9f, 7.4f, 0f, 0.5f), tunnelWall, false, false);
                            // 天井（下から見える向き）
                            StripF("ShutoTunnelTop", ch, M, bx.x, bx.y, s => roofR(s) + 0.3f, s => roofL(s) - 0.3f, s => 7.3f, 20f, tunnelWall, false);
                            // トンネルの上の地面（道の帯の上。両側の地形の帯は ±10〜23m から外）
                            foreach (Vector2 seg in Runs(bx.x, bx.y, s => !inLoop(s)))
                                StripF("ShutoTunnelGround", ch, M, seg.x, seg.y, s => -10.4f, s => Mathf.Max(22.6f, roofR(s) + 1f), s => coverAt(s) + 0.05f, 24f, gmat, false);
                            // 坑口（箱の端で、外が掘割のとき：天井から地面までの壁）
                            foreach (float e in new[] { bx.x, bx.y })
                            {
                                float outS = e == bx.x ? e - 4f : e + 4f;
                                if (outS < 0f || outS > L || boxed(outS) || inLoop(e)) continue;
                                float h = coverAt(e) + 0.4f - 7.3f;
                                if (h < 0.3f) continue;
                                float l = roofL(e) - 0.6f, r = roofR(e) + 0.6f;
                                Prim.Box("ShutoPortal", ch, M.Point(e, (l + r) * 0.5f, 7.3f + h * 0.5f), M.Rotation(e), new Vector3(r - l, h, 1.0f), concrete);
                            }
                            List<MeshGen.PathBox> stl = new List<MeshGen.PathBox>();
                            for (float s = Mathf.Ceil(bx.x / 6f) * 6f; s < bx.y; s += 6f)
                            {
                                stl.Add(new MeshGen.PathBox(s, leftEdge(s) + 0.6f, 6.6f, new Vector3(0.35f, 0.12f, 1.6f)));
                                stl.Add(new MeshGen.PathBox(s, rightEdge(s) - 0.6f, 6.6f, new Vector3(0.35f, 0.12f, 1.6f)));
                            }
                            MeshGen.BoxesAlong("ShutoTunnelLights", ch, M, stl, lampHead);
                            for (float s = Mathf.Ceil(bx.x / 36f) * 36f; s < bx.y; s += 36f)
                                streamer.AddLamp(M.Point(s, cen(s), 6.4f), new Color(0.95f, 0.9f, 0.8f));
                        }
                        // 掘割：両側に地面までの壁。壁の上から地形の帯までは地面
                        foreach (Vector2 cut in Runs(t0, t1, s => !boxed(s) && coverAt(s) > 0.3f))
                        {
                            foreach (Vector2 seg in Runs(cut.x, cut.y, s => !leftWallOpen(s)))
                                WallF("ShutoCutL", ch, M, seg.x, seg.y, s => leftEdge(s) - 0.9f, s => coverAt(s) + 0.8f, concrete);
                            foreach (Vector2 seg in Runs(cut.x, cut.y, s => !medianOpen(s)))
                                WallF("ShutoCutR", ch, M, seg.x, seg.y, s => outerR(s) + 0.2f, s => coverAt(s) + 0.8f, concrete);
                            StripF("ShutoCutGroundL", ch, M, cut.x, cut.y, s => -10.4f, s => leftEdge(s) - 0.9f, s => coverAt(s) + 0.05f, 24f, gmat, false);
                            StripF("ShutoCutGroundR", ch, M, cut.x, cut.y, s => outerR(s) + 0.2f, s => Mathf.Max(22.6f, outerR(s) + 1f), s => coverAt(s) + 0.05f, 24f, gmat, false);
                        }
                        continue;
                    }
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
                    if (inTunnel(s)) continue;
                    float ry = roadY(s);
                    // 橋のデータの所と、街の中で地面より高い所（地面を持ち上げなくなったので、ここも橋脚で支える）
                    if (!bridgeAt(s) && !(shutoAt(s) && groundAt(s, 6f) < ry - CityLift)) continue;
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
                BuildTerrain(ch, M, c0, c1, terrainY, (shutoAt(c0) || shutoAt((c0 + c1) * 0.5f) || shutoAt(c1) || shutoAt(c0 + 400f)) ? ShutoMats.CityLot() : (TimeOfDay.IsDay ? ShutoMats.Grass() : terrain),
                    s => shutoAt(s) && groundAt(s, 6f) < roadY(s) - CityLift);
                // 建物のすき間から割り出した下道（車道・歩道・中央線）。地面の網と同じ高さに乗せる
                if (shutoBld != null)
                {
                    float cc0 = c0, cc1 = c1;
                    shutoBld.BuildStreets(ch, cc0, cc1, (s, o) => TerrainMeshY(cc0, cc1, terrainY, s, o));
                }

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
                                      && !(s > eS0 - 60f && s < sA + 60f) && !(s > sB - 60f && s < xEnd + 160f)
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
                        // 入口・出口の一般道と物流センターの上には建てない
                        bool onStreet = (s > eS0 - 60f && s < sA + 20f && Mathf.Abs(o - eLat(Mathf.Max(s, eStart))) < 34f)
                            || (s > sB - 20f && s < xEnd + 140f && Mathf.Abs(o - xRoadLat(s)) < 50f);
                        if (!inTunnel(s) && !onStreet)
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
                glow.Build(ch);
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
                if (jct && branches.Exists(b => b.synth && Mathf.Abs(b.s - js) < 40f)) continue;   // 分かれ道の標識（JCT の名前入り）を立てる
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

            // JCT の分かれ道（選ばなかった方の道・案内標識・入ったら配送失敗）
            foreach (BranchUse b in branches)
                BuildBranch(root, streamer, M, b, road2, deck, concrete, tunnelWall, steel, signGreen, barrier, leftEdge, rightEdge, inTunnel(b.s + 20f), terrainY);
            foreach (BranchUse b in branches)
            {
                string nm = b.jctName;
                if (string.IsNullOrEmpty(nm))
                {
                    float bd = 600f;
                    foreach (HighwayRoute.Joint j in R.Joints)
                    {
                        if (j.kind != 3) continue;
                        float d = Mathf.Abs(Loc(j.s) - b.s);
                        if (d < bd) { bd = d; nm = j.Label; }
                    }
                }
                res.jcts.Add(new JctInfo { name = string.IsNullOrEmpty(nm) ? "JCT" : nm, s = b.s, side = b.item.side, mainText = b.item.mainText, wrongText = b.item.wrongText });
            }
            res.jcts.Sort((ja, jb) => ja.s.CompareTo(jb.s));
            // 地下の出口ランプ：深い所はトンネル、浅い所は掘割で地上の道へ上がる
            if (xUnder)
                BuildUnderRamp(root, streamer, X, sideB, (xSep - sB) * X.Length / Mathf.Max(1f, xEnd - sB), xHalf,
                    xs => groundAt(xMain(xs), xRoadLat(xMain(xs))) - X.Point(xs, 0f).y, concrete, tunnelWall, lampHead);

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
            // ---- この便の事故・渋滞（ときどき起きる。1：事故で左車線規制と渋滞、2：自然渋滞）----
            int incKind = 0;
            float incS = -1f, jamLen = 0f;
            {
                float a0 = mergeB + 500f, a1 = exitA - 800f;
                if (a1 - a0 > 300f)
                {
                    float r = UnityEngine.Random.value;
                    // 事故だけ（約 4 割）。一般車は手前で右の車線へよけて流れるので、渋滞にはならない
                    incKind = r < 0.4f ? 1 : 0;
                    if (DebugIncident >= 0) incKind = DebugIncident;
                    if (incKind > 0)
                    {
                        incS = Mathf.Lerp(a0, a1, UnityEngine.Random.Range(0.35f, 0.85f));
                        for (int k = 0; k < 12 && (inTunnel(incS) || restZone(incS) || R.CoverAt(Dat(incS))); k++) incS -= 120f;
                        if (incS < a0 || inTunnel(incS) || restZone(incS)) incKind = 0;
                        jamLen = 300f;               // 案内・情報板を出す距離（渋滞はしない）
                        res.jamDelaySec = 0f;
                        Debug.Log("[事故・渋滞] " + (incKind == 1 ? "事故" : "渋滞") + "　本線 " + Mathf.RoundToInt(incS - sA) + " m 地点、渋滞 " + Mathf.RoundToInt(jamLen) + " m");
                    }
                }
            }
            // 渋滞の区間の速さ（m/s）。外は制限なし
            Func<float, float> jamSpeed = s =>
            {
                if (incKind == 0) return 99f;
                // 事故現場の前後だけ 50km/h ほどに落とす（渋滞にはしない）
                if (s < incS - 260f || s > incS + 100f) return 99f;
                if (s < incS - 160f) return Mathf.Lerp(25f, 14f, (s - (incS - 260f)) / 100f);
                if (s > incS + 40f) return Mathf.Lerp(14f, 25f, (s - (incS + 40f)) / 60f);
                return 14f;
            };
            // 事故の車線（いちばん左）を避ける
            Func<float, float, float> avoidAccident = (s, lane) =>
            {
                if (incKind != 1 || lane > CourseBuilder.Lane1 + 1.5f) return lane;
                float w = SS(incS - 330f, incS - 210f, s) * (1f - SS(incS + 40f, incS + 120f, s));
                return Mathf.Lerp(lane, CourseBuilder.Lane2, w);
            };
            List<Vector3> route = new List<Vector3>();
            List<float> speed = new List<float>();
            float eFrom = ePre > 1f ? Mathf.Max(4f, eFoot - 70f) : 8f;   // 料金所の少し手前から
            AddRoute(route, speed, E, eFrom, E.Length - 2f, es => 0f, es => Mathf.Abs(es - eToll) < 30f ? 8f : 17f);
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
            AddRoute(route, speed, M, sA, sB, s => avoidAccident(s, playerLane(s)), s => Mathf.Min(Mathf.Min(s > exitA ? 17f : (s < mergeB ? 20f : 24f), shutoAt(s) ? 16.7f : 99f), jamSpeed(s)));   // 首都高は 60km/h
            int mainTo = route.Count;
            Func<float, int> mainIndexAt = sq => mainFrom + Mathf.Clamp(Mathf.RoundToInt((sq - sA) / Mathf.Max(1f, sB - sA) * (mainTo - mainFrom - 1)), 0, mainTo - mainFrom - 1);
            AddRoute(route, speed, X, 3f, X.Length, xs => 0f, xs => xs > X.Length - 60f ? 5f : (Mathf.Abs(xs - xToll) < 25f ? 7f : 12f));
            // 物流センターの中の納品場所まで
            {
                Vector3 endPos, endTan, endRight;
                X.Sample(X.Length, out endPos, out endTan, out endRight);
                for (int k = 1; k <= 8; k++) { route.Add(endPos + endTan * (k * 5f)); speed.Add(k < 6 ? 6f : 2.5f); }
            }
            info.route = route.ToArray();
            info.routeSpeed = speed.ToArray();
            // 道順の急な折れ・飛び（つなぎ目のずれ）があれば記録する（自動運転が壁に当たる原因になる）
            for (int i = 1; i + 1 < info.route.Length; i++)
            {
                Vector3 rq0 = info.route[i] - info.route[i - 1], rq1 = info.route[i + 1] - info.route[i];
                rq0.y = 0f; rq1.y = 0f;
                float ang = Vector3.Angle(rq0, rq1);
                if (ang > 12f || rq1.magnitude > 9f || rq1.magnitude < 0.5f)
                    Debug.Log("[道順の確認] " + i + "/" + info.route.Length + " 点 " + info.route[i].ToString("F1") + " 折れ " + ang.ToString("F0") + "° 間隔 " + rq1.magnitude.ToString("F1") + "m（E " + mainFrom + " 点まで・本線 " + mainTo + " 点まで）　前後 " + info.route[Mathf.Max(0, i - 2)].ToString("F1") + " " + info.route[i - 1].ToString("F1") + " " + info.route[i + 1].ToString("F1") + " " + info.route[Mathf.Min(info.route.Length - 1, i + 2)].ToString("F1"));
            }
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
            Func<float, float> rivalLaneInc = s => avoidAccident(s, rivalLane(s));
            List<float> room = new List<float>();
            AddRoute(rr, rs, E, eFrom, E.Length - 2f, es => 0f, es => Mathf.Abs(es - eToll) < 30f ? 8f : CourseInfo.RivalStartSpeed);
            while (room.Count < rr.Count) room.Add(0f);
            // 追い越しに使える横の幅（右に車線があれば右、なければ左。合流・出口・SA の近く、事故の手前では追い越さない）
            Func<float, float> passRoom = s =>
            {
                if (s < mergeB + 80f || s > exitA - 520f || restZone(s) || inTunnel(s)) return 0f;
                if (incKind > 0 && s > incS - 420f && s < incS + 80f) return 0f;
                float rl = rivalLaneInc(s), right = rightLane(s);
                if (right - rl > 2.5f) return right - rl;
                if (rl - CourseBuilder.Lane1 > 2.5f) return CourseBuilder.Lane1 - rl;
                return 0f;
            };
            {
                int n0 = rr.Count;
                AddRoute(rr, rs, M, sA, sB, rivalLaneInc, s => Mathf.Min(Mathf.Min(s > exitA - 40f ? 18f : CourseInfo.RivalMainSpeed, shutoAt(s) ? 18f : 99f), jamSpeed(s)));
                int n = rr.Count - n0;
                for (int i = 0; i < n; i++) room.Add(passRoom(Mathf.Lerp(sA, sB, (float)i / Mathf.Max(1, n - 1))));
            }
            AddRoute(rr, rs, X, 3f, X.Length, xs => 0f, xs => Mathf.Abs(xs - xToll) < 25f ? 7f : 12f);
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
            while (room.Count < rr.Count) room.Add(0f);
            info.rivalPassRoom = room.ToArray();

            // カーナビの案内
            info.cues.Add(new NaviCue(Nearest(info.route, M.Point(mergeA, auxSide(sideA, mergeA))), "本線に合流", sideA < 0 ? NaviIcon.KeepRight : NaviIcon.KeepLeft));
            foreach (HighwayRoute.Joint j in ahead)
            {
                if (j == B) continue;
                float s = Loc(j.s);
                if (s < mergeB + 20f) continue;
                BranchUse at = branches.Find(b => Mathf.Abs(b.s - s) < 40f);
                if (at != null) continue;   // 分かれ道のある JCT は下で案内する
                info.cues.Add(new NaviCue(Nearest(info.route, M.Point(s, CourseBuilder.Lane1)), j.Label + "　直進", NaviIcon.Straight));
            }
            foreach (BranchUse b in branches)
            {
                string jn = "JCT";
                foreach (HighwayRoute.Joint j in ahead) if (j.Kind == "JCT" && Mathf.Abs(Loc(j.s) - b.s) < 40f) jn = j.Label;
                string way = b.item.mainArrow == "←" ? "左へ" : b.item.mainArrow == "→" ? "右へ" : "直進";
                NaviIcon icon = b.item.mainArrow == "←" ? NaviIcon.KeepLeft : b.item.mainArrow == "→" ? NaviIcon.KeepRight : NaviIcon.Straight;
                info.cues.Add(new NaviCue(Nearest(info.route, M.Point(Mathf.Max(0f, b.s - 60f), CourseBuilder.Lane1)), jn + "　" + way + "（" + b.item.mainText + "）", icon));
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
            if (incKind > 0)
            {
                float cs = Mathf.Max(mergeB + 20f, incS - jamLen - 450f);
                info.cues.Add(new NaviCue(Nearest(info.route, M.Point(cs, CourseBuilder.Lane1)),
                    incKind == 1 ? "事故　左車線規制" : "渋滞　この先 " + Mathf.RoundToInt(jamLen / 100f) * 100 + "m",
                    incKind == 1 ? NaviIcon.KeepRight : NaviIcon.Straight));
            }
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
            float oppLen = L;
            while (oppLen > 20f && !oppAt(oppLen)) oppLen -= 10f;
            BuildTraffic(root, info, streamer, M, sA, sB, L, w3, s => oppInner(s) + 0.1f + rightBase(s), shutoA && shutoB ? 0.72f : 1f, avoidAccident, oppLen);
            if (incKind > 0)
            {
                Vector3 ip, it, ir;
                M.Sample(incS, out ip, out it, out ir);
                GameObject ig = new GameObject("Incident");
                ig.transform.SetParent(root, false);
                HighwayIncident hi = ig.AddComponent<HighwayIncident>();
                List<Vector3> pts = new List<Vector3>();
                for (float s = incS - jamLen - 200f; s <= incS + 140f; s += 10f) pts.Add(M.Point(s, 0f));
                hi.Init(pts.ToArray(), incS - jamLen - 200f, 10f, s => jamSpeed(s), leftEdge(incS) - 2f, rightEdge(incS) + 2f);
                if (incKind == 1) BuildAccident(ig.transform, M, incS, steel);
                // 道路情報板（事故・渋滞の知らせ）
                float gs = Mathf.Max(sA + 60f, incS - jamLen - 700f);
                Transform gt = streamer.ChunkAt(gs);
                Material ledBack = Prim.Mat(new Color(0.03f, 0.03f, 0.035f), 0f, 0f, 0.4f);
                Transform holder = new GameObject("InfoBoard").transform;
                holder.SetParent(gt, false);
                Gantry(holder, M, gs, steel, ledBack,
                    incKind == 1 ? new[] { "事故　左車線規制", "この先　速度注意" } : new[] { "この先 渋滞", Mathf.RoundToInt(jamLen / 100f) / 10f + "km　速度注意" },
                    new[] { 0.9f, 0.75f }, leftEdge(gs), rightEdge(gs) + 1.2f, "");
                foreach (TextMesh tm in holder.GetComponentsInChildren<TextMesh>()) tm.color = new Color(1f, 0.62f, 0.12f);
            }
            // 下の一般道の信号（押しボタン式の横断歩道。ランプの近くには置かない）
            List<float> crossS = new List<float>();
            List<TrafficSignal> crossSig = new List<TrafficSignal>();
            if (R.ShutoN > 0)
            {
                Transform sigRoot = new GameObject("StreetSignals").transform;
                sigRoot.SetParent(root, false);
                Material white = Prim.Mat(new Color(0.88f, 0.88f, 0.86f), 0f, 0f, 0.35f);
                float last = -1e6f;
                for (float s = 120f; s < L - 120f; s += 10f)
                {
                    if (s - last < 330f) continue;
                    bool ok = true;
                    for (float q = s - 30f; q <= s + 30f && ok; q += 10f)
                        ok = shutoAt(q) && streetAt(q) && bridgeAt(q) && !R.CoverAt(Dat(q)) && rampW(q) < 0.01f
                            && !(q > eS0 - 120f && q < sA + 60f) && !(q > sB - 60f && q < xEnd + 220f);
                    if (!ok) continue;
                    last = s;
                    Transform ch = streamer.ChunkAt(s);
                    float mid = streetMid(s), lo = streetLo(s), hi2 = streetHi(s);
                    float dy = groundAt(s, mid) - roadY(s) + 0.07f;
                    Quaternion rot = M.Rotation(s);
                    // 横断歩道（縞は道の向きに長い）と停止線
                    for (float x = lo + 0.5f; x < hi2 - 0.3f; x += 0.9f)
                        Prim.Box("Crosswalk", ch, M.Point(s, x + 0.22f, dy), rot, new Vector3(0.45f, 0.02f, 4f), white);
                    Prim.Box("StopLine", ch, M.Point(s - 5f, (lo + mid) * 0.5f, dy), rot, new Vector3(mid - lo, 0.02f, 0.45f), white);
                    Prim.Box("StopLine", ch, M.Point(s + 5f, (mid + hi2) * 0.5f, dy), rot, new Vector3(hi2 - mid, 0.02f, 0.45f), white);
                    GameObject sg = new GameObject("StreetSignal");
                    sg.transform.SetParent(sigRoot, false);
                    TrafficSignal sig = sg.AddComponent<TrafficSignal>();
                    sig.offset = (s * 0.37f) % 32f;
                    Vector3 pa, ta, ra;
                    M.Sample(s, out pa, out ta, out ra);
                    sig.AddHead(TrafficSignal.NS, M.Point(s + 4f, lo - 1.2f, dy), ta, mid - lo + 1.2f - 2f);
                    sig.AddHead(TrafficSignal.NS, M.Point(s - 4f, hi2 + 1.2f, dy), -ta, hi2 - mid + 1.2f - 2f);
                    crossS.Add(s);
                    crossSig.Add(sig);
                }
            }
            // 歩道の車道側に、白いガードパイプ（横断歩道・ランプの上がり口ではあける）
            if (R.ShutoN > 0)
            {
                Material pipeMat = Prim.Mat(new Color(0.9f, 0.9f, 0.88f), 0f, 0.3f, 0.5f);
                Dictionary<Transform, BoxBatch> rails = new Dictionary<Transform, BoxBatch>();
                for (float s = 2f; s < L - 2f; s += 2f)
                {
                    if (!(shutoAt(s) && streetAt(s) && bridgeAt(s)) || rampW(s) > 0.01f) continue;
                    if (s > eS0 - 120f && s < sA + 60f) continue;
                    if (s > sB - 60f && s < xEnd + 220f) continue;
                    bool nearCross = false;
                    foreach (float cs in crossS) if (Mathf.Abs(s - cs) < 9f) nearCross = true;
                    if (nearCross || (Mathf.RoundToInt(s) % 60) < 4) continue;   // ところどころ切れ目（店の出入り口）
                    Transform ch = streamer.ChunkAt(s);
                    BoxBatch bb;
                    if (!rails.TryGetValue(ch, out bb)) { bb = new BoxBatch(); rails[ch] = bb; }
                    float mid = streetMid(s), dy = groundAt(s, mid) - roadY(s) + 0.18f;
                    Quaternion rot = M.Rotation(s + 1f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float lat = side < 0 ? streetLo(s) - 0.45f : streetHi(s) + 0.45f;
                        Vector3 p0 = M.Point(s, lat, dy);
                        bb.Add(p0 + Vector3.up * 0.4f, rot, new Vector3(0.06f, 0.8f, 0.06f));
                        Vector3 p1 = M.Point(s + 2f, lat, dy);
                        Vector3 mp = (p0 + p1) * 0.5f;
                        Quaternion prot = Quaternion.LookRotation((p1 - p0).sqrMagnitude > 1e-4f ? p1 - p0 : Vector3.forward);
                        bb.Add(mp + Vector3.up * 0.78f, prot, new Vector3(0.05f, 0.05f, 2.02f));
                        bb.Add(mp + Vector3.up * 0.45f, prot, new Vector3(0.05f, 0.05f, 2.02f));
                    }
                }
                foreach (var kv in rails) kv.Value.Build("GuardPipe", kv.Key, pipeMat);
            }
            // 雨の路面：本線・ランプ・下の道に、濡れた照り返しを重ねる。路面そのものもつややかで少し暗く
            NightVisuals.AddWetRoads(root, mainRoad, road2, rampRoad, streetMat);
            rootGo.AddComponent<WetRoadLookUpdater>().mats = new[] { mainRoad, road2, rampRoad, streetMat };
            // 動かない物（路面・壁・建物・街灯など）を、かたまりごとにまとめて描く（描画の回数を減らす）
            foreach (Transform c in root)
                if (c.name.StartsWith("Chunk_")) StaticBatchingUtility.Combine(c.gameObject);
            bt.Mark("まとめて描く準備");
            streamer.Init(M, info);
            // 下の一般道を走る車（左側の 3 車線は同じ向き、右側の 3 車線は向こうから来る）
            {
                float[] offs = { -12.5f, -8.5f, -4.5f, 4.5f, 8.5f, 12.5f };
                List<Vector3[]> lanes = new List<Vector3[]>();
                List<float[]> laneS = new List<float[]>();
                for (int k = 0; k < offs.Length; k++)
                {
                    List<Vector3> cur = null;
                    List<float> curS = null;
                    for (float s = 0f; s <= L + 0.01f; s += 5f)
                    {
                        float lat = streetMid(s) + offs[k];
                        bool ok = shutoAt(s) && streetAt(s) && bridgeAt(s);
                        if (ok)
                        {
                            float rl = streetRampLat(s);
                            if (!float.IsNaN(rl) && Mathf.Abs(lat - rl) < 8f) ok = false;
                        }
                        if (ok)
                        {
                            if (cur == null) { cur = new List<Vector3>(); curS = new List<float>(); }
                            cur.Add(M.Point(s, lat, groundAt(s, streetMid(s)) - roadY(s) + 0.05f));
                            curS.Add(s);
                        }
                        if ((!ok || s + 5f > L) && cur != null)
                        {
                            if (cur.Count >= 12)
                            {
                                if (k >= 3) { cur.Reverse(); curS.Reverse(); }
                                lanes.Add(cur.ToArray());
                                laneS.Add(curS.ToArray());
                            }
                            cur = null;
                        }
                    }
                }
                if (lanes.Count > 0)
                {
                    StreetTraffic st = rootGo.AddComponent<StreetTraffic>();
                    st.Init(lanes, streamer, 40);
                    st.SetSignals(laneS, crossS, crossSig);
                }
            }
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
            Board(t, bc + right * 7.3f + Vector3.up * 10f, face, (sa ? 26f : 16f) * SignK, 3.2f * SignK, Prim.Mat(new Color(0.85f, 0.32f, 0.08f), 0.8f), new[] { r.Label }, new[] { 2.2f * SignK });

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
                Board(t, gc + grot * new Vector3(0f, 9.8f, -9.2f), grot, 8f * SignK, 1.6f * SignK, Prim.Mat(new Color(0.1f, 0.45f, 0.2f), 0.6f), new[] { "給油所 24h" }, new[] { 0.9f * SignK });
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
            LampGlow.Builder lotGlow = new LampGlow.Builder();
            for (float ss = s0 - RestPark + 20f; ss < s0 + RestPark; ss += 50f)
                foreach (float lat in new[] { -70f, -112f })
                {
                    Vector3 bp = M.Point(ss, lat);
                    Prim.Box("LotPole", t, bp + Vector3.up * 6f, M.Rotation(ss), new Vector3(0.25f, 12f, 0.25f), steel);
                    Prim.Box("LotLamp", t, bp + Vector3.up * 12f, M.Rotation(ss), new Vector3(1.4f, 0.2f, 1.4f), lampHead);
                    streamer.AddLamp(bp + Vector3.up * 11.6f, new Color(1f, 0.9f, 0.75f));
                    lotGlow.Add(bp + Vector3.up * 11.8f, new Color(1f, 0.9f, 0.75f), 1.1f);
                }
            lotGlow.Build(t);

            // 標識：手前の予告と、分かれ目
            RoadsideBoard(t, M, d - 260f, -12.6f, 2.2f, steel, signMat,
                new[] { r.Label, Mathf.RoundToInt(260f * 20f / 1000f) + "km", sa ? "給油・休憩" : "休憩" }, new[] { 0.75f, 0.55f, 0.5f }, 4.4f, 2.8f);
            RoadsideBoard(t, M, d + 80f, -20f, 0.9f, steel, signMat, new[] { r.Label, "入口" }, new[] { 0.45f, 0.4f }, 2.4f, 1.3f);
        }

        // =====================================================================
        // 交通（近くの車だけを、前後へ入れ替えて使い回す）
        // =====================================================================
        static void BuildTraffic(Transform root, CourseInfo info, HighwayStreamer streamer, RoadPath M, float sA, float sB, float L,
            Func<float, float> w3, Func<float, float> oppBase, float speedScale, Func<float, float, float> laneAdjust = null, float oppLen = -1f)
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
                Vector3[] path = M.Polyline(from, to, 6f, s =>
                {
                    float l = lane > 3f ? Mathf.Lerp(CourseBuilder.Lane2, lane, w3(s)) : lane;
                    return laneAdjust != null ? laneAdjust(s, l) : l;
                });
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
                float oppEnd = oppLen > 0f ? Mathf.Min(L, oppLen) : L;
                if (oppEnd < 400f) break;   // 反対車線が短い（ループ・C2 だけの区間）なら、反対の車は走らせない
                Vector3[] path = M.Polyline(oppEnd - 10f, 10f, 8f, s => oppBase(s) - (laneM > 3f ? Mathf.Lerp(CourseBuilder.Lane2, laneM, w3(s)) : laneM));
                string model = models[(i * 3 + 1) % models.Length];
                Color col = colors[(i + 2) % colors.Length];
                TrafficCar car = TrafficCar.Create(tr, "HwOpp_" + i, path, (25f + (i % 3) * 0.7f) * speedScale, true, col, model);
                car.startDistance = Mathf.Max(0f, oppEnd - sA - 900f - i * 140f);
                car.sensor = false;
                car.ResetCar();
                info.traffic.Add(car);
                streamer.AddTraffic(car, oppEnd - 10f, true, 10f);
            }
        }

        // =====================================================================
        // JCT の分かれ道（選ばなかった方の道）
        // =====================================================================
        class BranchUse
        {
            public JctBranchItem item;
            public float s;             // 分かれ目（この区間の距離）
            public RoadPath path;       // 間違った道の中心線
            public float outerStart;    // 分かれ道の外側の壁を作り始める所（分かれ道の上の距離）
            public float innerStart;    // 本線との間の壁を作り始める所
            public float openLen;       // 本線の壁を開けておく長さ（分かれ目から）
            public float openFrom = -4f; // 本線の壁を開け始める所（分かれ目から）
            public bool synth;          // データが無いので本線の形から作った分かれ道
            public string jctName;      // その JCT の表示名（作った分かれ道の標識に出す）
            public Func<float, float> mainLat;   // 作った分かれ道の中心の、本線から見た横の位置（本線の距離で）
        }

        /// <summary>この区間で通る分かれ道を集め、形と、壁を開ける長さを決める。</summary>
        static List<BranchUse> PrepareBranches(HighwayRoute R, RoadPath M, Func<float, float> Loc, int dir, float sMin, float sMax,
            Func<float, float> leftEdge, Func<float, float> rightEdge)
        {
            List<BranchUse> list = new List<BranchUse>();
            foreach (JctBranchItem it in JctBranches.For(R.Resource, dir))
            {
                float s = Loc(R.S[Mathf.Clamp(it.at, 0, R.N - 1)]);
                if (s < sMin || s > sMax) continue;
                List<Vector3> pts = it.Points();
                // 分かれ目を本線の中心にそろえる（なめらかに戻す）
                Vector3 d0 = M.Point(s, 0f) - pts[0];
                for (int i = 0; i < pts.Count; i++) { float w = Mathf.Clamp01(1f - i / 12f); pts[i] += d0 * (w * w); }
                BranchUse b = new BranchUse { item = it, s = s, path = new RoadPath(pts, 3f) };
                MeasureBranch(b, M, leftEdge, rightEdge);
                list.Add(b);
            }
            return list;
        }

        /// <summary>分かれ道の、壁を作り始める所と、本線の壁を開ける長さを決める。</summary>
        static void MeasureBranch(BranchUse b, RoadPath M, Func<float, float> leftEdge, Func<float, float> rightEdge)
        {
            JctBranchItem it = b.item;
            float s = b.s;
            b.outerStart = b.innerStart = -1f;
            for (float d = 0f; d < b.path.Length; d += 3f)
            {
                Vector3 pos, tan, rgt;
                M.Sample(Mathf.Min(M.Length, s + d), out pos, out tan, out rgt);
                float lat = Vector3.Dot(b.path.Point(d, 0f) - pos, rgt) * it.side;      // 分かれる側へのずれ
                float edge = it.side < 0 ? -leftEdge(s + d) : rightEdge(s + d);       // 本線の、分かれる側の端
                if (b.outerStart < 0f && lat + 3.6f > edge + 0.6f) b.outerStart = d;
                if (b.innerStart < 0f && lat - 3.6f > edge + 1.2f) { b.innerStart = d; break; }
            }
            if (b.outerStart < 0f) b.outerStart = 60f;
            if (b.innerStart < 0f) b.innerStart = Mathf.Min(b.path.Length - 20f, 160f);
            b.openLen = Mathf.Min(b.innerStart + 12f, 280f);
        }

        /// <summary>
        /// 東名・名神の JCT で分かれる路線（名前の一部, 下りで分かれる方面, 上りで分かれる方面）。空の向きには分かれ道を作らない。
        /// 実際に分かれる向きだけ入れてある（伊勢原・御殿場の新東名は下りだけ、草津の新名神は上りだけ、など）。
        /// </summary>
        static readonly string[][] SynthJctWays =
        {
            new[] { "海老名", "圏央道 八王子・茅ヶ崎", "圏央道 八王子・茅ヶ崎" },
            new[] { "伊勢原", "新東名 新秦野", "" },
            new[] { "御殿場", "新東名 新富士・静岡", "" },
            new[] { "清水", "中部横断道 甲府", "中部横断道 甲府" },
            new[] { "三ケ日", "新東名 浜松いなさ", "新東名 浜松いなさ" },
            new[] { "豊田", "伊勢湾岸道 四日市", "伊勢湾岸道 四日市" },
            new[] { "日進", "名古屋瀬戸道路 瀬戸", "名古屋瀬戸道路 瀬戸" },
            new[] { "小牧", "中央道 多治見・飯田", "中央道 多治見・飯田" },
            new[] { "一宮", "東海北陸道 岐阜・高山", "東海北陸道 岐阜・高山" },
            new[] { "養老", "東海環状道 大垣西", "東海環状道 大垣西" },
            new[] { "米原", "北陸道 敦賀・金沢", "北陸道 敦賀・金沢" },
            new[] { "草津", "", "新名神 亀山・四日市" },
            new[] { "瀬田東", "京滋バイパス 宇治", "" },
            new[] { "大山崎", "京都縦貫道 長岡京・亀岡", "京滋バイパス 久御山" },
            new[] { "高槻", "新名神 神戸", "新名神 京田辺" },
            new[] { "吹田", "中国道・近畿道", "中国道・近畿道" },
        };
        /// <summary>この JCT に分かれ道を作るなら、分かれる方の案内（作らないなら null）。</summary>
        static string SynthWrong(HighwayRoute R, HighwayRoute.Joint j, int dir, HighwayRoute.Joint A, HighwayRoute.Joint B)
        {
            if (j.kind != 3 || j == A || j == B || j.shuto || R.IsShuto(j.s)) return null;
            if (j.OutSide(dir) > 0) return null;                 // 右へ分かれる JCT は作らない（反対車線と重なる）
            foreach (string[] w in SynthJctWays)
                if (j.name.Contains(w[0])) { string s = dir > 0 ? w[1] : w[2]; return s.Length > 0 ? s : null; }
            return null;
        }
        const float SynthLen = 280f;      // 作る分かれ道の長さ
        const float SynthAway = 58f;      // 本線から離れる量（端で）
        const float SynthRise = 7f;       // 本線をまたぐ高さへ上がる量

        /// <summary>
        /// 形のデータが無い JCT に、本線の形から分かれ道を作る（左へ分かれ、なめらかに離れながら上がっていく）。
        /// SA・PA、トンネル、首都高の区間、出発・到着の IC、データのある分かれ道の近くには作らない。
        /// </summary>
        static void AddSynthBranches(List<BranchUse> list, HighwayRoute R, RoadPath M, Func<float, float> Loc, int dir, float sMin, float sMax,
            Func<float, float> leftEdge, Func<float, float> rightEdge, List<float> restS, Func<float, bool> tunnelAt, HighwayRoute.Joint A, HighwayRoute.Joint B)
        {
            int made = 0;
            foreach (HighwayRoute.Joint j in R.Joints)
            {
                string wrong = SynthWrong(R, j, dir, A, B);
                if (wrong == null) continue;
                // 分かれ目の位置：実際の JCT の所。SA・PA やトンネルと重なるときは、前後へ少しずらす（道は縮めてあるので数 km 分）
                float sj = Loc(j.s), s = -1f;
                if (sj < sMin - 600f || sj > sMax + 600f) continue;   // この区間で通らない JCT
                string why = "";
                for (int k = 0; k <= 10 && s < 0f; k++)
                {
                    float c = sj + (k % 2 == 1 ? 1f : -1f) * ((k + 1) / 2) * 50f;
                    if (c - 320f < sMin || c + SynthLen + 40f > sMax) { why = "出発・到着の IC に近い"; continue; }
                    bool ok = true;
                    foreach (BranchUse o in list) if (Mathf.Abs(o.s - c) < SynthLen + 400f) { ok = false; why = "ほかの分かれ道に近い"; break; }
                    // SA・PA の加減速車線（r ± RestHalf）と、分かれ道（c 〜 c+SynthLen）・手前の標識（c-300）を重ねない
                    if (ok) foreach (float r in restS) if (r + RestHalf + 30f > c - 310f && r - RestHalf - 30f < c + SynthLen + 40f) { ok = false; why = "SA・PA と重なる"; break; }
                    for (float d = -320f; ok && d <= SynthLen + 40f; d += 10f) if (tunnelAt(Mathf.Clamp(c + d, 0f, M.Length))) { ok = false; why = "トンネルと重なる"; }
                    if (ok) s = c;
                }
                if (s < 0f) { Debug.Log("[JCT] " + j.Label + " の分かれ道は作らない（" + why + "）"); continue; }

                // 東名（小牧まで）と名神で、まっすぐ行く方の案内を変える
                int ji = R.Joints.IndexOf(j), ki = R.Joints.FindIndex(x => x.name.Contains("小牧"));
                bool meishin = ki >= 0 && (dir > 0 ? ji >= ki : ji > ki);
                string main = dir > 0 ? (meishin ? "名神 大阪" : "東名 名古屋") : (meishin ? "名神 名古屋" : "東名 東京");

                float s0 = s;
                Func<float, float> off = d => SynthAway * Mathf.Pow(Mathf.Clamp01(d / SynthLen), 1.8f);   // だんだん強く曲がって離れていく（並行する道に見えないように）
                Func<float, float> mainLat = ms => leftEdge(ms) + 3.6f - off(ms - s0);
                List<Vector3> pts = new List<Vector3>();
                for (float d = 0f; d <= SynthLen + 0.1f; d += 5f)
                {
                    float ms = Mathf.Min(M.Length, s + d);
                    Vector3 p = M.Point(ms, mainLat(ms));
                    p.y += SynthRise * SS(70f, 260f, d);
                    pts.Add(p);
                }
                JctBranchItem it = new JctBranchItem
                {
                    route = R.Resource, at = j.index, dir = dir, side = -1,
                    mainText = main, wrongText = wrong, mainArrow = "↑", wrongArrow = "←",
                };
                BranchUse b = new BranchUse { item = it, s = s, path = new RoadPath(pts, 3f), synth = true, jctName = j.Label, mainLat = mainLat };
                MeasureBranch(b, M, leftEdge, rightEdge);
                b.outerStart = 0f;      // 外側の壁は、本線の壁からそのまま続ける
                b.openFrom = 0.5f;
                list.Add(b);
                made++;
            }
            if (made > 0) Debug.Log("[JCT] 形のデータが無い JCT に分かれ道を " + made + " か所作りました（" + (dir > 0 ? "下り" : "上り") + "）");
        }

        /// <summary>分かれ道を途中まで作る：路面・床版・壁・行き止まり、手前の案内標識、入ったら配送失敗の判定。</summary>
        static void BuildBranch(Transform root, HighwayStreamer streamer, RoadPath M, BranchUse b, Material road, Material deck, Material concrete,
            Material tunnelWall, Material steel, Material signMat, Vector2[] barrier, Func<float, float> leftEdge, Func<float, float> rightEdge, bool covered,
            Func<float, float, float> terrainY = null)
        {
            JctBranchItem it = b.item;
            Transform t = new GameObject("JctBranch_" + it.wrongText).transform;
            t.SetParent(root, false);
            RoadPath P = b.path;
            float len = P.Length;
            int side = it.side;
            // 路面（分かれ目のあたりは本線と重なるので、少し下げて本線の路面を見せる）
            StripF("WrongRoad", t, P, 0f, len, x => -3.6f, x => 3.6f, x => -0.05f, 20f, road, true);
            ExtrudeF("WrongDeck", t, P, b.innerStart, len, x => 0f, MeshGen.DeckProfile(-3.9f, 3.9f, 1.2f), deck, false, false);
            ExtrudeF("WrongWallOut", t, P, b.outerStart, len, x => side * 3.9f, barrier, concrete, true, true);
            ExtrudeF("WrongWallIn", t, P, b.innerStart, len, x => -side * 3.9f, barrier, concrete, true, true);
            EndCap(t, P, len - 1f, -3.9f, 3.9f, concrete);
            if (b.synth && b.mainLat != null)
            {
                // 本線と分かれ道の間の、まだ壁の無い細いすき間をふさぐ（路面と同じ高さの舗装）
                float g0 = b.s;
                for (float d = 0f; d < b.openLen; d += 2f) if (b.mainLat(b.s + d) + 3.6f < leftEdge(b.s + d) - 0.05f) { g0 = b.s + d; break; }
                if (g0 > b.s) StripF("JctGap", t, M, g0, b.s + b.openLen + 2f, x => Mathf.Min(b.mainLat(x) + 3.7f, leftEdge(x)), leftEdge, x => -0.04f, 20f, road, true);
                // 本線をまたぐ高さへ上がる所は、橋脚で支える
                if (terrainY != null)
                    RampPiers(t, P, b.innerStart + 18f, len - 8f, rs => b.s + rs, rs => b.mainLat(b.s + rs), x => true, terrainY, deck);
            }
            if (covered)
            {
                // トンネルの中の分かれ道：箱の壁と天井
                ExtrudeF("WrongTunnelOut", t, P, b.outerStart, len, x => side * 4.6f, MeshGen.PlateProfile(0.9f, 7.4f, 0f, 0.5f), tunnelWall, false, false);
                ExtrudeF("WrongTunnelIn", t, P, b.innerStart, len, x => -side * 4.6f, MeshGen.PlateProfile(0.9f, 7.4f, 0f, 0.5f), tunnelWall, false, false);
                StripF("WrongTunnelTop", t, P, b.outerStart, len, x => 5.0f, x => -5.0f, x => 7.3f, 20f, tunnelWall, false);
                Prim.Box("WrongTunnelEnd", t, P.Point(len - 0.5f, 0f, 3.7f), P.Rotation(len - 0.5f), new Vector3(9.6f, 7.4f, 0.5f), tunnelWall);
            }
            // 入ったら配送失敗（本線から完全に離れた所で）
            float ms = Mathf.Min(len - 6f, b.innerStart + 30f);
            GameObject go = new GameObject("MissZone");
            go.transform.SetParent(t, false);
            go.transform.SetPositionAndRotation(P.Point(ms, 0f, 2f), P.Rotation(ms));
            BoxCollider c = go.AddComponent<BoxCollider>();
            c.isTrigger = true;
            c.size = new Vector3(7.6f, 4f, 2f);
            go.AddComponent<MissZone>().reason = "JCT で進路を間違えた（" + it.wrongText + " 方面へ入った）";
            // 案内標識（分かれ目の 300m 手前と 100m 手前）。正しい方と間違った方を、矢印つきで並べる
            string[] lines = { it.mainArrow + " " + it.mainText, it.wrongArrow + " " + it.wrongText };
            if (side > 0) Array.Reverse(lines);   // 右へ分かれる道は下の段
            foreach (float back in new[] { 300f, 100f })
            {
                float gs = b.s - back;
                if (gs < 20f) continue;
                Transform ch = streamer.ChunkAt(gs);
                if (ch == null) continue;
                if (b.synth)
                {
                    // 東名・名神の JCT：遠い方の標識に JCT の名前を入れる（路線番号のマークは付けない）
                    string[] ls = back > 200f && !string.IsNullOrEmpty(b.jctName) ? new[] { b.jctName, lines[0], lines[1] } : lines;
                    float[] sz = ls.Length == 3 ? new[] { 0.55f, 0.68f, 0.68f } : new[] { 0.75f, 0.75f };
                    Gantry(ch, M, gs, steel, signMat, ls, sz, leftEdge(gs), rightEdge(gs) + 0.4f, null);
                }
                else Gantry(ch, M, gs, steel, signMat, lines, new[] { 0.75f, 0.75f }, leftEdge(gs), rightEdge(gs) + 0.4f, it.mainText.StartsWith("C2") ? "C2" : "3");
            }
        }

        /// <summary>首都高の地下で、箱のトンネルにする深さ（天井 7.3m ＋ 床版 1.2m）。これより浅い所は掘割。</summary>
        const float ShutoCover = 8.5f;
        /// <summary>大橋JCT のループの建物の壁：道の中心（外側の周）から外へ。</summary>
        const float LoopWall = 9f;

        /// <summary>大橋JCT のループの建物のだ円の中での位置（1 で壁。データが無ければ大きな値）。</summary>
        static float LoopR(JctBranchFile f, Vector3 p)
        {
            if (f == null) return 99f;
            float yaw = f.loopYaw * Mathf.Deg2Rad;
            float ax = Mathf.Sin(yaw), az = Mathf.Cos(yaw);
            float dx = p.x - f.loopX, dz = p.z - f.loopZ;
            float u = dx * ax + dz * az, v = dx * az - dz * ax;
            float a = u / (f.loopA + LoopWall), b = v / (f.loopB + LoopWall);
            return Mathf.Sqrt(a * a + b * b);
        }

        /// <summary>高さの変わる壁（掘割の壁など）。道の高さから top(s) の高さまで。両面。</summary>
        static void WallF(string name, Transform parent, RoadPath path, float s0, float s1, Func<float, float> lat, Func<float, float> top, Material mat, float step = 3f)
        {
            if (s1 - s0 < 0.5f) return;
            int n = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / step));
            List<Vector3> v = new List<Vector3>();
            List<int> t = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float s = Mathf.Lerp(s0, s1, (float)i / n);
                v.Add(path.Point(s, lat(s), -0.3f));
                v.Add(path.Point(s, lat(s), Mathf.Max(0.5f, top(s))));
            }
            for (int i = 0; i < n; i++)
            {
                int a = i * 2;
                t.Add(a); t.Add(a + 1); t.Add(a + 2); t.Add(a + 1); t.Add(a + 3); t.Add(a + 2);
                t.Add(a); t.Add(a + 2); t.Add(a + 1); t.Add(a + 1); t.Add(a + 2); t.Add(a + 3);
            }
            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Make(name, parent, mesh, mat, false);
        }

        /// <summary>地下の本線から地上へ上がる出口ランプの、トンネル・坑口・掘割。xs0 より手前は本線のトンネルの中（天井は本線側で作る）。</summary>
        static void BuildUnderRamp(Transform root, HighwayStreamer streamer, RoadPath X, int side, float xs0, Func<float, float> half, Func<float, float> cover,
            Material concrete, Material tunnelWall, Material lampHead)
        {
            Transform t = new GameObject("UnderRamp").transform;
            t.SetParent(root, false);
            Func<float, bool> boxed = xs => cover(xs) >= ShutoCover;
            Vector2[] plate = MeshGen.PlateProfile(0.9f, 7.4f, 0f, 0.5f);
            foreach (Vector2 bx in Runs(0f, X.Length, boxed))
            {
                ExtrudeF("RampTunnelOut", t, X, bx.x, bx.y, xs => side * (half(xs) + 0.7f), plate, tunnelWall, false, false);
                if (bx.y > xs0)
                {
                    float i0 = Mathf.Max(bx.x, xs0);
                    ExtrudeF("RampTunnelIn", t, X, i0, bx.y, xs => -side * (half(xs) + 0.7f), plate, tunnelWall, false, false);
                    StripF("RampTunnelTop", t, X, i0, bx.y, xs => half(xs) + 1f, xs => -half(xs) - 1f, xs => 7.3f, 20f, tunnelWall, false);   // 下から見える向き
                }
                // 坑口（地上側の端）
                if (bx.y + 4f < X.Length && !boxed(bx.y + 4f))
                {
                    float h = cover(bx.y) + 0.4f - 7.3f;
                    if (h > 0.3f) Prim.Box("RampPortal", t, X.Point(bx.y, 0f, 7.3f + h * 0.5f), X.Rotation(bx.y), new Vector3(half(bx.y) * 2f + 2.6f, h, 1.0f), concrete);
                }
                for (float xs = Mathf.Ceil(Mathf.Max(bx.x, xs0) / 36f) * 36f; xs < bx.y; xs += 36f)
                    streamer.AddLamp(X.Point(xs, 0f, 6.4f), new Color(0.95f, 0.9f, 0.8f));
            }
            // 掘割：両側に地面までの壁
            foreach (Vector2 cut in Runs(0f, X.Length, xs => !boxed(xs) && cover(xs) > 0.3f))
            {
                WallF("RampCutOut", t, X, cut.x, cut.y, xs => side * (half(xs) + 0.9f), xs => cover(xs) + 0.8f, concrete);
                if (cut.y > xs0) WallF("RampCutIn", t, X, Mathf.Max(cut.x, xs0), cut.y, xs => -side * (half(xs) + 0.9f), xs => cover(xs) + 0.8f, concrete);
            }
        }

        /// <summary>大橋JCT のループの建物（実際の位置・だ円の形）。中は底まで地面を下げてあるので、壁は底から屋根まで。
        /// 道が壁を通る所は、その道の高さの分だけ壁を開ける。屋根は中を通るいちばん高い道より上。外側には地面の輪を敷いて、下げた地面のふちを隠す。</summary>
        static void OhashiLoopReal(Transform root, JctBranchFile f, float groundY, List<Vector3> roads, Material groundMat)
        {
            Transform t = new GameObject("OhashiJCT").transform;
            t.SetParent(root, false);
            float ax = f.loopB + LoopWall, az = f.loopA + LoopWall;     // ローカルの x・z の半径（z が長い方の軸の向き）
            Quaternion rot = Quaternion.Euler(0f, f.loopYaw, 0f);
            Quaternion inv = Quaternion.Inverse(rot);
            Vector3 c = new Vector3(f.loopX, groundY, f.loopZ);
            const int n = 72;
            Func<int, float, Vector3> rim = (i, k) =>
            {
                float a = i * Mathf.PI * 2f / n;
                return c + rot * new Vector3(Mathf.Cos(a) * ax * k, 0f, Mathf.Sin(a) * az * k);
            };
            // 屋根の高さ：その向きの中を通る道より 9m 上（低くても地面から 12m）
            float[] top = new float[n];
            for (int i = 0; i < n; i++) top[i] = groundY + 12f;
            foreach (Vector3 q in roads)
            {
                Vector3 l = inv * (q - c);
                float rx = l.x / ax, rz = l.z / az;
                if (rx * rx + rz * rz > 1.05f) continue;
                int i0 = Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(rz, rx), Mathf.PI * 2f) / (Mathf.PI * 2f) * n);
                for (int k = -4; k <= 4; k++) { int i = (i0 + k + n) % n; top[i] = Mathf.Max(top[i], q.y + 9f); }
            }
            float peak = groundY + 12f;
            foreach (float v in top) peak = Mathf.Max(peak, v);
            float floor = f.loopFloor - 1f;
            Material wallMat = Prim.Mat(new Color(0.5f, 0.5f, 0.52f), 0.08f, 0f, 0.3f);
            Material green = Prim.Mat(new Color(0.07f, 0.16f, 0.07f), 0.05f, 0f, 0.2f);
            List<Vector3> rv = new List<Vector3>();
            List<int> rt = new List<int>();
            List<Vector3> gv = new List<Vector3>();
            List<int> gt = new List<int>();
            for (int i = 0; i < n; i++)
            {
                Vector3 p0 = rim(i, 1f), p1 = rim(i + 1, 1f);
                Vector3 m = (p0 + p1) * 0.5f;
                float h = Mathf.Max(top[i], top[(i + 1) % n]);
                // 壁：底から屋根まで。道が通る所はその高さだけ開ける
                List<Vector2> gaps = new List<Vector2>();
                bool groundRoad = false;
                foreach (Vector3 q in roads)
                {
                    float dx = q.x - m.x, dz = q.z - m.z;
                    if (dx * dx + dz * dz > 11f * 11f) continue;
                    gaps.Add(new Vector2(q.y - 1.5f, q.y + 8.8f));
                    if (Mathf.Abs(q.y - groundY) < 4f) groundRoad = true;
                }
                gaps.Sort((a, b) => a.x.CompareTo(b.x));
                float y = floor;
                foreach (Vector2 g in gaps)
                {
                    if (g.x > y + 0.3f) Prim.Box("OhashiWall", t, new Vector3(m.x, (y + Mathf.Min(g.x, h)) * 0.5f, m.z), Quaternion.LookRotation(p1 - p0, Vector3.up), new Vector3(1.2f, Mathf.Min(g.x, h) - y, Vector3.Distance(p0, p1) + 0.6f), wallMat, true);
                    y = Mathf.Max(y, g.y);
                    if (y >= h) break;
                }
                if (h > y + 0.3f) Prim.Box("OhashiWall", t, new Vector3(m.x, (y + h) * 0.5f, m.z), Quaternion.LookRotation(p1 - p0, Vector3.up), new Vector3(1.2f, h - y, Vector3.Distance(p0, p1) + 0.6f), wallMat, true);
                // 屋根（中心から扇形。中心はいちばん高い所）
                int b0 = rv.Count;
                rv.Add(new Vector3(c.x, peak, c.z)); rv.Add(new Vector3(p0.x, top[i], p0.z)); rv.Add(new Vector3(p1.x, top[(i + 1) % n], p1.z));
                rt.Add(b0); rt.Add(b0 + 2); rt.Add(b0 + 1);
                // まわりの地面の輪（地面の高さを走る道が通る所は敷かない）
                if (!groundRoad)
                {
                    int g0 = gv.Count;
                    gv.Add(rim(i, 1f) + Vector3.up * 0.12f); gv.Add(rim(i + 1, 1f) + Vector3.up * 0.12f);
                    gv.Add(rim(i + 1, 1.5f) + Vector3.up * 0.12f); gv.Add(rim(i, 1.5f) + Vector3.up * 0.12f);
                    gt.Add(g0); gt.Add(g0 + 2); gt.Add(g0 + 3);
                    gt.Add(g0); gt.Add(g0 + 1); gt.Add(g0 + 2);
                }
            }
            Mesh mesh = new Mesh();
            mesh.name = "OhashiRoof";
            mesh.SetVertices(rv);
            mesh.SetTriangles(rt, 0);
            mesh.RecalculateNormals();
            Make("OhashiRoof", t, mesh, green, false);
            if (gt.Count > 0)
            {
                Mesh gm = new Mesh();
                gm.name = "OhashiCollar";
                gm.SetVertices(gv);
                gm.SetTriangles(gt, 0);
                List<Vector2> uv = new List<Vector2>(gv.Count);
                foreach (Vector3 q in gv) uv.Add(new Vector2(q.x, q.z) / 24f);
                gm.SetUVs(0, uv);
                gm.RecalculateNormals();
                Make("OhashiCollar", t, gm, groundMat, false);
            }
        }

        static float NearestDist(RoadPath M, Vector3 p)
        {
            Vector3 q = M.Point(NearestS(M, p), 0f);
            return Vector2.Distance(new Vector2(q.x, q.z), new Vector2(p.x, p.z));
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
        static void BuildStreetBelow(Transform ch, RoadPath M, float s0, float s1, Func<float, float> mid, Func<float, float> lo, Func<float, float> hi, Func<float, float> roadY,
            Func<float, float, float> groundAt, Material street, Material walk, Material steel, Material lampHead, Material head, Material tail,
            HighwayStreamer streamer, System.Random rng, Func<float, float> rampLat = null)
        {
            Func<float, float> dy = s => groundAt(s, mid(s)) - roadY(s) + 0.05f;
            LampGlow.Builder glow = new LampGlow.Builder();
            StripF("Street", ch, M, s0, s1, lo, hi, dy, 20f, street, false, 6f);
            StripF("Walk", ch, M, s0, s1, s => lo(s) - 6f, s => lo(s) - 0.2f, s => dy(s) + 0.18f, 20f, walk, false, 6f);
            StripF("Walk", ch, M, s0, s1, s => hi(s) + 0.2f, s => hi(s) + 6f, s => dy(s) + 0.18f, 20f, walk, false, 6f);
            // 縁石（角を少し落とした段差）と、車道の端の側溝（コンクリートの帯）
            CurbF("Curb", ch, M, s0, s1, lo, dy, -1, CurbMat());
            CurbF("Curb", ch, M, s0, s1, hi, dy, 1, CurbMat());
            StripF("Gutter", ch, M, s0, s1, lo, s => lo(s) + 0.45f, s => dy(s) + 0.012f, 4f, CurbMat(), false, 6f);
            StripF("Gutter", ch, M, s0, s1, s => hi(s) - 0.45f, hi, s => dy(s) + 0.012f, 4f, CurbMat(), false, 6f);
            {
                RoadDecals dec = new RoadDecals();
                Func<float, float> dh = s => dy(s) + 0.025f;
                // 側溝の格子ぶた（15m ごと）
                for (float s = Mathf.Ceil(s0 / 15f) * 15f + 4f; s < s1; s += 15f)
                {
                    dec.Add(M, s, lo(s) + 0.23f, dh(s), 0.42f, 0.9f, 14, 0f);
                    dec.Add(M, s + 7f, hi(s + 7f) - 0.23f, dh(s + 7f), 0.42f, 0.9f, 14, 0f);
                }
                // マンホール（車線の中に、ところどころ）
                for (float s = s0 + (float)rng.NextDouble() * 20f; s < s1; s += 22f + (float)rng.NextDouble() * 30f)
                {
                    float lat = Mathf.Lerp(mid(s) - 13f, mid(s) + 13f, (float)rng.NextDouble());
                    dec.Add(M, s, lat, dh(s), 0.75f, 0.75f, 12 + rng.Next(2), (float)rng.NextDouble() * 360f);
                }
                // 汚れ・補修跡・ひび・タイヤの跡
                for (float s = s0 + (float)rng.NextDouble() * 8f; s < s1; s += 6f + (float)rng.NextDouble() * 10f)
                    dec.AddRandom(M, s, lo(s) + 1f, hi(s) - 1f, dh, rng, true);
                dec.Build("StreetDecals", ch, DecalMat());
            }
            for (float s = Mathf.Ceil(s0 / 40f) * 40f; s < s1; s += 40f)
            {
                Quaternion rot = M.Rotation(s);
                for (int side = -1; side <= 1; side += 2)
                {
                    float lat = (side < 0 ? lo(s) : hi(s)) + side * 0.8f;
                    Vector3 b = M.Point(s, lat, dy(s));
                    if (CityKit.Ready)
                    {
                        CityKit.Place("KitStreetLamp", ch, b, side < 0 ? rot * Quaternion.Euler(0f, 180f, 0f) : rot, Vector3.one);
                        // 歩道の街路樹（街灯の間）
                        Quaternion tr = rot * Quaternion.Euler(0f, (s * 37f) % 360f, 0f);
                        CityKit.Place("KitTree", ch, M.Point(s + 20f, (side < 0 ? lo(s + 20f) : hi(s + 20f)) + side * 3.5f, dy(s + 20f) + 0.18f), tr, Vector3.one * (0.85f + ((s * 13f) % 7f) / 20f));
                    }
                    else
                    {
                        Prim.Box("StreetLampPole", ch, b + Vector3.up * 4f, rot, new Vector3(0.18f, 8f, 0.18f), steel);
                        Prim.Box("StreetLampHead", ch, b + Vector3.up * 8f + rot * new Vector3(-side * 1.2f, 0f, 0f), rot, new Vector3(1.6f, 0.15f, 0.4f), lampHead);
                    }
                    glow.Add(b + Vector3.up * 7.9f + rot * new Vector3(-side * 1.2f, 0f, 0f), new Color(1f, 0.85f, 0.65f), 0.7f);
                }
                streamer.AddLamp(M.Point(s, mid(s), dy(s) + 7.5f), new Color(1f, 0.85f, 0.65f));
            }
            glow.Build(ch, "LampGlowStreet");
            // 自販機（夜は明るく光る）と街灯の光だまり
            NightDress(ch, M, s0, s1, s => lo(s) - 5.3f, s => hi(s) + 5.3f, s => dy(s) + 0.18f, s => side => side < 0 ? lo(s) - 0.8f : hi(s) + 0.8f, rng);
            // 店先ののぼり旗と立て看板
            ShopFronts(ch, M, s0, s1, lo, hi, s => dy(s) + 0.18f);
        }

        /// <summary>
        /// 線（10m おき）の、半径 minR より急な折れ目のまわり（前後 4 点）だけを水平方向にならす。ほかの所は動かさない。
        /// </summary>
        static void SmoothKinks(List<Vector3> pts, float minR, string label)
        {
            int at;
            float r0 = MinRadius(pts, 0, out at);
            if (r0 >= minR) return;
            int moved = 0;
            // 本物の急カーブを削りすぎないよう、回数は少なめ（1 回で最大 0.5m ほどしか動かない）
            for (int pass = 0; pass < 8; pass++)
            {
                bool any = false;
                bool[] near = new bool[pts.Count];
                for (int i = 1; i < pts.Count - 1; i++)
                {
                    Vector3 a = pts[i] - pts[i - 1], b = pts[i + 1] - pts[i];
                    a.y = b.y = 0f;
                    float la = a.magnitude, lb = b.magnitude;
                    if (la < 0.01f || lb < 0.01f) continue;
                    float ang = Vector3.Angle(a, b) * Mathf.Deg2Rad;
                    if (ang > 1e-4f && (la + lb) * 0.5f / ang < minR)
                    {
                        any = true;
                        for (int k = Mathf.Max(1, i - 4); k <= Mathf.Min(pts.Count - 2, i + 4); k++) near[k] = true;
                    }
                }
                if (!any) break;
                Vector3[] old = pts.ToArray();
                for (int i = 1; i < pts.Count - 1; i++)
                {
                    if (!near[i]) continue;
                    Vector3 p = old[i];
                    p.x = (old[i - 1].x + p.x * 2f + old[i + 1].x) * 0.25f;
                    p.z = (old[i - 1].z + p.z * 2f + old[i + 1].z) * 0.25f;
                    pts[i] = p;
                    moved++;
                }
            }
            float r1 = MinRadius(pts, 0, out at);
            Debug.Log("[" + label + "の折れ目をならした] いちばん急な曲がり 半径 " + r0.ToString("F0") + "m → " + r1.ToString("F0") + "m（" + at + " 点目付近）");
        }

        /// <summary>いちばん急な曲がり（半径 m）と、その点の番号。</summary>
        static float MinRadius(List<Vector3> pts, int from, out int at)
        {
            float best = float.MaxValue;
            at = -1;
            for (int i = Mathf.Max(1, from); i < pts.Count - 1; i++)
            {
                Vector3 a = pts[i] - pts[i - 1], b = pts[i + 1] - pts[i];
                a.y = b.y = 0f;
                float la = a.magnitude, lb = b.magnitude;
                if (la < 0.01f || lb < 0.01f) { best = 0f; at = i; continue; }
                float ang = Vector3.Angle(a, b) * Mathf.Deg2Rad;
                float r = ang < 1e-4f ? float.MaxValue : (la + lb) * 0.5f / ang;
                if (r < best) { best = r; at = i; }
            }
            return best;
        }

        /// <summary>
        /// 本線から横へずらして作ったランプ・一般道の線（10m おき）の、輪になった所・急に折れた所をほどく。pts[0..from] は動かさない。
        /// 1) 前の向きから 60° 以上折り返す点を捨てる　2) 水平方向にならす（高さはそのまま）。曲がりが半径 60m より急なうちは繰り返す。
        /// </summary>
        static void CleanOffsetPath(List<Vector3> pts, int from, string label)
        {
            from = Mathf.Clamp(from, 0, pts.Count - 1);
            int at;
            float r0 = MinRadius(pts, from, out at);
            for (int i = from + 1; i < pts.Count - 1; )
            {
                Vector3 a = pts[i] - pts[i - 1], b = pts[i + 1] - pts[i];
                a.y = b.y = 0f;
                if (a.sqrMagnitude < 1f || Vector3.Angle(a, b) > 60f) pts.RemoveAt(i); else i++;
            }
            for (int pass = 0; pass < 40 && MinRadius(pts, from, out at) < 60f; pass++)
                for (int i = from + 1; i < pts.Count - 1; i++)
                {
                    Vector3 p = pts[i];
                    p.x = (pts[i - 1].x + p.x * 2f + pts[i + 1].x) * 0.25f;
                    p.z = (pts[i - 1].z + p.z * 2f + pts[i + 1].z) * 0.25f;
                    pts[i] = p;
                }
            float r1 = MinRadius(pts, from, out at);
            if (r0 < 60f) Debug.Log("[" + label + "の線をならした] いちばん急な曲がり 半径 " + r0.ToString("F0") + "m → " + (r1 > 1e6f ? "∞" : r1.ToString("F0")) + "m");
        }

        static Material shopSignMat;
        /// <summary>のぼり旗・立て看板の模様（Resources/Street/street_signs：上 2 段 = のぼり 16 種、下 1 段 = 立て看板 8 種）。</summary>
        static Material ShopSignMat()
        {
            if (shopSignMat != null) return shopSignMat;
            Texture2D tex = Resources.Load<Texture2D>("Street/street_signs");
            if (tex == null) return null;
            tex.anisoLevel = 4;
            // 夜は街灯や店の明かりで少し見えるように、ほんのり光らせる
            shopSignMat = Prim.MatTex(tex, Color.white, TimeOfDay.IsDay ? 0f : 0.22f, 0f, 0.25f);
            return shopSignMat;
        }

        /// <summary>
        /// 下道の歩道の店側に、のぼり旗（2〜4 本ひと組）と立て看板を置く。形は 1 つの網にまとめる（当たり判定なし）。
        /// のぼりは車から読めるよう、道に沿って走る向きへ面を向ける（少しずつ角度をずらす）。
        /// </summary>
        static void ShopFronts(Transform ch, RoadPath M, float s0, float s1, Func<float, float> lo, Func<float, float> hi, Func<float, float> walkY)
        {
            Material mat = ShopSignMat();
            if (mat == null || s1 - s0 < 10f) return;
            System.Random r = new System.Random(Mathf.RoundToInt(s0 * 3.7f) + 911);
            QuadBatch faces = new QuadBatch();
            BoxBatch poles = new BoxBatch();
            Vector3 up = Vector3.up;
            for (int side = -1; side <= 1; side += 2)
            {
                for (float s = s0 + 6f + (float)r.NextDouble() * 20f; s < s1 - 6f; s += 16f + (float)r.NextDouble() * 34f)
                {
                    Quaternion rot = M.Rotation(s);
                    Vector3 tan = rot * Vector3.forward, lat = rot * Vector3.right;
                    float curb = side < 0 ? lo(s) : hi(s);
                    if (r.NextDouble() < 0.3)
                    {
                        // 立て看板（A 型）：店の前、道に沿って走る車から読める向き
                        int cell = r.Next(8);
                        Rect uv = new Rect(cell / 8f, 0f, 1f / 8f, 0.25f);
                        Vector3 b = M.Point(s, curb + side * 4.3f, walkY(s));
                        for (int f = -1; f <= 1; f += 2)
                        {
                            Vector3 n = tan * f;
                            Vector3 ud = -Vector3.Cross(up, n).normalized;
                            Vector3 bottom = b + n * 0.2f, top = b + up * 0.92f + n * 0.02f;
                            faces.AddFace(bottom - ud * 0.26f, ud, top - bottom, 0.52f, 1f, n, uv);
                        }
                        continue;
                    }
                    // のぼり旗：同じ柄を 2〜4 本、1.2m おきに
                    int kind = r.Next(16), count = 2 + r.Next(3);
                    Rect fuv = new Rect((kind % 8) / 8f, 1f - (kind / 8 + 1) * 384f / 1024f, 1f / 8f, 384f / 1024f);
                    float yaw = ((float)r.NextDouble() - 0.5f) * 50f + (r.NextDouble() < 0.5 ? 0f : 180f);
                    for (int k = 0; k < count; k++)
                    {
                        float ss = s + k * 1.2f;
                        if (ss > s1 - 2f) break;
                        Vector3 b = M.Point(ss, curb + side * (4.9f + (float)r.NextDouble() * 0.3f), walkY(ss));
                        Vector3 n = Quaternion.AngleAxis(yaw + ((float)r.NextDouble() - 0.5f) * 10f, up) * M.Rotation(ss) * Vector3.forward;
                        Vector3 ud = -Vector3.Cross(up, n).normalized;
                        // 竿（白い細い棒）と上の横棒
                        poles.Add(b + up * 1.35f, Quaternion.LookRotation(n), new Vector3(0.035f, 2.7f, 0.035f));
                        poles.Add(b + up * 2.6f + ud * 0.31f, Quaternion.LookRotation(n), new Vector3(0.62f, 0.025f, 0.025f));
                        Vector3 o = b + up * 0.72f + ud * 0.02f;
                        faces.AddFace(o, ud, up, 0.6f, 1.8f, n, fuv);
                        faces.AddFace(o + ud * 0.6f, -ud, up, 0.6f, 1.8f, -n, fuv);   // 裏（文字は裏からも読める向き）
                    }
                }
            }
            faces.Build("ShopFlags", ch, mat);
            poles.Build("ShopFlagPoles", ch, Prim.Mat(new Color(0.85f, 0.85f, 0.83f), 0f, 0.3f, 0.45f));
        }

        /// <summary>
        /// 路面の素材に「細かい模様（詳細マップ）」を重ねる。Resources/Road/name（灰色・平均 0.5）と name_n（法線）。
        /// tx, ty：路面の UV（横は道幅で 0〜1、縦は 20m で 1）に対する繰り返しの数。ファイルが無ければ何もしない。
        /// </summary>
        static readonly HashSet<Material> brightened = new HashSet<Material>();
        static void AsphaltDetail(Material m, string name, float tx, float ty, float bright)
        {
            if (m == null || !m.HasProperty("_DetailAlbedoMap")) return;
            Texture2D a = Resources.Load<Texture2D>("Road/" + name);
            if (a == null) return;
            // 実際のアスファルトの明るさ（乾いた昼は中くらいの灰色）に近づける。1 つの素材に 1 回だけ
            if (brightened.Add(m) && m.HasProperty("_BaseColor"))
            {
                Color c = m.GetColor("_BaseColor");
                m.SetColor("_BaseColor", new Color(Mathf.Min(1f, c.r * bright), Mathf.Min(1f, c.g * bright), Mathf.Min(1f, c.b * bright), c.a));
            }
            Texture2D n = Resources.Load<Texture2D>("Road/" + name + "_n");
            m.SetTexture("_DetailAlbedoMap", a);
            m.SetTextureScale("_DetailAlbedoMap", new Vector2(tx, ty));
            if (m.HasProperty("_DetailAlbedoMapScale")) m.SetFloat("_DetailAlbedoMapScale", 1f);
            if (n != null && m.HasProperty("_DetailNormalMap"))
            {
                m.SetTexture("_DetailNormalMap", n);
                if (m.HasProperty("_DetailNormalMapScale")) m.SetFloat("_DetailNormalMapScale", 0.9f);
                // 元の法線が無い路面でも、法線マップの処理を有効にすると細かい模様の凹凸が効く（元は平らのまま）
                m.EnableKeyword("_NORMALMAP");
            }
            m.EnableKeyword("_DETAIL_MULX2");
        }

        static Material decalMat, curbMat;
        /// <summary>路面に重ねる汚れ・補修跡などの模様（Resources/Decals/road_decals、4×4 のマス）。</summary>
        public static Material DecalMat()
        {
            if (decalMat != null) return decalMat;
            Texture2D tex = Resources.Load<Texture2D>("Decals/road_decals");
            Material m = Prim.MatGlass(Color.white, 0.35f);
            if (tex != null)
            {
                m.mainTexture = tex;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            }
            m.color = Color.white;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            m.renderQueue = 2990;   // 透明の物の中では先に（ガラスや光の玉より前）
            decalMat = m;
            return m;
        }

        /// <summary>縁石・側溝のコンクリート（少し白っぽい）。</summary>
        static Material CurbMat()
        {
            if (curbMat != null) return curbMat;
            curbMat = Prim.MatTex(CachedTex("curb", () => MeshGen.ConcreteTexture(12, new Color(0.62f, 0.62f, 0.6f))), Color.white, 0f, 0f, 0.2f);
            return curbMat;
        }

        /// <summary>
        /// 縁石：車道の端（lat）から外側（side の向き）へ、高さ 0.19m の段差。角を少し落とす。
        /// 車道の高さは h(s)（道ごとに地面の高さが違うため、場所ごとに変える）。
        /// </summary>
        static void CurbF(string name, Transform parent, RoadPath path, float s0, float s1, Func<float, float> lat, Func<float, float> h, int side, Material mat)
        {
            if (s1 - s0 < 1f) return;
            Vector2[] prof = { new Vector2(0f, 0f), new Vector2(0f, 0.14f), new Vector2(0.04f, 0.19f), new Vector2(0.2f, 0.19f) };
            int n = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / 3f));
            List<Vector3> v = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<int> tri = new List<int>();
            for (int k = 0; k < prof.Length - 1; k++)
            {
                int b0 = v.Count;
                for (int i = 0; i <= n; i++)
                {
                    float s = Mathf.Lerp(s0, s1, (float)i / n);
                    Vector3 pos, tan, rgt;
                    path.Sample(s, out pos, out tan, out rgt);
                    Vector3 o = pos + rgt * lat(s) + Vector3.up * h(s);
                    v.Add(o + rgt * (side * prof[k].x) + Vector3.up * prof[k].y);
                    v.Add(o + rgt * (side * prof[k + 1].x) + Vector3.up * prof[k + 1].y);
                    uv.Add(new Vector2(k * 0.1f, s * 0.25f));
                    uv.Add(new Vector2((k + 1) * 0.1f, s * 0.25f));
                }
                for (int i = 0; i < n; i++)
                {
                    int a = b0 + i * 2;
                    if (side > 0) { tri.Add(a); tri.Add(a + 2); tri.Add(a + 1); tri.Add(a + 1); tri.Add(a + 2); tri.Add(a + 3); }
                    else { tri.Add(a); tri.Add(a + 1); tri.Add(a + 2); tri.Add(a + 1); tri.Add(a + 3); tri.Add(a + 2); }
                }
            }
            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Make(name, parent, mesh, mat, false);
        }

        static readonly Dictionary<Material, Vector2> roadBase = new Dictionary<Material, Vector2>();
        static readonly Dictionary<Material, Color> roadColor = new Dictionary<Material, Color>();
        /// <summary>濡れ具合（0〜1）に合わせて、路面のつやと暗さを変える（元の値を覚えておく）。</summary>
        public static void WetRoadLook(float wet, params Material[] mats)
        {
            foreach (Material m in mats)
            {
                if (m == null || !m.HasProperty("_Smoothness")) continue;
                Vector2 b;
                if (!roadBase.TryGetValue(m, out b))
                {
                    float metal = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
                    b = new Vector2(Mathf.Min(m.GetFloat("_Smoothness"), 0.28f), metal);   // 乾いたアスファルトはつやが少ない（空が映って青黒く見えないように）
                    roadBase[m] = b;
                }
                m.SetFloat("_Smoothness", Mathf.Lerp(b.x, 0.88f, wet));
                if (m.HasProperty("_BaseColor"))
                {
                    Color c0;
                    if (!roadColor.TryGetValue(m, out c0)) { c0 = m.GetColor("_BaseColor"); roadColor[m] = c0; }
                    float k = Mathf.Lerp(1f, 0.62f, wet);
                    m.SetColor("_BaseColor", new Color(c0.r * k, c0.g * k, c0.b * k, c0.a));
                }
            }
        }

        /// <summary>事故現場：左車線にぶつかった車 2 台、矢印板の標識車、パトカー、斜めに並べたパイロン。</summary>
        static void BuildAccident(Transform t, RoadPath M, float s, Material steel)
        {
            float lane = CourseBuilder.Lane1;
            Quaternion rot = M.Rotation(s);
            bool night = !TimeOfDay.IsDay;
            // ぶつかった 2 台（当たり判定あり。一般車はこの手前で止まる）
            GameObject wreck = new GameObject("Wreck");
            wreck.transform.SetParent(t, false);
            wreck.transform.SetPositionAndRotation(M.Point(s, lane, 0f), rot);
            Prim.Box("WreckCarA", wreck.transform, new Vector3(0.2f, 0.75f, 0f), Quaternion.Euler(0f, 28f, 0f), new Vector3(1.8f, 1.4f, 4.4f), Prim.Mat(new Color(0.8f, 0.8f, 0.82f), 0f, 0.5f, 0.6f));
            Prim.Box("WreckCarB", wreck.transform, new Vector3(-0.35f, 0.75f, 6.4f), Quaternion.Euler(0f, -17f, 4f), new Vector3(1.8f, 1.4f, 4.6f), Prim.Mat(new Color(0.1f, 0.15f, 0.35f), 0f, 0.5f, 0.6f));
            for (int k = 0; k < 6; k++)
                Prim.Box("Debris", wreck.transform, new Vector3(-1.2f + k * 0.5f, 0.05f, 2.6f + (k % 3) * 0.7f), Quaternion.Euler(0f, k * 47f, 0f), new Vector3(0.4f, 0.06f, 0.25f), Prim.Mat(new Color(0.2f, 0.2f, 0.22f)));
            BoxCollider wc = wreck.AddComponent<BoxCollider>();
            wc.center = new Vector3(0f, 1f, 3.2f);
            wc.size = new Vector3(3.0f, 2f, 11.5f);
            Rigidbody wr = wreck.AddComponent<Rigidbody>();
            wr.isKinematic = true;
            wreck.AddComponent<Obstacle>();

            // 標識車（後ろに光る矢印板。右へ寄れ）
            GameObject sign = new GameObject("SignTruck");
            sign.transform.SetParent(t, false);
            sign.transform.SetPositionAndRotation(M.Point(s - 34f, lane, 0f), M.Rotation(s - 34f));
            Prim.Box("Body", sign.transform, new Vector3(0f, 1.5f, 0f), Quaternion.identity, new Vector3(2.2f, 2.4f, 6.4f), Prim.Mat(new Color(0.95f, 0.78f, 0.1f), 0f, 0.2f, 0.5f));
            Prim.Box("Board", sign.transform, new Vector3(0f, 3.4f, -3.0f), Quaternion.identity, new Vector3(2.0f, 1.5f, 0.12f), Prim.Mat(new Color(0.04f, 0.04f, 0.04f)));
            Material amber = Prim.Mat(new Color(1f, 0.6f, 0.08f), 6f);
            List<Renderer> arrow = new List<Renderer>();
            arrow.Add(Prim.Box("Arrow", sign.transform, new Vector3(0f, 3.4f, -3.08f), Quaternion.identity, new Vector3(1.2f, 0.16f, 0.02f), amber).GetComponent<Renderer>());
            arrow.Add(Prim.Box("Arrow", sign.transform, new Vector3(0.45f, 3.57f, -3.08f), Quaternion.Euler(0f, 0f, -40f), new Vector3(0.5f, 0.16f, 0.02f), amber).GetComponent<Renderer>());
            arrow.Add(Prim.Box("Arrow", sign.transform, new Vector3(0.45f, 3.23f, -3.08f), Quaternion.Euler(0f, 0f, 40f), new Vector3(0.5f, 0.16f, 0.02f), amber).GetComponent<Renderer>());
            BoxCollider sc = sign.AddComponent<BoxCollider>();
            sc.center = new Vector3(0f, 1.5f, 0f);
            sc.size = new Vector3(2.2f, 3f, 6.4f);
            sign.AddComponent<Rigidbody>().isKinematic = true;
            sign.AddComponent<Obstacle>();
            HazardBlinker ba = sign.AddComponent<HazardBlinker>();
            ba.targets = arrow.ToArray();
            ba.period = 1.0f;

            // パトカー（赤色灯が回る）
            GameObject pc = new GameObject("PoliceCar");
            pc.transform.SetParent(t, false);
            pc.transform.SetPositionAndRotation(M.Point(s + 16f, lane - 0.2f, 0f), M.Rotation(s + 16f) * Quaternion.Euler(0f, -8f, 0f));
            Prim.Box("Lower", pc.transform, new Vector3(0f, 0.55f, 0f), Quaternion.identity, new Vector3(1.8f, 0.6f, 4.6f), Prim.Mat(new Color(0.04f, 0.04f, 0.05f), 0f, 0.5f, 0.7f));
            Prim.Box("Upper", pc.transform, new Vector3(0f, 1.12f, -0.2f), Quaternion.identity, new Vector3(1.75f, 0.55f, 2.6f), Prim.Mat(new Color(0.95f, 0.95f, 0.96f), 0f, 0.4f, 0.7f));
            Renderer bar = Prim.Box("LightBar", pc.transform, new Vector3(0f, 1.48f, -0.1f), Quaternion.identity, new Vector3(1.3f, 0.16f, 0.35f), Prim.Mat(new Color(1f, 0.05f, 0.03f), 8f)).GetComponent<Renderer>();
            BoxCollider pcc = pc.AddComponent<BoxCollider>();
            pcc.center = new Vector3(0f, 0.8f, 0f);
            pcc.size = new Vector3(1.8f, 1.6f, 4.6f);
            pc.AddComponent<Rigidbody>().isKinematic = true;
            pc.AddComponent<Obstacle>();
            HazardBlinker bp = pc.AddComponent<HazardBlinker>();
            bp.targets = new[] { bar };
            bp.period = 0.5f;
            if (night)
            {
                Light l = new GameObject("PoliceLight").AddComponent<Light>();
                l.transform.SetParent(pc.transform, false);
                l.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                l.type = LightType.Point;
                l.color = new Color(1f, 0.1f, 0.05f);
                l.range = 16f;
                l.intensity = 14f;
                l.shadows = LightShadows.None;
                bp.lamp = l;
                Light la = new GameObject("ArrowLight").AddComponent<Light>();
                la.transform.SetParent(sign.transform, false);
                la.transform.localPosition = new Vector3(0f, 3.4f, -4.5f);
                la.type = LightType.Point;
                la.color = new Color(1f, 0.6f, 0.1f);
                la.range = 14f;
                la.intensity = 10f;
                la.shadows = LightShadows.None;
                ba.lamp = la;
            }

            // パイロン：左の壁から車線の中ほどまで斜めに並べて、右の車線へ寄せる
            Material cone = Prim.Mat(new Color(1f, 0.35f, 0.05f), 0.6f);
            Material band = Prim.Mat(new Color(0.95f, 0.95f, 0.95f), 0.4f);
            for (float q = s - 130f; q <= s + 30f; q += 6f)
            {
                float w = Mathf.Clamp01((q - (s - 130f)) / 80f);
                float lat = Mathf.Lerp(lane - 1.7f, lane + 1.9f, w);
                Vector3 b = M.Point(q, lat, 0f);
                Prim.Cylinder("Cone", t, b + Vector3.up * 0.35f, 0.32f, 0.7f, cone);
                Prim.Cylinder("ConeBand", t, b + Vector3.up * 0.48f, 0.27f, 0.1f, band);
            }
        }

        /// <summary>一般道の歩道・街灯・並木（東名側の料金所まわりなど）。</summary>
        static void DressStreet(Transform t, RoadPath P, float a, float b, float hw, Material walk, HighwayStreamer streamer, int houseSide = 0)
        {
            if (b - a < 10f) return;
            // 道の外側（本線から離れる側）に、2〜4 階の家や店
            if (houseSide != 0)
            {
                System.Random hr = new System.Random(Mathf.RoundToInt(a * 13f + b * 3f));
                BuildingGen.Palette hp = BuildingGen.MakePalette();
                for (float s = a + 8f; s < b - 8f; )
                {
                    float w = 9f + (float)hr.NextDouble() * 7f, d = 9f + (float)hr.NextDouble() * 5f;
                    float h = 6f + (float)hr.NextDouble() * 7f;
                    Vector3 pos, tan, right;
                    P.Sample(s + w * 0.5f, out pos, out tan, out right);
                    Vector3 p = pos + right * (houseSide * (hw + 3.5f + 1.2f + d * 0.5f)) - Vector3.up * 0.3f;
                    float yaw = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg;
                    BuildingGen.Build(t, p, yaw, w, d, h, houseSide < 0 ? 1 : -1, false, hr, hp);
                    s += w + 1.5f + (float)hr.NextDouble() * 4f;
                }
            }
            StripF("Walk", t, P, a, b, s => -hw - 3.5f, s => -hw, s => 0.14f, 20f, walk, true, 6f);
            StripF("Walk", t, P, a, b, s => hw, s => hw + 3.5f, s => 0.14f, 20f, walk, true, 6f);
            System.Random rng = new System.Random(Mathf.RoundToInt(a * 7f + b));
            for (float s = a + 6f; s < b; s += 36f)
            {
                Quaternion rot = P.Rotation(s);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 basePos = P.Point(s, side * (hw + 0.6f), 0.14f);
                    if (CityKit.Ready)
                    {
                        CityKit.Place("KitStreetLamp", t, basePos, side < 0 ? rot * Quaternion.Euler(0f, 180f, 0f) : rot, Vector3.one);
                        if (s + 18f < b) CityKit.Place("KitTree", t, P.Point(s + 18f, side * (hw + 2.4f), 0.14f), rot * Quaternion.Euler(0f, (s * 37f) % 360f, 0f), Vector3.one * 0.9f);
                    }
                    else Prim.Box("StreetLampPole", t, basePos + Vector3.up * 4f, rot, new Vector3(0.18f, 8f, 0.18f), Prim.Mat(new Color(0.5f, 0.5f, 0.52f), 0f, 0.6f, 0.4f));
                }
                streamer.AddLamp(P.Point(s, 0f, 7.5f), new Color(1f, 0.85f, 0.65f));
            }
            NightDress(t, P, a, b, s => -hw - 3.2f, s => hw + 3.2f, s => 0.14f, s => side => side * (hw + 0.6f), rng);
        }

        static Material glowMat;
        /// <summary>夜の街灯の下の光だまり（足し算で明るくする丸いぼかし）。</summary>
        static Material GlowMat()
        {
            if (glowMat != null)
            {
                if (glowMat.HasProperty("_EmissionColor")) glowMat.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.42f) * 0.55f * (1f + 1.3f * NightVisuals.Wetness));
                return glowMat;
            }
            const int n = 64;
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            Color32[] px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dz = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dz * dz);
                    float g = Mathf.Clamp01(1f - r);
                    g = g * g * (3f - 2f * g);
                    byte v = (byte)Mathf.RoundToInt(g * 255f);
                    px[y * n + x] = new Color32(v, v, v, v);
                }
            tex.SetPixels32(px);
            tex.Apply();
            Material m = Prim.MatGlass(new Color(0f, 0f, 0f, 1f), 0f);
            m.mainTexture = tex;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.42f) * 0.55f);
                if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", tex);
            }
            m.renderQueue = 3010;
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.42f) * 0.55f * (1f + 1.3f * NightVisuals.Wetness));
            glowMat = m;
            return m;
        }

        /// <summary>歩道の自販機（夜は光る）と、夜の街灯の下の光だまり。</summary>
        static Material[] vendingFronts;
        /// <summary>自販機の前面の絵（Resources/Street/vending：横に 4 色。_e は夜の明かり）。無ければ null。</summary>
        static Material VendingFront(int color)
        {
            if (vendingFronts == null)
            {
                vendingFronts = new Material[4];
                Texture2D tex = Resources.Load<Texture2D>("Street/vending");
                Texture2D em = Resources.Load<Texture2D>("Street/vending_e");
                if (tex == null) return null;
                tex.anisoLevel = 4;
                for (int i = 0; i < 4; i++)
                {
                    Material m = Prim.MatTex(tex, Color.white, TimeOfDay.IsDay ? 0.15f : 1.3f, 0f, 0.7f, em);
                    m.mainTextureScale = new Vector2(0.25f, 1f);
                    m.mainTextureOffset = new Vector2(i * 0.25f, 0f);
                    if (m.HasProperty("_BaseMap")) { m.SetTextureScale("_BaseMap", new Vector2(0.25f, 1f)); m.SetTextureOffset("_BaseMap", new Vector2(i * 0.25f, 0f)); }
                    vendingFronts[i] = m;
                }
            }
            return vendingFronts[Mathf.Clamp(color, 0, 3)];
        }

        static void NightDress(Transform t, RoadPath P, float a, float b, Func<float, float> leftOuter, Func<float, float> rightOuter, Func<float, float> h,
            Func<float, Func<int, float>> lampLat, System.Random rng)
        {
            bool night = !TimeOfDay.IsDay;
            Color[] vend = { new Color(0.92f, 0.92f, 0.95f), new Color(0.75f, 0.1f, 0.1f), new Color(0.1f, 0.3f, 0.75f), new Color(0.1f, 0.55f, 0.3f) };
            for (float s = Mathf.Ceil(a / 70f) * 70f + 23f; s < b; s += 70f)
            {
                if (rng.NextDouble() < 0.35) continue;
                int side = rng.NextDouble() < 0.5 ? -1 : 1;
                float lat = side < 0 ? leftOuter(s) : rightOuter(s);
                Quaternion rot = P.Rotation(s) * Quaternion.Euler(0f, side < 0 ? 90f : -90f, 0f);
                int cnt = 1 + rng.Next(2);
                for (int k = 0; k < cnt; k++)
                {
                    int ci = rng.Next(vend.Length);
                    Color c = vend[ci];
                    Vector3 pos = P.Point(s + k * 1.05f, lat, h(s) + 0.92f);
                    Material front = VendingFront(ci);
                    // 本体（前面の絵があるときは、本体は光らせない）
                    Prim.Box("Vending", t, pos, rot, new Vector3(1.0f, 1.84f, 0.8f), Prim.Mat(c, front != null ? 0f : (night ? 1.1f : 0.08f), 0f, 0.5f));
                    // 前面の絵（商品の窓・値段のボタン・取り出し口。夜は窓が光る）。本体の +z が道の側
                    if (front != null)
                    {
                        GameObject q = Prim.Quad("VendingFront", t, pos + rot * new Vector3(0f, 0f, 0.405f), rot * Quaternion.Euler(0f, 180f, 0f), 0.98f, 1.82f, front);
                        q.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
            }
            if (!night) return;
            Material g = GlowMat();
            for (float s = Mathf.Ceil(a / 40f) * 40f; s < b; s += 40f)
            {
                Quaternion flat = P.Rotation(s) * Quaternion.Euler(90f, 0f, 0f);
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject q = Prim.Quad("LampGlow", t, P.Point(s, lampLat(s)(side) - side * 2.5f, h(s) + 0.06f), flat, 11f, 11f, g);
                    MeshRenderer r = q.GetComponent<MeshRenderer>();
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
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
        static void OhashiLoop(Transform root, Vector3 c, float yaw, Material concrete, Material steel, List<Vector3> keepClear = null)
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
                if (keepClear != null && keepClear.Exists(q => (q.x - m.x) * (q.x - m.x) + (q.z - m.z) * (q.z - m.z) < 14f * 14f)) continue;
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

        /// <summary>
        /// ランプの橋脚（街の中で、ランプが地面より高い所だけ。24m おき）。main = ランプの距離 → 本線の距離、
        /// lat = その所のランプの横位置（地面の高さを調べる所）。田舎の IC は今までどおり盛り土で支える。
        /// </summary>
        static void RampPiers(Transform t, RoadPath path, float s0, float s1, Func<float, float> main, Func<float, float> lat,
            Func<float, bool> city, Func<float, float, float> groundAt, Material mat)
        {
            for (float rs = s0; rs < s1; rs += 24f)
            {
                float ms = main(rs);
                if (!city(ms)) continue;
                Vector3 top = path.Point(rs, 0f, -1.2f);
                float g = groundAt(ms, lat(rs)) - 0.5f;
                float h = top.y - g;
                if (h < 1.5f) continue;
                if (CityKit.Ready) CityKit.Place("KitPier", t, new Vector3(top.x, g, top.z), path.Rotation(rs), new Vector3(0.8f, h, 0.8f));
                else Prim.Box("RampPier", t, new Vector3(top.x, g + h * 0.5f, top.z), path.Rotation(rs), new Vector3(2f, h, 2f), mat);
            }
        }

        /// <summary>加速・減速車線の下の床版（幅が変わるので、6m ごとに幅を合わせた断面を並べる）。</summary>
        static void AuxDeck(Transform ch, RoadPath M, float s0, float s1, Func<float, float> l, Func<float, float> r, Material mat)
        {
            for (float a = s0; a < s1 - 0.1f; a += 6f)
            {
                float b = Mathf.Min(s1, a + 6f), m = (a + b) * 0.5f;
                float lo = l(m), hi = r(m);
                if (hi - lo < 0.6f) continue;
                Vector2[] prof = hi - lo >= 2.8f ? MeshGen.DeckProfile(lo, hi, 1.2f)
                    : new[] { new Vector2(hi, 0f), new Vector2(hi, -0.8f), new Vector2(lo, -0.8f), new Vector2(lo, 0f) };
                ExtrudeF("AuxDeck", ch, M, a, b, s => 0f, prof, mat, false, false, -0.03f, 3f);
            }
        }

        /// <summary>
        /// 地形の網（BuildTerrain）の、道の距離 s・横 o での高さ。網と同じ点と同じ三角形の割り方で補間するので、
        /// この高さに乗せた物（下道）は地形の面とぴったり重なる。
        /// </summary>
        static float TerrainMeshY(float c0, float c1, Func<float, float, float> terrainY, float s, float o)
        {
            int rows = Mathf.Max(1, Mathf.CeilToInt((c1 - c0) / 25f));
            float fr = Mathf.Clamp((s - c0) / Mathf.Max(0.01f, c1 - c0) * rows, 0f, rows - 0.0001f);
            int r = Mathf.FloorToInt(fr);
            float t = fr - r;
            float sa = Mathf.Lerp(c0, c1, (float)r / rows), sb = Mathf.Lerp(c0, c1, (float)(r + 1) / rows);
            float[] offs = o < 0f ? TerrLeftO : TerrRightO;
            if (o < offs[0] || o > offs[offs.Length - 1]) return terrainY(s, o);
            int k = 0;
            while (k < offs.Length - 2 && o > offs[k + 1]) k++;
            float u = Mathf.Clamp01((o - offs[k]) / (offs[k + 1] - offs[k]));
            float ya = terrainY(sa, offs[k]), yb = terrainY(sa, offs[k + 1]), yc = terrainY(sb, offs[k]), yd = terrainY(sb, offs[k + 1]);
            // 三角形 (a, c, b) と (b, c, d)：対角線は b（手前・外側）と c（奥・内側）を結ぶ
            if (u + t <= 1f) return ya + u * (yb - ya) + t * (yc - ya);
            return yd + (1f - u) * (yc - yd) + (1f - t) * (yb - yd);
        }

        static readonly float[] TerrLeftO = { -330f, -240f, -170f, -120f, -85f, -60f, -42f, -30f, -10.4f };
        static readonly float[] TerrRightO = { 22.6f, 30f, 42f, 60f, 85f, 120f, 170f, 240f, 330f };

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

            float[] leftO = TerrLeftO;
            float[] rightO = TerrRightO;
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
            // 昼は山の色と陰影を付け、遠くほど空の色に溶かす。昼・夜・太陽・空の色は、環境の共通の値をシェーダーが読む
            mat.SetFloat("_HazeFar", 7000f);   // 夜の霞の距離（昼はシェーダーで 2 倍）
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
        internal static TextMesh Text(Transform parent, string text, float height, Color color)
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
            go.GetComponent<MeshRenderer>().sharedMaterial = SignTextMat();
            return tm;
        }

        static Material signTextMat;
        /// <summary>看板の文字の材質（手前の物に隠れる。Resources/SignText.shader）。無ければフォントの標準の材質。</summary>
        static Material SignTextMat()
        {
            if (signTextMat != null) return signTextMat;
            Shader sh = Resources.Load<Shader>("SignText");
            if (sh == null || !sh.isSupported) return signFont.material;
            signTextMat = new Material(sh);
            signTextMat.mainTexture = signFont.material.mainTexture;
            // 新しい文字が増えてフォントの画像が作り直されたら、付け替える
            Font.textureRebuilt += f => { if (f == signFont && signTextMat != null) signTextMat.mainTexture = signFont.material.mainTexture; };
            return signTextMat;
        }

        /// <summary>文字の入った板。lines は上から順。rot の前（+Z）へ走る車から読める向き。</summary>
        /// <summary>標識・看板の大きさの倍率（門型の案内標識・道路わきの看板・料金所・SA の看板など。1 = もとの大きさ）。</summary>
        const float SignK = 0.65f;
        static float[] Scaled(float[] sizes)
        {
            float[] o = new float[sizes.Length];
            for (int i = 0; i < sizes.Length; i++) o[i] = sizes[i] * SignK;
            return o;
        }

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
            const float beamY = 7.0f;   // 板の下が路面から 5.5m ほど（前は 9m の梁に 7.6m×2.8m の板で、大きすぎた）
            Prim.Box("GantryPost", parent, left + Vector3.up * (beamY * 0.5f), rot, new Vector3(0.4f, beamY, 0.4f), steel);
            Prim.Box("GantryPost", parent, right + Vector3.up * (beamY * 0.5f), rot, new Vector3(0.4f, beamY, 0.4f), steel);
            Vector3 mid = (left + right) * 0.5f;
            float span = Vector3.Distance(left, right);
            Prim.Box("GantryBeam", parent, mid + Vector3.up * beamY, rot, new Vector3(span + 0.4f, 0.35f, 0.35f), steel);
            float lat = Mathf.Max(leftEdge + 4.4f, -2.4f);
            Vector3 center = path.Point(s, lat, beamY - 0.55f) + rot * new Vector3(0f, 0f, -0.45f);
            Board(parent, center, rot, 7.6f * SignK, 2.8f * SignK, mat, lines, Scaled(sizes));
            if (!string.IsNullOrEmpty(routeMark))
            {
                // 路線番号のマーク（白地に緑の数字）を板の左上に
                Transform g = new GameObject("RouteMark").transform;
                g.SetParent(parent, false);
                g.SetPositionAndRotation(center + rot * new Vector3(-3.1f * SignK, 0.75f * SignK, -0.08f), rot);
                Prim.Box("MarkBack", g, Vector3.zero, Quaternion.identity, new Vector3(1.05f * SignK, 0.9f * SignK, 0.05f), Prim.Mat(Color.white, 0.5f));
                TextMesh tm = Text(g, routeMark, 0.85f * SignK, new Color(0f, 0.36f, 0.18f));
                tm.transform.localPosition = new Vector3(0f, 0f, -0.04f);
                if (routeMark.Length > 1) tm.transform.localScale *= 0.8f;
            }
        }

        static void RoadsideBoard(Transform parent, RoadPath path, float s, float lateral, float bottom, Material steel, Material mat, string[] lines, float[] sizes, float width, float height)
        {
            Quaternion rot = path.Rotation(s);
            Vector3 p = path.Point(s, lateral, 0f);
            width *= SignK; height *= SignK;   // 看板は少し小さめに（大きすぎた）
            Prim.Box("SignPost", parent, p + Vector3.up * ((bottom + height) * 0.5f), rot, new Vector3(0.16f, bottom + height, 0.16f), steel);
            Board(parent, p + Vector3.up * (bottom + height * 0.5f) + rot * new Vector3(0f, 0f, -0.15f), rot, width, height, mat, lines, Scaled(sizes));
        }

        static void Portal(Transform parent, RoadPath path, float s, Material mat)
        {
            Quaternion rot = path.Rotation(s);
            Prim.Box("Portal", parent, path.Point(s, 7.6f, 0f) + Vector3.up * 11f, rot, new Vector3(40f, 5.6f, 1.2f), mat);
            Prim.Box("Portal", parent, path.Point(s, -11.2f, 0f) + Vector3.up * 6f, rot, new Vector3(5.6f, 14f, 1.2f), mat);
            Prim.Box("Portal", parent, path.Point(s, 26.4f, 0f) + Vector3.up * 6f, rot, new Vector3(5.6f, 14f, 1.2f), mat);
            Prim.Box("Portal", parent, path.Point(s, 7.6f, 0f) + Vector3.up * 4.5f, rot, new Vector3(0.9f, 9f, 1.2f), mat);
        }

        static void Tollgate(Transform parent, RoadPath path, float s, string name, Material steel, Material sign, bool exit = false)
        {
            Quaternion rot = path.Rotation(s);
            Prim.Box("TollRoof", parent, path.Point(s, 0f, 6.2f), rot, new Vector3(14f, 0.8f, 8f), Prim.Mat(new Color(0.75f, 0.78f, 0.8f), 0f, 0.3f, 0.4f));
            Prim.Box("TollRoofLight", parent, path.Point(s, 0f, 5.78f), rot, new Vector3(12f, 0.05f, 6f), Prim.Mat(new Color(0.95f, 0.98f, 1f), 2.5f));
            for (int i = -1; i <= 1; i += 2)
            {
                Prim.Box("TollPillar", parent, path.Point(s, i * 6.2f, 3f), rot, new Vector3(0.5f, 6f, 0.5f), steel);
                Prim.Box("TollBooth", parent, path.Point(s, i * 4.6f, 1.2f), rot, new Vector3(1.4f, 2.4f, 4f), Prim.Mat(new Color(0.85f, 0.85f, 0.9f), 0.2f));
            }
            Board(parent, path.Point(s, 0f, 7.4f) + rot * new Vector3(0f, 0f, -4.1f), rot, 9f * SignK, 1.4f * SignK, sign, new[] { name }, new[] { 0.8f * SignK });
            // ETC 専用の表示（紫）と、開け閉めするバー
            Board(parent, path.Point(s, 0f, 5.0f) + rot * new Vector3(0f, 0f, -4.15f), rot, 3.6f * SignK, 0.9f * SignK, Prim.Mat(new Color(0.42f, 0.12f, 0.62f), 0.5f), new[] { "ETC専用" }, new[] { 0.55f * SignK });
            for (int i = -1; i <= 1; i += 2)
                Prim.Box("TollIsland", parent, path.Point(s, i * 4.6f, 0.12f), rot, new Vector3(1.8f, 0.24f, 9f), Prim.Mat(new Color(0.9f, 0.75f, 0.1f), 0f, 0f, 0.3f));
            GameObject pivot = new GameObject("EtcBar");
            pivot.transform.SetParent(parent, false);
            pivot.transform.SetPositionAndRotation(path.Point(s + 3f, -3.7f, 1.0f), rot);
            Material yellow = Prim.Mat(new Color(1f, 0.82f, 0.1f), 0.3f), black = Prim.Mat(new Color(0.06f, 0.06f, 0.06f));
            for (int k = 0; k < 6; k++)
                Prim.Box("EtcBarPart", pivot.transform, new Vector3(0.45f + k * 0.9f, 0f, 0f), Quaternion.identity, new Vector3(0.9f, 0.12f, 0.08f), k % 2 == 0 ? yellow : black);
            Prim.Box("EtcPost", parent, path.Point(s + 3f, -4.05f, 0.55f), rot, new Vector3(0.5f, 1.1f, 0.5f), Prim.Mat(new Color(0.85f, 0.85f, 0.88f)));
            pivot.AddComponent<TollBar>().exit = exit;
            GameObject lg = new GameObject("TollLight");
            lg.transform.SetParent(parent, false);
            lg.transform.position = path.Point(s, 0f, 5.5f);
            lg.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Spot; l.spotAngle = 140f; l.range = 18f; l.intensity = 40f; l.color = new Color(0.9f, 0.95f, 1f);
        }

        /// <summary>ランプの外側の壁に、片腕の照明柱を 30m おきに立てる（腕は道の側 inward へ出す）。</summary>
        static void RampLamps(Transform parent, RoadPath path, float s0, float s1, Func<float, float> lat, float inward, Material steel, Material head, HighwayStreamer streamer)
        {
            LampGlow.Builder glow = new LampGlow.Builder();
            for (float s = s0; s < s1; s += 30f)
            {
                Quaternion rot = path.Rotation(s);
                Vector3 b = path.Point(s, lat(s), 0f);
                Vector3 h = rot * new Vector3(inward * 2.4f, 0f, 0f);
                Prim.Box("LampPole", parent, b + Vector3.up * 4.5f, rot, new Vector3(0.2f, 9f, 0.2f), steel);
                Prim.Box("LampArm", parent, b + h * 0.5f + Vector3.up * 9f, rot, new Vector3(2.4f, 0.12f, 0.12f), steel);
                Prim.Box("LampHead", parent, b + h + Vector3.up * 8.9f, rot, new Vector3(0.9f, 0.14f, 0.4f), head);
                if (streamer != null) streamer.AddLamp(b + h + Vector3.up * 8.7f, LampWarm);
                glow.Add(b + h + Vector3.up * 8.8f, LampWarm, 0.8f);
            }
            glow.Build(parent);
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
            for (int i = 0; i < 20; i++)   // 照明柱を詰めたので、路面を照らすライトも少し増やす（14 → 20）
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
    // 料金所の ETC バー：トラックが近づくと上がり、通ると「ピンポーン」と鳴る
    // =========================================================================
    public class TollBar : MonoBehaviour
    {
        /// <summary>出口の料金所か（出口で高速料金を精算する）。</summary>
        public bool exit;
        /// <summary>トラックがバーを通り過ぎたときに呼ばれる（引数：出口か）。</summary>
        public static System.Action<bool> Passed;
        bool passed;
        HighwayStreamer streamer;
        Quaternion baseRot;
        float angle, nextCheck;
        bool open, chimed;
        static AudioClip chime;

        void Start()
        {
            streamer = GetComponentInParent<HighwayStreamer>();
            baseRot = transform.rotation;
        }

        static AudioClip Chime()
        {
            if (chime != null) return chime;
            const int rate = 44100;
            float len = 0.62f;
            float[] d = new float[Mathf.RoundToInt(rate * len)];
            for (int i = 0; i < d.Length; i++)
            {
                float tt = (float)i / rate;
                float f = tt < 0.2f ? 1046.5f : 784f;            // ピン・ポーン
                float t0 = tt < 0.2f ? tt : tt - 0.2f;
                float env = Mathf.Exp(-t0 * (tt < 0.2f ? 9f : 5f)) * Mathf.Clamp01(t0 * 400f);
                d[i] = Mathf.Sin(2f * Mathf.PI * f * tt) * env * 0.35f;
            }
            chime = AudioClip.Create("EtcChime", d.Length, 1, rate, false);
            chime.SetData(d, 0);
            return chime;
        }

        void Update()
        {
            if (streamer == null || streamer.Truck == null) return;
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + 0.1f;
                Vector3 d = streamer.Truck.position - transform.position;
                Vector3 f = baseRot * Vector3.forward, r = baseRot * Vector3.right;
                float along = Vector3.Dot(d, f), side = Vector3.Dot(d, r);
                bool near = along > -30f && along < 10f && side > -4f && side < 12f && Mathf.Abs(d.y) < 8f;
                if (near && !open)
                {
                    open = true;
                    if (!chimed && along > -22f)
                    {
                        chimed = true;
                        AudioSource.PlayClipAtPoint(Chime(), streamer.Truck.position + Vector3.up * 2f, 0.8f);
                    }
                }
                else if (!near && open && along > 10f) open = false;
                if (!near && along < -40f) { chimed = false; passed = false; }
                if (!passed && along > 0.5f && along < 12f && side > -4f && side < 12f && Mathf.Abs(d.y) < 8f)
                {
                    passed = true;
                    if (Passed != null) Passed(exit);
                }
            }
            float target = open ? 82f : 0f;
            angle = Mathf.MoveTowards(angle, target, (open ? 110f : 60f) * Time.deltaTime);
            transform.rotation = baseRot * Quaternion.Euler(0f, 0f, angle);
        }
    }

    // =========================================================================
    // 高速の事故・渋滞：区間の中の一般車（とライバル）の速さを抑える
    // =========================================================================
    public class HighwayIncident : MonoBehaviour
    {
        Vector3[] pts;
        float s0, step, latMin, latMax;
        Func<float, float> cap;

        public void Init(Vector3[] pts, float s0, float step, Func<float, float> cap, float latMin, float latMax)
        {
            this.pts = pts; this.s0 = s0; this.step = step; this.cap = cap; this.latMin = latMin; this.latMax = latMax;
            TrafficCar.SpeedCap = Cap;
        }

        void OnDestroy()
        {
            if (TrafficCar.SpeedCap == (Func<Vector3, float>)Cap) TrafficCar.SpeedCap = null;
        }

        float Cap(Vector3 p)
        {
            if (pts == null || pts.Length < 2) return 999f;
            int best = -1;
            float bd = float.MaxValue;
            for (int i = 0; i < pts.Length; i++)
            {
                float dx = pts[i].x - p.x, dz = pts[i].z - p.z;
                float d = dx * dx + dz * dz;
                if (d < bd) { bd = d; best = i; }
            }
            if (bd > 70f * 70f) return 999f;
            Vector3 tan = pts[Mathf.Min(pts.Length - 1, best + 1)] - pts[Mathf.Max(0, best - 1)];
            tan.y = 0f;
            tan.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, tan);
            Vector3 rel = p - pts[best];
            float lat = Vector3.Dot(rel, right);
            if (lat < latMin || lat > latMax) return 999f;   // 反対車線は関係ない
            return cap(s0 + best * step + Vector3.Dot(rel, tan));
        }
    }

    /// <summary>
    /// 路面に重ねる模様の板を、かたまりごとに 1 つのメッシュにまとめて作る。
    /// 模様のマス：0〜3 補修跡、4〜7 ひび、8〜9 油じみ、10〜11 タイヤの跡、12〜13 マンホール、14 格子ぶた、15 水たまり。
    /// </summary>
    public class RoadDecals
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> nrm = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> tri = new List<int>();

        /// <summary>道の位置 s・横 lat・高さ h に、幅 w・長さ len の模様（マス cell）を、yaw 度まわして置く。</summary>
        public void Add(RoadPath P, float s, float lat, float h, float w, float len, int cell, float yaw)
        {
            if (s < 0f || s > P.Length) return;
            Vector3 c = P.Point(s, lat, h);
            Quaternion rot = P.Rotation(s) * Quaternion.Euler(0f, yaw, 0f);
            Vector3 ax = rot * Vector3.right * (w * 0.5f), az = rot * Vector3.forward * (len * 0.5f);
            int b = v.Count;
            v.Add(c - ax - az); v.Add(c + ax - az); v.Add(c - ax + az); v.Add(c + ax + az);
            for (int i = 0; i < 4; i++) nrm.Add(Vector3.up);
            float u0 = (cell % 4) * 0.25f, v0 = 0.75f - (cell / 4) * 0.25f, e = 0.004f;
            uv.Add(new Vector2(u0 + e, v0 + e)); uv.Add(new Vector2(u0 + 0.25f - e, v0 + e));
            uv.Add(new Vector2(u0 + e, v0 + 0.25f - e)); uv.Add(new Vector2(u0 + 0.25f - e, v0 + 0.25f - e));
            tri.Add(b); tri.Add(b + 2); tri.Add(b + 1);
            tri.Add(b + 1); tri.Add(b + 2); tri.Add(b + 3);
        }

        /// <summary>車線のどこか（l0〜l1）に、汚れ・補修跡・ひび・タイヤの跡などを 1 つ置く。</summary>
        public void AddRandom(RoadPath P, float s, float l0, float l1, Func<float, float> h, System.Random rng, bool street)
        {
            if (l1 - l0 < 1f) return;
            float r = (float)rng.NextDouble();
            float lat = Mathf.Lerp(l0, l1, (float)rng.NextDouble());
            float hh = h(s) + 0.001f * v.Count % 0.004f;   // 重なったときのちらつきを減らす
            if (r < 0.30f)        Add(P, s, lat, hh, 1.6f + (float)rng.NextDouble() * 2.5f, 1.6f + (float)rng.NextDouble() * 3f, 4 + rng.Next(4), (float)rng.NextDouble() * 360f);   // ひび
            else if (r < 0.52f)   Add(P, s, lat, hh, 1.8f + (float)rng.NextDouble() * 2.2f, 1.5f + (float)rng.NextDouble() * 4f, rng.Next(4), (float)(rng.NextDouble() - 0.5) * 8f);  // 補修跡
            else if (r < 0.70f)   Add(P, s, lat, hh, 2.0f, 7f + (float)rng.NextDouble() * 9f, 10 + rng.Next(2), (float)(rng.NextDouble() - 0.5) * 4f);                         // タイヤの跡
            else if (r < 0.88f)   Add(P, s, lat, hh, 1.0f + (float)rng.NextDouble() * 1.4f, 1.0f + (float)rng.NextDouble() * 1.8f, 8 + rng.Next(2), (float)rng.NextDouble() * 360f); // 油じみ
            else if (street && r < 0.94f) Add(P, s, lat, hh, 0.75f, 0.75f, 12 + rng.Next(2), (float)rng.NextDouble() * 360f);                                                  // マンホール
            else                  Add(P, s, lat, hh, 1.5f + (float)rng.NextDouble() * 2f, 1.2f + (float)rng.NextDouble() * 1.5f, 15, (float)rng.NextDouble() * 360f);          // 水たまりのしみ
        }

        public GameObject Build(string name, Transform parent, Material mat)
        {
            if (v.Count == 0) return null;
            Mesh mesh = new Mesh();
            mesh.name = name;
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(nrm);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return go;
        }
    }

    /// <summary>絵を貼る四角い板（のぼり旗・立て看板など）を、1 つのメッシュにまとめる。</summary>
    public class QuadBatch
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> tri = new List<int>();

        /// <summary>o = 左下、uDir = 右向き（長さ 1 あたり w 倍）、vDir = 上向き（h 倍）。normal の向きから見て表になる。</summary>
        public void AddFace(Vector3 o, Vector3 uDir, Vector3 vDir, float w, float h, Vector3 normal, Rect r)
        {
            int b = v.Count;
            v.Add(o); v.Add(o + uDir * w); v.Add(o + uDir * w + vDir * h); v.Add(o + vDir * h);
            uv.Add(new Vector2(r.xMin, r.yMin)); uv.Add(new Vector2(r.xMax, r.yMin)); uv.Add(new Vector2(r.xMax, r.yMax)); uv.Add(new Vector2(r.xMin, r.yMax));
            for (int i = 0; i < 4; i++) n.Add(normal);
            Vector3 c = Vector3.Cross(v[b + 1] - v[b], v[b + 2] - v[b]);
            if (Vector3.Dot(c, normal) >= 0f) { tri.Add(b); tri.Add(b + 1); tri.Add(b + 2); tri.Add(b); tri.Add(b + 2); tri.Add(b + 3); }
            else { tri.Add(b); tri.Add(b + 2); tri.Add(b + 1); tri.Add(b); tri.Add(b + 3); tri.Add(b + 2); }
        }

        public void Build(string name, Transform parent, Material mat)
        {
            if (v.Count == 0) return;
            Mesh m = new Mesh();
            m.name = name;
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    /// <summary>たくさんの小さな箱（柵の柱やパイプなど）を、1 つのメッシュにまとめる。</summary>
    public class BoxBatch
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> tri = new List<int>();
        static readonly Vector3[] faceN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        public void Add(Vector3 center, Quaternion rot, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            foreach (Vector3 fn in faceN)
            {
                Vector3 a = Mathf.Abs(fn.y) > 0.5f ? Vector3.right : Vector3.up;
                Vector3 bx = Vector3.Cross(fn, a);
                int b0 = v.Count;
                for (int k = 0; k < 4; k++)
                {
                    float su = (k == 1 || k == 2) ? 1f : -1f, sv = k >= 2 ? 1f : -1f;
                    Vector3 lp = Vector3.Scale(fn + a * su + bx * sv, h);
                    v.Add(center + rot * lp);
                    n.Add(rot * fn);
                    uv.Add(new Vector2(su * 0.5f + 0.5f, sv * 0.5f + 0.5f));
                }
                tri.Add(b0); tri.Add(b0 + 1); tri.Add(b0 + 2);
                tri.Add(b0); tri.Add(b0 + 2); tri.Add(b0 + 3);
            }
        }

        public void Build(string name, Transform parent, Material mat)
        {
            if (v.Count == 0) return;
            Mesh m = new Mesh();
            m.name = name;
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }
    }

    /// <summary>天気が変わったら、路面のつや（濡れ）を合わせる。</summary>
    public class WetRoadLookUpdater : MonoBehaviour
    {
        public Material[] mats;
        float last = -1f;
        RainFX rain;

        void Update()
        {
            if (rain == null) rain = FindFirstObjectByType<RainFX>();
            float w = NightVisuals.Wetness;
            if (rain != null) w = Mathf.Max(w, Weather.Look(rain.Kind).wet);
            if (Mathf.Abs(w - last) < 0.02f) return;
            last = w;
            RealHighwayBuilder.WetRoadLook(w, mats);
        }

        void OnDestroy()
        {
            RealHighwayBuilder.WetRoadLook(0f, mats);
        }
    }

    /// <summary>赤色灯・矢印板の点滅。</summary>
    public class HazardBlinker : MonoBehaviour
    {
        public Renderer[] targets;
        public Light lamp;
        public float period = 0.8f;
        bool shown = true;

        void Update()
        {
            bool on = Mathf.Repeat(Time.time, period) < period * 0.55f;
            if (on == shown) return;
            shown = on;
            if (targets != null) foreach (Renderer r in targets) if (r != null) r.enabled = on;
            if (lamp != null) lamp.enabled = on;
        }
    }

    // =========================================================================
    // 首都高の下の一般道を走る車（トラックの近くだけを走らせ、遠くへ行ったら入れ替える）
    // =========================================================================
    public class StreetTraffic : MonoBehaviour
    {
        class Lane { public Vector3[] p; public float[] c; public float len; }
        class Car { public Transform t; public int lane = -1; public float d, v, vMax; }
        float[][] stopD;
        TrafficSignal[][] stopSig;

        /// <summary>信号の停止線（車線ごとの、車線の始まりからの距離）を決める。laneS は各点の本線の距離。</summary>
        public void SetSignals(List<float[]> laneS, List<float> crossS, List<TrafficSignal> sigs)
        {
            if (lanes == null || crossS.Count == 0) return;
            stopD = new float[lanes.Length][];
            stopSig = new TrafficSignal[lanes.Length][];
            for (int li = 0; li < lanes.Length; li++)
            {
                float[] ss = laneS[li];
                bool fwd = ss.Length > 1 && ss[1] > ss[0];
                List<float> d = new List<float>();
                List<TrafficSignal> g = new List<TrafficSignal>();
                for (int k = 0; k < crossS.Count; k++)
                {
                    float stopAt = fwd ? crossS[k] - 5f : crossS[k] + 5f;
                    for (int i = 1; i < ss.Length; i++)
                        if (fwd ? ss[i] >= stopAt : ss[i] <= stopAt)
                        {
                            d.Add(lanes[li].c[i]);
                            g.Add(sigs[k]);
                            break;
                        }
                }
                stopD[li] = d.ToArray();
                stopSig[li] = g.ToArray();
            }
        }

        Lane[] lanes;
        readonly List<Car> cars = new List<Car>();
        HighwayStreamer streamer;
        readonly System.Random rng = new System.Random(11);
        float nextSpawn;

        public void Init(List<Vector3[]> pts, HighwayStreamer s, int count)
        {
            streamer = s;
            lanes = new Lane[pts.Count];
            for (int i = 0; i < pts.Count; i++)
            {
                Lane l = new Lane { p = pts[i], c = new float[pts[i].Length] };
                for (int k = 1; k < l.p.Length; k++) l.c[k] = l.c[k - 1] + Vector3.Distance(l.p[k - 1], l.p[k]);
                l.len = l.c[l.c.Length - 1];
                lanes[i] = l;
            }
            bool night = !TimeOfDay.IsDay;
            Color[] paint = { new Color(0.92f, 0.92f, 0.93f), new Color(0.05f, 0.05f, 0.06f), new Color(0.6f, 0.62f, 0.65f), new Color(0.12f, 0.18f, 0.4f), new Color(0.55f, 0.08f, 0.08f), new Color(0.3f, 0.3f, 0.32f) };
            Material glass = Prim.Mat(new Color(0.08f, 0.1f, 0.12f), 0f, 0.2f, 0.9f);
            Material head = Prim.Mat(new Color(1f, 0.95f, 0.85f), night ? 4f : 0.2f);
            Material tail = Prim.Mat(new Color(0.9f, 0.05f, 0.03f), night ? 3f : 0.3f);
            string[] models = { "Car_Sedan", "Car_Minivan", "Car_Kei", "Car_Taxi", "Car_Sedan", "Car_BoxTruck", "Car_Kei", "Car_Sedan", "Car_Minivan", "Car_Bus" };
            Vector3[] dummy = { Vector3.zero, Vector3.forward * 10f };
            for (int i = 0; i < count; i++)
            {
                // 高速の一般車と同じ車のモデル（Blender で作った車）で作り、動かす仕組みだけ外す
                string model = models[i % models.Length];
                TrafficCar tc = TrafficCar.Create(transform, "StreetCar", dummy, 10f, true, paint[rng.Next(paint.Length)], model);
                if (tc != null)
                {
                    GameObject cg = tc.gameObject;
                    tc.running = false;
                    Rigidbody rb = cg.GetComponent<Rigidbody>();
                    DestroyImmediate(tc);
                    if (rb != null) DestroyImmediate(rb);
                    foreach (Collider c in cg.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
                    foreach (MeshRenderer r in cg.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    cg.SetActive(false);
                    cars.Add(new Car { t = cg.transform, vMax = (model == "Car_Bus" || model == "Car_BoxTruck" ? 8f : 9.5f) + (float)rng.NextDouble() * 4f });
                    continue;
                }
                GameObject go = new GameObject("StreetCar");
                go.transform.SetParent(transform, false);
                bool van = rng.NextDouble() < 0.2;
                Material body = Prim.Mat(paint[rng.Next(paint.Length)], 0f, 0.5f, 0.7f);
                float len = van ? 4.8f : 4.4f;
                Prim.Box("Body", go.transform, new Vector3(0f, 0.68f, 0f), Quaternion.identity, new Vector3(1.75f, 0.9f, len), body);
                if (van) Prim.Box("Cabin", go.transform, new Vector3(0f, 1.5f, -0.2f), Quaternion.identity, new Vector3(1.7f, 0.85f, len - 1.0f), body);
                else Prim.Box("Cabin", go.transform, new Vector3(0f, 1.38f, -0.25f), Quaternion.identity, new Vector3(1.6f, 0.55f, 2.3f), glass);
                Prim.Box("Head", go.transform, new Vector3(0f, 0.78f, len * 0.5f + 0.01f), Quaternion.identity, new Vector3(1.5f, 0.16f, 0.04f), head);
                Prim.Box("Tail", go.transform, new Vector3(0f, 0.85f, -len * 0.5f - 0.01f), Quaternion.identity, new Vector3(1.5f, 0.14f, 0.04f), tail);
                foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.SetActive(false);
                cars.Add(new Car { t = go.transform, vMax = 9f + (float)rng.NextDouble() * 5f });
            }
        }

        void Place(Car car)
        {
            Lane l = lanes[car.lane];
            int lo = 0, hi = l.c.Length - 1;
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (l.c[m] <= car.d) lo = m; else hi = m; }
            float tt = Mathf.InverseLerp(l.c[lo], l.c[hi], car.d);
            Vector3 p = Vector3.Lerp(l.p[lo], l.p[hi], tt);
            Vector3 dir = l.p[hi] - l.p[lo];
            car.t.position = p;
            if (dir.sqrMagnitude > 1e-4f) car.t.rotation = Quaternion.LookRotation(dir, Vector3.up);
        }

        bool TrySpawn(Car car, Vector3 truck)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                int li = rng.Next(lanes.Length);
                Lane l = lanes[li];
                float d = (float)rng.NextDouble() * l.len;
                int k = Mathf.Clamp(Mathf.RoundToInt(d / Mathf.Max(1f, l.len) * (l.p.Length - 1)), 0, l.p.Length - 1);
                float dist = Vector3.Distance(l.p[k], truck);
                if (dist < 140f || dist > 650f) continue;
                bool clear = true;
                foreach (Car o in cars) if (o != car && o.lane == li && Mathf.Abs(o.d - d) < 14f) { clear = false; break; }
                if (!clear) continue;
                car.lane = li; car.d = d; car.v = car.vMax * 0.8f;
                Place(car);
                car.t.gameObject.SetActive(true);
                return true;
            }
            return false;
        }

        void Update()
        {
            if (lanes == null || streamer == null || streamer.Truck == null) return;
            Vector3 truck = streamer.Truck.position;
            float dt = Time.deltaTime;
            bool spawnNow = Time.time >= nextSpawn;
            if (spawnNow) nextSpawn = Time.time + 0.4f;
            int spawned = 0;
            foreach (Car car in cars)
            {
                if (car.lane < 0)
                {
                    if (spawnNow && spawned < 3 && TrySpawn(car, truck)) spawned++;
                    continue;
                }
                // 前の車・トラックとの間をあける
                float gap = 999f;
                foreach (Car o in cars)
                    if (o != car && o.lane == car.lane && o.d > car.d && o.d - car.d < gap) gap = o.d - car.d;
                Vector3 toTruck = truck - car.t.position;
                float ahead = Vector3.Dot(toTruck, car.t.forward), lateral = Mathf.Abs(Vector3.Dot(toTruck, car.t.right));
                if (ahead > 0f && lateral < 3.2f && Mathf.Abs(toTruck.y) < 4f) gap = Mathf.Min(gap, ahead - 4f);
                // 信号：赤（止まれる距離の黄）なら停止線の手前で止まる
                if (stopD != null)
                {
                    float[] sd = stopD[car.lane];
                    for (int k = 0; k < sd.Length; k++)
                    {
                        float dd = sd[k] - car.d - 2.2f;
                        if (dd < -0.5f || dd > 45f) continue;
                        if (stopSig[car.lane][k] == null || stopSig[car.lane][k].CanGo(TrafficSignal.NS, dd)) continue;
                        gap = Mathf.Min(gap, dd + 6.5f);
                    }
                }
                float target = gap < 9f ? 0f : Mathf.Min(car.vMax, (gap - 9f) * 0.6f);
                car.v = Mathf.MoveTowards(car.v, target, (target < car.v ? 7f : 2.5f) * dt);
                car.d += car.v * dt;
                Lane l = lanes[car.lane];
                if (car.d >= l.len - 0.5f || (car.t.position - truck).sqrMagnitude > 760f * 760f)
                {
                    car.lane = -1;
                    car.t.gameObject.SetActive(false);
                    continue;
                }
                Place(car);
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
            Texture2D em, nrm;
            Texture2D tex = BakedTextures.Road("shuto_road2", out em, out nrm);
            road2 = MeshGen.ApplyRoadSurface(Prim.MatTex(tex, Color.white, 1f, 0f, 0.22f, em), nrm);
            return road2;
        }
        public static Material Street()
        {
            if (street != null) return street;
            Texture2D em, nrm;
            Texture2D tex = BakedTextures.Road("shuto_street", out em, out nrm);
            street = MeshGen.ApplyRoadSurface(Prim.MatTex(tex, Color.white, 0.6f, 0f, 0.25f, em), nrm);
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
            // 箱形のビルにも実写素材を混ぜる（事務所・ガラス・雑居ビルの片方ずつ）
            {
                Material a;
                if ((a = FacadeKit.MakeAcg("f021", 23, 24, 0.0212f)) != null) m.facade[1] = a;
                if ((a = FacadeKit.MakeAcg("f025", 12, 12, 0.0410f)) != null) m.facade[5] = a;
                if ((a = FacadeKit.MakeAcg("f022", 12, 12, 0.0407f)) != null) m.facade[7] = a;
            }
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

        static Material grass, cityGround, cityLot;

        /// <summary>
        /// 街の地面（建物の敷地・空き地）。模様のない、くすんだコンクリートと砂利。
        /// 前は歩道の帯・駐車場の白線の入った 48m 四方の模様をくり返していて、建物と関係なく道の格子が描かれて見えた。
        /// 道は建物のすき間から作る下道（StreetAsphalt など）だけにする。
        /// </summary>
        public static Material CityLot()
        {
            if (cityLot != null) return cityLot;
            cityLot = Prim.MatTex(GroundTexture(23, new Color(0.40f, 0.39f, 0.37f), new Color(0.33f, 0.33f, 0.32f), new Color(0.30f, 0.32f, 0.25f)), Color.white, 0f, 0f, 0.1f);
            return cityLot;
        }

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

    /// <summary>
    /// 首都高3号沿いの一般道（Resources/Highways/shuto3_roads.json。Tools/highway/make_roads.py が書き出す）。
    /// 出典：© OpenStreetMap contributors（ODbL）。道ごとに、種類・車道の幅・歩道の幅・中央線の有無と、4m ごとの点（ゲーム座標）。
    /// </summary>
    [Serializable]
    public class ShutoRoadsJson
    {
        public int count;
        public int[] cls;          // 0 = trunk 1 = primary 2 = secondary 3 = tertiary 4 = unclassified 5 = residential 6 = living_street 7 = pedestrian
        public float[] w, walk;    // 車道の幅・片側の歩道の幅（m）
        public int[] line;         // 1 = 真ん中に中央線
        public int[] start;
        public float[] x, z;
        public int[] j;            // 1 = 交差点の近く（歩道・中央線を描かない）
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
                // 実写の外壁素材（ambientCG, CC0）で、事務所と雑居ビルの一部を置き換える
                Material a;
                if ((a = FacadeKit.MakeAcg("office_g", 6, 6, 0.0136f)) != null) l2Facades[0 * 3 + 1] = a;
                if ((a = FacadeKit.MakeAcg("office_b", 6, 6, 0.0197f)) != null) l2Facades[0 * 3 + 2] = a;
                if ((a = FacadeKit.MakeAcg("tile_w", 6, 6, 0.1648f)) != null) l2Facades[3 * 3 + 2] = a;
                // 追加の実写素材（ambientCG Facade021B〜025B, CC0）。区画の数は、窓の縦横の比が実物どおりになるように決めた
                if ((a = FacadeKit.MakeAcg("f021", 23, 24, 0.0212f)) != null) l2Facades[0 * 3 + 0] = a;   // 白い縦ルーバーの事務所
                if ((a = FacadeKit.MakeAcg("f023", 8, 8, 0.0574f)) != null) l2Facades[2 * 3 + 0] = a;     // ガラス張り
                if ((a = FacadeKit.MakeAcg("f025", 12, 12, 0.0410f)) != null) l2Facades[2 * 3 + 1] = a;   // 灰色の格子
                if ((a = FacadeKit.MakeAcg("f022", 12, 12, 0.0407f)) != null) l2Facades[3 * 3 + 0] = a;   // 茶色の柱のビル
                if ((a = FacadeKit.MakeAcg("f024", 12, 12, 0.0415f)) != null) l2Facades[3 * 3 + 1] = a;   // 濃い灰色のパネル
            }
            return l2Facades[Mathf.Clamp(style, 0, 4) * 3 + variant % 3];
        }

        // 高いビル（40m 以上）の外壁：細かい窓がたくさん並ぶ実写素材
        static Material[] towerFacades;
        static Material TowerFacade(int variant)
        {
            if (towerFacades == null)
            {
                towerFacades = new Material[3];
                towerFacades[0] = FacadeKit.MakeAcg("tower_0", 32, 32, 0.0230f);
                towerFacades[1] = FacadeKit.MakeAcg("tower_1", 32, 64, 0.0153f);
                towerFacades[2] = FacadeKit.MakeAcg("tower_2", 32, 32, 0.0231f);
            }
            return towerFacades[variant % 3];
        }

        // ---- 建物の細かい部品（屋上のふち・屋上の設備・ベランダ・階ごとの出っぱり・室外機）----
        class Det
        {
            public readonly Acc conc = new Acc(), metal = new Acc(), ac = new Acc(), tank = new Acc(), pent = new Acc();
            public readonly Acc[] hroof = { new Acc(), new Acc(), new Acc() };   // 戸建ての勾配屋根（色違い 3 つ）
        }

        /// <summary>寄棟の屋根。c = 軒の高さの中心、ax = 長い向き、az = 短い向き、la・lb = 軒先までの半分の長さ。</summary>
        static void HipRoof(Acc ra, Vector3 c, Vector3 ax, Vector3 az, float la, float lb)
        {
            Vector3 up = Vector3.up;
            if (lb > la) { Vector3 t = ax; ax = az; az = t; float f = la; la = lb; lb = f; }
            float rise = lb * 0.55f;
            Vector3 e00 = c - ax * la - az * lb, e10 = c + ax * la - az * lb, e11 = c + ax * la + az * lb, e01 = c - ax * la + az * lb;
            float rl = Mathf.Max(0f, la - lb);
            Vector3 r0 = c - ax * rl + up * rise, r1 = c + ax * rl + up * rise;
            QuadN(ra, e00, e10, r1, r0, (-az + up).normalized);
            QuadN(ra, e11, e01, r0, r1, (az + up).normalized);
            TriN(ra, e10, e11, r1, (ax + up).normalized);
            TriN(ra, e01, e00, r0, (-ax + up).normalized);
            QuadN(ra, e00, e10, e11, e01, -up);   // 軒の裏
        }
        static Material[] detMats;
        static Material[] DetMats()
        {
            if (detMats != null) return detMats;
            Texture2D ct = MeshGen.ConcreteTexture(21, new Color(0.7f, 0.7f, 0.68f));
            detMats = new Material[]
            {
                Prim.MatTex(ct, Color.white, 0f, 0f, 0.2f),                                   // コンクリート（ふち・床・手すり）
                Prim.Mat(new Color(0.32f, 0.33f, 0.34f), 0f, 0.6f, 0.45f),                    // 金属（手すり・架台・アンテナ）
                Prim.Mat(new Color(0.8f, 0.8f, 0.76f), 0f, 0.1f, 0.45f),                      // 室外機
                Prim.Mat(new Color(0.84f, 0.83f, 0.72f), 0f, 0f, 0.35f),                      // 給水タンク（FRP）
                Prim.MatTex(MeshGen.ConcreteTexture(33, new Color(0.6f, 0.6f, 0.59f)), Color.white, 0f, 0f, 0.15f), // 塔屋
            };
            return detMats;
        }

        /// <summary>向き want を表にした四角形を足す（頂点は四角形の周りの順）。</summary>
        static void QuadN(Acc a, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 want)
        {
            int i = a.v.Count;
            a.v.Add(p0); a.v.Add(p1); a.v.Add(p2); a.v.Add(p3);
            bool flat = Mathf.Abs(want.y) > 0.7f;
            foreach (Vector3 p in new[] { p0, p1, p2, p3 })
                a.u.Add(flat ? new Vector2(p.x, p.z) * 0.25f : new Vector2((p.x + p.z) * 0.25f, p.y * 0.25f));
            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            if (Vector3.Dot(n, want) >= 0f) { a.t.Add(i); a.t.Add(i + 1); a.t.Add(i + 2); a.t.Add(i); a.t.Add(i + 2); a.t.Add(i + 3); }
            else { a.t.Add(i); a.t.Add(i + 2); a.t.Add(i + 1); a.t.Add(i); a.t.Add(i + 3); a.t.Add(i + 2); }
        }

        static float YawOf(Vector2 e) { return Mathf.Atan2(-e.y, e.x) * Mathf.Rad2Deg; }

        static bool InTris(List<Vector2> tri, Vector2 p)
        {
            for (int i = 0; i + 2 < tri.Count; i += 3)
            {
                Vector2 a = tri[i], b = tri[i + 1], c = tri[i + 2];
                float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
                float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
                float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
                bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
                if (!(neg && pos)) return true;
            }
            return false;
        }

        /// <summary>向き e（水平）に回した w×d の四角が、平らな屋上の内側に収まるか。</summary>
        static bool Fits(List<Vector2> tri, Vector2 c, Vector2 e, float w, float d, float margin)
        {
            Vector2 n = new Vector2(-e.y, e.x);
            float hw = w * 0.5f + margin, hd = d * 0.5f + margin;
            return InTris(tri, c) && InTris(tri, c + e * hw + n * hd) && InTris(tri, c + e * hw - n * hd)
                && InTris(tri, c - e * hw + n * hd) && InTris(tri, c - e * hw - n * hd);
        }

        static void L2Details(L2B b, Vector3[] vv, byte[] d, int io, int count, int style, uint hs, float baseY, float lat, bool near, Det det)
        {
            if (count < 3) return;
            float top = float.MinValue;
            for (int q = 0; q < count; q++) top = Mathf.Max(top, vv[BitConverter.ToUInt16(d, io + q * 2)].y);
            // 屋上のいちばん高い平らな部分
            List<Vector2> tri = new List<Vector2>();
            float flatArea = 0f, allArea = 0f;
            var edges = new Dictionary<long, int>();
            var edgeData = new List<Vector4>();   // 端 A（x,z）・端 B（x,z）
            var edgeIn = new List<Vector2>();     // 内側の向き
            for (int q = 0; q + 2 < count; q += 3)
            {
                Vector3 A = vv[BitConverter.ToUInt16(d, io + q * 2)], B = vv[BitConverter.ToUInt16(d, io + q * 2 + 2)], C = vv[BitConverter.ToUInt16(d, io + q * 2 + 4)];
                float ar = Mathf.Abs((B.x - A.x) * (C.z - A.z) - (C.x - A.x) * (B.z - A.z)) * 0.5f;
                allArea += ar;
                if (A.y < top - 0.3f || B.y < top - 0.3f || C.y < top - 0.3f) continue;
                flatArea += ar;
                Vector2 a2 = new Vector2(A.x, A.z), b2 = new Vector2(B.x, B.z), c2 = new Vector2(C.x, C.z);
                tri.Add(a2); tri.Add(b2); tri.Add(c2);
                Vector2[] P = { a2, b2, c2 };
                for (int e = 0; e < 3; e++)
                {
                    Vector2 p = P[e], r = P[(e + 1) % 3], o = P[(e + 2) % 3];
                    long ka = ((long)Mathf.RoundToInt(p.x * 20f) * 73856093L) ^ ((long)Mathf.RoundToInt(p.y * 20f) * 19349663L);
                    long kb = ((long)Mathf.RoundToInt(r.x * 20f) * 73856093L) ^ ((long)Mathf.RoundToInt(r.y * 20f) * 19349663L);
                    long key = ka < kb ? ka * 31L + kb : kb * 31L + ka;
                    int idx;
                    if (edges.TryGetValue(key, out idx)) { edgeData[idx] = new Vector4(float.NaN, 0, 0, 0); continue; }
                    edges[key] = edgeData.Count;
                    edgeData.Add(new Vector4(p.x, p.y, r.x, r.y));
                    Vector2 ed = (r - p).normalized;
                    Vector2 nrm = new Vector2(-ed.y, ed.x);
                    if (Vector2.Dot(o - p, nrm) < 0f) nrm = -nrm;
                    edgeIn.Add(nrm);
                }
            }
            bool flatRoof = flatArea > 20f && flatArea > allArea * 0.7f;
            DetailCore(tri, edgeData, edgeIn, top, flatArea, flatRoof, b.hull, new Vector2(b.cx, b.cz), style, hs, baseY, near, det);
        }

        /// <summary>屋上・壁の細かい部品を付ける本体（LOD2 の建物と、すき間を埋める建物の両方で使う）。</summary>
        static void DetailCore(List<Vector2> tri, List<Vector4> edgeData, List<Vector2> edgeIn, float top, float flatArea, bool flatRoof,
            Vector2[] hull, Vector2 cen0, int style, uint hs, float baseY, bool near, Det det)
        {
            float h = top - baseY;
            System.Random rng = new System.Random((int)(hs & 0x7fffffff));
            Func<float> R = () => (float)rng.NextDouble();
            Vector3 up = Vector3.up;

            if (flatRoof && style == 4)
            {
                // 平屋根の戸建て：形が四角に近ければ寄棟の屋根を載せる（日本の住宅地らしく）
                float lmax = 0f; Vector2 md = Vector2.right;
                for (int i = 0; i < edgeData.Count; i++)
                {
                    Vector4 ed = edgeData[i];
                    if (float.IsNaN(ed.x)) continue;
                    Vector2 a2 = new Vector2(ed.x, ed.y), b2 = new Vector2(ed.z, ed.w);
                    float len = Vector2.Distance(a2, b2);
                    if (len > lmax) { lmax = len; md = (b2 - a2) / len; }
                }
                Vector2 sd = new Vector2(-md.y, md.x);
                float a0 = float.MaxValue, a1 = float.MinValue, b0 = float.MaxValue, b1 = float.MinValue;
                foreach (Vector2 p in tri)
                {
                    float pa = Vector2.Dot(p, md), pb = Vector2.Dot(p, sd);
                    a0 = Mathf.Min(a0, pa); a1 = Mathf.Max(a1, pa); b0 = Mathf.Min(b0, pb); b1 = Mathf.Max(b1, pb);
                }
                float wA = a1 - a0, wB = b1 - b0;
                if (wA > 3f && wB > 3f && wA < 30f && wB < 30f && flatArea > wA * wB * 0.8f)
                {
                    Vector2 c2 = md * ((a0 + a1) * 0.5f) + sd * ((b0 + b1) * 0.5f);
                    HipRoof(det.hroof[(int)((hs >> 9) % 3)], new Vector3(c2.x, top, c2.y), new Vector3(md.x, 0f, md.y), new Vector3(sd.x, 0f, sd.y),
                        wA * 0.5f + 0.45f, wB * 0.5f + 0.45f);
                    flatRoof = false;   // パラペットや屋上の設備は付けない
                }
            }

            if (flatRoof)
            {
                // 屋上のふち（パラペット）
                float para = style == 4 ? 0.35f : (h >= 6f ? 0.9f : 0.5f), th = 0.2f;
                float longest = 0f; Vector2 mainDir = Vector2.right;
                for (int i = 0; i < edgeData.Count; i++)
                {
                    Vector4 ed = edgeData[i];
                    if (float.IsNaN(ed.x)) continue;
                    Vector2 a2 = new Vector2(ed.x, ed.y), b2 = new Vector2(ed.z, ed.w);
                    float len = Vector2.Distance(a2, b2);
                    if (len < 0.3f) continue;
                    if (len > longest) { longest = len; mainDir = (b2 - a2) / len; }
                    Vector2 n2 = edgeIn[i];
                    Vector3 A = new Vector3(a2.x, top, a2.y), B = new Vector3(b2.x, top, b2.y);
                    Vector3 n3 = new Vector3(n2.x, 0f, n2.y), U = up * para, Tn = n3 * th;
                    QuadN(det.conc, A, B, B + U, A + U, -n3);
                    QuadN(det.conc, A + Tn, B + Tn, B + Tn + U, A + Tn + U, n3);
                    QuadN(det.conc, A + U, B + U, B + Tn + U, A + Tn + U, up);
                }
                float yaw = YawOf(mainDir);
                Vector2 side = new Vector2(-mainDir.y, mainDir.x);
                // 置き場所を探す（平らな屋上の中で、ふちから離れたところ）
                float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
                foreach (Vector2 p in tri) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); minZ = Mathf.Min(minZ, p.y); maxZ = Mathf.Max(maxZ, p.y); }
                Func<float, float, Vector2> Spot = (w, dd) =>
                {
                    for (int t = 0; t < 14; t++)
                    {
                        Vector2 c = new Vector2(Mathf.Lerp(minX, maxX, R()), Mathf.Lerp(minZ, maxZ, R()));
                        if (Fits(tri, c, mainDir, w, dd, 0.7f)) return c;
                    }
                    return new Vector2(float.NaN, 0f);
                };
                if (h >= 6f && style != 4)
                {
                    // 塔屋（階段・エレベーター）と、その上や横の給水タンク
                    Vector2 pc = new Vector2(float.NaN, 0f);
                    if (h >= 11f && flatArea > 70f)
                    {
                        float pw = 3f + R() * 2f, pd = 3f + R() * 1.5f, ph = 2.8f + R() * 0.8f;
                        pc = Spot(pw, pd);
                        if (!float.IsNaN(pc.x))
                        {
                            det.pent.Box(new Vector3(pc.x, top + ph * 0.5f, pc.y), new Vector3(pw, ph, pd), yaw);
                            det.conc.Box(new Vector3(pc.x, top + ph + 0.2f, pc.y), new Vector3(pw + 0.3f, 0.4f, pd + 0.3f), yaw);
                            if (R() < 0.55f)
                            {
                                det.metal.Box(new Vector3(pc.x, top + ph + 0.65f, pc.y), new Vector3(2.4f, 0.5f, 1.9f), yaw);
                                det.tank.Box(new Vector3(pc.x, top + ph + 1.75f, pc.y), new Vector3(2.2f, 1.7f, 1.7f), yaw);
                            }
                        }
                    }
                    if (h >= 9f && R() < 0.4f)
                    {
                        Vector2 tc = Spot(2.6f, 2.2f);
                        if (!float.IsNaN(tc.x))
                        {
                            det.metal.Box(new Vector3(tc.x, top + 0.3f, tc.y), new Vector3(2.6f, 0.6f, 2.2f), yaw);
                            det.tank.Box(new Vector3(tc.x, top + 1.5f, tc.y), new Vector3(2.4f, 1.8f, 2f), yaw);
                        }
                    }
                    // 室外機の列
                    int rows = flatArea > 300f ? 3 : (flatArea > 120f ? 2 : 1);
                    for (int r = 0; r < rows; r++)
                    {
                        int nu = 2 + rng.Next(5);
                        float w = nu * 1.0f;
                        Vector2 c = Spot(w, 0.9f);
                        if (float.IsNaN(c.x)) continue;
                        det.metal.Box(new Vector3(c.x, top + 0.1f, c.y), new Vector3(w + 0.2f, 0.2f, 0.9f), yaw);
                        for (int u = 0; u < nu; u++)
                        {
                            Vector2 p = c + mainDir * ((u - (nu - 1) * 0.5f) * 1.0f);
                            det.ac.Box(new Vector3(p.x, top + 0.2f + 0.36f, p.y), new Vector3(0.86f, 0.72f, 0.34f), yaw);
                        }
                    }
                    // アンテナ
                    if (R() < 0.3f)
                    {
                        Vector2 c = Spot(0.3f, 0.3f);
                        if (!float.IsNaN(c.x)) det.metal.Box(new Vector3(c.x, top + 1.6f, c.y), new Vector3(0.07f, 3.2f, 0.07f), 0f);
                    }
                }

                if (near)
                {
                    // 事務所・雑居ビル：階ごとの出っぱり（影の線ができて、平らな絵に見えなくなる）
                    if ((style == 0 || style == 3) && h >= 7f)
                    {
                        for (int k = 0; k < 14; k++)
                        {
                            float y = top - 0.875f - k * 3.5f;
                            if (y < baseY + 4f) break;
                            for (int i = 0; i < edgeData.Count; i++)
                            {
                                Vector4 ed = edgeData[i];
                                if (float.IsNaN(ed.x)) continue;
                                Vector2 a2 = new Vector2(ed.x, ed.y), b2 = new Vector2(ed.z, ed.w);
                                float len = Vector2.Distance(a2, b2);
                                if (len < 2.5f) continue;
                                Vector2 m2 = (a2 + b2) * 0.5f - edgeIn[i] * 0.05f;
                                det.conc.Box(new Vector3(m2.x, y, m2.y), new Vector3(len + 0.2f, 0.22f, 0.26f), YawOf((b2 - a2) / len));
                            }
                        }
                    }
                    // マンション：いちばん長い面にベランダ
                    if (style == 1 && h >= 6f)
                    {
                        int best = -1; float bl = 0f;
                        for (int i = 0; i < edgeData.Count; i++)
                        {
                            Vector4 ed = edgeData[i];
                            if (float.IsNaN(ed.x)) continue;
                            float len = Vector2.Distance(new Vector2(ed.x, ed.y), new Vector2(ed.z, ed.w));
                            if (len > bl) { bl = len; best = i; }
                        }
                        if (best >= 0 && bl >= 5f)
                        {
                            Vector4 ed = edgeData[best];
                            Vector2 a2 = new Vector2(ed.x, ed.y), b2 = new Vector2(ed.z, ed.w);
                            Vector2 dir = (b2 - a2) / bl, outv = -edgeIn[best];
                            float by = YawOf(dir);
                            bool metalRail = R() < 0.4f;
                            Acc rail = metalRail ? det.metal : det.conc;
                            float L = bl - 0.3f;
                            int units = Mathf.Max(1, Mathf.RoundToInt(L / 6.5f));
                            for (int k = 1; k < 14; k++)
                            {
                                float y = top - 0.875f - k * 3.5f;
                                if (y < baseY + 2.5f) break;
                                Vector2 m2 = (a2 + b2) * 0.5f;
                                Vector2 sp = m2 + outv * 0.55f, rp = m2 + outv * 1.07f;
                                det.conc.Box(new Vector3(sp.x, y - 0.1f, sp.y), new Vector3(L, 0.2f, 1.1f), by);
                                rail.Box(new Vector3(rp.x, y + 0.5f, rp.y), new Vector3(L, 1.0f, metalRail ? 0.05f : 0.1f), by);
                                for (int u = 0; u <= units; u++)
                                {
                                    Vector2 q = a2 + dir * (0.15f + L * u / units) + outv * 0.55f;
                                    if (u == 0 || u == units) det.conc.Box(new Vector3(q.x, y + 0.5f, q.y), new Vector3(0.1f, 1.0f, 1.1f), by);
                                    else det.metal.Box(new Vector3(q.x, y + 1.0f, q.y), new Vector3(0.04f, 2.0f, 1.0f), by);
                                    if (u < units && R() < 0.55f)
                                    {
                                        Vector2 ap = a2 + dir * (0.15f + L * (u + 0.25f + R() * 0.5f) / units) + outv * 0.4f;
                                        det.ac.Box(new Vector3(ap.x, y + 0.31f, ap.y), new Vector3(0.8f, 0.62f, 0.3f), by);
                                    }
                                }
                            }
                        }
                    }
                }
            }

            // 戸建て・低い建物：壁ぎわの室外機
            if (near && (style == 4 || style == 3) && hull != null && hull.Length >= 3)
            {
                int nh = hull.Length;
                int n = 1 + (R() < 0.5f ? 1 : 0);
                Vector2 cen = cen0;
                for (int j = 0; j < n; j++)
                {
                    int i = (int)((hs >> (j * 5)) % (uint)nh);
                    Vector2 a2 = hull[i], b2 = hull[(i + 1) % nh];
                    float len = Vector2.Distance(a2, b2);
                    if (len < 2f) continue;
                    Vector2 dir = (b2 - a2) / len;
                    Vector2 outv = new Vector2(-dir.y, dir.x);
                    if (Vector2.Dot(outv, (a2 + b2) * 0.5f - cen) < 0f) outv = -outv;
                    Vector2 p = Vector2.Lerp(a2, b2, 0.2f + R() * 0.6f) + outv * 0.25f;
                    float y = j == 1 && h > 5f ? baseY + 3.3f : baseY + 0.55f;
                    det.ac.Box(new Vector3(p.x, y, p.y), new Vector3(0.8f, 0.6f, 0.3f), YawOf(dir));
                    if (j == 1 && h > 5f) det.metal.Box(new Vector3(p.x, y - 0.35f, p.y), new Vector3(0.85f, 0.06f, 0.35f), YawOf(dir));
                }
            }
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
        RoadPath road;

        /// <summary>
        /// 建物のデータ（PLATEAU）を先に読んでおく。メニューを出している間に呼べば、最初の出発が速くなる。
        /// 2 回目からは何もしない。読めなければ false。
        /// </summary>
        public static bool Prewarm()
        {
            if (data == null)
            {
                TextAsset ta = Resources.Load<TextAsset>("Highways/shuto3_buildings");
                if (ta == null) return false;
                data = JsonUtility.FromJson<ShutoBuildingsJson>(ta.text);
            }
            LoadL2();
            return true;
        }

        public static ShutoBuildingSet Create(HighwayRoute R, RoadPath M, Func<float, float> loc, float dir, float L,
            Func<float, float, float> ground, Func<float, float, float, bool> blocked, Vector3 avoid, Func<float, float, float, bool> blockedFill = null)
        {
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            if (!Prewarm()) return null;
            long tLoad = sw.ElapsedMilliseconds;
            {
                int n = Mathf.CeilToInt(L / NearStep) + 1;
                nearPts = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = M.Point(Mathf.Min(i * NearStep, L), 0f);
                    nearPts[i] = new Vector2(p.x, p.z);
                }
            }
            ShutoBuildingSet set = new ShutoBuildingSet();
            set.ground = ground;
            set.road = M;
            int l2InRange = 0, l2Placed = 0;
            // LOD2 の建物（道の近く）
            for (int k = 0; k < l2.Count; k++)
            {
                L2B lb = l2[k];
                int i = R.BuildingIndex(lb.idx);
                if (i < 0) continue;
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
                int i = R.BuildingIndex(data.idx[k]);
                if (i < 0) continue;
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
                float s = NearestS(s0, c, L);
                if (s <= 1f || s >= L - 1f) continue;
                Vector3 pos, tan, rgt;
                M.Sample(s, out pos, out tan, out rgt);
                tan.y = 0f; tan.Normalize(); rgt.y = 0f; rgt.Normalize();
                Vector3 rel = c - new Vector3(pos.x, 0f, pos.z);
                float lat = Vector3.Dot(rel, rgt);
                s += Vector3.Dot(rel, tan);
                // 建物の角と辺の中点が、道路・ランプ・物流センターにかかっていないか調べる（遠い建物は調べなくてよい）
                float rad = 0f;
                for (int q = a; q < b; q++) rad = Mathf.Max(rad, Mathf.Abs(data.x[q] - c.x) + Mathf.Abs(data.z[q] - c.z));
                bool far = Mathf.Abs(lat) - rad > 160f;
                bool hit = !far && blocked(s, lat, 0f);
                for (int q = a; q < b && !hit && !far; q++)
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
            long tPlace = sw.ElapsedMilliseconds;
            set.roadSkip = blocked;
            set.PrepareRoads(M, L);
            set.MakeFills(M, L, blockedFill ?? blocked, avoid);
            Debug.Log("[読み込みの内訳] 建物データ " + tLoad + " ms ／ 建物の配置 " + (tPlace - tLoad) + " ms ／ すき間の建物 " + (sw.ElapsedMilliseconds - tPlace) + " ms");
            return set;
        }

        /// <summary>建物の位置を走る道に対して測り、道路・ランプにかからないか調べる（LOD2 用）。</summary>
        const float NearStep = 2f;
        static Vector2[] nearPts;
        /// <summary>
        /// 点 c にいちばん近い道の位置（先に計算した点の列から探す）。まず s0 の前後 40m を探し、
        /// いちばん近いのが探した範囲の端なら、本当はもっと先（手前）が近いので、前後 1500m に広げて探し直す。
        /// （データの位置の見当と縮めた道がずれている所で、範囲の端を「いちばん近い」としてしまうと、
        ///   道の上の建物を道から離れていると見なして置いてしまい、家が高速の路面を突き抜けていた）
        /// </summary>
        static float NearestS(float s0, Vector3 c, float L)
        {
            bool edge;
            float s = NearestIn(s0, c, L, 40f, out edge);
            if (edge) s = NearestIn(s0, c, L, 1500f, out edge);
            return s;
        }

        static float NearestIn(float s0, Vector3 c, float L, float win, out bool edge)
        {
            int n = nearPts.Length;
            int i0 = Mathf.Clamp(Mathf.FloorToInt((s0 - win) / NearStep), 0, n - 1);
            int i1 = Mathf.Clamp(Mathf.CeilToInt((s0 + win) / NearStep), 0, n - 1);
            float best = float.MaxValue, s = Mathf.Clamp(s0, 0f, L);
            int bi = i0;
            for (int i = i0; i <= i1; i++)
            {
                float dx = nearPts[i].x - c.x, dz = nearPts[i].y - c.z;
                float d = dx * dx + dz * dz;
                if (d < best) { best = d; s = Mathf.Min(i * NearStep, L); bi = i; }
            }
            edge = (bi == i0 && i0 > 0) || (bi == i1 && i1 < n - 1);
            return s;
        }

        static bool Place(RoadPath M, float L, Func<float, float, float, bool> blocked, float s0, Vector3 c, Vector2[] ring, out float s, out float lat)
        {
            s = NearestS(s0, c, L); lat = 0f;
            if (s <= 1f || s >= L - 1f) return false;
            Vector3 pos, tan, rgt;
            M.Sample(s, out pos, out tan, out rgt);
            tan.y = 0f; tan.Normalize(); rgt.y = 0f; rgt.Normalize();
            Vector3 rel = c - new Vector3(pos.x, 0f, pos.z);
            lat = Vector3.Dot(rel, rgt);
            s += Vector3.Dot(rel, tan);
            // 道・ランプ・物流センターから十分に離れた建物は、角を調べなくてよい（よける所は道から 150m 以内）
            float rad = 0f;
            for (int q = 0; q < ring.Length; q++) rad = Mathf.Max(rad, Mathf.Abs(ring[q].x - c.x) + Mathf.Abs(ring[q].y - c.z));
            if (Mathf.Abs(lat) - rad > 160f) return true;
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
        void BuildL2(Transform parent, List<Item> list, string name, bool tower = false)
        {
            if (list.Count == 0 || l2bytes == null) return;
            Det det = new Det();
            Acc2[] towerAcc = { new Acc2(), new Acc2(), new Acc2() };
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
                if (tower && style != 1 && style != 4) wall = towerAcc[(int)((hs >> 8) % 3)];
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
                // 足元を地面の下まで伸ばす（地面は粗い網なので、坂や網の目の間で建物が浮いて見えていた）
                {
                    float rad = 0f;
                    Vector2 cc = new Vector2(b.cx, b.cz);
                    if (b.hull != null) foreach (Vector2 hp in b.hull) rad = Mathf.Max(rad, Vector2.Distance(hp, cc));
                    rad = Mathf.Min(rad, 40f);
                    float g0 = gy + 0.25f, gmin = g0;
                    gmin = Mathf.Min(gmin, ground(it.s + rad, it.lat));
                    gmin = Mathf.Min(gmin, ground(it.s - rad, it.lat));
                    gmin = Mathf.Min(gmin, ground(it.s, it.lat + rad));
                    gmin = Mathf.Min(gmin, ground(it.s, it.lat - rad));
                    float skirt = Mathf.Clamp(g0 - gmin, 0f, 8f) + 2.5f;
                    byte[] use = new byte[b.nv];   // 1 = 壁、2 = 1 階の店、4 = 写真
                    int i0 = io, nAll = b.nWall + b.nRoof + b.nTex + b.nShop;
                    for (int q = 0; q < nAll; q++)
                    {
                        int vi = BitConverter.ToUInt16(d, i0 + q * 2);
                        if (vi >= b.nv) continue;
                        if (q < b.nWall) use[vi] |= 1;
                        else if (q >= b.nWall + b.nRoof && q < b.nWall + b.nRoof + b.nTex) use[vi] |= 4;
                        else if (q >= b.nWall + b.nRoof + b.nTex) use[vi] |= 2;
                    }
                    for (int q = 0; q < b.nv; q++)
                    {
                        if (vv[q].y > gy + 0.05f || (use[q] & 4) != 0 || use[q] == 0) continue;
                        vv[q].y -= skirt;
                        uu[q].y -= skirt / ((use[q] & 2) != 0 ? 4.2f : 28f);
                    }
                }
                // 建物の細かい部品（道の近くはベランダや階の出っぱりも）
                L2Details(b, vv, d, io + b.nWall * 2, b.nRoof, style, hs, gy + 0.25f, it.lat, !tower && Mathf.Abs(it.lat) < 110f, det);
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
            for (int i = 0; i < towerAcc.Length; i++) Emit2(name + "TowerWall", parent, towerAcc[i], TowerFacade(i) ?? L2Facade(0, i));
            Material[] dm = DetMats();
            Emit(name + "Coping", parent, det.conc, dm[0]);
            Emit(name + "Metal", parent, det.metal, dm[1]);
            Emit(name + "AC", parent, det.ac, dm[2]);
            Emit(name + "Tank", parent, det.tank, dm[3]);
            Emit(name + "Penthouse", parent, det.pent, dm[4]);
            Material[] hm2 = HouseRoofMats();
            for (int i = 0; i < det.hroof.Length; i++) Emit(name + "HouseRoof", parent, det.hroof[i], hm2[i]);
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
            mr.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // 道の近くの建物（チャンク）は影を落とす
        static bool castShadows;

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

        // =====================================================================
        // すき間を埋める建物（PLATEAU の建物が道路判定で消えた所や、データの無い所が
        // 広場のように空いて見えていたので、まわりに建物がある空き地だけを埋める）
        // =====================================================================
        struct Fill { public float s, lat, w, d, h; public int style; public uint seed; }

        // =====================================================================
        // 下道：建物の並び（3m の格子）から、建物と建物の間の細長いすき間を道として割り出す。
        // 前は道の絵を描いた地面の模様をくり返し貼っていただけで、建物の中を道が通っていた。
        // =====================================================================
        byte[] stKind;      // 0 = 作らない（建物・高速のまわり・広い空き地）、2 = 車道、3 = 歩道
        byte[] stLine;      // 中央線：0 = なし、1 = 道の向き（s）に沿う、2 = 横向き（lat）に沿う
        int stNs, stNl;
        float stSMin, stC, stLat;

        void ClassifyStreets(byte[] occ, int ns, int nl, float sMin, float C, float latMax)
        {
            stNs = ns; stNl = nl; stSMin = sMin; stC = C; stLat = latMax;
            stKind = new byte[ns * nl];
            stLine = new byte[ns * nl];
            Func<int, int, bool> free = (a, b) => a >= 0 && a < ns && b >= 0 && b < nl && (occ[a * nl + b] == 0 || occ[a * nl + b] == 3);
            Func<int, int, bool> bld = (a, b) => a >= 0 && a < ns && b >= 0 && b < nl && (occ[a * nl + b] == 1 || occ[a * nl + b] == 4);
            const int Cap = 12;          // 36m より先は数えない
            const int MaxRoad = 8;       // 幅 24m までのすき間を道にする（それより広いのは公園・駐車場など）
            int roads = 0;
            for (int i = 0; i < ns; i++)
                for (int j = 0; j < nl; j++)
                {
                    if (!free(i, j)) continue;
                    int sp = 0; while (sp < Cap && free(i + sp + 1, j)) sp++;
                    int sm = 0; while (sm < Cap && free(i - sm - 1, j)) sm++;
                    int lp = 0; while (lp < Cap && free(i, j + lp + 1)) lp++;
                    int lm = 0; while (lm < Cap && free(i, j - lm - 1)) lm++;
                    int ws = sp + sm + 1, wl = lp + lm + 1;
                    int w = Mathf.Min(ws, wl);
                    if (w > MaxRoad) continue;
                    bool nearB = bld(i + 1, j) || bld(i - 1, j) || bld(i, j + 1) || bld(i, j - 1);
                    byte k = (byte)(nearB && w >= 4 ? 3 : 2);   // 幅 12m 以上の道は、建物の前を歩道にする
                    stKind[i * nl + j] = k;
                    roads++;
                    // 幅 9m 以上の車道には、真ん中に破線の中央線
                    if (k == 2 && w >= 3)
                    {
                        if (wl <= ws) { if (lm == (wl - 1) / 2) stLine[i * nl + j] = 1; }
                        else if (sm == (ws - 1) / 2) stLine[i * nl + j] = 2;
                    }
                }
            Debug.Log("[下道] 建物のすき間から道を割り出した：" + roads + " マス（1 マス 3m）");
        }

        static Material stAsphalt, stWalk, stLineMat;

        /// <summary>この範囲（チャンク）の下道を作る。yAt = 地形の網の高さ（道の距離 s、横 o）。</summary>
        public void BuildStreets(Transform parent, float c0, float c1, Func<float, float, float> yAt)
        {
            if (hasRoads) { BuildRoads(parent, c0, c1, yAt); return; }
            if (stKind == null || path == null) return;
            if (stAsphalt == null)
            {
                stAsphalt = Prim.Mat(new Color(0.15f, 0.15f, 0.16f), 0f, 0f, 0.28f);
                stWalk = Prim.Mat(new Color(0.30f, 0.30f, 0.31f), 0f, 0f, 0.18f);
                stLineMat = Prim.Mat(new Color(0.85f, 0.85f, 0.82f), 0f, 0f, 0.3f);
            }
            int i0 = Mathf.Max(0, Mathf.CeilToInt((c0 - stSMin) / stC - 0.5f));
            int i1 = Mathf.Min(stNs - 1, Mathf.CeilToInt((c1 - stSMin) / stC - 0.5f) - 1);
            if (i1 < i0) return;
            List<Vector3>[] vs = { new List<Vector3>(), new List<Vector3>(), new List<Vector3>() };
            List<int>[] ts = { new List<int>(), new List<int>(), new List<int>() };
            Action<int, Vector3, Vector3, Vector3, Vector3> quad = (m, a, b, c, d) =>
            {
                int o = vs[m].Count;
                vs[m].Add(a); vs[m].Add(b); vs[m].Add(c); vs[m].Add(d);
                ts[m].Add(o); ts[m].Add(o + 2); ts[m].Add(o + 1);
                ts[m].Add(o + 1); ts[m].Add(o + 2); ts[m].Add(o + 3);
            };
            Func<float, float, float, Vector3> P = (ss, l, dy) =>
            {
                Vector3 p = path.Point(ss, l);
                p.y = yAt(ss, l) + dy;
                return p;
            };
            for (int i = i0; i <= i1; i++)
                for (int j = 0; j < stNl; j++)
                {
                    byte k = stKind[i * stNl + j];
                    if (k == 0) continue;
                    float sa = stSMin + i * stC, sb = sa + stC, la = -stLat + j * stC, lb = la + stC;
                    int m = k == 3 ? 1 : 0;
                    float dy = k == 3 ? 0.16f : 0.06f;
                    // 手前左・手前右・奥左・奥右（上から見て表）
                    quad(m, P(sa, la, dy), P(sa, lb, dy), P(sb, la, dy), P(sb, lb, dy));
                    byte ln = stLine[i * stNl + j];
                    if (ln == 1 && (i & 3) < 2)
                    {
                        float lc = (la + lb) * 0.5f;
                        quad(2, P(sa, lc - 0.08f, 0.075f), P(sa, lc + 0.08f, 0.075f), P(sb, lc - 0.08f, 0.075f), P(sb, lc + 0.08f, 0.075f));
                    }
                    else if (ln == 2 && (j & 3) < 2)
                    {
                        float sc = (sa + sb) * 0.5f;
                        quad(2, P(sc - 0.08f, la, 0.075f), P(sc - 0.08f, lb, 0.075f), P(sc + 0.08f, la, 0.075f), P(sc + 0.08f, lb, 0.075f));
                    }
                }
            string[] names = { "StreetAsphalt", "StreetWalk", "StreetLine" };
            Material[] mats = { stAsphalt, stWalk, stLineMat };
            for (int m = 0; m < 3; m++)
            {
                if (vs[m].Count == 0) continue;
                Mesh mesh = new Mesh();
                mesh.name = names[m];
                if (vs[m].Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vs[m]);
                mesh.SetTriangles(ts[m], 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                GameObject go = new GameObject(names[m]);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mats[m];
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        // =====================================================================
        // 下道：OpenStreetMap の実際の道（首都高3号の沿道）。点ごとに、走る道に対する位置を測っておき、
        // チャンクごとに、地形の網の高さに乗せた車道・歩道・中央線を作る。
        // 高速・国道246号（高架の下の道は別に作る）・ランプ・物流センターにかかる所は作らない。
        // =====================================================================
        static ShutoRoadsJson roadData;
        static bool roadTried;
        static ShutoRoadsJson Roads()
        {
            if (!roadTried)
            {
                roadTried = true;
                TextAsset ta = Resources.Load<TextAsset>("Highways/shuto3_roads");
                if (ta != null) roadData = JsonUtility.FromJson<ShutoRoadsJson>(ta.text);
                if (roadData != null && (roadData.x == null || roadData.start == null || roadData.count <= 0)) roadData = null;
            }
            return roadData;
        }
        bool hasRoads;
        float[] rdS, rdO;            // 点の、走る道に沿った距離と横の位置
        Vector2[] rdT, rdR;          // その所の、走る道の向きと右向き（水平）
        bool[] rdOk;
        float[] rdWayS0, rdWayS1;    // 道ごとの s の範囲（チャンクに関係ない道を早く飛ばす）
        Func<float, float, float, bool> roadSkip;

        void PrepareRoads(RoadPath M, float L)
        {
            ShutoRoadsJson rd = Roads();
            if (rd == null || nearPts == null) return;
            int n = rd.x.Length, ok = 0;
            rdS = new float[n]; rdO = new float[n]; rdT = new Vector2[n]; rdR = new Vector2[n]; rdOk = new bool[n];
            rdWayS0 = new float[rd.count]; rdWayS1 = new float[rd.count];
            for (int k = 0; k < rd.count; k++)
            {
                float guess = -1f, w0 = float.MaxValue, w1 = float.MinValue;
                for (int i = rd.start[k]; i < rd.start[k + 1]; i++)
                {
                    Vector3 c = new Vector3(rd.x[i], 0f, rd.z[i]);
                    float s = guess < 0f ? NearestAll(c, L) : NearestS(guess, c, L);
                    guess = s;
                    if (s <= 1f || s >= L - 1f) continue;
                    Vector3 pos, tan, rgt;
                    M.Sample(s, out pos, out tan, out rgt);
                    tan.y = 0f; tan.Normalize(); rgt.y = 0f; rgt.Normalize();
                    Vector3 rel = c - new Vector3(pos.x, 0f, pos.z);
                    float lat = Vector3.Dot(rel, rgt), al = Vector3.Dot(rel, tan);
                    if (Mathf.Abs(lat) > 320f || Mathf.Abs(al) > 40f) continue;   // 地形の外・区間の端より先
                    rdS[i] = s + al; rdO[i] = lat;
                    rdT[i] = new Vector2(tan.x, tan.z); rdR[i] = new Vector2(rgt.x, rgt.z);
                    rdOk[i] = true; ok++;
                    w0 = Mathf.Min(w0, rdS[i]); w1 = Mathf.Max(w1, rdS[i]);
                }
                rdWayS0[k] = w0; rdWayS1[k] = w1;
            }
            hasRoads = ok > 0;
            Debug.Log("[下道] OpenStreetMap の道 " + rd.count + " 本・" + n + " 点のうち、この区間の " + ok + " 点を使う");
        }

        /// <summary>点 c にいちばん近い道の位置（道全体から。粗く探してから細かく）。</summary>
        static float NearestAll(Vector3 c, float L)
        {
            int n = nearPts.Length, bi = 0;
            float best = float.MaxValue;
            for (int i = 0; i < n; i += 10)
            {
                float dx = nearPts[i].x - c.x, dz = nearPts[i].y - c.z, d = dx * dx + dz * dz;
                if (d < best) { best = d; bi = i; }
            }
            bool edge;
            return NearestIn(Mathf.Min(bi * NearStep, L), c, L, 40f, out edge);
        }

        /// <summary>すき間の建物を置く格子に、実際の道（車道と歩道）の所を「道路」として書き込む。</summary>
        void MarkRoads(byte[] occ, int ns, int nl, float sMin, float C, float latMax)
        {
            ShutoRoadsJson rd = roadData;
            for (int k = 0; k < rd.count; k++)
            {
                float r = rd.w[k] * 0.5f + rd.walk[k] + 1f;
                int rc = Mathf.CeilToInt(r / C);
                for (int i = rd.start[k]; i < rd.start[k + 1] - 1; i++)
                {
                    if (!rdOk[i] || !rdOk[i + 1]) continue;
                    for (int h = 0; h < 2; h++)
                    {
                        float s = h == 0 ? rdS[i] : (rdS[i] + rdS[i + 1]) * 0.5f, o = h == 0 ? rdO[i] : (rdO[i] + rdO[i + 1]) * 0.5f;
                        int ci = Mathf.FloorToInt((s - sMin) / C), cj = Mathf.FloorToInt((o + latMax) / C);
                        for (int a = ci - rc; a <= ci + rc; a++)
                            for (int b = cj - rc; b <= cj + rc; b++)
                            {
                                if (a < 0 || a >= ns || b < 0 || b >= nl || occ[a * nl + b] != 0) continue;
                                float ds = sMin + (a + 0.5f) * C - s, dl = -latMax + (b + 0.5f) * C - o;
                                if (ds * ds + dl * dl <= r * r) occ[a * nl + b] = 2;
                            }
                    }
                }
            }
        }

        /// <summary>この範囲（チャンク）の、実際の道を作る。yAt = 地形の網の高さ（道の距離 s、横 o）。</summary>
        void BuildRoads(Transform parent, float c0, float c1, Func<float, float, float> yAt)
        {
            ShutoRoadsJson rd = roadData;
            if (stAsphalt == null)
            {
                stAsphalt = Prim.Mat(new Color(0.15f, 0.15f, 0.16f), 0f, 0f, 0.28f);
                stWalk = Prim.Mat(new Color(0.30f, 0.30f, 0.31f), 0f, 0f, 0.18f);
                stLineMat = Prim.Mat(new Color(0.85f, 0.85f, 0.82f), 0f, 0f, 0.3f);
            }
            List<Vector3>[] vs = { new List<Vector3>(), new List<Vector3>(), new List<Vector3>() };
            List<int>[] ts = { new List<int>(), new List<int>(), new List<int>() };
            // 点 i から、右向き nrm へ off ずらした所（高さは地形の網＋dy）
            Func<int, Vector2, float, float, Vector3> P = (i, nrm, off, dy) =>
            {
                float x = rd.x[i] + nrm.x * off, z = rd.z[i] + nrm.y * off;
                float s = rdS[i] + (nrm.x * rdT[i].x + nrm.y * rdT[i].y) * off;
                float o = rdO[i] + (nrm.x * rdR[i].x + nrm.y * rdR[i].y) * off;
                return new Vector3(x, yAt(s, o) + dy, z);
            };
            // 点 i での道の右向き（前後の点の向きから）
            Func<int, int, int, Vector2> N = (i, a, b) =>
            {
                int p = Mathf.Max(a, i - 1), q = Mathf.Min(b - 1, i + 1);
                Vector2 d = new Vector2(rd.x[q] - rd.x[p], rd.z[q] - rd.z[p]);
                if (d.sqrMagnitude < 1e-6f) d = Vector2.up;
                d.Normalize();
                return new Vector2(d.y, -d.x);
            };
            Action<int, int, int, Vector2, Vector2, float, float, float> strip = (m, i, i2, n0, n1, lo, hi, dy) =>
            {
                int o = vs[m].Count;
                vs[m].Add(P(i, n0, lo, dy)); vs[m].Add(P(i, n0, hi, dy)); vs[m].Add(P(i2, n1, lo, dy)); vs[m].Add(P(i2, n1, hi, dy));
                ts[m].Add(o); ts[m].Add(o + 2); ts[m].Add(o + 1);
                ts[m].Add(o + 1); ts[m].Add(o + 2); ts[m].Add(o + 3);
            };
            for (int k = 0; k < rd.count; k++)
            {
                if (rdWayS1[k] < c0 - 8f || rdWayS0[k] > c1 + 8f) continue;
                int a = rd.start[k], b = rd.start[k + 1], cls = rd.cls[k];
                float hw = rd.w[k] * 0.5f, wk = rd.walk[k];
                float dy = 0.11f - cls * 0.006f;           // 交差する道が重なってちらつかないよう、太い道を少し上に
                int mat = cls == 7 ? 1 : 0;                // 歩行者用の道は歩道の色
                for (int i = a; i < b - 1; i++)
                {
                    if (!rdOk[i] || !rdOk[i + 1]) continue;
                    float sm = (rdS[i] + rdS[i + 1]) * 0.5f;
                    if (sm < c0 || sm >= c1) continue;
                    if (roadSkip != null && (roadSkip(rdS[i], rdO[i], hw) || roadSkip(rdS[i + 1], rdO[i + 1], hw))) continue;
                    Vector2 n0 = N(i, a, b), n1 = N(i + 1, a, b);
                    strip(mat, i, i + 1, n0, n1, -hw, hw, dy);
                    bool nearJ = rd.j[i] != 0 || rd.j[i + 1] != 0;
                    if (wk > 0f && !nearJ)
                    {
                        strip(1, i, i + 1, n0, n1, -hw - wk, -hw, dy + 0.13f);
                        strip(1, i, i + 1, n0, n1, hw, hw + wk, dy + 0.13f);
                    }
                    if (rd.line[k] == 1 && !nearJ && ((i - a) & 1) == 0)
                        strip(2, i, i + 1, n0, n1, -0.08f, 0.08f, dy + 0.012f);
                }
            }
            string[] names = { "StreetAsphalt", "StreetWalk", "StreetLine" };
            Material[] mats = { stAsphalt, stWalk, stLineMat };
            for (int m = 0; m < 3; m++)
            {
                if (vs[m].Count == 0) continue;
                Mesh mesh = new Mesh();
                mesh.name = names[m];
                if (vs[m].Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vs[m]);
                mesh.SetTriangles(ts[m], 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                GameObject go = new GameObject(names[m]);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mats[m];
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        readonly List<Fill> fills = new List<Fill>();
        RoadPath path;

        void MakeFills(RoadPath M, float L, Func<float, float, float, bool> blocked, Vector3 avoid)
        {
            path = M;
            if (items.Count == 0) return;
            const float C = 3f, LatMax = 150f;
            float sMin = Mathf.Max(2f, items[0].s - 400f), sMax = Mathf.Min(L - 2f, items[items.Count - 1].s + 40f);
            int ns = Mathf.CeilToInt((sMax - sMin) / C), nl = Mathf.CeilToInt(2f * LatMax / C);
            if (ns <= 0 || (long)ns * nl > 6000000L) return;
            byte[] occ = new byte[ns * nl];   // 0 = 空き、1 = 建物、2 = 道路など、3 = 埋めた建物とその周りの路地
            Func<float, int> SI = v => Mathf.FloorToInt((v - sMin) / C);
            Func<float, int> LI = v => Mathf.FloorToInt((v + LatMax) / C);

            // 今ある建物の場所
            List<Vector2> ring = new List<Vector2>();
            foreach (Item it in items)
            {
                ring.Clear();
                Vector2 cen;
                if (it.l2)
                {
                    L2B b = l2[it.k];
                    if (b.hull == null) continue;
                    ring.AddRange(b.hull);
                    cen = new Vector2(b.cx, b.cz);
                }
                else
                {
                    int a = data.start[it.k], e = data.start[it.k + 1];
                    cen = Vector2.zero;
                    for (int q = a; q < e; q++) { ring.Add(new Vector2(data.x[q], data.z[q])); cen += ring[ring.Count - 1]; }
                    cen /= Mathf.Max(1, e - a);
                }
                Vector3 pos, tan, rgt;
                M.Sample(it.s, out pos, out tan, out rgt);
                tan.y = 0f; tan.Normalize(); rgt.y = 0f; rgt.Normalize();
                float s0 = float.MaxValue, s1 = float.MinValue, l0 = float.MaxValue, l1 = float.MinValue;
                foreach (Vector2 p in ring)
                {
                    Vector2 dv = p - cen;
                    float ds = dv.x * tan.x + dv.y * tan.z, dl = dv.x * rgt.x + dv.y * rgt.z;
                    s0 = Mathf.Min(s0, it.s + ds); s1 = Mathf.Max(s1, it.s + ds);
                    l0 = Mathf.Min(l0, it.lat + dl); l1 = Mathf.Max(l1, it.lat + dl);
                }
                if (ring.Count == 0) { s0 = s1 = it.s; l0 = l1 = it.lat; }
                for (int i = Mathf.Max(0, SI(s0) - 1); i <= Mathf.Min(ns - 1, SI(s1) + 1); i++)
                    for (int j = Mathf.Max(0, LI(l0) - 1); j <= Mathf.Min(nl - 1, LI(l1) + 1); j++)
                        occ[i * nl + j] = 1;
            }
            // 実際の一般道（OpenStreetMap）の所には、すき間の建物を置かない
            if (hasRoads) MarkRoads(occ, ns, nl, sMin, C, LatMax);
            // 道路・ランプ・ジャンクションのまわり
            for (int i = 0; i < ns; i++)
            {
                float s = sMin + (i + 0.5f) * C;
                Vector3 c0 = M.Point(s, 0f);
                bool nearAvoid = (c0.x - avoid.x) * (c0.x - avoid.x) + (c0.z - avoid.z) * (c0.z - avoid.z) < 300f * 300f;
                for (int j = 0; j < nl; j++)
                {
                    if (occ[i * nl + j] != 0) continue;
                    float lat = -LatMax + (j + 0.5f) * C;
                    bool bad = blocked(s, lat, 2.5f);
                    if (!bad && nearAvoid)
                    {
                        Vector3 p = M.Point(s, lat);
                        bad = (p.x - avoid.x) * (p.x - avoid.x) + (p.z - avoid.z) * (p.z - avoid.z) < 140f * 140f;
                    }
                    if (bad) occ[i * nl + j] = 2;
                }
            }
            // 空き地の大きさを測る：道路のように片方向へ長く続く空きや、公園のような広い空きは埋めない
            Func<int, int, int, int, int> Run = (i, j, di, dj) =>
            {
                int n = 0;
                for (int k = 1; k <= 30; k++)
                {
                    int a = i + di * k, b = j + dj * k;
                    if (a < 0 || a >= ns || b < 0 || b >= nl) return n + 100;   // 調べる範囲の外は「まだ続く」
                    byte o = occ[a * nl + b];
                    if (o == 1 || o == 3 || o == 4) return n;
                    if (o == 2) return -1 - n;                                   // 道路などに当たった（負の数で返す）
                    n++;
                }
                return n;
            };
            // 格子（道に沿った距離 s と横 lat）は道に沿って曲がるので、カーブの内側の遠いマスは、
            // 道の別の場所（もっと先や手前）の上に重なることがある。実際の位置からいちばん近い道の位置を
            // 探し直して、そこで道路にかからないかも調べる（かかると、家が高速の路面を突き抜けて見える）
            int nNear = nearPts.Length;
            Func<float, float, bool> onRoadElsewhere = (s, lat) =>
            {
                Vector3 p = M.Point(s, lat);
                float win = Mathf.Abs(lat) + 80f;
                int i0 = Mathf.Clamp(Mathf.FloorToInt((s - win) / NearStep), 0, nNear - 1);
                int i1 = Mathf.Clamp(Mathf.CeilToInt((s + win) / NearStep), 0, nNear - 1);
                float best = float.MaxValue, s2 = s;
                for (int k = i0; k <= i1; k++)
                {
                    float dx = nearPts[k].x - p.x, dz = nearPts[k].y - p.z;
                    float d = dx * dx + dz * dz;
                    if (d < best) { best = d; s2 = Mathf.Min(k * NearStep, L); }
                }
                if (Mathf.Abs(s2 - s) < 8f) return false;   // 格子のとおりの所がいちばん近い
                Vector3 pos, tan, rgt;
                M.Sample(s2, out pos, out tan, out rgt);
                rgt.y = 0f; rgt.Normalize();
                float lat2 = Vector3.Dot(new Vector3(p.x - pos.x, 0f, p.z - pos.z), rgt);
                return blocked(s2, lat2, 2.5f);
            };
            int wrapped = 0;

            System.Random rng = new System.Random(20261207);
            int made = 0;
            for (int i = 0; i < ns; i++)
            {
                for (int j = 0; j < nl; j++)
                {
                    if (occ[i * nl + j] != 0) continue;
                    float lat = -LatMax + (j + 0.5f) * C;
                    // 空きの広がり（前後・左右）
                    int rs1 = Run(i, j, 1, 0), rs0 = Run(i, j, -1, 0), rl1 = Run(i, j, 0, 1), rl0 = Run(i, j, 0, -1);
                    bool hitRoadL = rl1 < 0 || rl0 < 0;
                    int ls = Mathf.Abs(rs1 < 0 ? -1 - rs1 : rs1) + Mathf.Abs(rs0 < 0 ? -1 - rs0 : rs0);
                    int ll = Mathf.Abs(rl1 < 0 ? -1 - rl1 : rl1) + Mathf.Abs(rl0 < 0 ? -1 - rl0 : rl0);
                    bool roadLike = (ls >= 22 && ll < 9) || (ll >= 22 && ls < 9);   // 片方向へ長く続く細い空き＝道路
                    bool frontage = hitRoadL && ll < 30;                  // 高速道路沿いの細長い空き
                    if (roadLike && !frontage) continue;

                    float alat = Mathf.Abs(lat);
                    bool nearRoad = frontage || alat < 60f;
                    int style; int w, dep; float h;
                    float r = (float)rng.NextDouble();
                    if (nearRoad)
                    {
                        style = r < 0.4f ? 3 : (r < 0.7f ? 1 : 0);
                        w = 4 + rng.Next(3); dep = 4 + rng.Next(2);
                        h = 3.2f * (3 + rng.Next(6)) + 1f;
                    }
                    else if (r < 0.6f)
                    {
                        style = 4; w = 3 + rng.Next(2); dep = 3 + rng.Next(2); h = 6.2f + (float)rng.NextDouble();
                    }
                    else
                    {
                        style = r < 0.85f ? 1 : 3; w = 4 + rng.Next(2); dep = 4; h = 3.2f * (3 + rng.Next(3)) + 1f;
                    }
                    // 入る大きさまで小さくする
                    bool fit = false;
                    for (int tries = 0; tries < 4 && !fit; tries++)
                    {
                        fit = i + w <= ns && j + dep <= nl;
                        for (int a = i; a < i + w && fit; a++)
                            for (int b = j; b < j + dep && fit; b++)
                                if (occ[a * nl + b] != 0) fit = false;
                        if (!fit) { if (w > 3) w--; else if (dep > 3) dep--; else break; }
                    }
                    if (!fit) continue;
                    {
                        float fs = sMin + (i + w * 0.5f) * C, fl = -LatMax + (j + dep * 0.5f) * C;
                        float hs = w * C * 0.5f + 1f, hl = dep * C * 0.5f + 1f;
                        if (onRoadElsewhere(fs, fl) || onRoadElsewhere(fs - hs, fl - hl) || onRoadElsewhere(fs + hs, fl - hl)
                            || onRoadElsewhere(fs - hs, fl + hl) || onRoadElsewhere(fs + hs, fl + hl))
                        {
                            for (int a = i; a < i + w; a++)
                                for (int b = j; b < j + dep; b++) occ[a * nl + b] = 2;
                            wrapped++;
                            continue;
                        }
                    }
                    // 埋めた所と、その周りの細い路地（1 マス = 3m）
                    for (int a = i - 1; a <= i + w; a++)
                        for (int b = j - 1; b <= j + dep; b++)
                            if (a >= 0 && a < ns && b >= 0 && b < nl && occ[a * nl + b] == 0)
                                occ[a * nl + b] = (byte)(a >= i && a < i + w && b >= j && b < j + dep ? 4 : 3);
                    fills.Add(new Fill
                    {
                        s = sMin + (i + w * 0.5f) * C, lat = -LatMax + (j + dep * 0.5f) * C,
                        w = w * C - 0.4f, d = dep * C - 0.4f, h = h, style = style, seed = (uint)rng.Next()
                    });
                    made++;
                }
            }
            fills.Sort((p, q) => p.s.CompareTo(q.s));
            if (!hasRoads) ClassifyStreets(occ, ns, nl, sMin, C, LatMax);   // 実際の道のデータが無いときだけ、建物のすき間から道を割り出す
            if (wrapped > 0) Debug.Log("[PLATEAU] カーブの内側で道路の上に重なるので、すき間の建物を " + wrapped + " 棟置かなかった");

            // ---- 電柱の列：建物に沿った路地を、前後方向・左右方向に探して 30m おきに立てる ----
            bool[] usedS = new bool[ns * nl], usedL = new bool[ns * nl];
            Func<int, int, bool> Lane = (a, b) => a >= 0 && a < ns && b >= 0 && b < nl && (occ[a * nl + b] == 0 || occ[a * nl + b] == 3);
            Func<int, int, bool> Bld = (a, b) => a >= 0 && a < ns && b >= 0 && b < nl && (occ[a * nl + b] == 1 || occ[a * nl + b] == 4);
            int line = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                bool alongS = pass == 0;
                int nA = alongS ? nl : ns, nB = alongS ? ns : nl;
                for (int a = 0; a < nA; a++)
                {
                    int b = 0;
                    while (b < nB)
                    {
                        int ci = alongS ? b : a, cj = alongS ? a : b;
                        bool[] used = alongS ? usedS : usedL;
                        bool ok = Lane(ci, cj) && !used[ci * nl + cj]
                                  && (alongS ? (Bld(ci, cj - 1) || Bld(ci, cj + 1)) : (Bld(ci - 1, cj) || Bld(ci + 1, cj)));
                        if (!ok) { b++; continue; }
                        int e = b;
                        while (e < nB)
                        {
                            int ei = alongS ? e : a, ej = alongS ? a : e;
                            if (!Lane(ei, ej) || used[ei * nl + ej]) break;
                            e++;
                        }
                        int len = e - b;
                        if (len >= 12)
                        {
                            for (int k = b; k < e; k += 10)
                            {
                                int pi = alongS ? k : a, pj = alongS ? a : k;
                                poles.Add(new Pole { s = sMin + (pi + 0.5f) * C, lat = -LatMax + (pj + 0.5f) * C, alongS = alongS, line = line });
                            }
                            line++;
                            // 並んだ平行な列を作らない
                            for (int k = b; k < e; k++)
                                for (int q = -4; q <= 4; q++)
                                {
                                    int ui = alongS ? k : a + q, uj = alongS ? a + q : k;
                                    if (ui >= 0 && ui < ns && uj >= 0 && uj < nl) used[ui * nl + uj] = true;
                                }
                        }
                        b = Mathf.Max(e, b + 1);
                    }
                }
            }
            poles.Sort((p, q) => p.line != q.line ? p.line.CompareTo(q.line) : (p.alongS ? p.s.CompareTo(q.s) : p.lat.CompareTo(q.lat)));
            Debug.Log("[街のすき間] 埋めた建物 " + made + " 棟 / 電柱 " + poles.Count + " 本");

        }

        struct Pole { public float s, lat; public bool alongS; public int line; }
        readonly List<Pole> poles = new List<Pole>();

        static Material wireMat, blockMat;
        static Material WireMat() { return wireMat ?? (wireMat = Prim.Mat(new Color(0.05f, 0.05f, 0.055f), 0f, 0f, 0.3f)); }
        static Material BlockMat()
        {
            return blockMat ?? (blockMat = Prim.MatTex(MeshGen.ConcreteTexture(47, new Color(0.6f, 0.59f, 0.55f)), Color.white, 0f, 0f, 0.1f));
        }

        // 戸建ての屋根（瓦・スレート・ガルバリウム）
        static Material[] houseRoofMats;
        static Material[] HouseRoofMats()
        {
            if (houseRoofMats != null) return houseRoofMats;
            houseRoofMats = new Material[]
            {
                Prim.Mat(new Color(0.22f, 0.23f, 0.25f), 0f, 0.1f, 0.35f),
                Prim.Mat(new Color(0.34f, 0.26f, 0.2f), 0f, 0.05f, 0.3f),
                Prim.Mat(new Color(0.27f, 0.31f, 0.36f), 0f, 0.3f, 0.45f),
            };
            return houseRoofMats;
        }

        /// <summary>法線つきの四角形（向き want を表に）。</summary>
        static void QuadN2(Acc2 a, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3, Vector3 want)
        {
            int i = a.v.Count;
            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            bool flip = Vector3.Dot(n, want) < 0f;
            Vector3 nn = want.normalized;
            a.v.Add(p0); a.v.Add(p1); a.v.Add(p2); a.v.Add(p3);
            a.n.Add(nn); a.n.Add(nn); a.n.Add(nn); a.n.Add(nn);
            a.u.Add(u0); a.u.Add(u1); a.u.Add(u2); a.u.Add(u3);
            if (!flip) { a.t.Add(i); a.t.Add(i + 1); a.t.Add(i + 2); a.t.Add(i); a.t.Add(i + 2); a.t.Add(i + 3); }
            else { a.t.Add(i); a.t.Add(i + 2); a.t.Add(i + 1); a.t.Add(i); a.t.Add(i + 3); a.t.Add(i + 2); }
        }

        static void TriN(Acc a, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 want)
        {
            int i = a.v.Count;
            a.v.Add(p0); a.v.Add(p1); a.v.Add(p2);
            a.u.Add(new Vector2(p0.x + p0.z, p0.y) * 0.25f); a.u.Add(new Vector2(p1.x + p1.z, p1.y) * 0.25f); a.u.Add(new Vector2(p2.x + p2.z, p2.y) * 0.25f);
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), want) >= 0f) { a.t.Add(i); a.t.Add(i + 1); a.t.Add(i + 2); }
            else { a.t.Add(i); a.t.Add(i + 2); a.t.Add(i + 1); }
        }

        /// <summary>この範囲のすき間の建物を作る。</summary>
        void BuildFills(Transform parent, float c0, float c1)
        {
            if (fills.Count == 0 || path == null) return;
            ShutoMats.BuildingMats bm = ShutoMats.Buildings();
            Acc2[] fac = new Acc2[15];
            for (int i = 0; i < fac.Length; i++) fac[i] = new Acc2();
            Acc2 roof = new Acc2();
            Det det = new Det();
            Acc block = new Acc();
            Vector3 up = Vector3.up;
            Transform props = new GameObject("FillProps").transform;
            props.SetParent(parent, false);
            foreach (Fill f in fills)
            {
                if (f.s < c0) continue;
                if (f.s >= c1) break;
                float hw = f.w * 0.5f, hd = f.d * 0.5f, offS = 0f, offL = 0f;
                uint hs0 = f.seed;
                if (f.style == 4)
                {
                    // 戸建て：敷地の中に家を少し小さく建て、まわりを庭・駐車場・ブロック塀にする
                    float iw = Mathf.Max(5.5f, f.w - 2.8f), id = Mathf.Max(5.5f, f.d - 2.8f);
                    offS = ((int)((hs0 >> 3) % 3) - 1) * (f.w - iw) * 0.35f;
                    offL = ((int)((hs0 >> 6) % 3) - 1) * (f.d - id) * 0.35f;
                    hw = iw * 0.5f; hd = id * 0.5f;
                    float lw = f.w * 0.5f - 0.1f, ld = f.d * 0.5f - 0.1f;
                    float[] cs = { -lw, lw, lw, -lw }, cl = { -ld, -ld, ld, ld };
                    int gate = (int)((hs0 >> 11) % 4);
                    float wy = ground(f.s, f.lat) - 0.25f;
                    for (int q = 0; q < 4; q++)
                    {
                        Vector3 a = path.Point(f.s + cs[q], f.lat + cl[q]), b = path.Point(f.s + cs[(q + 1) % 4], f.lat + cl[(q + 1) % 4]);
                        a.y = b.y = 0f;
                        float len = Vector3.Distance(a, b);
                        Vector3 dir = (b - a) / Mathf.Max(0.01f, len);
                        float yaw = YawOf(new Vector2(dir.x, dir.z));
                        if (q == gate && len > 6f)
                        {
                            // 門のすき間（3m）
                            float l1 = (len - 3f) * 0.5f;
                            Vector3 m1 = a + dir * (l1 * 0.5f), m2 = b - dir * (l1 * 0.5f);
                            block.Box(new Vector3(m1.x, wy + 0.6f, m1.z), new Vector3(l1, 1.2f, 0.12f), yaw);
                            block.Box(new Vector3(m2.x, wy + 0.6f, m2.z), new Vector3(l1, 1.2f, 0.12f), yaw);
                        }
                        else
                        {
                            Vector3 m = (a + b) * 0.5f;
                            block.Box(new Vector3(m.x, wy + 0.6f, m.z), new Vector3(len, 1.2f, 0.12f), yaw);
                        }
                    }
                    // 庭木（家と反対側の角）
                    if (CityKit.Ready && (hs0 >> 14) % 10 < 7)
                    {
                        float ts = f.s - Mathf.Sign(offS == 0f ? 1f : offS) * (lw - 1.4f), tl = f.lat - Mathf.Sign(offL == 0f ? -1f : offL) * (ld - 1.4f);
                        Vector3 tp = path.Point(ts, tl);
                        tp.y = ground(ts, tl) - 0.2f;
                        float sc = 0.42f + ((hs0 >> 17) % 10) * 0.025f;
                        CityKit.Place("KitTree", props, tp, Quaternion.Euler(0f, (hs0 % 360), 0f), Vector3.one * sc);
                    }
                }
                Vector3[] P = new Vector3[4];
                float[] ds = { -hw, hw, hw, -hw }, dl = { -hd, -hd, hd, hd };
                float g0 = ground(f.s, f.lat), gmin = g0;
                for (int q = 0; q < 4; q++)
                {
                    P[q] = path.Point(f.s + offS + ds[q], f.lat + offL + dl[q]);
                    gmin = Mathf.Min(gmin, ground(f.s + offS + ds[q], f.lat + offL + dl[q]));
                }
                float baseY = g0 - 0.25f, bot = gmin - 2.5f, top = baseY + f.h;
                for (int q = 0; q < 4; q++) P[q].y = 0f;
                Vector3 cen3 = (P[0] + P[1] + P[2] + P[3]) * 0.25f;
                uint hs = f.seed;
                int vari = (int)(hs % 3);
                Acc2 wall = fac[f.style * 3 + vari];
                // 壁（いつもの外壁と同じ貼り方：横 28.8m・縦 28m で 1 枚、屋上のふちに窓の段をそろえる）
                float run = (hs >> 4) % 29;
                float vTop = 1.03125f, vBot = 1.03125f - (top - bot) / 28f;
                for (int q = 0; q < 4; q++)
                {
                    Vector3 a = P[q], b = P[(q + 1) % 4];
                    float len = Vector3.Distance(a, b);
                    Vector3 mid = (a + b) * 0.5f;
                    Vector3 outv = mid - cen3; outv.y = 0f; outv.Normalize();
                    float u0 = run / 28.8f, u1 = (run + len) / 28.8f;
                    QuadN2(wall, new Vector3(a.x, bot, a.z), new Vector3(b.x, bot, b.z), new Vector3(b.x, top, b.z), new Vector3(a.x, top, a.z),
                        new Vector2(u0, vBot), new Vector2(u1, vBot), new Vector2(u1, vTop), new Vector2(u0, vTop), outv);
                    run += len;
                }
                List<Vector2> tri = new List<Vector2>();
                List<Vector4> edges = new List<Vector4>();
                List<Vector2> eIn = new List<Vector2>();
                Vector2[] hull = new Vector2[4];
                for (int q = 0; q < 4; q++) hull[q] = new Vector2(P[q].x, P[q].z);
                Vector2 cen2 = new Vector2(cen3.x, cen3.z);
                tri.Add(hull[0]); tri.Add(hull[1]); tri.Add(hull[2]);
                tri.Add(hull[0]); tri.Add(hull[2]); tri.Add(hull[3]);
                for (int q = 0; q < 4; q++)
                {
                    Vector2 a = hull[q], b = hull[(q + 1) % 4];
                    edges.Add(new Vector4(a.x, a.y, b.x, b.y));
                    Vector2 e = (b - a).normalized, n = new Vector2(-e.y, e.x);
                    if (Vector2.Dot(cen2 - (a + b) * 0.5f, n) < 0f) n = -n;
                    eIn.Add(n);
                }
                bool pitched = f.style == 4;
                if (!pitched)
                {
                    QuadN2(roof, new Vector3(P[0].x, top, P[0].z), new Vector3(P[1].x, top, P[1].z), new Vector3(P[2].x, top, P[2].z), new Vector3(P[3].x, top, P[3].z),
                        hull[0] / 4f, hull[1] / 4f, hull[2] / 4f, hull[3] / 4f, up);
                }
                else
                {
                    // 寄棟の屋根（少し軒を出す）
                    Vector3 ex = (P[1] - P[0]).normalized, ez = (P[3] - P[0]).normalized;
                    HipRoof(det.hroof[(int)((hs >> 9) % 3)], new Vector3(cen3.x, top, cen3.z), ex, ez,
                        Vector3.Distance(P[0], P[1]) * 0.5f + 0.45f, Vector3.Distance(P[0], P[3]) * 0.5f + 0.45f);
                }
                DetailCore(tri, edges, eIn, top, hw * hd * 4f, !pitched, hull, cen2, f.style, hs, baseY, true, det);
            }
            // 電柱と電線
            if (CityKit.Ready && poles.Count > 0)
            {
                List<Vector3> wv = new List<Vector3>();
                List<int> wt = new List<int>();
                Pole prev = default(Pole);
                Vector3 prevP = Vector3.zero;
                bool hasPrev = false;
                foreach (Pole pl in poles)
                {
                    Vector3 p = path.Point(pl.s, pl.lat);
                    p.y = ground(pl.s, pl.lat) - 0.15f;
                    bool inRange = pl.s >= c0 && pl.s < c1;
                    Quaternion rot = path.Rotation(pl.s) * (pl.alongS ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f));
                    if (inRange)
                    {
                        CityKit.Place("KitDenchu", props, p, rot, Vector3.one);
                        if (hasPrev && prev.line == pl.line && Vector3.Distance(prevP, p) < 45f)
                            CityKit.Wires(props, prevP, p, rot * Vector3.right, null, wv, wt);
                    }
                    prev = pl; prevP = p; hasPrev = true;
                }
                if (wv.Count > 0)
                {
                    Mesh wm = new Mesh();
                    wm.name = "FillWires";
                    wm.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    wm.SetVertices(wv);
                    wm.SetTriangles(wt, 0);
                    wm.RecalculateNormals();
                    wm.RecalculateBounds();
                    GameObject wg = new GameObject("FillWires");
                    wg.transform.SetParent(props, false);
                    wg.AddComponent<MeshFilter>().sharedMesh = wm;
                    MeshRenderer wr = wg.AddComponent<MeshRenderer>();
                    wr.sharedMaterial = WireMat();
                    wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            castShadows = true;
            Emit("FillBlockWall", parent, block, BlockMat());
            for (int i = 0; i < fac.Length; i++) Emit2("FillWall", parent, fac[i], L2Facade(i / 3, i % 3));
            Emit2("FillRoof", parent, roof, bm.roof);
            Material[] hm = HouseRoofMats();
            for (int i = 0; i < det.hroof.Length; i++) Emit("FillHouseRoof", parent, det.hroof[i], hm[i]);
            Material[] dm = DetMats();
            Emit("FillCoping", parent, det.conc, dm[0]);
            Emit("FillMetal", parent, det.metal, dm[1]);
            Emit("FillAC", parent, det.ac, dm[2]);
            Emit("FillTank", parent, det.tank, dm[3]);
            Emit("FillPenthouse", parent, det.pent, dm[4]);
            castShadows = false;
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
            castShadows = true;
            BuildSet(parent, list, "PlateauBldg");
            BuildL2(parent, l2list, "PlateauLod2");
            castShadows = false;
            BuildFills(parent, c0, c1);
            BuildSigns(parent, list, l2list, c0, c1);
        }

        // ---- 看板（袖看板・屋上看板）。店や会社の名前は架空 ----
        static readonly string[] sodeWords = { "居酒屋", "カラオケ", "歯科", "不動産", "ラーメン", "くすり", "珈琲", "整骨院", "学習塾", "質", "ホテル", "焼肉", "麻雀", "眼科", "美容室", "そば", "BAR", "寿司", "中華", "英会話", "ネットカフェ", "金券", "鍼灸", "内科" };
        static readonly string[] roofWords =
        {
            "夜街道運送", "デコトラ堂", "宝来ラーメン", "東京ダイヤ質店", "スーパー銀河", "ヒカリ眼科", "サクラ不動産", "まるいち歯科",
            "新星ホテル", "金・プラチナ買取", "月光カラオケ", "あおば整骨院", "浪花丸急便", "星野家具", "みどり保険", "大江戸そば"
        };
        static readonly Color[] signCols =
        {
            new Color(0.75f, 0.06f, 0.06f), new Color(0.05f, 0.2f, 0.55f), new Color(0.95f, 0.75f, 0.1f), new Color(0.05f, 0.4f, 0.2f),
            new Color(0.95f, 0.95f, 0.95f), new Color(0.5f, 0.1f, 0.5f), new Color(0.9f, 0.4f, 0.05f), new Color(0.08f, 0.08f, 0.1f)
        };
        Material[] signMats;
        Material signSteel;

        Material SignMat(int i)
        {
            if (signMats == null)
            {
                bool night = !TimeOfDay.IsDay;
                signMats = new Material[signCols.Length];
                for (int k = 0; k < signCols.Length; k++)
                    signMats[k] = Prim.Mat(signCols[k], night ? (k == 7 ? 0.3f : 2.2f) : 0.08f, 0f, 0.45f);
                signSteel = Prim.Mat(new Color(0.35f, 0.36f, 0.38f), 0f, 0.6f, 0.4f);
            }
            return signMats[i % signMats.Length];
        }

        /// <summary>看板の板 1 枚（文字は板の -z 側）。vertical なら縦書き（1 文字ずつ改行）。</summary>
        void SignPanel(Transform parent, Vector3 pos, Quaternion rot, float w, float h, int col, string word, bool vertical)
        {
            Transform g = new GameObject("Sign").transform;
            g.SetParent(parent, false);
            g.SetPositionAndRotation(pos, rot);
            Prim.Box("SignBack", g, new Vector3(0f, 0f, 0.06f), Quaternion.identity, new Vector3(w, h, 0.12f), SignMat(col));
            // 縁（銀色の枠）
            Prim.Box("SignRim", g, new Vector3(0f, 0f, 0.1f), Quaternion.identity, new Vector3(w + 0.16f, h + 0.16f, 0.08f), signSteel);
            Color tc = col == 2 || col == 4 ? new Color(0.08f, 0.08f, 0.1f) : Color.white;
            // 文字 1 つの見た目の大きさは、Text に渡す大きさのおよそ 0.43 倍
            const float glyph = 0.43f;
            if (vertical)
            {
                int n = Mathf.Max(1, word.Length);
                float gs = Mathf.Min(w * 0.72f, h * 0.86f / n);
                for (int i = 0; i < n; i++)
                {
                    TextMesh tm = RealHighwayBuilder.Text(g, word.Substring(i, 1), gs / glyph, tc);
                    tm.transform.localPosition = new Vector3(0f, (n - 1) * 0.5f * gs * 1.12f - i * gs * 1.12f, -0.02f);
                }
            }
            else
            {
                float est = 0f;
                foreach (char ch in word) est += ch < 0x2000 ? 0.56f : 1.0f;
                float gs = Mathf.Min(h * 0.6f, w * 0.86f / Mathf.Max(1f, est));
                TextMesh tm = RealHighwayBuilder.Text(g, word, gs / glyph, tc);
                tm.transform.localPosition = new Vector3(0f, 0f, -0.02f);
            }
            foreach (MeshRenderer r in g.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>道に面したビルに、袖看板（縦長・両面）と屋上看板（道のほうを向く）を付ける。</summary>
        Vector3 RoadTan(float s)
        {
            Vector3 tan = road.Point(Mathf.Min(s + 2f, road.Length), 0f) - road.Point(Mathf.Max(s - 2f, 0f), 0f);
            tan.y = 0f;
            return tan.sqrMagnitude < 1e-4f ? Vector3.forward : tan.normalized;
        }

        void SodeSign(Transform parent, Vector3 corner, Vector3 toRoad, Vector3 tan, float bh, System.Random r)
        {
            float h = Mathf.Clamp(bh * 0.4f, 2.4f, 7.5f);
            string w = sodeWords[r.Next(sodeWords.Length)];
            int col = r.Next(signCols.Length);
            Vector3 pos = corner + toRoad * 0.75f + Vector3.up * (3.6f + h * 0.5f);
            // 2 枚を背中合わせに（板の厚み 0.14m ぶん、それぞれ後ろへずらして重ならないように）
            SignPanel(parent, pos - tan * 0.14f, Quaternion.LookRotation(tan, Vector3.up), 0.9f, h, col, w, true);
            SignPanel(parent, pos + tan * 0.14f, Quaternion.LookRotation(-tan, Vector3.up), 0.9f, h, col, w, true);
            Prim.Box("SignArm", parent, pos - toRoad * 0.45f + Vector3.up * (h * 0.5f - 0.2f), Quaternion.LookRotation(toRoad), new Vector3(0.08f, 0.08f, 0.9f), SignMat(7));
        }

        void RoofSign(Transform parent, Vector3 c, Vector3 toRoad, System.Random r)
        {
            float w = 7f + (float)r.NextDouble() * 5f, h = 2.4f + (float)r.NextDouble() * 1.4f;
            Vector3 pos = c + Vector3.up * (1.8f + h * 0.5f);
            Quaternion rot = Quaternion.LookRotation(-toRoad, Vector3.up);
            string word = roofWords[r.Next(roofWords.Length)];
            SignPanel(parent, pos, rot, w, h, r.Next(signCols.Length), word, false);
            for (int k = -1; k <= 1; k += 2)
                Prim.Box("SignLeg", parent, c + rot * new Vector3(k * w * 0.35f, 0f, 0.4f) + Vector3.up * (0.9f + h * 0.25f), rot, new Vector3(0.15f, 1.8f + h * 0.5f, 0.15f), signSteel);
        }

        void BuildSigns(Transform parent, List<Item> list, List<Item> l2list, float c0, float c1)
        {
            if (road == null) return;
            System.Random r = new System.Random(Mathf.RoundToInt(c0 * 3.1f) + 77);
            SignMat(0);
            // すき間の建物（道沿いの雑居ビル）：道に向いた面の角に袖看板、屋上に看板
            foreach (Fill f in fills)
            {
                if (f.s < c0) continue;
                if (f.s >= c1) break;
                if (f.style == 4 || f.h < 7f || Mathf.Abs(f.lat) > 110f) continue;
                double p = r.NextDouble();
                float side = f.lat > 0f ? 1f : -1f;
                float face = f.lat - side * f.d * 0.5f;
                Vector3 tan = RoadTan(f.s);
                if (p < 0.45 && f.h < 40f && Mathf.Abs(face) > 17f)
                {
                    float cs = f.s + (r.Next(2) == 0 ? -1f : 1f) * (f.w * 0.5f - 0.3f);
                    Vector3 corner = road.Point(cs, face);
                    corner.y = ground(cs, face);
                    Vector3 toRoad = road.Point(cs, face - side) - road.Point(cs, face);
                    toRoad.y = 0f;
                    SodeSign(parent, corner, toRoad.normalized, tan, f.h, r);
                }
                else if (p < 0.62 && f.h >= 10f && f.h < 40f && Mathf.Abs(f.lat) < 80f)
                {
                    Vector3 c = road.Point(f.s, f.lat);
                    c.y = ground(f.s, f.lat) + f.h;
                    Vector3 toRoad = road.Point(f.s, f.lat - side) - road.Point(f.s, f.lat);
                    toRoad.y = 0f;
                    RoofSign(parent, c, toRoad.normalized, r);
                }
            }
            // 箱形の建物（PLATEAU の外形）：いちばん道に近い角に袖看板、屋上に看板
            foreach (Item it in list)
            {
                int k = it.k, a = data.start[k], e = data.start[k + 1];
                float bh = data.h[k];
                if (e - a < 3 || bh < 8f || Mathf.Abs(it.lat) > 120f) continue;
                double p = r.NextDouble();
                if (p > 0.55) continue;
                Vector3 rp = road.Point(it.s, 0f);
                float bd = float.MaxValue, cx = 0f, cz = 0f;
                Vector3 corner = Vector3.zero;
                for (int i = a; i < e; i++)
                {
                    cx += data.x[i]; cz += data.z[i];
                    float d = (data.x[i] - rp.x) * (data.x[i] - rp.x) + (data.z[i] - rp.z) * (data.z[i] - rp.z);
                    if (d < bd) { bd = d; corner = new Vector3(data.x[i], 0f, data.z[i]); }
                }
                float baseY = ground(it.s, it.lat);
                corner.y = baseY;
                Vector3 toRoad = new Vector3(rp.x - corner.x, 0f, rp.z - corner.z);
                if (toRoad.sqrMagnitude < 1f) continue;
                toRoad.Normalize();
                if (p < 0.36 && bh < 40f && bd > 17f * 17f)
                    SodeSign(parent, corner, toRoad, RoadTan(it.s), bh, r);
                else if (bh >= 12f && bh < 45f && Mathf.Abs(it.lat) < 80f)
                    RoofSign(parent, new Vector3(cx / (e - a), baseY + bh, cz / (e - a)), toRoad, r);
            }
            foreach (Item it in l2list)
            {
                L2B b = l2[it.k];
                if (b.h < 8f || Mathf.Abs(it.lat) > 120f || b.hull == null || b.hull.Length < 3) continue;
                double p = r.NextDouble();
                if (p > 0.5) continue;
                Vector3 rp = road.Point(it.s, 0f);
                Vector3 tan = road.Point(Mathf.Min(it.s + 2f, road.Length), 0f) - road.Point(Mathf.Max(it.s - 2f, 0f), 0f);
                tan.y = 0f;
                if (tan.sqrMagnitude < 1e-4f) continue;
                tan.Normalize();
                // 道にいちばん近い角
                Vector2 best = b.hull[0];
                float bd = float.MaxValue;
                foreach (Vector2 v in b.hull)
                {
                    float d = (v.x - rp.x) * (v.x - rp.x) + (v.y - rp.z) * (v.y - rp.z);
                    if (d < bd) { bd = d; best = v; }
                }
                float baseY = ground(it.s, it.lat);
                Vector3 corner = new Vector3(best.x, baseY, best.y);
                Vector3 toRoad = new Vector3(rp.x - corner.x, 0f, rp.z - corner.z);
                if (toRoad.sqrMagnitude < 1f) continue;
                toRoad.Normalize();
                if (p < 0.32 && b.h < 40f && bd > 17f * 17f)
                    SodeSign(parent, corner, toRoad, tan, b.h, r);   // 袖看板：角から道のほうへ少し出し、両面に
                else if (b.h >= 12f && b.h < 45f && Mathf.Abs(it.lat) < 80f)
                    RoofSign(parent, new Vector3(b.cx, baseY + b.h, b.cz), toRoad, r);   // 屋上看板：道のほうへ向ける
            }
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
                BuildL2(t, l2list.GetRange(i, Mathf.Min(1000, l2list.Count - i)), "PlateauLod2Tower", true);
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
            mr.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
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
