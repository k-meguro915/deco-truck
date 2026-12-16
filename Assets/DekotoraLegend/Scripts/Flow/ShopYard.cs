using UnityEngine;
using UnityEngine.Rendering;

namespace DekotoraLegend
{
    /// <summary>
    /// パーツショップの「店の車庫」：下町の古いオープンガレージ（木の柱・トタン屋根）にトラックを止め、
    /// 奥（-X）に今どきのホームセンター風の店舗、手前（+X）に通りと家並みを置く（エディター専用：ShopDecorBuilder から呼ぶ）。
    /// トラックは原点で +Z 向き。横から見るカメラは +X 側から -X を向くので、店舗はトラックの背景になる。
    /// 明かり（ライト・光る材質）の強さは ShopSpot が時間帯（街の明かり）に合わせて変える。
    /// </summary>
    public static class ShopYard
    {
        // ---- オープンガレージ ----
        const float PostX = 6.5f;                                       // 柱の列（±X）
        static readonly float[] PostZ = { -10.5f, -3.5f, 3.5f, 10.5f };   // 柱の位置（Z）
        const float RoofMid = 5.9f;                                     // 屋根の下面の高さ（真ん中）
        const float RoofSlope = 0.0615f;                                // 屋根の勾配（+X へ下がる）
        const float OverX = 1.0f, OverZ = 0.8f;                         // 軒の出
        // ---- 店舗 ----
        const float StoreX = -24f;                                      // 店の正面（+X を向く）
        const float StoreDepth = 36f, StoreHalfW = 36f, StoreH = 9f;

        static float RoofY(float x) { return RoofMid - RoofSlope * x; }

        public static void Build(Transform parent)
        {
            Transform root = new GameObject("ShopYard").transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            HideOldShowroom(parent);

            Ground(root);
            Garage(root);
            Store(root);
            Lot(root);
            Yard(root);
            Street(root);
            Distant(root);
        }

        /// <summary>ショールームの部屋（壁・ステージ・ネオン・照明）を隠す。</summary>
        static void HideOldShowroom(Transform parent)
        {
            Transform building = parent.parent;
            if (building == null) return;
            foreach (Transform c in building)
                if (c != parent) c.gameObject.SetActive(false);
        }

        // =====================================================================
        // 地面
        // =====================================================================
        static void Ground(Transform root)
        {
            Material asphalt = Prim.Mat(new Color(0.11f, 0.11f, 0.115f), 0f, 0f, 0.42f);
            Material concrete = TexMat(GarageTextures.Floor, GarageTextures.FloorNormal, new Color(0.78f, 0.77f, 0.74f), 0f, 0.85f,
                new Vector2((PostX + OverX) * 2f / 8f, (PostZ[3] + OverZ) * 2f / 8f), 1f, true);
            Material curb = Prim.Mat(new Color(0.5f, 0.5f, 0.48f), 0f, 0f, 0.2f);
            Material grass = Prim.Mat(new Color(0.07f, 0.1f, 0.06f), 0f, 0f, 0.1f);

            Prim.Quad("Asphalt", root, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), 160f, 160f, asphalt);
            Prim.Quad("Grass", root, new Vector3(0f, -0.05f, 0f), Quaternion.Euler(90f, 0f, 0f), 1200f, 1200f, grass);
            // ガレージの下だけ打ちっぱなしのコンクリート（少し高い土間）
            float hx = PostX + OverX, hz = PostZ[3] + OverZ;
            Prim.Box("GarageSlab", root, new Vector3(0f, 0.01f, 0f), new Vector3(hx * 2f, 0.02f, hz * 2f), curb);
            Prim.Quad("GarageFloor", root, new Vector3(0f, 0.021f, 0f), Quaternion.Euler(90f, 0f, 0f), hx * 2f, hz * 2f, concrete);
        }

