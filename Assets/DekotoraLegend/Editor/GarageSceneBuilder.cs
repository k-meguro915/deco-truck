// 車庫（Garage シーン）の建物・照明・カメラ・画面（uGUI）を置く（エディタ専用）
// ・「シーンツール → 車庫 → UI を作る」で Garage.unity を開いて作り、保存する
// ・一覧の1行（案件・パーツ・見出し・ステータス）は Assets/DekotoraLegend/UI/Garage のプレハブ
// ・建物の材質は Assets/DekotoraLegend/Materials/Garage に保存する
// ・すでにあるもの（GarageBuilding・GarageCanvas・プレハブ・材質）は作り直さない（手で直した内容を消さないため）
// ・前の版で作った GarageCanvas には、足りないもの（ハブメニュー・ショップへのボタン・戻るボタン）だけを足し、ボタンのつなぎ先を今の流れに直す
// ・建物・材質・プレハブを作る関数の一部は ShopSceneBuilder からも使う
// ・空・光・霧・画面の仕上げは環境プリセット「車庫の中」（Indoor_Garage）。シーンに「Environment」（SceneEnvironment）を置く
// ・カスタマイズの画面はショップと同じ配置（左に細いパーツ一覧と整備・補給、右下にステータスの帯、右上にビュー操作のボタン）。
//   ステータスの帯・ビュー操作・パーツの1行のプレハブは ShopSceneBuilder のものを使う。
//   前の版の配置（右にステータスの大きいパネル）の GarageCanvas は、聞いてからカスタマイズの部分（PrepPanel・StatusPanel）だけ作り直す。
//   「シーンツール → 車庫 → カスタマイズ画面を作り直す」なら、聞かずにその部分を作り直す
using DekotoraLegend;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Text = UnityEngine.UI.Text;

public static partial class GarageSceneBuilder
{
    const string CanvasName = "GarageCanvas";
    const string BuildingName = "GarageBuilding";
    const string PrefabFolder = "Assets/DekotoraLegend/UI/Garage";
    const string MaterialFolder = "Assets/DekotoraLegend/Materials/Garage";
    const string CustomizeNote = "持っているパーツの付け外し、修理・給油";
    const string OldCustomizeNote = "持っているパーツの付け外し、修理・給油・休憩";

    internal static readonly Color[] StatColors =
    {
        new Color(1f, 0.45f, 0.3f), new Color(0.35f, 0.85f, 1f), new Color(0.75f, 0.75f, 0.8f),
        new Color(1f, 0.4f, 0.85f), new Color(1f, 0.8f, 0.25f), new Color(0.4f, 1f, 0.5f),
    };

    [DekoTool(DekoToolKind.Scene, "車庫", "UI を作る", 30, "Garage を開いて、足りない部品を足し、前の版の配置を直す。何度押しても同じ形になる", Scene = "Garage")]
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

    [DekoTool(DekoToolKind.Scene, "車庫", "カスタマイズ画面を作り直す", 31, "カスタマイズ画面（パーツ一覧など）を、聞かずに消して作り直す", Scene = "Garage")]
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
        if (EnsureStatusCard(canvasGo.transform, controller)) changed = true;
        if (EnsureRestOnHub(canvasGo.transform)) changed = true;
        if (EnsureJobDetail(canvasGo.transform, controller)) changed = true;
        if (EnsureAreaJobs(canvasGo.transform, controller)) changed = true;
        if (EnsureLoadingGui(canvasGo.transform, controller)) changed = true;
        if (TidyLoading(canvasGo.transform, controller)) changed = true;
        if (EnsurePhotograph(canvasGo.transform, controller)) changed = true;
        if (EnsureReplayList(canvasGo.transform)) changed = true;
        if (EnsureSettings(canvasGo.transform)) changed = true;
        if (TrimStatusCard(canvasGo.transform)) changed = true;
        if (NarrowHub(canvasGo.transform, controller)) changed = true;
        if (RemoveChapterGoal(canvasGo.transform)) changed = true;
        if (RemoveCardGauges(canvasGo.transform)) changed = true;
        if (RemoveStatusBar(canvasGo.transform, controller)) changed = true;
        if (TidyJobsLayout(canvasGo.transform)) changed = true;
        if (EnsureAreaHeader(canvasGo.transform)) changed = true;
        if (RelayoutJobDetail(canvasGo.transform)) changed = true;
        EnlargeJobRows();   // プレハブ（シーンではない）
        DetailJobRows();
        if (EnsureJobSections(controller)) changed = true;
        if (EnsureJobPanel(canvasGo.transform, controller)) changed = true;
        if (RemoveJobPanelBridge(canvasGo.transform)) changed = true;
        if (EnsureHubGauges(canvasGo.transform, controller)) changed = true;

        SerializedObject so = new SerializedObject(controller);
        // 依頼の一覧の1件（前の版のプレハブなら作り直すので、つなぎ直す）
        JobItemView jobItem = JobItemPrefab();
        if (so.FindProperty("jobItemPrefab").objectReferenceValue != jobItem) changed = true;
        UiFactory.SetRef(so, "jobItemPrefab", jobItem);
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
        Material stripe = SaveMaterial("Stripe", new Color(0.6f, 0.46f, 0.07f), 0f, 0f, 0.3f);   // 黄色い塗料の線（明るすぎると照明で白く飛ぶ。光らせない）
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

