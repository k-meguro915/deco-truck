using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 車庫の小物（エディターのメニューで車庫のシーンに置く：GarageDecorBuilder。ゲーム中には作らない）。トラックの置き場所（x ±3m・z ±8m）とカメラの通り道はあける。
    ///   左の壁（いつもの視点で見える側）：作業台と有孔ボード（工具）、赤い工具ワゴン、デコトラの替えのパーツの棚（マーカーランプ・メッキ）、
    ///     タイヤの山、コンプレッサーとホースリール、緑十字の安全旗
    ///   奥の壁：パレットと段ボール、ドラム缶、コーン　　右の壁：自動販売機（明かり）、ベンチ、ロッカー
    /// 作業台は +X の壁に、棚は -Z の壁に、自動販売機・ベンチ・ロッカーは -X の壁に置く形で作り、At で向きを変えて置く。
    ///   床：ガレージジャッキ、オイルの缶
    /// 位置は GarageInterior の部屋（幅 40m・奥行き 44m）に合わせてある。トラックは原点で +Z（カメラ側）を向く。
    /// </summary>
    public static class GarageProps
    {
        static Material Mat(float r, float g, float b, float metal = 0f, float smooth = 0.35f) { return Prim.Mat(new Color(r, g, b), 0f, metal, smooth); }
        static Material Glow(float r, float g, float b, float e) { return Prim.Mat(new Color(r, g, b), e); }

        public static void Build(Transform parent)
        {
            Transform root = new GameObject("GarageProps").transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            // 左の壁（-X）：いつもの視点でトラックの右奥に見える側。作業の場所をこちらに集める
            Workbench(At(root, new Vector3(-19.6f, 0f, -4f), 180f), Vector3.zero);
            ToolCart(root, new Vector3(-17.4f, 0f, -0.9f), 20f);
            PartsShelf(At(root, new Vector3(-19.3f, 0f, -12f), 90f), Vector3.zero);
            TireStack(root, new Vector3(-18.6f, 0f, -19.8f), 5);
            TireStack(root, new Vector3(-17.3f, 0f, -18.7f), 3);
            LeaningTire(root, new Vector3(-19.2f, 0f, -17.3f));
            Compressor(At(root, new Vector3(-18.6f, 0f, 4.5f), 180f), Vector3.zero);
            HoseReel(At(root, new Vector3(-19.55f, 2.2f, 10.5f), 180f), Vector3.zero);
            SafetyFlag(root, new Vector3(-19.66f, 6.2f, -12f));

            // 奥の壁（-Z）
            PalletStack(root, new Vector3(-3.5f, 0f, -20.4f), 3, 1);
            PalletStack(root, new Vector3(-0.8f, 0f, -20.4f), 2, 2);
            Drums(root, new Vector3(3.2f, 0f, -20.6f));
            Cone(root, new Vector3(6.2f, 0f, -17.8f));
            Cone(root, new Vector3(7.4f, 0f, -18.1f));
            Cone(root, new Vector3(11.8f, 0f, -17.9f));

            // 右の壁（+X）：休む場所
            VendingMachine(At(root, new Vector3(19.1f, 0f, 5.5f), 180f), Vector3.zero);
            VendingMachine(At(root, new Vector3(19.1f, 0f, 6.75f), 180f), Vector3.zero);
            Bench(At(root, new Vector3(18.9f, 0f, 2.2f), 180f), Vector3.zero);
            Lockers(At(root, new Vector3(19.3f, 0f, -6f), 180f), Vector3.zero);

            Jack(root, new Vector3(4.2f, 0f, 3.5f), 70f);
            OilCans(root, new Vector3(-4.6f, 0f, -7.5f));
        }

        /// <summary>小物を置く台（位置と向き）。中の小物はこの中の座標で作る。</summary>
        static Transform At(Transform root, Vector3 p, float yaw)
        {
            Transform t = new GameObject("GPropSpot").transform;
            t.SetParent(root, false);
            t.localPosition = p;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        // ---------------------------------------------------------------------
        static void Workbench(Transform root, Vector3 wall)
        {
            Material top = Mat(0.42f, 0.3f, 0.18f, 0f, 0.3f);      // 使い込んだ木の天板
            Material leg = Mat(0.18f, 0.32f, 0.22f, 0.4f, 0.45f);  // 緑の鉄の脚・引き出し
            Material board = Mat(0.62f, 0.55f, 0.42f);             // 有孔ボード
            Material tool = Mat(0.55f, 0.56f, 0.58f, 0.85f, 0.6f);
            Material grip = Mat(0.7f, 0.08f, 0.05f, 0f, 0.5f);
            Material vise = Mat(0.1f, 0.22f, 0.45f, 0.3f, 0.5f);
            const float len = 4.2f, dep = 0.8f, h = 0.9f;
            Vector3 c = wall + new Vector3(-dep * 0.5f, 0f, 0f);
            Prim.Box("GBenchTop", root, c + new Vector3(0f, h, 0f), new Vector3(dep, 0.06f, len), top);
            Prim.Box("GBenchShelf", root, c + new Vector3(0f, 0.2f, 0f), new Vector3(dep - 0.06f, 0.03f, len - 0.1f), leg);
            for (int i = -1; i <= 1; i += 2)
                for (int j = -1; j <= 1; j += 2)
                    Prim.Box("GBenchLeg", root, c + new Vector3(i * (dep * 0.5f - 0.04f), h * 0.5f, j * (len * 0.5f - 0.04f)), new Vector3(0.05f, h, 0.05f), leg);
            Prim.Box("GBenchDrawers", root, c + new Vector3(0f, 0.6f, len * 0.5f - 0.35f), new Vector3(dep - 0.05f, 0.5f, 0.6f), leg);
            Prim.Box("GVise", root, c + new Vector3(-0.25f, h + 0.1f, -len * 0.5f + 0.4f), new Vector3(0.22f, 0.16f, 0.14f), vise);
            // 有孔ボードと工具（スパナ・ハンマー・ドライバーの形を板と棒で）
            Prim.Box("GPegboard", root, wall + new Vector3(-0.03f, 1.75f, 0f), new Vector3(0.03f, 1.2f, len - 0.2f), board);
            for (int k = 0; k < 9; k++)
            {
                float z = -len * 0.5f + 0.4f + k * 0.42f;
                float l = 0.22f + (k % 3) * 0.08f;
                Prim.Box("GWrench", root, wall + new Vector3(-0.07f, 1.55f + (k % 2) * 0.05f, z), new Vector3(0.015f, l, 0.04f), tool);
            }
            for (int k = 0; k < 6; k++)
            {
                float z = -len * 0.5f + 0.5f + k * 0.62f;
                Prim.Box("GDriverGrip", root, wall + new Vector3(-0.07f, 2.1f, z), new Vector3(0.03f, 0.12f, 0.035f), grip);
                Prim.Box("GDriverShaft", root, wall + new Vector3(-0.07f, 1.97f, z), new Vector3(0.01f, 0.16f, 0.01f), tool);
            }
            // 天板の上：工具箱とオイル差し
            Prim.Box("GToolbox", root, c + new Vector3(-0.05f, h + 0.12f, 0.6f), new Vector3(0.28f, 0.2f, 0.55f), grip);
            Prim.Cylinder("GOiler", root, c + new Vector3(-0.15f, h + 0.08f, -0.3f), 0.1f, 0.14f, tool);
        }

        static void ToolCart(Transform root, Vector3 p, float yaw)
        {
            Material red = Mat(0.62f, 0.06f, 0.04f, 0.3f, 0.65f);
            Material chrome = Mat(0.75f, 0.76f, 0.78f, 1f, 0.8f);
            Material rubber = Mat(0.05f, 0.05f, 0.05f);
            Transform t = new GameObject("GToolCart").transform;
            t.SetParent(root, false);
            t.localPosition = p;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Prim.Box("GCartBody", t, new Vector3(0f, 0.6f, 0f), new Vector3(0.5f, 0.9f, 0.75f), red);
            for (int i = 0; i < 5; i++)
                Prim.Box("GCartPull", t, new Vector3(-0.26f, 0.3f + i * 0.17f, 0f), new Vector3(0.02f, 0.02f, 0.5f), chrome);
            Prim.Box("GCartHandle", t, new Vector3(0f, 0.95f, 0.43f), new Vector3(0.4f, 0.03f, 0.03f), chrome);
            for (int i = -1; i <= 1; i += 2)
                for (int j = -1; j <= 1; j += 2)
                    Prim.Box("GCartWheel", t, new Vector3(i * 0.18f, 0.06f, j * 0.3f), new Vector3(0.05f, 0.11f, 0.11f), rubber);
        }

        static void TireStack(Transform root, Vector3 p, int n)
        {
            Material rubber = Mat(0.06f, 0.06f, 0.065f, 0f, 0.25f);
            Material inner = Mat(0.02f, 0.02f, 0.02f);
            const float w = 0.3f, d = 1.05f;
            for (int i = 0; i < n; i++)
            {
                Vector3 c = p + new Vector3((i % 2) * 0.04f, w * 0.5f + i * w, (i % 3) * 0.03f);
                Prim.Cylinder("GTire", root, c, d, w * 0.98f, rubber);
                Prim.Cylinder("GTireHole", root, c + Vector3.up * 0.002f, 0.58f, w, inner);
            }
        }

        static void LeaningTire(Transform root, Vector3 p)
        {
            Material rubber = Mat(0.06f, 0.06f, 0.065f, 0f, 0.25f);
            Material rim = Mat(0.7f, 0.71f, 0.73f, 1f, 0.75f);
            GameObject t = Prim.Cylinder("GTireLean", root, p + new Vector3(0f, 0.53f, 0f), 1.05f, 0.3f, rubber);
            t.transform.localRotation = Quaternion.Euler(0f, 0f, 80f);
            GameObject r = Prim.Cylinder("GRimLean", root, p + new Vector3(0f, 0.53f, 0f), 0.6f, 0.31f, rim);
            r.transform.localRotation = Quaternion.Euler(0f, 0f, 80f);
        }

        static void Compressor(Transform root, Vector3 p)
        {
            Material blue = Mat(0.08f, 0.25f, 0.55f, 0.3f, 0.6f);
            Material dark = Mat(0.12f, 0.12f, 0.13f, 0.4f, 0.4f);
            GameObject tank = Prim.Cylinder("GCompTank", root, p + new Vector3(0f, 0.38f, 0f), 0.5f, 1.1f, blue);
            tank.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Prim.Box("GCompMotor", root, p + new Vector3(0f, 0.78f, 0.15f), new Vector3(0.35f, 0.3f, 0.45f), dark);
            Prim.Box("GCompGuard", root, p + new Vector3(0f, 0.78f, -0.3f), new Vector3(0.12f, 0.32f, 0.36f), dark);
            for (int j = -1; j <= 1; j += 2)
                Prim.Box("GCompFoot", root, p + new Vector3(0f, 0.06f, j * 0.4f), new Vector3(0.45f, 0.12f, 0.08f), dark);
        }

        static void HoseReel(Transform root, Vector3 p)
        {
            Material yellow = Mat(0.7f, 0.5f, 0.05f, 0.2f, 0.5f);
            Material hose = Mat(0.55f, 0.08f, 0.05f, 0f, 0.4f);
            GameObject drum = Prim.Cylinder("GReel", root, p, 0.55f, 0.22f, yellow);
            drum.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            GameObject coil = Prim.Cylinder("GReelHose", root, p + new Vector3(-0.01f, 0f, 0f), 0.42f, 0.18f, hose);
            coil.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            Prim.Box("GReelHang", root, p + new Vector3(-0.2f, -1.0f, 0.1f), new Vector3(0.025f, 2f, 0.025f), hose);
        }

        static void PalletStack(Transform root, Vector3 p, int boxes, int seed)
        {
            Material wood = Mat(0.5f, 0.38f, 0.24f, 0f, 0.2f);
            Material card = Mat(0.55f, 0.42f, 0.26f, 0f, 0.15f);
            Material tape = Mat(0.62f, 0.55f, 0.4f, 0f, 0.5f);
            const float pw = 1.1f;
            for (int i = 0; i < 3; i++)
                Prim.Box("GPalletBoard", root, p + new Vector3((i - 1) * 0.5f, 0.04f, 0f), new Vector3(0.1f, 0.08f, pw), wood);
            Prim.Box("GPalletTop", root, p + new Vector3(0f, 0.12f, 0f), new Vector3(pw, 0.03f, pw), wood);
            float y = 0.135f;
            for (int i = 0; i < boxes; i++)
            {
                float s = 0.5f + ((seed + i) % 3) * 0.1f;
                float h = 0.4f + ((seed * 3 + i) % 2) * 0.15f;
                Vector3 c = p + new Vector3(((seed + i) % 2 - 0.5f) * 0.2f, y + h * 0.5f, ((i % 2) - 0.5f) * 0.15f);
                GameObject b = Prim.Box("GCarton", root, c, new Vector3(s * 1.4f, h, s), card);
                b.transform.localRotation = Quaternion.Euler(0f, (seed * 7 + i * 11) % 9 - 4f, 0f);
                Prim.Box("GCartonTape", root, c + Vector3.up * (h * 0.5f + 0.002f), b.transform.localRotation, new Vector3(s * 1.4f, 0.004f, 0.06f), tape);
                y += h;
            }
        }

        static void Drums(Transform root, Vector3 p)
        {
            Material[] mats = { Mat(0.08f, 0.2f, 0.45f, 0.3f, 0.5f), Mat(0.55f, 0.08f, 0.05f, 0.3f, 0.5f), Mat(0.1f, 0.3f, 0.12f, 0.3f, 0.5f) };
            Vector3[] off = { new Vector3(0f, 0f, 0f), new Vector3(0.65f, 0f, 0.05f), new Vector3(0.32f, 0f, 0.58f) };
            for (int i = 0; i < off.Length; i++)
            {
                Vector3 b = p + off[i];
                Prim.Cylinder("GDrum", root, b + Vector3.up * 0.45f, 0.58f, 0.9f, mats[i]);
                Prim.Cylinder("GDrumRib", root, b + Vector3.up * 0.3f, 0.6f, 0.03f, mats[i]);
                Prim.Cylinder("GDrumRib", root, b + Vector3.up * 0.6f, 0.6f, 0.03f, mats[i]);
            }
        }

        /// <summary>デコトラの替えのパーツの棚：鉄の棚に、色とりどりのマーカーランプ（光る）とメッキの部品を並べる。</summary>
        static void PartsShelf(Transform root, Vector3 p)
        {
            Material steel = Mat(0.35f, 0.38f, 0.4f, 0.5f, 0.4f);
            Material chrome = Mat(0.8f, 0.81f, 0.83f, 1f, 0.9f);
            Color[] lamp = { new Color(1f, 0.55f, 0.1f), new Color(0.1f, 0.6f, 1f), new Color(0.1f, 1f, 0.4f), new Color(1f, 0.15f, 0.15f), new Color(1f, 0.9f, 0.3f), new Color(0.8f, 0.3f, 1f) };
            const float w = 3.2f, d = 0.6f;
            for (int i = -1; i <= 1; i += 2)
                for (int j = -1; j <= 1; j += 2)
                    Prim.Box("GShelfPost", root, p + new Vector3(i * w * 0.5f, 1.1f, j * d * 0.5f), new Vector3(0.04f, 2.2f, 0.04f), steel);
            for (int k = 0; k < 4; k++)
            {
                float y = 0.15f + k * 0.62f;
                Prim.Box("GShelfBoard", root, p + new Vector3(0f, y, 0f), new Vector3(w, 0.03f, d), steel);
                if (k == 0) continue;
                if (k == 2)
                {
                    // メッキのバンパーの部品・ミラー
                    Prim.Box("GChromePart", root, p + new Vector3(-0.6f, y + 0.12f, 0f), new Vector3(1.4f, 0.22f, 0.12f), chrome);
                    Prim.Cylinder("GChromeHorn", root, p + new Vector3(0.7f, y + 0.12f, 0f), 0.16f, 0.22f, chrome);
                    Prim.Cylinder("GChromeHorn", root, p + new Vector3(1.0f, y + 0.12f, 0f), 0.16f, 0.22f, chrome);
                    continue;
                }
                for (int n = 0; n < 8; n++)
                {
                    Color c = lamp[(n + k) % lamp.Length];
                    float x = -w * 0.5f + 0.25f + n * 0.38f;
                    Prim.Box("GSpareLamp", root, p + new Vector3(x, y + 0.08f, 0.05f), new Vector3(0.22f, 0.12f, 0.1f), Glow(c.r, c.g, c.b, 1.6f));
                    Prim.Box("GSpareLampBase", root, p + new Vector3(x, y + 0.08f, -0.03f), new Vector3(0.24f, 0.14f, 0.06f), chrome);
                }
            }
        }

        static void Cone(Transform root, Vector3 p)
        {
            Material orange = Mat(0.85f, 0.25f, 0.04f, 0f, 0.5f);
            Material white = Mat(0.85f, 0.85f, 0.85f, 0f, 0.5f);
            Material black = Mat(0.05f, 0.05f, 0.05f);
            Prim.Box("GConeBase", root, p + Vector3.up * 0.02f, new Vector3(0.38f, 0.04f, 0.38f), black);
            Prim.Cylinder("GCone", root, p + Vector3.up * 0.18f, 0.26f, 0.28f, orange);
            Prim.Cylinder("GConeBand", root, p + Vector3.up * 0.4f, 0.18f, 0.12f, white);
            Prim.Cylinder("GConeTop", root, p + Vector3.up * 0.58f, 0.11f, 0.24f, orange);
        }

        /// <summary>自動販売機（壁を背に部屋の内側を向く）。前面の明かりが車庫の隅をほんのり照らす。</summary>
        static void VendingMachine(Transform root, Vector3 p)
        {
            Material body = Mat(0.75f, 0.76f, 0.78f, 0.2f, 0.5f);
            Material face = Glow(0.85f, 0.9f, 1f, 1.4f);
            Material slot = Mat(0.05f, 0.05f, 0.06f);
            Color[] cans = { new Color(0.9f, 0.1f, 0.1f), new Color(0.1f, 0.3f, 0.9f), new Color(0.95f, 0.75f, 0.1f), new Color(0.2f, 0.7f, 0.3f) };
            Prim.Box("GVendBody", root, p + new Vector3(0f, 0.92f, 0f), new Vector3(0.75f, 1.84f, 1.15f), body);
            Prim.Box("GVendFace", root, p + new Vector3(0.38f, 1.32f, -0.08f), new Vector3(0.02f, 0.85f, 0.9f), face);
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 6; c++)
                {
                    Color k = cans[(r + c) % cans.Length];
                    Prim.Box("GVendCan", root, p + new Vector3(0.395f, 1.05f + r * 0.27f, -0.45f + c * 0.15f), new Vector3(0.01f, 0.14f, 0.07f), Glow(k.r, k.g, k.b, 0.9f));
                }
            Prim.Box("GVendSlot", root, p + new Vector3(0.385f, 0.3f, -0.08f), new Vector3(0.02f, 0.16f, 0.6f), slot);
            Prim.Box("GVendCoin", root, p + new Vector3(0.39f, 0.95f, 0.42f), new Vector3(0.02f, 0.16f, 0.12f), slot);
            Light l = new GameObject("GVendLight").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = p + new Vector3(0.8f, 1.3f, 0f);
            l.type = LightType.Point;
            l.range = 4f;
            l.intensity = 1.2f;
            l.color = new Color(0.85f, 0.9f, 1f);
            l.shadows = LightShadows.None;
        }

        static void Bench(Transform root, Vector3 p)
        {
            Material seat = Mat(0.1f, 0.24f, 0.5f, 0f, 0.55f);
            Material leg = Mat(0.5f, 0.5f, 0.52f, 0.8f, 0.5f);
            Prim.Box("GBenchSeat", root, p + new Vector3(0f, 0.42f, 0f), new Vector3(0.42f, 0.08f, 1.8f), seat);
            Prim.Box("GBenchBack", root, p + new Vector3(-0.2f, 0.72f, 0f), new Vector3(0.06f, 0.5f, 1.8f), seat);
            for (int j = -1; j <= 1; j += 2)
                Prim.Box("GBenchFrame", root, p + new Vector3(0f, 0.2f, j * 0.8f), new Vector3(0.4f, 0.4f, 0.04f), leg);
            Prim.Cylinder("GAshtray", root, p + new Vector3(0.1f, 0.4f, 1.3f), 0.28f, 0.8f, leg);
        }

        static void Lockers(Transform root, Vector3 p)
        {
            Material body = Mat(0.55f, 0.6f, 0.58f, 0.3f, 0.45f);
            Material line = Mat(0.25f, 0.28f, 0.27f, 0.3f, 0.4f);
            const int n = 5;
            const float w = 0.45f;
            Prim.Box("GLockers", root, p + new Vector3(0f, 0.9f, 0f), new Vector3(0.5f, 1.8f, w * n), body);
            for (int i = 0; i <= n; i++)
                Prim.Box("GLockerSeam", root, p + new Vector3(0.255f, 0.9f, -w * n * 0.5f + i * w), new Vector3(0.01f, 1.78f, 0.015f), line);
            for (int i = 0; i < n; i++)
            {
                float z = -w * n * 0.5f + (i + 0.5f) * w;
                Prim.Box("GLockerVent", root, p + new Vector3(0.255f, 1.55f, z), new Vector3(0.01f, 0.12f, 0.25f), line);
                Prim.Box("GLockerHandle", root, p + new Vector3(0.27f, 0.95f, z + 0.15f), new Vector3(0.03f, 0.12f, 0.025f), line);
            }
        }

        /// <summary>緑十字の安全旗（白地に緑の十字）。左の壁の高い所に下げる。</summary>
        static void SafetyFlag(Transform root, Vector3 p)
        {
            Material white = Mat(0.85f, 0.86f, 0.84f, 0f, 0.2f);
            Material green = Mat(0.05f, 0.45f, 0.2f, 0f, 0.25f);
            Material pole = Mat(0.6f, 0.6f, 0.62f, 0.8f, 0.5f);
            Prim.Box("GFlagPole", root, p + new Vector3(0.05f, 1.3f, 0f), new Vector3(0.04f, 0.04f, 2.4f), pole);
            Prim.Box("GFlag", root, p + new Vector3(0.04f, 0f, 0f), new Vector3(0.01f, 2.6f, 2.2f), white);
            Prim.Box("GFlagCrossV", root, p + new Vector3(0.05f, 0.2f, 0f), new Vector3(0.01f, 1.4f, 0.42f), green);
            Prim.Box("GFlagCrossH", root, p + new Vector3(0.05f, 0.2f, 0f), new Vector3(0.01f, 0.42f, 1.4f), green);
            Prim.Box("GFlagBand", root, p + new Vector3(0.05f, -1.05f, 0f), new Vector3(0.01f, 0.3f, 2.2f), green);
        }

        static void Jack(Transform root, Vector3 p, float yaw)
        {
            Material red = Mat(0.65f, 0.06f, 0.04f, 0.3f, 0.6f);
            Material dark = Mat(0.08f, 0.08f, 0.08f, 0.5f, 0.4f);
            Transform t = new GameObject("GJack").transform;
            t.SetParent(root, false);
            t.localPosition = p;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Prim.Box("GJackBody", t, new Vector3(0f, 0.12f, 0f), new Vector3(0.36f, 0.14f, 0.85f), red);
            Prim.Box("GJackArm", t, new Vector3(0f, 0.2f, 0.32f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.14f, 0.08f, 0.5f), red);
            Prim.Cylinder("GJackSaddle", t, new Vector3(0f, 0.27f, 0.56f), 0.14f, 0.04f, dark);
            Prim.Box("GJackHandle", t, new Vector3(0f, 0.55f, -0.8f), Quaternion.Euler(-50f, 0f, 0f), new Vector3(0.04f, 0.04f, 1.1f), dark);
            for (int i = -1; i <= 1; i += 2)
                Prim.Box("GJackWheel", t, new Vector3(i * 0.17f, 0.05f, 0.3f), new Vector3(0.05f, 0.1f, 0.1f), dark);
        }

        static void OilCans(Transform root, Vector3 p)
        {
            Material can = Mat(0.1f, 0.35f, 0.15f, 0.4f, 0.55f);
            Material can2 = Mat(0.7f, 0.55f, 0.08f, 0.4f, 0.55f);
            Prim.Box("GOilCan", root, p + new Vector3(0f, 0.2f, 0f), new Vector3(0.24f, 0.4f, 0.24f), can);
            Prim.Box("GOilCan", root, p + new Vector3(0.3f, 0.2f, 0.05f), new Vector3(0.24f, 0.4f, 0.24f), can);
            Prim.Box("GOilCan", root, p + new Vector3(0.12f, 0.15f, 0.35f), new Vector3(0.2f, 0.3f, 0.12f), can2);
        }
    }
}