        // =====================================================================
        // オープンガレージ（木の柱と梁・トタンの片流れ屋根）
        // =====================================================================
        static void Garage(Transform root)
        {
            Transform g = new GameObject("OpenGarage").transform;
            g.SetParent(root, false);

            Material wood = Prim.Mat(new Color(0.3f, 0.21f, 0.13f), 0f, 0f, 0.18f);       // 古い杉の柱（雨で黒ずんだ）
            Material woodLight = Prim.Mat(new Color(0.4f, 0.29f, 0.18f), 0f, 0f, 0.2f);   // 後から足した梁
            Material tinTop = TexMat(GarageTextures.Corrugated, GarageTextures.CorrugatedNormal, new Color(0.46f, 0.36f, 0.3f), 0.45f, 0.35f,
                new Vector2((PostZ[3] + OverZ) * 2f, (PostX + OverX) * 2f / 2f), 1f, false);
            Material tinUnder = TexMat(GarageTextures.Corrugated, GarageTextures.CorrugatedNormal, new Color(0.36f, 0.35f, 0.34f), 0.3f, 0.3f,
                new Vector2((PostZ[3] + OverZ) * 2f, (PostX + OverX) * 2f / 2f), 1f, false);
            Material rust = Prim.Mat(new Color(0.32f, 0.15f, 0.07f), 0f, 0.2f, 0.15f);
            Material board = TexMat(SignText.Bake("デコトラ取付ピット", 1024, 128, new Color(0.08f, 0.06f, 0.05f), new Color(0.86f, 0.8f, 0.66f), 0.8f),
                null, Color.white, 0f, 0.25f, Vector2.one, 0f, false);
            Material wire = Prim.Mat(new Color(0.05f, 0.05f, 0.05f));
            Material bulb = Prim.Mat(new Color(1f, 0.78f, 0.45f), 5f);
            Material shade = Prim.Mat(new Color(0.2f, 0.22f, 0.2f), 0f, 0.5f, 0.4f);
            Material tube = Prim.Mat(new Color(0.85f, 0.95f, 1f), 4f);
            Material tubeDead = Prim.Mat(new Color(0.5f, 0.52f, 0.5f), 0.4f);

            float slopeDeg = -Mathf.Atan(RoofSlope) * Mathf.Rad2Deg;
            Quaternion slope = Quaternion.Euler(0f, 0f, slopeDeg);
            float hx = PostX + OverX, hz = PostZ[3] + OverZ;
            float span = hx * 2f / Mathf.Cos(slopeDeg * Mathf.Deg2Rad);

            // 屋根（トタン）：上の面と、下から見える面。波は屋根の流れ（X）に沿う
            Quaternion flat = Quaternion.Euler(90f, 90f, 0f), under = Quaternion.Euler(-90f, 90f, 0f);
            GameObject top = Prim.Quad("RoofTop", g, new Vector3(0f, RoofMid + 0.012f, 0f), Quaternion.AngleAxis(slopeDeg, Vector3.forward) * flat, hz * 2f, span, tinTop);
            top.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            GameObject bot = Prim.Quad("RoofUnder", g, new Vector3(0f, RoofMid, 0f), Quaternion.AngleAxis(slopeDeg, Vector3.forward) * under, hz * 2f, span, tinUnder);
            bot.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.TwoSided;
            // 屋根の上の錆（上から見たとき）
            System.Random rnd = new System.Random(5);
            for (int k = 0; k < 9; k++)
            {
                float x = -hx + 1f + (float)rnd.NextDouble() * (hx * 2f - 2f), z = -hz + 1f + (float)rnd.NextDouble() * (hz * 2f - 2f);
                Prim.Box("Rust", g, new Vector3(x, RoofY(x) + 0.02f, z), slope, new Vector3(0.6f + (float)rnd.NextDouble() * 1.4f, 0.005f, 0.4f + (float)rnd.NextDouble()), rust);
            }
            // 軒先の鼻隠し（+X の低い側に看板の板）
            Prim.Box("FasciaLow", g, new Vector3(hx, RoofY(hx) - 0.12f, 0f), new Vector3(0.06f, 0.3f, hz * 2f), wood);
            Prim.Box("FasciaHigh", g, new Vector3(-hx, RoofY(-hx) - 0.12f, 0f), new Vector3(0.06f, 0.3f, hz * 2f), wood);
            Prim.Quad("PitSign", g, new Vector3(hx + 0.04f, RoofY(hx) - 0.55f, -1.5f), Quaternion.Euler(0f, -90f, 0f), 4.4f, 0.55f, board);
            Prim.Box("PitSignBack", g, new Vector3(hx + 0.005f, RoofY(hx) - 0.55f, -1.5f), new Vector3(0.05f, 0.62f, 4.5f), wood);

            // 母屋（屋根を受ける細い角材。Z に通す）
            for (float x = -hx + 0.4f; x <= hx - 0.3f; x += 1.6f)
                Prim.Box("Purlin", g, new Vector3(x, RoofY(x) - 0.06f, 0f), slope, new Vector3(0.09f, 0.11f, hz * 2f), woodLight);
            // 梁（X に通す。柱の上）
            foreach (float z in PostZ)
                Prim.Box("Beam", g, new Vector3(0f, RoofMid - 0.12f - 0.15f, z), slope, new Vector3(span, 0.3f, 0.15f), wood);
            // 桁（柱の頭をつなぐ。Z に通す）と柱・方杖
            foreach (float x in new[] { -PostX, PostX })
            {
                float yTop = RoofY(x) - 0.42f;
                Prim.Box("Girder", g, new Vector3(x, yTop - 0.12f, 0f), new Vector3(0.15f, 0.24f, PostZ[3] * 2f + 0.4f), wood);
                foreach (float z in PostZ)
                {
                    float h = yTop - 0.24f;
                    Prim.Box("Post", g, new Vector3(x, h * 0.5f, z), new Vector3(0.18f, h, 0.18f), wood);
                    Prim.Box("PostFoot", g, new Vector3(x, 0.15f, z), new Vector3(0.34f, 0.3f, 0.34f), Prim.Mat(new Color(0.45f, 0.45f, 0.43f)));
                    // 方杖（柱と桁の角の斜めの補強）
                    if (z > PostZ[0]) Prim.Box("Brace", g, new Vector3(x, h - 0.45f, z - 0.45f), Quaternion.Euler(45f, 0f, 0f), new Vector3(0.09f, 0.09f, 1.27f), wood);
                    if (z < PostZ[3]) Prim.Box("Brace", g, new Vector3(x, h - 0.45f, z + 0.45f), Quaternion.Euler(-45f, 0f, 0f), new Vector3(0.09f, 0.09f, 1.27f), wood);
                }
            }

            // ---- 明かり：裸電球（暖かい）と、蛍光灯（青白い。1 本は切れかけ）----
            float[] bulbZ = { -7f, 0f, 7f };
            for (int k = 0; k < bulbZ.Length; k++)
            {
                float x = 1.5f, y = RoofY(x) - 0.12f;
                float hang = 1.3f;
                Prim.Box("Cord", g, new Vector3(x, y - hang * 0.5f, bulbZ[k]), new Vector3(0.015f, hang, 0.015f), wire);
                Prim.Cylinder("Shade", g, new Vector3(x, y - hang + 0.02f, bulbZ[k]), 0.38f, 0.06f, shade);
                Prim.Sphere("Bulb", g, new Vector3(x, y - hang - 0.12f, bulbZ[k]), 0.14f, bulb);
                Point(g, "BulbLight", new Vector3(x, y - hang - 0.25f, bulbZ[k]), new Color(1f, 0.72f, 0.42f), 13f, 9f, k == 1);
            }
            float[] tubeZ = { -4f, 4f };
            for (int k = 0; k < tubeZ.Length; k++)
            {
                float x = -3.2f, y = RoofY(x) - 0.25f;
                Prim.Box("TubeHolder", g, new Vector3(x, y + 0.05f, tubeZ[k]), new Vector3(0.12f, 0.05f, 1.3f), shade);
                Prim.Box("Tube", g, new Vector3(x, y, tubeZ[k]), new Vector3(0.05f, 0.05f, 1.2f), k == 0 ? tube : tubeDead);
                if (k == 0) Point(g, "TubeLight", new Vector3(x, y - 0.3f, tubeZ[k]), new Color(0.82f, 0.92f, 1f), 11f, 5f, false);
            }

            GarageProps(g, wood);
        }

