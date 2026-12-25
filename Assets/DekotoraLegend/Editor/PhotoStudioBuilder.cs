// 撮影スタジオの画面のプレハブ（Resources/UI/PhotoStudio）を作る（エディタ専用）
// ・どのシーンからも同じプレハブを使う（PhotoStudio.Open が読み込んで出すので、シーンに置かなくてよい）
// ・プレハブが無いときは、エディタを開いたときに自動で作る
// ・「シーンツール → 共通の画面 → 撮影スタジオを作る」でも作れる（すでにあれば作り直さない。作り直すときは消してから）
// ・作ったあとはプレハブを開いて、位置・色・文字を自由に直してよい。EffectRowTemplate と MomentTemplate は、開いたときに写して並べるひな形
using DekotoraLegend;
using UnityEditor;
using UnityEngine;
using static PromoSceneBuilder;
using Text = UnityEngine.UI.Text;
using Button = UnityEngine.UI.Button;
using LayoutElement = UnityEngine.UI.LayoutElement;

[InitializeOnLoad]
public static class PhotoStudioBuilder
{
    const string Folder = "Assets/DekotoraLegend/Resources/UI";
    const string PrefabPath = Folder + "/PhotoStudio.prefab";
    const float LookWidth = 440f, TimeWidth = 1390f;
    static readonly Vector2 TopLeft = new Vector2(0f, 1f), TopRight = new Vector2(1f, 1f), Top = new Vector2(0.5f, 1f), BottomLeft = Vector2.zero;
    static readonly Color Soft = new Color(0.82f, 0.84f, 0.92f);

