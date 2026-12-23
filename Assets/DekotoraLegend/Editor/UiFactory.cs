// シーンに置く UI（uGUI）を作るときの共通の部品（エディタ専用）
// タイトル・車庫などのシーンを作るスクリプトが同じ見た目・同じ作り方になるよう、ここにまとめる。
// 文字は標準の Text（Unity の標準フォント。日本語は OS のフォントで代わりに表示される）。
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public static class UiFactory
{
    public static readonly Color Back = new Color(0.02f, 0.025f, 0.06f);
    public static readonly Color Accent = new Color(1f, 0.29f, 0.23f);          // #ff4a3a
    public static readonly Color PanelColor = new Color(0.02f, 0.02f, 0.04f, 0.82f);
    public static readonly Color ItemColor = new Color(0.09f, 0.1f, 0.15f, 0.92f);
    public static readonly Color SmallColor = new Color(0.8f, 0.82f, 0.88f);
    public static readonly Color Warn = new Color(1f, 0.4f, 0.33f);            // #ff6655

    // 文字の大きさ（1920×1080 基準）
    public const int TitleSize = 44, HeadSize = 30, BodySize = 26, SmallSize = 21;

    static Font font;
    static Sprite rounded;

    public static Font Font
    {
        get { if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); return font; }
    }

    /// <summary>角の丸い標準のスプライト（ボタン・パネル用）。</summary>
    public static Sprite Rounded
    {
        get { if (rounded == null) rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"); return rounded; }
    }

    // =====================================================================
    // シーンの土台
    // =====================================================================
    public static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }

    /// <summary>シーンにある T を探し、無ければ name のオブジェクトを作って付ける。</summary>
    public static T FindOrCreateRoot<T>(Scene scene, string name) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T t = root.GetComponentInChildren<T>(true);
            if (t != null) return t;
        }
        GameObject go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        return go.AddComponent<T>();
    }

    public static Camera EnsureCamera(Scene scene, Color background)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Camera c = root.GetComponentInChildren<Camera>(true);
            if (c != null) return c;
        }
        GameObject go = new GameObject("Main Camera");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.tag = "MainCamera";
        Camera cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = background;
        go.AddComponent<AudioListener>();
        return cam;
    }

    public static void EnsureEventSystem(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.GetComponentInChildren<EventSystem>(true) != null) return;
        GameObject go = new GameObject("EventSystem", typeof(EventSystem));
        SceneManager.MoveGameObjectToScene(go, scene);
#if ENABLE_INPUT_SYSTEM
        // 新しい Input System 用（マウス・キーボード・ゲームパッドで操作できる）
        UnityEngine.InputSystem.UI.InputSystemUIInputModule module = go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        module.AssignDefaultActions();
#else
        go.AddComponent<StandaloneInputModule>();
