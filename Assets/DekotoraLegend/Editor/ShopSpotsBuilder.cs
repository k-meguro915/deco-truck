// パーツショップ（Shop シーン）で、トラックを見せる場所（ShopSpot）を置く（エディタ専用。ShopSceneBuilder から呼ぶ）
// ・ショールーム（ShopBuilding）に ShopSpot を付け、屋外の場所を3つ作る：ドライブインの駐車場・商店街の入口・港の岸壁
// ・場所どうしはシーンの中で x 方向に 2000m ずつ離して置く（再生中は選んだ場所だけを表示する）
// ・屋外の太陽（夜は月明かり）は ShopSun。材質は Assets/DekotoraLegend/Materials/Shop/Spots に保存する
// ・空・光・霧は環境プリセット。ショールームは Indoor_Showroom、商店街と港の夜は Night_Shotengai・Night_Port を使う
//   （前の版で作った場所にも、空いていれば入れる）
// ・すでにある場所は作り直さない（手で直した内容を消さないため）。消した場所は、もう一度実行すると作られる
// ・はじめの横からの視点では、トラックの向こう（-x の方向）が背景に映る。見せたい背景はそちらに置く
using System.Collections.Generic;
using DekotoraLegend;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ShopSpotsBuilder
{
    const string MaterialFolder = "Assets/DekotoraLegend/Materials/Shop/Spots";
    const string SunName = "ShopSun";
    const float Spacing = 2000f;

    public const string ShowroomName = "ShopBuilding";
    static readonly string[] OutdoorNames = { "Spot_DriveIn", "Spot_Shotengai", "Spot_Port" };

    /// <summary>場所と太陽を用意して ShopScene につなぐ。何か作ったら true。sun は屋外の太陽のライト。</summary>
    public static bool Build(Scene scene, ShopScene controller, out Light sun)
    {
        bool changed = false;
        List<Object> spots = new List<Object>();

        // ---- ショールーム（屋内）----
        GameObject showroom = UiFactory.FindRoot(scene, ShowroomName);
        if (showroom != null)
        {
            ShopSpot s = showroom.GetComponent<ShopSpot>();
            if (s == null)
            {
                s = showroom.AddComponent<ShopSpot>();
                s.displayName = "ショールーム";
                s.indoor = true;
                s.farClip = 300f;
                GameObject spot = UiFactory.FindRoot(scene, "TruckSpot");
                s.truckSpot = spot != null ? spot.transform : null;
                changed = true;
            }
            if (s.indoorPreset == null)
            {
                s.indoorPreset = EnvironmentAssetGenerator.Load(EnvironmentCatalog.IndoorShowroom);
                EditorUtility.SetDirty(s);
                changed = true;
            }
            spots.Add(s);
        }

        // ---- 屋外の場所 ----
        for (int i = 0; i < OutdoorNames.Length; i++)
        {
            GameObject go = UiFactory.FindRoot(scene, OutdoorNames[i]);
            if (go == null)
            {
                go = new GameObject(OutdoorNames[i]);
                SceneManager.MoveGameObjectToScene(go, scene);
                go.transform.position = new Vector3(Spacing * (i + 1), 0f, 0f);
                ShopSpot s = go.AddComponent<ShopSpot>();
                s.truckSpot = TruckSpot(go.transform);
                switch (i)
                {
                    case 0: BuildDriveIn(s); break;
                    case 1: BuildShotengai(s); break;
                    default: BuildPort(s); break;
                }
                changed = true;
            }
            ShopSpot spotComp = go.GetComponent<ShopSpot>();
            if (spotComp == null) continue;
            if (SetNightOverride(spotComp, i)) changed = true;
            spots.Add(spotComp);
        }

        // ---- 太陽 ----
        GameObject sunGo = UiFactory.FindRoot(scene, SunName);
        if (sunGo == null)
        {
            sunGo = new GameObject(SunName);
            SceneManager.MoveGameObjectToScene(sunGo, scene);
            sunGo.transform.rotation = Quaternion.Euler(50f, 160f, 0f);
            Light l = sunGo.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = 1.5f;
            l.shadows = LightShadows.Soft;
            l.enabled = false;   // はじめはショールーム（屋内）なので消しておく。再生中は ShopEnvironment が切り替える
            changed = true;
        }

        SerializedObject so = new SerializedObject(controller);
        UiFactory.SetRefs(so, "spots", spots.ToArray());
        so.ApplyModifiedPropertiesWithoutUndo();
        sun = sunGo.GetComponent<Light>();
        return changed;
    }

    /// <summary>商店街と港の夜に、場所の夜のプリセットを入れる（空いているときだけ）。入れたら true。</summary>
    static bool SetNightOverride(ShopSpot s, int outdoorIndex)
    {
        string id = outdoorIndex == 1 ? EnvironmentCatalog.NightShotengai : outdoorIndex == 2 ? EnvironmentCatalog.NightPort : null;
        if (id == null) return false;
        int night = (int)TimeOfDay.Mode.Night;
        if (s.timeOverrides == null || s.timeOverrides.Length < TimeOfDay.Names.Length)
        {
            EnvironmentPreset[] a = new EnvironmentPreset[TimeOfDay.Names.Length];
            if (s.timeOverrides != null) System.Array.Copy(s.timeOverrides, a, s.timeOverrides.Length);
            s.timeOverrides = a;
        }
        if (s.timeOverrides[night] != null) return false;
        s.timeOverrides[night] = EnvironmentAssetGenerator.Load(id);
        EditorUtility.SetDirty(s);
        return true;
    }

    /// <summary>今ある場所の名前（ボタン用。ShopScene の spots の順）。</summary>
    public static string[] SpotNames(ShopScene controller)
    {
        SerializedObject so = new SerializedObject(controller);
        SerializedProperty p = so.FindProperty("spots");
        List<string> names = new List<string>();
        for (int i = 0; p != null && i < p.arraySize; i++)
        {
            ShopSpot s = p.GetArrayElementAtIndex(i).objectReferenceValue as ShopSpot;
            names.Add(s != null ? s.displayName : "-");
        }
        return names.ToArray();
    }

    static Transform TruckSpot(Transform root)
    {
        GameObject go = new GameObject("TruckSpot");
        go.transform.SetParent(root, false);
        return go.transform;
    }

    // =====================================================================
    // ドライブインの駐車場（はじめは昼）
    //   向こうにドライブインの建物と大きな看板・自販機、その奥に林と山
    // =====================================================================
    static void BuildDriveIn(ShopSpot s)
    {
        s.displayName = "ドライブイン";
        s.defaultTime = TimeOfDay.Mode.Day;
        Transform root = s.transform;

        Material asphalt = Mat("Asphalt", new Color(0.13f, 0.13f, 0.14f), 0f, 0.35f);
        Material line = Mat("LineWhite", new Color(0.85f, 0.85f, 0.82f), 0f, 0.3f);
        Material wall = Mat("DriveInWall", new Color(0.86f, 0.82f, 0.72f), 0f, 0.2f);
        Material roof = Mat("DriveInRoof", new Color(0.7f, 0.16f, 0.12f), 0f, 0.4f);
        Material glass = Mat("WindowWarm", new Color(0.12f, 0.16f, 0.2f), 0.2f, 0.9f, new Color(1f, 0.8f, 0.55f), 1.3f);
        Material sign = Mat("SignOrange", new Color(1f, 0.5f, 0.08f), 0f, 0.5f, new Color(1f, 0.5f, 0.08f), 2.5f);
        Material signRed = Mat("SignRed", new Color(0.9f, 0.1f, 0.1f), 0f, 0.5f, new Color(1f, 0.15f, 0.1f), 2.5f);
        Material vend = Mat("Vending", new Color(0.85f, 0.9f, 0.95f), 0f, 0.6f, new Color(0.8f, 0.9f, 1f), 1.6f);
        Material pole = Mat("PoleGray", new Color(0.5f, 0.52f, 0.55f), 0.6f, 0.5f);
        Material lamp = Mat("LampHead", new Color(1f, 0.92f, 0.78f), 0f, 0.3f, new Color(1f, 0.9f, 0.72f), 3f);
        Material grass = Mat("Grass", new Color(0.2f, 0.32f, 0.16f), 0f, 0.1f);
        Material hill = Mat("Hill", new Color(0.2f, 0.3f, 0.22f), 0f, 0.05f);
        Material trunk = Mat("Trunk", new Color(0.25f, 0.18f, 0.12f), 0f, 0.1f);
        Material leaf = Mat("Leaf", new Color(0.12f, 0.26f, 0.12f), 0f, 0.1f);

        Box("Ground", root, new Vector3(0f, -0.05f, 0f), new Vector3(170f, 0.1f, 170f), asphalt);
        Box("Grass", root, new Vector3(0f, -0.2f, 0f), new Vector3(900f, 0.1f, 900f), grass);
        // 駐車枠の線
        for (int k = -4; k <= 4; k++)
            Box("Line" + (k + 5), root, new Vector3(-2.25f + 4.5f * k, 0.01f, 0f), new Vector3(0.15f, 0.02f, 14f), line);
        Box("LineBack", root, new Vector3(0f, 0.01f, -7f), new Vector3(40.65f, 0.02f, 0.15f), line);

        // ドライブインの建物
        Box("Building", root, new Vector3(-46f, 4f, 0f), new Vector3(14f, 8f, 40f), wall);
        Box("Eave", root, new Vector3(-38.5f, 8.2f, 0f), new Vector3(3f, 0.4f, 42f), roof);
        Box("RoofTop", root, new Vector3(-46f, 8.6f, 0f), new Vector3(15f, 0.6f, 41f), roof);
        Box("Windows", root, new Vector3(-38.9f, 3f, 0f), new Vector3(0.2f, 3f, 34f), glass);
        Box("SignBand", root, new Vector3(-38.8f, 6.6f, 0f), new Vector3(0.3f, 1.3f, 24f), signRed);
        for (int k = 0; k < 3; k++)
            Box("Vending" + (k + 1), root, new Vector3(-38.3f, 0.95f, 19f - k * 1.1f), new Vector3(0.9f, 1.9f, 1f), vend);

        // 大きな看板（ポールの上）
        Cylinder("SignPole", root, new Vector3(-30f, 6f, -24f), new Vector3(0.8f, 6f, 0.8f), pole);
        Box("SignBoard", root, new Vector3(-30f, 13.5f, -24f), new Vector3(1f, 4f, 9f), sign);

        // 街灯
        foreach (Vector2 p in new[] { new Vector2(-16f, -20f), new Vector2(-16f, 20f), new Vector2(16f, -24f), new Vector2(16f, 24f) })
            StreetLamp(root, new Vector3(p.x, 0f, p.y), 9f, pole, lamp, new Color(1f, 0.86f, 0.66f), 26f, 14f);

        // 林と山
        System.Random r = new System.Random(11);
        for (int k = 0; k < 16; k++)
        {
            float z = -75f + k * 10f + (float)r.NextDouble() * 4f;
            float x = -72f - (float)r.NextDouble() * 10f;
            float h = 6f + (float)r.NextDouble() * 5f;
            Cylinder("Trunk" + k, root, new Vector3(x, h * 0.3f, z), new Vector3(0.6f, h * 0.3f, 0.6f), trunk);
            Sphere("Leaf" + k, root, new Vector3(x, h * 0.75f, z), new Vector3(h * 0.8f, h * 0.7f, h * 0.8f), leaf);
        }
        Sphere("Hill1", root, new Vector3(-320f, -20f, 0f), new Vector3(300f, 90f, 260f), hill);
        Sphere("Hill2", root, new Vector3(-260f, -25f, -260f), new Vector3(260f, 80f, 240f), hill);
        Sphere("Hill3", root, new Vector3(-240f, -25f, 260f), new Vector3(280f, 70f, 220f), hill);
    }

    // =====================================================================
    // 商店街の入口の広場（はじめは夜）
    //   向こうに店の並び（看板・ショーウィンドウ・提灯）、奥にアーケードの入口
    // =====================================================================
    static void BuildShotengai(ShopSpot s)
    {
        s.displayName = "商店街";
        s.defaultTime = TimeOfDay.Mode.Night;
        Transform root = s.transform;

        Material paving = Mat("Paving", new Color(0.3f, 0.29f, 0.28f), 0f, 0.45f);
        Material road = Mat("Asphalt", new Color(0.13f, 0.13f, 0.14f), 0f, 0.35f);
        Material shutter = Mat("ShopFront", new Color(0.15f, 0.14f, 0.12f), 0.1f, 0.8f, new Color(1f, 0.78f, 0.52f), 1.1f);
        Material window = Mat("WindowWarm", new Color(0.12f, 0.16f, 0.2f), 0.2f, 0.9f, new Color(1f, 0.8f, 0.55f), 1.3f);
        Material lantern = Mat("Lantern", new Color(0.85f, 0.15f, 0.1f), 0f, 0.4f, new Color(1f, 0.25f, 0.12f), 2.2f);
        Material gate = Mat("GateFrame", new Color(0.32f, 0.33f, 0.36f), 0.7f, 0.5f);
        Material gateSign = Mat("GateSign", new Color(1f, 0.85f, 0.3f), 0f, 0.5f, new Color(1f, 0.8f, 0.25f), 3f);
        Material pole = Mat("PoleGray", new Color(0.5f, 0.52f, 0.55f), 0.6f, 0.5f);
        Material lamp = Mat("LampHead", new Color(1f, 0.92f, 0.78f), 0f, 0.3f, new Color(1f, 0.9f, 0.72f), 3f);

        Color[] facades =
        {
            new Color(0.55f, 0.5f, 0.45f), new Color(0.42f, 0.44f, 0.48f), new Color(0.6f, 0.55f, 0.48f),
            new Color(0.36f, 0.32f, 0.3f), new Color(0.5f, 0.46f, 0.42f), new Color(0.44f, 0.4f, 0.36f),
        };
        Color[] signs =
        {
            new Color(1f, 0.2f, 0.25f), new Color(1f, 0.8f, 0.2f), new Color(0.2f, 0.85f, 1f), new Color(1f, 0.35f, 0.8f),
            new Color(0.4f, 1f, 0.45f), new Color(1f, 0.55f, 0.15f), new Color(0.95f, 0.95f, 1f),
        };

        Box("Ground", root, new Vector3(0f, -0.05f, 0f), new Vector3(170f, 0.1f, 170f), paving);
        Box("Road", root, new Vector3(30f, -0.03f, 0f), new Vector3(14f, 0.1f, 170f), road);

        System.Random r = new System.Random(23);
        // 店の並び（向こう側、x = -36 の通り沿い）と、アーケードの入口の両脇（z = -46）
        ShopRow(root, "RowWest", new Vector3(-36f, 0f, -48f), Vector3.forward, 96f, Vector3.right, r, facades, signs, shutter, window);
        ShopRow(root, "RowNorthL", new Vector3(-36f, 0f, -46f), Vector3.right, 24f, Vector3.forward, r, facades, signs, shutter, window);
        ShopRow(root, "RowNorthR", new Vector3(12f, 0f, -46f), Vector3.right, 30f, Vector3.forward, r, facades, signs, shutter, window);

        // アーケードの入口（柱と、光る看板の梁）
        Box("GatePillarL", root, new Vector3(-11f, 4.5f, -44f), new Vector3(1f, 9f, 1f), gate);
        Box("GatePillarR", root, new Vector3(11f, 4.5f, -44f), new Vector3(1f, 9f, 1f), gate);
        Box("GateBeam", root, new Vector3(0f, 9.5f, -44f), new Vector3(24f, 1.2f, 1.2f), gate);
        Box("GateSign", root, new Vector3(0f, 9.5f, -43.3f), new Vector3(16f, 1.6f, 0.2f), gateSign);
        Box("ArcadeRoof", root, new Vector3(0f, 9f, -60f), new Vector3(22f, 0.4f, 30f), gate);

        // 提灯（店の前と、入口の梁）
        for (int k = 0; k < 24; k++)
            Sphere("Lantern" + k, root, new Vector3(-30.5f, 5f, -44f + k * 4f), new Vector3(0.7f, 0.9f, 0.7f), lantern);
        for (int k = 0; k < 7; k++)
            Sphere("GateLantern" + k, root, new Vector3(-9f + k * 3f, 8.2f, -43.2f), new Vector3(0.7f, 0.9f, 0.7f), lantern);

        // 明かり（店先の暖かい光と、入口、手前の街灯）
        foreach (float z in new[] { -30f, -10f, 10f, 30f })
            PointLight(root, "ShopLight" + z, new Vector3(-31f, 4f, z), new Color(1f, 0.72f, 0.45f), 16f, 10f);
        PointLight(root, "GateLight", new Vector3(0f, 7.5f, -40f), new Color(1f, 0.8f, 0.5f), 18f, 12f);
        foreach (float z in new[] { -26f, 26f })
            StreetLamp(root, new Vector3(22f, 0f, z), 8f, pole, lamp, new Color(1f, 0.86f, 0.66f), 22f, 10f);
    }

    /// <summary>店の並び：start から along の向きに length だけ、店先を front に向けて建物を並べる。</summary>
    static void ShopRow(Transform root, string name, Vector3 start, Vector3 along, float length, Vector3 front,
        System.Random r, Color[] facades, Color[] signs, Material shutter, Material window)
    {
        Transform row = new GameObject(name).transform;
        row.SetParent(root, false);
        Quaternion rot = Quaternion.LookRotation(front);   // 建物のローカル +z が店先
        float pos = 0f;
        int n = 0;
        while (pos < length - 4f)
        {
            float w = Mathf.Min(7f + (float)r.NextDouble() * 4f, length - pos);
            float h = 6.5f + (float)r.NextDouble() * 7f;
            const float depth = 10f;
            Vector3 c = start + along * (pos + w * 0.5f) - front * (depth * 0.5f);
            Transform b = new GameObject("Shop" + n).transform;
            b.SetParent(row, false);
            b.localPosition = c;
            b.localRotation = rot;
            Material facade = Mat("Facade" + (n % facades.Length), facades[(n * 5 + 1) % facades.Length], 0f, 0.25f);
            Color sc = signs[r.Next(signs.Length)];
            Material sign = Mat("ShopSign" + System.Array.IndexOf(signs, sc), sc, 0f, 0.5f, sc, 2.4f);
            Box("Body", b, new Vector3(0f, h * 0.5f, 0f), new Vector3(w - 0.3f, h, depth), facade);
            Box("Front", b, new Vector3(0f, 1.45f, depth * 0.5f + 0.05f), new Vector3(w - 1.4f, 2.6f, 0.15f), shutter);
            Box("Sign", b, new Vector3(0f, 3.55f, depth * 0.5f + 0.15f), new Vector3(w - 0.8f, 1.1f, 0.3f), sign);
            // 上の階の窓（いくつかだけ明かりが付いている）
            for (float y = 5.5f; y < h - 1f; y += 3f)
                for (int k = 0; k < 2; k++)
                {
                    float x = (k == 0 ? -0.25f : 0.25f) * w;
                    bool lit = r.NextDouble() < 0.55;
                    Box("Window", b, new Vector3(x, y, depth * 0.5f + 0.05f), new Vector3(1.4f, 1.3f, 0.12f), lit ? window : facade);
                }
            pos += w;
            n++;
        }
    }

    // =====================================================================
    // 港の岸壁（はじめは夕方）
    //   向こうに海と対岸の街の明かり、横にガントリークレーンとコンテナ
    // =====================================================================
    static void BuildPort(ShopSpot s)
    {
        s.displayName = "港";
        s.defaultTime = TimeOfDay.Mode.Evening;
        Transform root = s.transform;

        Material concrete = Mat("Concrete", new Color(0.42f, 0.42f, 0.4f), 0f, 0.3f);
        Material water = Mat("Water", new Color(0.03f, 0.08f, 0.12f), 0.3f, 0.97f);
        Material edge = Mat("EdgeYellow", new Color(0.95f, 0.75f, 0.1f), 0f, 0.4f);
        Material bollard = Mat("Bollard", new Color(0.12f, 0.12f, 0.13f), 0.5f, 0.5f);
        Material craneRed = Mat("CraneRed", new Color(0.78f, 0.18f, 0.14f), 0.4f, 0.4f);
        Material craneWhite = Mat("CraneWhite", new Color(0.85f, 0.85f, 0.85f), 0.4f, 0.4f);
        Material beacon = Mat("Beacon", new Color(1f, 0.1f, 0.05f), 0f, 0.4f, new Color(1f, 0.1f, 0.05f), 4f);
        Material city = Mat("CityDark", new Color(0.09f, 0.1f, 0.13f), 0.2f, 0.5f);
        Material cityLights = Mat("CityWindows", new Color(0.2f, 0.18f, 0.15f), 0f, 0.5f, new Color(1f, 0.82f, 0.55f), 1.8f);
        Material pole = Mat("PoleGray", new Color(0.5f, 0.52f, 0.55f), 0.6f, 0.5f);
        Material sodium = Mat("LampSodium", new Color(1f, 0.75f, 0.45f), 0f, 0.3f, new Color(1f, 0.7f, 0.4f), 3f);
        Color[] boxColors =
        {
            new Color(0.7f, 0.15f, 0.12f), new Color(0.15f, 0.3f, 0.6f), new Color(0.2f, 0.5f, 0.3f),
            new Color(0.85f, 0.5f, 0.12f), new Color(0.75f, 0.75f, 0.72f), new Color(0.45f, 0.2f, 0.4f),
        };

        // 岸壁（x = -30 が海との境目）と海
        Box("Quay", root, new Vector3(25f, -1f, 0f), new Vector3(110f, 2f, 170f), concrete);
        Box("Water", root, new Vector3(0f, -1.6f, 0f), new Vector3(1600f, 0.2f, 1600f), water);
        Box("EdgeLine", root, new Vector3(-29.6f, 0.01f, 0f), new Vector3(0.4f, 0.02f, 170f), edge);
        for (int k = 0; k < 9; k++)
            Cylinder("Bollard" + k, root, new Vector3(-28.8f, 0.4f, -40f + k * 10f), new Vector3(0.7f, 0.4f, 0.7f), bollard);

        // ガントリークレーン（岸壁の奥。腕は海の上へ）
        Transform crane = new GameObject("Crane").transform;
        crane.SetParent(root, false);
        crane.localPosition = new Vector3(-16f, 0f, -48f);
        foreach (Vector2 p in new[] { new Vector2(-10f, -6f), new Vector2(-10f, 6f), new Vector2(10f, -6f), new Vector2(10f, 6f) })
            Box("Leg", crane, new Vector3(p.x, 15f, p.y), new Vector3(1.2f, 30f, 1.2f), craneRed);
        Box("BeamL", crane, new Vector3(0f, 30f, -6f), new Vector3(22f, 1.4f, 1.2f), craneRed);
        Box("BeamR", crane, new Vector3(0f, 30f, 6f), new Vector3(22f, 1.4f, 1.2f), craneRed);
        Box("Cross", crane, new Vector3(0f, 18f, -6f), new Vector3(20f, 0.8f, 0.8f), craneWhite);
        Box("Cross2", crane, new Vector3(0f, 18f, 6f), new Vector3(20f, 0.8f, 0.8f), craneWhite);
        Box("Boom", crane, new Vector3(-22f, 33f, 0f), new Vector3(68f, 1.6f, 3f), craneWhite);
        Box("Cabin", crane, new Vector3(-6f, 31f, 0f), new Vector3(3f, 2.4f, 3f), craneWhite);
        Sphere("Beacon", crane, new Vector3(-55f, 34.4f, 0f), new Vector3(0.8f, 0.8f, 0.8f), beacon);
        Sphere("Beacon2", crane, new Vector3(10f, 31.2f, 6f), new Vector3(0.8f, 0.8f, 0.8f), beacon);

        // コンテナ（奥と手前の横）
        System.Random r = new System.Random(37);
        for (int k = 0; k < 14; k++)
        {
            int col = k % 7, layer = k / 7;
            Vector3 p = new Vector3(8f + col * 3.1f, 1.3f + layer * 2.6f, -58f);
            if (layer == 1 && r.NextDouble() < 0.3) continue;
            Color c = boxColors[r.Next(boxColors.Length)];
            Box("Container" + k, root, p, new Vector3(2.6f, 2.6f, 12f), Mat("Container" + System.Array.IndexOf(boxColors, c), c, 0.3f, 0.35f));
        }
        for (int k = 0; k < 4; k++)
        {
            Color c = boxColors[r.Next(boxColors.Length)];
            Box("SideContainer" + k, root, new Vector3(46f, 1.3f + (k / 2) * 2.6f, -12f + (k % 2) * 13f), new Vector3(2.6f, 2.6f, 12f),
                Mat("Container" + System.Array.IndexOf(boxColors, c), c, 0.3f, 0.35f));
        }

        // 対岸の街（海の向こう、x = -420 あたり）
        for (int k = 0; k < 26; k++)
        {
            float z = -520f + k * 40f + (float)r.NextDouble() * 18f;
            float x = -400f - (float)r.NextDouble() * 120f;
            float h = 18f + (float)r.NextDouble() * 70f;
            float w = 18f + (float)r.NextDouble() * 20f;
            Box("CityBlock" + k, root, new Vector3(x, h * 0.5f - 1.5f, z), new Vector3(w, h, w), city);
            int bands = 1 + r.Next(3);
            for (int b = 0; b < bands; b++)
            {
                float y = 6f + (float)r.NextDouble() * (h - 10f);
                Box("CityLights" + k + "_" + b, root, new Vector3(x + w * 0.5f + 0.2f, y, z), new Vector3(0.3f, 1.6f, w * 0.8f), cityLights);
            }
        }

        // 高い街灯（ナトリウム灯の色）
        foreach (Vector2 p in new[] { new Vector2(-24f, -26f), new Vector2(-24f, 26f), new Vector2(26f, -30f), new Vector2(26f, 30f) })
            StreetLamp(root, new Vector3(p.x, 0f, p.y), 14f, pole, sodium, new Color(1f, 0.72f, 0.42f), 40f, 18f);
    }

    // =====================================================================
    // 部品
    // =====================================================================
    static void StreetLamp(Transform root, Vector3 at, float height, Material pole, Material head, Color color, float range, float intensity)
    {
        Transform t = new GameObject("StreetLamp").transform;
        t.SetParent(root, false);
        t.localPosition = at;
        Cylinder("Pole", t, new Vector3(0f, height * 0.5f, 0f), new Vector3(0.35f, height * 0.5f, 0.35f), pole);
        Box("Head", t, new Vector3(0f, height + 0.1f, 0f), new Vector3(1.4f, 0.25f, 0.6f), head);
        PointLight(t, "Light", new Vector3(0f, height - 0.4f, 0f), color, range, intensity);
    }

    static void PointLight(Transform parent, string name, Vector3 pos, Color color, float range, float intensity)
    {
        GameObject l = new GameObject(name);
        l.transform.SetParent(parent, false);
        l.transform.localPosition = pos;
        Light pl = l.AddComponent<Light>();
        pl.type = LightType.Point;
        pl.range = range;
        pl.intensity = intensity;
        pl.color = color;
        pl.shadows = LightShadows.None;
    }

    static void Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
    {
        GarageSceneBuilder.Box(name, parent, pos, size, mat);
    }

    static void Cylinder(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat) { Prim(PrimitiveType.Cylinder, name, parent, pos, scale, mat); }
    static void Sphere(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat) { Prim(PrimitiveType.Sphere, name, parent, pos, scale, mat); }

    static void Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    /// <summary>
    /// 材質をアセットとして保存する（すでにあればそれを使う）。emission が 0 より大きいと、glowColor × emission で光る。
    /// 光の強さは再生中に ShopSpot が時間帯に合わせて変える（材質そのものは書き換えない）。
    /// </summary>
    static Material Mat(string name, Color color, float metallic, float smoothness, Color glowColor = default(Color), float emission = 0f)
    {
        UiFactory.EnsureFolder(MaterialFolder);
        string path = MaterialFolder + "/" + name + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Material m = new Material(tmp.GetComponent<MeshRenderer>().sharedMaterial);
        Object.DestroyImmediate(tmp);
        m.color = color;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
        if (emission > 0f && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", glowColor * emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