        /// <summary>ガレージの奥（-X）の柱まわりの道具：工具箱・タイヤ・棚・ホース。</summary>
        static void GarageProps(Transform g, Material wood)
        {
            Material red = Prim.Mat(new Color(0.55f, 0.06f, 0.04f), 0f, 0.3f, 0.55f);
            Material chrome = Prim.Mat(new Color(0.8f, 0.8f, 0.8f), 0f, 1f, 0.85f);
            Material tire = Prim.Mat(new Color(0.04f, 0.04f, 0.04f), 0f, 0f, 0.3f);
            Material cardboard = Prim.Mat(new Color(0.55f, 0.42f, 0.27f), 0f, 0f, 0.15f);
            Material steel = Prim.Mat(new Color(0.3f, 0.34f, 0.36f), 0f, 0.5f, 0.4f);
            Material yellow = Prim.Mat(new Color(0.85f, 0.65f, 0.05f), 0f, 0f, 0.4f);
            Material hose = Prim.Mat(new Color(0.75f, 0.2f, 0.05f), 0f, 0f, 0.4f);

            // 工具箱（赤いキャビネット）
            Prim.Box("ToolChest", g, new Vector3(-5.9f, 0.55f, 6.6f), new Vector3(0.6f, 1.0f, 1.1f), red);
            for (int k = 0; k < 5; k++) Prim.Box("Handle", g, new Vector3(-5.58f, 0.25f + k * 0.18f, 6.6f), new Vector3(0.03f, 0.02f, 0.6f), chrome);
            // 木の棚と箱
            for (int k = 0; k < 3; k++) Prim.Box("Shelf", g, new Vector3(-6.1f, 0.4f + k * 0.7f, -6.8f), new Vector3(0.6f, 0.04f, 2.4f), wood);
            foreach (float z in new[] { -7.95f, -5.65f }) Prim.Box("ShelfLeg", g, new Vector3(-6.1f, 0.95f, z), new Vector3(0.6f, 1.9f, 0.06f), wood);
            System.Random r = new System.Random(3);
            for (int k = 0; k < 3; k++)
                for (int j = 0; j < 3; j++)
                {
                    float w = 0.4f + (float)r.NextDouble() * 0.3f, h = 0.25f + (float)r.NextDouble() * 0.25f;
                    Prim.Box("Box", g, new Vector3(-6.1f, 0.42f + k * 0.7f + h * 0.5f, -7.6f + j * 0.75f), new Vector3(0.5f, h, w), cardboard);
                }
            // タイヤの山
            for (int k = 0; k < 4; k++) Tire(g, new Vector3(-5.6f, 0.15f + k * 0.3f, -1.8f), tire);
            for (int k = 0; k < 2; k++) Tire(g, new Vector3(-5.5f, 0.15f + k * 0.3f, -0.6f), tire);
            // ジャッキと、柱に掛けたエアホース
            Prim.Box("Jack", g, new Vector3(-4.8f, 0.12f, 2.2f), new Vector3(0.4f, 0.2f, 0.9f), yellow);
            Prim.Box("JackArm", g, new Vector3(-4.8f, 0.5f, 2.9f), Quaternion.Euler(-40f, 0f, 0f), new Vector3(0.05f, 0.05f, 1.2f), steel);
            for (int k = 0; k < 6; k++)
            {
                float a = k * 60f * Mathf.Deg2Rad;
                Prim.Box("Hose", g, new Vector3(-PostX + 0.12f, 1.6f + Mathf.Sin(a) * 0.25f, PostZ[2] + Mathf.Cos(a) * 0.25f), Quaternion.Euler(k * 60f + 90f, 0f, 0f), new Vector3(0.03f, 0.03f, 0.27f), hose);
            }
        }

        static void Tire(Transform parent, Vector3 pos, Material m)
        {
            Prim.Cylinder("Tire", parent, pos, 1.0f, 0.28f, m);
        }

