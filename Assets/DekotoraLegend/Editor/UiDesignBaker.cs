// 画面のデザイン（紺×金の色・フォント・ボタンの形・配置）を、シーンとプレハブに書き込む（エディタ専用）
// ・もとは再生が始まってからスクリプト（UiTheme・ShowroomLayout・TitleScene・LoadingScreen）が付けていた物。
//   同じ処理をエディタで先に動かして保存するので、編集中も完成した見た目で見られ、インスペクターで直した値も残る
// ・「シーンツール → 全体 → 画面のデザインを書き込む」：まだ書き込んでいない部品だけ。手で直した所は変えない
// ・「シーンツール → 全体 → 画面のデザインを付け直す」：全部を、スクリプトで決めた形に戻す（手で直した所は消える）
// ・「本番のシーンを作る」でも、足りない分を書き込む
// ・再生中に作る行（パーツ・依頼の一覧など）と、カーソルや ON の色は、今までどおり再生中に付く
using System.Collections.Generic;
using System.IO;
using DekotoraLegend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class UiDesignBaker
{
    const string UiFolder = "Assets/DekotoraLegend/Resources/UI";
    const string LoadingPath = UiFolder + "/LoadingScreen.prefab";
    static readonly string[] PanelPrefabs =
    {
        UiFolder + "/NovelScreen.prefab",
        UiFolder + "/PhotoStudio.prefab",
        "Assets/DekotoraLegend/UI/Settings/SettingsPanel.prefab",
    };
    static readonly string[] Scenes =
    {
        GameScenes.Title, GameScenes.Garage, GameScenes.Shop, GameScenes.DriveTown, GameScenes.DrivePromo, GameScenes.DrivePetal, GameScenes.DrivePhotograph,
    };
    static readonly Vector2 ScreenSize = new Vector2(1920f, 1080f);   // 大きさを測るときの画面（UI の基準と同じ）

    [DekoTool(DekoToolKind.Scene, "全体", "画面のデザインを書き込む", 11,
        "再生しないと出なかった色・フォント・配置を、全部のシーンとプレハブに保存する。まだ書き込んでいない部品だけで、手で直した所は変えない")]
    public static void BakeFromMenu() { BakeAll(false); }

    [DekoTool(DekoToolKind.Scene, "全体", "画面のデザインを付け直す", 12,
        "スクリプトの側のデザインを変えたときに、全部の画面へ付け直す。色・文字の大きさ・配置を手で直した所は、スクリプトの値に戻る")]
    public static void RebakeFromMenu()
    {
        if (EditorUtility.DisplayDialog("画面のデザインを付け直す",
            "全部の画面の色・フォント・配置を、スクリプトで決めた形に戻します。\nシーンやプレハブで手で直した色・文字の大きさ・位置は消えます。\n\n続けますか？", "付け直す", "やめる"))
            BakeAll(true);
    }

    static void BakeAll(bool redo)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[UiDesignBaker] 再生中は書き込めません。再生を止めてからもう一度実行してください。");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
        List<string> report = new List<string>();
        try
        {
            EditorUtility.DisplayProgressBar("画面のデザイン", "共通の画面", 0.05f);
            BakeShared(redo, report);
            for (int i = 0; i < Scenes.Length; i++)
            {
                string path = GameSceneGenerator.PathOf(Scenes[i]);
                if (!File.Exists(path)) { report.Add(Scenes[i] + "：シーンが無い"); continue; }
                EditorUtility.DisplayProgressBar("画面のデザイン", Scenes[i], 0.15f + 0.8f * i / Scenes.Length);
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int n = BakeScene(scene, redo);
                if (n > 0 && !EditorSceneManager.SaveScene(scene)) report.Add(Scenes[i] + "：保存できなかった");
                else report.Add(Scenes[i] + "：" + Result(n));
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            GameSceneGenerator.RestoreScenes(setup);
        }
        string text = string.Join("\n", report);
        Debug.Log("[UiDesignBaker] 画面のデザインを書き込みました。\n" + text);
        EditorUtility.DisplayDialog("画面のデザイン", text, "OK");
    }

    static string Result(int n) { return n > 0 ? "書き込んだ（" + n + " 個）" : "書き込み済み"; }

    // =====================================================================
    // 共通の画面（プレハブ）
    // =====================================================================
    /// <summary>形の絵と、ロード画面・ノベル画面・設定画面のプレハブ。シーンより先に行う（設定画面は各シーンに置いてあるため）。</summary>
    internal static void BakeShared(bool redo, List<string> report)
    {
        EnsureSprites();
        if (File.Exists(LoadingPath))
        {
            GameObject root = PrefabUtility.LoadPrefabContents(LoadingPath);
            try
            {
                LoadingScreen screen = root.GetComponent<LoadingScreen>();
                bool done = screen != null && screen.Restyle(redo);
                if (done) PrefabUtility.SaveAsPrefabAsset(root, LoadingPath);
                report.Add("ロード画面：" + (done ? "書き込んだ" : "書き込み済み"));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        foreach (string path in PanelPrefabs)
        {
            if (!File.Exists(path)) continue;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int n = BakeRoot(root, redo, null);
                if (n > 0) PrefabUtility.SaveAsPrefabAsset(root, path);
                report.Add(Path.GetFileNameWithoutExtension(path) + "：" + Result(n));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    /// <summary>板・枠・丸の絵をファイルにし、アイコンをスプライトとして読めるようにする（シーンから参照できるように）。</summary>
    static void EnsureSprites()
    {
        string folder = "Assets/DekotoraLegend/Resources/" + UiTheme.ShapeFolder;
        Directory.CreateDirectory(folder);
        foreach (string name in new[] { "chamfer", "chamfer_frame", "circle" })
        {
            string path = folder + name + ".png";
            if (!File.Exists(path))
            {
                Texture2D tex = UiTheme.DrawShape(name);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
            }
            ImportAsSprite(path, name == "circle" ? 0f : UiTheme.ChamferBorder);
        }
        string icons = UiFolder + "/icons";
        if (Directory.Exists(icons))
            foreach (string file in Directory.GetFiles(icons, "*.png")) ImportAsSprite(file.Replace('\\', '/'), 0f);
        UiTheme.ForgetSprites();
        if (!EditorUtility.IsPersistent(UiTheme.Chamfer) || !EditorUtility.IsPersistent(UiTheme.ChamferFrame))
            throw new System.InvalidOperationException("[UiDesignBaker] ボタンの形の絵（" + folder + "）を読めないので、書き込みをやめました。");
    }

    static void ImportAsSprite(string path, float border)
    {
        TextureImporter im = AssetImporter.GetAtPath(path) as TextureImporter;
        if (im == null || (im.textureType == TextureImporterType.Sprite && im.spriteImportMode == SpriteImportMode.Single
            && im.spriteBorder == Vector4.one * border)) return;
        TextureImporterSettings s = new TextureImporterSettings();
        im.ReadTextureSettings(s);
        s.textureType = TextureImporterType.Sprite;
        s.spriteMode = (int)SpriteImportMode.Single;
        s.spriteMeshType = SpriteMeshType.FullRect;
        s.spritePixelsPerUnit = 100f;
        s.spriteBorder = Vector4.one * border;
        s.alphaIsTransparency = true;
        s.mipmapEnabled = false;
        s.wrapMode = TextureWrapMode.Clamp;
        s.npotScale = TextureImporterNPOTScale.None;
        im.SetTextureSettings(s);
        im.textureCompression = TextureImporterCompression.Uncompressed;
        im.SaveAndReimport();
    }

    // =====================================================================
    // シーン
    // =====================================================================
    /// <summary>開いているシーンの画面に書き込む（保存はしない）。書き込んだ数を返す。</summary>
    internal static int BakeScene(Scene scene, bool redo)
    {
        List<Canvas> screens = new List<Canvas>();
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Canvas c in root.GetComponentsInChildren<Canvas>(true))
                // 画面に重ねる UI だけ（車内や看板など、景色の中の物は除く）
                if (c.renderMode != RenderMode.WorldSpace && (c.transform.parent == null || c.transform.parent.GetComponentInParent<Canvas>(true) == null))
                    screens.Add(c);
        int n = 0;
        foreach (Canvas c in screens) n += BakeRoot(c.gameObject, redo, scene);
        if (n > 0) EditorSceneManager.MarkSceneDirty(scene);
        return n;
    }

    /// <summary>画面 1 つに書き込む。scene が null ならプレハブ（配置の並べ直しは無い）。書き込んだ数を返す。</summary>
    static int BakeRoot(GameObject root, bool redo, Scene? scene)
    {
        UiBaked mark = root.GetComponent<UiBaked>();
        if (mark == null) mark = root.AddComponent<UiBaked>();
        if (redo)
        {
            mark.graphics.Clear();
            mark.title = mark.hub = mark.showroom = false;
        }
        int before = mark.graphics.RemoveAll(g => g == null);
        int count = 0;
        using (new FixedSize(root))
        {
            // 配送結果の演出用の透明な部品は、塗らずに透明のままにする（前に塗ってしまった物も戻す）
            foreach (ResultSheetView sheet in root.GetComponentsInChildren<ResultSheetView>(true)) count += sheet.ClearOverlays();
            if (scene.HasValue) count += BakeLayout(root.transform, mark, scene.Value);
            count += BakeLooks(root.transform, mark, redo);
        }
        if (count + before == 0) return 0;
        EditorUtility.SetDirty(mark);
        // シーンに置いたプレハブ（能力の行など）の変更は、書き留めないと保存されない
        foreach (Component c in root.GetComponentsInChildren<Component>(true))
        {
            if (c == null || !PrefabUtility.IsPartOfPrefabInstance(c) || UiBaked.Of(c) != mark) continue;
            PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            PrefabUtility.RecordPrefabInstancePropertyModifications(c.gameObject);
        }
        return count + before;
    }

    /// <summary>タイトル・車庫・ショップの並べ直し。まだのものだけ行い、行った数を返す。</summary>
    static int BakeLayout(Transform canvas, UiBaked mark, Scene scene)
    {
        int n = 0;
        TitleScene title = Find<TitleScene>(scene);
        if (title != null && !mark.title)
        {
            title.RestyleTitle();
            mark.title = true;
            n++;
        }
        GarageScene garage = Find<GarageScene>(scene);
        if (garage != null)
        {
            SerializedObject so = new SerializedObject(garage);
            GameObject prep = Ref(so, "prepPanel") as GameObject, hub = Ref(so, "hubPanel") as GameObject;
            if (prep != null && Ref(so, "compareText") != null && prep.transform.parent == canvas)
                n += Showroom(canvas, mark, false, mark.layout != null ? mark.layout.head : null);
            if (hub != null && !mark.hub && hub.transform.IsChildOf(canvas))
            {
                ShowroomLayout.Hub(hub.transform as RectTransform);
                Transform rest = hub.transform.Find("RestButton");
                if (rest != null)
                {
                    Text label = rest.Find("Label") != null ? rest.Find("Label").GetComponent<Text>() : null;
                    if (label != null) label.text = "仮眠と食事";
                    UiButtonSkin.Of(rest).SetIcon("rest", "疲れをとる", true);   // 文は再生中に、疲れと値段に替わる
                }
                mark.hub = true;
                n++;
            }
        }
        ShopScene shop = Find<ShopScene>(scene);
        if (shop != null)
        {
            GameObject panel = Ref(new SerializedObject(shop), "shopPanel") as GameObject;
            if (panel != null && panel.transform.parent == canvas)
                n += Showroom(canvas, mark, true, mark.layout != null ? mark.layout.info : null);
        }
        return n;
    }

    static int Showroom(Transform canvas, UiBaked mark, bool shop, Text made)
    {
        if (mark.showroom && made != null && mark.slimVersion == ShowroomLayout.SlimVersion) return 0;
        mark.layout = ShowroomLayout.Apply(canvas, shop);
        mark.showroom = true;
        mark.slimVersion = ShowroomLayout.SlimVersion;
        return 1;
    }

    static T Find<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T t = root.GetComponentInChildren<T>(true);
            if (t != null) return t;
        }
        return null;
    }

    static Object Ref(SerializedObject so, string name)
    {
        SerializedProperty p = so.FindProperty(name);
        return p != null ? p.objectReferenceValue : null;
    }

    /// <summary>
    /// 色・フォント・ボタンの形。大きさで付け方が変わるので、隠れているパネルは 1 つずつ出して、並べてから付け、元に戻す。
    /// 新しく書き込んだ絵と文字の数を返す。
    /// </summary>
    static int BakeLooks(Transform root, UiBaked mark, bool redo)
    {
        // もう書き込んである物と、別の印の付いた画面（設定画面のプレハブ）には触らない
        HashSet<Graphic> old = new HashSet<Graphic>(mark.graphics);
        HashSet<Component> done = new HashSet<Component>();
        foreach (Graphic g in root.GetComponentsInChildren<Graphic>(true))
            if (old.Contains(g) || UiBaked.Of(g) != mark) done.Add(g);
        foreach (Selectable s in root.GetComponentsInChildren<Selectable>(true))
        {
            Slider slider = s as Slider;
            Graphic face = slider != null && slider.fillRect != null ? slider.fillRect.GetComponent<Graphic>() : s.targetGraphic;
            if (UiBaked.Of(s) != mark || (face != null && old.Contains(face))) done.Add(s);
        }

        List<GameObject> hidden = new List<GameObject>();
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (!t.gameObject.activeSelf && UiBaked.Of(t) == mark) hidden.Add(t.gameObject);

        Dress(root, root, done, redo);
        foreach (GameObject g in hidden)
        {
            List<GameObject> opened = new List<GameObject>();
            for (Transform t = g.transform; t != null; t = t == root ? null : t.parent)
                if (!t.gameObject.activeSelf) { t.gameObject.SetActive(true); opened.Add(t.gameObject); }
            try { Dress(root, g.transform, done, redo); }
            finally { foreach (GameObject o in opened) o.SetActive(false); }
        }
        Arrange(root);

        int n = 0;
        foreach (Graphic g in root.GetComponentsInChildren<Graphic>(true))
        {
            if (old.Contains(g) || UiBaked.Of(g) != mark) continue;
            mark.graphics.Add(g);
            n++;
        }
        return n;
    }

    /// <summary>part の中の、今見えている物に見た目を付ける。</summary>
    static void Dress(Transform root, Transform part, HashSet<Component> done, bool redo)
    {
        List<Selectable> fresh = new List<Selectable>();
        foreach (Selectable s in part.GetComponentsInChildren<Selectable>()) if (!done.Contains(s)) fresh.Add(s);
        Arrange(root);
        UiTheme.ApplyShown(part, done);
        foreach (Selectable s in fresh)
        {
            UiButtonSkin skin = s.GetComponent<UiButtonSkin>();
            if (skin != null) skin.Bake(redo);
        }
    }

    /// <summary>並び（LayoutGroup）を今の大きさで並べ直す。外側から順に、内側の高さが外側に効く分も合わせて 2 回。</summary>
    static void Arrange(Transform root)
    {
        LayoutGroup[] groups = root.GetComponentsInChildren<LayoutGroup>();
        for (int pass = 0; pass < 2; pass++)
            foreach (LayoutGroup g in groups)
                if (g.enabled) LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)g.transform);
    }

    /// <summary>
    /// 測るあいだだけ、画面を 1920×1080 にする（ゲームビューの大きさや、プレハブだけを開いたときの 0 の広さに左右されないように）。
    /// </summary>
    class FixedSize : System.IDisposable
    {
        readonly RectTransform rt;
        readonly Canvas canvas;
        readonly CanvasScaler scaler;
        readonly RenderMode mode;
        readonly bool scaling;
        readonly Vector2 min, max, pivot, pos, size;
        readonly Vector3 scale;

        public FixedSize(GameObject root)
        {
            rt = (RectTransform)root.transform;
            canvas = root.GetComponent<Canvas>();
            scaler = root.GetComponent<CanvasScaler>();
            min = rt.anchorMin; max = rt.anchorMax; pivot = rt.pivot; pos = rt.anchoredPosition; size = rt.sizeDelta; scale = rt.localScale;
            if (scaler != null) { scaling = scaler.enabled; scaler.enabled = false; }
            if (canvas != null) { mode = canvas.renderMode; canvas.renderMode = RenderMode.WorldSpace; }
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = ScreenSize;
            if ((rt.rect.size - ScreenSize).sqrMagnitude > 4f)
                Debug.LogWarning("[UiDesignBaker] " + root.name + "：画面の広さを決められませんでした（" + rt.rect.size + "）。見た目がずれていたら知らせてください。");
        }

        public void Dispose()
        {
            rt.anchorMin = min; rt.anchorMax = max; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size; rt.localScale = scale;
            if (canvas != null) canvas.renderMode = mode;
            if (scaler != null) scaler.enabled = scaling;
        }
    }
}
