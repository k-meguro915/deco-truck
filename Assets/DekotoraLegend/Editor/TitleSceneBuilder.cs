// タイトル画面の UI（Canvas とボタンなど）を Title シーンに置く（エディタ専用）
// ・「シーンツール → タイトル → UI を作る」で Title.unity を開いて作り、保存する
// ・作ったあとはふつうのシーンのオブジェクトなので、位置・色・文字はシーンで自由に直してよい
// ・すでに TitleCanvas があるときは作り直さない（手で直した内容を消さないため）
// ・環境（SceneEnvironment。プリセット「Title」）は、無ければ足す（前に作ったシーンにも足せる）
using DekotoraLegend;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class TitleSceneBuilder
{
    const string CanvasName = "TitleCanvas";

    [DekoTool(DekoToolKind.Scene, "タイトル", "UI を作る", 20, "Title を開いて UI を作り、保存する", Scene = "Title")]
    public static void BuildFromMenu()
    {
        Scene scene;
        if (!UiFactory.OpenSceneForEdit(GameScenes.Title, out scene)) return;
        if (Build(scene)) EditorSceneManager.SaveScene(scene);
    }

    /// <summary>シーンにタイトル画面の UI を置く。置いたら true（すでにあれば何もしない）。</summary>
    public static bool Build(Scene scene)
    {
        // 空・光・霧・画面の仕上げは環境プリセット（ほかのシーンの設定が残らないよう、どのシーンにも置く）
        Camera cam = UiFactory.EnsureCamera(scene, UiFactory.Back);
        bool hadEnvironment = UiFactory.FindRoot(scene, "Environment") != null;
        EnvironmentAssetGenerator.EnsureSceneEnvironment(scene, cam, null, EnvironmentCatalog.Title);

        GameObject existing = UiFactory.FindRoot(scene, CanvasName);
        if (existing != null)
        {
            bool upgraded = UpgradeForSave(scene, existing.transform);
            bool settings = EnsureSettings(existing.transform);
            if (settings) EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[TitleSceneBuilder] " + CanvasName + " はもうあります（作り直しません）。"
                + (hadEnvironment ? "" : "環境（Environment）だけ足しました。")
                + (upgraded ? "「続きから」をセーブに合わせて直しました。" : "")
                + (settings ? "設定画面と「設定」ボタンを足しました。" : ""));
            Selection.activeGameObject = existing;
            return !hadEnvironment || upgraded || settings;
        }

        TitleScene controller = UiFactory.FindOrCreateRoot<TitleScene>(scene, GameScenes.Title);
        UiFactory.EnsureEventSystem(scene);

        RectTransform canvas = UiFactory.MakeCanvas(scene, CanvasName);

        // ---- 背景 ----
        RectTransform bg = UiFactory.Child("Background", canvas);
        UiFactory.Stretch(bg);
        UiFactory.Fill(bg, UiFactory.Back);

        // 上下の赤い帯（飾り）
        RectTransform lineTop = UiFactory.Child("AccentLineTop", canvas);
        UiFactory.Anchor(lineTop, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(0f, 6f));
        UiFactory.Fill(lineTop, UiFactory.Accent);
        RectTransform lineBottom = UiFactory.Child("AccentLineBottom", canvas);
        UiFactory.Anchor(lineBottom, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(0f, 6f));
        UiFactory.Fill(lineBottom, UiFactory.Accent);

        // ---- 見出し（タイトルと一言）----
        RectTransform header = UiFactory.Child("Header", canvas);
        UiFactory.Anchor(header, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(1600f, 300f));

        UnityEngine.UI.Text title = UiFactory.Label("TitleText", header, "『デコトラ・レジェンド』", 120, FontStyle.Bold, Color.white);
        UiFactory.Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 170f));
        UnityEngine.UI.Shadow shadow = title.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        shadow.effectColor = new Color(UiFactory.Accent.r, UiFactory.Accent.g, UiFactory.Accent.b, 0.85f);
        shadow.effectDistance = new Vector2(6f, -6f);

        UnityEngine.UI.Text sub = UiFactory.Label("SubtitleText", header, "派手に飾るほど、走りは難しくなる。", 44, FontStyle.Normal, UiFactory.Accent);
        UiFactory.Anchor(sub.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(0f, 70f));

        // ---- メニュー（ボタンを縦に並べる）----
        RectTransform menu = UiFactory.Child("Menu", canvas);
        UiFactory.Anchor(menu, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(560f, 320f));
        UiFactory.Vertical(menu, 20f).childAlignment = TextAnchor.UpperCenter;

        UnityEngine.UI.Button start = UiFactory.Button("StartButton", menu, "はじめる", 88f, 44);
        UnityEngine.UI.Button cont = UiFactory.Button("ContinueButton", menu, "続きから", 68f, 32);
        UnityEngine.UI.Button quit = UiFactory.Button("QuitButton", menu, "終わる", 68f, 32);

        // ボタンを押したときの動き（インスペクターの OnClick に出る）
        UnityEventTools.AddPersistentListener(start.onClick, controller.StartGame);
        UnityEventTools.AddPersistentListener(cont.onClick, controller.ContinueGame);
        UnityEventTools.AddPersistentListener(quit.onClick, controller.QuitGame);

        // 上下の選択でボタン間を移動する（セーブが無いときの「続きから」は押せないので、自動で飛ばされる）
        SetVerticalNavigation(start, cont, quit);

        // ---- 下の文字 ----
        UnityEngine.UI.Text footer = UiFactory.Label("FooterText", canvas, "お試し版", 28, FontStyle.Normal, UiFactory.SmallColor);
        UiFactory.Anchor(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(600f, 50f));

        // ---- 進行役に UI をつなぐ ----
        SerializedObject so = new SerializedObject(controller);
        UiFactory.SetRef(so, "firstSelected", start);
        UiFactory.SetRef(so, "continueButton", cont);
        UiFactory.SetRef(so, "startButton", start);
        so.ApplyModifiedPropertiesWithoutUndo();

        // ---- 設定画面と、それを開くボタン ----
        EnsureSettings(canvas);

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = canvas.gameObject;
        Debug.Log("[TitleSceneBuilder] タイトル画面の UI を " + scene.path + " に作りました。");
        return true;
    }

    /// <summary>
    /// 設定画面（プレハブ）と、メニューの「設定」ボタン（「終わる」の上）が無ければ置く。置いたら true。
    /// </summary>
    static bool EnsureSettings(Transform canvas)
    {
        bool added;
        SettingsPanel panel = SettingsUiBuilder.EnsureIn(canvas, out added);
        RectTransform menu = canvas.Find("Menu") as RectTransform;
        if (menu == null || MenuButton(canvas, SettingsUiBuilder.ButtonName) != null) return added;
        UnityEngine.UI.Button b = SettingsUiBuilder.MakeOpenButton(menu, panel, 68f, 32);
        Transform quit = menu.Find("QuitButton");
        if (quit != null) b.transform.SetSiblingIndex(quit.GetSiblingIndex());
        b.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Vertical, wrapAround = true };
        // ボタンが 1 つ増えた分、メニューの枠を下に伸ばす
        if (menu.sizeDelta.y < 420f) menu.sizeDelta = new Vector2(menu.sizeDelta.x, 420f);
        return true;
    }

    /// <summary>メニューのボタン。デザインを書き込んだあと（UiDesignBaker）は、Menu の中ではなく Canvas のすぐ下にある。</summary>
    static UnityEngine.UI.Button MenuButton(Transform canvas, string name)
    {
        Transform t = canvas.Find("Menu/" + name);
        if (t == null) t = canvas.Find(name);
        return t != null ? t.GetComponent<UnityEngine.UI.Button>() : null;
    }

    static void SetVerticalNavigation(params UnityEngine.UI.Button[] buttons)
    {
        foreach (UnityEngine.UI.Button b in buttons)
            if (b != null) b.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Vertical, wrapAround = true };
    }

    /// <summary>
    /// セーブを入れる前に作ったタイトル画面を直す：「続きから（セーブは未実装）」の文字と薄い色を戻し、
    /// 上下の移動に「続きから」を入れ、進行役に「はじめる」ボタンをつなぐ。直したら true。
    /// </summary>
    static bool UpgradeForSave(Scene scene, Transform canvas)
    {
        Transform menu = canvas.Find("Menu");
        if (menu == null) return false;
        UnityEngine.UI.Button start = MenuButton(canvas, "StartButton");
        UnityEngine.UI.Button cont = MenuButton(canvas, "ContinueButton");
        UnityEngine.UI.Button quit = MenuButton(canvas, "QuitButton");
        TitleScene controller = UiFactory.FindOrCreateRoot<TitleScene>(scene, GameScenes.Title);
        bool changed = false;
        if (cont != null)
        {
            UnityEngine.UI.Text t = cont.GetComponentInChildren<UnityEngine.UI.Text>();
            if (t != null && (t.text != "続きから" || t.color.a < 1f))
            {
                t.text = "続きから";
                t.color = Color.white;
                EditorUtility.SetDirty(t);
                changed = true;
            }
            if (!cont.interactable) { cont.interactable = true; changed = true; }   // 押せるかはセーブの有無で TitleScene が決める
        }
        if (start != null && start.navigation.mode != UnityEngine.UI.Navigation.Mode.Vertical)
        {
            SetVerticalNavigation(start, cont, quit);
            changed = true;
        }
        SerializedObject so = new SerializedObject(controller);
        SerializedProperty sp = so.FindProperty("startButton");
        if (sp != null && sp.objectReferenceValue == null && start != null)
        {
            UiFactory.SetRef(so, "startButton", start);
            so.ApplyModifiedPropertiesWithoutUndo();
            changed = true;
        }
        if (changed) EditorSceneManager.MarkSceneDirty(scene);
        return changed;
    }
}
