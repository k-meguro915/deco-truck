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
/// 宣伝走行のシーンに、カメラ・明かり・空と、画面（見てもらえた人・残り時間・速さの目安・一時停止・結果）を置く。
/// あるものは作り直さない。画面を作り直したいときは PromoCanvas を消してから、もう一度実行する。
/// </summary>
public static class PromoSceneBuilder
{
    const string CanvasName = "PromoCanvas";
    internal static readonly Color NightSky = new Color(0.035f, 0.04f, 0.085f);
    internal static readonly Vector2 TopLeft = new Vector2(0f, 1f), TopRight = new Vector2(1f, 1f), Top = new Vector2(0.5f, 1f),
        Bottom = new Vector2(0.5f, 0f), Center = new Vector2(0.5f, 0.5f);

    [DekoTool(DekoToolKind.Scene, "宣伝走行", "シーンと UI を作る", 55,
        "Drive_Promo のシーンが無ければ作り、人数・残り時間・速さの目安などの UI を置いて保存する", Scene = "Drive_Promo")]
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
            // 宣伝走行の列（kind など）が読めるようになってから、依頼の CSV を取り込み直す
            if (File.Exists(JobCsvTool.CsvPath)) Debug.Log("[PromoSceneBuilder] 依頼の CSV：" + JobCsvTool.Import(JobCsvTool.CsvPath).Summary());
            changed = true;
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

        BuildCount(hud, view);
        BuildTimeAndMap(hud, view, so);
        BuildSpeed(hud, view);

        // ---- 操作説明（右下）----
        Text help = UiFactory.Label("HelpText", hud, "", UiFactory.SmallSize, FontStyle.Normal, UiFactory.SmallColor, TextAnchor.LowerRight);
        UiFactory.Anchor(help.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 200f), new Vector2(700f, 130f));
        UiFactory.SetRef(so, "helpText", help);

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

    /// <summary>左上：見てもらえた人・目標までの帯・注目度。</summary>
    static void BuildCount(RectTransform hud, PromoHud view)
    {
        RectTransform box = Box("CountPanel", hud, TopLeft, new Vector2(28f, -28f), new Vector2(440f, 218f));
        At(UiFactory.Label("Caption", box, "見てもらえた人", 24, FontStyle.Bold, UiFactory.SmallColor, TextAnchor.MiddleLeft), 24f, 14f, 390f, 32f);
        view.countText = At(UiFactory.Label("CountText", box, "0<size=30>人</size>", 72, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft), 24f, 46f, 200f, 78f);
        view.goalText = At(UiFactory.Label("GoalText", box, "上々 まで 150人", 24, FontStyle.Bold, Color.white, TextAnchor.LowerRight), 190f, 84f, 226f, 34f);
        RectTransform bar = UiFactory.Child("CountBar", box);
        Place(bar, 24f, 134f, 392f, 18f);
        UiFactory.Fill(bar, new Color(1f, 1f, 1f, 0.15f), true);
        RectTransform fill = UiFactory.Child("Fill", bar);
        UiFactory.AnchorOffsets(fill, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        view.countFill = fill;
        view.countFillImage = UiFactory.Fill(fill, new Color(1f, 0.7f, 0.28f));
        view.attentionText = At(UiFactory.Label("AttentionText", box, "注目度 ★☆☆　約11m先から気づかれる", 21, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft), 24f, 166f, 392f, 34f);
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

    /// <summary>下の中央：速さと、速さの目安の帯（色分けは PromoRules の速さと同じ）。</summary>
    static void BuildSpeed(RectTransform hud, PromoHud view)
    {
        RectTransform box = Box("SpeedPanel", hud, Bottom, new Vector2(0f, 28f), new Vector2(760f, 150f));
        view.speedText = At(UiFactory.Label("SpeedText", box, "0<size=22> km/h</size>", 50, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft), 28f, 12f, 230f, 58f);
        view.speedHintText = At(UiFactory.Label("HintText", box, "しっかり見てもらえる", 24, FontStyle.Bold, Color.white, TextAnchor.MiddleRight), 260f, 12f, 472f, 58f);

        RectTransform bar = UiFactory.Child("SpeedBar", box);
        Place(bar, 28f, 82f, 704f, 22f);
        Band(bar, "Slow", 0f, PromoRules.SlowKmh, new Color(0.3f, 0.5f, 0.7f));
        Band(bar, "Good", PromoRules.SlowKmh, PromoRules.GoodKmh, new Color(0.25f, 0.8f, 0.42f));
        Band(bar, "Fast", PromoRules.GoodKmh, PromoRules.FastKmh, new Color(0.88f, 0.7f, 0.2f));
        Band(bar, "TooFast", PromoRules.FastKmh, PromoRules.BarMaxKmh, new Color(0.75f, 0.22f, 0.18f));
        foreach (float kmh in new[] { PromoRules.SlowKmh, PromoRules.GoodKmh, PromoRules.FastKmh })
        {
            Text t = UiFactory.Label("Mark" + kmh.ToString("F0"), bar, kmh.ToString("F0"), 19, FontStyle.Normal, UiFactory.SmallColor);
            float x = kmh / PromoRules.BarMaxKmh;
            UiFactory.Anchor(t.rectTransform, new Vector2(x, 0f), new Vector2(x, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(60f, 24f));
        }
        RectTransform marker = UiFactory.Child("Marker", bar);
        UiFactory.Anchor(marker, Vector2.zero, new Vector2(0f, 1f), Center, Vector2.zero, new Vector2(8f, 18f));
        UiFactory.Fill(marker, Color.white, true);
        view.speedMarker = marker;
    }

    static void Band(RectTransform bar, string name, float from, float to, Color c)
    {
        RectTransform rt = UiFactory.Child(name, bar);
        UiFactory.AnchorOffsets(rt, new Vector2(from / PromoRules.BarMaxKmh, 0f), new Vector2(to / PromoRules.BarMaxKmh, 1f), Center, Vector2.zero, new Vector2(-2f, 0f));
        UiFactory.Fill(rt, c);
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
