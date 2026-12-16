using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 車庫の建物（トラック 1 台分のガレージ）の作り込み（エディターのメニューで車庫のシーンに置く：GarageDecorBuilder。ゲーム中には作らない）。
    ///   ・前（+Z）は大きく開いたシャッターの口で、外の前庭と道路が見える（外は GarageExterior）
    ///   ・床：コンクリート（継ぎ目・油染み・タイヤの跡）　・壁：下は塗装したコンクリートの腰壁、上は波板
    ///   ・鉄骨の柱（根元に黄色と黒の縞）と、天井の梁・母屋（もや）、波板の天井。横の壁の高い所に窓
    ///   ・奥の壁に鉄の扉・非常口の明かり・分電盤・配管・消火器。前の口の上に、巻き上げたシャッターの箱
    ///   ・外側の壁と屋根（外から見たときの面）も作る
    /// 横・奥の壁と屋根は、外から見るカメラ（カスタマイズの横・後ろ・上の視点）の邪魔になるので、
    /// まとまり（SideLeft・SideRight・Back・Roof）ごとに GarageWallHider がカメラの側のものを隠す（影は残す）。
    /// トラックは原点に、前を +Z に向けて置く（長さ 10m・幅 2.5m。前の端は z ≒ 5.2）。
    /// </summary>
    public static class GarageInterior
    {
        public const float HalfW = 3.6f;      // 壁の内側（左右）
        public const float BackZ = -7.0f;     // 奥の壁の内側
        public const float FrontZ = 6.2f;     // 前の口（シャッターの位置）
        public const float Ceil = 5.4f;       // 天井の下面
        public const float RoofTop = 5.8f;    // 屋根の上面
        public const float OpenH = 4.7f;      // 前の口の高さ
        public const float Wall = 0.2f;       // 壁の厚さ
        const float WainH = 1.2f;             // 腰壁の高さ
        static readonly float[] ColZ = { BackZ + 0.25f, -0.4f, FrontZ - 0.25f };   // 横の壁の柱と、天井の梁の位置

        public static void Build(Transform parent)
        {
            Transform root = new GameObject("GarageInterior").transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            HideOldShell();

            Transform left = Group(root, "SideLeft"), right = Group(root, "SideRight"), back = Group(root, "Back"), roof = Group(root, "Roof");
            Transform front = Group(root, "Front"), floorG = Group(root, "Floor");

            float depth = FrontZ - BackZ, midZ = (FrontZ + BackZ) * 0.5f;
            float upH = Ceil - WainH, upY = WainH + upH * 0.5f;

            // ---- 材質 ----
            Material floor = TexMat(GarageTextures.Floor, GarageTextures.FloorNormal, Color.white, 0f, 1f, new Vector2(HalfW * 2f / 8f, depth / 8f), 1f, true);
            Material wallX = TexMat(GarageTextures.Corrugated, GarageTextures.CorrugatedNormal, new Color(0.7f, 0.71f, 0.7f), 0.25f, 0.38f, new Vector2(depth * 0.5f, upH / 2f), 1f, false);
            Material wallZ = TexMat(GarageTextures.Corrugated, GarageTextures.CorrugatedNormal, new Color(0.7f, 0.71f, 0.7f), 0.25f, 0.38f, new Vector2(HalfW, upH / 2f), 1f, false);
            Material ceil = TexMat(GarageTextures.Corrugated, GarageTextures.CorrugatedNormal, new Color(0.42f, 0.43f, 0.44f), 0.3f, 0.3f, new Vector2(HalfW, depth * 0.5f), 1f, false);
            Material wainX = TexMat(GarageTextures.Wainscot, null, new Color(0.4f, 0.46f, 0.44f), 0f, 0.25f, new Vector2(depth / 4f, WainH / 4f), 0f, false);
            Material wainZ = TexMat(GarageTextures.Wainscot, null, new Color(0.4f, 0.46f, 0.44f), 0f, 0.25f, new Vector2(HalfW * 2f / 4f, WainH / 4f), 0f, false);
            // 外壁：青みの灰色に塗った波板（夜の外から見て、建物の形がわかる程度の明るさ）
            Material outX = TexMat(GarageTextures.Corrugated, GarageTextures.CorrugatedNormal, new Color(0.36f, 0.42f, 0.48f), 0.2f, 0.45f, new Vector2(depth * 0.5f, RoofTop / 2f), 1f, false);
            Material outZ = TexMat(GarageTextures.Corrugated, GarageTextures.CorrugatedNormal, new Color(0.36f, 0.42f, 0.48f), 0.2f, 0.45f, new Vector2(HalfW + Wall, RoofTop / 2f), 1f, false);
            Material outRoof = TexMat(GarageTextures.Corrugated, GarageTextures.CorrugatedNormal, new Color(0.3f, 0.32f, 0.34f), 0.3f, 0.5f, new Vector2(HalfW + Wall, depth * 0.5f), 1f, false);
            Material hazard = TexMat(GarageTextures.Hazard, null, Color.white, 0f, 0.3f, Vector2.one, 0f, false);
            Material steel = Prim.Mat(new Color(0.3f, 0.36f, 0.4f), 0f, 0.35f, 0.42f);         // 柱・梁の錆止めの上の塗装（青みの灰色）
            Material capMat = Prim.Mat(new Color(0.22f, 0.24f, 0.24f), 0f, 0.1f, 0.3f);       // 腰壁の上の見切り・笠木
            Material glass = Prim.Mat(new Color(0.02f, 0.026f, 0.04f), 0.6f, 0f, 0.95f);       // 夜の窓
            Material frame = Prim.Mat(new Color(0.55f, 0.56f, 0.57f), 0f, 0.7f, 0.5f);         // アルミのサッシ
            Material shutterMat = TexMat(GarageTextures.Shutter, GarageTextures.ShutterNormal, new Color(0.66f, 0.68f, 0.7f), 0.55f, 0.45f, Vector2.one, 1f, false);
            Material door = Prim.Mat(new Color(0.32f, 0.38f, 0.44f), 0f, 0.3f, 0.45f);
            Material panel = Prim.Mat(new Color(0.72f, 0.73f, 0.7f), 0f, 0.2f, 0.4f);
            Material pipe = Prim.Mat(new Color(0.6f, 0.6f, 0.58f), 0f, 0.6f, 0.45f);
            Material red = Prim.Mat(new Color(0.6f, 0.05f, 0.04f), 0f, 0.1f, 0.6f);
            Material redLamp = Prim.Mat(new Color(1f, 0.1f, 0.06f), 3f);
            Material exitSign = Prim.Mat(new Color(0.1f, 0.85f, 0.35f), 2.5f);
            Material stripe = Prim.Mat(new Color(0.6f, 0.46f, 0.07f), 0f, 0f, 0.3f);            // 駐車枠の黄色い線

            // ---- 床・天井・内側の壁 ----
            Prim.Quad("GFloor", floorG, new Vector3(0f, 0f, midZ), Quaternion.Euler(90f, 0f, 0f), HalfW * 2f, depth, floor);
            for (int s = -1; s <= 1; s += 2)
                Prim.Box("GParkLine", floorG, new Vector3(s * 1.75f, 0.004f, midZ + 0.3f), new Vector3(0.12f, 0.008f, depth - 1.2f), stripe);
            Prim.Quad("GCeiling", roof, new Vector3(0f, Ceil, midZ), Quaternion.Euler(-90f, 0f, 0f), HalfW * 2f, depth, ceil);
            Prim.Quad("GWallBack", back, new Vector3(0f, upY, BackZ), Quaternion.Euler(0f, 180f, 0f), HalfW * 2f, upH, wallZ);
            Prim.Quad("GWallLeft", left, new Vector3(-HalfW, upY, midZ), Quaternion.Euler(0f, -90f, 0f), depth, upH, wallX);
            Prim.Quad("GWallRight", right, new Vector3(HalfW, upY, midZ), Quaternion.Euler(0f, 90f, 0f), depth, upH, wallX);
            // 前の口の上の壁（内側の面）
            float headH = Ceil - OpenH;
            Prim.Quad("GWallFrontHead", front, new Vector3(0f, OpenH + headH * 0.5f, FrontZ), Quaternion.identity, HalfW * 2f, headH, wallZ);

            // 腰壁（塗装したコンクリート）と、上の見切り
            const float wt = 0.16f;
            Prim.Box("GWainBack", back, new Vector3(0f, WainH * 0.5f, BackZ + wt * 0.5f), new Vector3(HalfW * 2f, WainH, wt), wainZ);
            Prim.Box("GWainLeft", left, new Vector3(-HalfW + wt * 0.5f, WainH * 0.5f, midZ), new Vector3(wt, WainH, depth), wainX);
            Prim.Box("GWainRight", right, new Vector3(HalfW - wt * 0.5f, WainH * 0.5f, midZ), new Vector3(wt, WainH, depth), wainX);
            Prim.Box("GWainCap", back, new Vector3(0f, WainH, BackZ + wt * 0.5f), new Vector3(HalfW * 2f, 0.05f, wt + 0.04f), capMat);
            Prim.Box("GWainCap", left, new Vector3(-HalfW + wt * 0.5f, WainH, midZ), new Vector3(wt + 0.04f, 0.05f, depth), capMat);
            Prim.Box("GWainCap", right, new Vector3(HalfW - wt * 0.5f, WainH, midZ), new Vector3(wt + 0.04f, 0.05f, depth), capMat);

            // ---- 外側の面（外から見たときの壁・屋根）。内側からは裏なので見えない ----
            float ox = HalfW + Wall, ozb = BackZ - Wall, oz = FrontZ + 0.02f;
            float outDepth = oz - ozb, outMid = (oz + ozb) * 0.5f;
            Prim.Quad("GOutLeft", left, new Vector3(-ox, RoofTop * 0.5f, outMid), Quaternion.Euler(0f, 90f, 0f), outDepth, RoofTop, outX);
            Prim.Quad("GOutRight", right, new Vector3(ox, RoofTop * 0.5f, outMid), Quaternion.Euler(0f, -90f, 0f), outDepth, RoofTop, outX);
            Prim.Quad("GOutBack", back, new Vector3(0f, RoofTop * 0.5f, ozb), Quaternion.identity, ox * 2f, RoofTop, outZ);
            Prim.Quad("GOutRoof", roof, new Vector3(0f, RoofTop, outMid), Quaternion.Euler(90f, 0f, 0f), ox * 2f, outDepth, outRoof);
            // 前の面：口の上の外壁と、両わきの壁の厚み（柱の見付け）
            Prim.Quad("GOutFrontHead", front, new Vector3(0f, OpenH + (RoofTop - OpenH) * 0.5f, oz), Quaternion.Euler(0f, 180f, 0f), ox * 2f, RoofTop - OpenH, outZ);
            for (int s = -1; s <= 1; s += 2)
                Prim.Box("GFrontJamb", s < 0 ? left : right, new Vector3(s * (HalfW + Wall * 0.5f), RoofTop * 0.5f, FrontZ - 0.1f), new Vector3(Wall + 0.02f, RoofTop, 0.24f), steel);
            Prim.Box("GFrontLintel", front, new Vector3(0f, OpenH + 0.12f, FrontZ - 0.05f), new Vector3(HalfW * 2f + 0.1f, 0.24f, 0.3f), steel);
            // 屋根のふち（笠木）と、前の雨どい
            Prim.Box("GCoping", front, new Vector3(0f, RoofTop + 0.05f, oz + 0.04f), new Vector3(ox * 2f + 0.1f, 0.12f, 0.1f), capMat);
            Prim.Box("GGutter", front, new Vector3(0f, RoofTop - 0.08f, oz + 0.12f), new Vector3(ox * 2f + 0.1f, 0.12f, 0.14f), pipe);
            Prim.Box("GDownpipe", right, new Vector3(ox + 0.08f, RoofTop * 0.5f, oz + 0.05f), new Vector3(0.1f, RoofTop, 0.1f), pipe);

            // ---- 鉄骨：柱（H 形鋼）・根元の縞・天井の梁と母屋 ----
            foreach (float z in ColZ)
            {
                Column(left, new Vector3(-HalfW + 0.22f, 0f, z), steel, hazard);
                Column(right, new Vector3(HalfW - 0.22f, 0f, z), steel, hazard);
                Prim.Box("GBeamWeb", roof, new Vector3(0f, Ceil - 0.25f, z), new Vector3(HalfW * 2f, 0.4f, 0.03f), steel);
                Prim.Box("GBeamFlange", roof, new Vector3(0f, Ceil - 0.45f, z), new Vector3(HalfW * 2f, 0.03f, 0.2f), steel);
                Prim.Box("GBeamFlange", roof, new Vector3(0f, Ceil - 0.05f, z), new Vector3(HalfW * 2f, 0.03f, 0.2f), steel);
            }
            for (float x = -2.4f; x <= 2.41f; x += 2.4f)
                Prim.Box("GPurlin", roof, new Vector3(x, Ceil - 0.08f, midZ), new Vector3(0.08f, 0.14f, depth), steel);

            // ---- 横の壁の高い所の窓（柱と柱のあいだ）----
            for (int i = 0; i + 1 < ColZ.Length; i++)
            {
                float z0 = ColZ[i] + 0.5f, z1 = ColZ[i + 1] - 0.5f;
                Window(left, -1, (z0 + z1) * 0.5f, z1 - z0, glass, frame);
                Window(right, 1, (z0 + z1) * 0.5f, z1 - z0, glass, frame);
            }

            // ---- 奥の壁：鉄の扉・非常口の明かり・分電盤・配管・消火器 ----
            Vector3 dp = new Vector3(-2.1f, 1.05f, BackZ + 0.2f);
            Prim.Box("GDoorFrame", back, dp, new Vector3(1.2f, 2.2f, 0.06f), frame);
            Prim.Box("GDoor", back, dp + new Vector3(0f, -0.02f, 0.03f), new Vector3(1.0f, 2.08f, 0.04f), door);
            Prim.Box("GDoorKnob", back, dp + new Vector3(0.38f, -0.05f, 0.08f), new Vector3(0.12f, 0.03f, 0.05f), pipe);
            Prim.Box("GExitSign", back, new Vector3(-2.1f, 2.45f, BackZ + 0.25f), new Vector3(0.5f, 0.2f, 0.06f), exitSign);
            Prim.Box("GPanel", back, new Vector3(0.4f, 2.0f, BackZ + 0.3f), new Vector3(0.8f, 1.1f, 0.25f), panel);
            Prim.Box("GConduit", back, new Vector3(0f, 3.6f, BackZ + 0.18f), new Vector3(HalfW * 2f - 0.4f, 0.08f, 0.08f), pipe);
            Prim.Box("GConduit", back, new Vector3(0f, 3.8f, BackZ + 0.18f), new Vector3(HalfW * 2f - 0.4f, 0.06f, 0.06f), pipe);
            Prim.Box("GConduitDrop", back, new Vector3(0.4f, 3.05f, BackZ + 0.18f), new Vector3(0.08f, 1.0f, 0.08f), pipe);
            Prim.Cylinder("GExtinguisher", back, new Vector3(-0.9f, 0.32f, BackZ + 0.3f), 0.18f, 0.6f, red);
            Prim.Box("GExtLamp", back, new Vector3(-0.9f, 1.75f, BackZ + 0.22f), new Vector3(0.12f, 0.12f, 0.06f), redLamp);

            // ---- 前の口：巻き上げたシャッター（上の箱・両側のレール・座板）----
            OpenShutter(front, new Vector3(0f, 0f, FrontZ - 0.18f), HalfW * 2f - 0.3f, OpenH, shutterMat, steel);

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;   // 板の壁・屋根も、外の月明かりの影を落とす

            // ---- 外から見るカメラの側の壁・屋根を隠す ----
            GarageWallHider hider = root.gameObject.AddComponent<GarageWallHider>();
            hider.groups = new[] { left, right, back, roof };
            hider.planePoints = new[] { new Vector3(-HalfW, 0f, 0f), new Vector3(HalfW, 0f, 0f), new Vector3(0f, 0f, BackZ), new Vector3(0f, Ceil, 0f) };
            hider.planeNormals = new[] { Vector3.left, Vector3.right, Vector3.back, Vector3.up };
        }

        static Transform Group(Transform root, string name)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        /// <summary>シーンに保存してある前の床・壁・天井・駐車枠の線（単色の箱）を隠す。</summary>
        static void HideOldShell()
        {
            GameObject b = GameObject.Find("GarageBuilding");
            if (b == null) return;
            foreach (string n in new[] { "Floor", "WallBack", "WallLeft", "WallRight", "Ceiling", "LineL", "LineR" })
            {
                Transform t = b.transform.Find(n);
                if (t != null) t.gameObject.SetActive(false);
            }
        }

        /// <summary>横の壁の柱（H 形鋼。フランジが壁と平行）。根元 1m に黄色と黒の縞を巻く。</summary>
        static void Column(Transform root, Vector3 b, Material steel, Material hazard)
        {
            float h = Ceil;
            Vector3 c = b + Vector3.up * (h * 0.5f);
            Prim.Box("GColFlange", root, c + new Vector3(-0.12f, 0f, 0f), new Vector3(0.025f, h, 0.26f), steel);
            Prim.Box("GColFlange", root, c + new Vector3(0.12f, 0f, 0f), new Vector3(0.025f, h, 0.26f), steel);
            Prim.Box("GColWeb", root, c, new Vector3(0.24f, h, 0.02f), steel);
            Prim.Box("GColGuard", root, b + Vector3.up * 0.5f, new Vector3(0.3f, 1.0f, 0.3f), hazard);
        }

        /// <summary>横の壁の高い所の横長の窓（side -1 左・1 右）。</summary>
        static void Window(Transform root, int side, float z, float len, Material glass, Material frame)
        {
            float x = side * (HalfW - 0.03f);
            const float y = 3.95f, h = 0.9f;
            Quaternion r = Quaternion.Euler(0f, side < 0 ? -90f : 90f, 0f);
            Prim.Quad("GWindow", root, new Vector3(x, y, z), r, len, h, glass);
            float fx = side * (HalfW - 0.06f);
            Prim.Box("GSash", root, new Vector3(fx, y + h * 0.5f, z), new Vector3(0.08f, 0.06f, len + 0.06f), frame);
            Prim.Box("GSash", root, new Vector3(fx, y - h * 0.5f, z), new Vector3(0.08f, 0.06f, len + 0.06f), frame);
            int n = Mathf.Max(2, Mathf.RoundToInt(len / 1.6f));
            for (int i = 0; i <= n; i++)
                Prim.Box("GSash", root, new Vector3(fx, y, z - len * 0.5f + len * i / n), new Vector3(0.08f, h, 0.05f), frame);
            // 外から見た窓（外側の壁の面の少し外）
            float ox = side * (HalfW + Wall + 0.01f);
            Prim.Quad("GWindowOut", root, new Vector3(ox, y, z), Quaternion.Euler(0f, side < 0 ? 90f : -90f, 0f), len, h, glass);
        }

        /// <summary>巻き上げて開けたシャッター：口の上の巻き取りの箱と、両側のレール、上に上がった座板。b は口の下の真ん中。</summary>
        static void OpenShutter(Transform root, Vector3 b, float w, float h, Material mat, Material steel)
        {
            Material m = new Material(mat);
            m.mainTextureScale = new Vector2(w / 2f, 0.25f);
            // 少しだけ見えている板（巻き残り）。外から見える向き
            Prim.Quad("GShutter", root, b + Vector3.up * (h - 0.12f), Quaternion.Euler(0f, 180f, 0f), w, 0.24f, m);
            for (int s = -1; s <= 1; s += 2)
                Prim.Box("GShutterRail", root, b + Vector3.right * (s * (w * 0.5f + 0.06f)) + Vector3.up * (h * 0.5f), new Vector3(0.12f, h, 0.12f), steel);
            Prim.Box("GShutterBox", root, b + Vector3.up * (h + 0.3f) + Vector3.back * 0.25f, new Vector3(w + 0.4f, 0.6f, 0.5f), steel);
            Prim.Box("GShutterBar", root, b + Vector3.up * (h - 0.25f), new Vector3(w, 0.07f, 0.06f), steel);
        }

        /// <summary>絵の付いた材質。glossFromAlpha なら絵の a をつや（smoothness に掛ける）として使う。</summary>
        internal static Material TexMat(Texture2D tex, Texture2D normal, Color tint, float metallic, float smoothness, Vector2 tiling, float bump, bool glossFromAlpha)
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