        // 上の帯は置かない（所持金はハブのカード、車体・体力・燃料は右下の計器に出す。タイトルへはハブのボタン）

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
        BuildLoadingPanel(canvas, controller, so);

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
        Transform prep = canvas.Find("PrepPanel");
        return canvas.Find("StatusStrip") == null || (prep != null && prep.Find("PartBrowser") == null);   // カテゴリの列が無いのも前の版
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
        if (IsOldCustomize(canvas) || rebuild)   // メニューで「作り直す」ときは、今の版でも作り直す
        {
            if (hasOld && !rebuild)
            {
                Debug.Log("[GarageSceneBuilder] カスタマイズの画面は前の版の配置です。「シーンツール → 車庫 → カスタマイズ画面を作り直す」でショップと同じ配置にできます。");
                return false;
            }
            foreach (string name in new[] { "PrepPanel", "StatusPanel", "StatusStrip", "ViewBar", "ViewHelpText", "ViewModeHint" })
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
        PartCategoryColumn column;
        RectTransform partList = ShopSceneBuilder.PartBrowser(prep, out column);
        UiFactory.SetRef(so, "categoryColumn", column);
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
        if (jobsPanel != null && jobsPanel.Find("BackToHubButton") == null
            && jobsPanel.Find("JobBody/AreaColumn/BackToHubButton") == null)   // 一覧の列の下へ移したものもある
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
        // （今の積み込みの画面は、下のボタンの列に「依頼一覧に戻る」を持っているので足さない）
        if (loading != null && loading.GetComponent<LoadingView>() == null
            && Rewire(loading, "BackToJobsButton", "BackToPrepButton", "依頼一覧に戻る", controller.ShowJobs)) added = true;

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

    // =====================================================================
    // 依頼の一覧の上の「出発前の確認」カード（所持金・天気・燃料・損傷・疲労と、会社の成績の1行）
    // =====================================================================

    /// <summary>
    /// ハブメニューにカードが無ければ、見出しのすぐ下に置く（前の版で依頼の一覧の上に作ったカードは、ハブへ移す）。
    /// カードが入るように、ハブのパネルを依頼の一覧と同じ幅に広げ、ボタンの高さと間を少し詰める。置いたら true。
    /// </summary>
    // =====================================================================
    // ハブの右下の計器（まず燃料：給油機のアイコンの横に縦の扇のメーター）
    // =====================================================================
    const string FuelIconPath = "Assets/DekotoraLegend/Resources/UI/fuel_icon.png";

    /// <summary>給油機のアイコンをスプライトとして読み込む（読み込み設定だけ変える。画像はそのまま）。</summary>
    static Sprite FuelIconSprite()
    {
        TextureImporter ti = AssetImporter.GetAtPath(FuelIconPath) as TextureImporter;
        if (ti == null)
        {
            Debug.LogWarning("[GarageSceneBuilder] 給油機のアイコンがありません: " + FuelIconPath);
            return null;
        }
        if (ti.textureType != TextureImporterType.Sprite || !ti.alphaIsTransparency || ti.mipmapEnabled)
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(FuelIconPath);
    }

    /// <summary>
    /// ハブの右下に計器の台と燃料計を置き、GarageScene につなぐ。置いたら true。
    /// 左に縦の扇のメーター、そのすぐ右に小さい給油機、メーターの下に「今 / 上限」。
    /// 前の版（大きい給油機が左）があれば置き直す。
    /// </summary>
    static bool EnsureHubGauges(Transform canvas, GarageScene controller)
    {
        const float meterHeight = 76f, meterWidth = 46f, iconSize = 30f, iconGap = 4f, pad = 14f, valueHeight = 24f;
        const float fatigueWidth = 150f, damageWidth = 130f;
        Transform old = canvas.Find("HubGauges");
        if (old != null)
        {
            if (old.Find("DamageMeter") != null) return false;   // 今の版
            Object.DestroyImmediate(old.gameObject);            // 前の版（車体なし）は置き直す
        }
        float fuelWidth = pad * 2f + meterWidth + iconGap + iconSize;
        float height = pad * 2f + meterHeight + valueHeight;
        RectTransform root = UiFactory.Child("HubGauges", canvas);
        Vector2 size = new Vector2(damageWidth + 1f + fatigueWidth + 1f + fuelWidth, height);
        UiFactory.Anchor(root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 40f), size);
        UiFactory.Fill(root, UiFactory.PanelColor, true);

        // ---- 左：体力（1 杯のコーヒー）----
        // ---- 左：車体（トラックにひびが入る）----
        RectTransform dmg = UiFactory.Child("DamageMeter", root);
        UiFactory.Anchor(dmg, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(damageWidth, 0f));
        DamageMeterView dmgView = dmg.gameObject.AddComponent<DamageMeterView>();
        RectTransform truckRt = UiFactory.Child("Truck", dmg);
        UiFactory.Anchor(truckRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -pad - meterHeight * 0.5f), new Vector2(damageWidth - pad * 2f, meterHeight));
        TruckCracks cracks = truckRt.gameObject.AddComponent<TruckCracks>();
        cracks.raycastTarget = false;
        UnityEngine.UI.Text dmgText = UiFactory.Label("ValueText", dmg, "車体：100%", 17, FontStyle.Bold, Color.white);
        UiFactory.Anchor(dmgText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, pad - 4f), new Vector2(0f, valueHeight));
        dmgText.raycastTarget = false;
        SerializedObject dso = new SerializedObject(dmgView);
        UiFactory.SetRef(dso, "truck", cracks);
        UiFactory.SetRef(dso, "valueText", dmgText);
        dso.ApplyModifiedPropertiesWithoutUndo();
        RectTransform divider0 = UiFactory.Child("Divider0", root);
        UiFactory.Anchor(divider0, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(damageWidth, 0f), new Vector2(1f, -pad * 2f));
        UiFactory.Fill(divider0, new Color(1f, 1f, 1f, 0.15f)).raycastTarget = false;

        // ---- 真ん中：体力（1 杯のコーヒー）----
        RectTransform fat = UiFactory.Child("FatigueMeter", root);
        UiFactory.Anchor(fat, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(damageWidth + 1f, 0f), new Vector2(fatigueWidth, 0f));
        FatigueMeterView fatView = fat.gameObject.AddComponent<FatigueMeterView>();
        RectTransform cupRt = UiFactory.Child("Cup", fat);
        UiFactory.Anchor(cupRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -pad), new Vector2(64f, meterHeight));
        CoffeeCup cup = cupRt.gameObject.AddComponent<CoffeeCup>();
        cup.raycastTarget = false;
        UnityEngine.UI.Text fatText = UiFactory.Label("ValueText", fat, "体力：残り100%", 17, FontStyle.Bold, Color.white);
        UiFactory.Anchor(fatText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, pad - 4f), new Vector2(0f, valueHeight));
        fatText.raycastTarget = false;
        SerializedObject fso = new SerializedObject(fatView);
        UiFactory.SetRef(fso, "cup", cup);
        UiFactory.SetRef(fso, "valueText", fatText);
        fso.ApplyModifiedPropertiesWithoutUndo();

        // 区切りの線
        RectTransform divider = UiFactory.Child("Divider", root);
        UiFactory.Anchor(divider, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(damageWidth + 1f + fatigueWidth, 0f), new Vector2(1f, -pad * 2f));
        UiFactory.Fill(divider, new Color(1f, 1f, 1f, 0.15f)).raycastTarget = false;

        // ---- 右：燃料 ----
        RectTransform fuel = UiFactory.Child("FuelMeter", root);
        UiFactory.Anchor(fuel, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(fuelWidth, 0f));
        FuelMeterView view = fuel.gameObject.AddComponent<FuelMeterView>();

        // 給油機（小さく、扇のすぐ右。高さは扇の軸に合わせる。画像はそのまま、色は FuelMeterView が塗る）
        RectTransform iconRt = UiFactory.Child("Icon", fuel);
        UiFactory.Anchor(iconRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            new Vector2(pad + meterWidth + iconGap, -pad - meterHeight * 0.5f), new Vector2(iconSize, iconSize));
        UnityEngine.UI.Image icon = iconRt.gameObject.AddComponent<UnityEngine.UI.Image>();
        icon.sprite = FuelIconSprite();
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        // 今の量 / 上限（メーターの下、台の真ん中）
        UnityEngine.UI.Text value = UiFactory.Label("ValueText", fuel, "40.0 / 40L", 19, FontStyle.Bold, Color.white);
        UiFactory.Anchor(value.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, pad - 4f), new Vector2(0f, valueHeight));
        value.supportRichText = true;
        value.raycastTarget = false;

        // 扇（左。右に開く）
        RectTransform meterRt = UiFactory.Child("Meter", fuel);
        UiFactory.Anchor(meterRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(pad, -pad), new Vector2(meterWidth, meterHeight));
        FanMeter meter = meterRt.gameObject.AddComponent<FanMeter>();
        meter.raycastTarget = false;

        RectTransform needleRt = UiFactory.Child("Needle", meterRt);
        GaugeNeedle needle = needleRt.gameObject.AddComponent<GaugeNeedle>();
        needle.width = 3.5f;
        needle.tail = 0.12f;
        needle.hubRadius = 4.5f;
        needle.raycastTarget = false;
        AnalogGauge gauge = meterRt.gameObject.AddComponent<AnalogGauge>();
        gauge.needle = needleRt;
        gauge.response = 5f;

        UnityEngine.UI.Text e = UiFactory.Label("EmptyLabel", meterRt, "E", 13, FontStyle.Bold, UiFactory.SmallColor);
        e.rectTransform.sizeDelta = new Vector2(20f, 18f);
        e.raycastTarget = false;
        UnityEngine.UI.Text f = UiFactory.Label("FullLabel", meterRt, "F", 13, FontStyle.Bold, UiFactory.SmallColor);
        f.rectTransform.sizeDelta = new Vector2(20f, 18f);
        f.raycastTarget = false;

        SerializedObject vso = new SerializedObject(view);
        UiFactory.SetRef(vso, "icon", icon);
        UiFactory.SetRef(vso, "meter", meter);
        UiFactory.SetRef(vso, "needle", needle);
        UiFactory.SetRef(vso, "gauge", gauge);
        UiFactory.SetRef(vso, "valueText", value);
        UiFactory.SetRef(vso, "emptyLabel", e);
        UiFactory.SetRef(vso, "fullLabel", f);
        vso.ApplyModifiedPropertiesWithoutUndo();

        // お知らせより奥に
        Transform toast = canvas.Find("Toast");
        if (toast != null) toast.SetAsLastSibling();
        root.gameObject.SetActive(false);   // 再生中は GarageScene がハブのときだけ出す

        SerializedObject so = new SerializedObject(controller);
        UiFactory.SetRef(so, "hubGauges", root.gameObject);
        UiFactory.SetRef(so, "fuelMeter", view);
        UiFactory.SetRef(so, "fatigueMeter", fatView);
        UiFactory.SetRef(so, "damageMeter", dmgView);
        so.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[GarageSceneBuilder] ハブの右下に車体（ひび）・体力（コーヒー）・燃料計を置きました。");
        return true;
    }

    static bool EnsureStatusCard(Transform canvas, GarageScene controller)
    {
        Transform hub = canvas.Find("HubPanel");
        if (hub == null) return false;
        SerializedObject so = new SerializedObject(controller);
        SerializedProperty refProp = so.FindProperty("statusCard");
        GarageStatusCard card = refProp != null ? refProp.objectReferenceValue as GarageStatusCard : null;
        if (card != null && card.transform.parent == hub) return false;

        Transform jobs = canvas.Find("JobsPanel");
        if (card == null && jobs != null)
        {
            Transform old = jobs.Find("StatusCard");
            if (old != null) card = old.GetComponent<GarageStatusCard>();
        }
        bool moved = card != null;
        if (card != null) card.transform.SetParent(hub, false);
        else card = BuildStatusCard(hub);
        Transform header = hub.Find("HeaderText");
        card.transform.SetSiblingIndex(header != null ? header.GetSiblingIndex() + 1 : 0);

        // 依頼の一覧には、前の文字の天気の行を戻す
        Transform weather = jobs != null ? jobs.Find("WeatherText") : null;
        if (weather != null) weather.gameObject.SetActive(true);

        // ハブを広げ、縦に収まるように詰める
        RectTransform hubRt = (RectTransform)hub;
        hubRt.offsetMax = new Vector2(HubRight, hubRt.offsetMax.y);
        UnityEngine.UI.VerticalLayoutGroup v = hub.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
        if (v != null && v.spacing > 12f) v.spacing = 12f;
        foreach (string name in new[] { "JobsButton", "CustomizeButton", "ShopButton" })
        {
            Transform b = hub.Find(name);
            UnityEngine.UI.LayoutElement le = b != null ? b.GetComponent<UnityEngine.UI.LayoutElement>() : null;
            if (le != null && le.preferredHeight > 72f) UiFactory.Height(le, 72f);
        }

        UiFactory.SetRef(so, "statusCard", card);
        so.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[GarageSceneBuilder] 「出発前の確認」カードをハブメニューの見出しの下に" + (moved ? "移しました（依頼の一覧からは外しました）。" : "作りました。"));
        return true;
    }

    /// <summary>
    /// 「仮眠と食事」のボタンを、カスタマイズの整備・補給からハブの確認カードのすぐ下へ移す（つなぎ先はそのまま）。
    /// ハブに収まるように、ボタンの高さと間をもう少し詰める。移したら true。
    /// </summary>
    static bool EnsureRestOnHub(Transform canvas)
    {
        Transform hub = canvas.Find("HubPanel");
        Transform prep = canvas.Find("PrepPanel");
        Transform rest = prep != null ? prep.Find("RestButton") : null;
        if (hub == null || rest == null) return false;   // もう移してある（カスタマイズを作り直したときは、また移す）
        Transform oldOnHub = hub.Find("RestButton");
        if (oldOnHub != null) Object.DestroyImmediate(oldOnHub.gameObject);

        rest.SetParent(hub, false);
        Transform after = hub.Find("StatusCard");
        if (after == null) after = hub.Find("HeaderText");
        rest.SetSiblingIndex(after != null ? after.GetSiblingIndex() + 1 : 0);
        UiFactory.Height(rest, 52f);
        Text label = rest.GetComponentInChildren<Text>(true);
        if (label != null) label.fontSize = 22;

        UnityEngine.UI.VerticalLayoutGroup v = hub.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
        if (v != null && v.spacing > 10f) v.spacing = 10f;
        foreach (string name in new[] { "JobsButton", "CustomizeButton", "ShopButton" })
        {
            Transform b = hub.Find(name);
            UnityEngine.UI.LayoutElement le = b != null ? b.GetComponent<UnityEngine.UI.LayoutElement>() : null;
            if (le != null && le.preferredHeight > 64f) UiFactory.Height(le, 64f);
        }
        Transform note = hub.Find("CustomizeNoteText");
        Text noteText = note != null ? note.GetComponent<Text>() : null;
        if (noteText != null && noteText.text == OldCustomizeNote) noteText.text = CustomizeNote;
        Debug.Log("[GarageSceneBuilder] 「仮眠と食事」のボタンを、カスタマイズからハブ（確認カードの下）へ移しました。");
        return true;
    }

    const float CardHeight = 112f;   // 会社の成績の行と、燃料・損傷・疲労の行と、天気は外した
    const float HubRight = 620f;     // ハブの右の端（左から。狭くしてトラックを広く見せる）
    const string NarrowMark = "NarrowLayout";
    static readonly Color CardBack = new Color(0.07f, 0.08f, 0.12f, 1f);
    static readonly Color CardLine = new Color(0.25f, 0.27f, 0.34f, 1f);

    /// <summary>カード（幅はパネルいっぱい。中は左上の隅から測って置く。幅 804 を目安に組む）。</summary>
    static GarageStatusCard BuildStatusCard(Transform parent)
    {
        RectTransform root = UiFactory.Child("StatusCard", parent);
        UiFactory.Height(root, CardHeight);
        UiFactory.Fill(root, CardBack, true);
        GarageStatusCard card = root.gameObject.AddComponent<GarageStatusCard>();
        Color small = UiFactory.SmallColor;

        Txt(root, "CardTitle", "出発前の確認", 16f, 6f, 200f, 22f, 16, FontStyle.Normal, new Color(0.55f, 0.58f, 0.66f));
        UiFactory.Child(NarrowMark, root);   // 幅の狭いハブ用の配置の印（前の版のカードは作り直す）

        // ---- 所持金 ----
        Box(root, "Coin", 16f, 42f, 54f, 54f, new Color(1f, 0.78f, 0.25f), true);
        Box(root, "CoinInner", 21f, 47f, 44f, 44f, new Color(0.93f, 0.66f, 0.15f), true);
        Txt(root, "CoinMark", "¥", 16f, 42f, 54f, 54f, 30, FontStyle.Bold, new Color(0.45f, 0.28f, 0.02f), TextAnchor.MiddleCenter);
        Txt(root, "MoneyName", "所持金", 84f, 32f, 120f, 22f, 17, FontStyle.Normal, small);
        Text money = Txt(root, "MoneyText", "¥0", 84f, 52f, 210f, 54f, 38, FontStyle.Bold, new Color(1f, 0.85f, 0.35f));

        // 天気は置かない（エリアごとに違うので、依頼一覧の地図に出す）

        // 燃料・損傷・疲労の行は置かない（ハブの右下の計器 HubGauges に出す）

        // 会社の成績（信頼・人気・配送件数）の行は置かない（エリアの信頼・人気は依頼一覧の見出しに出す）

        SerializedObject so = new SerializedObject(card);
        UiFactory.SetRef(so, "moneyText", money);
        so.ApplyModifiedPropertiesWithoutUndo();
        return card;
    }

    /// <summary>天気の絵（72×64）。WeatherKind の順に1つずつ作る（出し分けは WeatherIconView）。</summary>
    static GameObject[] WeatherIcons(RectTransform root, float x, float y)
    {
        RectTransform box = UiFactory.Child("WeatherIcon", root);
        Place(box, x, y, 72f, 64f);
        Color cloud = new Color(0.62f, 0.66f, 0.74f), lightCloud = new Color(0.78f, 0.8f, 0.86f);
        Color drop = new Color(0.45f, 0.72f, 1f), moon = new Color(1f, 0.92f, 0.6f);
        GameObject[] icons = new GameObject[5];

        // 晴れ（夜なので月と星）
        RectTransform clear = IconRoot(box, "Clear");
        Box(clear, "Moon", 14f, 10f, 42f, 42f, moon, true);
        Box(clear, "MoonShade", 28f, 4f, 38f, 38f, CardBack, true);
        Box(clear, "Star1", 54f, 44f, 5f, 5f, moon, true);
        Box(clear, "Star2", 62f, 24f, 4f, 4f, moon, true);
        icons[(int)WeatherKind.Clear] = clear.gameObject;

        // 雨（雲としずく）
        RectTransform rain = IconRoot(box, "Rain");
        Cloud(rain, cloud);
        for (int i = 0; i < 4; i++) Box(rain, "Drop" + (i + 1), 14f + i * 13f, 44f + (i % 2) * 6f, 4f, 12f, drop, true);
        icons[(int)WeatherKind.Rain] = rain.gameObject;

        // 雨上がり（明るい雲と水たまり）
        RectTransform after = IconRoot(box, "AfterRain");
        Box(after, "Moon", 42f, 2f, 24f, 24f, moon, true);
        Cloud(after, lightCloud);
        Box(after, "Puddle", 12f, 52f, 48f, 6f, drop, true);
        icons[(int)WeatherKind.AfterRain] = after.gameObject;

        // 霧（横の帯）
        RectTransform fog = IconRoot(box, "Fog");
        for (int i = 0; i < 4; i++) Box(fog, "Band" + (i + 1), 6f + (i % 2) * 8f, 10f + i * 13f, 56f, 7f, lightCloud, true);
        icons[(int)WeatherKind.Fog] = fog.gameObject;

        // 雪（雲と白い粒）
        RectTransform snow = IconRoot(box, "Snow");
        Cloud(snow, cloud);
        for (int i = 0; i < 4; i++) Box(snow, "Flake" + (i + 1), 12f + i * 13f, 44f + (i % 2) * 7f, 7f, 7f, Color.white, true);
        icons[(int)WeatherKind.Snow] = snow.gameObject;

        for (int i = 1; i < icons.Length; i++) icons[i].SetActive(false);
        return icons;
    }

    static RectTransform IconRoot(RectTransform box, string name)
    {
        RectTransform rt = UiFactory.Child(name, box);
        UiFactory.Stretch(rt);
        return rt;
    }

    static void Cloud(RectTransform parent, Color c)
    {
        Box(parent, "CloudBase", 6f, 20f, 60f, 22f, c, true);
        Box(parent, "CloudTop", 18f, 6f, 30f, 30f, c, true);
        Box(parent, "CloudSide", 38f, 14f, 22f, 22f, c, true);
    }

    static readonly Vector2 TopLeft = new Vector2(0f, 1f);

    /// <summary>左上の隅から右へ x、下へ y の所に、幅 w・高さ h で置く。</summary>
    static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        UiFactory.Anchor(rt, TopLeft, TopLeft, TopLeft, new Vector2(x, -y), new Vector2(w, h));
    }

    /// <summary>四角（rounded なら角丸）。</summary>
    static UnityEngine.UI.Image Box(Transform parent, string name, float x, float y, float w, float h, Color c, bool rounded = false)
    {
        RectTransform rt = UiFactory.Child(name, parent);
        Place(rt, x, y, w, h);
        return UiFactory.Fill(rt, c, rounded);
    }

    /// <summary>1行の文字（左寄せ）。</summary>
    static Text Txt(Transform parent, string name, string text, float x, float y, float w, float h, int size, FontStyle style, Color c,
        TextAnchor align = TextAnchor.MiddleLeft)
    {
        Text t = UiFactory.Label(name, parent, text, size, style, c, align);
        Place(t.rectTransform, x, y, w, h);
        return t;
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

    /// <summary>
    /// 依頼の一覧の1件（1件を1枚の札に）。前の版の文字だけのプレハブなら、同じ場所に作り直す
    /// （プレハブの中の参照が変わるので、Build が GarageScene の jobItemPrefab をつなぎ直す）。
    /// 中は左上の隅から測って置き、右の報酬とボタンは右上の隅から測る（幅は一覧に合わせて伸びる。786 を目安に組む）。
    /// </summary>
    static JobItemView JobItemPrefab()
    {
        JobItemView existing = LoadPrefab<JobItemView>("JobItem");
        if (existing != null && existing.rewardText != null) return existing;
        UiFactory.EnsureFolder(PrefabFolder);

        RectTransform rt = UiFactory.Child("JobItem", null);
        UnityEngine.UI.Image back = UiFactory.Fill(rt, UiFactory.ItemColor, true);
        back.raycastTarget = true;   // マウスを乗せたら説明文を出す
        JobItemView v = rt.gameObject.AddComponent<JobItemView>();
        v.layout = UiFactory.Height(rt, v.height);
        Color small = UiFactory.SmallColor;
        Color chip = new Color(0.14f, 0.15f, 0.21f, 1f);

        // ---- 左：荷物の絵・鍵 ----
        Color iconBack = new Color(0.14f, 0.15f, 0.2f, 1f);
        Box(rt, "IconBack", 14f, 14f, 72f, 72f, iconBack, true);
        RectTransform cargo = UiFactory.Child("CargoIcon", rt);
        Place(cargo, 14f, 14f, 72f, 72f);
        Box(cargo, "Crate", 14f, 24f, 44f, 34f, new Color(0.79f, 0.6f, 0.36f), true);
        Box(cargo, "Lid", 12f, 18f, 48f, 9f, new Color(0.62f, 0.45f, 0.25f), true);
        Box(cargo, "Tape", 33f, 18f, 6f, 40f, new Color(0.95f, 0.88f, 0.7f));
        RectTransform lockIcon = UiFactory.Child("LockIcon", rt);
        Place(lockIcon, 14f, 14f, 72f, 72f);
        Color lockColor = new Color(0.55f, 0.57f, 0.63f);
        Box(lockIcon, "Shackle", 22f, 10f, 28f, 30f, lockColor, true);
        Box(lockIcon, "ShackleHole", 27f, 15f, 18f, 25f, iconBack, true);
        Box(lockIcon, "Body", 16f, 30f, 40f, 30f, lockColor, true);
        Box(lockIcon, "Key", 33f, 40f, 6f, 10f, iconBack, true);
        lockIcon.gameObject.SetActive(false);

        // ---- 真ん中：件名と小さい札 ----
        v.titleText = Txt(rt, "TitleText", "案件名", 100f, 8f, 480f, 40f, 28, FontStyle.Bold, Color.white);
        UnityEngine.UI.Image dest = Box(rt, "DestChip", 100f, 52f, 276f, 30f, chip, true);
        Box(dest.transform, "Pin", 10f, 11f, 9f, 9f, new Color(1f, 0.42f, 0.33f), true);
        v.destText = Txt(dest.transform, "DestText", "届け先", 26f, 0f, 246f, 30f, 19, FontStyle.Normal, Color.white);
        UnityEngine.UI.Image time = Box(rt, "TimeChip", 384f, 52f, 124f, 30f, chip, true);
        v.timeText = Txt(time.transform, "TimeText", "納期 0:00", 0f, 0f, 124f, 30f, 19, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);

        UnityEngine.UI.Image weight = Box(rt, "WeightChip", 100f, 88f, 176f, 30f, chip, true);
        v.weightText = Txt(weight.transform, "WeightText", "0.0t", 10f, 0f, 58f, 30f, 19, FontStyle.Bold, Color.white);
        v.weightSegments = new UnityEngine.UI.Graphic[5];
        for (int i = 0; i < 5; i++)
            v.weightSegments[i] = Box(weight.transform, "WeightSeg" + (i + 1), 70f + i * 19f, 8f, 15f, 14f, v.segOn, true);
        UnityEngine.UI.Image frag = Box(rt, "FragilityChip", 284f, 88f, 224f, 30f, chip, true);
        v.fragilityDots = new UnityEngine.UI.Graphic[3];
        for (int i = 0; i < 3; i++)
            v.fragilityDots[i] = Box(frag.transform, "FragilityDot" + (i + 1), 10f + i * 16f, 9f, 12f, 12f, v.normal, true);
        v.fragilityText = Txt(frag.transform, "FragilityText", "ふつう", 62f, 0f, 160f, 30f, 19, FontStyle.Normal, Color.white);

        // ---- 右：報酬・違約金・ボタン（受けられないときは解放の条件）----
        v.rewardText = Txt(rt, "RewardText", "¥0", 0f, 0f, 0f, 0f, 32, FontStyle.Bold, new Color(1f, 0.85f, 0.35f), TextAnchor.MiddleRight);
        PlaceRight(v.rewardText.rectTransform, 16f, 8f, 220f, 42f);
        v.penaltyText = Txt(rt, "PenaltyText", "違約金 ¥0", 0f, 0f, 0f, 0f, 17, FontStyle.Normal, small, TextAnchor.MiddleRight);
        PlaceRight(v.penaltyText.rectTransform, 16f, 50f, 220f, 22f);
        v.acceptButton = UiFactory.Button("AcceptButton", rt, "受ける", 40f, 24);
        PlaceRight((RectTransform)v.acceptButton.transform, 16f, 78f, 150f, 40f);
        v.lockedText = Txt(rt, "LockedText", "人気 0 で解放", 0f, 0f, 0f, 0f, 17, FontStyle.Bold, UiFactory.Warn, TextAnchor.MiddleRight);
        PlaceRight(v.lockedText.rectTransform, 16f, 78f, 240f, 22f);
        v.lockedText.gameObject.SetActive(false);
        UnityEngine.UI.Image meter = Box(rt, "LockMeter", 0f, 0f, 0f, 0f, new Color(0.22f, 0.24f, 0.3f), true);
        PlaceRight(meter.rectTransform, 16f, 106f, 170f, 10f);
        v.lockFill = UiFactory.Child("LockFill", meter.transform);
        UiFactory.AnchorOffsets(v.lockFill, Vector2.zero, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        UiFactory.Fill(v.lockFill, new Color(1f, 0.42f, 0.62f), true);
        v.lockMeter = meter.gameObject;
        v.lockMeter.SetActive(false);

        // ---- 説明文（マウスを乗せたとき・選んだときだけ）----
        v.descriptionText = UiFactory.Label("DescriptionText", rt, "案件の説明", 18, FontStyle.Normal, small, TextAnchor.MiddleLeft);
        UiFactory.AnchorOffsets(v.descriptionText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(100f, -152f), new Vector2(-16f, -124f));
        v.descriptionText.horizontalOverflow = HorizontalWrapMode.Wrap;
        v.descriptionText.verticalOverflow = VerticalWrapMode.Truncate;
        v.descriptionText.gameObject.SetActive(false);

        v.cargoIcon = cargo.gameObject;
        v.lockIcon = lockIcon.gameObject;
        if (existing != null) Debug.Log("[GarageSceneBuilder] 依頼の一覧の1件（JobItem）を、札の形（絵・小さい札・報酬とボタン）に作り直しました。");
        return SavePrefab<JobItemView>(rt.gameObject);
    }

    // =====================================================================
    // 案件選択の B案：左に短い一覧、右に選んだ依頼の詳細
    // =====================================================================

    const float JobListWidth = 360f;

    /// <summary>
    /// 依頼パネルに詳細が無ければ、一覧（JobScroll）を左の列に寄せ、右に詳細を作る。作ったら true。
    /// 前の版の札（JobItem）のプレハブはそのまま残す（GarageScene は詳細が無いときだけ札を使う）。
    /// </summary>
    static bool EnsureJobDetail(Transform canvas, GarageScene controller)
    {
        SerializedObject so = new SerializedObject(controller);
        SerializedProperty refProp = so.FindProperty("jobDetail");
        if (refProp != null && refProp.objectReferenceValue != null) return false;
        Transform jobs = canvas.Find("JobsPanel");
        RectTransform scroll = jobs != null ? jobs.Find("JobScroll") as RectTransform : null;
        if (scroll == null) return false;
        Transform oldBody = jobs.Find("JobBody");
        if (oldBody != null && scroll.parent != oldBody) Object.DestroyImmediate(oldBody.gameObject);   // 作りかけ

        RectTransform body = jobs.Find("JobBody") as RectTransform;
        if (body == null)
        {
            body = UiFactory.Child("JobBody", jobs);
            UnityEngine.UI.LayoutElement le = body.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            le.minHeight = 300f;
            le.flexibleHeight = 1f;
            body.SetSiblingIndex(scroll.GetSiblingIndex());
            scroll.SetParent(body, false);
        }
        UiFactory.AnchorOffsets(scroll, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(JobListWidth, 0f));
        Transform oldDetail = body.Find("JobDetail");
        if (oldDetail != null) Object.DestroyImmediate(oldDetail.gameObject);

        JobDetailView detail = BuildJobDetail(body);
        UiFactory.SetRef(so, "jobDetail", detail);
        UiFactory.SetRef(so, "jobRowPrefab", JobRowPrefab());
        so.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[GarageSceneBuilder] 案件選択を「左に短い一覧・右に詳細」（B案）にしました。");
        return true;
    }

    /// <summary>右の詳細（縦にゆったり並べる）。</summary>
    static JobDetailView BuildJobDetail(RectTransform parent)
    {
        RectTransform root = UiFactory.Child("JobDetail", parent);
        UiFactory.AnchorOffsets(root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(JobListWidth + 16f, 0f), Vector2.zero);
        UiFactory.Fill(root, UiFactory.ItemColor, true);
        JobDetailView v = root.gameObject.AddComponent<JobDetailView>();
        Color small = UiFactory.SmallColor;

        RectTransform body = UiFactory.Child("Body", root);
        UiFactory.Stretch(body);
        UiFactory.Vertical(body, 10f, new RectOffset(22, 22, 18, 18));
        v.body = body.gameObject;

        v.titleText = UiFactory.Para("TitleText", body, "案件名", UiFactory.HeadSize, Color.white, true);
        v.weatherText = UiFactory.Para("WeatherText", body, "今夜は雨", 19, new Color(0.56f, 0.79f, 1f));

        // ---- 道すじ：車庫 → 届け先 ----
        RectTransform route = UiFactory.Child("Route", body);
        UiFactory.Height(route, 76f);
        Box(route, "GarageBox", 0f, 10f, 72f, 56f, new Color(0.18f, 0.19f, 0.26f), true);
        Txt(route, "GarageText", "車庫", 0f, 10f, 72f, 56f, 20, FontStyle.Bold, small, TextAnchor.MiddleCenter);
        Box(route, "RouteLine", 80f, 36f, 56f, 4f, new Color(0.45f, 0.48f, 0.56f));
        Box(route, "RouteArrow", 134f, 31f, 14f, 14f, new Color(0.45f, 0.48f, 0.56f), true);
        Box(route, "Pin", 158f, 30f, 16f, 16f, new Color(1f, 0.42f, 0.33f), true);
        v.destText = UiFactory.Label("DestText", route, "届け先", 24, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
        UiFactory.AnchorOffsets(v.destText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(184f, -74f), new Vector2(0f, -2f));
        v.destText.lineSpacing = 0.95f;

        Line(body, "Line1");

        // ---- 条件（左に名前、右に値）----
        v.cargoText = InfoRow(body, "CargoRow", "荷物");
        RectTransform weightRow = InfoRowRoot(body, "WeightRow", "重さ");
        v.weightText = Txt(weightRow, "Value", "0.0t", 120f, 0f, 70f, 40f, 24, FontStyle.Bold, Color.white);
        v.weightSegments = new UnityEngine.UI.Graphic[5];
        for (int i = 0; i < 5; i++)
            v.weightSegments[i] = Box(weightRow, "Seg" + (i + 1), 196f + i * 24f, 12f, 19f, 16f, v.segOn, true);
        RectTransform fragRow = InfoRowRoot(body, "FragilityRow", "壊れやすさ");
        v.fragilityDots = new UnityEngine.UI.Graphic[3];
        for (int i = 0; i < 3; i++)
            v.fragilityDots[i] = Box(fragRow, "Dot" + (i + 1), 120f + i * 22f, 12f, 16f, 16f, v.segOn, true);
        v.fragilityText = Txt(fragRow, "Value", "ふつう", 194f, 0f, 220f, 40f, 24, FontStyle.Normal, Color.white);
        v.timeText = InfoRow(body, "TimeRow", "納期");
        v.penaltyText = InfoRow(body, "PenaltyRow", "違約金");

        Line(body, "Line2");
        v.descriptionText = UiFactory.Para("DescriptionText", body, "案件の説明", 20, small);
        UiFactory.Spacer(body, 8f);

        // ---- 報酬と受けるボタン（受けられないときは解放の条件）----
        RectTransform bottom = UiFactory.Child("Bottom", body);
        UiFactory.Height(bottom, 96f);
        Txt(bottom, "RewardName", "報酬", 0f, 0f, 120f, 24f, 18, FontStyle.Normal, small);
        v.rewardText = Txt(bottom, "RewardText", "¥0", 0f, 24f, 260f, 56f, 44, FontStyle.Bold, new Color(1f, 0.85f, 0.35f));
        v.acceptButton = UiFactory.Button("AcceptButton", bottom, "この仕事を受ける", 64f, 26);
        PlaceRight((RectTransform)v.acceptButton.transform, 0f, 20f, 230f, 64f);
        RectTransform lockBox = UiFactory.Child("LockBox", bottom);
        PlaceRight(lockBox, 0f, 24f, 240f, 56f);
        v.lockedText = Txt(lockBox, "LockedText", "人気 0 で受けられる", 0f, 0f, 240f, 26f, 17, FontStyle.Bold, UiFactory.Warn, TextAnchor.MiddleRight);
        UnityEngine.UI.Image meter = Box(lockBox, "LockMeter", 40f, 36f, 200f, 12f, new Color(0.22f, 0.24f, 0.3f), true);
        v.lockFill = UiFactory.Child("LockFill", meter.transform);
        UiFactory.AnchorOffsets(v.lockFill, Vector2.zero, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        UiFactory.Fill(v.lockFill, new Color(1f, 0.42f, 0.62f), true);
        v.lockBox = lockBox.gameObject;
        lockBox.gameObject.SetActive(false);

        EditorUtility.SetDirty(v);
        return v;
    }

    static RectTransform InfoRowRoot(Transform parent, string name, string label)
    {
        RectTransform row = UiFactory.Child(name, parent);
        UiFactory.Height(row, 40f);
        Txt(row, "Name", label, 0f, 0f, 116f, 40f, 19, FontStyle.Normal, UiFactory.SmallColor);
        return row;
    }

    /// <summary>名前と文字の値の1行。値の Text を返す。</summary>
    static Text InfoRow(Transform parent, string name, string label)
    {
        RectTransform row = InfoRowRoot(parent, name, label);
        Text t = UiFactory.Label("Value", row, "-", 24, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft);
        UiFactory.AnchorOffsets(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), new Vector2(120f, 0f), Vector2.zero);
        return t;
    }

    static void Line(Transform parent, string name)
    {
        RectTransform rt = UiFactory.Child(name, parent);
        UiFactory.Height(rt, 2f);
        UiFactory.Fill(rt, new Color(0.25f, 0.27f, 0.34f, 1f));
    }

    /// <summary>左の一覧の1行（件名・報酬・短い条件）。押すと右の詳細に出る。</summary>
    static JobRowView JobRowPrefab()
    {
        JobRowView existing = LoadPrefab<JobRowView>("JobRow");
        if (existing != null) return existing;
        UiFactory.EnsureFolder(PrefabFolder);

        RectTransform rt = UiFactory.Child("JobRow", null);
        JobRowView v = rt.gameObject.AddComponent<JobRowView>();
        UiFactory.Height(rt, 78f);
        v.frame = UiFactory.Fill(rt, v.frameOff, true);
        RectTransform back = UiFactory.Child("Back", rt);
        UiFactory.Stretch(back);
        back.offsetMin = new Vector2(3f, 3f);
        back.offsetMax = new Vector2(-3f, -3f);
        UnityEngine.UI.Image img = back.gameObject.AddComponent<UnityEngine.UI.Image>();
        img.sprite = UiFactory.Rounded;
        img.type = UnityEngine.UI.Image.Type.Sliced;
        img.color = Color.white;
        v.button = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
        v.button.targetGraphic = img;
        v.button.colors = UiFactory.ButtonColors(v.button.colors);   // ほかのボタンと同じ色

        v.titleText = Txt(rt, "TitleText", "案件名", 14f, 8f, 300f, 30f, 22, FontStyle.Bold, Color.white);
        v.subText = Txt(rt, "SubText", "●○○　0.0t", 14f, 42f, 180f, 28f, 17, FontStyle.Normal, UiFactory.SmallColor);
        v.rewardText = Txt(rt, "RewardText", "¥0", 0f, 0f, 0f, 0f, 22, FontStyle.Bold, new Color(1f, 0.85f, 0.35f), TextAnchor.MiddleRight);
        PlaceRight(v.rewardText.rectTransform, 14f, 40f, 140f, 30f);
        return SavePrefab<JobRowView>(rt.gameObject);
    }

    // =====================================================================
    // 積み込み（トラックの絵で、荷物の位置と固定ベルトを見せる）
    // =====================================================================

    /// <summary>積み込みが前の版（文字とトグルだけ）なら、作り直す。作り直したら true。</summary>
    /// <summary>
    /// ハブを狭くする（トラックを広く見せる）。前の版の広いカード（幅 804 の配置）は、狭い配置で作り直す。変えたら true。
    /// </summary>
    static bool NarrowHub(Transform canvas, GarageScene controller)
    {
        RectTransform hub = canvas.Find("HubPanel") as RectTransform;
        if (hub == null) return false;
        bool changed = false;
        if (hub.offsetMax.x > HubRight + 0.5f)
        {
            hub.offsetMax = new Vector2(HubRight, hub.offsetMax.y);
            changed = true;
        }
        Transform old = hub.Find("StatusCard");
        if (old != null && old.Find(NarrowMark) == null)
        {
            int index = old.GetSiblingIndex();
            Object.DestroyImmediate(old.gameObject);
            GarageStatusCard card = BuildStatusCard(hub);
            card.transform.SetSiblingIndex(index);
            SerializedObject so = new SerializedObject(controller);
            UiFactory.SetRef(so, "statusCard", card);
            so.ApplyModifiedPropertiesWithoutUndo();
            changed = true;
        }
        return changed;
    }

    /// <summary>
    /// 上の帯（StatusBar）を外す。所持金・天気はハブのカード、車体・体力・燃料は右下の計器に出ていて、
    /// タイトルへはハブのボタンがあるので。外したら true。
    /// </summary>
    static bool RemoveStatusBar(Transform canvas, GarageScene controller)
    {
        Transform bar = canvas.Find("StatusBar");
        if (bar == null) return false;
        Object.DestroyImmediate(bar.gameObject);
        SerializedObject so = new SerializedObject(controller);
        UiFactory.SetRef(so, "statusText", null);
        so.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[GarageSceneBuilder] 上の帯（StatusBar）を外しました。");
        return true;
    }

    /// <summary>出発前の確認カードから、燃料・損傷・疲労の行を外す（前の版のシーン用）。外したら true。</summary>
    static bool RemoveCardGauges(Transform canvas)
    {
        Transform hub = canvas.Find("HubPanel");
        Transform card = hub != null ? hub.Find("StatusCard") : null;
        if (card == null || card.Find("FuelName") == null) return false;
        System.Collections.Generic.List<string> names = new System.Collections.Generic.List<string>
        {
            "Line1", "FuelName", "FuelText", "FuelE", "FuelF", "LineV2",
            "DamageName", "DamageText", "TruckCab", "TruckBox", "TruckWheel1", "TruckWheel2", "TruckWheel3", "LineV3",
            "FatigueName", "FatigueText",
        };
        for (int i = 1; i <= 10; i++) names.Add("FuelSeg" + i);
        for (int i = 1; i <= 5; i++) { names.Add("Cup" + i); names.Add("CupHandle" + i); }
        foreach (string name in names)
        {
            Transform t = card.Find(name);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        UiFactory.Height((RectTransform)card, CardHeight);
        Debug.Log("[GarageSceneBuilder] 出発前の確認カードから、燃料・損傷・疲労の行を外しました（右下の計器に出ています）。");
        return true;
    }

    /// <summary>前の版の「出発前の確認」カードから、会社の成績の行と天気を消して低くする。消したら true。</summary>
    static bool TrimStatusCard(Transform canvas)
    {
        Transform hub = canvas.Find("HubPanel");
        Transform card = hub != null ? hub.Find("StatusCard") : null;
        if (card == null || (card.Find("TrustName") == null && card.Find("WeatherIcon") == null)) return false;
        // 前の版の会社の成績の行と、天気（エリアごとに違うので外した）
        foreach (string name in new[] { "Line2", "TrustName", "TrustStars", "TrustText", "PopularityName", "PopularityMeter", "PopularityText", "DeliveriesName", "DeliveriesText",
            "LineV", "WeatherIcon", "WeatherName", "WeatherText", "WeatherNote" })
        {
            Transform t = card.Find(name);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        UiFactory.Height((RectTransform)card, CardHeight);
        return true;
    }

    /// <summary>
    /// 前の版の章目標（ハブの右下の「章の目標」カード GoalCard と、章クリアの選択 ChapterChoice）があれば消す。消したら true。
    /// 章目標で行動を縛らないため、章目標は外した。
    /// </summary>
    static bool RemoveChapterGoal(Transform canvas)
    {
        bool removed = false;
        foreach (string n in new[] { "GoalCard", "ChapterChoice" })
        {
            Transform old = canvas.Find(n);
            if (old == null) continue;
            Object.DestroyImmediate(old.gameObject);
            removed = true;
        }
        return removed;
    }

    /// <summary>
    /// リプレイの一覧（ReplayList）と、ハブの右上の「リプレイ」ボタンが無ければ作る。作ったら true。
    /// 一覧の行はひな形（RowTemplate）を ReplayListPanel が写して並べる。
    /// </summary>
    static bool EnsureReplayList(Transform canvas)
    {
        bool changed = false;
        Transform cover = canvas.Find("ReplayList");
        ReplayListPanel listPanel = cover != null ? cover.GetComponent<ReplayListPanel>() : null;
        if (listPanel == null)
        {
            listPanel = BuildReplayList(canvas);
            changed = true;
        }
        if (ShadeReplayList(listPanel.transform)) changed = true;

        Transform hub = canvas.Find("HubPanel");
        if (hub != null && hub.Find("ReplayListButton") == null)
        {
            UnityEngine.UI.Button open = UiFactory.Button("ReplayListButton", hub, "リプレイ", 52f, 24);
            open.GetComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;   // 見出し「車庫」の右に置く
            UiFactory.Anchor((RectTransform)open.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-32f, -28f), new Vector2(180f, 52f));
            UnityEventTools.AddPersistentListener(open.onClick, listPanel.Open);
            changed = true;
        }
        return changed;
    }

    /// <summary>ハブの「撮影に出かける」ボタン（パーツショップの下）が無ければ置く。5 つ並ぶよう、大きいボタンを少し低くする。置いたら true。</summary>
    static bool EnsurePhotograph(Transform canvas, GarageScene controller)
    {
        const string name = "PhotographButton";
        const float height = 96f;
        Transform hub = canvas.Find("HubPanel");
        if (hub == null || hub.Find(name) != null) return false;
        UnityEngine.UI.Button b = UiFactory.Button(name, hub, "撮影に出かける", height, 36);
        Transform after = hub.Find("ShopButton");
        if (after != null) b.transform.SetSiblingIndex(after.GetSiblingIndex() + 1);
        UiButtonSkin.Of(b.transform).SetIcon("photo", "桜並木を走って、愛車の写真を残す", true);
        UnityEventTools.AddPersistentListener(b.onClick, controller.GoToPhotograph);
        foreach (string other in new[] { "JobsButton", "CustomizeButton", "ShopButton", "RestButton" })
        {
            Transform t = hub.Find(other);
            UnityEngine.UI.LayoutElement le = t != null ? t.GetComponent<UnityEngine.UI.LayoutElement>() : null;
            if (le != null && le.preferredHeight > height) UiFactory.Height(le, height);
        }
        return true;
    }

    /// <summary>
    /// 設定画面（プレハブ）と、ハブの右上の「設定」ボタン（「リプレイ」の左）が無ければ置く。置いたら true。
    /// </summary>
    static bool EnsureSettings(Transform canvas)
    {
        bool added;
        SettingsPanel panel = SettingsUiBuilder.EnsureIn(canvas, out added);
        Transform hub = canvas.Find("HubPanel");
        if (hub == null || hub.Find(SettingsUiBuilder.ButtonName) != null) return added;
        UnityEngine.UI.Button b = SettingsUiBuilder.MakeOpenButton(hub, panel, 52f, 24);
        b.GetComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;   // 見出し「車庫」の右、「リプレイ」の左に置く
        UiFactory.Anchor((RectTransform)b.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-224f, -28f), new Vector2(130f, 52f));
        return true;
    }

    static readonly Color ReplayCoverColor = new Color(0f, 0f, 0f, 0.78f);
    static readonly Color ReplayPanelColor = new Color(0.02f, 0.02f, 0.04f, 0.97f);

    /// <summary>後ろのハブが透けて見えないよう、幕を濃く、パネルをほぼ不透明にする（前の版の一覧も直す）。変えたら true。</summary>
    static bool ShadeReplayList(Transform cover)
    {
        bool changed = false;
        UnityEngine.UI.Image c = cover.GetComponent<UnityEngine.UI.Image>();
        if (c != null && c.color != ReplayCoverColor) { c.color = ReplayCoverColor; changed = true; }
        Transform panel = cover.Find("ListPanel");
        UnityEngine.UI.Image p = panel != null ? panel.GetComponent<UnityEngine.UI.Image>() : null;
        if (p != null && p.color != ReplayPanelColor && !UiBaked.Covers(p)) { p.color = ReplayPanelColor; changed = true; }
        return changed;
    }

    static ReplayListPanel BuildReplayList(Transform canvas)
    {
        RectTransform cover = UiFactory.Child("ReplayList", canvas);
        UiFactory.Stretch(cover);
        UiFactory.Fill(cover, new Color(0f, 0f, 0f, 0.6f)).raycastTarget = true;   // 後ろのボタンを押せないようにする
        ReplayListPanel listPanel = cover.gameObject.AddComponent<ReplayListPanel>();
        RectTransform panel = UiFactory.Panel("ListPanel", cover);
        UiFactory.Anchor(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200f, 860f));
        UnityEngine.UI.VerticalLayoutGroup v = panel.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
        if (v != null)
        {
            v.spacing = 12f;
            v.padding = new RectOffset(36, 36, 28, 28);
        }
        UiFactory.Para("HeaderText", panel, "リプレイ", UiFactory.TitleSize, Color.white, true);
        UiFactory.Para("NoteText", panel, "保存したリプレイを見る。ほかの人からもらったファイル（.dkr）も、下のフォルダに入れれば並ぶ。", UiFactory.SmallSize, UiFactory.SmallColor);
        Text folder = UiFactory.Para("FolderText", panel, "フォルダ：", 18, UiFactory.SmallColor);

        UnityEngine.UI.ScrollRect scroll;
        RectTransform list = UiFactory.ScrollList("ReplayScroll", panel, out scroll);
        Text empty = UiFactory.Para("EmptyText", panel, "保存したリプレイはまだ無い。", UiFactory.BodySize, UiFactory.SmallColor);

        // ---- 1 行のひな形（日時・依頼・結果、見る、消す）----
        RectTransform row = UiFactory.Child("RowTemplate", list);
        UiFactory.Height(row, 96f);
        UiFactory.Fill(row, UiFactory.ItemColor, true);
        UnityEngine.UI.HorizontalLayoutGroup h = row.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        h.padding = new RectOffset(20, 16, 12, 12);
        h.spacing = 12f;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;
        Text label = UiFactory.Label("Label", row, "町の定期便　納品完了\n2026/12/14 21:05", 26, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft);
        label.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().flexibleWidth = 1f;
        UnityEngine.UI.Button watch = UiFactory.Button("WatchButton", row, "見る", 72f, 28);
        watch.GetComponent<UnityEngine.UI.LayoutElement>().preferredWidth = 150f;
        UnityEngine.UI.Button delete = UiFactory.Button("DeleteButton", row, "消す", 72f, 22);
        delete.GetComponent<UnityEngine.UI.LayoutElement>().preferredWidth = 170f;
        ReplayRowView rowView = row.gameObject.AddComponent<ReplayRowView>();
        SerializedObject rs = new SerializedObject(rowView);
        UiFactory.SetRef(rs, "label", label);
        UiFactory.SetRef(rs, "watchButton", watch);
        UiFactory.SetRef(rs, "deleteButton", delete);
        rs.ApplyModifiedPropertiesWithoutUndo();
        row.gameObject.SetActive(false);

        UnityEngine.UI.Button openFolder = UiFactory.Button("FolderButton", panel, "フォルダを開く", 52f, 24);
        UnityEngine.UI.Button close = UiFactory.Button("CloseButton", panel, "閉じる", 60f, 28);
        UnityEventTools.AddPersistentListener(openFolder.onClick, listPanel.OpenFolder);
        UnityEventTools.AddPersistentListener(close.onClick, listPanel.Close);

        SerializedObject so = new SerializedObject(listPanel);
        UiFactory.SetRef(so, "list", list);
        UiFactory.SetRef(so, "rowTemplate", rowView);
        UiFactory.SetRef(so, "emptyText", empty);
        UiFactory.SetRef(so, "folderText", folder);
        UiFactory.SetRef(so, "closeButton", close);
        so.ApplyModifiedPropertiesWithoutUndo();
        cover.SetAsLastSibling();
        cover.gameObject.SetActive(false);
        return listPanel;
    }

    static bool EnsureLoadingGui(Transform canvas, GarageScene controller)
    {
        SerializedObject so = new SerializedObject(controller);
        SerializedProperty refProp = so.FindProperty("loadView");
        if (refProp != null && refProp.objectReferenceValue != null) return false;
        Transform old = canvas.Find("LoadingPanel");
        int index = old != null ? old.GetSiblingIndex() : -1;
        if (old != null) Object.DestroyImmediate(old.gameObject);
        RectTransform panel = BuildLoadingPanel(canvas, controller, so);
        if (index >= 0) panel.SetSiblingIndex(index);
        else
        {
            Transform toast = canvas.Find("Toast");
            if (toast != null) panel.SetSiblingIndex(toast.GetSiblingIndex());
        }
        panel.gameObject.SetActive(false);   // エディタではハブメニューだけ見せておく
        so.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[GarageSceneBuilder] 積み込みの画面を、トラックの絵（荷物の位置・重心・固定ベルト）とメーターの形に作り直しました。");
        return true;
    }

    /// <summary>
    /// 積み込みの画面を見やすく間引く（前の版で作った画面にもかける。もう済んでいれば何もしない）：
    ///   ・操作の説明（ControlsText）と、積み方の説明文（メーターで分かるので）を外す
    ///   ・依頼の札は 届け先・納期・壊れやすさ だけにする（重さの札を外す）
    ///   ・項目の間を広げる
    /// 外したら true。
    /// </summary>
    static bool TidyLoading(Transform canvas, GarageScene controller)
    {
        Transform loading = canvas.Find("LoadingPanel");
        if (loading == null || loading.GetComponent<LoadingView>() == null) return false;
        bool changed = false;
        // 前の版の流れで、パネルの一番下に足してしまった「依頼一覧に戻る」（ボタンの列にあるものを残す）
        Transform extraBack = loading.Find("BackToJobsButton");
        if (extraBack != null && loading.Find("ButtonRow/BackToJobsButton") != null)
        {
            Object.DestroyImmediate(extraBack.gameObject);
            changed = true;
        }
        Transform controls = loading.Find("ControlsText");
        if (controls != null) { Object.DestroyImmediate(controls.gameObject); changed = true; }
        Transform note = loading.Find("BalanceNoteText");
        if (note != null)
        {
            Object.DestroyImmediate(note.gameObject);
            SerializedObject so = new SerializedObject(controller);
            UiFactory.SetRef(so, "balanceNoteText", null);
            so.ApplyModifiedPropertiesWithoutUndo();
            changed = true;
        }
        Transform job = loading.Find("JobCard");
        Transform weight = job != null ? job.Find("WeightChip") : null;
        if (weight != null)
        {
            Object.DestroyImmediate(weight.gameObject);
            Transform frag = job.Find("FragilityChip");
            if (frag != null) Place((RectTransform)frag, 392f, 52f, 220f, 30f);
            changed = true;
        }
        UnityEngine.UI.VerticalLayoutGroup v = loading.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
        if (v != null && v.spacing < 16f)
        {
            v.spacing = 16f;
            v.padding = new RectOffset(32, 32, 26, 26);
            changed = true;
        }
        if (changed) Debug.Log("[GarageSceneBuilder] 積み込みの画面を間引きました（操作の説明・積み方の説明文・重さの札を外し、間を広げました）。");
        return changed;
    }

    /// <summary>積み込みのパネル（中は幅 804 を目安に組む）。参照は so に入れる（ApplyModifiedProperties は呼ぶ側）。</summary>
    static RectTransform BuildLoadingPanel(Transform canvas, GarageScene controller, SerializedObject so)
    {
        RectTransform loading = LeftPanel("LoadingPanel", canvas);
        LoadingView view = loading.gameObject.AddComponent<LoadingView>();
        Color small = UiFactory.SmallColor;
        Color gold = new Color(1f, 0.85f, 0.35f);
        UiFactory.Para("HeaderText", loading, "積み込み", UiFactory.TitleSize, Color.white, true);

        // ---- 依頼の札 ----
        RectTransform job = UiFactory.Child("JobCard", loading);
        UiFactory.Height(job, 92f);
        UiFactory.Fill(job, CardBack, true);
        Text jobTitle = Txt(job, "TitleText", "案件名", 16f, 8f, 540f, 38f, 28, FontStyle.Bold, Color.white);
        Text jobReward = Txt(job, "RewardText", "¥0", 0f, 0f, 0f, 0f, 32, FontStyle.Bold, gold, TextAnchor.MiddleRight);
        PlaceRight(jobReward.rectTransform, 16f, 8f, 220f, 40f);
        Color chip = new Color(0.14f, 0.15f, 0.21f, 1f);
        UnityEngine.UI.Image dest = Box(job, "DestChip", 16f, 52f, 230f, 30f, chip, true);
        Box(dest.transform, "Pin", 10f, 11f, 9f, 9f, new Color(1f, 0.42f, 0.33f), true);
        Text jobDest = Txt(dest.transform, "Text", "届け先", 26f, 0f, 200f, 30f, 19, FontStyle.Normal, Color.white);
        UnityEngine.UI.Image time = Box(job, "TimeChip", 254f, 52f, 130f, 30f, chip, true);
        Text jobTime = Txt(time.transform, "Text", "納期 0:00", 0f, 0f, 130f, 30f, 19, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);
        UnityEngine.UI.Image weight = Box(job, "WeightChip", 392f, 52f, 190f, 30f, chip, true);
        Text jobWeight = Txt(weight.transform, "Text", "荷物 0.0t", 10f, 0f, 176f, 30f, 19, FontStyle.Normal, Color.white);
        UnityEngine.UI.Image frag = Box(job, "FragilityChip", 590f, 52f, 198f, 30f, chip, true);
        Text jobFrag = Txt(frag.transform, "Text", "●●○ ふつう", 10f, 0f, 186f, 30f, 19, FontStyle.Normal, Color.white);

        // ---- 重量配分：トラックの横からの絵（右が前）----
        UiFactory.Para("BalanceHeader", loading, "重量配分", UiFactory.HeadSize, Color.white, true);
        RectTransform art = UiFactory.Child("TruckArt", loading);
        UiFactory.Height(art, 190f);
        Color body = new Color(0.45f, 0.47f, 0.53f), dark = new Color(0.2f, 0.21f, 0.25f), tire = new Color(0.09f, 0.09f, 0.1f);
        Box(art, "Bed", 60f, 96f, 520f, 12f, body);
        Box(art, "Chassis", 60f, 108f, 700f, 24f, dark, true);
        Box(art, "Cab", 600f, 44f, 150f, 88f, body, true);
        Box(art, "Window", 680f, 58f, 52f, 34f, new Color(0.55f, 0.75f, 0.95f), true);
        Box(art, "RearWheel1", 86f, 116f, 48f, 48f, tire, true);
        Box(art, "RearWheel2", 152f, 116f, 48f, 48f, tire, true);
        Box(art, "FrontWheel", 626f, 116f, 48f, 48f, tire, true);
        Txt(art, "FrontMark", "前 ▶", 690f, 12f, 90f, 26f, 18, FontStyle.Bold, small);

        RectTransform cargo = UiFactory.Child("Cargo", art);
        Place(cargo, 190f, 20f, 280f, 76f);
        Color crate = new Color(0.94f, 0.62f, 0.15f);
        Box(cargo, "Box1", 0f, 12f, 92f, 64f, crate, true);
        Box(cargo, "Box2", 98f, 24f, 80f, 52f, crate, true);
        Box(cargo, "Box3", 184f, 4f, 96f, 72f, crate, true);
        RectTransform belts = UiFactory.Child("Belts", cargo);
        UiFactory.Stretch(belts);
        Color belt = new Color(0.89f, 0.29f, 0.29f);
        Box(belts, "Belt1", -4f, 30f, 288f, 6f, belt);
        Box(belts, "Belt2", -4f, 52f, 288f, 6f, belt);

        RectTransform cg = UiFactory.Child("CenterOfMass", art);
        UiFactory.Anchor(cg, TopLeft, TopLeft, new Vector2(0.5f, 0.5f), new Vector2(330f, -176f), new Vector2(15f, 15f));
        cg.localRotation = Quaternion.Euler(0f, 0f, 45f);
        UiFactory.Fill(cg, new Color(0.22f, 0.54f, 0.87f));
        Text cgLabel = Txt(art, "CenterLabel", "重心", 0f, 0f, 0f, 0f, 15, FontStyle.Normal, small, TextAnchor.MiddleLeft);
        cgLabel.rectTransform.SetParent(cg, false);
        UiFactory.Anchor(cgLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(60f, 20f));
        cgLabel.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -45f);
        cgLabel.rectTransform.anchoredPosition = new Vector2(10f, -10f);
        Text frontLoad = Txt(art, "FrontLoadText", "前輪 45%", 590f, 166f, 120f, 24f, 18, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        Text rearLoad = Txt(art, "RearLoadText", "後輪 55%", 83f, 166f, 120f, 24f, 18, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);

        // ---- 積み方のボタン（トラックの向きに合わせて 後ろ寄り｜中央｜前寄り の順に並べる）----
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
        foreach (int i in new[] { (int)LoadBalance.Rear, (int)LoadBalance.Center, (int)LoadBalance.Front })
        {
            balance[i] = UiFactory.Toggle("Balance" + (LoadBalance)i, balanceRow, balanceNames[i], 52f, 26, i == (int)LoadBalance.Center);
            balance[i].group = group;
        }
        UnityEventTools.AddPersistentListener(balance[0].onValueChanged, controller.SetBalanceFront);
        UnityEventTools.AddPersistentListener(balance[1].onValueChanged, controller.SetBalanceCenter);
        UnityEventTools.AddPersistentListener(balance[2].onValueChanged, controller.SetBalanceRear);

        // ---- 効き方のメーター ----
        RectTransform effects = UiFactory.Child("Effects", loading);
        UiFactory.Height(effects, 72f);
        UnityEngine.UI.Graphic[] steer = MeterRow(effects, "Steer", "曲がりやすさ", 0f, view.segOn);
        UnityEngine.UI.Graphic[] hill = MeterRow(effects, "Hill", "坂道の強さ", 38f, view.segOn);
        Text balanceNote = UiFactory.Para("BalanceNoteText", loading, "バランス型。迷ったらこれ。", 19, small);

        // ---- 固定ベルト ----
        RectTransform strapCard = UiFactory.Child("StrapCard", loading);
        UiFactory.Height(strapCard, 100f);
        UiFactory.Fill(strapCard, CardBack, true);
        Txt(strapCard, "Name", "固定ベルト", 16f, 10f, 160f, 32f, 26, FontStyle.Bold, Color.white);
        Txt(strapCard, "Price", FlowUI.Yen(Tuning.StrapPrice), 170f, 10f, 160f, 32f, 22, FontStyle.Normal, small);
        Txt(strapCard, "Note", "荷物へのダメージが半分になる。壊れやすい荷物ほど効く。", 16f, 44f, 560f, 24f, 18, FontStyle.Normal, small);
        Text money = Txt(strapCard, "MoneyText", "所持金 ¥0", 16f, 68f, 560f, 26f, 19, FontStyle.Normal, Color.white);
        UnityEngine.UI.Toggle strap = UiFactory.Toggle("StrapToggle", strapCard, "使う", 56f, 26, false);
        PlaceRight((RectTransform)strap.transform, 16f, 22f, 200f, 56f);
        UnityEventTools.AddPersistentListener(strap.onValueChanged, controller.SetStrapped);

        UiFactory.Spacer(loading, 8f);

        // ---- 出発前の確認と出発 ----
        RectTransform check = UiFactory.Child("CheckRow", loading);
        UiFactory.Height(check, 40f);
        Txt(check, "Name", "出発前の確認", 0f, 0f, 170f, 40f, 19, FontStyle.Normal, small);
        Text fuel = Txt(check, "FuelText", "燃料 0/40L", 170f, 0f, 330f, 40f, 21, FontStyle.Bold, Color.white);
        Text fatigue = Txt(check, "FatigueText", "疲労 0%", 500f, 0f, 300f, 40f, 21, FontStyle.Bold, Color.white);
        RectTransform buttons = UiFactory.Child("ButtonRow", loading);
        UiFactory.Height(buttons, 64f);
        UnityEngine.UI.Button back = UiFactory.Button("BackToJobsButton", buttons, "依頼一覧に戻る", 64f, 24);
        Place((RectTransform)back.transform, 0f, 0f, 240f, 64f);
        UnityEngine.UI.Button depart = UiFactory.Button("DepartButton", buttons, "出発する", 64f, 34);
        UiFactory.AnchorOffsets((RectTransform)depart.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(256f, 0f), Vector2.zero);
        UnityEventTools.AddPersistentListener(back.onClick, controller.ShowJobs);
        UnityEventTools.AddPersistentListener(depart.onClick, controller.Depart);
        UiFactory.Para("ControlsText", loading,
            "操作：W/S または ↑/↓ = アクセル・ブレーキ（停止中のSで後退）　A/D または ←/→ = ハンドル\nSpace = サイドブレーキ　C = 視点切替　M = BGM　F = 撮影　Esc = 一時停止",
            18, small);

        SerializedObject vs = new SerializedObject(view);
        UiFactory.SetRef(vs, "jobTitle", jobTitle);
        UiFactory.SetRef(vs, "jobReward", jobReward);
        UiFactory.SetRef(vs, "jobDest", jobDest);
        UiFactory.SetRef(vs, "jobTime", jobTime);
        UiFactory.SetRef(vs, "jobWeight", jobWeight);
        UiFactory.SetRef(vs, "jobFragility", jobFrag);
        UiFactory.SetRef(vs, "cargo", cargo);
        UiFactory.SetRef(vs, "belts", belts.gameObject);
        UiFactory.SetRef(vs, "cgMarker", cg);
        UiFactory.SetRef(vs, "frontLoadText", frontLoad);
        UiFactory.SetRef(vs, "rearLoadText", rearLoad);
        UiFactory.SetRefs(vs, "steerSegments", steer);
        UiFactory.SetRefs(vs, "hillSegments", hill);
        UiFactory.SetRef(vs, "moneyText", money);
        UiFactory.SetRef(vs, "fuelText", fuel);
        UiFactory.SetRef(vs, "fatigueText", fatigue);
        vs.ApplyModifiedPropertiesWithoutUndo();

        UiFactory.SetRef(so, "loadingPanel", loading.gameObject);
        UiFactory.SetRef(so, "loadView", view);
        UiFactory.SetRefs(so, "balanceToggles", balance);
        UiFactory.SetRef(so, "balanceNoteText", balanceNote);
        UiFactory.SetRef(so, "strapToggle", strap);
        UiFactory.SetRef(so, "departButton", depart);
        UiFactory.SetRef(so, "jobText", null);
        UiFactory.SetRef(so, "summaryText", null);
        UiFactory.SetRef(so, "fuelWarningText", null);
        return loading;
    }

    /// <summary>名前と5段のメーターの1行。</summary>
    static UnityEngine.UI.Graphic[] MeterRow(RectTransform parent, string name, string label, float y, Color on)
    {
        Txt(parent, name + "Name", label, 0f, y, 160f, 32f, 20, FontStyle.Normal, UiFactory.SmallColor);
        UnityEngine.UI.Graphic[] segs = new UnityEngine.UI.Graphic[5];
        for (int i = 0; i < 5; i++)
            segs[i] = Box(parent, name + "Seg" + (i + 1), 170f + i * 40f, y + 9f, 34f, 14f, on, true);
        return segs;
    }

    /// <summary>右上の隅から左へ x、下へ y の所に、幅 w・高さ h で置く（右寄せ）。</summary>
    static void PlaceRight(RectTransform rt, float x, float y, float w, float h)
    {
        Vector2 tr = new Vector2(1f, 1f);
        UiFactory.Anchor(rt, tr, tr, tr, new Vector2(-x, -y), new Vector2(w, h));
    }

    internal static Text SectionLabelPrefab()
    {
        Text existing = LoadPrefab<Text>("SectionLabel");
        if (existing != null) return existing;
        Text t = UiFactory.Para("SectionLabel", null, "【カテゴリ】", UiFactory.HeadSize, new Color(0.78f, 0.78f, 0.82f), true);
        return SavePrefab<Text>(t.gameObject);
    }
}
