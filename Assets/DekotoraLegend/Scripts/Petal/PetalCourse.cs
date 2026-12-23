using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 花吹雪走行のコース。祭りの後の夜、川沿いの桜並木を、祭り会場から神社の大鳥居（ゴール）まで走る 1 本道。車は通行止め。
    ///   1. 祭り会場を出発（西の岸。やぐらと、片付け途中の屋台）
    ///   2. 川に沿った、大きくゆるいカーブ
    ///   3. 赤い橋で東の岸へ渡る
    ///   4. 川が細かくうねる、カーブの多い並木
    ///   5. 花道（いちばん速さの乗る、まっすぐな道）→ 大鳥居をくぐってゴール。奥に社と大桜
    /// 道は RoadPath（Path）1 本で、起点からの距離 s と横のずれ（右がプラス）で場所を表す。
    /// </summary>
    public class PetalCourse
    {
        // ---- 道の形 ----
        public const float RoadHalf = 6f;
        const float BankOffset = 46f;           // 川の中心から道の中心まで
        const float CrossFrom = 620f, CrossTo = 880f;    // 川を渡る区間（z）
        const float AvenueLength = 135f;        // ゴールの手前の花道の長さ
        const float GoalZ = 1840f, EndZ = 2000f;         // 大鳥居・道の終わり（あいだで止まる）
        const float GroundFrom = -300f, GroundTo = 2350f;
        const float FenceAt = 7.3f;             // 道の中心から柵まで
        const float TreeAt = 9.4f, TreeSpacing = 9f;
        const float WaterY = -3.4f;

        // ---- 飾り ----
        const float LanternSpacing = 3f, LanternHeight = 3.7f;
        const float CrossEvery = 52f, CrossHeight = 10f;   // 道をまたぐ提灯の列
        const float LampEvery = 30f;

        public RoadPath Path { get; private set; }
        public CourseInfo Info { get; private set; }
        public Material Road { get; private set; }

        Transform root;
        readonly System.Random rng = new System.Random(403);

        float Rnd(float a, float b) { return a + (b - a) * (float)rng.NextDouble(); }

        public static PetalCourse Build(Transform parent)
        {
            PetalCourse c = new PetalCourse();
            c.root = new GameObject("PetalCourse").transform;
            c.root.SetParent(parent, false);
            c.MakePath();
            c.Ground();
            PetalCarpet.Build(c.root, c.Path);
            c.Bridges();
            c.Trees();
            c.Lanterns();
            c.Festival();
            c.Goal();
            c.Houses();
            c.MakeInfo();
            return c;
        }

        // =====================================================================
        // 道筋
        // =====================================================================
        static float Smooth(float a, float b, float x) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x)); }

        /// <summary>川の中心の x。出発とゴールのあたりはまっすぐ、後半（東の岸）ほど細かくうねる。</summary>
        static float RiverX(float z)
        {
            float bend = Smooth(120f, 320f, z) * (1f - Smooth(1560f, 1760f, z));
            float u = Mathf.PI * 2f * (z - 120f);
            return bend * (22f * Mathf.Sin(u / 560f) + (5f + 7f * Smooth(820f, 960f, z)) * Mathf.Sin(u / 250f + 0.6f));
        }

        /// <summary>道の中心。西の岸を進み、橋で東の岸へ渡る。</summary>
        static Vector3 RoadAt(float z)
        {
            return new Vector3(RiverX(z) + Mathf.Lerp(-BankOffset, BankOffset, Smooth(CrossFrom, CrossTo, z)), 0f, z);
        }

        void MakePath()
        {
            List<Vector3> p = new List<Vector3>();
            for (float z = 0f; z <= EndZ + 0.1f; z += 10f) p.Add(RoadAt(z));
            Path = new RoadPath(p, 3f);
            GoalS = Path.SAtZ(GoalZ);
        }

        /// <summary>ゴール（大鳥居）までの距離 s。</summary>
        public float GoalS { get; private set; }
        /// <summary>花道の始まり。</summary>
        public float AvenueS { get { return GoalS - AvenueLength; } }
        /// <summary>大鳥居をくぐったか。</summary>
        public bool Passed(Vector3 p) { return p.z > GoalZ; }
        /// <summary>ゴールまでの残り（m）。</summary>
        public float Remain(Vector3 p) { return Mathf.Max(0f, GoalS - Path.SAtZ(p.z)); }
        /// <summary>川と反対の側（-1 左・1 右）。町並みや屋台はこちら側。</summary>
        static int Outer(Vector3 p) { return p.x < RiverX(p.z) ? -1 : 1; }

        /// <summary>川（土手の斜面も）の上か。margin は余裕。</summary>
        static bool OverRiver(Vector3 p, float margin = 0f) { return Mathf.Abs(p.x - RiverX(p.z)) < 28f + margin; }

        // =====================================================================
        // 地面・川・道
        // =====================================================================
        void Ground()
        {
            Texture2D em, nrm;
            Texture2D tex = BakedTextures.Road("town_plain", out em, out nrm);
            Road = MeshGen.ApplyRoadSurface(Prim.MatTex(tex, Color.white, 1f, 0f, 0.22f, em), nrm);
            RealHighwayBuilder.AsphaltDetail(Road, "asphalt_st", 2.8f, 5.7f, 1.5f);
            MeshGen.Strip("PetalRoad", root, Path, 0f, Path.Length, -RoadHalf, RoadHalf, -RoadHalf, RoadHalf, 0f, 20f, Road, true);
            Material earth = Prim.MatTex(MeshGen.ConcreteTexture(33, new Color(0.24f, 0.2f, 0.17f)), Color.white, 0f, 0f, 0.1f);
            foreach (Vector2 seg in Segments(14f))   // 路肩の土（橋と、そのたもとには敷かない）
            {
                if (OverRiver(Path.Point((seg.x + seg.y) * 0.5f, 0f), 14f)) continue;
                MeshGen.Strip("Verge", root, Path, seg.x, seg.y, -12f, -RoadHalf, -12f, -RoadHalf, -0.02f, 6f, earth, true);
                MeshGen.Strip("Verge", root, Path, seg.x, seg.y, RoadHalf, 12f, RoadHalf, 12f, -0.02f, 6f, earth, true);
            }
            NaviMap.AddRoad(Path.points.ToArray(), RoadHalf * 2f);

            // 岸（平ら → 石積みの斜面 → 川底）。川に沿った格子なので、カーブでも重ならない
            Material grass = Prim.Mat(new Color(0.1f, 0.15f, 0.09f), 0f, 0f, 0.1f);
            Material stone = Prim.MatTex(MeshGen.ConcreteTexture(34, new Color(0.26f, 0.26f, 0.27f)), Color.white, 0f, 0f, 0.2f);
            Material water = Prim.Mat(new Color(0.02f, 0.035f, 0.06f), 0f, 0.1f, 0.93f);
            const float flat = -0.05f;
            Lattice("Bank", grass, -330f, flat, -28f, flat, 6, true);
            Lattice("Bank", grass, 28f, flat, 330f, flat, 6, true);
            Lattice("Revetment", stone, -28f, flat, -20f, -4.6f, 1, true);
            Lattice("Revetment", stone, 20f, -4.6f, 28f, flat, 1, true);
            Lattice("River", water, -22.5f, WaterY, 22.5f, WaterY, 2, false);

            // 柵（ぶつかると損傷する。橋の上は赤い欄干）
            Material wood = Prim.Mat(new Color(0.23f, 0.14f, 0.09f), 0f, 0f, 0.25f);
            Material red = Prim.Mat(new Color(0.72f, 0.09f, 0.06f), 0.12f, 0f, 0.45f);
            Vector2[] rail = { new Vector2(-0.1f, 0f), new Vector2(-0.1f, 0.95f), new Vector2(0.1f, 0.95f), new Vector2(0.1f, 0f) };
            foreach (Vector2 seg in Segments())
            {
                bool bridge = OverRiver(Path.Point((seg.x + seg.y) * 0.5f, 0f));
                for (int side = -1; side <= 1; side += 2)
                    MeshGen.Extrude("PetalFence", root, Path, seg.x, seg.y, side * FenceAt, side * FenceAt, rail, bridge ? red : wood, true, true);
            }
        }

        /// <summary>道を、岸と橋の区間に分ける（x から y まで）。margin は橋の区間を広げる幅。</summary>
        List<Vector2> Segments(float margin = 0f)
        {
            List<Vector2> list = new List<Vector2>();
            float from = 0f;
            bool over = OverRiver(Path.Point(0f, 0f), margin);
            for (float s = 2f; s < Path.Length; s += 2f)
            {
                bool o = OverRiver(Path.Point(s, 0f), margin);
                if (o == over) continue;
                list.Add(new Vector2(from, s));
                from = s;
                over = o;
            }
            list.Add(new Vector2(from, Path.Length));
            return list;
        }

        /// <summary>川の中心から横へ x0〜x1 の、川に沿った長い面。</summary>
        void Lattice(string name, Material mat, float x0, float y0, float x1, float y1, int cols, bool collider)
        {
            const float from = GroundFrom, to = GroundTo, step = 10f;
            int rows = Mathf.CeilToInt((to - from) / step);
            List<Vector3> v = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<int> t = new List<int>();
            for (int r = 0; r <= rows; r++)
            {
                float z = from + r * step;
                for (int c = 0; c <= cols; c++)
                {
                    float k = (float)c / cols, x = Mathf.Lerp(x0, x1, k);
                    v.Add(new Vector3(RiverX(z) + x, Mathf.Lerp(y0, y1, k), z));
                    uv.Add(new Vector2(x / 5f, z / 5f));
                }
            }
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    int a = r * (cols + 1) + c, b = a + cols + 1;
                    t.Add(a); t.Add(b); t.Add(a + 1);
                    t.Add(a + 1); t.Add(b); t.Add(b + 1);
                }
            Mesh m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = m;
        }

        /// <summary>橋の桁と橋脚、赤い親柱。</summary>
        void Bridges()
        {
            Material red = Prim.Mat(new Color(0.72f, 0.09f, 0.06f), 0.12f, 0f, 0.45f);
            Material stone = Prim.Mat(new Color(0.3f, 0.3f, 0.32f));
            Material gold = Prim.Mat(new Color(0.9f, 0.65f, 0.2f), 0.3f, 0.8f, 0.7f);
            Vector2[] deck =
            {
                new Vector2(-7.6f, -0.9f), new Vector2(-7.6f, -0.03f), new Vector2(7.6f, -0.03f), new Vector2(7.6f, -0.9f), new Vector2(-7.6f, -0.9f),
            };
            foreach (Vector2 seg in Segments())
            {
                if (!OverRiver(Path.Point((seg.x + seg.y) * 0.5f, 0f))) continue;
                MeshGen.Extrude("BridgeDeck", root, Path, seg.x - 1f, seg.y + 1f, 0f, 0f, deck, red, true, false);
                for (float s = seg.x + 10f; s < seg.y - 6f; s += 14f)
                    Prim.Box("BridgePier", root, Path.Point(s, 0f, -3f), Path.Rotation(s), new Vector3(12f, 4.4f, 1.2f), stone);
                foreach (float s in new[] { seg.x, seg.y })
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Prim.Box("BridgePost", root, Path.Point(s, side * (FenceAt + 0.1f), 0.8f), Path.Rotation(s), new Vector3(0.5f, 1.7f, 0.5f), red);
                        Prim.Sphere("BridgeCap", root, Path.Point(s, side * (FenceAt + 0.1f), 1.85f), 0.55f, gold);
                    }
            }
        }

        // =====================================================================
        // 桜
        // =====================================================================
        void Trees()
        {
            Material bark = Prim.Mat(new Color(0.13f, 0.09f, 0.08f), 0f, 0f, 0.15f);
            Material[] bloom =
            {
                PetalMesh.DoubleSided(new Color(1f, 0.42f, 0.6f), 0.26f),
                PetalMesh.DoubleSided(new Color(1f, 0.62f, 0.75f), 0.3f),
            };
            const float chunk = 72f;   // この長さごとに 1 つのメッシュにまとめる
            for (float s0 = 0f; s0 < Path.Length - 1f; s0 += chunk)
            {
                PetalMesh wood = new PetalMesh();
                PetalMesh[] flower = { new PetalMesh(), new PetalMesh() };
                for (float s = s0; s < Mathf.Min(s0 + chunk, GoalS - 6f); s += TreeSpacing)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 at = Path.Point(s + Rnd(-1.2f, 1.2f) + (side > 0 ? TreeSpacing * 0.5f : 0f), side * (TreeAt + Rnd(0f, 0.8f)));
                        if (OverRiver(at, 1.5f)) continue;
                        Tree(wood, flower, at, s, side);
                    }
                if (wood.Empty) continue;
                wood.Build("SakuraWood", root, bark, true);
                for (int i = 0; i < 2; i++) flower[i].Build("SakuraBloom", root, bloom[i]);
            }
        }

        /// <summary>桜 1 本。道の側へ枝を張り出し、花のかたまりのまわりに花びらを散らす。</summary>
        void Tree(PetalMesh wood, PetalMesh[] flower, Vector3 at, float s, int side)
        {
            Vector3 pos, tan, right;
            Path.Sample(s, out pos, out tan, out right);
            Vector3 toRoad = right * -side;
            float h = Rnd(3.1f, 3.9f);
            Vector3 fork = at + Vector3.up * h + toRoad * Rnd(-0.2f, 0.4f) + tan * Rnd(-0.4f, 0.4f);
            wood.Tube(at - Vector3.up * 0.3f, fork, 0.34f, 0.22f, 7);
            for (int i = 0; i < 5; i++)
            {
                // 1 本目は道の上へ高く張り出す（並木のトンネルになる）
                Vector3 dir = i == 0 ? toRoad * 4.2f + Vector3.up * 5.2f
                    : Quaternion.AngleAxis(i * 90f + Rnd(-25f, 25f), Vector3.up) * tan * Rnd(2.1f, 3.1f) + Vector3.up * Rnd(2f, 3.8f);
                Vector3 c = fork + dir;
                wood.Tube(fork, c, 0.17f, 0.05f, 5);
                float r = Rnd(1.6f, 2.2f);
                PetalMesh f = flower[rng.Next(2)];
                f.Blob(c, new Vector3(r, r * 0.68f, r), 9, 6, 0.2f, rng);
                for (int k = 0; k < 40; k++)
                {
                    Vector3 d = new Vector3(Rnd(-1f, 1f), Rnd(-0.8f, 1f), Rnd(-1f, 1f)).normalized;
                    flower[k % 2].Petal(c + Vector3.Scale(d, new Vector3(r, r * 0.7f, r)) * Rnd(0.95f, 1.2f),
                        Quaternion.LookRotation(Vector3.Cross(d, Vector3.up) + d * 0.2f, d) * Quaternion.Euler(Rnd(-40f, 40f), Rnd(0f, 360f), 0f), Rnd(0.32f, 0.55f));
                }
            }
        }

        // =====================================================================
        // 提灯・屋台
        // =====================================================================
        void Lanterns()
        {
            Material red = Prim.Mat(new Color(1f, 0.13f, 0.06f), 1.6f, 0f, 0.3f);
            Material cream = Prim.Mat(new Color(1f, 0.66f, 0.32f), 1.2f, 0f, 0.3f);
            Material dark = Prim.Mat(new Color(0.05f, 0.05f, 0.06f));
            const float chunk = 72f;
            int n = 0;
            for (float s0 = 0f; s0 < Path.Length - 1f; s0 += chunk)
            {
                PetalMesh[] paper = { new PetalMesh(), new PetalMesh() };
                PetalMesh line = new PetalMesh();
                float end = Mathf.Min(s0 + chunk, Path.Length);
                for (int side = -1; side <= 1; side += 2)
                    for (float s = s0; s < end; s += LanternSpacing, n++)
                    {
                        // 柱（9m ごと）のあいだで、少したるむ
                        Vector3 a = Path.Point(s, side * (FenceAt + 0.35f), Sag(s)), b = Path.Point(Mathf.Min(s + LanternSpacing, Path.Length), side * (FenceAt + 0.35f), Sag(s + LanternSpacing));
                        line.Tube(a, b, 0.02f, 0.02f, 3);
                        Lantern(paper[n % 2], line, a, 0.24f);
                        if (Mathf.RoundToInt(s / LanternSpacing) % 3 == 0)
                            line.Tube(Path.Point(s, side * (FenceAt + 0.35f)), Path.Point(s, side * (FenceAt + 0.35f), LanternHeight + 0.2f), 0.06f, 0.05f, 5);
                    }
                line.Build("LanternLine", root, dark);
                for (int i = 0; i < 2; i++) paper[i].Build("Lanterns", root, i == 0 ? red : cream);
            }
            // 道をまたぐ列
            PetalMesh[] cross = { new PetalMesh(), new PetalMesh() };
            PetalMesh wire = new PetalMesh();
            for (float s = CrossEvery * 0.5f; s < GoalS - 20f; s += CrossEvery)
            {
                for (int side = -1; side <= 1; side += 2)
                    wire.Tube(Path.Point(s, side * (FenceAt + 0.5f)), Path.Point(s, side * (FenceAt + 0.5f), CrossHeight + 0.3f), 0.1f, 0.08f, 6);
                Vector3 last = Path.Point(s, -FenceAt - 0.5f, CrossHeight);
                for (int i = 1; i <= 8; i++)
                {
                    float k = i / 8f;
                    Vector3 p = Path.Point(s, Mathf.Lerp(-FenceAt - 0.5f, FenceAt + 0.5f, k), CrossHeight - 0.7f * Mathf.Sin(k * Mathf.PI));
                    wire.Tube(last, p, 0.025f, 0.025f, 3);
                    if (i < 8) Lantern(cross[i % 2], wire, p, 0.36f);
                    last = p;
                }
            }
            wire.Build("CrossWire", root, dark);
            cross[0].Build("CrossLanterns", root, red);
            cross[1].Build("CrossLanterns", root, cream);

            // 提灯の明かり（道を照らすライト）
            int k2 = 0;
            for (float s = 8f; s < Path.Length - 8f; s += LampEvery)
                Lamp(Path.Point(s, (k2++ % 2 == 0 ? -1f : 1f) * 4.5f, 5.6f), new Color(1f, 0.68f, 0.42f), 20f, 110f);
        }

        static float Sag(float s)
        {
            float k = Mathf.Repeat(s / LanternSpacing, 3f) / 3f;
            return LanternHeight - 0.35f * Mathf.Sin(k * Mathf.PI);
        }

        void Lantern(PetalMesh paper, PetalMesh dark, Vector3 top, float r)
        {
            Vector3 c = top - Vector3.up * (r * 1.5f);
            paper.Blob(c, new Vector3(r, r * 1.25f, r), 8, 6, 0f, rng);
            dark.Tube(c + Vector3.up * r * 1.05f, c + Vector3.up * r * 1.4f, r * 0.55f, r * 0.55f, 6);
            dark.Tube(c - Vector3.up * r * 1.4f, c - Vector3.up * r * 1.05f, r * 0.55f, r * 0.55f, 6);
        }

        void Lamp(Vector3 at, Color c, float range, float intensity)
        {
            GameObject go = new GameObject("LanternLight");
            go.transform.SetParent(root, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 145f;
            l.innerSpotAngle = 70f;
            l.range = range;
            l.intensity = intensity;
            l.color = c;
            l.shadows = LightShadows.None;
        }

        /// <summary>祭りの後：片付け途中の屋台と、紅白の幕のやぐら。</summary>
        void Festival()
        {
            Color[] tents = { new Color(0.75f, 0.12f, 0.1f), new Color(0.1f, 0.25f, 0.6f), new Color(0.85f, 0.6f, 0.12f), new Color(0.12f, 0.45f, 0.3f) };
            Material white = Prim.Mat(new Color(0.85f, 0.83f, 0.78f), 0.08f);
            Material wood = Prim.Mat(new Color(0.34f, 0.23f, 0.14f));
            Material pole = Prim.Mat(new Color(0.55f, 0.56f, 0.6f), 0f, 0.6f, 0.5f);
            int n = 0;
            for (float s = 34f; s < GoalS - 10f; s += s < 230f ? 16f : 58f, n++)   // 出発の祭り会場は軒を連ね、その先はまばら
            {
                int outer = Outer(Path.Point(s, 0f));
                Vector3 at = Path.Point(s, outer * 15.5f);
                if (OverRiver(at, 6f) || (s > 56f && s < 82f)) continue;   // 川の上と、やぐらの前は空ける
                Transform t = new GameObject("Stall").transform;
                t.SetParent(root, false);
                t.localPosition = at;
                t.localRotation = Path.Rotation(s) * Quaternion.Euler(0f, (outer > 0 ? 180f : 0f) + Rnd(-4f, 4f), 0f);
                Material cloth = Prim.Mat(tents[n % tents.Length], 0.12f);
                foreach (float x in new[] { -1.1f, 1.1f })
                    foreach (float z in new[] { -1.8f, 1.8f })
                        Prim.Box("Pole", t, new Vector3(x, 1.2f, z), new Vector3(0.07f, 2.4f, 0.07f), pole);
                if (n % 3 != 2)   // 3 軒に 1 軒は、もう屋根を外してある
                {
                    for (int i = 0; i < 6; i++)
                        Prim.Box("Roof", t, new Vector3(0f, 2.55f, -1.75f + i * 0.7f), Quaternion.Euler(0f, 0f, -12f), new Vector3(2.9f, 0.05f, 0.7f), i % 2 == 0 ? cloth : white);
                    for (int i = 0; i < 6; i++)
                        Prim.Box("Valance", t, new Vector3(1.4f, 2.05f, -1.75f + i * 0.7f), new Vector3(0.04f, 0.4f, 0.7f), i % 2 == 0 ? cloth : white);
                }
                Prim.Box("Counter", t, new Vector3(0.9f, 0.45f, 0f), new Vector3(0.6f, 0.9f, 3.4f), wood);
                for (int i = 0; i < 4; i++)   // 積んだ箱
                    Prim.Box("Crate", t, new Vector3(0.6f + (i % 2) * 0.1f, 0.22f + (i / 2) * 0.42f, 2.7f + (i % 2) * 0.65f), Quaternion.Euler(0f, Rnd(-10f, 10f), 0f), new Vector3(0.6f, 0.4f, 0.6f), i % 2 == 0 ? wood : cloth);
            }

            // やぐら（出発してすぐの左手）
            Transform y = new GameObject("Yagura").transform;
            y.SetParent(root, false);
            y.localPosition = Path.Point(68f, -18.5f);
            y.localRotation = Path.Rotation(68f);
            Material redCloth = Prim.Mat(tents[0], 0.2f), glow = Prim.Mat(new Color(1f, 0.6f, 0.3f), 1.8f);
            foreach (float x in new[] { -2f, 2f })
                foreach (float z in new[] { -2f, 2f })
                    Prim.Box("Leg", y, new Vector3(x, 3.4f, z), new Vector3(0.22f, 6.8f, 0.22f), wood);
            Prim.Box("Floor", y, new Vector3(0f, 3f, 0f), new Vector3(4.8f, 0.2f, 4.8f), wood);
            for (int i = 0; i < 8; i++)
            {
                Material m = i % 2 == 0 ? redCloth : white;
                float a = -2.1f + i * 0.6f;
                Prim.Box("Curtain", y, new Vector3(2.4f, 3.5f, a), new Vector3(0.05f, 1f, 0.6f), m);
                Prim.Box("Curtain", y, new Vector3(-2.4f, 3.5f, a), new Vector3(0.05f, 1f, 0.6f), m);
                Prim.Box("Curtain", y, new Vector3(a, 3.5f, 2.4f), new Vector3(0.6f, 1f, 0.05f), m);
                Prim.Box("Curtain", y, new Vector3(a, 3.5f, -2.4f), new Vector3(0.6f, 1f, 0.05f), m);
                Prim.Sphere("YaguraLantern", y, new Vector3(2.5f, 6.4f, a), 0.42f, glow);
                Prim.Sphere("YaguraLantern", y, new Vector3(a, 6.4f, -2.5f), 0.42f, glow);
            }
            Prim.Box("YaguraRoof", y, new Vector3(0f, 6.95f, 0f), new Vector3(5.6f, 0.25f, 5.6f), wood);
        }

        /// <summary>並木の外側の町並み。</summary>
        void Houses()
        {
            Transform t = new GameObject("Houses").transform;
            t.SetParent(root, false);
            BuildingGen.Palette pal = BuildingGen.MakePalette();
            for (float s = 12f; s < GoalS - 20f; s += 24f)
            {
                int outer = Outer(Path.Point(s, 0f));
                Vector3 at = Path.Point(s, outer * 32f, -0.3f);
                if (OverRiver(at, 14f) || OverRiver(Path.Point(s, 0f), 6f)) continue;
                float yaw = Path.Rotation(s).eulerAngles.y;
                BuildingGen.Build(t, at, yaw, Rnd(10f, 13f), Rnd(12f, 17f), Rnd(7f, 15f), -outer, false, rng, pal);
            }
        }

        // =====================================================================
        // コースの情報（地図・テスト用の自動運転）
        // =====================================================================
        void MakeInfo()
        {
            CourseInfo c = new CourseInfo();
            const float step = 5f, from = 18f;
            int n = Mathf.FloorToInt((Path.Length - 40f - from) / step);
            List<Vector3> route = new List<Vector3>(), auto = new List<Vector3>();
            List<float> speed = new List<float>();
            for (int i = 0; i <= n; i++)
            {
                float s = from + i * step;
                if (s <= GoalS) route.Add(Path.Point(s, 0f));
                auto.Add(Path.Point(s, 0f));
                float turn = Quaternion.Angle(Path.Rotation(s - 6f), Path.Rotation(s + 6f)) * Mathf.Deg2Rad / 12f;
                speed.Add(Mathf.Min(18f, Mathf.Sqrt(2.9f / Mathf.Max(0.0005f, turn))));
            }
            c.route = route.ToArray();
            c.routeDist = new float[route.Count];
            for (int i = 1; i < route.Count; i++) c.routeDist[i] = c.routeDist[i - 1] + Vector3.Distance(route[i - 1], route[i]);
            c.routeSpeed = speed.ToArray();
            c.routeStopIndex = new int[0];
            c.routeStopSignal = new TrafficSignal[0];
            c.routeStopAxis = new int[0];
            c.startPosition = Path.Point(from, 0f);
            c.startRotation = Path.Rotation(from);
            c.goalPosition = Path.Point(GoalS, 0f);
            AutoRoute = auto.ToArray();
            Info = c;
        }

        /// <summary>テスト用の自動運転の道筋（道の中心をたどり、ゴールの先で止まる）。</summary>
        public Vector3[] AutoRoute { get; private set; }

        // =====================================================================
        // 出発・ゴール
        // =====================================================================
        /// <summary>大鳥居（ゴール）、その奥の社と大桜。道の両端は柵でふさぐ。</summary>
        void Goal()
        {
            Material red = Prim.Mat(new Color(0.78f, 0.1f, 0.05f), 0.3f, 0f, 0.45f);
            Material black = Prim.Mat(new Color(0.05f, 0.045f, 0.05f), 0f, 0f, 0.4f);
            Material wood = Prim.Mat(new Color(0.23f, 0.14f, 0.09f), 0f, 0f, 0.25f);
            Material stone = Prim.Mat(new Color(0.42f, 0.42f, 0.43f));
            Material roof = Prim.Mat(new Color(0.12f, 0.17f, 0.17f), 0f, 0.2f, 0.4f);
            Material gold = Prim.Mat(new Color(0.95f, 0.68f, 0.2f), 0.5f, 0.8f, 0.7f);
            Material glow = Prim.Mat(new Color(1f, 0.55f, 0.22f), 1.5f);

            // 道の両端（ぶつかると損傷する）
            foreach (float s in new[] { 1f, Path.Length - 1f })
                Prim.Rail("PetalEnd", root, Path.Point(s, -FenceAt), Path.Point(s, FenceAt), wood, 1f);

            // 大鳥居
            Transform t = Frame("Torii", GoalS, 0f);
            foreach (float x in new[] { -7.4f, 7.4f })
            {
                GameObject leg = Prim.Box("ToriiLeg", t, new Vector3(x, 5f, 0f), new Vector3(1f, 10f, 1f), red, true);
                leg.AddComponent<Obstacle>();
                Prim.Box("ToriiBase", t, new Vector3(x, 0.45f, 0f), new Vector3(1.4f, 0.9f, 1.4f), black);
                Prim.Box("ToriiLanternRope", t, new Vector3(x * 0.62f, 7.7f, 0f), new Vector3(0.05f, 0.9f, 0.05f), black);
                Prim.Sphere("ToriiLantern", t, new Vector3(x * 0.62f, 6.7f, 0f), 1.3f, glow);
            }
            Prim.Box("ToriiNuki", t, new Vector3(0f, 8.3f, 0f), new Vector3(17.4f, 0.8f, 0.6f), red);
            Prim.Box("ToriiGaku", t, new Vector3(0f, 9.25f, -0.1f), new Vector3(1.3f, 1.3f, 0.75f), gold);
            Prim.Box("ToriiShimaki", t, new Vector3(0f, 10.2f, 0f), new Vector3(19f, 0.7f, 0.95f), red);
            Prim.Box("ToriiKasagi", t, new Vector3(0f, 10.75f, 0f), new Vector3(20.4f, 0.45f, 1.3f), black);
            // ゴールの線
            for (int i = 0; i < 12; i++)
                Prim.Box("GoalLine", t, new Vector3(-5.5f + i, 0.012f, 0f), new Vector3(1f, 0.02f, 1.2f), i % 2 == 0 ? Prim.Mat(new Color(0.95f, 0.93f, 0.9f), 0.4f) : red);

            // 社（道の突き当たり）
            Transform h = Frame("Shrine", Path.Length, 0f);
            for (int i = 0; i < 5; i++)
                Prim.Box("Step", h, new Vector3(0f, 0.2f + i * 0.4f, 9f + i * 1.1f), new Vector3(14f, 0.4f + i * 0.8f, 1.1f), stone);
            Prim.Box("Base", h, new Vector3(0f, 1f, 24f), new Vector3(24f, 2f, 20f), stone);
            Prim.Box("Hall", h, new Vector3(0f, 4.6f, 25f), new Vector3(15f, 5.2f, 11f), red);
            Prim.Box("Door", h, new Vector3(0f, 4f, 19.4f), new Vector3(6f, 3.8f, 0.2f), Prim.Mat(new Color(1f, 0.72f, 0.4f), 0.7f));
            for (int i = 0; i < 6; i++)
                Prim.Box("Pillar", h, new Vector3(-7.5f + i * 3f, 4.6f, 17.4f), new Vector3(0.45f, 5.2f, 0.45f), red);
            foreach (float side in new[] { -1f, 1f })   // 手前と奥へ流れる屋根
                Prim.Box("ShrineRoof", h, new Vector3(0f, 9f, 24.5f + side * 4.4f), Quaternion.Euler(side * 28f, 0f, 0f), new Vector3(20f, 0.5f, 10.6f), roof);
            Prim.Box("Ridge", h, new Vector3(0f, 11.6f, 24.5f), new Vector3(20.6f, 0.6f, 0.9f), gold);
            for (int i = 0; i < 9; i++) Prim.Sphere("ShrineLantern", h, new Vector3(-8f + i * 2f, 6.4f, 16.6f), 0.8f, glow);
            // 参道の石灯籠
            for (float s = GoalS + 14f; s < Path.Length - 8f; s += 18f)
                foreach (float side in new[] { -9.4f, 9.4f })
                {
                    Transform l = Frame("StoneLantern", s, side);
                    Prim.Box("Post", l, new Vector3(0f, 0.8f, 0f), new Vector3(0.45f, 1.6f, 0.45f), stone);
                    Prim.Box("Light", l, new Vector3(0f, 1.9f, 0f), new Vector3(0.7f, 0.6f, 0.7f), glow);
                    Prim.Box("Cap", l, new Vector3(0f, 2.35f, 0f), new Vector3(1.2f, 0.25f, 1.2f), stone);
                }

            // 大桜（社の両わき）
            GreatTree(Path.Point(Path.Length - 6f, -14.5f));   // 左は川の土手の手前
            GreatTree(Path.Point(Path.Length - 6f, 21f));
            Lamp(Path.Point(GoalS, 0f, 7.5f), new Color(1f, 0.6f, 0.35f), 26f, 220f);
            Lamp(Path.Point(Path.Length - 4f, 0f, 12f), new Color(1f, 0.65f, 0.5f), 40f, 420f);
        }

        /// <summary>道の s・横 lateral に、進む向き（+Z）で置いた入れ物。</summary>
        Transform Frame(string name, float s, float lateral)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(root, false);
            t.localPosition = Path.Point(s, lateral);
            t.localRotation = Path.Rotation(s);
            return t;
        }

        void GreatTree(Vector3 at)
        {
            PetalMesh wood = new PetalMesh(), flower = new PetalMesh();
            Vector3 fork = at + Vector3.up * 7f;
            wood.Tube(at - Vector3.up * 0.4f, fork, 1.5f, 0.9f, 10);
            for (int i = 0; i < 13; i++)
            {
                Vector3 c = fork + Quaternion.AngleAxis(i * 137.5f, Vector3.up) * Vector3.forward * (i == 0 ? 0f : 3f + i * 0.55f) + Vector3.up * (10f - i * 0.65f);
                wood.Tube(fork, c, 0.55f, 0.12f, 6);
                float r = Rnd(4f, 5.2f);
                flower.Blob(c, new Vector3(r, r * 0.66f, r), 12, 8, 0.18f, rng);
                for (int k = 0; k < 90; k++)
                {
                    Vector3 d = new Vector3(Rnd(-1f, 1f), Rnd(-0.8f, 1f), Rnd(-1f, 1f)).normalized;
                    flower.Petal(c + Vector3.Scale(d, new Vector3(r, r * 0.7f, r)) * Rnd(0.95f, 1.15f), Quaternion.LookRotation(Vector3.Cross(d, Vector3.up) + d * 0.2f, d) * Quaternion.Euler(Rnd(-40f, 40f), Rnd(0f, 360f), 0f), Rnd(0.5f, 0.9f));
                }
            }
            wood.Build("GreatSakuraWood", root, Prim.Mat(new Color(0.13f, 0.09f, 0.08f), 0f, 0f, 0.15f), true);
            flower.Build("GreatSakuraBloom", root, PetalMesh.DoubleSided(new Color(1f, 0.5f, 0.68f), 0.42f));
        }
    }
}
