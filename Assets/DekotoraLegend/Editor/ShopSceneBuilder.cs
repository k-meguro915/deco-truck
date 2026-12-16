// パーツショップ（Shop シーン）の建物・照明・カメラ・画面（uGUI）を置く（エディタ専用）
// ・「シーンツール → ショップ → UI を作る」で Shop.unity を開いて作り、保存する
// ・配置：左に細いパーツ一覧、右下にステータスの帯。右上の広いところにトラックが見える
// ・パーツの1行は Assets/DekotoraLegend/UI/Shop/ShopPartRow（名前と2つのボタンを1列に）、
//   ステータスの枠は UI/Shop/StatCell。見出しは車庫と同じプレハブ（UI/Garage/SectionLabel）を使う
// ・建物の材質は Assets/DekotoraLegend/Materials/Shop に保存する
// ・すでにあるもの（ShopBuilding・ShopCanvas・プレハブ・材質）は作り直さない（手で直した内容を消さないため）
//   前の版の配置（右にステータスの大きいパネル）の ShopCanvas だけは、聞いてから作り直す。
//   「シーンツール → ショップ → UI を作り直す」なら、今の ShopCanvas を消して作り直す
// ・ビュー操作のボタン（向き・元に戻す・UI を隠す）と案内は、今の ShopCanvas に無ければ足す（作り直さない）
// ・トラックを見せる場所（ショールーム・ドライブイン・商店街・港）は ShopSpotsBuilder が置く。
// ・ステータスの帯とビュー操作のボタンを作る部分（StatusStrip・ViewControls）とプレハブは、車庫のカスタマイズ画面（GarageSceneBuilder）でも使う
// ・空・光・霧・画面の仕上げは環境プリセット。シーンに「Environment」（SceneEnvironment）を置く
//   場所と時間帯のボタンの列（EnvBar）も、無ければ足す
using DekotoraLegend;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Text = UnityEngine.UI.Text;

public static class ShopSceneBuilder
{
    const string CanvasName = "ShopCanvas";
    const string BuildingName = "ShopBuilding";
    const string PrefabFolder = "Assets/DekotoraLegend/UI/Shop";
    const string MaterialFolder = "Assets/DekotoraLegend/Materials/Shop";

    // 画面の大きさ（1920×1080 基準。車庫のカスタマイズ画面も同じ）
    internal const float ListWidth = 800f;      // 左のパーツ一覧の幅（左にカテゴリの列を含む）
    internal const float CategoryWidth = 180f;  // パーツ一覧の左の、カテゴリの列の幅
    internal const float StripHeight = 210f;    // 右下のステータスの帯の高さ
    internal const float Margin = 40f;

    [DekoTool(DekoToolKind.Scene, "ショップ", "UI を作る", 40, "Shop を開いて、無ければ UI を作る（あれば足りない所だけ）", Scene = "Shop")]
    public static void BuildFromMenu()
    {
        if (!System.IO.File.Exists("Assets/Scenes/" + GameScenes.Shop + ".unity"))
        {
            // Shop シーンがまだ無ければ、本番のシーンを作る（その中でこの画面も置かれる）
            GameSceneGenerator.Generate();
            return;
        }
        Scene scene;
        if (!UiFactory.OpenSceneForEdit(GameScenes.Shop, out scene)) return;
        bool rebuild = false;
        GameObject old = UiFactory.FindRoot(scene, CanvasName);
        if (old != null && IsOldLayout(old))
            rebuild = EditorUtility.DisplayDialog("ショップの UI",
                "ShopCanvas が前の版の配置（右にステータスの大きいパネル）です。\n今の配置（左に一覧・右下にステータスの帯）で作り直しますか？\n"
                + "ShopCanvas に手で加えた変更は消えます。",
                "作り直す", "そのまま");
        if (Build(scene, rebuild)) EditorSceneManager.SaveScene(scene);
    }

    [DekoTool(DekoToolKind.Scene, "ショップ", "UI を作り直す", 41, "今の ShopCanvas を消して作り直す", Scene = "Shop")]
    public static void RebuildFromMenu()
    {
        if (!System.IO.File.Exists("Assets/Scenes/" + GameScenes.Shop + ".unity")) { BuildFromMenu(); return; }
        if (!EditorUtility.DisplayDialog("ショップの UI を作り直す",
            "ShopCanvas を消して、今の配置で作り直します。ShopCanvas に手で加えた変更は消えます。", "作り直す", "やめる")) return;
        Scene scene;
        if (!UiFactory.OpenSceneForEdit(GameScenes.Shop, out scene)) return;
        if (Build(scene, true)) EditorSceneManager.SaveScene(scene);
    }

