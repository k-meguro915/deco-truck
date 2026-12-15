using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 車庫の建物の作り込み（エディターのメニューで車庫のシーンに置く：GarageDecorBuilder。ゲーム中には作らない）。
    ///   ・床：コンクリート（継ぎ目・油染み・タイヤの跡）　・壁：下は塗装したコンクリートの腰壁、上は波板
    ///   ・鉄骨の柱（根元に黄色と黒の縞）と、天井の梁・母屋（もや）、波板の天井
    ///   ・横の壁の高い所の窓（外は夜）、奥の壁のシャッターと鉄の扉・分電盤・配管、手前の壁の大きいシャッター 2 枚
    /// シーンに保存してある前の床・壁・天井（単色の箱）は隠し、同じ位置に作り直す（駐車枠の線はそのまま使う）。
    /// 部屋の大きさは GarageSceneBuilder の建物（幅 40m・奥行き 44m・高さ 12m、中心が原点）に合わせてある。
    /// </summary>
    public static class GarageInterior
    {
        const float HalfW = 19.8f;    // 壁の内側（左右）
        const float HalfD = 21.8f;    // 壁の内側（奥・手前）
        const float Ceil = 11.85f;    // 天井の下面
        const float WainH = 1.4f;     // 腰壁の高さ
        static readonly float[] ColZ = { -16f, -8f, 0f, 8f, 16f };     // 横の壁の柱と、天井の梁の位置
        static readonly float[] ColX = { -12f, -4f, 4f, 12f };          // 奥・手前の壁の柱

        public static void Build(Transform parent)
        {
            Transform root = new GameObject("GarageInterior").transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            HideOldShell();

            // ---- 材質 ----
            Material floor = TexMat(GarageTextures.Floor, GarageTextures.FloorNormal, Color.white, 0f, 1f, new Vector2(HalfW * 2f / 8f, HalfD * 2f / 8f), 1f, true);
            Material wallX = TexMat(GarageTextures.Corrugated, GarageTextures.CorrugatedNormal, new Color(0.7f, 0.71f, 0.7f), 0.25f, 0.38f, new Vector2(HalfD, (Ceil - WainH) / 2f), 1f, false);
            Material wallZ = TexMat(GarageTextures.Corrugated, GarageTextures.CorrugatedNormal, new Color(0.7f, 0.71f, 0.7f), 0.25f, 0.38f, new Vector2(HalfW, (Ceil - WainH) / 2f), 1f, false);
            Material ceil = TexMat(GarageTextures.Corrugated, GarageTextures.CorrugatedNormal, new Color(0.42f, 0.43f, 0.44f), 0.3f, 0.3f, new Vector2(HalfW, HalfD), 1f, false);
            Material wainX = TexMat(GarageTextures.Wainscot, null, new Color(0.4f, 0.46f, 0.44f), 0f, 0.25f, new Vector2(HalfD * 2f / 4f, WainH / 4f), 0f, false);
            Material wainZ = TexMat(GarageTextures.Wainscot, null, new Color(0.4f, 0.46f, 0.44f), 0f, 0.25f, new Vector2(HalfW * 2f / 4f, WainH / 4f), 0f, false);
            Material hazard = TexMat(GarageTextures.Hazard, null, Color.white, 0f, 0.3f, Vector2.one, 0f, false);
            Material steel = Prim.Mat(new Color(0.3f, 0.36f, 0.4f), 0f, 0.35f, 0.42f);         // 柱・梁の錆止めの上の塗装（青みの灰色）
            Material capMat = Prim.Mat(new Color(0.22f, 0.24f, 0.24f), 0f, 0.1f, 0.3f);       // 腰壁の上の見切り
            Material glass = Prim.Mat(new Color(0.02f, 0.026f, 0.04f), 0.6f, 0f, 0.95f);       // 夜の窓（外の暗い空がうっすら）
            Material frame = Prim.Mat(new Color(0.55f, 0.56f, 0.57f), 0f, 0.7f, 0.5f);         // アルミのサッシ
            Material shutterMat = TexMat(GarageTextures.Shutter, GarageTextures.ShutterNormal, new Color(0.66f, 0.68f, 0.7f), 0.55f, 0.45f, Vector2.one, 1f, false);
            Material door = Prim.Mat(new Color(0.32f, 0.38f, 0.44f), 0f, 0.3f, 0.45f);
            Material panel = Prim.Mat(new Color(0.72f, 0.73f, 0.7f), 0f, 0.2f, 0.4f);
            Material pipe = Prim.Mat(new Color(0.6f, 0.6f, 0.58f), 0f, 0.6f, 0.45f);
            Material red = Prim.Mat(new Color(0.6f, 0.05f, 0.04f), 0f, 0.1f, 0.6f);
            Material redLamp = Prim.Mat(new Color(1f, 0.1f, 0.06f), 3f);
            Material exitSign = Prim.Mat(new Color(0.1f, 0.85f, 0.35f), 2.5f);

            // ---- 床・壁・天井 ----
            Prim.Quad("GFloor", root, new Vector3(0f, 0f, 0f), Quaternion.Euler(90f, 0f, 0f), HalfW * 2f, HalfD * 2f, floor);
            Prim.Quad("GCeiling", root, new Vector3(0f, Ceil, 0f), Quaternion.Euler(-90f, 0f, 0f), HalfW * 2f, HalfD * 2f, ceil);
            float upH = Ceil - WainH, upY = WainH + upH * 0.5f;
            Prim.Quad("GWallBack", root, new Vector3(0f, upY, -HalfD), Quaternion.Euler(0f, 180f, 0f), HalfW * 2f, upH, wallZ);
            Prim.Quad("GWallFront", root, new Vector3(0f, upY, HalfD), Quaternion.identity, HalfW * 2f, upH, wallZ);
            Prim.Quad("GWallLeft", root, new Vector3(-HalfW, upY, 0f), Quaternion.Euler(0f, -90f, 0f), HalfD * 2f, upH, wallX);
            Prim.Quad("GWallRight", root, new Vector3(HalfW, upY, 0f), Quaternion.Euler(0f, 90f, 0f), HalfD * 2f, upH, wallX);

            // 腰壁（塗装したコンクリート）と、上の見切り
            const float wt = 0.16f;
            Prim.Box("GWainBack", root, new Vector3(0f, WainH * 0.5f, -HalfD + wt * 0.5f), new Vector3(HalfW * 2f, WainH, wt), wainZ);
            Prim.Box("GWainFront", root, new Vector3(0f, WainH * 0.5f, HalfD - wt * 0.5f), new Vector3(HalfW * 2f, WainH, wt), wainZ);
            Prim.Box("GWainLeft", root, new Vector3(-HalfW + wt * 0.5f, WainH * 0.5f, 0f), new Vector3(wt, WainH, HalfD * 2f), wainX);
            Prim.Box("GWainRight", root, new Vector3(HalfW - wt * 0.5f, WainH * 0.5f, 0f), new Vector3(wt, WainH, HalfD * 2f), wainX);
            Prim.Box("GWainCap", root, new Vector3(0f, WainH, -HalfD + wt * 0.5f), new Vector3(HalfW * 2f, 0.05f, wt + 0.04f), capMat);
            Prim.Box("GWainCap", root, new Vector3(0f, WainH, HalfD - wt * 0.5f), new Vector3(HalfW * 2f, 0.05f, wt + 0.04f), capMat);
            Prim.Box("GWainCap", root, new Vector3(-HalfW + wt * 0.5f, WainH, 0f), new Vector3(wt + 0.04f, 0.05f, HalfD * 2f), capMat);
            Prim.Box("GWainCap", root, new Vector3(HalfW - wt * 0.5f, WainH, 0f), new Vector3(wt + 0.04f, 0.05f, HalfD * 2f), capMat);

            // ---- 鉄骨：柱（H 形鋼）・根元の縞・天井の梁と母屋 ----
            foreach (float z in ColZ)
            {
                Column(root, new Vector3(-HalfW + 0.25f, 0f, z), true, steel, hazard);
                Column(root, new Vector3(HalfW - 0.25f, 0f, z), true, steel, hazard);
                // 梁（左右の柱をつなぐ H 形鋼）
                Prim.Box("GBeamWeb", root, new Vector3(0f, Ceil - 0.45f, z), new Vector3(HalfW * 2f, 0.7f, 0.03f), steel);
                Prim.Box("GBeamFlange", root, new Vector3(0f, Ceil - 0.8f, z), new Vector3(HalfW * 2f, 0.03f, 0.3f), steel);
                Prim.Box("GBeamFlange", root, new Vector3(0f, Ceil - 0.1f, z), new Vector3(HalfW * 2f, 0.03f, 0.3f), steel);
            }
            foreach (float x in ColX)
            {
                Column(root, new Vector3(x, 0f, -HalfD + 0.25f), false, steel, hazard);
                Column(root, new Vector3(x, 0f, HalfD - 0.25f), false, steel, hazard);
            }
            for (float x = -17.5f; x <= 17.6f; x += 2.5f)
                Prim.Box("GPurlin", root, new Vector3(x, Ceil - 0.12f, 0f), new Vector3(0.1f, 0.2f, HalfD * 2f), steel);

            // ---- 横の壁の高い所の窓（柱と柱のあいだ）----
            for (int i = 0; i + 1 < ColZ.Length; i++)
            {
                float z0 = ColZ[i] + 0.6f, z1 = ColZ[i + 1] - 0.6f;
                for (int side = -1; side <= 1; side += 2)
                    Window(root, side, (z0 + z1) * 0.5f, z1 - z0, glass, frame);
            }

            // ---- 奥の壁：シャッター・鉄の扉・非常口の明かり・分電盤・消火器・配管 ----
            Shutter(root, new Vector3(9f, 0f, -HalfD + 0.22f), Quaternion.Euler(0f, 180f, 0f), 7f, 6.5f, shutterMat, steel);
            // 鉄の扉と枠
            Vector3 dp = new Vector3(-8f, 1.05f, -HalfD + 0.2f);
            Prim.Box("GDoorFrame", root, dp, new Vector3(1.2f, 2.2f, 0.06f), frame);
            Prim.Box("GDoor", root, dp + new Vector3(0f, -0.02f, 0.03f), new Vector3(1.0f, 2.08f, 0.04f), door);
            Prim.Box("GDoorKnob", root, dp + new Vector3(-0.38f, -0.05f, 0.08f), new Vector3(0.12f, 0.03f, 0.05f), pipe);
            Prim.Box("GExitSign", root, new Vector3(-8f, 2.45f, -HalfD + 0.25f), new Vector3(0.5f, 0.2f, 0.06f), exitSign);
            // 分電盤と配管（壁を横に走って、分電盤へ降りる）
            Prim.Box("GPanel", root, new Vector3(-11.5f, 2.1f, -HalfD + 0.3f), new Vector3(0.9f, 1.2f, 0.25f), panel);
            Prim.Box("GConduit", root, new Vector3(0f, 4.3f, -HalfD + 0.18f), new Vector3(HalfW * 2f - 0.4f, 0.08f, 0.08f), pipe);
            Prim.Box("GConduit", root, new Vector3(0f, 4.5f, -HalfD + 0.18f), new Vector3(HalfW * 2f - 0.4f, 0.06f, 0.06f), pipe);
            Prim.Box("GConduitDrop", root, new Vector3(-11.5f, 3.5f, -HalfD + 0.18f), new Vector3(0.08f, 1.6f, 0.08f), pipe);
            // 消火器（赤い筒と、上の赤い表示灯）
            Prim.Cylinder("GExtinguisher", root, new Vector3(-5.6f, 0.32f, -HalfD + 0.3f), 0.18f, 0.6f, red);
            Prim.Box("GExtLamp", root, new Vector3(-5.6f, 1.75f, -HalfD + 0.22f), new Vector3(0.12f, 0.12f, 0.06f), redLamp);
            Prim.Cylinder("GExtinguisher", root, new Vector3(HalfW - 0.35f, 0.32f, 4f), 0.18f, 0.6f, red);
            Prim.Box("GExtLamp", root, new Vector3(HalfW - 0.24f, 1.75f, 4f), new Vector3(0.06f, 0.12f, 0.12f), redLamp);

            // ---- 手前の壁：大きいシャッター 2 枚 ----
            Shutter(root, new Vector3(-7f, 0f, HalfD - 0.22f), Quaternion.identity, 8f, 7f, shutterMat, steel);
            Shutter(root, new Vector3(7f, 0f, HalfD - 0.22f), Quaternion.identity, 8f, 7f, shutterMat, steel);
        }

        /// <summary>シーンに保存してある前の床・壁・天井（単色の箱）を隠す。</summary>
        static void HideOldShell()
        {
            GameObject b = GameObject.Find("GarageBuilding");
            if (b == null) return;
            foreach (string n in new[] { "Floor", "WallBack", "WallLeft", "WallRight", "Ceiling" })
            {
                Transform t = b.transform.Find(n);
                if (t != null) t.gameObject.SetActive(false);
            }
        }

        /// <summary>柱（H 形鋼）。alongZ なら左右の壁の柱（フランジが壁と平行）。根元 1m に黄色と黒の縞を巻く。</summary>
        static void Column(Transform root, Vector3 b, bool alongZ, Material steel, Material hazard)
        {
            float h = Ceil;
            Vector3 c = b + Vector3.up * (h * 0.5f);
            if (alongZ)
            {
                Prim.Box("GColFlange", root, c + new Vector3(-0.17f, 0f, 0f), new Vector3(0.03f, h, 0.36f), steel);
                Prim.Box("GColFlange", root, c + new Vector3(0.17f, 0f, 0f), new Vector3(0.03f, h, 0.36f), steel);
                Prim.Box("GColWeb", root, c, new Vector3(0.34f, h, 0.025f), steel);
            }
            else
            {
                Prim.Box("GColFlange", root, c + new Vector3(0f, 0f, -0.17f), new Vector3(0.36f, h, 0.03f), steel);
                Prim.Box("GColFlange", root, c + new Vector3(0f, 0f, 0.17f), new Vector3(0.36f, h, 0.03f), steel);
                Prim.Box("GColWeb", root, c, new Vector3(0.025f, h, 0.34f), steel);
            }
            Prim.Box("GColGuard", root, b + Vector3.up * 0.5f, new Vector3(0.42f, 1.0f, 0.42f), hazard);
        }

        /// <summary>横の壁の高い所の横長の窓（side -1 左・1 右）。</summary>
        static void Window(Transform root, int side, float z, float len, Material glass, Material frame)
        {
            float x = side * (HalfW - 0.03f);
            const float y = 9.1f, h = 1.5f;
            Quaternion r = Quaternion.Euler(0f, side < 0 ? -90f : 90f, 0f);
            Prim.Quad("GWindow", root, new Vector3(x, y, z), r, len, h, glass);
            float fx = side * (HalfW - 0.06f);
            Prim.Box("GSash", root, new Vector3(fx, y + h * 0.5f, z), new Vector3(0.08f, 0.06f, len + 0.06f), frame);
            Prim.Box("GSash", root, new Vector3(fx, y - h * 0.5f, z), new Vector3(0.08f, 0.06f, len + 0.06f), frame);
            int n = Mathf.Max(2, Mathf.RoundToInt(len / 1.8f));
            for (int i = 0; i <= n; i++)
                Prim.Box("GSash", root, new Vector3(fx, y, z - len * 0.5f + len * i / n), new Vector3(0.08f, h, 0.05f), frame);
        }

        /// <summary>シャッター（板の面・両側のレール・上の巻き取りの箱・下の座板）。b は下の真ん中。rot は部屋の内側を向く向き。</summary>
        static void Shutter(Transform root, Vector3 b, Quaternion rot, float w, float h, Material mat, Material steel)
        {
            Material m = new Material(mat);
            m.mainTextureScale = new Vector2(w / 2f, h / 2f);
            Prim.Quad("GShutter", root, b + Vector3.up * (h * 0.5f), rot, w, h, m);
            Vector3 right = rot * Vector3.right, inward = rot * Vector3.back;
            for (int s = -1; s <= 1; s += 2)
                Prim.Box("GShutterRail", root, b + right * (s * (w * 0.5f + 0.06f)) + Vector3.up * (h * 0.5f) + inward * 0.04f, rot, new Vector3(0.14f, h, 0.14f), steel);
            Prim.Box("GShutterBox", root, b + Vector3.up * (h + 0.4f) + inward * 0.25f, rot, new Vector3(w + 0.5f, 0.8f, 0.55f), steel);
            Prim.Box("GShutterBar", root, b + Vector3.up * 0.04f + inward * 0.03f, rot, new Vector3(w, 0.08f, 0.06f), steel);
        }

        /// <summary>絵の付いた材質。glossFromAlpha なら絵の a をつや（smoothness に掛ける）として使う。</summary>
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