        // =====================================================================
        // ホームセンター風の店舗（正面は +X を向く）
        // =====================================================================
        static void Store(Transform root)
        {
            Transform s = new GameObject("Store").transform;
            s.SetParent(root, false);

            Material wall = Prim.Mat(new Color(0.78f, 0.79f, 0.77f), 0f, 0.1f, 0.35f);
            Material wallDark = Prim.Mat(new Color(0.55f, 0.57f, 0.56f), 0f, 0.1f, 0.3f);
            Material orange = Prim.Mat(new Color(0.9f, 0.38f, 0.06f), 0.6f, 0f, 0.45f);
            Material sign = TexMat(SignText.Bake("デコトラ用品センター", 2048, 136, Color.white, new Color(0.9f, 0.38f, 0.06f), 0.8f),
                null, Color.white, 0f, 0.4f, Vector2.one, 0f, false);
            Glow(sign, 0.55f);   // 強いと白い文字が光でにじんで読めない
            Material sub = TexMat(SignText.Bake("電飾・メッキ・工具・タイヤ", 1024, 120, new Color(0.85f, 0.3f, 0.03f), Color.white, 0.78f),
                null, Color.white, 0f, 0.4f, Vector2.one, 0f, false);
            Glow(sub, 0.5f);
            Material sale = TexMat(SignText.Bake("大特価", 512, 256, new Color(0.85f, 0.05f, 0.05f), new Color(1f, 0.9f, 0.2f), 0.75f),
                null, Color.white, 0f, 0.3f, Vector2.one, 0f, false);
            Glow(sale, 1.0f);
            Material newArrival = TexMat(SignText.Bake("新商品入荷", 512, 160, Color.white, new Color(0.1f, 0.35f, 0.75f), 0.75f),
                null, Color.white, 0f, 0.3f, Vector2.one, 0f, false);
            Glow(newArrival, 1.0f);
            Material glass = Prim.MatGlass(new Color(0.55f, 0.65f, 0.7f, 0.18f));
            Material frame = Prim.Mat(new Color(0.6f, 0.62f, 0.63f), 0f, 0.8f, 0.5f);
            Material inside = Prim.Mat(new Color(0.95f, 0.93f, 0.86f), 1.2f);
            Material ceilLight = Prim.Mat(new Color(1f, 0.98f, 0.92f), 3f);
            Material floorIn = Prim.Mat(new Color(0.75f, 0.74f, 0.7f), 0f, 0f, 0.7f);
            Material gondola = Prim.Mat(new Color(0.85f, 0.86f, 0.86f), 0f, 0.2f, 0.4f);
            Material[] goods =
            {
                Prim.Mat(new Color(0.85f, 0.2f, 0.1f), 0.5f), Prim.Mat(new Color(0.1f, 0.4f, 0.85f), 0.5f), Prim.Mat(new Color(0.95f, 0.75f, 0.1f), 0.5f),
                Prim.Mat(new Color(0.8f, 0.82f, 0.85f), 0.3f, 1f, 0.8f), Prim.Mat(new Color(0.15f, 0.6f, 0.25f), 0.5f),
            };
            Material darkGlass = Prim.Mat(new Color(0.04f, 0.05f, 0.06f), 0f, 0f, 0.92f);
            Material cart = Prim.Mat(new Color(0.75f, 0.76f, 0.78f), 0f, 0.9f, 0.6f);

            float cx = StoreX - StoreDepth * 0.5f;
            // 建物の箱（正面以外）と、正面の壁（入口と窓の上・左右）
            // 建物の中身：入口の奥（売り場）は空けておく
            float inX = StoreX - 12f, back = StoreX - StoreDepth;
            Prim.Box("StoreBack", s, new Vector3((inX + back) * 0.5f, StoreH * 0.5f, 0f), new Vector3(inX - back, StoreH, StoreHalfW * 2f), wall);
            foreach (float side in new[] { -1f, 1f })
                Prim.Box("StoreSide", s, new Vector3((StoreX - 1f + inX) * 0.5f, StoreH * 0.5f, side * (StoreHalfW + 12f) * 0.5f), new Vector3(StoreX - 1f - inX, StoreH, StoreHalfW - 12f), wall);
            Prim.Box("StoreAboveFloor", s, new Vector3((StoreX - 1f + inX) * 0.5f, (4.7f + StoreH) * 0.5f, 0f), new Vector3(StoreX - 1f - inX, StoreH - 4.7f, 24f), wall);
            Prim.Box("Parapet", s, new Vector3(cx, StoreH + 0.4f, 0f), new Vector3(StoreDepth, 0.8f, StoreHalfW * 2f), wallDark);
            float fx = StoreX - 0.5f;   // 正面の壁の中心
            Prim.Box("FrontUpper", s, new Vector3(fx, (4.6f + StoreH) * 0.5f, 0f), new Vector3(1f, StoreH - 4.6f, StoreHalfW * 2f), wall);
            Prim.Box("FrontLeft", s, new Vector3(fx, 2.3f, -24f), new Vector3(1f, 4.6f, 24f), wall);
            Prim.Box("FrontRight", s, new Vector3(fx, 2.3f, 24f), new Vector3(1f, 4.6f, 24f), wall);
            // 看板の帯（オレンジ）と店名。ガレージの屋根の下からトラックの上越しに見える高さ（庇のすぐ上）に置く
            Prim.Box("SignBand", s, new Vector3(StoreX + 0.05f, 5.75f, 0f), new Vector3(0.12f, 1.7f, StoreHalfW * 2f), orange);
            Prim.Quad("SignText", s, new Vector3(StoreX + 0.12f, 5.75f, -2f), Quaternion.Euler(0f, -90f, 0f), 22f, 1.46f, sign);
            Prim.Quad("SubSign", s, new Vector3(StoreX + 0.12f, 5.75f, 22f), Quaternion.Euler(0f, -90f, 0f), 11f, 1.29f, sub);
            // 入口の庇
            Prim.Box("Canopy", s, new Vector3(StoreX + 1.6f, 4.75f, 0f), new Vector3(3.2f, 0.3f, 22f), wallDark);
            Prim.Box("CanopyEdge", s, new Vector3(StoreX + 3.2f, 4.75f, 0f), new Vector3(0.1f, 0.42f, 22f), orange);
            for (int k = -4; k <= 4; k++)
                Prim.Box("CanopyLight", s, new Vector3(StoreX + 1.8f, 4.59f, k * 2.4f), new Vector3(0.5f, 0.02f, 0.5f), ceilLight);

            // 入口（ガラス）と、その奥の明るい売り場
            for (int k = -6; k <= 6; k++)
                Prim.Box("Mullion", s, new Vector3(StoreX - 0.05f, 2.3f, k * 2f), new Vector3(0.12f, 4.6f, 0.1f), frame);
            Prim.Box("Transom", s, new Vector3(StoreX - 0.05f, 3.0f, 0f), new Vector3(0.12f, 0.1f, 24f), frame);
            Prim.Quad("EntranceGlass", s, new Vector3(StoreX - 0.05f, 2.3f, 0f), Quaternion.Euler(0f, -90f, 0f), 24f, 4.6f, glass);
            Prim.Box("AutoDoor", s, new Vector3(StoreX - 0.08f, 1.5f, 0f), new Vector3(0.06f, 3.0f, 0.06f), frame);
            float inBack = StoreX - 12f;
            Prim.Quad("InFloor", s, new Vector3(StoreX - 6f, 0.01f, 0f), Quaternion.Euler(90f, 0f, 0f), 12f, 24f, floorIn);
            Prim.Quad("InBack", s, new Vector3(inBack + 0.05f, 2.5f, 0f), Quaternion.Euler(0f, -90f, 0f), 24f, 5f, inside);
            Prim.Box("InSideL", s, new Vector3(StoreX - 6f, 2.5f, -12.05f), new Vector3(12f, 5f, 0.1f), inside);
            Prim.Box("InSideR", s, new Vector3(StoreX - 6f, 2.5f, 12.05f), new Vector3(12f, 5f, 0.1f), inside);
            Prim.Quad("InCeiling", s, new Vector3(StoreX - 6f, 4.6f, 0f), Quaternion.Euler(-90f, 0f, 0f), 12f, 24f, wall);
            for (int k = 0; k < 3; k++)
                for (int j = -2; j <= 2; j++)
                    Prim.Box("InLight", s, new Vector3(StoreX - 2.5f - k * 3.5f, 4.55f, j * 4.5f), new Vector3(0.3f, 0.04f, 2.4f), ceilLight);
            // 棚（ゴンドラ）：端の面に色とりどりの商品
            for (int j = -2; j <= 2; j++)
            {
                float z = j * 4.5f;
                Prim.Box("Gondola", s, new Vector3(StoreX - 6.5f, 0.95f, z), new Vector3(7f, 1.9f, 1.1f), gondola);
                for (int k = 0; k < 4; k++)
                    Prim.Box("Goods", s, new Vector3(StoreX - 2.98f, 0.35f + k * 0.42f, z), new Vector3(0.06f, 0.3f, 0.95f), goods[(j + 2 + k) % goods.Length]);
                Prim.Box("EndCap", s, new Vector3(StoreX - 2.96f, 2.1f, z), new Vector3(0.05f, 0.35f, 1.1f), orange);
            }
            Point(s, "StoreGlow", new Vector3(StoreX + 2.5f, 3.8f, 0f), new Color(1f, 0.95f, 0.85f), 20f, 14f, false);

            // 左右の窓（暗いガラスと、店のポスター）
            foreach (float side in new[] { -1f, 1f })
            {
                for (int k = 0; k < 3; k++)
                {
                    float z = side * (16f + k * 6f);
                    Prim.Box("Window", s, new Vector3(StoreX + 0.02f, 2.4f, z), new Vector3(0.05f, 2.8f, 5f), darkGlass);
                    Prim.Box("WindowFrame", s, new Vector3(StoreX + 0.04f, 2.4f, z), new Vector3(0.04f, 2.9f, 0.08f), frame);
                }
                Prim.Quad("PosterSale", s, new Vector3(StoreX + 0.08f, 2.6f, side * 16f), Quaternion.Euler(0f, -90f, 0f), 2.6f, 1.3f, sale);
                Prim.Quad("PosterNew", s, new Vector3(StoreX + 0.08f, 2.6f, side * 22f), Quaternion.Euler(0f, -90f, 0f), 2.6f, 0.8f, newArrival);
            }

            // 店の前：カート置き場・自販機・のぼり・パレット
            for (int k = 0; k < 6; k++) Cart(s, new Vector3(StoreX + 2.2f + k * 0.35f, 0f, -10.5f), cart);
            for (int k = 0; k < 3; k++)
                Prim.Box("Vending", s, new Vector3(StoreX + 0.55f, 0.95f, 13.2f + k * 1.05f), new Vector3(0.8f, 1.9f, 1f), goods[k == 1 ? 1 : 0]);
            Point(s, "VendingGlow", new Vector3(StoreX + 1.6f, 1.2f, 14.2f), new Color(0.85f, 0.92f, 1f), 5f, 2f, false);
            Material pole = Prim.Mat(new Color(0.85f, 0.85f, 0.85f), 0f, 0.5f, 0.5f);
            Material[] flags = { Prim.Mat(new Color(0.9f, 0.1f, 0.1f), 0.3f), Prim.Mat(new Color(0.95f, 0.8f, 0.1f), 0.3f), Prim.Mat(new Color(0.1f, 0.35f, 0.8f), 0.3f) };
            for (int k = 0; k < 6; k++)
            {
                float z = -22f + k * 3.2f + (k >= 3 ? 25f : 0f);
                Prim.Cylinder("NoboriPole", s, new Vector3(StoreX + 4.2f, 1.6f, z), 0.04f, 3.2f, pole);
                Prim.Box("Nobori", s, new Vector3(StoreX + 4.2f, 2.1f, z + 0.33f), new Vector3(0.01f, 2.0f, 0.6f), flags[k % flags.Length]);
            }
        }

