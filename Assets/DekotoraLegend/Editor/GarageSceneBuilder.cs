// 車庫（Garage シーン）の建物・照明・カメラ・画面（uGUI）を置く（エディタ専用）
// ・メニュー「デコトラ・レジェンド → 車庫の UI を作る」で Garage.unity を開いて作り、保存する
// ・一覧の1行（案件・パーツ・見出し・ステータス）は Assets/DekotoraLegend/UI/Garage のプレハブ
// ・建物の材質は Assets/DekotoraLegend/Materials/Garage に保存する
// ・すでにあるもの（GarageBuilding・GarageCanvas・プレハブ・材質）は作り直さない（手で直した内容を消さないため）
// ・前の版で作った GarageCanvas には、足りないもの（ハブメニュー・ショップへのボタン・戻るボタン）だけを足し、ボタンのつなぎ先を今の流れに直す
// ・建物・材質・プレハブを作る関数の一部は ShopSceneBuilder からも使う
// ・空・光・霧・画面の仕上げは環境プリセット「車庫の中」（Indoor_Garage）。シーンに「Environment」（SceneEnvironment）を置く
// ・カスタマイズの画面はショップと同じ配置（左に細いパーツ一覧と整備・補給、右下にステータスの帯、右上にビュー操作のボタン）。
//   ステータスの帯・ビュー操作・パーツの1行のプレハブは ShopSceneBuilder のものを使う。
//   前の版の配置（右にステータスの大きいパネル）の GarageCanvas は、聞いてからカスタマイズの部分（PrepPanel・StatusPanel）だけ作り直す。
//   メニュー「デコトラ・レジェンド → 車庫のカスタマイズ画面を作り直す」なら、聞かずにその部分を作り直す
using DekotoraLegend;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Text = UnityEngine.UI.Text;

public static class GarageSceneBuilder
{
    const string CanvasName = "GarageCanvas";
    const string BuildingName = "GarageBuilding";
    const string PrefabFolder = "Assets/DekotoraLegend/UI/Garage";
    const string MaterialFolder = "Assets/DekotoraLegend/Materials/Garage";
    const string CustomizeNote = "持っているパーツの付け外し、修理・給油・休憩";

    internal static readonly Color[] StatColors =
    {
        new Color(1f, 0.45f, 0.3f), new Color(0.35f, 0.85f, 1f), new Color(0.75f, 0.75f, 0.8f),
        new Color(1f, 0.4f, 0.85f), new Color(1f, 0.8f, 0.25f), new Color(0.4f, 1f, 0.5f),
    };

    [MenuItem("デコトラ・レジェンド/車庫の UI を作る")]
    public static void BuildFromMenu()
    {
        Scene scene;
        if (!UiFactory.OpenSceneForEdit(GameScenes.Garage, out scene)) return;
        bool rebuild = false;
        GameObject old = UiFactory.FindRoot(scene, CanvasName);
        if (old != null && IsOldCustomize(old.transform))
            rebuild = EditorUtility.DisplayDialog("車庫の UI",
                "カスタマイズの画面が前の版の配置（右にステータスの大きいパネル）です。\nショップと同じ配置（左に細い一覧・右下にステータスの帯・トラックのビュー操作）で作り直しますか？\n"
                + "作り直すのはカスタマイズの部分（PrepPanel・StatusPanel）だけです。そこに手で加えた変更は消えます。",
                "作り直す", "そのまま");
        if (Build(scene, rebuild)) EditorSceneManager.SaveScene(scene);
    }

    [MenuItem("デコトラ・レジェンド/車庫のカスタマイズ画面を作り直す")]
    public static void RebuildCustomizeFromMenu()
    {
        if (!EditorUtility.DisplayDialog("車庫のカスタマイズ画面を作り直す",
            "GarageCanvas のカスタマイズの部分（パーツ一覧・ステータス・ビュー操作のボタン）を消して、ショップと同じ配置で作り直します。\n"
            + "そこに手で加えた変更は消えます（ハブ・依頼・積み込みの画面はそのまま）。", "作り直す", "やめる")) return;
        Scene scene;
        if (!UiFactory.OpenSceneForEdit(GameScenes.Garage, out scene)) return;
        if (Build(scene, true)) EditorSceneManager.SaveScene(scene);
    }

    /// <summary>シーンに車庫の建物と画面を置く。何か置いたら true。</summary>
    public static bool Build(Scene scene) { return Build(scene, false); }