    /// <summary>前の版の配置か（右にステータスの大きいパネルがあり、右下の帯が無い）。</summary>
    static bool IsOldLayout(GameObject canvas)
    {
        return canvas.transform.Find("StatusStrip") == null && canvas.transform.Find("StatusPanel") != null;
    }

    /// <summary>パーツ一覧にカテゴリの列が無い（前の版）か。</summary>
    static bool LacksCategoryColumn(GameObject canvas)
    {
        Transform panel = canvas.transform.Find("ShopPanel");
        return panel != null && panel.Find("PartBrowser") == null;
    }

    /// <summary>
    /// パーツ一覧（左にカテゴリの列、右にスクロールする行の一覧）を作る。カスタマイズ画面でも使う。
    /// 戻り値は行を並べる Content。
    /// </summary>
    internal static RectTransform PartBrowser(Transform panel, out PartCategoryColumn column)
    {
        RectTransform browser = UiFactory.Child("PartBrowser", panel);
        UnityEngine.UI.LayoutElement le = browser.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
        le.minHeight = 120f;
        le.flexibleHeight = 1f;
        UnityEngine.UI.HorizontalLayoutGroup h = browser.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        h.spacing = 10f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;

        // 左：カテゴリの列（ボタンは実行時に見本から並べる）
        RectTransform col = UiFactory.Child("CategoryColumn", browser);
        UnityEngine.UI.LayoutElement colLe = col.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
        colLe.preferredWidth = CategoryWidth;
        colLe.minWidth = CategoryWidth;
        colLe.flexibleWidth = 0f;   // 中の縦並びが伸びたがるので、列は決まった幅のまま
        UnityEngine.UI.VerticalLayoutGroup cv = UiFactory.Vertical(col, 4f, new RectOffset(0, 6, 0, 0));
        cv.childForceExpandHeight = false;
        cv.childControlHeight = true;
        UnityEngine.UI.Button template = UiFactory.Button("CategoryButtonTemplate", col, "カテゴリ", 40f, 19);
        UnityEngine.UI.Text tl = template.GetComponentInChildren<UnityEngine.UI.Text>();
        if (tl != null) tl.alignment = TextAnchor.MiddleLeft;
        template.gameObject.SetActive(false);
        UnityEngine.UI.Text group = UiFactory.Para("GroupLabelTemplate", col, "装飾", 17, UiFactory.SmallColor, true);
        group.gameObject.SetActive(false);
        column = col.gameObject.AddComponent<PartCategoryColumn>();
        SerializedObject cso = new SerializedObject(column);
        UiFactory.SetRef(cso, "buttonTemplate", template);
        UiFactory.SetRef(cso, "groupLabelTemplate", group);
        cso.ApplyModifiedPropertiesWithoutUndo();

        // 右：パーツの行
        UnityEngine.UI.ScrollRect scroll;
        RectTransform list = UiFactory.ScrollList("PartScroll", browser, out scroll);
        UnityEngine.UI.LayoutElement sle = scroll.GetComponent<UnityEngine.UI.LayoutElement>();
        if (sle != null)
        {
            sle.flexibleWidth = 1f;
            sle.minWidth = 0f;
        }
        return list;
    }

    /// <summary>シーンにショップの建物と画面を置く。何か置いたら true。</summary>
    public static bool Build(Scene scene) { return Build(scene, false); }