        static void Cart(Transform parent, Vector3 at, Material m)
        {
            Transform c = new GameObject("Cart").transform;
            c.SetParent(parent, false);
            c.localPosition = at;
            Prim.Box("Basket", c, new Vector3(0f, 0.75f, 0f), new Vector3(0.5f, 0.45f, 0.85f), m);
            Prim.Box("Base", c, new Vector3(0f, 0.12f, 0f), new Vector3(0.5f, 0.04f, 0.8f), m);
            Prim.Box("Handle", c, new Vector3(0f, 1.0f, 0.45f), new Vector3(0.52f, 0.04f, 0.04f), m);
        }

        // =====================================================================
        // 駐車場（ガレージと店のあいだ）
        // =====================================================================
        static void Lot(Transform root)
        {
            Transform l = new GameObject("Lot").transform;
            l.SetParent(root, false);
            Material line = Prim.Mat(new Color(0.8f, 0.8f, 0.76f), 0f, 0f, 0.3f);
            Material pole = Prim.Mat(new Color(0.5f, 0.52f, 0.55f), 0f, 0.6f, 0.5f);
            Material led = Prim.Mat(new Color(0.9f, 0.95f, 1f), 3f);
            Material white = Prim.Mat(new Color(0.85f, 0.86f, 0.86f), 0f, 0.2f, 0.7f);
            Material tireM = Prim.Mat(new Color(0.04f, 0.04f, 0.04f));
            Material glassM = Prim.Mat(new Color(0.05f, 0.06f, 0.08f), 0f, 0f, 0.9f);

            // 店の前の駐車枠（入口の前は空ける）
            foreach (float side in new[] { -1f, 1f })
                for (int k = 0; k <= 7; k++)
                {
                    float z = side * (13f + k * 2.6f);
                    Prim.Box("Stall", l, new Vector3(StoreX + 8.5f, 0.005f, z), new Vector3(5f, 0.01f, 0.12f), line);
                }
            Prim.Box("CrossWalk", l, new Vector3(StoreX + 5.3f, 0.005f, 0f), new Vector3(0.3f, 0.01f, 20f), line);

            // 照明の柱（LED）
            foreach (float z in new[] { -18f, 18f })
            {
                float x = StoreX + 12f;
                Prim.Cylinder("LotPole", l, new Vector3(x, 4.5f, z), 0.22f, 9f, pole);
                Prim.Box("LotArm", l, new Vector3(x + 0.8f, 9f, z), new Vector3(1.6f, 0.12f, 0.12f), pole);
                Prim.Box("LotHead", l, new Vector3(x + 1.5f, 8.92f, z), new Vector3(0.7f, 0.12f, 0.4f), led);
                Point(l, "LotLight", new Vector3(x + 1.5f, 8.4f, z), new Color(0.88f, 0.94f, 1f), 24f, 12f, false);
            }

            // 停めてある白い軽トラ（-Z の枠）
            Transform kt = new GameObject("KeiTruck").transform;
            kt.SetParent(l, false);
            kt.localPosition = new Vector3(StoreX + 8.5f, 0f, -17f);
            kt.localRotation = Quaternion.Euler(0f, -90f, 0f);
            Prim.Box("Cab", kt, new Vector3(0f, 1.05f, 1.1f), new Vector3(1.45f, 1.2f, 1.2f), white);
            Prim.Box("Windshield", kt, new Vector3(0f, 1.35f, 1.71f), new Vector3(1.3f, 0.55f, 0.02f), glassM);
            Prim.Box("Bed", kt, new Vector3(0f, 0.6f, -0.75f), new Vector3(1.45f, 0.1f, 2.0f), white);
            Prim.Box("BedSideL", kt, new Vector3(-0.7f, 0.8f, -0.75f), new Vector3(0.05f, 0.35f, 2.0f), white);
            Prim.Box("BedSideR", kt, new Vector3(0.7f, 0.8f, -0.75f), new Vector3(0.05f, 0.35f, 2.0f), white);
            Prim.Box("Chassis", kt, new Vector3(0f, 0.45f, 0.2f), new Vector3(1.4f, 0.25f, 3.3f), white);
            foreach (Vector3 w in new[] { new Vector3(-0.62f, 0.27f, 1.1f), new Vector3(0.62f, 0.27f, 1.1f), new Vector3(-0.62f, 0.27f, -1.0f), new Vector3(0.62f, 0.27f, -1.0f) })
                Prim.Box("Wheel", kt, w, new Vector3(0.18f, 0.54f, 0.54f), tireM);
        }