    static PhotoStudioBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) EnsurePrefab();
        };
    }

    [DekoTool(DekoToolKind.Scene, "共通の画面", "撮影スタジオを作る", 72, "撮影スタジオの画面のプレハブを作る（あれば作り直さない）")]
    public static void BuildFromMenu()
    {
        if (!EnsurePrefab()) Debug.Log("[PhotoStudioBuilder] " + PrefabPath + " はもうあります（作り直しません。作り直すときは消してから実行）。");
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
    }

    /// <summary>プレハブが無ければ作る。作ったら true（本番のシーンを作るときの一括用）。</summary>
    public static bool EnsurePrefab()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) return false;
        Build();
        return true;
    }

    static void Build()
    {
        UiFactory.EnsureFolder(Folder);
        // ---- Canvas（シーンの画面より手前、ノベル画面（900）・ロード画面（1000）より奥）----
        GameObject go = new GameObject("PhotoStudio", typeof(RectTransform), typeof(Canvas),
            typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster), typeof(CanvasGroup));
        go.layer = LayerMask.NameToLayer("UI");
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        UnityEngine.UI.CanvasScaler scaler = go.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform root = (RectTransform)go.transform;
        PhotoStudioView view = go.AddComponent<PhotoStudioView>();
        view.group = go.GetComponent<CanvasGroup>();
        view.maskA = Mask("FrameMaskA", root);
        view.maskB = Mask("FrameMaskB", root);
        BuildLook(root, view);
        BuildTime(root, view);
        BuildSaved(root, view);
        BuildMessage(root, view);

        PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        Object.DestroyImmediate(go);
        Debug.Log("[PhotoStudioBuilder] 撮影スタジオの画面を " + PrefabPath + " に作りました。");
    }

    // =====================================================================
    // 右：演出の調整と、保存・その後（行が増えると、下へ伸びる）
    // =====================================================================
    static void BuildLook(RectTransform root, PhotoStudioView view)
    {
        RectTransform box = Panel("LookPanel", root, TopRight, new Vector2(-28f, -28f), LookWidth, 4f);

        RectTransform head = Line("Header", box, 46f, 10f);
        Text title = UiFactory.Label("HeaderText", head, "演出の調整", 30, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
        Cell(title, 1f, 0f);
        view.reset = Cell(UiFactory.Button("ResetButton", head, "元に戻す", 40f, 20), 0f, 130f);

        view.effectTemplate = Row("EffectRowTemplate", box, "演出の量", 0f, 2f, 1f);
        view.effectTemplate.root.SetActive(false);
        PhotoStudioView.Spec[] specs = PhotoStudioView.Specs;
        view.rows = new PhotoStudioView.Row[specs.Length];
        for (int i = 0; i < specs.Length; i++)
            view.rows[i] = Row((StudioValue)i + "Row", box, specs[i].name, specs[i].min, specs[i].max, specs[i].start);

        UiFactory.Spacer(box, 2f);
        RectTransform a = Line("LightLine", box, 48f, 10f);
        view.lights = Cell(UiFactory.Button("LightsButton", a, "電飾：流れる", 48f, 21), 1f, 0f);
        view.lightsText = LabelOf(view.lights);
        view.daytime = Cell(UiFactory.Button("DaytimeButton", a, "時間帯：夜", 48f, 21), 1f, 0f);
        view.daytimeText = LabelOf(view.daytime);
        UiFactory.Spacer(box, 2f);
        view.frame = UiFactory.Button("FrameButton", box, "写真の形：画面のまま", 48f, 21);
        view.frameText = LabelOf(view.frame);
        UiFactory.Spacer(box, 10f);
        view.save = UiFactory.Button("SaveButton", box, "この 1 枚を保存する", 72f, 28);
        UiFactory.Spacer(box, 2f);
        RectTransform b = Line("EndLine", box, 48f, 10f);
        view.retry = Cell(UiFactory.Button("RetryButton", b, "もう一度走る", 48f, 21), 1f, 0f);
        view.retryText = LabelOf(view.retry);
        view.leave = Cell(UiFactory.Button("LeaveButton", b, "終わる", 48f, 21), 1f, 0f);
        view.leaveText = LabelOf(view.leave);
    }

    /// <summary>名前・値・スライダーの 1 行。</summary>
    static PhotoStudioView.Row Row(string name, RectTransform box, string label, float min, float max, float start)
    {
        const float inner = LookWidth - 44f;
        RectTransform rt = UiFactory.Child(name, box);
        UiFactory.Height(rt, 62f);
        Text text = At(UiFactory.Label("Name", rt, label, 22, FontStyle.Normal, Color.white, TextAnchor.MiddleLeft), 0f, 0f, 260f, 30f);
        Text value = At(UiFactory.Label("Value", rt, "", 22, FontStyle.Bold, Color.white, TextAnchor.MiddleRight), inner - 120f, 0f, 120f, 30f);
        UnityEngine.UI.Slider s = UiFactory.Slider("Slider", rt, 30f);
        Place((RectTransform)s.transform, 0f, 30f, inner, 30f);
        s.minValue = min;
        s.maxValue = max;
        s.value = start;
        s.gameObject.AddComponent<SliderStep>().step = (max - min) / 40f;
        return new PhotoStudioView.Row { root = rt.gameObject, label = text, slider = s, value = value };
    }

    // =====================================================================
    // 下：時間・おすすめの瞬間・カメラの角度
    // =====================================================================
    static void BuildTime(RectTransform root, PhotoStudioView view)
    {
        const float caption = 148f;
        RectTransform box = Panel("TimePanel", root, BottomLeft, new Vector2(28f, 28f), TimeWidth, 8f);

        RectTransform t = Line("TimeLine", box, 48f, 12f);
        view.play = Cell(UiFactory.Button("PlayButton", t, "再生", 48f, 22), 0f, caption - 12f);
        view.playText = LabelOf(view.play);
        view.back = Cell(UiFactory.Button("BackStepButton", t, "少し前", 48f, 20), 0f, 104f);
        view.time = Cell(UiFactory.Slider("TimeSlider", t, 40f), 1f, 0f);
        view.time.gameObject.AddComponent<SliderStep>().step = 0.5f;     // 秒
        view.forward = Cell(UiFactory.Button("ForwardStepButton", t, "少し後", 48f, 20), 0f, 104f);
        view.timeText = Cell(UiFactory.Label("TimeText", t, "0:00 / 0:00", 24, FontStyle.Bold, Color.white, TextAnchor.MiddleRight), 0f, 156f);

        RectTransform m = Line("MomentLine", box, 48f, 10f);
        view.momentRow = m.gameObject;
        Cell(UiFactory.Label("Caption", m, "おすすめの瞬間", 20, FontStyle.Bold, Soft, TextAnchor.MiddleLeft), 0f, caption);
        view.momentTemplate = Cell(UiFactory.Button("MomentTemplate", m, "場所の名前", 48f, 21), 1f, 0f);
        view.momentTemplate.gameObject.SetActive(false);

        RectTransform a = Line("AngleLine", box, 48f, 10f);
        Cell(UiFactory.Label("Caption", a, "カメラの角度", 20, FontStyle.Bold, Soft, TextAnchor.MiddleLeft), 0f, caption);
        view.angles = new Button[PhotoRig.AngleNames.Length];
        for (int i = 0; i < view.angles.Length; i++)
            view.angles[i] = Cell(UiFactory.Button("Angle" + (i + 1), a, PhotoRig.AngleNames[i], 48f, 21), 1f, 0f);

        UiFactory.Height(UiFactory.Label("HelpText", box, "左ドラッグ・右スティック：回す　　右ドラッグ：ずらす　　ホイール・L / R：寄る・離れる　　Tab・上のボタン：画面を隠す",
            20, FontStyle.Normal, Soft, TextAnchor.MiddleLeft), 28f);
    }

    // =====================================================================
    // 左上：保存した写真　／　上：お知らせ　／　切り取る枠
    // =====================================================================
    static void BuildSaved(RectTransform root, PhotoStudioView view)
    {
        RectTransform box = Box("SavedBox", root, TopLeft, new Vector2(28f, -28f), new Vector2(340f, 252f));
        view.savedBox = box.gameObject;
        RectTransform area = UiFactory.Child("PhotoArea", box);
        Place(area, 12f, 12f, 316f, 190f);
        RectTransform photo = UiFactory.Child("Photo", area);
        view.savedPhoto = photo.gameObject.AddComponent<UnityEngine.UI.RawImage>();
        view.savedPhoto.raycastTarget = false;
        view.savedFitter = photo.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
        view.savedFitter.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent;
        view.savedFitter.aspectRatio = 16f / 9f;
        view.savedText = At(UiFactory.Label("SavedText", box, "保存した", 20, FontStyle.Bold, Color.white), 12f, 208f, 316f, 34f);
        box.gameObject.SetActive(false);
    }

    static void BuildMessage(RectTransform root, PhotoStudioView view)
    {
        RectTransform box = Box("MessageBox", root, Top, new Vector2(0f, -28f), new Vector2(860f, 64f));
        view.messageBox = box.gameObject;
        view.messageText = Fit(UiFactory.Label("MessageText", box, "お知らせ", UiFactory.HeadSize, FontStyle.Bold, Color.white));
        box.gameObject.SetActive(false);
    }

    static RectTransform Mask(string name, RectTransform root)
    {
        RectTransform rt = UiFactory.Child(name, root);
        rt.gameObject.AddComponent<UiKeep>();
        UiFactory.Fill(rt, new Color(0f, 0f, 0f, 0.6f)).raycastTarget = false;
        rt.gameObject.SetActive(false);
        return rt;
    }

    // =====================================================================
    // 小さい道具
    // =====================================================================
    /// <summary>角に付ける箱。中身を縦に並べ、高さは中身に合わせる。</summary>
    static RectTransform Panel(string name, RectTransform root, Vector2 corner, Vector2 pos, float width, float spacing)
    {
        RectTransform box = Box(name, root, corner, pos, new Vector2(width, 100f));
        box.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;      // 枠の上のドラッグで、カメラが動かないように
        UiFactory.Vertical(box, spacing, new RectOffset(22, 22, 14, 18));
        box.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>().verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
        return box;
    }

    /// <summary>中身を横に並べる 1 行。</summary>
    static RectTransform Line(string name, RectTransform box, float height, float spacing)
    {
        RectTransform rt = UiFactory.Child(name, box);
        UiFactory.Height(rt, height);
        UnityEngine.UI.HorizontalLayoutGroup h = rt.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        return rt;
    }

    /// <summary>横に並べる物の幅：share が 0 なら width、1 なら残りを等分。</summary>
    static T Cell<T>(T c, float share, float width) where T : Component
    {
        LayoutElement le = c.GetComponent<LayoutElement>();
        if (le == null) le = UiFactory.Height(c, 40f);
        le.minWidth = le.preferredWidth = width;
        le.flexibleWidth = share;
        return c;
    }

    static Text LabelOf(Button b) { return b.transform.Find("Label").GetComponent<Text>(); }
}
