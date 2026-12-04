// タイトル画面の UI（Canvas とボタンなど）を Title シーンに置く（エディタ専用）
// ・メニュー「デコトラ・レジェンド → タイトル画面の UI を作る」で Title.unity を開いて作り、保存する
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

    [MenuItem("デコトラ・レジェンド/タイトル画面の UI を作る")]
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
            Debug.Log("[TitleSceneBuilder] " + CanvasName + " はもうあります（作り直しません）。"
                + (hadEnvironment ? "" : "環境（Environment）だけ足しました。"));
            Selection.activeGameObject = existing;
            return !hadEnvironment;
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
        UnityEngine.UI.Button cont = UiFactory.Button("ContinueButton", menu, "続きから（セーブは未実装）", 68f, 32);
        UnityEngine.UI.Button quit = UiFactory.Button("QuitButton", menu, "終わる", 68f, 32);
        cont.interactable = false;
        cont.GetComponentInChildren<UnityEngine.UI.Text>().color = new Color(1f, 1f, 1f, 0.4f);

        // ボタンを押したときの動き（インスペクターの OnClick に出る）
        UnityEventTools.AddPersistentListener(start.onClick, controller.StartGame);
        UnityEventTools.AddPersistentListener(cont.onClick, controller.ContinueGame);
        UnityEventTools.AddPersistentListener(quit.onClick, controller.QuitGame);

        // 上下の選択でボタン間を移動する（「続きから」は押せないので飛ばす）
        start.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnDown = quit, selectOnUp = quit };
        quit.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnUp = start, selectOnDown = start };

        // ---- 下の文字 ----
        UnityEngine.UI.Text footer = UiFactory.Label("FooterText", canvas, "お試し版", 28, FontStyle.Normal, UiFactory.SmallColor);
        UiFactory.Anchor(footer.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(600f, 50f));

        // ---- 進行役に UI をつなぐ ----
        SerializedObject so = new SerializedObject(controller);
        UiFactory.SetRef(so, "firstSelected", start);
        UiFactory.SetRef(so, "continueButton", cont);
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = canvas.gameObject;
        Debug.Log("[TitleSceneBuilder] タイトル画面の UI を " + scene.path + " に作りました。");
        return true;
    }
}