        // =====================================================================
        // 資材置場（ガレージの +Z 側）
        // =====================================================================
        static void Yard(Transform root)
        {
            Transform y = new GameObject("Yard").transform;
            y.SetParent(root, false);
            Material tire = Prim.Mat(new Color(0.04f, 0.04f, 0.04f), 0f, 0f, 0.3f);
            Material pallet = Prim.Mat(new Color(0.55f, 0.43f, 0.28f), 0f, 0f, 0.15f);
            Material blueDrum = Prim.Mat(new Color(0.08f, 0.22f, 0.55f), 0f, 0.3f, 0.45f);
            Material redDrum = Prim.Mat(new Color(0.55f, 0.08f, 0.05f), 0f, 0.3f, 0.45f);
            Material fence = Prim.Mat(new Color(0.35f, 0.37f, 0.36f), 0f, 0.6f, 0.4f);
            Material tarp = Prim.Mat(new Color(0.1f, 0.25f, 0.55f), 0f, 0f, 0.35f);

            // タイヤの山（積み上げ）
            float[][] stacks = { new[] { -3f, 14f, 6f }, new[] { -1.9f, 14.2f, 4f }, new[] { -3f, 15.2f, 5f }, new[] { 2.5f, 15.5f, 3f } };
            foreach (float[] st in stacks)
                for (int k = 0; k < (int)st[2]; k++) Tire(y, new Vector3(st[0], 0.15f + k * 0.29f, st[1]), tire);
            // パレットの山とブルーシート
            for (int k = 0; k < 5; k++)
                Prim.Box("Pallet", y, new Vector3(1.0f, 0.08f + k * 0.15f, 18f), Quaternion.Euler(0f, k * 3f, 0f), new Vector3(1.1f, 0.13f, 1.1f), pallet);
            Prim.Box("Tarp", y, new Vector3(-0.8f, 0.6f, 19.2f), Quaternion.Euler(0f, 12f, 0f), new Vector3(2.0f, 1.2f, 1.6f), tarp);
            // ドラム缶
            Prim.Cylinder("Drum", y, new Vector3(4.2f, 0.45f, 13.8f), 0.6f, 0.9f, blueDrum);
            Prim.Cylinder("Drum", y, new Vector3(4.9f, 0.45f, 14.2f), 0.6f, 0.9f, redDrum);
            Prim.Cylinder("Drum", y, new Vector3(4.5f, 0.45f, 14.8f), 0.6f, 0.9f, blueDrum);
            // 資材置場の金網の柵
            for (int k = 0; k <= 8; k++)
                Prim.Cylinder("FencePost", y, new Vector3(-6f + k * 1.8f, 0.9f, 22f), 0.06f, 1.8f, fence);
            Prim.Box("FenceRail", y, new Vector3(1.2f, 1.78f, 22f), new Vector3(14.4f, 0.04f, 0.04f), fence);
            Prim.Box("FenceRail", y, new Vector3(1.2f, 0.2f, 22f), new Vector3(14.4f, 0.04f, 0.04f), fence);
        }