    /// <summary>rebuildCustomize が true なら、今のカスタマイズの部分を消して作り直す。</summary>
    public static bool Build(Scene scene, bool rebuildCustomize)
    {
        bool changed = false;
        GarageScene controller = UiFactory.FindOrCreateRoot<GarageScene>(scene, GameScenes.Garage);
        UiFactory.EnsureEventSystem(scene);
        bool hadCamera = scene.GetRootGameObjects().Length > 0 && System.Array.Exists(scene.GetRootGameObjects(), g => g.GetComponentInChildren<Camera>(true) != null);
        Camera cam = UiFactory.EnsureCamera(scene, new Color(0.05f, 0.05f, 0.06f));
        if (!hadCamera) SetupGarageCamera(cam);

        if (UiFactory.FindRoot(scene, BuildingName) == null)
        {
            SetupEnvironment(scene);
            BuildBuilding(scene);
            changed = true;
        }
        Transform spot = EnsureTruckSpot(scene);
        // 空・光・霧・画面の仕上げ（環境プリセット「車庫の中」）。前の版で作った車庫にも足す
        if (UiFactory.FindRoot(scene, "Environment") == null) changed = true;
        EnvironmentAssetGenerator.EnsureSceneEnvironment(scene, cam, null, EnvironmentCatalog.IndoorGarage);

        GameObject canvasGo = UiFactory.FindRoot(scene, CanvasName);
        if (canvasGo != null)
        {
            Debug.Log("[GarageSceneBuilder] " + CanvasName + " はもうあります（作り直さず、足りないものだけ足します）。");
            Selection.activeGameObject = canvasGo;
        }
        else
        {
            canvasGo = BuildCanvas(scene, controller);
            changed = true;
        }
        if (EnsureCustomize(canvasGo.transform, controller, rebuildCustomize)) changed = true;
        if (AddHub(canvasGo.transform, controller)) changed = true;

        SerializedObject so = new SerializedObject(controller);
        UiFactory.SetRef(so, "truckSpot", spot);
        UiFactory.SetRef(so, "sceneCamera", cam);
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        if (changed) Debug.Log("[GarageSceneBuilder] 車庫を " + scene.path + " に作りました。");
        return true;
    }

