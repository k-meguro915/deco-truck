// ノベルの画面のプレハブ（Resources/UI/NovelScreen）を作る（エディタ専用）
// ・プレハブが無いときは、エディタを開いたときに自動で作る
// ・「シーンツール → 共通の画面 → ノベル画面を作る」でも作れる（すでにあれば作り直さない）
// ・作ったあとはプレハブを開いて、ウィンドウの位置・色・文字の大きさ・文字送りの速さを自由に直してよい
using DekotoraLegend;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class NovelScreenBuilder
{
    const string Folder = "Assets/DekotoraLegend/Resources/UI";
    static string PrefabPath { get { return Folder + "/NovelScreen.prefab"; } }

    static NovelScreenBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) Build();
        };
    }

    [DekoTool(DekoToolKind.Scene, "共通の画面", "ノベル画面を作る", 71, "ノベル画面のプレハブを作る（あれば作り直さない）")]
    public static void BuildFromMenu()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null)
        {
            Debug.Log("[NovelScreenBuilder] " + PrefabPath + " はもうあります（作り直しません。作り直すときは消してから実行）。");
            Selection.activeObject = existing;
            EditorGUIUtility.PingObject(existing);
            return;
        }
        Selection.activeObject = Build();
    }

    /// <summary>プレハブが無ければ作る。作ったら true（本番のシーンを作るときの一括用）。</summary>
    public static bool EnsurePrefab()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) return false;
        Build();
        return true;
    }

    static GameObject Build()
    {
        UiFactory.EnsureFolder(Folder);

        // ---- Canvas（ゲームの画面より手前、ロード画面（1000）より奥）----
        GameObject root = new GameObject("NovelScreen", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        root.layer = LayerMask.NameToLayer("UI");
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        CanvasGroup group = root.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        RectTransform rt = (RectTransform)root.transform;

        // ---- 後ろの画面を押せないようにする幕（背景が無いときは少し暗くする）----
        RectTransform dimRt = UiFactory.Child("Dim", rt);
        UiFactory.Stretch(dimRt);
        Image dim = UiFactory.Fill(dimRt, new Color(0f, 0f, 0f, 0.35f));
        dim.raycastTarget = true;

        // ---- 背景（2枚を重ねてクロスフェード）----
        RawImage back = Layer("BackgroundBack", rt);
        RawImage front = Layer("BackgroundFront", rt);

        // ---- 立ち絵（下を揃えて中央に。横幅は絵の縦横比に合わせる）----
        RectTransform portraitRt = UiFactory.Child("Portrait", rt);
        UiFactory.AnchorOffsets(portraitRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.92f), new Vector2(0.5f, 0f), Vector2.zero, Vector2.zero);
        RawImage portrait = portraitRt.gameObject.AddComponent<RawImage>();
        portrait.raycastTarget = false;
        portrait.enabled = false;
        AspectRatioFitter fitter = portraitRt.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
        fitter.aspectRatio = 0.6f;

        // ---- メッセージウィンドウ（下）----
        RectTransform window = UiFactory.Child("Window", rt);
        UiFactory.AnchorOffsets(window, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(160f, 40f), new Vector2(-160f, 330f));
        UiFactory.Fill(window, new Color(0.02f, 0.02f, 0.05f, 0.86f), true);
        RectTransform lineTop = UiFactory.Child("AccentLine", window);
        UiFactory.Anchor(lineTop, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 4f));
        UiFactory.Fill(lineTop, UiFactory.Accent);

        Text body = UiFactory.Label("BodyText", window, "", 38, FontStyle.Normal, Color.white, TextAnchor.UpperLeft);
        UiFactory.AnchorOffsets(body.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(56f, 40f), new Vector2(-56f, -46f));
        body.horizontalOverflow = HorizontalWrapMode.Wrap;
        body.lineSpacing = 1.15f;
        Shadow bodyShadow = body.gameObject.AddComponent<Shadow>();
        bodyShadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        bodyShadow.effectDistance = new Vector2(2f, -2f);

        // 次へ進める印（右下で点滅）
        Text next = UiFactory.Label("NextMark", window, "▼", 30, FontStyle.Normal, UiFactory.Accent, TextAnchor.LowerRight);
        UiFactory.Anchor(next.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-36f, 22f), new Vector2(60f, 40f));
        next.enabled = false;

        // 名前札（ウィンドウの左上に重ねる）
        RectTransform plate = UiFactory.Child("NamePlate", window);
        UiFactory.Anchor(plate, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(40f, -16f), new Vector2(420f, 68f));
        UiFactory.Fill(plate, UiFactory.Accent, true);
        Text nameText = UiFactory.Label("NameText", plate, "", 36, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        UiFactory.Stretch(nameText.rectTransform);
        plate.gameObject.SetActive(false);

        // ---- 部品をつなぐ ----
        NovelScreen screen = root.AddComponent<NovelScreen>();
        SerializedObject so = new SerializedObject(screen);
        UiFactory.SetRef(so, "group", group);
        UiFactory.SetRef(so, "dim", dim);
        UiFactory.SetRef(so, "backLayer", back);
        UiFactory.SetRef(so, "frontLayer", front);
        UiFactory.SetRef(so, "portrait", portrait);
        UiFactory.SetRef(so, "portraitFitter", fitter);
        UiFactory.SetRef(so, "namePlate", plate.gameObject);
        UiFactory.SetRef(so, "nameText", nameText);
        UiFactory.SetRef(so, "bodyText", body);
        UiFactory.SetRef(so, "nextMark", next);
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        Debug.Log("[NovelScreenBuilder] ノベルの画面を " + PrefabPath + " に作りました。");
        return saved;
    }

    static RawImage Layer(string name, RectTransform parent)
    {
        RectTransform r = UiFactory.Child(name, parent);
        UiFactory.Stretch(r);
        RawImage img = r.gameObject.AddComponent<RawImage>();
        img.raycastTarget = false;
        img.color = new Color(1f, 1f, 1f, 0f);
        img.enabled = false;
        return img;
    }
}