        // =====================================================================
        // 手前（+X）の通りと家並み（カメラを回したときに見える）
        // =====================================================================
        static void Street(Transform root)
        {
            Transform st = new GameObject("Street").transform;
            st.SetParent(root, false);
            Material road = Prim.Mat(new Color(0.08f, 0.08f, 0.085f), 0f, 0f, 0.5f);
            Material line = Prim.Mat(new Color(0.8f, 0.8f, 0.76f), 0f, 0f, 0.3f);
            Material pole = Prim.Mat(new Color(0.45f, 0.44f, 0.42f), 0f, 0f, 0.2f);
            Material wire = Prim.Mat(new Color(0.03f, 0.03f, 0.03f));
            Material lamp = Prim.Mat(new Color(1f, 0.85f, 0.62f), 3f);
            Material[] houseWall = { Prim.Mat(new Color(0.62f, 0.58f, 0.5f)), Prim.Mat(new Color(0.45f, 0.42f, 0.38f)), Prim.Mat(new Color(0.7f, 0.68f, 0.62f)) };
            Material[] roofs = { Prim.Mat(new Color(0.2f, 0.22f, 0.25f), 0f, 0.2f, 0.4f), Prim.Mat(new Color(0.35f, 0.15f, 0.1f), 0f, 0.2f, 0.4f) };
            Material win = Prim.Mat(new Color(1f, 0.8f, 0.5f), 1.6f);

            const float RoadX = 26f;
            Prim.Box("Road", st, new Vector3(RoadX, 0.004f, 0f), new Vector3(8f, 0.008f, 160f), road);
            for (int k = -16; k <= 16; k++)
                Prim.Box("CenterLine", st, new Vector3(RoadX, 0.01f, k * 5f), new Vector3(0.12f, 0.01f, 3f), line);

            // 電柱と電線
            float[] pz = { -45f, -20f, 5f, 30f, 55f };
            foreach (float z in pz)
            {
                Prim.Cylinder("UtilityPole", st, new Vector3(RoadX + 5f, 5f, z), 0.3f, 10f, pole);
                Prim.Box("CrossArm", st, new Vector3(RoadX + 5f, 9.2f, z), new Vector3(1.6f, 0.1f, 0.1f), pole);
                Prim.Box("PoleLamp", st, new Vector3(RoadX + 4.3f, 6.5f, z), new Vector3(0.5f, 0.12f, 0.25f), lamp);
                Point(st, "PoleLight", new Vector3(RoadX + 4.2f, 6.2f, z), new Color(1f, 0.82f, 0.6f), 14f, 5f, false);
            }
            for (int k = 0; k + 1 < pz.Length; k++)
                foreach (float dx in new[] { -0.7f, 0.7f })
                {
                    Vector3 a = new Vector3(RoadX + 5f + dx, 9.25f, pz[k]), b = new Vector3(RoadX + 5f + dx, 9.25f, pz[k + 1]);
                    Prim.Box("Wire", st, (a + b) * 0.5f - Vector3.up * 0.3f, new Vector3(0.025f, 0.025f, Vector3.Distance(a, b)), wire);
                }

            // 向かいの家並み（瓦・トタン屋根の家、窓明かり）
            System.Random r = new System.Random(21);
            for (float z = -60f; z < 60f;)
            {
                float w = 7f + (float)r.NextDouble() * 4f, d = 8f + (float)r.NextDouble() * 3f, h = 5.5f + (float)r.NextDouble() * 1.5f;
                if (r.NextDouble() < 0.35) h += 2.8f;
                float x = RoadX + 8f + d * 0.5f + (float)r.NextDouble();
                Transform hs = new GameObject("House").transform;
                hs.SetParent(st, false);
                hs.localPosition = new Vector3(x, 0f, z + w * 0.5f);
                Prim.Box("Wall", hs, new Vector3(0f, h * 0.5f, 0f), new Vector3(d, h, w), houseWall[r.Next(houseWall.Length)]);
                Material rf = roofs[r.Next(roofs.Length)];
                Prim.Box("RoofA", hs, new Vector3(-d * 0.25f, h + 0.55f, 0f), Quaternion.Euler(0f, 0f, 22f), new Vector3(d * 0.6f, 0.2f, w + 0.6f), rf);
                Prim.Box("RoofB", hs, new Vector3(d * 0.25f, h + 0.55f, 0f), Quaternion.Euler(0f, 0f, -22f), new Vector3(d * 0.6f, 0.2f, w + 0.6f), rf);
                int floors = h > 7f ? 2 : 1;
                for (int f = 0; f < floors; f++)
                    if (r.NextDouble() < 0.7)
                        Prim.Box("Window", hs, new Vector3(-d * 0.5f - 0.02f, 1.5f + f * 2.8f, ((float)r.NextDouble() - 0.5f) * (w - 2.5f)), new Vector3(0.04f, 1.0f, 1.4f), win);
                z += w + 0.8f + (float)r.NextDouble() * 1.5f;
            }
        }