    /// <summary>rebuildCanvas が true なら、今の ShopCanvas を消して作り直す。</summary>
    public static bool Build(Scene scene, bool rebuildCanvas)
    {
        bool changed = false;
        ShopScene controller = UiFactory.FindOrCreateRoot<ShopScene>(scene, GameScenes.Shop);
        UiFactory.EnsureEventSystem(scene);
        bool hadCamera = System.Array.Exists(scene.GetRootGameObjects(), g => g.GetComponentInChildren<Camera>(true) != null);
        Camera cam = UiFactory.EnsureCamera(scene, new Color(0.03f, 0.02f, 0.05f));
        if (!hadCamera) GarageSceneBuilder.SetupGarageCamera(cam);

        if (UiFactory.FindRoot(scene, BuildingName) == null)
        {
            GarageSceneBuilder.SetupEnvironment(scene);
            BuildShowroom(scene);
            changed = true;
        }
        Transform spot = GarageSceneBuilder.EnsureTruckSpot(scene);
        Light sun;
        if (ShopSpotsBuilder.Build(scene, controller, out sun)) changed = true;
        // 空・光・霧・画面の仕上げ（環境プリセット）。はじめはショールームの中
        SceneEnvironment environment = EnvironmentAssetGenerator.EnsureSceneEnvironment(scene, cam, sun, EnvironmentCatalog.IndoorShowroom);

        GameObject canvasGo = UiFactory.FindRoot(scene, CanvasName);
        if (canvasGo != null && rebuildCanvas)
        {
            Object.DestroyImmediate(canvasGo);
            canvasGo = null;
            Debug.Log("[ShopSceneBuilder] " + CanvasName + " を作り直します。");
        }
        if (canvasGo != null)
        {
            Debug.Log("[ShopSceneBuilder] " + CanvasName + " はもうあります（作り直しません）。"
                + (IsOldLayout(canvasGo) || LacksCategoryColumn(canvasGo) ? "前の版の配置なので、「シーンツール → ショップ → UI を作り直す」で今の配置（カテゴリの列つき）にできます。" : ""));
            Selection.activeGameObject = canvasGo;
        }
        else
        {
            canvasGo = BuildCanvas(scene, controller);
            changed = true;
        }
        if (!IsOldLayout(canvasGo) && AddViewControls(canvasGo.transform, controller)) changed = true;
        if (!IsOldLayout(canvasGo) && AddEnvControls(canvasGo.transform, controller)) changed = true;

        SerializedObject so = new SerializedObject(controller);
        UiFactory.SetRef(so, "truckSpot", spot);
        UiFactory.SetRef(so, "sceneCamera", cam);
        UiFactory.SetRef(so, "sceneEnvironment", environment);
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        if (changed) Debug.Log("[ShopSceneBuilder] パーツショップを " + scene.path + " に作りました。");
        return true;
    }

    // =====================================================================
    // 建物（夜のショールーム：つやのある床・回転台・ネオン）
    // =====================================================================
    static void BuildShowroom(Scene scene)
    {
        GameObject rootGo = new GameObject(BuildingName);
        SceneManager.MoveGameObjectToScene(rootGo, scene);
        Transform root = rootGo.transform;

        Material floor = GarageSceneBuilder.SaveMaterial(MaterialFolder, "Floor", new Color(0.07f, 0.07f, 0.09f), 0f, 0.2f, 0.9f);
        Material wall = GarageSceneBuilder.SaveMaterial(MaterialFolder, "Wall", new Color(0.12f, 0.1f, 0.16f), 0f, 0f, 0.3f);
        Material stage = GarageSceneBuilder.SaveMaterial(MaterialFolder, "Stage", new Color(0.2f, 0.2f, 0.24f), 0f, 0.6f, 0.8f);
        Material neonPink = GarageSceneBuilder.SaveMaterial(MaterialFolder, "NeonPink", new Color(1f, 0.25f, 0.7f), 4f, 0f, 0.3f);
        Material neonBlue = GarageSceneBuilder.SaveMaterial(MaterialFolder, "NeonBlue", new Color(0.25f, 0.75f, 1f), 4f, 0f, 0.3f);
        Material lamp = GarageSceneBuilder.SaveMaterial(MaterialFolder, "Lamp", new Color(1f, 0.95f, 0.85f), 3f, 0f, 0.3f);

        GarageSceneBuilder.Box("Floor", root, new Vector3(0f, -0.05f, 0f), new Vector3(44f, 0.1f, 44f), floor);
        GarageSceneBuilder.Box("WallBack", root, new Vector3(0f, 7f, -22f), new Vector3(44f, 14f, 0.4f), wall);
        GarageSceneBuilder.Box("WallLeft", root, new Vector3(-22f, 7f, 0f), new Vector3(0.4f, 14f, 44f), wall);
        GarageSceneBuilder.Box("WallRight", root, new Vector3(22f, 7f, 0f), new Vector3(0.4f, 14f, 44f), wall);
        GarageSceneBuilder.Box("Ceiling", root, new Vector3(0f, 14f, 0f), new Vector3(44f, 0.3f, 44f), wall);

        // トラックを載せる台（低い円盤）
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.name = "Stage";
        Object.DestroyImmediate(disc.GetComponent<Collider>());
        disc.transform.SetParent(root, false);
        disc.transform.localPosition = new Vector3(0f, -0.04f, 0f);
        disc.transform.localScale = new Vector3(15f, 0.04f, 15f);
        disc.GetComponent<MeshRenderer>().sharedMaterial = stage;

        // 壁のネオンの線
        GarageSceneBuilder.Box("NeonBack1", root, new Vector3(0f, 9f, -21.7f), new Vector3(36f, 0.18f, 0.1f), neonPink);
        GarageSceneBuilder.Box("NeonBack2", root, new Vector3(0f, 8.4f, -21.7f), new Vector3(36f, 0.12f, 0.1f), neonBlue);
        GarageSceneBuilder.Box("NeonLeft", root, new Vector3(-21.7f, 9f, 0f), new Vector3(0.1f, 0.18f, 40f), neonBlue);
        GarageSceneBuilder.Box("NeonRight", root, new Vector3(21.7f, 9f, 0f), new Vector3(0.1f, 0.18f, 40f), neonPink);

        // 照明：上からのスポット3つと、色付きの補助光
        for (int i = -1; i <= 1; i++)
        {
            GameObject l = new GameObject("SpotLight" + (i + 2));
            l.transform.SetParent(root, false);
            l.transform.localPosition = new Vector3(i * 6f, 13f, 3f);
            l.transform.localRotation = Quaternion.LookRotation(new Vector3(-i * 6f, -13f, -3f));
            Light sl = l.AddComponent<Light>();
            sl.type = LightType.Spot;
            sl.range = 30f;
            sl.spotAngle = 60f;
            sl.intensity = 40f;
            sl.color = new Color(1f, 0.95f, 0.88f);
            sl.shadows = i == 0 ? LightShadows.Soft : LightShadows.None;
            GarageSceneBuilder.Box("Lamp" + (i + 2), root, new Vector3(i * 6f, 13.8f, 3f), new Vector3(1.2f, 0.1f, 1.2f), lamp);
        }
        ColorLight(root, "FillPink", new Vector3(-12f, 4f, -10f), new Color(1f, 0.3f, 0.75f));
        ColorLight(root, "FillBlue", new Vector3(12f, 4f, -10f), new Color(0.3f, 0.7f, 1f));
    }