    // =====================================================================
    // 環境・カメラ・建物
    // =====================================================================
    internal static void SetupEnvironment(Scene scene)
    {
        // 環境の設定はシーンごとに保存される。いったんこのシーンを「アクティブ」にして書き込む
        Scene prev = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(scene);
        RenderSettings.skybox = null;
        RenderSettings.fog = false;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.22f, 0.22f, 0.26f);
        if (prev.IsValid() && prev.isLoaded) SceneManager.SetActiveScene(prev);
    }

    internal static void SetupGarageCamera(Camera c)
    {
        c.clearFlags = CameraClearFlags.SolidColor;
        c.nearClipPlane = 0.1f;
        c.farClipPlane = 300f;
        c.cullingMask = ~((1 << NaviMap.NaviLayer) | (1 << SignPainter.SignLayer));
        // 再生すると ChaseCamera がトラックの前に回り込む。エディタで見やすいように仮の位置に置いておく
        c.transform.position = new Vector3(6f, 4f, 14f);
        c.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 1.8f, 0f) - c.transform.position);
    }

    internal static Transform EnsureTruckSpot(Scene scene)
    {
        GameObject go = UiFactory.FindRoot(scene, "TruckSpot");
        if (go == null)
        {
            go = new GameObject("TruckSpot");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = Vector3.zero;
        }
        return go.transform;
    }

    static void BuildBuilding(Scene scene)
    {
        GameObject rootGo = new GameObject(BuildingName);
        SceneManager.MoveGameObjectToScene(rootGo, scene);
        Transform root = rootGo.transform;

        UiFactory.EnsureFolder(MaterialFolder);
        Material floor = SaveMaterial("Floor", new Color(0.16f, 0.16f, 0.17f), 0f, 0f, 0.55f);
        Material wall = SaveMaterial("Wall", new Color(0.28f, 0.29f, 0.31f), 0f, 0f, 0.2f);
        Material stripe = SaveMaterial("Stripe", new Color(0.95f, 0.75f, 0.1f), 0.4f, 0f, 0.3f);
        Material lamp = SaveMaterial("Lamp", new Color(1f, 0.95f, 0.85f), 3f, 0f, 0.3f);

        Box("Floor", root, new Vector3(0f, -0.05f, 0f), new Vector3(40f, 0.1f, 44f), floor);
        Box("WallBack", root, new Vector3(0f, 6f, -22f), new Vector3(40f, 12f, 0.4f), wall);
        Box("WallLeft", root, new Vector3(-20f, 6f, 0f), new Vector3(0.4f, 12f, 44f), wall);
        Box("WallRight", root, new Vector3(20f, 6f, 0f), new Vector3(0.4f, 12f, 44f), wall);
        Box("Ceiling", root, new Vector3(0f, 12f, 0f), new Vector3(40f, 0.3f, 44f), wall);
        // 駐車枠の線
        Box("LineL", root, new Vector3(-2.2f, 0.01f, 0f), new Vector3(0.15f, 0.02f, 13f), stripe);
        Box("LineR", root, new Vector3(2.2f, 0.01f, 0f), new Vector3(0.15f, 0.02f, 13f), stripe);

        // 天井の照明（作業灯）
        for (int i = -1; i <= 1; i++)
        {
            GameObject l = new GameObject("CeilingLight" + (i + 2));
            l.transform.SetParent(root, false);
            l.transform.localPosition = new Vector3(i * 7f, 11f, 2f);
            Light pl = l.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.range = 26f;
            pl.intensity = 14f;
            pl.color = new Color(1f, 0.93f, 0.82f);
            Box("Lamp" + (i + 2), root, new Vector3(i * 7f, 11.8f, 2f), new Vector3(2.4f, 0.1f, 0.5f), lamp);
        }
        GameObject key = new GameObject("KeyLight");
        key.transform.SetParent(root, false);
        key.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        Light d = key.AddComponent<Light>();
        d.type = LightType.Directional;
        d.intensity = 0.5f;
        d.shadows = LightShadows.Soft;
    }

    internal static void Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    /// <summary>材質をアセットとして保存する（すでにあればそれを使う）。</summary>
    static Material SaveMaterial(string name, Color color, float emission, float metallic, float smoothness)
    {
        return SaveMaterial(MaterialFolder, name, color, emission, metallic, smoothness);
    }

    internal static Material SaveMaterial(string folder, string name, Color color, float emission, float metallic, float smoothness)
    {
        UiFactory.EnsureFolder(folder);
        string path = folder + "/" + name + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        // 使っているレンダーパイプラインの標準の材質を元にする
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
            m.SetColor("_EmissionColor", color * emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // =====================================================================
    // 画面
    // =====================================================================
    static GameObject BuildCanvas(Scene scene, GarageScene controller)
    {
        UiFactory.EnsureFolder(PrefabFolder);
        JobItemView jobItem = JobItemPrefab();

        RectTransform canvas = UiFactory.MakeCanvas(scene, CanvasName);
        SerializedObject so = new SerializedObject(controller);

        // ---- 上の帯 ----
        RectTransform bar = UiFactory.Child("StatusBar", canvas);
        UiFactory.Anchor(bar, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 64f));
        UiFactory.Fill(bar, UiFactory.PanelColor);
        Text status = UiFactory.Label("StatusText", bar, "車庫　｜　所持金 ¥0", 22, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft);
        UiFactory.AnchorOffsets(status.rectTransform, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(-220f, 0f));
        UnityEngine.UI.Button toTitle = UiFactory.Button("TitleButton", bar, "タイトルへ", 44f, 24);
        UiFactory.Anchor((RectTransform)toTitle.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(170f, 44f));
        UnityEventTools.AddPersistentListener(toTitle.onClick, controller.GoToTitle);
        UiFactory.SetRef(so, "statusText", status);

        // ---- ① 案件選択 ----
        RectTransform jobs = LeftPanel("JobsPanel", canvas);
        UiFactory.Para("HeaderText", jobs, "案件選択", UiFactory.TitleSize, Color.white, true);
        Text weather = UiFactory.Para("WeatherText", jobs, "今夜の天気：晴れ", UiFactory.SmallSize, UiFactory.SmallColor);
        UnityEngine.UI.ScrollRect jobScroll;
        RectTransform jobList = UiFactory.ScrollList("JobScroll", jobs, out jobScroll);
        UiFactory.SetRef(so, "jobsPanel", jobs.gameObject);
        UiFactory.SetRef(so, "weatherText", weather);
        UiFactory.SetRef(so, "jobList", jobList);
        UiFactory.SetRef(so, "jobItemPrefab", jobItem);

        // ---- ② カスタマイズ（ショップと同じ配置。Build の EnsureCustomize が置く）----

        // ---- ③ 積み込み ----
        RectTransform loading = LeftPanel("LoadingPanel", canvas);
        UiFactory.Para("HeaderText", loading, "積み込み", UiFactory.TitleSize, Color.white, true);
        Text jobText = UiFactory.Para("JobText", loading, "案件名　荷物：-", UiFactory.BodySize, Color.white);
        UiFactory.Para("BalanceHeader", loading, "重量配分", UiFactory.HeadSize, Color.white, true);
        RectTransform balanceRow = UiFactory.Child("BalanceRow", loading);
        UiFactory.Height(balanceRow, 56f);
        UnityEngine.UI.HorizontalLayoutGroup h = balanceRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        h.spacing = 10f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        UnityEngine.UI.ToggleGroup group = balanceRow.gameObject.AddComponent<UnityEngine.UI.ToggleGroup>();
        group.allowSwitchOff = false;
        string[] balanceNames = { "前寄り", "中央", "後ろ寄り" };
        UnityEngine.UI.Toggle[] balance = new UnityEngine.UI.Toggle[3];
        for (int i = 0; i < 3; i++)
        {
            balance[i] = UiFactory.Toggle("Balance" + (LoadBalance)i, balanceRow, balanceNames[i], 52f, 26, i == (int)LoadBalance.Center);
            balance[i].group = group;
        }
        UnityEventTools.AddPersistentListener(balance[0].onValueChanged, controller.SetBalanceFront);
        UnityEventTools.AddPersistentListener(balance[1].onValueChanged, controller.SetBalanceCenter);
        UnityEventTools.AddPersistentListener(balance[2].onValueChanged, controller.SetBalanceRear);
        Text balanceNote = UiFactory.Para("BalanceNoteText", loading, "バランス型。迷ったらこれ。", UiFactory.SmallSize, UiFactory.SmallColor);
        UiFactory.Para("StrapHeader", loading, "荷崩れ対策", UiFactory.HeadSize, Color.white, true);
        UnityEngine.UI.Toggle strap = UiFactory.Toggle("StrapToggle", loading, "固定ベルトを使う", 52f, 26, false);
        UnityEventTools.AddPersistentListener(strap.onValueChanged, controller.SetStrapped);
        UiFactory.Para("StrapNoteText", loading, "荷物へのダメージを半分にする。壊れやすい荷物ほど効果が大きい。", UiFactory.SmallSize, UiFactory.SmallColor);
        Text summary = UiFactory.Para("SummaryText", loading, "納期 -　報酬 -　届け先 -", UiFactory.BodySize, Color.white);
        UiFactory.Spacer(loading, 12f);
        Text fuelWarning = UiFactory.Para("FuelWarningText", loading, "燃料が少ない。ガス欠になると配送失敗。", UiFactory.BodySize, UiFactory.Warn);
        UnityEngine.UI.Button depart = UiFactory.Button("DepartButton", loading, "出発する", 64f, 34);
        UiFactory.Para("ControlsText", loading,
            "操作：W/S または ↑/↓ = アクセル・ブレーキ（停止中のSで後退）　A/D または ←/→ = ハンドル\nSpace = サイドブレーキ　C = 視点切替　M = BGM　F = 撮影　Esc = 一時停止",
            UiFactory.SmallSize, UiFactory.SmallColor);
        UnityEventTools.AddPersistentListener(depart.onClick, controller.Depart);
        UiFactory.SetRef(so, "loadingPanel", loading.gameObject);
        UiFactory.SetRef(so, "jobText", jobText);
        UiFactory.SetRefs(so, "balanceToggles", balance);
        UiFactory.SetRef(so, "balanceNoteText", balanceNote);
        UiFactory.SetRef(so, "strapToggle", strap);
        UiFactory.SetRef(so, "summaryText", summary);
        UiFactory.SetRef(so, "fuelWarningText", fuelWarning);
        UiFactory.SetRef(so, "departButton", depart);

        // ---- お知らせ（上のほう。カスタマイズのビュー操作を置くとき、案内の下へずらす）----
        RectTransform toast = UiFactory.Child("Toast", canvas);
        PlaceToast(toast);
        UiFactory.Fill(toast, UiFactory.PanelColor, true);
        Text toastText = UiFactory.Label("ToastText", toast, "お知らせ", UiFactory.HeadSize, FontStyle.Bold, Color.white);
        UiFactory.Stretch(toastText.rectTransform);
        UiFactory.SetRef(so, "toast", toast.gameObject);
        UiFactory.SetRef(so, "toastText", toastText);

        so.ApplyModifiedPropertiesWithoutUndo();

        toast.gameObject.SetActive(false);
        Selection.activeGameObject = canvas.gameObject;
        return canvas.gameObject;
    }

    // =====================================================================
    // カスタマイズ（ショップと同じ配置）
    // =====================================================================
    /// <summary>カスタマイズの部分が前の版の配置か（右下のステータスの帯が無い）。</summary>
    static bool IsOldCustomize(Transform canvas)
    {
        return canvas.Find("StatusStrip") == null;
    }

    /// <summary>お知らせを上のほう（トラックの見える場所の上。ショップと同じ）に置く。</summary>
    static void PlaceToast(RectTransform toast)
    {
        UiFactory.Anchor(toast, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2((ShopSceneBuilder.Margin + ShopSceneBuilder.ListWidth) * 0.5f, -84f), new Vector2(820f, 60f));
    }

    /// <summary>
    /// カスタマイズの部分を今の配置にする。無ければ作る。前の版の配置なら、rebuild のときだけ作り直す。
    /// ビュー操作のボタンが無ければ足す。何か変えたら true。
    /// </summary>
    static bool EnsureCustomize(Transform canvas, GarageScene controller, bool rebuild)
    {
        bool changed = false;
        bool hasOld = canvas.Find("PrepPanel") != null || canvas.Find("StatusPanel") != null;
        if (IsOldCustomize(canvas))
        {
            if (hasOld && !rebuild)
            {
                Debug.Log("[GarageSceneBuilder] カスタマイズの画面は前の版の配置です。メニュー「デコトラ・レジェンド → 車庫のカスタマイズ画面を作り直す」でショップと同じ配置にできます。");
                return false;
            }
            foreach (string name in new[] { "PrepPanel", "StatusPanel", "ViewBar", "ViewHelpText", "ViewModeHint" })
            {
                Transform t = canvas.Find(name);
                if (t != null) Object.DestroyImmediate(t.gameObject);
            }
            BuildCustomize(canvas, controller);
            Transform toast = canvas.Find("Toast");
            if (toast != null) PlaceToast((RectTransform)toast);
            changed = true;
        }
        if (canvas.Find("ViewBar") == null)
        {
            AddCustomizeView(canvas, controller);
            changed = true;
        }
        if (changed)
        {
            // エディタではハブメニューだけ見えるようにしておく（再生中は GarageScene が切り替える）
            foreach (string name in new[] { "PrepPanel", "StatusStrip", "ViewBar", "ViewHelpText", "ViewModeHint" })
            {
                Transform t = canvas.Find(name);
                if (t != null) t.gameObject.SetActive(false);
            }
        }
        return changed;
    }

    /// <summary>左に細いパーツ一覧（下に整備・補給とハブに戻る）、右下にステータスの帯を置き、GarageScene につなぐ。</summary>
    static void BuildCustomize(Transform canvas, GarageScene controller)
    {
        PartItemView partRow = ShopSceneBuilder.ShopPartRowPrefab();
        Text sectionLabel = SectionLabelPrefab();
        StatRowView statCell = ShopSceneBuilder.StatCellPrefab();
        SerializedObject so = new SerializedObject(controller);
        float margin = ShopSceneBuilder.Margin, listWidth = ShopSceneBuilder.ListWidth;

        // ---- 左：パーツ一覧と整備・補給 ----
        RectTransform prep = UiFactory.Panel("PrepPanel", canvas);
        UiFactory.AnchorOffsets(prep, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(margin, margin), new Vector2(margin + listWidth, -90f));
        UnityEngine.UI.VerticalLayoutGroup v = prep.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
        if (v != null) v.padding = new RectOffset(20, 20, 18, 18);
        UiFactory.Para("HeaderText", prep, "カスタマイズ", UiFactory.TitleSize, Color.white, true);
        UiFactory.Para("NoteText", prep, "行を選ぶと説明と、付けたときのステータスが出る。新しいパーツはパーツショップで買える。",
            UiFactory.SmallSize, UiFactory.SmallColor);
        UnityEngine.UI.ScrollRect partScroll;
        RectTransform partList = UiFactory.ScrollList("PartScroll", prep, out partScroll);
        UiFactory.Para("ServiceHeader", prep, "整備・補給", UiFactory.HeadSize, Color.white, true);
        UnityEngine.UI.Button repair = UiFactory.Button("RepairButton", prep, "修理する", 44f, 20);
        UnityEngine.UI.Button fuel = UiFactory.Button("FuelButton", prep, "給油", 44f, 20);
        UnityEngine.UI.Button rest = UiFactory.Button("RestButton", prep, "仮眠と食事", 44f, 20);
        UnityEngine.UI.Button back = UiFactory.Button("BackToHubButton", prep, "ハブに戻る", 52f, 26);
        UnityEventTools.AddPersistentListener(repair.onClick, controller.Repair);
        UnityEventTools.AddPersistentListener(fuel.onClick, controller.Refuel);
        UnityEventTools.AddPersistentListener(rest.onClick, controller.Rest);
        UnityEventTools.AddPersistentListener(back.onClick, controller.ShowHub);

        // ---- 右下：ステータスの帯（右端に荷物と大きさ）----
        Text compare;
        Object[] statRefs;
        RectTransform side;
        RectTransform strip = ShopSceneBuilder.StatusStrip(canvas, statCell, "InfoColumn", out compare, out statRefs, out side);
        Text loadText = UiFactory.Para("LoadText", side, "荷物なし", 18, UiFactory.SmallColor);
        Text sizeText = UiFactory.Para("SizeText", side, "車高 - cm　車幅 - m", 18, UiFactory.SmallColor);

        // お知らせより奥に置く
        Transform toast = canvas.Find("Toast");
        if (toast != null) toast.SetAsLastSibling();

        UiFactory.SetRef(so, "prepPanel", prep.gameObject);
        UiFactory.SetRef(so, "partList", partList);
        UiFactory.SetRef(so, "partItemPrefab", partRow);
        UiFactory.SetRef(so, "sectionLabelPrefab", sectionLabel);
        UiFactory.SetRef(so, "statusPanel", strip.gameObject);
        UiFactory.SetRefs(so, "statRows", statRefs);
        UiFactory.SetRef(so, "compareText", compare);
        UiFactory.SetRef(so, "loadText", loadText);
        UiFactory.SetRef(so, "sizeText", sizeText);
        UiFactory.SetRef(so, "repairButton", repair);
        UiFactory.SetRef(so, "fuelButton", fuel);
        UiFactory.SetRef(so, "restButton", rest);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>カスタマイズのビュー操作（向きのボタン・案内・UI を隠したときの案内）を置き、GarageScene につなぐ。</summary>
    static void AddCustomizeView(Transform canvas, GarageScene controller)
    {
        Text help;
        RectTransform hint;
        RectTransform bar = ShopSceneBuilder.ViewControls(canvas, controller.ViewSide, controller.ViewFront, controller.ViewRear,
            controller.ViewTop, controller.ResetView, controller.ToggleUi, out help, out hint);
        SerializedObject so = new SerializedObject(controller);
        Transform prep = canvas.Find("PrepPanel"), strip = canvas.Find("StatusStrip"), top = canvas.Find("StatusBar");
        UiFactory.SetRefs(so, "customizeOnly", new Object[] { bar.gameObject, help.gameObject });
        UiFactory.SetRefs(so, "viewBlockers", new Object[] { prep, strip, top, bar });
        UiFactory.SetRefs(so, "hideInViewMode", new Object[] {
            prep != null ? prep.gameObject : null, strip != null ? strip.gameObject : null,
            top != null ? top.gameObject : null, bar.gameObject, help.gameObject });
        UiFactory.SetRef(so, "viewModeHint", hint.gameObject);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // =====================================================================
    // ハブメニュー（依頼・カスタマイズへの入口）と、各画面の「戻る」
    // =====================================================================
    /// <summary>ハブメニューと戻るボタンを足し、ボタンのつなぎ先を今の流れに合わせる。何か足したら true。</summary>
    static bool AddHub(Transform canvas, GarageScene controller)
    {
        bool added = false;
        SerializedObject so = new SerializedObject(controller);

        // ---- ハブメニュー ----
        Transform hub = canvas.Find("HubPanel");
        if (hub == null)
        {
            RectTransform panel = UiFactory.Panel("HubPanel", canvas);
            UiFactory.AnchorOffsets(panel, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, 40f), new Vector2(640f, -90f));
            UnityEngine.UI.VerticalLayoutGroup v = panel.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            v.spacing = 16f;
            v.padding = new RectOffset(32, 32, 28, 28);
            UiFactory.Para("HeaderText", panel, "車庫", UiFactory.TitleSize, Color.white, true);
            Text note = UiFactory.Para("NoteText", panel, "依頼を受けて荷物を運ぼう。", UiFactory.SmallSize, UiFactory.SmallColor);
            UiFactory.Spacer(panel, 8f).GetComponent<UnityEngine.UI.LayoutElement>().flexibleHeight = 0f;
            UnityEngine.UI.Button jobs = UiFactory.Button("JobsButton", panel, "依頼を受ける", 84f, 36);
            UnityEngine.UI.Button custom = UiFactory.Button("CustomizeButton", panel, "カスタマイズ", 84f, 36);
            UiFactory.Para("CustomizeNoteText", panel, CustomizeNote, UiFactory.SmallSize, UiFactory.SmallColor);
            UiFactory.Spacer(panel, 12f);
            UnityEngine.UI.Button title = UiFactory.Button("TitleButton", panel, "タイトルへ", 52f, 26);
            UnityEventTools.AddPersistentListener(jobs.onClick, controller.ShowJobs);
            UnityEventTools.AddPersistentListener(custom.onClick, controller.ShowCustomize);
            UnityEventTools.AddPersistentListener(title.onClick, controller.GoToTitle);
            // お知らせより奥に置く
            Transform toast = canvas.Find("Toast");
            if (toast != null) panel.SetSiblingIndex(toast.GetSiblingIndex());
            UiFactory.SetRef(so, "hubPanel", panel.gameObject);
            UiFactory.SetRef(so, "hubNoteText", note);
            hub = panel;
            added = true;
        }

        // ---- パーツショップへ（前の版のハブにも足す）----
        if (hub.Find("ShopButton") == null)
        {
            UnityEngine.UI.Button shop = UiFactory.Button("ShopButton", hub, "パーツショップ", 84f, 36);
            Text shopNote = UiFactory.Para("ShopNoteText", hub, "パーツを買う（買う前に試着もできる）", UiFactory.SmallSize, UiFactory.SmallColor);
            Transform after = hub.Find("CustomizeNoteText");
            if (after == null) after = hub.Find("CustomizeButton");
            if (after != null)
            {
                shop.transform.SetSiblingIndex(after.GetSiblingIndex() + 1);
                shopNote.transform.SetSiblingIndex(shop.transform.GetSiblingIndex() + 1);
            }
            UnityEventTools.AddPersistentListener(shop.onClick, controller.GoToShop);
            added = true;
        }
        Transform customizeNote = hub.Find("CustomizeNoteText");
        Text customizeNoteText = customizeNote != null ? customizeNote.GetComponent<Text>() : null;
        if (customizeNoteText != null && customizeNoteText.text == "パーツの購入・装着、修理・給油・休憩")
        {
            customizeNoteText.text = CustomizeNote;
            added = true;
        }

        // ---- 依頼：ハブへ戻る ----
        Transform jobsPanel = canvas.Find("JobsPanel");
        if (jobsPanel != null && jobsPanel.Find("BackToHubButton") == null)
        {
            UnityEngine.UI.Button back = UiFactory.Button("BackToHubButton", jobsPanel, "ハブに戻る", 48f, 26);
            UnityEventTools.AddPersistentListener(back.onClick, controller.ShowHub);
            added = true;
        }

        // ---- カスタマイズ：「積み込みへ」は無くし、「ハブに戻る」にする ----
        Transform status = canvas.Find("StatusPanel");
        if (status != null)
        {
            Transform toLoading = status.Find("ToLoadingButton");
            if (toLoading != null) { Object.DestroyImmediate(toLoading.gameObject); added = true; }
            if (Rewire(status, "BackToHubButton", "BackToJobsButton", "ハブに戻る", controller.ShowHub)) added = true;
        }
        Transform prep = canvas.Find("PrepPanel");
        Transform prepHeader = prep != null ? prep.Find("HeaderText") : null;
        if (prepHeader != null)
        {
            Text t = prepHeader.GetComponent<Text>();
            if (t != null && t.text == "車両準備：カスタム") { t.text = "カスタマイズ"; added = true; }
        }

        // ---- 積み込み：依頼一覧へ戻る ----
        Transform loading = canvas.Find("LoadingPanel");
        if (loading != null && Rewire(loading, "BackToJobsButton", "BackToPrepButton", "依頼一覧に戻る", controller.ShowJobs)) added = true;

        so.ApplyModifiedPropertiesWithoutUndo();

        if (added)
        {
            // エディタではハブメニューだけ見えるようにしておく（再生中は GarageScene が切り替える）
            foreach (string name in new[] { "JobsPanel", "PrepPanel", "StatusPanel", "StatusStrip", "ViewBar", "ViewHelpText", "ViewModeHint", "LoadingPanel" })
            {
                Transform t = canvas.Find(name);
                if (t != null) t.gameObject.SetActive(false);
            }
            hub.gameObject.SetActive(true);
        }
        return added;
    }

    /// <summary>
    /// パネルの一番下の「戻る」ボタンを用意する。name が無ければ oldName のボタンを使い（無ければ作り）、
    /// 文字とつなぎ先を直す。何か変えたら true。
    /// </summary>
    static bool Rewire(Transform panel, string name, string oldName, string label, UnityEngine.Events.UnityAction action)
    {
        Transform t = panel.Find(name);
        if (t != null) return false;   // 今の版で作ったもの（手で直していてもそのまま）
        t = panel.Find(oldName);
        UnityEngine.UI.Button b;
        if (t == null)
        {
            b = UiFactory.Button(name, panel, label, 48f, 26);
        }
        else
        {
            b = t.GetComponent<UnityEngine.UI.Button>();
            t.name = name;
            t.SetAsLastSibling();
            Text text = t.GetComponentInChildren<Text>(true);
            if (text != null) text.text = label;
            while (b.onClick.GetPersistentEventCount() > 0) UnityEventTools.RemovePersistentListener(b.onClick, 0);
        }
        UnityEventTools.AddPersistentListener(b.onClick, action);
        return true;
    }

    /// <summary>左側の大きいパネル（幅 860、上の帯の下から画面の下まで）。</summary>
    internal static RectTransform LeftPanel(string name, Transform canvas)
    {
        RectTransform rt = UiFactory.Panel(name, canvas);
        UiFactory.AnchorOffsets(rt, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, 40f), new Vector2(900f, -90f));
        return rt;
    }

    // =====================================================================
    // 一覧の1行のプレハブ（すでにあればそれを使う）
    // =====================================================================
    static T LoadPrefab<T>(string name) where T : Component
    {
        return AssetDatabase.LoadAssetAtPath<T>(PrefabFolder + "/" + name + ".prefab");
    }

    static T SavePrefab<T>(GameObject go) where T : Component
    {
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, PrefabFolder + "/" + go.name + ".prefab");
        Object.DestroyImmediate(go);
        return saved.GetComponent<T>();
    }

    internal static RectTransform ItemRoot(string name)
    {
        RectTransform rt = UiFactory.Child(name, null);
        UiFactory.Fill(rt, UiFactory.ItemColor, true);
        UiFactory.Vertical(rt, 6f, new RectOffset(18, 18, 12, 14));
        return rt;
    }

    static JobItemView JobItemPrefab()
    {
        JobItemView existing = LoadPrefab<JobItemView>("JobItem");
        if (existing != null) return existing;
        RectTransform rt = ItemRoot("JobItem");
        JobItemView v = rt.gameObject.AddComponent<JobItemView>();
        v.titleText = UiFactory.Para("TitleText", rt, "案件名　<color=#ffe08a>¥0</color>", UiFactory.HeadSize, Color.white, true);
        v.detailText = UiFactory.Para("DetailText", rt, "届け先：-　荷物：-　納期：-　違約金：-", UiFactory.SmallSize, UiFactory.SmallColor);
        v.descriptionText = UiFactory.Para("DescriptionText", rt, "案件の説明", UiFactory.SmallSize, UiFactory.SmallColor);
        v.lockedText = UiFactory.Para("LockedText", rt, "人気 - 以上で受注できる", UiFactory.SmallSize, UiFactory.Warn);
        v.acceptButton = UiFactory.Button("AcceptButton", rt, "この仕事を受ける → 車両準備", 48f, 24);
        return SavePrefab<JobItemView>(rt.gameObject);
    }

    internal static Text SectionLabelPrefab()
    {
        Text existing = LoadPrefab<Text>("SectionLabel");
        if (existing != null) return existing;
        Text t = UiFactory.Para("SectionLabel", null, "【カテゴリ】", UiFactory.HeadSize, new Color(0.78f, 0.78f, 0.82f), true);
        return SavePrefab<Text>(t.gameObject);
    }
}