        // =====================================================================
        // 遠く：店の奥のマンションと、山
        // =====================================================================
        static void Distant(Transform root)
        {
            Transform d = new GameObject("Distant").transform;
            d.SetParent(root, false);
            Material block = Prim.Mat(new Color(0.3f, 0.31f, 0.33f));
            Material win = Prim.Mat(new Color(1f, 0.85f, 0.6f), 1.4f);
            Material hill = Prim.Mat(new Color(0.06f, 0.08f, 0.07f));

            Vector3[] blocks = { new Vector3(-85f, 0f, -38f), new Vector3(-95f, 0f, 20f), new Vector3(-78f, 0f, 52f) };
            System.Random r = new System.Random(8);
            foreach (Vector3 b in blocks)
            {
                float h = 18f + (float)r.NextDouble() * 9f;
                Prim.Box("Mansion", d, b + new Vector3(0f, h * 0.5f, 0f), new Vector3(12f, h, 30f), block);
                for (int f = 0; f < (int)(h / 3f) - 1; f++)
                    for (int k = 0; k < 8; k++)
                        if (r.NextDouble() < 0.3)
                            Prim.Box("Window", d, b + new Vector3(6.02f, 2f + f * 3f, -12.5f + k * 3.5f), new Vector3(0.04f, 1.2f, 1.8f), win);
            }
            Prim.Sphere("Hill1", d, new Vector3(-320f, -30f, -60f), 300f, hill);
            Prim.Sphere("Hill2", d, new Vector3(-300f, -40f, 200f), 260f, hill);
            Prim.Sphere("Hill3", d, new Vector3(-280f, -45f, -280f), 240f, hill);
        }

        // =====================================================================
        // 道具
        // =====================================================================
        static void Glow(Material m, float emission)
        {
            if (!m.HasProperty("_EmissionColor")) return;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.white * emission);
            if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", m.mainTexture);
        }

        static void Point(Transform parent, string name, Vector3 pos, Color color, float range, float intensity, bool shadows)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        static Material TexMat(Texture2D tex, Texture2D normal, Color tint, float metallic, float smoothness, Vector2 tiling, float bump, bool glossFromAlpha)
        {
            Material m = Prim.MatTex(tex, tint, 0f, metallic, smoothness);
            m.mainTextureScale = tiling;
            if (normal != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", normal);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bump);
                m.EnableKeyword("_NORMALMAP");
            }
            if (glossFromAlpha && m.HasProperty("_SmoothnessTextureChannel"))
            {
                m.SetFloat("_SmoothnessTextureChannel", 1f);
                m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            }
            return m;
        }
    }
}
