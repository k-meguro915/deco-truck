using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 車庫の外（エディターのメニューで車庫のシーンに置く：GarageDecorBuilder。ゲーム中には作らない）。
    ///   ・車庫の前のコンクリートの前庭と、まわりのアスファルトの敷地（雨の夜は GarageWeatherFX が濡らす）
    ///   ・敷地の前の歩道と、2 車線の道路、向かいの歩道とビルの並び（窓の明かり）
    ///   ・敷地のまわりのブロック塀、両どなりの倉庫、街灯と電柱
    ///   ・車庫の口の上の外灯（前庭とトラックの顔を照らす）、月明かり（空の向きと色は環境プリセットが決める）
    /// 一台分の車庫（GarageInterior）は原点にあり、前の口は z = GarageInterior.FrontZ。道路は +Z の先を X 方向に走る。
    /// </summary>
    public static class GarageExterior
    {
        public const float SidewalkZ = 24.5f;   // 敷地の前の歩道の内側のふち
        public const float RoadZ0 = 27f, RoadZ1 = 37f;
        const float FarWalkZ = 39.5f;
        const float LotHalfW = 21f, LotBackZ = -14f;

        /// <summary>外を置く。濡れる地面（前庭・敷地・歩道・道路）の Renderer と、月明かりのライトを返す。</summary>
        public static void Build(Transform parent, out Renderer[] wet, out Light moon)
        {
            Transform root = new GameObject("GarageExterior").transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            List<Renderer> wetList = new List<Renderer>();

            // ---- 地面 ----
            Texture2D roadE, roadN, plainE, plainN;
            Texture2D road = BakedTextures.Road("town_road", out roadE, out roadN);
            Texture2D plain = BakedTextures.Road("town_plain", out plainE, out plainN);
            Material lot = GarageInterior.TexMat(plain, plainN, new Color(0.78f, 0.78f, 0.8f), 0f, 0.35f, new Vector2(130f / 10f, 80f / 20f), 1f, false);
            wetList.Add(Prim.Quad("GLot", root, new Vector3(0f, -0.01f, (SidewalkZ - 55f) * 0.5f), Quaternion.Euler(90f, 0f, 0f), 130f, SidewalkZ + 55f, lot).GetComponent<Renderer>());
            float apronD = 8f;
            Material apron = GarageInterior.TexMat(GarageTextures.Floor, GarageTextures.FloorNormal, new Color(0.82f, 0.82f, 0.84f), 0f, 0.7f, new Vector2(10f / 8f, apronD / 8f), 1f, true);
            wetList.Add(Prim.Quad("GApron", root, new Vector3(0f, 0.003f, GarageInterior.FrontZ + apronD * 0.5f), Quaternion.Euler(90f, 0f, 0f), 10f, apronD, apron).GetComponent<Renderer>());
            // 道路（X 方向に走る。絵の横が道の幅、縦が道の向き）
            Material roadMat = GarageInterior.TexMat(road, roadN, Color.white, 0f, 0.4f, new Vector2(1f, 160f / 20f), 1f, false);
            if (roadE != null && roadMat.HasProperty("_EmissionMap"))
            {
                roadMat.EnableKeyword("_EMISSION");
                roadMat.SetTexture("_EmissionMap", roadE);
                roadMat.SetColor("_EmissionColor", Color.white * 0.25f);
            }
            wetList.Add(Prim.Quad("GRoad", root, new Vector3(0f, -0.005f, (RoadZ0 + RoadZ1) * 0.5f), Quaternion.Euler(90f, 90f, 0f), RoadZ1 - RoadZ0, 160f, roadMat).GetComponent<Renderer>());
            // 歩道（少し高い）と縁石
            Material walk = GarageInterior.TexMat(GarageTextures.Floor, GarageTextures.FloorNormal, new Color(0.62f, 0.6f, 0.58f), 0f, 0.5f, new Vector2(160f / 4f, 1f), 0.6f, true);
            Material curb = Prim.Mat(new Color(0.55f, 0.55f, 0.53f), 0f, 0f, 0.3f);
            wetList.Add(Prim.Box("GSidewalk", root, new Vector3(0f, 0.07f, (SidewalkZ + RoadZ0) * 0.5f), new Vector3(160f, 0.14f, RoadZ0 - SidewalkZ), walk).GetComponent<Renderer>());
            wetList.Add(Prim.Box("GSidewalkFar", root, new Vector3(0f, 0.07f, (RoadZ1 + FarWalkZ) * 0.5f), new Vector3(160f, 0.14f, FarWalkZ - RoadZ1), walk).GetComponent<Renderer>());
            Prim.Box("GCurb", root, new Vector3(0f, 0.08f, RoadZ0 - 0.1f), new Vector3(160f, 0.16f, 0.2f), curb);
            Prim.Box("GCurb", root, new Vector3(0f, 0.08f, RoadZ1 + 0.1f), new Vector3(160f, 0.16f, 0.2f), curb);
            // 敷地の出入り口（歩道を切り下げた所）は省き、歩道の前の縁にだけ溝のふたを並べる
            Material grate = Prim.Mat(new Color(0.12f, 0.12f, 0.12f), 0f, 0.5f, 0.4f);
            Prim.Box("GGutterCover", root, new Vector3(0f, 0.005f, SidewalkZ - 0.25f), new Vector3(LotHalfW * 2f, 0.01f, 0.4f), grate);

            // ---- 敷地のまわりのブロック塀 ----
            Material block = Prim.Mat(new Color(0.5f, 0.5f, 0.47f), 0f, 0f, 0.15f);
            Material blockCap = Prim.Mat(new Color(0.42f, 0.42f, 0.4f), 0f, 0f, 0.2f);
            const float bh = 1.5f;
            Prim.Box("GBlockWall", root, new Vector3(0f, bh * 0.5f, LotBackZ), new Vector3(LotHalfW * 2f, bh, 0.15f), block);
            Prim.Box("GBlockCap", root, new Vector3(0f, bh + 0.03f, LotBackZ), new Vector3(LotHalfW * 2f, 0.06f, 0.2f), blockCap);
            for (int s = -1; s <= 1; s += 2)
            {
                float len = SidewalkZ - LotBackZ - 6f;   // 前の 6m は開けて、車の出入り口にする
                Prim.Box("GBlockWall", root, new Vector3(s * LotHalfW, bh * 0.5f, LotBackZ + len * 0.5f), new Vector3(0.15f, bh, len), block);
                Prim.Box("GBlockCap", root, new Vector3(s * LotHalfW, bh + 0.03f, LotBackZ + len * 0.5f), new Vector3(0.2f, 0.06f, len), blockCap);
            }

            // ---- 両どなりの倉庫と、向かいのビルの並び ----
            Texture2D winOffice = WindowTexture("GarageWindowsOffice", 11, 0.42f, false);
            Texture2D winHouse = WindowTexture("GarageWindowsHouse", 23, 0.3f, true);
            Material body = Prim.Mat(new Color(0.16f, 0.17f, 0.19f), 0f, 0f, 0.2f);
            Material roofTop = Prim.Mat(new Color(0.1f, 0.1f, 0.11f), 0f, 0f, 0.2f);
            Warehouse(root, new Vector3(-LotHalfW - 9.5f, 0f, -2f), 16f, 22f, 8.5f, winOffice, body, roofTop);
            Warehouse(root, new Vector3(LotHalfW + 9.5f, 0f, -4f), 16f, 26f, 10f, winOffice, body, roofTop);
            Random.State keep = Random.state;
            Random.InitState(4127);
            float x = -75f;
            while (x < 75f)
            {
                float w = Random.Range(8f, 17f), h = Random.Range(7f, 24f), d = Random.Range(10f, 14f);
                bool house = Random.value < 0.45f;
                Building(root, new Vector3(x + w * 0.5f, 0f, FarWalkZ + 1.5f + d * 0.5f), w, d, h, house ? winHouse : winOffice, body, roofTop);
                x += w + Random.Range(0.6f, 3f);
            }
            Random.state = keep;

            // ---- 街灯・電柱 ----
            Material pole = Prim.Mat(new Color(0.45f, 0.46f, 0.47f), 0f, 0.4f, 0.4f);
            Material concrete = Prim.Mat(new Color(0.55f, 0.55f, 0.52f), 0f, 0f, 0.2f);
            Material wire = Prim.Mat(new Color(0.05f, 0.05f, 0.05f), 0f, 0f, 0.2f);
            StreetLight(root, new Vector3(-13f, 0.14f, SidewalkZ + 1.9f), 1f, pole);
            StreetLight(root, new Vector3(14f, 0.14f, SidewalkZ + 1.9f), 1f, pole);
            StreetLight(root, new Vector3(-1f, 0.14f, RoadZ1 + 1.4f), -1f, pole);
            UtilityPole(root, new Vector3(7.5f, 0.14f, SidewalkZ + 0.7f), concrete, pole);
            UtilityPole(root, new Vector3(-28f, 0.14f, SidewalkZ + 0.7f), concrete, pole);
            for (int k = 0; k < 3; k++)
            {
                float y = 9.2f - k * 0.35f;
                Prim.Box("GWire", root, new Vector3(-10.25f, y - 0.25f, SidewalkZ + 0.7f + (k - 1) * 0.5f), Quaternion.Euler(0f, 0f, 0.4f), new Vector3(35.5f, 0.025f, 0.025f), wire);
                Prim.Box("GWire", root, new Vector3(41f, y - 0.25f, SidewalkZ + 0.7f + (k - 1) * 0.5f), Quaternion.Euler(0f, 0f, -0.3f), new Vector3(67f, 0.025f, 0.025f), wire);
            }

            // ---- 車庫の口の上の外灯 ----
            Material fixture = Prim.Mat(new Color(0.25f, 0.26f, 0.27f), 0f, 0.5f, 0.4f);
            Material lamp = Prim.Mat(new Color(1f, 0.9f, 0.75f), 5f);
            Vector3 wp = new Vector3(0f, GarageInterior.OpenH + 0.55f, GarageInterior.FrontZ + 0.25f);
            Prim.Box("GWallPack", root, wp, new Vector3(0.5f, 0.28f, 0.3f), fixture);
            Prim.Box("GWallPackLens", root, wp + new Vector3(0f, -0.15f, 0.04f), new Vector3(0.4f, 0.02f, 0.2f), lamp);
            Spot(root, "GarageWallPackLight", wp + new Vector3(0f, -0.2f, 0.1f), Quaternion.Euler(62f, 0f, 0f), new Color(1f, 0.88f, 0.72f), 55f, 16f, 120f, true);

            // ---- 月明かり（向き・色・強さは環境プリセットがかける）----
            GameObject mg = new GameObject("GarageMoonLight");
            mg.transform.SetParent(root, false);
            mg.transform.rotation = Quaternion.Euler(40f, -140f, 0f);
            moon = mg.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.6f, 0.7f, 1f);
            moon.intensity = 0.1f;
            moon.shadows = LightShadows.Soft;

            foreach (Renderer r in wetList) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            wet = wetList.ToArray();
        }

        /// <summary>となりの倉庫：窓の少ない箱と、車庫の側の面に窓。</summary>
        static void Warehouse(Transform root, Vector3 c, float w, float d, float h, Texture2D win, Material body, Material roofTop)
        {
            Prim.Box("GNeighbor", root, c + Vector3.up * (h * 0.5f), new Vector3(w, h, d), body);
            Prim.Box("GNeighborRoof", root, c + Vector3.up * (h + 0.1f), new Vector3(w + 0.3f, 0.2f, d + 0.3f), roofTop);
            Facade(root, c + new Vector3(0f, h * 0.5f, d * 0.5f + 0.02f), Quaternion.Euler(0f, 180f, 0f), w, h, win, 0.35f);
            float side = c.x > 0f ? -1f : 1f;
            Facade(root, c + new Vector3(side * (w * 0.5f + 0.02f), h * 0.5f, 0f), Quaternion.Euler(0f, side > 0 ? -90f : 90f, 0f), d, h, win, 0.35f);
        }

        /// <summary>向かいのビル：箱と、道路の側の面に窓の並び。</summary>
        static void Building(Transform root, Vector3 c, float w, float d, float h, Texture2D win, Material body, Material roofTop)
        {
            Prim.Box("GBuilding", root, c + Vector3.up * (h * 0.5f), new Vector3(w, h, d), body);
            Prim.Box("GBuildingRoof", root, c + Vector3.up * (h + 0.3f), new Vector3(w, 0.6f, d), roofTop);
            Facade(root, c + new Vector3(0f, h * 0.5f, -d * 0.5f - 0.02f), Quaternion.identity, w, h, win, 1f);
        }

        /// <summary>窓の並びの面。1 枚の絵が 8 間 × 8 階（間口 3.5m・階高 3.2m）。</summary>
        static void Facade(Transform root, Vector3 p, Quaternion rot, float w, float h, Texture2D win, float light)
        {
            Material m = Prim.MatTex(win, new Color(0.55f, 0.57f, 0.6f), 1f, 0f, 0.6f);
            m.mainTextureScale = new Vector2(w / (8f * 3.5f), h / (8f * 3.2f));
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(1f, 0.86f, 0.62f) * (1.4f * light));
            GameObject q = Prim.Quad("GFacade", root, p, rot, w, h, m);
            q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>
        /// 窓の並びの絵（8 間 × 8 階）。色は暗い壁と窓ガラス、a は使わない。明かりの点いた窓は明るく（光の絵を兼ねる：
        /// 暗い所は光らない）。house なら窓が小さく、ベランダの手すりの横線が入る。
        /// </summary>
        static Texture2D WindowTexture(string name, int seed, float lit, bool house)
        {
            const int N = 256, Cell = N / 8;
            Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, true);
            t.name = name;
            t.wrapMode = TextureWrapMode.Repeat;
            Color32[] px = new Color32[N * N];
            System.Random rnd = new System.Random(seed);
            Color32 wall = new Color32(14, 15, 18, 255);
            for (int i = 0; i < px.Length; i++) px[i] = wall;
            for (int fy = 0; fy < 8; fy++)
                for (int fx = 0; fx < 8; fx++)
                {
                    bool on = rnd.NextDouble() < lit;
                    float warm = (float)rnd.NextDouble();
                    Color32 c = on ? (warm < 0.7f ? new Color32(255, 214, 150, 255) : new Color32(200, 225, 255, 255)) : new Color32(20, 24, 32, 255);
                    int x0 = fx * Cell + (house ? 6 : 3), x1 = (fx + 1) * Cell - (house ? 6 : 3);
                    int y0 = fy * Cell + (house ? 10 : 6), y1 = (fy + 1) * Cell - (house ? 6 : 5);
                    for (int y = y0; y < y1; y++)
                        for (int x = x0; x < x1; x++)
                        {
                            Color32 k = c;
                            if (on && rnd.NextDouble() < 0.02) k = new Color32((byte)(c.r * 0.8f), (byte)(c.g * 0.8f), (byte)(c.b * 0.8f), 255);
                            px[y * N + x] = k;
                        }
                    if (house)   // ベランダの手すり
                        for (int x = fx * Cell + 2; x < (fx + 1) * Cell - 2; x++)
                            for (int y = fy * Cell + 3; y < fy * Cell + 9; y++) px[y * N + x] = new Color32(40, 42, 46, 255);
                }
            t.SetPixels32(px);
            t.Apply(true, Application.isPlaying);
            return t;
        }

        /// <summary>街灯（ナトリウム灯の橙色）。armDir は腕を出す向き（+1 なら +Z＝道路の側）。</summary>
        static void StreetLight(Transform root, Vector3 b, float armDir, Material pole)
        {
            const float h = 7f;
            Prim.Cylinder("GLampPole", root, b + Vector3.up * (h * 0.5f), 0.16f, h, pole);
            Prim.Box("GLampArm", root, b + new Vector3(0f, h - 0.1f, armDir * 0.9f), new Vector3(0.08f, 0.08f, 1.8f), pole);
            Vector3 head = b + new Vector3(0f, h - 0.2f, armDir * 1.7f);
            Prim.Box("GLampHead", root, head, new Vector3(0.35f, 0.14f, 0.6f), pole);
            Prim.Box("GLampGlow", root, head + Vector3.down * 0.08f, new Vector3(0.28f, 0.02f, 0.5f), Prim.Mat(new Color(1f, 0.62f, 0.25f), 6f));
            Spot(root, "GarageStreetLight", head + Vector3.down * 0.15f, Quaternion.Euler(90f, 0f, 0f), new Color(1f, 0.6f, 0.28f), 70f, 20f, 130f, false);
        }

        /// <summary>コンクリートの電柱と腕木。</summary>
        static void UtilityPole(Transform root, Vector3 b, Material concrete, Material steel)
        {
            const float h = 10f;
            Prim.Cylinder("GUtilityPole", root, b + Vector3.up * (h * 0.5f), 0.32f, h, concrete);
            Prim.Box("GPoleArm", root, b + new Vector3(0f, 9.2f, 0f), new Vector3(0.1f, 0.1f, 1.8f), steel);
            Prim.Box("GPoleArm", root, b + new Vector3(0f, 8.5f, 0f), new Vector3(0.1f, 0.1f, 1.4f), steel);
            Prim.Cylinder("GTransformer", root, b + new Vector3(0.45f, 7.4f, 0f), 0.5f, 0.9f, steel);
        }

        static void Spot(Transform root, string name, Vector3 p, Quaternion rot, Color color, float intensity, float range, float angle, bool shadows)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(p, rot);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.45f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            if (shadows) { l.shadowStrength = 0.85f; l.shadowNearPlane = 0.3f; }
        }
    }
}