#endif
    }

    /// <summary>画面いっぱいの Canvas（1920×1080 基準で拡大縮小）。</summary>
    public static RectTransform MakeCanvas(Scene scene, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Canvas),
            typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
        SceneManager.MoveGameObjectToScene(go, scene);
        go.layer = LayerMask.NameToLayer("UI");
        go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        UnityEngine.UI.CanvasScaler scaler = go.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        return (RectTransform)go.transform;
    }

    /// <summary>
    /// メニューから作るとき：Assets/Scenes/（名前）.unity を開く（開いていなければ、変更の保存を聞いてから開き直す）。
    /// </summary>
    public static bool OpenSceneForEdit(string sceneName, out Scene scene)
    {
        scene = default(Scene);
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[UiFactory] 再生中は作れません。再生を止めてからもう一度実行してください。");
            return false;
        }
        string path = "Assets/Scenes/" + sceneName + ".unity";
        if (!File.Exists(path))
        {
            Debug.LogWarning("[UiFactory] " + path + " がありません。先に「シーンツール → 全体 → 本番のシーンを作る」を実行してください。");
            return false;
        }
        scene = SceneManager.GetSceneByPath(path);
        if (scene.isLoaded) return true;
        if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
        scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Single);
        return true;
    }

    /// <summary>フォルダが無ければ作る。</summary>
    public static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
    }

    // =====================================================================
    // 置き方
    // =====================================================================
    public static RectTransform Child(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        if (parent != null) go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    public static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    /// <summary>アンカー → ピボット → 位置・大きさ の順に決める。</summary>
    public static void Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    /// <summary>アンカー → ピボット → 四辺の余白 の順に決める。</summary>
    public static void AnchorOffsets(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 offsetMin, Vector2 offsetMax)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = pivot;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }

    /// <summary>子を縦に並べる（幅いっぱい、高さは中身に合わせる）。</summary>
    public static UnityEngine.UI.VerticalLayoutGroup Vertical(RectTransform rt, float spacing, RectOffset padding = null)
    {
        UnityEngine.UI.VerticalLayoutGroup v = rt.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
        v.spacing = spacing;
        if (padding != null) v.padding = padding;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        return v;
    }

    public static UnityEngine.UI.LayoutElement Height(Component c, float height)
    {
        UnityEngine.UI.LayoutElement le = c.gameObject.GetComponent<UnityEngine.UI.LayoutElement>();
        if (le == null) le = c.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
        le.minHeight = height;
        le.preferredHeight = height;
        return le;
    }

    /// <summary>縦に並べたときに、残りの高さを埋める空き。</summary>
    public static RectTransform Spacer(Transform parent, float minHeight = 0f)
    {
        RectTransform rt = Child("Spacer", parent);
        UnityEngine.UI.LayoutElement le = rt.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
        le.minHeight = minHeight;
        le.flexibleHeight = 1f;
        return rt;
    }

    // =====================================================================
    // 見た目の部品
    // =====================================================================
    public static UnityEngine.UI.Image Fill(RectTransform rt, Color c, bool roundedSprite = false)
    {
        UnityEngine.UI.Image img = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
        if (roundedSprite)
        {
            img.sprite = Rounded;
            img.type = UnityEngine.UI.Image.Type.Sliced;
        }
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>半透明の黒いパネルで、中身を縦に並べる。</summary>
    public static RectTransform Panel(string name, Transform parent)
    {
        RectTransform rt = Child(name, parent);
        Fill(rt, PanelColor, true);
        Vertical(rt, 8f, new RectOffset(28, 28, 20, 20));
        return rt;
    }

    /// <summary>1行の文字（はみ出しても折り返さない）。</summary>
    public static UnityEngine.UI.Text Label(string name, Transform parent, string text, int size, FontStyle style, Color color,
        TextAnchor align = TextAnchor.MiddleCenter)
    {
        RectTransform rt = Child(name, parent);
        UnityEngine.UI.Text t = rt.gameObject.AddComponent<UnityEngine.UI.Text>();
        t.font = Font;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.supportRichText = true;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    /// <summary>折り返す文章（縦に並べる中で使う。高さは文章の量に合わせる）。</summary>
    public static UnityEngine.UI.Text Para(string name, Transform parent, string text, int size, Color color, bool bold = false)
    {
        UnityEngine.UI.Text t = Label(name, parent, text, size, bold ? FontStyle.Bold : FontStyle.Normal, color, TextAnchor.UpperLeft);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.lineSpacing = 1.05f;
        return t;
    }

    public static UnityEngine.UI.ColorBlock ButtonColors(UnityEngine.UI.ColorBlock cb)
    {
        cb.normalColor = new Color(0.14f, 0.15f, 0.22f);
        cb.highlightedColor = new Color(0.78f, 0.2f, 0.15f);
        cb.selectedColor = new Color(0.78f, 0.2f, 0.15f);
        cb.pressedColor = new Color(0.5f, 0.1f, 0.07f);
        cb.disabledColor = new Color(0.1f, 0.1f, 0.13f, 0.7f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        return cb;
    }

    /// <summary>文字入りのボタン（縦に並べたときの高さ付き）。</summary>
    public static UnityEngine.UI.Button Button(string name, Transform parent, string text, float height, int fontSize)
    {
        RectTransform rt = Child(name, parent);
        Height(rt, height);
        UnityEngine.UI.Image img = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
        img.sprite = Rounded;
        img.type = UnityEngine.UI.Image.Type.Sliced;
        img.color = Color.white;
        img.raycastTarget = true;

        UnityEngine.UI.Button b = rt.gameObject.AddComponent<UnityEngine.UI.Button>();
        b.targetGraphic = img;
        b.colors = ButtonColors(b.colors);

        UnityEngine.UI.Text label = Label("Label", rt, text, fontSize, FontStyle.Bold, Color.white);
        Stretch(label.rectTransform);
        label.rectTransform.offsetMin = new Vector2(12f, 0f);
        label.rectTransform.offsetMax = new Vector2(-12f, 0f);
        return b;
    }

    /// <summary>オン・オフを切り替えるボタン（オンのとき赤く光る）。</summary>
    public static UnityEngine.UI.Toggle Toggle(string name, Transform parent, string text, float height, int fontSize, bool isOn)
    {
        RectTransform rt = Child(name, parent);
        Height(rt, height);
        UnityEngine.UI.Image bg = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
        bg.sprite = Rounded;
        bg.type = UnityEngine.UI.Image.Type.Sliced;
        bg.color = Color.white;
        bg.raycastTarget = true;

        RectTransform check = Child("Checkmark", rt);
        Stretch(check);
        check.offsetMin = new Vector2(3f, 3f);
        check.offsetMax = new Vector2(-3f, -3f);
        UnityEngine.UI.Image checkImg = Fill(check, new Color(0.85f, 0.22f, 0.16f), true);

        UnityEngine.UI.Text label = Label("Label", rt, text, fontSize, FontStyle.Bold, Color.white);
        Stretch(label.rectTransform);

        UnityEngine.UI.Toggle t = rt.gameObject.AddComponent<UnityEngine.UI.Toggle>();
        t.targetGraphic = bg;
        t.graphic = checkImg;
        t.colors = ButtonColors(t.colors);
        t.toggleTransition = UnityEngine.UI.Toggle.ToggleTransition.Fade;
        t.isOn = isOn;
        return t;
    }

    /// <summary>横のスライダー（0〜1。つまみは角の丸い四角、左から赤く埋まる）。</summary>
    public static UnityEngine.UI.Slider Slider(string name, Transform parent, float height)
    {
        RectTransform rt = Child(name, parent);
        Height(rt, height);

        RectTransform bg = Child("Background", rt);
        AnchorOffsets(bg, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -7f), new Vector2(0f, 7f));
        Fill(bg, new Color(1f, 1f, 1f, 0.15f), true);

        RectTransform fillArea = Child("Fill Area", rt);
        AnchorOffsets(fillArea, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -7f), new Vector2(-height * 0.5f, 7f));
        RectTransform fill = Child("Fill", fillArea);
        AnchorOffsets(fill, Vector2.zero, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(height * 0.5f, 0f));
        Fill(fill, Accent, true);

        RectTransform handleArea = Child("Handle Slide Area", rt);
        AnchorOffsets(handleArea, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(height * 0.3f, 0f), new Vector2(-height * 0.3f, 0f));
        RectTransform handle = Child("Handle", handleArea);
        AnchorOffsets(handle, Vector2.zero, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-height * 0.3f, 4f), new Vector2(height * 0.3f, -4f));
        UnityEngine.UI.Image handleImg = Fill(handle, Color.white, true);
        handleImg.raycastTarget = true;

        // つまみの外でも押せるように、全体に透明の当たりを置く
        UnityEngine.UI.Image hit = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;

        UnityEngine.UI.Slider s = rt.gameObject.AddComponent<UnityEngine.UI.Slider>();
        s.fillRect = fill;
        s.handleRect = handle;
        s.targetGraphic = handleImg;
        s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        s.minValue = 0f;
        s.maxValue = 1f;
        s.wholeNumbers = false;
        s.value = 1f;
        UnityEngine.UI.ColorBlock cb = s.colors;
        cb.normalColor = new Color(0.85f, 0.86f, 0.9f);
        cb.highlightedColor = new Color(1f, 0.55f, 0.48f);
        cb.selectedColor = new Color(1f, 0.55f, 0.48f);
        cb.pressedColor = new Color(0.78f, 0.2f, 0.15f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        s.colors = cb;
        return s;
    }

    /// <summary>縦にスクロールする一覧。戻り値は中身を並べる Content。</summary>
    public static RectTransform ScrollList(string name, Transform parent, out UnityEngine.UI.ScrollRect scroll)
    {
        RectTransform root = Child(name, parent);
        UnityEngine.UI.LayoutElement le = root.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
        le.minHeight = 120f;
        le.flexibleHeight = 1f;
        UnityEngine.UI.Image hit = Fill(root, new Color(0f, 0f, 0f, 0f));
        hit.raycastTarget = true;   // 余白をドラッグしてもスクロールできるように
        scroll = root.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;

        // Viewport（はみ出した分を隠す）
        RectTransform viewport = Child("Viewport", root);
        Stretch(viewport);
        viewport.offsetMax = new Vector2(-18f, 0f);
        UnityEngine.UI.Image vpImg = viewport.gameObject.AddComponent<UnityEngine.UI.Image>();
        vpImg.color = Color.white;
        vpImg.raycastTarget = true;
        viewport.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;

        // Content（中身の量に合わせて伸びる）
        RectTransform content = Child("Content", viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        Vertical(content, 10f);
        UnityEngine.UI.ContentSizeFitter fit = content.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
        fit.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.Unconstrained;
        fit.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;

        // 縦のスクロールバー
        RectTransform bar = Child("Scrollbar", root);
        Anchor(bar, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(12f, 0f));
        UnityEngine.UI.Image barImg = Fill(bar, new Color(1f, 1f, 1f, 0.08f), true);
        barImg.raycastTarget = true;
        RectTransform area = Child("SlidingArea", bar);
        Stretch(area);
        RectTransform handle = Child("Handle", area);
        Stretch(handle);
        UnityEngine.UI.Image handleImg = Fill(handle, new Color(1f, 1f, 1f, 0.35f), true);
        handleImg.raycastTarget = true;
        UnityEngine.UI.Scrollbar sb = bar.gameObject.AddComponent<UnityEngine.UI.Scrollbar>();
        sb.handleRect = handle;
        sb.targetGraphic = handleImg;
        sb.direction = UnityEngine.UI.Scrollbar.Direction.BottomToTop;
        UnityEngine.UI.Navigation nav = sb.navigation;
        nav.mode = UnityEngine.UI.Navigation.Mode.None;   // ゲームパッドの選択でスクロールバーに止まらない
        sb.navigation = nav;

        scroll.viewport = viewport;
        scroll.content = content;
        scroll.verticalScrollbar = sb;
        scroll.verticalScrollbarVisibility = UnityEngine.UI.ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
        scroll.verticalScrollbarSpacing = 6f;
        return content;
    }

    /// <summary>オブジェクトの参照（シリアライズされたフィールド）を入れる。</summary>
    public static void SetRef(SerializedObject so, string field, Object value)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { Debug.LogError("[UiFactory] フィールド「" + field + "」が " + so.targetObject.GetType().Name + " にありません。"); return; }
        p.objectReferenceValue = value;
    }

    public static void SetRefs(SerializedObject so, string field, Object[] values)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p == null) { Debug.LogError("[UiFactory] フィールド「" + field + "」が " + so.targetObject.GetType().Name + " にありません。"); return; }
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }
}