    static void ColorLight(Transform root, string name, Vector3 pos, Color color)
    {
        GameObject l = new GameObject(name);
        l.transform.SetParent(root, false);
        l.transform.localPosition = pos;
        Light pl = l.AddComponent<Light>();
        pl.type = LightType.Point;
        pl.range = 24f;
        pl.intensity = 8f;
        pl.color = color;
    }

    // =====================================================================
    // 画面（左：パーツ一覧　右下：ステータスの帯　右上：トラック）
    // =====================================================================
    static GameObject BuildCanvas(Scene scene, ShopScene controller)
    {
        PartItemView partRow = ShopPartRowPrefab();
        Text sectionLabel = GarageSceneBuilder.SectionLabelPrefab();
        StatRowView statCell = StatCellPrefab();

        RectTransform canvas = UiFactory.MakeCanvas(scene, CanvasName);
        SerializedObject so = new SerializedObject(controller);

        // ---- 上の帯 ----
        RectTransform bar = UiFactory.Child("StatusBar", canvas);
        UiFactory.Anchor(bar, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 64f));
        UiFactory.Fill(bar, UiFactory.PanelColor);
        Text status = UiFactory.Label("StatusText", bar, "パーツショップ　｜　所持金 ¥0", 22, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft);
        UiFactory.AnchorOffsets(status.rectTransform, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(-220f, 0f));
        UnityEngine.UI.Button toTitle = UiFactory.Button("TitleButton", bar, "タイトルへ", 44f, 24);
        UiFactory.Anchor((RectTransform)toTitle.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(170f, 44f));
        UnityEventTools.AddPersistentListener(toTitle.onClick, controller.GoToTitle);
        UiFactory.SetRef(so, "statusText", status);

        // ---- 左：パーツ一覧（細く。下に「車庫に戻る」）----
        RectTransform shop = UiFactory.Panel("ShopPanel", canvas);
        UiFactory.AnchorOffsets(shop, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(Margin, Margin), new Vector2(Margin + ListWidth, -90f));
        UnityEngine.UI.VerticalLayoutGroup v = shop.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
        if (v != null) v.padding = new RectOffset(20, 20, 18, 18);
        UiFactory.Para("HeaderText", shop, "パーツショップ", UiFactory.TitleSize, Color.white, true);
        UiFactory.Para("NoteText", shop, "行を選ぶと説明と、付けたときのステータスが出る。「試着」でトラックに付けて見られる。",
            UiFactory.SmallSize, UiFactory.SmallColor);
        PartCategoryColumn column;
        RectTransform partList = PartBrowser(shop, out column);
        UnityEngine.UI.Button back = UiFactory.Button("BackToGarageButton", shop, "車庫に戻る", 52f, 26);
        UiFactory.SetRef(so, "categoryColumn", column);
        UnityEventTools.AddPersistentListener(back.onClick, controller.BackToGarage);
        UiFactory.SetRef(so, "shopPanel", shop.gameObject);
        UiFactory.SetRef(so, "partList", partList);
        UiFactory.SetRef(so, "partItemPrefab", partRow);
        UiFactory.SetRef(so, "sectionLabelPrefab", sectionLabel);

