// ロード画面のプレハブ（Resources/UI/LoadingScreen）を作る（エディタ専用）
// ・プレハブが無いときは、エディタを開いたときに自動で作る
// ・「シーンツール → 共通の画面 → ロード画面を作る」でも作れる（すでにあれば作り直さない）
// ・作ったあとはプレハブを開いて、位置・色・文字・ヒントを自由に直してよい
using DekotoraLegend;
using UnityEditor;
using UnityEngine;
using Text = UnityEngine.UI.Text;

[InitializeOnLoad]
public static class LoadingScreenBuilder
{
    const string Folder = "Assets/DekotoraLegend/Resources/UI";
    static string PrefabPath { get { return Folder + "/LoadingScreen.prefab"; } }

    static LoadingScreenBuilder()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null) Build();
        };
    }

    [DekoTool(DekoToolKind.Scene, "共通の画面", "ロード画面を作る", 70, "ロード画面のプレハブを作る（あれば作り直さない）")]
    public static void BuildFromMenu()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null)
        {
            Debug.Log("[LoadingScreenBuilder] " + PrefabPath + " はもうあります（作り直しません）。");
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

        // ---- Canvas（どのシーンの画面よりも手前に出す）----
        GameObject root = new GameObject("LoadingScreen", typeof(RectTransform), typeof(Canvas),
            typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster), typeof(CanvasGroup));
        root.layer = LayerMask.NameToLayer("UI");
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        UnityEngine.UI.CanvasScaler scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        CanvasGroup group = root.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        RectTransform rt = (RectTransform)root.transform;

        // ---- 背景と飾りの帯 ----
        RectTransform bg = UiFactory.Child("Background", rt);
        UiFactory.Stretch(bg);
        UiFactory.Fill(bg, UiFactory.Back).raycastTarget = true;   // 後ろの画面を押せないようにする
        RectTransform lineTop = UiFactory.Child("AccentLineTop", rt);
        UiFactory.Anchor(lineTop, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(0f, 6f));
        UiFactory.Fill(lineTop, UiFactory.Accent);

        // ---- ヒント（中央）----
        RectTransform tipBox = UiFactory.Panel("TipPanel", rt);
        UiFactory.Anchor(tipBox, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(1200f, 220f));
        tipBox.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().padding = new RectOffset(40, 40, 28, 28);
        UiFactory.Para("TipHeader", tipBox, "ヒント", UiFactory.HeadSize, UiFactory.Accent, true);
        Text tip = UiFactory.Para("TipText", tipBox, "派手に飾るほど人気は上がるが、重くなって曲がりにくくなる。", UiFactory.BodySize, Color.white);

        // ---- 行き先の見出し（左下）----
        Text heading = UiFactory.Label("HeadingText", rt, "町へ出発", 64, FontStyle.Bold, Color.white, TextAnchor.LowerLeft);
        UiFactory.Anchor(heading.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(160f, 150f), new Vector2(1200f, 90f));
        UnityEngine.UI.Shadow shadow = heading.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        shadow.effectColor = new Color(UiFactory.Accent.r, UiFactory.Accent.g, UiFactory.Accent.b, 0.85f);
        shadow.effectDistance = new Vector2(4f, -4f);

        // ---- 回る飾り（右下）----
        RectTransform spinner = UiFactory.Child("Spinner", rt);
        UiFactory.Anchor(spinner, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-184f, 190f), new Vector2(40f, 40f));
        spinner.localRotation = Quaternion.Euler(0f, 0f, 45f);
        UiFactory.Fill(spinner, UiFactory.Accent, true);

        // ---- 進み具合のバー（下）----
        RectTransform bar = UiFactory.Child("ProgressBar", rt);
        UiFactory.AnchorOffsets(bar, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(160f, 120f), new Vector2(-160f, 132f));
        UiFactory.Fill(bar, new Color(1f, 1f, 1f, 0.15f));
        RectTransform fill = UiFactory.Child("Fill", bar);
        UiFactory.AnchorOffsets(fill, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        UiFactory.Fill(fill, UiFactory.Accent);

        Text loading = UiFactory.Label("LoadingText", rt, "読み込み中", UiFactory.SmallSize, FontStyle.Normal, UiFactory.SmallColor, TextAnchor.UpperLeft);
        UiFactory.Anchor(loading.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(160f, 108f), new Vector2(400f, 34f));
        Text percent = UiFactory.Label("PercentText", rt, "0%", UiFactory.SmallSize, FontStyle.Normal, UiFactory.SmallColor, TextAnchor.UpperRight);
        UiFactory.Anchor(percent.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-160f, 108f), new Vector2(200f, 34f));

        // ---- 部品をつなぐ ----
        LoadingScreen screen = root.AddComponent<LoadingScreen>();
        SerializedObject so = new SerializedObject(screen);
        UiFactory.SetRef(so, "group", group);
        UiFactory.SetRef(so, "headingText", heading);
        UiFactory.SetRef(so, "tipText", tip);
        UiFactory.SetRef(so, "loadingText", loading);
        UiFactory.SetRef(so, "percentText", percent);
        UiFactory.SetRef(so, "progressFill", fill);
        UiFactory.SetRef(so, "spinner", spinner);
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        Debug.Log("[LoadingScreenBuilder] ロード画面を " + PrefabPath + " に作りました。");
        return saved;
    }
}
