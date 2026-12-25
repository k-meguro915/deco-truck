using System;
using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 本物の地図から作った、実寸（1:1）の IC まわりの下道。
    ///   データ：Resources/Towns/〔名前〕.bytes（形）と 〔名前〕.json（道筋・信号・小物）。Tools/town/bake.py で作る。
    ///   出典：国土地理院「地理院タイル」（ベクトルタイル・道路中心線・標高・空中写真）を加工して作成
    /// 長距離便で、出口の料金所を通った所（または出発地）から、高速の世界と入れ替えて使う（DriveScene.Highway.cs）。
    /// 新しい IC を足すときは、データを作って Files に 1 行足すだけでよい。
    /// </summary>
    public static class RealTown
    {
        /// <summary>IC の表示名 → データの名前。</summary>
        static readonly Dictionary<string, string> ExitFiles = new Dictionary<string, string> { { "浜松IC", "hamamatsu" }, { "名古屋IC", "nagoya" } };
        static readonly Dictionary<string, string> EntryFiles = new Dictionary<string, string> { { "東京IC", "tokyo" } };

        /// <summary>この IC の出口（entry なら入口）に、本物の地図の下道があるか。</summary>
        public static bool Has(string icLabel, bool entry)
        {
            string f;
            return icLabel != null && (entry ? EntryFiles : ExitFiles).TryGetValue(icLabel, out f) && Resources.Load<TextAsset>("Towns/" + f) != null;
        }

        /// <summary>下道の分の、納期の余裕（秒）。</summary>
        public static float ExtraSec(string icLabel, bool entry) { return Has(icLabel, entry) ? (entry ? 100f : icLabel == "名古屋IC" ? 230f : 170f) : 0f; }

        public class Town
        {
            public string name;
            public GameObject root;
            public CourseInfo info;
            public NaviMap.MapData map;
            public float Length { get { return info.routeDist[info.routeDist.Length - 1]; } }
        }

        // ---- JSON ----
        [Serializable] class Arm { public float dx = 0f, dz = 0f, h = 0f, oh = 0f; public int axis = 0; }
        [Serializable] class Sig { public float x = 0f, z = 0f, y = 0f; public bool split = false; public Arm[] arms = null; }
        [Serializable] class RouteStop { public int i = 0, sig = 0, axis = 0; }
        [Serializable] class StreamStop { public float d = 0f; public int sig = 0, axis = 0; }
        [Serializable] class StreamData { public float[] pts = null; public StreamStop[] stops = null; public float speed = 12f; public int count = 4; public float[] ys = null; }
        [Serializable] class RoadData { public float w = 0f; public float[] pts = null; }
        [Serializable] class PoleRun { public float[] pts = null, ys = null; }
        [Serializable] class SignData { public float x = 0f, z = 0f, y = 0f, yaw = 0f, w = 0f, h = 0f, size = 0f; public string[] lines = null; public string kind = ""; public float bottom = 0f; }
        [Serializable] class CueData { public int i = 0; public string text = "", icon = ""; }
        [Serializable] class TollData { public float x = 0f, z = 0f, yaw = 0f; public string name = ""; }
        [Serializable] class CarData { public float x = 0f, z = 0f, y = 0f, yaw = 0f; public string model = ""; public int color = 0; }
        [Serializable]
        class Data
        {
            public string name = "", source = "";
            public float[] route = null;
            public float[] routeSpeed = null;
            public RouteStop[] stops = null;
            public Sig[] signals = null;
            public StreamData[] streams = null;
            public RoadData[] roads = null;
            public float[] lamps = null, lampY = null;
            public PoleRun[] poles = null;
            public float[] trees = null, treeY = null;
            public float[] highLamps = null;
            public float[] ground = null;      // 高さ 0 の走れる板の範囲（無ければ全体）
            public float[] goal = null;
            public SignData[] signs = null;
            public CueData[] cues = null;
            public TollData[] tolls = null;
            public CarData[] cars = null;
            public float[] bounds = null;
            public bool terrain = false;       // 起伏のある地面（道・空き地のメッシュそのものを走る）
        }

        public static Town Build(Transform parent, string icLabel, bool entry)
        {
            if (!Has(icLabel, entry)) return null;
            string file = (entry ? EntryFiles : ExitFiles)[icLabel];
            TextAsset json = Resources.Load<TextAsset>("Towns/" + file), bin = Resources.Load<TextAsset>("Towns/" + file + "_mesh");
            if (json == null || bin == null) return null;
            BuildTimer bt = new BuildTimer("本物の地図の下道 " + icLabel);
            Data d = JsonUtility.FromJson<Data>(json.text);
            Town town = new Town { name = d.name, root = new GameObject("RealTown_" + file), info = new CourseInfo() };
            Transform root = town.root.transform;
            root.SetParent(parent, false);

            Vector3[] route = new Vector3[d.route.Length / 3];
            for (int i = 0; i < route.Length; i++) route[i] = new Vector3(d.route[i * 3], d.route[i * 3 + 1], d.route[i * 3 + 2]);

            Meshes(root, bin.bytes, route, d.terrain);
            // 走れる地面：高さ 0 の広い板（道・空き地のどこへ出ても落ちない）
            GameObject g = new GameObject("GroundCollider");
            g.transform.SetParent(root, false);
            BoxCollider gc = g.AddComponent<BoxCollider>();
            bool part = d.ground != null && d.ground.Length >= 4;
            float[] gb = part ? d.ground : d.bounds;
            float gm = part ? 0f : 400f;
            gc.center = new Vector3((gb[0] + gb[2]) * 0.5f, d.terrain ? -20f : -1f, (gb[1] + gb[3]) * 0.5f);
            gc.size = new Vector3(gb[2] - gb[0] + gm, 2f, gb[3] - gb[1] + gm);
            GameObject far = Prim.Quad("FarGround", root, new Vector3(gc.center.x, part || d.terrain ? -22f : -2.6f, gc.center.z), Quaternion.Euler(90f, 0f, 0f), 9000f, 9000f, Mat("far"));
            far.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bt.Mark("道・建物・地面");

            TrafficSignal[] signals = Signals(root, d);
            Props(root, d);
            Signs(root, d);
            bt.Mark("信号・街灯・電柱・看板");
            Course(town, d, route, signals);
            Traffic(root, town.info, d, signals);
            bt.Mark("道筋・一般車");

            NaviMap.MapData before = NaviMap.Capture();
            NaviMap.ClearMapData();
            foreach (RoadData r in d.roads)
            {
                Vector3[] p = new Vector3[r.pts.Length / 2];
                for (int i = 0; i < p.Length; i++) p[i] = new Vector3(r.pts[i * 2], 0f, r.pts[i * 2 + 1]);
                if (p.Length > 1) NaviMap.AddRoad(p, r.w);
            }
            town.map = NaviMap.Capture();
            NaviMap.Restore(before);
            bt.Log(root);
            return town;
        }

        // =====================================================================
        // 形
        // =====================================================================
        static void Meshes(Transform root, byte[] b, Vector3[] route, bool terrain)
        {
            int o = 4;
            int nm = BitConverter.ToInt32(b, o), count = BitConverter.ToInt32(b, o + 4);
            o += 8;
            string[] names = new string[nm];
            for (int i = 0; i < nm; i++)
            {
                int len = b[o++];
                names[i] = System.Text.Encoding.ASCII.GetString(b, o, len);
                o += len;
            }
            Dictionary<Vector2, Transform> chunks = new Dictionary<Vector2, Transform>();
            for (int k = 0; k < count; k++)
            {
                string mat = names[BitConverter.ToInt32(b, o)];
                float cx = BitConverter.ToSingle(b, o + 4), cz = BitConverter.ToSingle(b, o + 8);
                float sc = BitConverter.ToInt32(b, o + 12) * 0.01f;
                int nv = BitConverter.ToInt32(b, o + 16), ni = BitConverter.ToInt32(b, o + 20);
                o += 24;
                Vector3[] v = new Vector3[nv];
                for (int i = 0; i < nv; i++, o += 6)
                    v[i] = new Vector3(BitConverter.ToInt16(b, o) * sc, BitConverter.ToInt16(b, o + 2) * sc, BitConverter.ToInt16(b, o + 4) * sc);
                Vector2[] uv = new Vector2[nv];
                for (int i = 0; i < nv; i++, o += 4)
                    uv[i] = new Vector2(Mathf.HalfToFloat(BitConverter.ToUInt16(b, o)), Mathf.HalfToFloat(BitConverter.ToUInt16(b, o + 2)));
                int[] tri;
                if (ni < 0) tri = QuadTris(-ni);        // 四角だけの形（新しい建物）は、番号を書いていない
                else
                {
                    tri = new int[ni];
                    Buffer.BlockCopy(b, o, tri, 0, ni * 4);
                    o += ni * 4;
                }

                Mesh mesh = new Mesh { name = mat };
                if (nv > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.vertices = v;
                mesh.uv = uv;
                mesh.triangles = tri;
                mesh.RecalculateNormals();
                if (mat != "bpal" && mat != "batlas" && mat != "bwin") mesh.RecalculateTangents();
                mesh.RecalculateBounds();

                Vector2 key = new Vector2(cx, cz);
                Transform ch;
                if (!chunks.TryGetValue(key, out ch))
                {
                    ch = new GameObject("Chunk").transform;
                    ch.SetParent(root, false);
                    ch.localPosition = new Vector3(cx, 0f, cz);
                    chunks[key] = ch;
                }
                GameObject go = new GameObject(mat);
                go.transform.SetParent(ch, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = Mat(mat);
                bool flat = mat == "road" || mat == "lot" || mat == "yard" || mat == "grass" || mat == "soil" || mat == "white" || mat == "yellow" || mat == "walk" || mat == "water" || mat == "curb" || mat == "eave" || mat == "bwin" || mat == "batlas";
                if (flat) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                bool drive = mat == "ramp" || mat == "walk" || mat == "bank" || (terrain && (mat == "road" || mat == "lot" || mat == "yard" || mat == "grass"));
                bool solid = mat == "concrete" || mat == "soundwall" || mat == "rail" || mat == "steel" || mat == "shed" || mat.StartsWith("house") || mat.StartsWith("ware") || mat.StartsWith("rc") || mat.StartsWith("bw") && mat != "bwin";
                if ((drive || solid) && NearRoute(route, cx, cz, 230f))
                {
                    go.AddComponent<MeshCollider>().sharedMesh = mesh;
                    if (solid) go.AddComponent<Obstacle>();
                }
            }
        }

        /// <summary>四角 n 枚ぶんの三角形（点の並びは 左下・右下・右上・左上）。</summary>
        internal static int[] QuadTris(int n)
        {
            int[] t = new int[n * 6];
            for (int i = 0, k = 0, v = 0; i < n; i++, v += 4)
            {
                t[k++] = v; t[k++] = v + 3; t[k++] = v + 2;
                t[k++] = v; t[k++] = v + 2; t[k++] = v + 1;
            }
            return t;
        }

        static bool NearRoute(Vector3[] route, float x, float z, float r)
        {
            for (int i = 0; i < route.Length; i += 6)
            {
                float dx = route[i].x - x, dz = route[i].z - z;
                if (dx * dx + dz * dz < r * r) return true;
            }
            return false;
        }

        // =====================================================================
        // 材質
        // =====================================================================
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        internal static Material Mat(string n)
        {
            Material m;
            if (mats.TryGetValue(n, out m) && m != null) return m;
            m = MakeMat(n);
            mats[n] = m;
            return m;
        }

        static Material Tiled(Texture2D t, Color tint, float metres, float smooth)
        {
            Material m = Prim.MatTex(t, tint, 0f, 0f, smooth);
            m.mainTextureScale = Vector2.one / metres;
            return m;
        }

        static Material Wall(string n, float smooth)
        {
            Texture2D t = Resources.Load<Texture2D>("Towns/" + n), e = Resources.Load<Texture2D>("Towns/" + n + "_e");
            if (t == null) return Prim.Mat(new Color(0.7f, 0.68f, 0.64f), 0f, 0f, smooth);
            t.anisoLevel = 8;
            return Prim.MatTex(t, Color.white, e != null ? 1.5f : 0f, 0f, smooth, e);
        }

        /// <summary>新しい建物の材質：外壁（法線つき）・窓・色見本・扉や看板。画像は Tools/town/bldtex.py で作る。</summary>
        static Material Bld(string n)
        {
            Texture2D t = Resources.Load<Texture2D>("Towns/" + n), e = Resources.Load<Texture2D>("Towns/" + n + "_e"), nm = Resources.Load<Texture2D>("Towns/" + n + "_n");
            if (t == null) return Prim.Mat(new Color(0.66f, 0.64f, 0.6f), 0f, 0f, 0.2f);
            t.anisoLevel = 8;
            bool win = n == "bwin", metal = n == "bw6" || n == "bw7";
            Material m = Prim.MatTex(t, Color.white, e != null ? 1.5f : 0f, metal ? 0.25f : 0f, win ? 0.88f : metal ? 0.42f : n == "bpal" ? 0.35f : 0.16f, e);
            if (nm != null && m.HasProperty("_BumpMap"))
            {
                nm.anisoLevel = 8;
                m.SetTexture("_BumpMap", nm);
                m.EnableKeyword("_NORMALMAP");
            }
            return m;
        }

        static Material Asphalt(Color c, float bright)
        {
            // 1m ごとの UV に、実写のアスファルトの粒（詳細マップ）を重ねる
            Material m = Prim.MatTex(MeshGen.ConcreteTexture(77, Color.white * 0.62f), c, 0f, 0f, 0.24f);
            m.mainTextureScale = Vector2.one * 0.055f;
            RealHighwayBuilder.AsphaltDetail(m, "asphalt_st", 0.5f, 0.5f, bright);
            m.SetTextureScale("_DetailAlbedoMap", Vector2.one * 0.5f);
            return m;
        }

        static Material MakeMat(string n)
        {
            switch (n)
            {
                case "road": return Asphalt(new Color(0.72f, 0.72f, 0.74f), 1f);
                case "ramp": return Asphalt(new Color(0.76f, 0.76f, 0.78f), 1f);
                case "yard": return Asphalt(new Color(0.86f, 0.86f, 0.86f), 1f);
                case "lot": return Asphalt(new Color(1.02f, 1.0f, 0.96f), 1f);
                case "walk": return Tiled(MeshGen.ConcreteTexture(21, new Color(0.46f, 0.45f, 0.43f)), Color.white, 4f, 0.2f);
                case "curb": return Prim.Mat(new Color(0.52f, 0.52f, 0.5f), 0f, 0f, 0.2f);
                case "white": return Prim.Mat(new Color(0.86f, 0.86f, 0.83f), 0.03f, 0f, 0.35f);
                case "yellow": return Prim.Mat(new Color(0.88f, 0.62f, 0.12f), 0.03f, 0f, 0.35f);
                case "grass": return Tiled((Texture2D)ShutoMats.Grass().mainTexture, new Color(1.35f, 1.5f, 1.15f), 22f, 0.08f);
                case "far":
                {
                    Material f = Tiled((Texture2D)ShutoMats.Grass().mainTexture, new Color(0.9f, 0.95f, 0.85f), 1f, 0.05f);
                    f.mainTextureScale = Vector2.one * 220f;
                    return f;
                }
                case "bank": return Tiled((Texture2D)ShutoMats.Grass().mainTexture, new Color(1.25f, 1.5f, 1.1f), 14f, 0.08f);
                case "soil": return Tiled(MeshGen.ConcreteTexture(33, new Color(0.42f, 0.33f, 0.22f)), Color.white, 9f, 0.05f);
                case "water": return Prim.Mat(new Color(0.10f, 0.17f, 0.18f), 0f, 0.1f, 0.92f);
                case "concrete": return Tiled(MeshGen.ConcreteTexture(9, new Color(0.56f, 0.56f, 0.54f)), Color.white, 6f, 0.15f);
                case "rail": return Prim.Mat(new Color(0.82f, 0.83f, 0.82f), 0f, 0.3f, 0.5f);
                case "soundwall": return Prim.Mat(new Color(0.62f, 0.66f, 0.66f), 0f, 0.2f, 0.4f);
                case "steel": return Prim.Mat(new Color(0.4f, 0.42f, 0.44f), 0f, 0.6f, 0.45f);
                case "eave": return Prim.Mat(new Color(0.55f, 0.53f, 0.5f), 0f, 0f, 0.2f);
                case "shed": return Prim.Mat(new Color(0.6f, 0.62f, 0.6f), 0f, 0.2f, 0.35f);
                case "roof_white": return Roof(new Color(0.78f, 0.78f, 0.76f));
                case "roof_gray": return Roof(new Color(0.48f, 0.49f, 0.5f));
                case "roof_dark": return Roof(new Color(0.2f, 0.21f, 0.23f));
                case "roof_blue": return Roof(new Color(0.12f, 0.32f, 0.55f));
                case "roof_brown": return Roof(new Color(0.4f, 0.28f, 0.22f));
                case "roof_red": return Roof(new Color(0.55f, 0.18f, 0.15f));
                case "roof_green": return Roof(new Color(0.2f, 0.4f, 0.31f));
                case "tile_gray": return Roof(new Color(0.34f, 0.35f, 0.37f));
                case "tile_dark": return Roof(new Color(0.17f, 0.18f, 0.2f));
                case "tile_blue": return Roof(new Color(0.16f, 0.27f, 0.42f));
                case "tile_brown": return Roof(new Color(0.36f, 0.24f, 0.18f));
                case "tile_red": return Roof(new Color(0.46f, 0.2f, 0.15f));
            }
            if (n.StartsWith("bw") || n == "bpal" || n == "batlas") return Bld(n);
            if (n.StartsWith("house") || n.StartsWith("ware")) return Wall(n, n[0] == 'w' ? 0.35f : 0.18f);
            if (n.StartsWith("rc"))
            {
                Material[] f = ShutoMats.Buildings().facade;
                return f[(n[2] - '0') * 2 % f.Length];
            }
            return Prim.Mat(new Color(0.6f, 0.6f, 0.6f), 0f, 0f, 0.2f);
        }

        static Texture2D roofTex;
        /// <summary>折板屋根・瓦の筋（横 0.6m ごと）。</summary>
        static Material Roof(Color c)
        {
            if (roofTex == null)
            {
                const int w = 64;
                roofTex = new Texture2D(w, w, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
                Color[] px = new Color[w * w];
                System.Random r = new System.Random(5);
                for (int y = 0; y < w; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float k = (x % 16) < 4 ? 0.8f : (x % 16) < 6 ? 1f : 0.92f;
                        if (y % 32 < 1) k *= 0.88f;
                        k += ((float)r.NextDouble() - 0.5f) * 0.04f;
                        px[y * w + x] = new Color(k, k, k, 1f);
                    }
                roofTex.SetPixels(px);
                roofTex.Apply(true);
            }
            Material m = Prim.MatTex(roofTex, c, 0f, 0.1f, 0.35f);
            m.mainTextureScale = Vector2.one / 2.4f;
            return m;
        }

        // =====================================================================
        // 信号・小物・看板
        // =====================================================================
        static TrafficSignal[] Signals(Transform root, Data d)
        {
            TrafficSignal[] list = new TrafficSignal[d.signals.Length];
            for (int i = 0; i < list.Length; i++)
            {
                Sig s = d.signals[i];
                GameObject go = new GameObject("Signal_" + i);
                go.transform.SetParent(root, false);
                TrafficSignal sig = go.AddComponent<TrafficSignal>();
                sig.offset = i * 9f;
                sig.split = s.split;
                list[i] = sig;
                foreach (Arm a in s.arms)
                {
                    Vector3 fwd = new Vector3(-a.dx, 0f, -a.dz).normalized;   // 入ってくる車の向き
                    Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                    Vector3 p = new Vector3(s.x, s.y + 0.14f, s.z) + fwd * (a.oh + 1.6f) - right * (a.h + 1.3f);
                    sig.AddHead(a.axis, p, fwd, a.h + 1.3f - Mathf.Min(a.h * 0.55f, 3.6f));
                }
            }
            return list;
        }

        static void Props(Transform root, Data d)
        {
            LampGlow.Builder glow = new LampGlow.Builder();
            Color warm = new Color(1f, 0.87f, 0.66f);
            TownLamps lights = root.gameObject.AddComponent<TownLamps>();
            Dictionary<Vector2Int, Transform> cells = new Dictionary<Vector2Int, Transform>();
            Func<Vector3, Transform> cell = p =>
            {
                Vector2Int k = new Vector2Int(Mathf.FloorToInt(p.x / 120f), Mathf.FloorToInt(p.z / 120f));
                Transform t;
                if (cells.TryGetValue(k, out t)) return t;
                GameObject go = new GameObject("Props");
                go.transform.SetParent(root, false);
                t = SideStreetCuller.Group(go.transform, new Vector3(k.x * 120f + 60f, 0f, k.y * 120f + 60f), 85f);
                cells[k] = t;
                return t;
            };
            for (int i = 0; i + 2 < d.lamps.Length; i += 3)
            {
                Vector3 p = new Vector3(d.lamps[i], d.lampY != null && d.lampY.Length > i / 3 ? d.lampY[i / 3] : 0.14f, d.lamps[i + 1]);
                Quaternion rot = Quaternion.Euler(0f, d.lamps[i + 2], 0f);
                if (CityKit.Ready) CityKit.Place("KitStreetLamp", cell(p), p, rot, Vector3.one);
                glow.Add(p + rot * new Vector3(-1.5f, 7.45f, 0f), warm, 0.6f);
                lights.Add(p + rot * new Vector3(-1.6f, 7.3f, 0f));
            }
            // 本線の照明柱（中央分離帯の上、左右に腕）
            for (int i = 0; d.highLamps != null && i + 3 < d.highLamps.Length; i += 4)
            {
                Vector3 p = new Vector3(d.highLamps[i], d.highLamps[i + 2], d.highLamps[i + 1]);
                Quaternion rot = Quaternion.Euler(0f, d.highLamps[i + 3], 0f);
                if (CityKit.Ready) CityKit.Place("KitLampDouble", cell(p), p, rot, Vector3.one);
                for (int k = -1; k <= 1; k += 2) glow.Add(p + rot * new Vector3(3.6f * k, 10.8f, 0f), warm, 0.8f);
                lights.Add(p + rot * new Vector3(-3.4f, 10.7f, 0f));
            }
            glow.Build(root);
            System.Random rng = new System.Random(8);
            for (int i = 0; i + 1 < d.trees.Length && CityKit.Ready; i += 2)
            {
                Vector3 p = new Vector3(d.trees[i], d.treeY != null && d.treeY.Length > i / 2 ? d.treeY[i / 2] : 0f, d.trees[i + 1]);
                CityKit.Place("KitTree", cell(p), p, Quaternion.Euler(0f, rng.Next(360), 0f), Vector3.one * (0.9f + 0.25f * rng.Next(3)));
            }
            Material wire = Prim.Mat(new Color(0.04f, 0.04f, 0.045f), 0f, 0.1f, 0.4f);
            foreach (PoleRun r in d.poles)
            {
                if (!CityKit.Ready) break;
                List<Vector3> v = new List<Vector3>();
                List<int> tri = new List<int>();
                Vector3 prev = Vector3.zero;
                Transform t = cell(new Vector3(r.pts[0], 0f, r.pts[1]));
                for (int i = 0; i + 2 < r.pts.Length; i += 3)
                {
                    Vector3 p = new Vector3(r.pts[i], r.ys != null && r.ys.Length > i / 3 ? r.ys[i / 3] : 0f, r.pts[i + 1]);
                    Quaternion rot = Quaternion.Euler(0f, r.pts[i + 2], 0f);
                    CityKit.Place("KitDenchu", cell(p), p, rot, Vector3.one);
                    if (i > 0) CityKit.Wires(t, prev, p, rot * Vector3.right, wire, v, tri);
                    prev = p;
                }
                if (v.Count == 0) continue;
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
            // 停めてある車・トラック
            Color[] colors =
            {
                new Color(0.82f, 0.82f, 0.82f), new Color(0.06f, 0.06f, 0.07f), new Color(0.4f, 0.42f, 0.45f),
                new Color(0.1f, 0.16f, 0.35f), new Color(0.45f, 0.06f, 0.06f), new Color(0.12f, 0.3f, 0.2f),
            };
            if (d.cars != null)
                foreach (CarData c in d.cars)
                {
                    Vector3 p = new Vector3(c.x, c.y + 0.01f, c.z);
                    TrafficCarFactory.Body body = TrafficCarFactory.BuildBody(cell(p), "Parked", colors[c.color % colors.Length], c.model, false);
                    body.go.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, c.yaw, 0f));
                    SideStreets.LightsOff(body.go);
                }
        }

        static void Signs(Transform root, Data d)
        {
            Material steel = Prim.Mat(new Color(0.5f, 0.52f, 0.54f), 0f, 0.6f, 0.45f);
            Material blue = Prim.Mat(new Color(0.02f, 0.14f, 0.42f), 0.35f, 0f, 0.3f), green = Prim.Mat(new Color(0f, 0.32f, 0.16f), 0.35f, 0f, 0.3f);
            if (d.signs != null)
                foreach (SignData s in d.signs)
                {
                    Quaternion rot = Quaternion.Euler(0f, s.yaw, 0f);
                    Vector3 p = new Vector3(s.x, s.y, s.z);
                    float[] sizes = new float[s.lines.Length];
                    for (int i = 0; i < sizes.Length; i++) sizes[i] = s.size;
                    Vector3 c = p + Vector3.up * (s.bottom + s.h * 0.5f);
                    if (s.kind != "wall")
                    {
                        // 歩道の柱から車道の上へ腕を伸ばす（板は柱の右）
                        Prim.Box("SignPost", root, p + Vector3.up * ((s.bottom + s.h) * 0.5f), rot, new Vector3(0.22f, s.bottom + s.h, 0.22f), steel);
                        Prim.Box("SignArm", root, c + rot * new Vector3((s.w * 0.5f + 0.6f) * 0.5f, 0f, 0.12f), rot, new Vector3(s.w * 0.5f + 0.6f, 0.16f, 0.12f), steel);
                        c += rot * new Vector3(s.w * 0.5f + 0.5f, 0f, 0f);
                    }
                    RealHighwayBuilder.Board(root, c, rot, s.w, s.h, s.kind == "green" ? green : blue, s.lines, sizes);
                }
            if (d.tolls != null)
                foreach (TollData t in d.tolls)
                {
                    Vector3 f = Quaternion.Euler(0f, t.yaw, 0f) * Vector3.forward, p = new Vector3(t.x, 0f, t.z);
                    GameObject go = new GameObject("Toll");
                    go.transform.SetParent(root, false);
                    RealHighwayBuilder.Tollgate(go.transform, new RoadPath(new[] { p - f * 20f, p, p + f * 20f }, 3f), 20f, t.name, steel, green, true);
                    foreach (TollBar bar in go.GetComponentsInChildren<TollBar>())
                    {
                        bar.transform.rotation *= Quaternion.Euler(0f, 0f, 82f);   // 開いたまま（料金は高速の側で精算ずみ）
                        bar.enabled = false;
                    }
                }
            // 納品場所（緑の枠）
            if (d.goal != null && d.goal.Length >= 3)
            {
                Quaternion rot = Quaternion.Euler(0f, d.goal[2], 0f);
                Vector3 p = new Vector3(d.goal[0], (d.goal.Length > 3 ? d.goal[3] : 0f) + 0.03f, d.goal[1]), f = rot * Vector3.forward, r = rot * Vector3.right;
                Material zm = Prim.Mat(new Color(0.1f, 1f, 0.4f), 2.5f);
                for (int i = -1; i <= 1; i += 2)
                {
                    Prim.Box("ZoneLine", root, p + r * (4f * i), rot, new Vector3(0.25f, 0.04f, 18f), zm);
                    Prim.Box("ZoneLine", root, p + f * (9f * i), rot, new Vector3(8f, 0.04f, 0.25f), zm);
                }
                GameObject zone = new GameObject("DeliveryZone");
                zone.transform.SetParent(root, false);
                zone.transform.SetPositionAndRotation(p + Vector3.up * 1.5f, rot);
                BoxCollider bc = zone.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.size = new Vector3(8f, 3f, 18f);
                zone.AddComponent<DeliveryZone>();
            }
        }

        // =====================================================================
        // 道筋と一般車
        // =====================================================================
        static void Course(Town town, Data d, Vector3[] route, TrafficSignal[] signals)
        {
            CourseInfo info = town.info;
            info.route = route;
            info.routeSpeed = d.routeSpeed;
            info.routeDist = new float[route.Length];
            for (int i = 1; i < route.Length; i++) info.routeDist[i] = info.routeDist[i - 1] + Vector3.Distance(route[i - 1], route[i]);
            int n = d.stops != null ? d.stops.Length : 0;
            info.routeStopIndex = new int[n];
            info.routeStopSignal = new TrafficSignal[n];
            info.routeStopAxis = new int[n];
            for (int i = 0; i < n; i++)
            {
                info.routeStopIndex[i] = d.stops[i].i;
                info.routeStopSignal[i] = signals[d.stops[i].sig];
                info.routeStopAxis[i] = d.stops[i].axis;
            }
            foreach (CueData c in d.cues)
            {
                NaviIcon icon;
                if (!Enum.TryParse(c.icon, out icon)) icon = NaviIcon.Straight;
                info.cues.Add(new NaviCue(Mathf.Clamp(c.i, 0, route.Length - 1), c.text, icon));
            }
            Vector3 f = route[2] - route[0];
            f.y = 0f;
            info.startPosition = route[0] + Vector3.up * 0.15f;
            info.startRotation = Quaternion.LookRotation(f.normalized);
            info.goalPosition = route[route.Length - 1];
        }

        static void Traffic(Transform root, CourseInfo info, Data d, TrafficSignal[] signals)
        {
            Transform t = new GameObject("TownTraffic").transform;
            t.SetParent(root, false);
            TrafficSpawner spawner = TrafficSpawner.Create(t, info, TrafficCatalog.Profile(), 911);
            spawner.hiddenMinDistance = 45f;
            spawner.visibleMinDistance = 230f;
            spawner.spawnSpacing = 24f;
            foreach (StreamData s in d.streams)
            {
                Vector3[] p = new Vector3[s.pts.Length / 2];
                for (int i = 0; i < p.Length; i++) p[i] = new Vector3(s.pts[i * 2], s.ys != null && s.ys.Length > i ? s.ys[i] : 0f, s.pts[i * 2 + 1]);
                int n = s.stops != null ? s.stops.Length : 0;
                TrafficSpawner.Stream st = new TrafficSpawner.Stream
                {
                    route = new PolylineRoute(p), laneSpeed = new[] { s.speed }, speedJitter = 2f, count = s.count, windowed = false,
                    stopDist = new float[n], stopSignal = new TrafficSignal[n], stopAxis = new int[n],
                };
                for (int i = 0; i < n; i++)
                {
                    st.stopDist[i] = s.stops[i].d;
                    st.stopSignal[i] = signals[s.stops[i].sig];
                    st.stopAxis[i] = s.stops[i].axis;
                }
                spawner.AddStream(st);
            }
            spawner.BuildPool(t, info, "Town_");
        }
    }

    /// <summary>下道の街灯の光：トラックに近い柱だけに、少ない数のライトを付けかえる（夜だけ）。</summary>
    public class TownLamps : MonoBehaviour
    {
        const int Count = 18;
        readonly List<Vector3> pos = new List<Vector3>();
        readonly List<Light> pool = new List<Light>();
        readonly List<KeyValuePair<float, int>> near = new List<KeyValuePair<float, int>>();
        float next;

        public void Add(Vector3 p) { pos.Add(p); }

        void Start()
        {
            for (int i = 0; i < Count; i++)
            {
                GameObject go = new GameObject("TownLampLight");
                go.transform.SetParent(transform, false);
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Light l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.spotAngle = 140f;
                l.innerSpotAngle = 60f;
                l.range = 34f;
                l.intensity = 210f;
                l.shadows = LightShadows.None;
                go.SetActive(false);
                pool.Add(l);
            }
        }

        void Update()
        {
            if (Time.time < next || TrafficCar.Player == null) return;
            next = Time.time + 0.2f;
            near.Clear();
            Vector3 p = TrafficCar.Player.position, f = TrafficCar.Player.transform.forward;
            if (HighwayStreamer.LampsOn)
                for (int i = 0; i < pos.Count; i++)
                {
                    Vector3 d = pos[i] - p;
                    float dist = d.magnitude;
                    if (dist < 220f) near.Add(new KeyValuePair<float, int>(dist - Mathf.Clamp(Vector3.Dot(d, f), -40f, 120f) * 0.6f, i));
                }
            near.Sort((a, b) => a.Key.CompareTo(b.Key));
            for (int k = 0; k < pool.Count; k++)
            {
                bool on = k < near.Count;
                if (on)
                {
                    pool[k].transform.position = pos[near[k].Value];
                    pool[k].color = StreetLight.TintLight(new Color(1f, 0.87f, 0.66f));
                }
                if (pool[k].gameObject.activeSelf != on) pool[k].gameObject.SetActive(on);
            }
        }
    }
}