        // ---- 右下：ステータスの帯（6つの枠を横に並べ、右端に試着の状態）----
        Text compare;
        Object[] statRefs;
        RectTransform side;
        StatusStrip(canvas, statCell, "TrialColumn", out compare, out statRefs, out side);
        Text sizeText = UiFactory.Para("SizeText", side, "車高 - cm　車幅 - m", 18, UiFactory.SmallColor);
        Text trialText = UiFactory.Para("TrialText", side, "試着中：-", 18, new Color(0.56f, 0.79f, 1f));
        UiFactory.Spacer(side);
        UnityEngine.UI.Button clearTrials = UiFactory.Button("ClearTrialsButton", side, "試着を全部やめる", 42f, 22);
        UnityEventTools.AddPersistentListener(clearTrials.onClick, controller.ClearTrials);

        UiFactory.SetRefs(so, "statRows", statRefs);
        UiFactory.SetRef(so, "compareText", compare);
        UiFactory.SetRef(so, "sizeText", sizeText);
        UiFactory.SetRef(so, "trialText", trialText);

        // ---- お知らせ（トラックの見える場所の上のほう）----
        RectTransform toast = UiFactory.Child("Toast", canvas);
        UiFactory.Anchor(toast, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2((Margin + ListWidth) * 0.5f, -84f), new Vector2(820f, 60f));
        UiFactory.Fill(toast, UiFactory.PanelColor, true);
        Text toastText = UiFactory.Label("ToastText", toast, "お知らせ", UiFactory.BodySize, FontStyle.Bold, Color.white);
        UiFactory.Stretch(toastText.rectTransform);
        UiFactory.SetRef(so, "toast", toast.gameObject);
        UiFactory.SetRef(so, "toastText", toastText);

