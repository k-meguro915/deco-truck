// 花吹雪走行（Drive_Petal）のシーンと UI を作る（エディタ専用）
using System.IO;
using DekotoraLegend;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static PromoSceneBuilder;
using Text = UnityEngine.UI.Text;

/// <summary>
/// 花吹雪走行のシーンに、カメラ・明かり・空と、画面（舞わせた花びら・残り時間・計器盤とミラー・一時停止・写真の誌面の結果）を置く。
/// あるものは作り直さない（計器盤の無い前の版の画面は、走行中の部分だけ作り直す）。画面を作り直したいときは PetalCanvas を消してから、もう一度実行する。
/// </summary>
public static class PetalSceneBuilder
{
    const string CanvasName = "PetalCanvas";
    const string GiveUpLabel = "雑誌の撮影を断念する（違約金）";
    static readonly Color NightSky = new Color(0.035f, 0.04f, 0.085f);
    static readonly Vector2 TopLeft = new Vector2(0f, 1f), TopRight = new Vector2(1f, 1f), Top = new Vector2(0.5f, 1f),
        Bottom = new Vector2(0.5f, 0f), Center = new Vector2(0.5f, 0.5f);

    [DekoTool(DekoToolKind.Scene, "花吹雪走行", "シーンと UI を作る", 56,
        "Drive_Petal のシーンが無ければ作り、花びらの枚数・残り時間・雑誌の誌面の結果などの UI を置いて保存する", Scene = "Drive_Petal")]
    public static void BuildFromMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[PetalSceneBuilder] 再生中は作れません。再生を止めてからもう一度実行してください。");
            return;
        }
        string path = GameSceneGenerator.PathOf(GameScenes.DrivePetal);
        Scene scene;
        if (!File.Exists(path))
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Build(scene);
            EditorSceneManager.SaveScene(scene, path);
            GameSceneGenerator.RegisterBuildScenes();
            return;
        }
        if (!UiFactory.OpenSceneForEdit(GameScenes.DrivePetal, out scene)) return;
        if (Build(scene)) EditorSceneManager.SaveScene(scene);
        GameSceneGenerator.RegisterBuildScenes();
    }

    /// <summary>足りないものを置く。何か置いたら true。</summary>
    public static bool Build(Scene scene)
    {
        bool changed = false;
        PetalScene controller = UiFactory.FindOrCreateRoot<PetalScene>(scene, GameScenes.DrivePetal);
        UiFactory.EnsureEventSystem(scene);
        bool hadCamera = System.Array.Exists(scene.GetRootGameObjects(), g => g.GetComponentInChildren<Camera>(true) != null);
        Camera cam = UiFactory.EnsureCamera(scene, NightSky);
        if (!hadCamera) { DriveSceneBuilder.SetupCamera(cam); changed = true; }
        GameObject moonlight = UiFactory.FindRoot(scene, "Moonlight");
        if (moonlight == null) { moonlight = DriveSceneBuilder.BuildMoonlight(scene); changed = true; }
        GameObject moon = UiFactory.FindRoot(scene, "Moon");
        if (moon == null) { moon = DriveSceneBuilder.BuildMoon(scene); changed = true; }
        if (UiFactory.FindRoot(scene, "Environment") == null) changed = true;
        SceneEnvironment environment = EnvironmentAssetGenerator.EnsureSceneEnvironment(scene, cam, moonlight.GetComponent<Light>(),
            EnvironmentCatalog.Night, moon, SceneEnvironment.Source.PlayerTime);

        SerializedObject so = new SerializedObject(controller);
        UiFactory.SetRef(so, "sceneCamera", cam);
        UiFactory.SetRef(so, "mainLight", moonlight.GetComponent<Light>());
        UiFactory.SetRef(so, "moon", moon);
        UiFactory.SetRef(so, "environment", environment);
        if (UiFactory.FindRoot(scene, CanvasName) == null)
        {
            BuildCanvas(scene, controller, so);
            // 花吹雪走行の列（kind など）が読めるようになってから、依頼の CSV を取り込み直す
            if (File.Exists(JobCsvTool.CsvPath)) Debug.Log("[PetalSceneBuilder] 依頼の CSV：" + JobCsvTool.Import(JobCsvTool.CsvPath).Summary());
            changed = true;
        }
        else
        {
            RectTransform canvas = (RectTransform)UiFactory.FindRoot(scene, CanvasName).transform;
            if (so.FindProperty("resultPage").objectReferenceValue == null)
            {
                UpgradeResult(canvas, controller, so);
                changed = true;
            }
            PetalHud view = so.FindProperty("hud").objectReferenceValue as PetalHud;
            if (view != null && view.cockpit == null)
            {
                UpgradeHud(canvas, view, so);
                changed = true;
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[PetalSceneBuilder] 花吹雪走行のシーンに、足りない物を置きました。");
        }
        else Debug.Log("[PetalSceneBuilder] 花吹雪走行のシーンはそろっています（作り直しません）。");
        return changed;
    }

    static readonly Vector2 ToastSize = new Vector2(860f, 64f);   // 左上の枝の箱に重ならない幅

    /// <summary>走行中の画面：計器盤とミラー・左上の花びら・右上の時間と地図・操作説明。</summary>
    static void BuildHud(RectTransform hud, PetalHud view, SerializedObject so)
    {
        view.cockpit = DriveSceneBuilder.BuildCockpit(hud);
        BuildCount(hud, view);
        BuildTimeAndMap(hud, view, so);
        UiFactory.SetRef(so, "helpText", DriveSceneBuilder.BuildHelp(hud));
        EditorUtility.SetDirty(view);
    }

    /// <summary>計器盤の無い前の画面を直す：走行中の画面だけを作り直す（一時停止・結果はそのまま）。</summary>
    static void UpgradeHud(RectTransform canvas, PetalHud view, SerializedObject so)
    {
        RectTransform hud = (RectTransform)view.transform;
        foreach (string name in new[] { "CountPanel", "ChainPanel", "TimePanel", "NaviFrame", "SpeedPanel", "HelpText" })
        {
            Transform old = hud.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }
        BuildHud(hud, view, so);
        RectTransform toast = canvas.Find("Toast") as RectTransform;
        if (toast != null) toast.sizeDelta = ToastSize;
        Debug.Log("[PetalSceneBuilder] 走行中の画面を、計器盤・ミラー・咲いていく枝のある形に作り直しました。");
    }

    static void BuildCanvas(Scene scene, PetalScene controller, SerializedObject so)
    {
        RectTransform canvas = UiFactory.MakeCanvas(scene, CanvasName);
        RectTransform hud = UiFactory.Child("HUD", canvas);
        UiFactory.Stretch(hud);
        CanvasGroup group = hud.gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        UiFactory.SetRef(so, "hudGroup", group);
        PetalHud view = hud.gameObject.AddComponent<PetalHud>();
        UiFactory.SetRef(so, "hud", view);

        BuildHud(hud, view, so);

        // ---- お知らせ ----
        RectTransform toast = Box("Toast", canvas, Top, new Vector2(0f, -28f), ToastSize);
        UiFactory.SetRef(so, "toast", toast.gameObject);
        UiFactory.SetRef(so, "toastText", Fit(UiFactory.Label("ToastText", toast, "お知らせ", UiFactory.HeadSize, FontStyle.Bold, Color.white)));

        RectTransform pause = BuildPause(canvas, controller, so);
        RectTransform result = BuildResult(canvas, controller, so);
        toast.gameObject.SetActive(false);
        pause.gameObject.SetActive(false);
        result.gameObject.SetActive(false);
        Selection.activeGameObject = canvas.gameObject;
    }

    static readonly Color PlumFace = new Color(0.2f, 0.09f, 0.235f, 1f), PlumEdge = new Color(1f, 0.62f, 0.85f, 1f), PlumText = new Color(1f, 0.85f, 0.925f);

    /// <summary>紫の地に桜色の縁の箱（UiTheme に色を替えられないよう、UiKeep を付ける）。</summary>
    static RectTransform PlumBox(string name, RectTransform hud, Vector2 corner, Vector2 pos, Vector2 size)
    {
        RectTransform rt = Box(name, hud, corner, pos, size);
        rt.gameObject.AddComponent<UiKeep>();
        rt.GetComponent<UnityEngine.UI.Image>().color = PlumEdge;
        RectTransform face = UiFactory.Child("Face", rt);
        UiFactory.Stretch(face);
        face.offsetMin = new Vector2(2f, 2f);
        face.offsetMax = new Vector2(-2f, -2f);
        UiFactory.Fill(face, PlumFace, true);
        return rt;
    }

    static PetalBlossoms Blossoms(string name, RectTransform parent, bool branch, float x, float y, float w, float h)
    {
        RectTransform rt = UiFactory.Child(name, parent);
        Place(rt, x, y, w, h);
        PetalBlossoms b = rt.gameObject.AddComponent<PetalBlossoms>();
        b.raycastTarget = false;
        b.branch = branch;
        return b;
    }

    /// <summary>左上：咲いていく枝・舞わせた花びら・目標の 3 段階・注目度。</summary>
    static void BuildCount(RectTransform hud, PetalHud view)
    {
        RectTransform box = PlumBox("CountPanel", hud, TopLeft, new Vector2(28f, -28f), new Vector2(476f, 366f));
        view.branch = Blossoms("Branch", box, true, 4f, 8f, 468f, 118f);
        At(UiFactory.Label("Caption", box, "舞わせた花びら", 23, FontStyle.Bold, PlumText, TextAnchor.MiddleLeft), 24f, 132f, 300f, 32f);
        view.countText = At(UiFactory.Label("CountText", box, "0<size=30>枚</size>", 62, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft), 24f, 162f, 260f, 74f);
        view.goalText = At(UiFactory.Label("GoalText", box, "満開 まで 1,500枚", 21, FontStyle.Bold, Color.white, TextAnchor.LowerRight), 250f, 194f, 202f, 32f);
        const int n = PromoRules.MaxRank;
        view.rankFlowers = new PetalBlossoms[n];
        view.rankNames = new Text[n];
        view.rankGoals = new Text[n];
        for (int i = 0; i < n; i++)
        {
            float x = 24f + i * 146f;
            view.rankFlowers[i] = Blossoms("RankFlower" + (i + 1), box, false, x, 250f, 50f, 50f);
            view.rankNames[i] = At(UiFactory.Label("RankName" + (i + 1), box, PetalRules.Name(i + 1), 22, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft), x + 56f, 246f, 88f, 30f);
            view.rankGoals[i] = At(UiFactory.Label("RankGoal" + (i + 1), box, "", 20, FontStyle.Normal, PlumText, TextAnchor.MiddleLeft), x + 56f, 274f, 88f, 28f);
        }
        view.attentionText = At(UiFactory.Label("AttentionText", box, "注目度 ★☆☆　舞う花びら +8%", 21, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft), 24f, 320f, 428f, 34f);
    }

    /// <summary>右上：残り時間と、その下に地図と大鳥居までの距離。</summary>
    static void BuildTimeAndMap(RectTransform hud, PetalHud view, SerializedObject so)
    {
        RectTransform box = PlumBox("TimePanel", hud, TopRight, new Vector2(-28f, -28f), new Vector2(300f, 84f));
        At(UiFactory.Label("Caption", box, "残り時間", 23, FontStyle.Bold, PlumText, TextAnchor.MiddleLeft), 22f, 0f, 130f, 84f);
        view.timeText = At(UiFactory.Label("TimeText", box, "2:00", 48, FontStyle.Bold, Color.white, TextAnchor.MiddleRight), 130f, 0f, 148f, 84f);

        RectTransform frame = PlumBox("NaviFrame", hud, TopRight, new Vector2(-28f, -124f), new Vector2(300f, 344f));
        RectTransform map = UiFactory.Child("View", frame);
        Place(map, 8f, 8f, 284f, 284f);   // 地図の映像は正方形
        UnityEngine.UI.RawImage image = map.gameObject.AddComponent<UnityEngine.UI.RawImage>();
        image.raycastTarget = false;
        UiFactory.SetRef(so, "naviMap", image);
        view.goalDistanceText = At(UiFactory.Label("GoalDistanceText", frame, "大鳥居まで 1,000m", 24, FontStyle.Bold, Color.white), 8f, 296f, 284f, 42f);
    }

    static RectTransform BuildPause(RectTransform canvas, PetalScene controller, SerializedObject so)
    {
        RectTransform pause = Dim("PausePanel", canvas, 0.5f);
        RectTransform box = UiFactory.Panel("PauseBox", pause);
        UiFactory.Anchor(box, Center, Center, Center, Vector2.zero, new Vector2(600f, 470f));
        box.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().spacing = 14f;
        UiFactory.Para("HeaderText", box, "一時停止", UiFactory.TitleSize, Color.white, true);
        UnityEngine.UI.Button resume = UiFactory.Button("ResumeButton", box, "走行に戻る", 64f, 30);
        bool added;
        SettingsUiBuilder.MakeOpenButton(box, SettingsUiBuilder.EnsureIn(canvas, out added), 52f, 26);
        UnityEngine.UI.Button giveUp = UiFactory.Button("GiveUpButton", box, GiveUpLabel, 52f, 26);
        UnityEngine.UI.Button title = UiFactory.Button("TitleButton", box, "タイトルへ（この便は失敗になる）", 52f, 26);
        UnityEventTools.AddPersistentListener(resume.onClick, controller.Resume);
        UnityEventTools.AddPersistentListener(giveUp.onClick, controller.GiveUp);
        UnityEventTools.AddPersistentListener(title.onClick, controller.QuitToTitle);
        UiFactory.SetRef(so, "pausePanel", pause.gameObject);
        UiFactory.SetRef(so, "resumeButton", resume);
        Transform settings = canvas.Find(SettingsUiBuilder.PanelName);
        if (settings != null) settings.SetAsLastSibling();   // 一時停止の上に開く
        return pause;
    }

    /// <summary>結果：左に雑誌の誌面（撮った写真）、右に枚数と精算。</summary>
    static RectTransform BuildResult(RectTransform canvas, PetalScene controller, SerializedObject so)
    {
        RectTransform result = Dim("ResultPanel", canvas, 0.6f);
        UiFactory.SetRef(so, "resultPanel", result.gameObject);
        UiFactory.SetRef(so, "resultPage", BuildPage(result));

        RectTransform box = UiFactory.Panel("ResultBox", result);
        UiFactory.Anchor(box, Center, Center, Center, new Vector2(600f, 0f), new Vector2(560f, 1000f));
        box.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().spacing = 16f;
        UiFactory.SetRef(so, "resultTitleText", UiFactory.Para("TitleText", box, "見事な花吹雪！", UiFactory.TitleSize, Color.white, true));
        Text count = UiFactory.Para("CountText", box, "舞わせた花びら　<size=72><b>2,000</b></size>枚", 28, Color.white);
        count.alignment = TextAnchor.LowerLeft;
        UiFactory.SetRef(so, "resultCountText", count);
        UiFactory.SetRef(so, "resultLinesText", UiFactory.Para("LinesText", box, "大鳥居まで走り抜けた　1:30", 23, Color.white));
        UiFactory.Spacer(box);
        UiFactory.SetRef(so, "resultMoneyText", UiFactory.Para("MoneyText", box, "所持金　¥150,000", 21, UiFactory.SmallColor));
        UnityEngine.UI.Button back = UiFactory.Button("BackButton", box, "車庫へ戻る", 68f, 30);
        UnityEventTools.AddPersistentListener(back.onClick, controller.BackToGarage);
        UiFactory.SetRef(so, "resultBackButton", back);
        return result;
    }

    /// <summary>雑誌の誌面：誌名・大きな 1 枚・見出し・小さな写真 5 枚。</summary>
    static PetalPage BuildPage(RectTransform result)
    {
        Color ink = new Color(0.12f, 0.1f, 0.12f), gray = new Color(0.4f, 0.37f, 0.38f);
        RectTransform paper = UiFactory.Child("MagazinePage", result);
        UiFactory.Anchor(paper, Center, Center, Center, new Vector2(-290f, 0f), new Vector2(1180f, 1000f));
        UiFactory.Fill(paper, new Color(0.96f, 0.94f, 0.9f));
        PetalPage page = paper.gameObject.AddComponent<PetalPage>();

        At(UiFactory.Label("Masthead", paper, "月刊 デコトラ街道", 50, FontStyle.Bold, new Color(0.8f, 0.1f, 0.12f), TextAnchor.MiddleLeft), 30f, 16f, 700f, 70f);
        page.placementText = At(UiFactory.Label("PlacementText", paper, "巻頭特集", 34, FontStyle.Bold, ink, TextAnchor.MiddleRight), 750f, 16f, 400f, 70f);
        page.mainPhoto = Photo("MainPhoto", paper);
        Place(page.mainPhoto.rectTransform, 30f, 94f, 1120f, 630f);
        page.headlineText = At(UiFactory.Label("HeadlineText", paper, "花吹雪、街道を染める。", 36, FontStyle.Bold, ink, TextAnchor.MiddleLeft), 30f, 732f, 560f, 50f);
        page.captionText = At(UiFactory.Label("CaptionText", paper, "大鳥居　60km/h", 21, FontStyle.Normal, gray, TextAnchor.MiddleRight), 590f, 732f, 560f, 50f);

        const int count = 5;
        page.thumbs = new UnityEngine.UI.Button[count];
        page.thumbPhotos = new UnityEngine.UI.RawImage[count];
        page.thumbLabels = new Text[count];
        for (int i = 0; i < count; i++)
        {
            RectTransform frame = UiFactory.Child("Thumb" + (i + 1), paper);
            Place(frame, 30f + i * 227f, 796f, 212f, 124f);
            UnityEngine.UI.Image edge = UiFactory.Fill(frame, Color.white);
            edge.raycastTarget = true;
            UnityEngine.UI.Button b = frame.gameObject.AddComponent<UnityEngine.UI.Button>();
            b.targetGraphic = edge;
            UnityEngine.UI.ColorBlock cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = cb.selectedColor = cb.pressedColor = new Color(0.85f, 0.12f, 0.12f);
            cb.disabledColor = new Color(0.75f, 0.73f, 0.7f);
            b.colors = cb;
            page.thumbs[i] = b;
            page.thumbPhotos[i] = Photo("Photo", frame);
            RectTransform photo = page.thumbPhotos[i].rectTransform;
            UiFactory.Stretch(photo);
            photo.offsetMin = new Vector2(6f, 6f);
            photo.offsetMax = new Vector2(-6f, -6f);
            page.thumbLabels[i] = At(UiFactory.Label("Label" + (i + 1), paper, "写真 " + (i + 1), 20, FontStyle.Bold, ink), 30f + i * 227f, 924f, 212f, 28f);
        }
        At(UiFactory.Label("Hint", paper, "写真を選ぶと、大きく見られる", 18, FontStyle.Normal, gray), 30f, 956f, 1120f, 28f);
        return page;
    }

    static UnityEngine.UI.RawImage Photo(string name, Transform parent)
    {
        UnityEngine.UI.RawImage image = UiFactory.Child(name, parent).gameObject.AddComponent<UnityEngine.UI.RawImage>();
        image.raycastTarget = false;
        image.color = new Color(0.2f, 0.19f, 0.22f);
        return image;
    }

    /// <summary>写真の誌面が無い前の画面を直す：結果の画面だけを作り直し、断念の文字を雑誌の撮影に合わせる。</summary>
    static void UpgradeResult(RectTransform canvas, PetalScene controller, SerializedObject so)
    {
        Transform old = canvas.Find("ResultPanel");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        BuildResult(canvas, controller, so).gameObject.SetActive(false);
        Transform label = canvas.Find("PausePanel/PauseBox/GiveUpButton/Label");
        if (label != null) label.GetComponent<Text>().text = GiveUpLabel;
        Debug.Log("[PetalSceneBuilder] 結果の画面を、雑誌の誌面に作り直しました。");
    }
}
