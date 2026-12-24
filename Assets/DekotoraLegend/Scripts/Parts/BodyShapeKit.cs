using System;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 車体の部品（エアロ・メッキ・電飾・サイド）の「形違い」。
    /// モデルの部品（Part_Aero など）に足す形を、箱・円柱・球で組む。座標はトラックの Visual の中（前が +Z、地面が y=0）。
    /// 材質は名前（DT_Chrome・DT_CabPaint・DT_BulbAmber など）で渡し、TruckController が
    /// 車体の同じ材質の枠（Slots）に入れるので、ガレージで色を変えるとこの形にも反映される。
    /// </summary>
    public enum BodyShape
    {
        Standard = 0,

        // ---- エアロ ----
        AeroRoofWing = 10,   // キャブの屋根のウイング
        AeroLongChin,        // 出っ歯（長く前に出たアゴ）
        AeroRearWing,        // 荷台の後ろのウイング
        AeroTsuno,           // 屋根の角
        AeroCanard,          // バンパーの横のカナード
        AeroSharkFin,        // 荷台の屋根のヒレ

        // ---- メッキ ----
        ChromeBullBar = 30,  // グリルガード
        ChromeStacks,        // 煙突マフラー
        ChromeLadder,        // 後ろのはしご
        ChromeCabRails,      // キャブの手すり
        ChromeRearBumper,    // 大型リアバンパー

        // ---- ライト・電飾 ----
        LightRoofLamps = 50, // 荷台の屋根の灯体
        LightSideNeon,       // 荷台の横のネオン管
        LightRearFrame,      // 後ろの電飾フレーム
        LightCabPillars,     // キャブの角の縦電飾
        LightAndon2,         // 二段行灯

        // ---- サイド ----
        SideSteps = 70,      // ステップ
        SideDoubleBar,       // 二段のサイドバンパー
        SideWave,            // 波形
        SideFins,            // ウロコ（ヒレ）
        SideBulbBar,         // 電球付きのバー
    }

    public static class BodyShapeKit
    {
        public const string Chrome = "DT_Chrome";
        public const string Paint = "DT_CabPaint";
        public const string Amber = "DT_BulbAmber";
        public const string Red = "DT_BulbRed";
        public const string Blue = "DT_BulbBlue";
        public const string Neon = "DT_Neon";
        public const string Andon = "DT_Andon";

        /// <summary>形を組む。add(作った物, 材質の名前) で、作った物を1つずつ知らせる。</summary>
        /// <param name="mapZ">標準の大型の z を車種の z に写す（荷台の長さ違い。null ならそのまま）</param>
        /// <param name="map3">車体の寸法が違う車種（4t）で、大型での位置を写す（null なら mapZ を使う）</param>
        public static void Build(BodyShape shape, Transform root, Func<string, Material> mat, Func<float, float> mapZ, Func<Vector3, Vector3> map3, Action<Renderer, string> add)
        {
            Kit k = new Kit(root, mat, add, mapZ, map3);
            switch (shape)
            {
                // =========================== エアロ ===========================
                case BodyShape.AeroRoofWing:
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        k.Box(new Vector3(sx * 0.95f, 3.52f, 3.5f), new Vector3(0.06f, 0.62f, 0.12f), Chrome);
                        k.Box(new Vector3(sx * 1.22f, 3.86f, 3.45f), new Vector3(0.04f, 0.3f, 0.62f), Paint);
                    }
                    k.Box(new Vector3(0f, 3.88f, 3.45f), Quaternion.Euler(-8f, 0f, 0f), new Vector3(2.44f, 0.05f, 0.56f), Paint);
                    k.Box(new Vector3(0f, 3.9f, 3.72f), Quaternion.Euler(-8f, 0f, 0f), new Vector3(2.46f, 0.04f, 0.04f), Chrome);
                    break;

                case BodyShape.AeroLongChin:
                    k.Box(new Vector3(0f, 0.3f, 5.7f), new Vector3(2.5f, 0.07f, 0.85f), Paint);
                    k.Box(new Vector3(0f, 0.31f, 6.13f), new Vector3(2.52f, 0.06f, 0.05f), Chrome);
                    for (int sx = -1; sx <= 1; sx += 2)
                        k.Box(new Vector3(sx * 1.23f, 0.45f, 5.68f), new Vector3(0.04f, 0.28f, 0.8f), Paint);
                    for (float x = -1.05f; x <= 1.051f; x += 0.3f)
                        k.Bulb(new Vector3(x, 0.37f, 6.08f), 0.08f, Amber);
                    break;

                case BodyShape.AeroRearWing:
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        k.Box(new Vector3(sx * 0.9f, 3.8f, -4.72f), new Vector3(0.06f, 0.38f, 0.12f), Chrome);
                        k.Box(new Vector3(sx * 1.3f, 4.02f, -4.8f), new Vector3(0.04f, 0.34f, 0.66f), Paint);
                    }
                    k.Box(new Vector3(0f, 4.03f, -4.8f), Quaternion.Euler(-10f, 0f, 0f), new Vector3(2.62f, 0.05f, 0.62f), Paint);
                    for (float x = -1.1f; x <= 1.101f; x += 0.275f)
                        k.Bulb(new Vector3(x, 4.06f, -5.12f), 0.08f, Red);
                    break;

                case BodyShape.AeroTsuno:
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        Vector3 a = new Vector3(sx * 1.08f, 3.22f, 4.9f);
                        Vector3 b = new Vector3(sx * 1.32f, 4.15f, 5.45f);
                        k.Bar(a, b, 0.1f, Chrome);
                        k.Bar(b, b + new Vector3(sx * 0.05f, 0.25f, 0.2f), 0.06f, Chrome);
                        k.Bulb(b + new Vector3(sx * 0.05f, 0.28f, 0.22f), 0.11f, Amber);
                        k.Box(a + new Vector3(0f, -0.02f, 0f), new Vector3(0.22f, 0.06f, 0.3f), Chrome);
                    }
                    break;

                case BodyShape.AeroCanard:
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        k.Box(new Vector3(sx * 1.2f, 0.62f, 5.35f), Quaternion.Euler(0f, 0f, sx * 14f), new Vector3(0.42f, 0.035f, 0.32f), Paint);
                        k.Box(new Vector3(sx * 1.2f, 0.92f, 5.32f), Quaternion.Euler(0f, 0f, sx * 14f), new Vector3(0.36f, 0.035f, 0.28f), Paint);
                        k.Box(new Vector3(sx * 1.37f, 0.78f, 5.3f), new Vector3(0.03f, 0.45f, 0.34f), Chrome);
                        // 荷台の後ろの角にも小さなヒレ
                        k.Box(new Vector3(sx * 1.25f, 0.55f, -5.15f), Quaternion.Euler(0f, sx * 20f, 0f), new Vector3(0.04f, 0.4f, 0.4f), Paint);
                    }
                    break;

                case BodyShape.AeroSharkFin:
                    k.Box(new Vector3(0f, 3.66f, -1f), new Vector3(0.3f, 0.06f, 7.4f), Chrome);
                    for (int i = 0; i < 5; i++)
                    {
                        float z = Mathf.Lerp(2.2f, -4.2f, i / 4f);
                        float h = 0.55f - i * 0.06f;
                        k.Box(new Vector3(0f, 3.66f + h * 0.5f, z), Quaternion.Euler(-28f, 0f, 0f), new Vector3(0.05f, h, 0.7f), Paint);
                    }
                    break;

                // =========================== メッキ ===========================
                case BodyShape.ChromeBullBar:
                    foreach (float y in new[] { 0.95f, 1.45f, 1.85f })
                        k.Box(new Vector3(0f, y, 5.6f), new Vector3(2.2f, 0.07f, 0.07f), Chrome);
                    foreach (float x in new[] { -1.05f, -0.45f, 0.45f, 1.05f })
                        k.Box(new Vector3(x, 1.3f, 5.6f), new Vector3(0.08f, 1.2f, 0.08f), Chrome);
                    for (int sx = -1; sx <= 1; sx += 2)
                        k.Box(new Vector3(sx * 0.75f, 0.85f, 5.42f), new Vector3(0.06f, 0.06f, 0.36f), Chrome);
                    break;

                case BodyShape.ChromeStacks:
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        k.Cylinder(new Vector3(sx * 1.37f, 2.75f, 3.1f), 0.15f, 3.1f, Chrome);
                        k.Box(new Vector3(sx * 1.37f, 4.33f, 3.13f), Quaternion.Euler(30f, 0f, 0f), new Vector3(0.17f, 0.04f, 0.22f), Chrome);
                        foreach (float y in new[] { 1.6f, 2.6f, 3.6f })
                        {
                            k.Cylinder(new Vector3(sx * 1.37f, y, 3.1f), 0.19f, 0.06f, Chrome);
                            k.Box(new Vector3(sx * 1.3f, y, 3.1f), new Vector3(0.12f, 0.05f, 0.05f), Chrome);
                        }
                    }
                    break;

                case BodyShape.ChromeLadder:
                    foreach (float x in new[] { 0.85f, 1.15f })
                    {
                        k.Box(new Vector3(x, 2.35f, -5.12f), new Vector3(0.045f, 2.4f, 0.045f), Chrome);
                        k.Box(new Vector3(x, 3.45f, -5.06f), new Vector3(0.04f, 0.04f, 0.1f), Chrome);
                        k.Box(new Vector3(x, 1.25f, -5.06f), new Vector3(0.04f, 0.04f, 0.1f), Chrome);
                    }
                    for (float y = 1.3f; y <= 3.41f; y += 0.3f)
                        k.Box(new Vector3(1f, y, -5.12f), new Vector3(0.3f, 0.03f, 0.03f), Chrome);
                    break;

                case BodyShape.ChromeCabRails:
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        k.Box(new Vector3(sx * 1.3f, 2.15f, 3.35f), new Vector3(0.05f, 1.5f, 0.05f), Chrome);
                        k.Box(new Vector3(sx * 1.27f, 1.42f, 3.35f), new Vector3(0.08f, 0.04f, 0.04f), Chrome);
                        k.Box(new Vector3(sx * 1.27f, 2.88f, 3.35f), new Vector3(0.08f, 0.04f, 0.04f), Chrome);
                        // キャブの屋根の縁の手すり
                        k.Box(new Vector3(sx * 1.12f, 3.28f, 4.1f), new Vector3(0.04f, 0.04f, 1.5f), Chrome);
                        k.Box(new Vector3(sx * 1.12f, 3.24f, 3.4f), new Vector3(0.04f, 0.1f, 0.04f), Chrome);
                        k.Box(new Vector3(sx * 1.12f, 3.24f, 4.8f), new Vector3(0.04f, 0.1f, 0.04f), Chrome);
                    }
                    break;

                case BodyShape.ChromeRearBumper:
                    k.Box(new Vector3(0f, 0.72f, -5.26f), new Vector3(2.62f, 0.32f, 0.26f), Chrome);
                    k.Box(new Vector3(0f, 0.53f, -5.3f), new Vector3(2.5f, 0.06f, 0.3f), Chrome);
                    for (int sx = -1; sx <= 1; sx += 2)
                        k.Box(new Vector3(sx * 1.36f, 0.72f, -5.0f), new Vector3(0.1f, 0.3f, 0.5f), Chrome);
                    for (float x = -1.05f; x <= 1.051f; x += 0.3f)
                        k.Bulb(new Vector3(x, 0.74f, -5.4f), 0.11f, Red);
                    break;

                // =========================== ライト・電飾 ===========================
                case BodyShape.LightRoofLamps:
                    k.Box(new Vector3(0f, 3.66f, 2.85f), new Vector3(2.4f, 0.06f, 0.14f), Chrome);
                    for (int i = 0; i < 6; i++)
                    {
                        float x = Mathf.Lerp(-1.0f, 1.0f, i / 5f);
                        k.Cylinder(new Vector3(x, 3.81f, 2.88f), Quaternion.Euler(90f, 0f, 0f), 0.22f, 0.16f, Chrome);
                        k.Bulb(new Vector3(x, 3.81f, 2.97f), 0.19f, i % 2 == 0 ? Amber : Blue);
                        k.Box(new Vector3(x, 3.72f, 2.86f), new Vector3(0.05f, 0.08f, 0.05f), Chrome);
                    }
                    break;

                case BodyShape.LightSideNeon:
                    for (int sx = -1; sx <= 1; sx += 2)
                        foreach (float y in new[] { 1.42f, 3.32f })
                            k.Box(new Vector3(sx * 1.275f, y, -1f), new Vector3(0.035f, 0.035f, 7.7f), Neon);
                    for (int sx = -1; sx <= 1; sx += 2)
                        k.Box(new Vector3(sx * 1.24f, 0.35f, 0.4f), new Vector3(0.035f, 0.035f, 3.6f), Neon);
                    break;

                case BodyShape.LightRearFrame:
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        k.Box(new Vector3(sx * 1.19f, 2.4f, -5.04f), new Vector3(0.08f, 2.2f, 0.04f), Chrome);
                        int n = 0;
                        for (float y = 1.4f; y <= 3.41f; y += 0.2f, n++)
                            k.Bulb(new Vector3(sx * 1.19f, y, -5.08f), 0.1f, n % 2 == 0 ? Red : Amber);
                    }
                    k.Box(new Vector3(0f, 3.72f, -5.0f), new Vector3(2.5f, 0.08f, 0.08f), Chrome);
                    for (float x = -1.15f; x <= 1.151f; x += 0.23f)
                        k.Bulb(new Vector3(x, 3.8f, -5.0f), 0.12f, Red);
                    break;

                case BodyShape.LightCabPillars:
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        k.Box(new Vector3(sx * 1.25f, 2.15f, 5.0f), new Vector3(0.06f, 1.7f, 0.06f), Chrome);
                        for (float y = 1.35f; y <= 2.96f; y += 0.18f)
                            k.Bulb(new Vector3(sx * 1.27f, y, 5.04f), 0.1f, Amber);
                    }
                    break;

                case BodyShape.LightAndon2:
                    k.Box(new Vector3(0f, 4.02f, 3.05f), new Vector3(1.8f, 0.46f, 0.14f), Andon);
                    k.Box(new Vector3(0f, 4.27f, 3.05f), new Vector3(1.9f, 0.05f, 0.18f), Chrome);
                    k.Box(new Vector3(0f, 3.77f, 3.05f), new Vector3(1.9f, 0.05f, 0.18f), Chrome);
                    for (int sx = -1; sx <= 1; sx += 2)
                        k.Box(new Vector3(sx * 0.93f, 3.75f, 3.05f), new Vector3(0.05f, 0.4f, 0.05f), Chrome);
                    for (float x = -0.9f; x <= 0.901f; x += 0.2f)
                        k.Bulb(new Vector3(x, 4.33f, 3.08f), 0.1f, Amber);
                    break;

                // =========================== サイド ===========================
                case BodyShape.SideSteps:
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        foreach (float y in new[] { 0.5f, 0.88f })
                            k.Box(new Vector3(sx * 1.32f, y, 4.55f), new Vector3(0.3f, 0.05f, 0.62f), Chrome);
                        k.Box(new Vector3(sx * 1.45f, 0.7f, 4.25f), new Vector3(0.04f, 0.45f, 0.04f), Chrome);
                        k.Box(new Vector3(sx * 1.45f, 0.7f, 4.85f), new Vector3(0.04f, 0.45f, 0.04f), Chrome);
                    }
                    break;

                case BodyShape.SideDoubleBar:
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        foreach (float y in new[] { 0.55f, 0.85f })
                            k.Box(new Vector3(sx * 1.42f, y, 0.5f), new Vector3(0.08f, 0.08f, 4.4f), Chrome);
                        for (float z = -1.6f; z <= 2.61f; z += 1.05f)
                            k.Box(new Vector3(sx * 1.34f, 0.7f, z), new Vector3(0.18f, 0.36f, 0.05f), Chrome);
                    }
                    break;

                case BodyShape.SideWave:
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        int i = 0;
                        for (float z = -1.6f; z <= 2.61f; z += 0.25f, i++)
                        {
                            float h = 0.28f + 0.16f * Mathf.Sin(i * 0.9f);
                            k.Box(new Vector3(sx * 1.38f, 0.42f + h * 0.5f, z), new Vector3(0.04f, h, 0.24f), Paint);
                        }
                        k.Box(new Vector3(sx * 1.4f, 0.42f, 0.5f), new Vector3(0.05f, 0.05f, 4.45f), Chrome);
                    }
                    break;

                case BodyShape.SideFins:
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        for (float z = -1.55f; z <= 2.61f; z += 0.35f)
                            k.Box(new Vector3(sx * 1.38f, 0.7f, z), Quaternion.Euler(0f, sx * 35f, 0f), new Vector3(0.03f, 0.42f, 0.26f), Chrome);
                        k.Box(new Vector3(sx * 1.33f, 0.47f, 0.5f), new Vector3(0.06f, 0.05f, 4.45f), Chrome);
                    }
                    break;

                case BodyShape.SideBulbBar:
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        k.Box(new Vector3(sx * 1.4f, 0.72f, 0.5f), new Vector3(0.1f, 0.1f, 4.45f), Chrome);
                        for (float z = -1.6f; z <= 2.61f; z += 0.3f)
                            k.Bulb(new Vector3(sx * 1.4f, 0.81f, z), 0.09f, Amber);
                        for (float z = -1.6f; z <= 2.61f; z += 1.4f)
                            k.Box(new Vector3(sx * 1.33f, 0.72f, z), new Vector3(0.14f, 0.06f, 0.06f), Chrome);
                    }
                    break;
            }
        }

        /// <summary>形を組むための小さな道具。</summary>
        class Kit
        {
            readonly Transform root;
            readonly Func<string, Material> mat;
            readonly Action<Renderer, string> add;
            readonly Func<float, float> mapZ;
            readonly Func<Vector3, Vector3> map3;

            public Kit(Transform root, Func<string, Material> mat, Action<Renderer, string> add, Func<float, float> mapZ, Func<Vector3, Vector3> map3)
            {
                this.root = root; this.mat = mat; this.add = add; this.mapZ = mapZ; this.map3 = map3;
            }

            Vector3 M(Vector3 p) { if (map3 != null) return map3(p); if (mapZ != null) p.z = mapZ(p.z); return p; }

            void Done(GameObject go, string slot)
            {
                Renderer r = go.GetComponent<Renderer>();
                if (r != null)
                {
                    bool bulb = slot == Amber || slot == Red || slot == Blue || slot == Neon;
                    if (bulb) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    add(r, slot);
                }
            }

            public void Box(Vector3 p, Vector3 size, string slot) { Box(p, Quaternion.identity, size, slot); }

            public void Box(Vector3 p, Quaternion q, Vector3 size, string slot)
            {
                if (map3 != null)
                {
                    if (q == Quaternion.identity)
                    {
                        // 長い辺は両端を写して合わせる。薄い板の厚みはそのまま
                        Vector3 lo = map3(p - size * 0.5f), hi = map3(p + size * 0.5f), d = hi - lo;
                        p = map3(p);
                        if (size.x > 0.3f) { size.x = Mathf.Abs(d.x); p.x = (lo.x + hi.x) * 0.5f; }
                        if (size.y > 0.3f) { size.y = Mathf.Abs(d.y); p.y = (lo.y + hi.y) * 0.5f; }
                        if (size.z > 0.6f) { size.z = Mathf.Abs(d.z); p.z = (lo.z + hi.z) * 0.5f; }
                    }
                    else { p = map3(p); if (size.x > 0.3f) size.x *= 0.9f; }
                }
                else if (mapZ != null && q == Quaternion.identity && size.z > 0.6f)
                {
                    // 前後に長い箱は、両端を写して長さも合わせる（荷台の長さ違いで車輪にかからないように）
                    float z0 = mapZ(p.z - size.z * 0.5f), z1 = mapZ(p.z + size.z * 0.5f);
                    p.z = (z0 + z1) * 0.5f;
                    size.z = Mathf.Abs(z1 - z0);
                }
                else p = M(p);
                Done(Prim.Box("ShapeBox", root, p, q, size, mat(slot)), slot);
            }

            /// <summary>a から b へ伸びる角棒。</summary>
            public void Bar(Vector3 a, Vector3 b, float thick, string slot)
            {
                a = M(a); b = M(b);
                Vector3 d = b - a;
                Done(Prim.Box("ShapeBox", root, (a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, d.normalized), new Vector3(thick, d.magnitude, thick), mat(slot)), slot);
            }

            public void Cylinder(Vector3 p, float diameter, float height, string slot)
            {
                Done(Prim.Cylinder("ShapeCyl", root, M(p), diameter, map3 != null && height > 1f ? height * 0.8f : height, mat(slot)), slot);
            }

            public void Cylinder(Vector3 p, Quaternion q, float diameter, float height, string slot)
            {
                GameObject go = Prim.Cylinder("ShapeCyl", root, M(p), diameter, map3 != null && height > 1f ? height * 0.8f : height, mat(slot));
                go.transform.localRotation = q;
                Done(go, slot);
            }

            public void Bulb(Vector3 p, float d, string slot)
            {
                Done(Prim.Sphere("ShapeBulb", root, M(p), d, mat(slot)), slot);
            }
        }
    }
}