        so.ApplyModifiedPropertiesWithoutUndo();
        toast.gameObject.SetActive(false);
        Selection.activeGameObject = canvas.gameObject;
        return canvas.gameObject;
    }

    /// <summary>
    /// 右下のステータスの帯（上に比べの見出し、6つの枠を横に並べ、右端に sideName の列）。車庫のカスタマイズ画面でも使う。
    /// </summary>
    internal static RectTransform StatusStrip(Transform canvas, StatRowView statCell, string sideName,
        out Text compare, out Object[] statRefs, out RectTransform side)
    {
        RectTransform strip = UiFactory.Child("StatusStrip", canvas);
        UiFactory.AnchorOffsets(strip, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            new Vector2(Margin * 2f + ListWidth, Margin), new Vector2(-Margin, Margin + StripHeight));
        UiFactory.Fill(strip, UiFactory.PanelColor, true);
        UiFactory.Vertical(strip, 6f, new RectOffset(20, 20, 12, 14));
        compare = UiFactory.Para("CompareText", strip, "ステータス　今の装備", UiFactory.SmallSize, Color.white, true);

        RectTransform body = UiFactory.Child("StripBody", strip);
        UnityEngine.UI.LayoutElement bodyLe = body.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
        bodyLe.flexibleHeight = 1f;
        UnityEngine.UI.HorizontalLayoutGroup h = body.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        h.spacing = 12f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;

        statRefs = new Object[ShowroomUI.StatNames.Length];
        for (int i = 0; i < statRefs.Length; i++)
        {
            StatRowView cell = ((GameObject)PrefabUtility.InstantiatePrefab(statCell.gameObject, body)).GetComponent<StatRowView>();
            cell.name = "StatCell_" + i;
            cell.nameText.text = ShowroomUI.StatNames[i];
            cell.fill.GetComponent<UnityEngine.UI.Image>().color = GarageSceneBuilder.StatColors[i];
            cell.Set(0.5f, "-");
            statRefs[i] = cell;
        }

        side = UiFactory.Child(sideName, body);
        UnityEngine.UI.LayoutElement sideLe = side.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
        sideLe.preferredWidth = 290f;
        sideLe.minWidth = 290f;
        UiFactory.Vertical(side, 6f);
        return strip;
    }

    // =====================================================================
    // ビュー操作（右上に向きのボタンの列と操作の案内、UI を隠したときの案内）
    // =====================================================================
    /// <summary>ビュー操作のボタンと案内を足し、ShopScene につなぐ。何か足したら true。</summary>
    static bool AddViewControls(Transform canvas, ShopScene controller)
    {
        if (canvas.Find("ViewBar") != null) return false;
        Text help;
        RectTransform hint;
        RectTransform bar = ViewControls(canvas, controller.ViewSide, controller.ViewFront, controller.ViewRear, controller.ViewTop,
            controller.ResetView, controller.ToggleUi, out help, out hint);

        // ---- ShopScene につなぐ ----
        SerializedObject so = new SerializedObject(controller);
        Transform shop = canvas.Find("ShopPanel"), strip = canvas.Find("StatusStrip"), top = canvas.Find("StatusBar");
        UiFactory.SetRefs(so, "viewBlockers", new Object[] { shop, strip, top, bar });
        UiFactory.SetRefs(so, "hideInViewMode", new Object[] {
            shop != null ? shop.gameObject : null, strip != null ? strip.gameObject : null,
            top != null ? top.gameObject : null, bar.gameObject, help.gameObject });
        UiFactory.SetRef(so, "viewModeHint", hint.gameObject);
        so.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }

    /// <summary>
    /// 右上の向きのボタンの列（横・前・後ろ・上・元に戻す・UI を隠す）と操作の案内、UI を隠しているときの案内（下のまん中）を置く。
    /// お知らせ（Toast）は案内の下へずらす。車庫のカスタマイズ画面でも使う。ボタンの列を返す。
    /// </summary>
    internal static RectTransform ViewControls(Transform canvas,
        UnityEngine.Events.UnityAction viewSide, UnityEngine.Events.UnityAction viewFront, UnityEngine.Events.UnityAction viewRear,
        UnityEngine.Events.UnityAction viewTop, UnityEngine.Events.UnityAction resetView, UnityEngine.Events.UnityAction toggleUi,
        out Text help, out RectTransform hint)
    {
        // ---- 向きのボタンの列（トラックの見える場所の右上）----
        RectTransform bar = UiFactory.Child("ViewBar", canvas);
        UiFactory.Anchor(bar, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Margin, -80f), new Vector2(760f, 50f));
        UiFactory.Fill(bar, UiFactory.PanelColor, true);
        UnityEngine.UI.HorizontalLayoutGroup h = bar.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        h.padding = new RectOffset(6, 6, 4, 4);
        h.spacing = 6f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        UnityEventTools.AddPersistentListener(ViewButton(bar, "SideButton", "横").onClick, viewSide);
        UnityEventTools.AddPersistentListener(ViewButton(bar, "FrontButton", "前").onClick, viewFront);
        UnityEventTools.AddPersistentListener(ViewButton(bar, "RearButton", "後ろ").onClick, viewRear);
        UnityEventTools.AddPersistentListener(ViewButton(bar, "TopButton", "上").onClick, viewTop);
        UnityEventTools.AddPersistentListener(ViewButton(bar, "ResetButton", "元に戻す").onClick, resetView);
        UnityEngine.UI.Button hide = ViewButton(bar, "HideUiButton", "UI を隠す");
        hide.GetComponent<UnityEngine.UI.LayoutElement>().flexibleWidth = 1.6f;
        UnityEventTools.AddPersistentListener(hide.onClick, toggleUi);

        // ---- 操作の案内（列の下）----
        help = UiFactory.Label("ViewHelpText", canvas,
            "ドラッグ・右スティック：回す　ホイール・ZR/ZL：寄る　V：向き　R：元に戻す　Tab・X：UI を隠す",
            17, FontStyle.Normal, UiFactory.SmallColor, TextAnchor.UpperRight);
        UiFactory.Anchor(help.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-Margin - 6f, -136f), new Vector2(1000f, 28f));

        // お知らせは案内の下へずらす
        Transform toast = canvas.Find("Toast");
        if (toast != null)
        {
            RectTransform trt = (RectTransform)toast;
            trt.anchoredPosition = new Vector2(trt.anchoredPosition.x, -176f);
            toast.SetAsLastSibling();
        }

        // ---- UI を隠しているときの案内（下のまん中）----
        hint = UiFactory.Child("ViewModeHint", canvas);
        UiFactory.Anchor(hint, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(1100f, 56f));
        UiFactory.Fill(hint, UiFactory.PanelColor, true);
        Text hintText = UiFactory.Label("HintText", hint,
            "Tab・X・Esc：UI を戻す　　ドラッグ・右スティック：回す　　ホイール・ZR/ZL：寄る　　V：向き　　R：元に戻す",
            20, FontStyle.Normal, Color.white);
        UiFactory.Stretch(hintText.rectTransform);
        hint.gameObject.SetActive(false);
        return bar;
    }

    // =====================================================================
    // 場所と時間帯（ステータスの帯のすぐ上に、ボタンを1列）
    // =====================================================================
    /// <summary>場所と時間帯のボタンの列を足し、ShopScene につなぐ。何か足したら true。</summary>
    static bool AddEnvControls(Transform canvas, ShopScene controller)
    {
        if (canvas.Find("EnvBar") != null) return false;
        string[] spotNames = ShopSpotsBuilder.SpotNames(controller);
        if (spotNames.Length == 0) return false;

        RectTransform bar = UiFactory.Child("EnvBar", canvas);
        UiFactory.AnchorOffsets(bar, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            new Vector2(Margin * 2f + ListWidth, Margin + StripHeight + 10f), new Vector2(-Margin, Margin + StripHeight + 60f));
        UiFactory.Fill(bar, UiFactory.PanelColor, true);
        UnityEngine.UI.HorizontalLayoutGroup h = bar.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        h.padding = new RectOffset(12, 6, 4, 4);
        h.spacing = 6f;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;

        EnvLabel(bar, "SpotLabel", "場所");
        Object[] spotRefs = new Object[spotNames.Length];
        for (int i = 0; i < spotNames.Length; i++)
        {
            UnityEngine.UI.Button b = ViewButton(bar, "SpotButton" + i, spotNames[i]);
            b.GetComponent<UnityEngine.UI.LayoutElement>().flexibleWidth = 1.3f;
            UnityEventTools.AddIntPersistentListener(b.onClick, controller.SelectSpot, i);
            spotRefs[i] = b;
        }
        EnvLabel(bar, "TimeLabel", "時間帯");
        Object[] timeRefs = new Object[TimeOfDay.Names.Length];
        for (int i = 0; i < timeRefs.Length; i++)
        {
            UnityEngine.UI.Button b = ViewButton(bar, "TimeButton" + i, TimeOfDay.Names[i]);
            UnityEventTools.AddIntPersistentListener(b.onClick, controller.SelectTime, i);
            timeRefs[i] = b;
        }

        // 案内の文字に、UI を隠しているときの切り替えを足す
        Transform hint = canvas.Find("ViewModeHint/HintText");
        Text hintText = hint != null ? hint.GetComponent<Text>() : null;
        if (hintText != null && !hintText.text.Contains("場所"))
            hintText.text = "Tab・X・Esc：UI を戻す　　←→：場所　↑↓：時間帯　　ドラッグ・右スティック：回す　　ホイール・ZR/ZL：寄る";

        // UI を隠すときに一緒に隠し、マウスが上にあるときはカメラを動かさない
        SerializedObject so = new SerializedObject(controller);
        UiFactory.SetRefs(so, "spotButtons", spotRefs);
        UiFactory.SetRefs(so, "timeButtons", timeRefs);
        AppendRef(so, "viewBlockers", bar);
        AppendRef(so, "hideInViewMode", bar.gameObject);
        so.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }

    static void EnvLabel(Transform parent, string name, string text)
    {
        Text t = UiFactory.Label(name, parent, text, 20, FontStyle.Bold, UiFactory.SmallColor, TextAnchor.MiddleCenter);
        UnityEngine.UI.LayoutElement le = t.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
        le.preferredWidth = text.Length * 22f + 16f;
        le.minWidth = le.preferredWidth;
    }

    /// <summary>配列のフィールドの後ろに1つ足す（同じものがあれば足さない）。</summary>
    static void AppendRef(SerializedObject so, string field, Object value)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p == null) return;
        for (int i = 0; i < p.arraySize; i++)
            if (p.GetArrayElementAtIndex(i).objectReferenceValue == value) return;
        p.arraySize++;
        p.GetArrayElementAtIndex(p.arraySize - 1).objectReferenceValue = value;
    }

    internal static UnityEngine.UI.Button ViewButton(Transform parent, string name, string label)
    {
        UnityEngine.UI.Button b = UiFactory.Button(name, parent, label, 42f, 20);
        UiFactory.Height(b, 42f).flexibleWidth = 1f;
        return b;
    }

    // =====================================================================
    // プレハブ（すでにあればそれを使う）
    // =====================================================================
    /// <summary>
    /// パーツの1行：上に「名前・値段」と2つのボタン（購入・試着）を1列、下に効果。
    /// メリット・デメリットは選んだ行だけ出す（ShopScene）。選んでいる行は左の色の帯で示す。
    /// </summary>
    internal static PartItemView ShopPartRowPrefab()
    {
        string path = PrefabFolder + "/ShopPartRow.prefab";
        PartItemView existing = AssetDatabase.LoadAssetAtPath<PartItemView>(path);
        if (existing != null) return existing;
        UiFactory.EnsureFolder(PrefabFolder);

        RectTransform rt = UiFactory.Child("ShopPartRow", null);
        UiFactory.Fill(rt, UiFactory.ItemColor, true).raycastTarget = true;   // 行のどこにマウスを乗せても「選んだ」にする
        UiFactory.Vertical(rt, 4f, new RectOffset(16, 12, 8, 10));
        PartItemView v = rt.gameObject.AddComponent<PartItemView>();

        // 選んでいる目印（左端の細い帯。並べ方の外に置く）
        RectTransform mark = UiFactory.Child("Highlight", rt);
        UnityEngine.UI.LayoutElement markLe = mark.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
        markLe.ignoreLayout = true;
        UiFactory.AnchorOffsets(mark, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(0f, 4f), new Vector2(6f, -4f));
        v.highlight = UiFactory.Fill(mark, UiFactory.Accent);
        v.highlight.raycastTarget = false;
        v.highlight.enabled = false;

        RectTransform top = UiFactory.Child("TopRow", rt);
        UnityEngine.UI.HorizontalLayoutGroup h = top.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        h.spacing = 8f;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        v.nameText = UiFactory.Para("NameText", top, "パーツ名　¥0", 23, Color.white, true);
        v.nameText.alignment = TextAnchor.MiddleLeft;
        v.nameText.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().flexibleWidth = 1f;   // 残りの幅を使う（長い名前は2行に）
        v.subButton = UiFactory.Button("TrialButton", top, "試着", 42f, 20);
        UnityEngine.UI.LayoutElement subLe = UiFactory.Height(v.subButton, 42f);
        subLe.preferredWidth = 92f;
        subLe.minWidth = 92f;
        v.actionButton = UiFactory.Button("ActionButton", top, "購入 ¥0", 42f, 20);
        UnityEngine.UI.LayoutElement actLe = UiFactory.Height(v.actionButton, 42f);
        actLe.preferredWidth = 160f;
        actLe.minWidth = 160f;

        v.effectText = UiFactory.Para("EffectText", rt, "ステータスの増減", 18, new Color(1f, 0.88f, 0.54f));
        v.meritText = UiFactory.Para("MeritText", rt, "▲ メリット\n<color=#ff8866>▼ デメリット</color>", 18, UiFactory.SmallColor);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(rt.gameObject, path);
        Object.DestroyImmediate(rt.gameObject);
        return saved.GetComponent<PartItemView>();
    }

    /// <summary>ステータス1項目の枠（上に名前、まん中にバー、下に「前 → 後」の数字）。</summary>
    internal static StatRowView StatCellPrefab()
    {
        string path = PrefabFolder + "/StatCell.prefab";
        StatRowView existing = AssetDatabase.LoadAssetAtPath<StatRowView>(path);
        if (existing != null) return existing;
        UiFactory.EnsureFolder(PrefabFolder);

        RectTransform rt = UiFactory.Child("StatCell", null);
        UnityEngine.UI.LayoutElement le = rt.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
        le.flexibleWidth = 1f;
        le.minWidth = 110f;
        UiFactory.Vertical(rt, 6f);
        StatRowView v = rt.gameObject.AddComponent<StatRowView>();

        v.nameText = UiFactory.Para("NameText", rt, "項目", 19, Color.white, true);
        RectTransform back = UiFactory.Child("BarBack", rt);
        UiFactory.Height(back, 12f);
        UiFactory.Fill(back, new Color(1f, 1f, 1f, 0.15f));
        RectTransform fill = UiFactory.Child("Fill", back);
        UiFactory.Fill(fill, Color.white);
        v.fill = fill;
        v.Set(0.5f, "-");
        v.valueText = UiFactory.Para("ValueText", rt, "-", 18, UiFactory.SmallColor);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(rt.gameObject, path);
        Object.DestroyImmediate(rt.gameObject);
        return saved.GetComponent<StatRowView>();
    }
}
