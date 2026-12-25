// 宣伝走行（Drive_Promo）のシーンと UI を作る（エディタ専用）
using System.IO;
using DekotoraLegend;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Text = UnityEngine.UI.Text;

/// <summary>
/// 宣伝走行のシーンに、カメラ・明かり・空と、画面（見てもらえた人・残り時間・計器盤とミラー・一時停止・結果）を置く。
/// あるものは作り直さない（ブランドのカードの無い前の版の画面は、左上のカードと下の計器だけ替える。右上の時間と地図はそのまま）。画面を作り直したいときは PromoCanvas を消してから、もう一度実行する。
/// </summary>
public static class PromoSceneBuilder
{
    const string CanvasName = "PromoCanvas";
    internal static readonly Color NightSky = new Color(0.035f, 0.04f, 0.085f);
    internal static readonly Vector2 TopLeft = new Vector2(0f, 1f), TopRight = new Vector2(1f, 1f), Top = new Vector2(0.5f, 1f),
        Bottom = new Vector2(0.5f, 0f), Center = new Vector2(0.5f, 0.5f);

    [DekoTool(DekoToolKind.Scene, "宣伝走行", "シーンと UI を作る", 55,
        "Drive_Promo のシーンが無ければ作り、ブランドのカード・残り時間・計器盤などの UI を置いて保存する", Scene = "Drive_Promo")]
    public static void BuildFromMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[PromoSceneBuilder] 再生中は作れません。再生を止めてからもう一度実行してください。");
            return;
        }
        string path = GameSceneGenerator.PathOf(GameScenes.DrivePromo);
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
        if (!UiFactory.OpenSceneForEdit(GameScenes.DrivePromo, out scene)) return;
        if (Build(scene)) EditorSceneManager.SaveScene(scene);
        GameSceneGenerator.RegisterBuildScenes();
    }

    /// <summary>足りないものを置く。何か置いたら true。</summary>
    public static bool Build(Scene scene)
    {
        bool changed = false;
        PromoScene controller = UiFactory.FindOrCreateRoot<PromoScene>(scene, GameScenes.DrivePromo);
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
            ImportJobs();
            changed = true;
        }
        else
        {
            PromoHud view = so.FindProperty("hud").objectReferenceValue as PromoHud;
            if (view != null && view.card == null)
            {
                UpgradeHud(view, so);
                ImportJobs();
                changed = true;
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[PromoSceneBuilder] 宣伝走行のシーンに、足りない物を置きました。");
        }
        else Debug.Log("[PromoSceneBuilder] 宣伝走行のシーンはそろっています（作り直しません）。");
        return changed;
    }

    /// <summary>宣伝走行の列（kind・brand など）が読めるようになってから、依頼の CSV を取り込み直す。</summary>
    static void ImportJobs()
    {
        JobAssetGenerator.GenerateBrands();
        if (File.Exists(JobCsvTool.CsvPath)) Debug.Log("[PromoSceneBuilder] 依頼の CSV：" + JobCsvTool.Import(JobCsvTool.CsvPath).Summary());
    }

    /// <summary>前の版の画面を直す：左上のカードと、下の計器・操作説明だけを作り直す。右上の時間と地図・一時停止・結果には触らない。</summary>
    static void UpgradeHud(PromoHud view, SerializedObject so)
    {
        RectTransform hud = (RectTransform)view.transform;
        foreach (string name in new[] { "CountPanel", "SpeedPanel", "HelpText" })
        {
            Transform old = hud.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }
        view.cockpit = DriveSceneBuilder.BuildCockpit(hud);
        BuildCount(hud, view);
        UiFactory.SetRef(so, "helpText", DriveSceneBuilder.BuildHelp(hud));
        EditorUtility.SetDirty(view);
        Debug.Log("[PromoSceneBuilder] 左上をブランドのカードにし、計器盤とミラーを置きました（右上の時間と地図はそのまま）。");
    }

    static void BuildCanvas(Scene scene, PromoScene controller, SerializedObject so)
    {
        RectTransform canvas = UiFactory.MakeCanvas(scene, CanvasName);
        RectTransform hud = UiFactory.Child("HUD", canvas);
        UiFactory.Stretch(hud);
        CanvasGroup group = hud.gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        UiFactory.SetRef(so, "hudGroup", group);
        PromoHud view = hud.gameObject.AddComponent<PromoHud>();
        UiFactory.SetRef(so, "hud", view);

        view.cockpit = DriveSceneBuilder.BuildCockpit(hud);
        BuildCount(hud, view);
        BuildTimeAndMap(hud, view, so);
        UiFactory.SetRef(so, "helpText", DriveSceneBuilder.BuildHelp(hud));

        // ---- お知らせ ----
        RectTransform toast = Box("Toast", canvas, Top, new Vector2(0f, -28f), new Vector2(900f, 64f));
        UiFactory.SetRef(so, "toast", toast.gameObject);
        UiFactory.SetRef(so, "toastText", Fit(UiFactory.Label("ToastText", toast, "お知らせ", UiFactory.HeadSize, FontStyle.Bold, Color.white)));

        RectTransform pause = BuildPause(canvas, controller, so);
        RectTransform result = BuildResult(canvas, controller, so);
        toast.gameObject.SetActive(false);
        pause.gameObject.SetActive(false);
        result.gameObject.SetActive(false);
        Selection.activeGameObject = canvas.gameObject;
    }

    /// <summary>左上：ブランドのカード（ロゴ・名前・宣伝文句、見てもらえた人、目標の 3 段階、注目度）。色は再生時に依頼のブランドで決まる。</summary>
    static void BuildCount(RectTransform hud, PromoHud view)
    {
        const float edge = 3f, w = 460f, h = 336f;
        RectTransform box = UiFactory.Child("CountPanel", hud);
        UiFactory.Anchor(box, TopLeft, TopLeft, TopLeft, new Vector2(28f, -28f), new Vector2(w, h));
        box.gameObject.AddComponent<UiKeep>();   // ブランドの色を UiTheme に替えられないようにする
        PromoBrandCard card = box.gameObject.AddComponent<PromoBrandCard>();
        view.card = card;
        UnityEngine.UI.Image border = UiFactory.Fill(box, Color.white);
        RectTransform paper = UiFactory.Child("Paper", box);
        Place(paper, edge, edge, w - edge * 2f, h - edge * 2f);
        card.paper = UiFactory.Fill(paper, Color.white);

        // ---- ブランドの帯 ----
        RectTransform head = UiFactory.Child("Header", box);
        Place(head, edge, edge, w - edge * 2f, 84f);
        UnityEngine.UI.Image headFill = UiFactory.Fill(head, Color.white);
        card.logo = Icon("Logo", head, 0f);
        Place(card.logo.rectTransform, 14f, 11f, 62f, 62f);
        card.nameText = Shrink(At(UiFactory.Label("NameText", head, "", 30, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft), 90f, 6f, 352f, 42f), 18);
        card.sloganText = Shrink(At(UiFactory.Label("SloganText", head, "", 20, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft), 90f, 46f, 352f, 30f), 14);

        // ---- 人数と、次の目標 ----
        At(UiFactory.Label("Caption", box, "見てもらえた人", 21, FontStyle.Normal, PromoBrandCard.SubInk, TextAnchor.MiddleLeft), 25f, 94f, 220f, 30f);
        view.countText = At(UiFactory.Label("CountText", box, "0<size=30>人</size>", 72, FontStyle.Bold, PromoBrandCard.Ink, TextAnchor.MiddleLeft), 25f, 120f, 230f, 84f);
        view.goalText = At(UiFactory.Label("GoalText", box, "", 20, FontStyle.Normal, PromoBrandCard.SubInk, TextAnchor.MiddleRight), 255f, 124f, 182f, 74f);

        // ---- 目標の帯と、3 段階の印 ----
        RectTransform bar = UiFactory.Child("CountBar", box);
        Place(bar, 23f, 230f, 414f, 10f);
        UiFactory.Fill(bar, new Color(0.85f, 0.85f, 0.87f));
        RectTransform fill = UiFactory.Child("Fill", bar);
        UiFactory.AnchorOffsets(fill, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        view.countFill = fill;
        view.countFillImage = UiFactory.Fill(fill, Color.white);
        const int n = PromoRules.MaxRank;
        card.rankIcons = new BrandIcon[n];
        card.rankTexts = new Text[n];
        for (int i = 0; i < n; i++)
        {
            bool last = i == n - 1;   // いちばん上の段階は帯の右端なので、カードからはみ出さないよう内側へ寄せる
            Vector2 at = new Vector2((i + 1f) / n, 0.5f);
            BrandIcon icon = card.rankIcons[i] = Icon("RankIcon" + (i + 1), bar, 3f);
            UiFactory.Anchor(icon.rectTransform, at, at, Center, new Vector2(last ? -22f : 0f, 0f), new Vector2(48f, 48f));
            Text t = card.rankTexts[i] = UiFactory.Label("RankText" + (i + 1), bar, "", 20, FontStyle.Bold, PromoBrandCard.SubInk, last ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter);
            UiFactory.Anchor(t.rectTransform, at, at, new Vector2(last ? 1f : 0.5f, 0.5f), new Vector2(last ? 4f : 0f, -40f), new Vector2(120f, 28f));
        }
        view.attentionText = At(UiFactory.Label("AttentionText", box, "注目度 ★☆☆　約11m先から気づかれる", 20, FontStyle.Normal, PromoBrandCard.SubInk, TextAnchor.MiddleLeft), 25f, 294f, 414f, 32f);
        card.tinted = new UnityEngine.UI.Graphic[] { border, headFill, view.countFillImage };
        card.Begin(BrandCatalog.Of(null));   // シーンを開いたときの見た目（再生時に依頼のブランドに替わる）
    }

    static BrandIcon Icon(string name, RectTransform parent, float rim)
    {
        BrandIcon icon = UiFactory.Child(name, parent).gameObject.AddComponent<BrandIcon>();
        icon.raycastTarget = false;
        icon.rimWidth = rim;
        RectTransform logo = UiFactory.Child("LogoImage", icon.transform);
        UiFactory.AnchorOffsets(logo, new Vector2(0.18f, 0.18f), new Vector2(0.82f, 0.82f), Center, Vector2.zero, Vector2.zero);
        icon.logoImage = UiFactory.Fill(logo, Color.white);
        icon.logoImage.preserveAspect = true;
        icon.logoImage.enabled = false;
        return icon;
    }

    /// <summary>枠に入りきらない長い文字は、min の大きさまで縮める。</summary>
    static Text Shrink(Text t, int min)
    {
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = min;
        t.resizeTextMaxSize = t.fontSize;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        return t;
    }

    /// <summary>右上：残り時間と、その下に地図。</summary>
    static void BuildTimeAndMap(RectTransform hud, PromoHud view, SerializedObject so)
    {
        RectTransform box = Box("TimePanel", hud, TopRight, new Vector2(-28f, -28f), new Vector2(300f, 112f));
        At(UiFactory.Label("Caption", box, "残り時間", 24, FontStyle.Bold, UiFactory.SmallColor, TextAnchor.MiddleLeft), 22f, 12f, 160f, 30f);
        view.timeText = At(UiFactory.Label("TimeText", box, "2:00", 58, FontStyle.Bold, Color.white, TextAnchor.MiddleRight), 60f, 36f, 218f, 68f);

        RectTransform frame = Box("NaviFrame", hud, TopRight, new Vector2(-28f, -152f), new Vector2(300f, 300f));
        RectTransform map = UiFactory.Child("View", frame);
        UiFactory.Stretch(map);
        map.offsetMin = new Vector2(8f, 8f);
        map.offsetMax = new Vector2(-8f, -8f);
        UnityEngine.UI.RawImage image = map.gameObject.AddComponent<UnityEngine.UI.RawImage>();
        image.raycastTarget = false;
        UiFactory.SetRef(so, "naviMap", image);
    }

    static RectTransform BuildPause(RectTransform canvas, PromoScene controller, SerializedObject so)
    {
        RectTransform pause = Dim("PausePanel", canvas, 0.5f);
        RectTransform box = UiFactory.Panel("PauseBox", pause);
        UiFactory.Anchor(box, Center, Center, Center, Vector2.zero, new Vector2(600f, 470f));
        box.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().spacing = 14f;
        UiFactory.Para("HeaderText", box, "一時停止", UiFactory.TitleSize, Color.white, true);
        UnityEngine.UI.Button resume = UiFactory.Button("ResumeButton", box, "走行に戻る", 64f, 30);
        bool added;
        SettingsUiBuilder.MakeOpenButton(box, SettingsUiBuilder.EnsureIn(canvas, out added), 52f, 26);
        UnityEngine.UI.Button giveUp = UiFactory.Button("GiveUpButton", box, "宣伝走行を断念する（違約金）", 52f, 26);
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

    static RectTransform BuildResult(RectTransform canvas, PromoScene controller, SerializedObject so)
    {
        RectTransform result = Dim("ResultPanel", canvas, 0.35f);
        RectTransform box = UiFactory.Panel("ResultBox", result);
        UiFactory.Anchor(box, Center, Center, Center, Vector2.zero, new Vector2(860f, 720f));
        box.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().spacing = 16f;
        UiFactory.SetRef(so, "resultTitleText", UiFactory.Para("TitleText", box, "大盛況！", UiFactory.TitleSize, Color.white, true));
        Text count = UiFactory.Para("CountText", box, "見てもらえた人　<size=72><b>320</b></size>人", 30, Color.white);
        count.alignment = TextAnchor.LowerLeft;
        UiFactory.SetRef(so, "resultCountText", count);
        UiFactory.SetRef(so, "resultLinesText", UiFactory.Para("LinesText", box, "沿道の人　310人　／　周りの車　10台", 26, Color.white));
        UiFactory.Spacer(box);
        UiFactory.SetRef(so, "resultMoneyText", UiFactory.Para("MoneyText", box, "所持金　¥150,000", 24, UiFactory.SmallColor));
        UnityEngine.UI.Button back = UiFactory.Button("BackButton", box, "車庫へ戻る", 68f, 30);
        UnityEventTools.AddPersistentListener(back.onClick, controller.BackToGarage);
        UiFactory.SetRef(so, "resultBackButton", back);
        UiFactory.SetRef(so, "resultPanel", result.gameObject);
        return result;
    }

    // =====================================================================
    // 置き方
    // =====================================================================
    /// <summary>画面いっぱいの暗い幕（後ろを押せないようにする）。</summary>
    internal static RectTransform Dim(string name, Transform parent, float alpha)
    {
        RectTransform rt = UiFactory.Child(name, parent);
        UiFactory.Stretch(rt);
        UiFactory.Fill(rt, new Color(0f, 0f, 0f, alpha)).raycastTarget = true;
        return rt;
    }

    /// <summary>角（corner）に付ける半透明の箱。</summary>
    internal static RectTransform Box(string name, Transform parent, Vector2 corner, Vector2 pos, Vector2 size)
    {
        RectTransform rt = UiFactory.Child(name, parent);
        UiFactory.Anchor(rt, corner, corner, corner, pos, size);
        UiFactory.Fill(rt, UiFactory.PanelColor, true);
        return rt;
    }

    /// <summary>親の左上から（x, y）に置く。</summary>
    internal static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        UiFactory.Anchor(rt, TopLeft, TopLeft, TopLeft, new Vector2(x, -y), new Vector2(w, h));
    }

    internal static Text At(Text t, float x, float y, float w, float h)
    {
        Place(t.rectTransform, x, y, w, h);
        return t;
    }

    internal static Text Fit(Text t)
    {
        UiFactory.Stretch(t.rectTransform);
        return t;
    }
}
