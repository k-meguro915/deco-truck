// 本番のシーン（Title・Opening・Garage・Shop・Drive_Town）を Assets/Scenes に作り、Build Settings に登録する（エディタ専用）
// ・どれかのシーンが無いときは、エディタを開いたときに自動で作る
// ・「シーンツール → 全体 → 本番のシーンを作る」で、標準アセット・共通の画面・道路の絵・全シーンの UI と作り込みを、
//   足りない物だけまとめて作り、画面のデザイン（UiDesignBaker）を書き込んで、Build Settings を並べ直す（あるものは上書きしないので、何度押してもよい）
// ・各シーンには、そのシーンを進める部品（TitleScene など）と、各シーンのツールと同じ UI・作り込みを置く
using System;
using System.Collections.Generic;
using System.IO;
using DekotoraLegend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class GameSceneGenerator
{
    const string Folder = "Assets/Scenes";

    static readonly Dictionary<string, Type> Controllers = new Dictionary<string, Type>
    {
        { GameScenes.Title, typeof(TitleScene) },
        { GameScenes.Opening, typeof(OpeningScene) },
        { GameScenes.Garage, typeof(GarageScene) },
        { GameScenes.Shop, typeof(ShopScene) },
        { GameScenes.DriveTown, typeof(DriveScene) },
        { GameScenes.DrivePromo, typeof(PromoScene) },
        { GameScenes.DrivePetal, typeof(PetalScene) },
        { GameScenes.DrivePhotograph, typeof(PhotographScene) },
    };

    static GameSceneGenerator()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (string name in Controllers.Keys)
                // 宣伝走行・花吹雪走行・撮影走行だけが無いときは自動では作らない（ほかのシーンまで開き直さないように。それぞれの「シーンと UI を作る」で作る）
                if (name != GameScenes.DrivePromo && name != GameScenes.DrivePetal && name != GameScenes.DrivePhotograph && !File.Exists(PathOf(name)))
                {
                    // 保存していない無題のシーンがあると作れないので、自動では作らずに知らせるだけにする
                    if (HasUntitledScene())
                    {
                        Debug.Log("[GameSceneGenerator] 本番のシーン（Title・Opening・Garage・Shop・Drive_Town）がまだありません。"
                            + "「シーンツール → 全体 → 本番のシーンを作る」で作れます。");
                        return;
                    }
                    Generate();
                    return;
                }
        };
    }

    internal static string PathOf(string sceneName) { return Folder + "/" + sceneName + ".unity"; }

    [DekoTool(DekoToolKind.Scene, "全体", "本番のシーンを作る", 10,
        "標準アセット・共通の画面・道路の絵・8 つのシーン（UI・画面のデザイン・作り込み）を、足りない物だけまとめて作る。手で直した所は消さない")]
    public static void GenerateFromMenu() { Generate(true); }

    /// <summary>エディタを開いたときの自動の作成（知らせの画面は出さない）。</summary>
    public static void Generate() { Generate(false); }

    /// <summary>
    /// ゲームに要る物を、足りない物だけまとめて作る。何度押しても同じ形になり、あるものは上書きしない。
    ///   1. 標準アセット：パーツ・環境プリセット・エリア・届け先・依頼・出発ICの解放表・高速の届け先（1 つも無いときだけ）・ノベルの台本（CSV から）
    ///   2. 共通の画面と素材：ロード画面・ノベル画面のプレハブ、道路の絵（無いものだけ書き出す）
    ///   3. シーン：無いシーンは作る。あるシーンも開いて、各シーンの「UI を作る」と同じく足りない部品だけ足す。
    ///      車庫・ショップの作り込み（置き物）は、まだ置いていないときだけ置く（置き直しは各シーンのツールで）
    ///   4. Build Settings を並べ直し、開いていたシーンに戻す
    /// </summary>
    static void Generate(bool interactive)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[GameSceneGenerator] 再生中はシーンを作れません。再生を止めてからもう一度実行してください。");
            return;
        }
        // シーンを順に開き直すので、開いているシーンの変更は先に保存するか聞く（やめたら何もしない）
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
        List<string> report = new List<string>();
        try
        {
            Progress("標準アセット", 0.02f);
            MakeData(report);
            Progress("共通の画面と道路の絵", 0.12f);
            MakeShared(report);
            MakeScenes(report);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            RegisterBuildScenes();
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            RestoreScenes(setup);
        }
        report.Add("Build Settings：" + string.Join(" → ", GameScenes.BuildOrder));
        string text = string.Join("\n", report);
        Debug.Log("[GameSceneGenerator] 本番のシーンを作りました。\n" + text);
        if (interactive) EditorUtility.DisplayDialog("本番のシーンを作る", text, "OK");
    }

    static void Progress(string what, float t) { EditorUtility.DisplayProgressBar("本番のシーンを作る", what, t); }

    /// <summary>標準アセット（どれも、あるものは上書きしない）。</summary>
    static void MakeData(List<string> report)
    {
        PartAssetGenerator.Generate();
        EnvironmentAssetGenerator.Generate();
        JobAssetGenerator.GenerateAreas();
        JobAssetGenerator.GenerateDestinations();
        JobAssetGenerator.Generate();
        HighwayAssetTool.EnsureOriginTable();
        // 高速の届け先は、1 つも無いときだけ IC から作る（手で消したものを生き返らせない）
        bool anyHighway = false;
        foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(DestinationData), new[] { "Assets" }))
        {
            DestinationData d = AssetDatabase.LoadAssetAtPath<DestinationData>(AssetDatabase.GUIDToAssetPath(guid));
            if (d != null && d.IsHighway) { anyHighway = true; break; }
        }
        int hw = anyHighway ? 0 : HighwayAssetTool.CreateDestinations(HighwayJobs.DefaultRoute);
        int novels = Directory.Exists(NovelCsvTool.CsvFolder) ? NovelCsvTool.ImportAll() : 0;
        report.Add("標準アセット：パーツ・環境プリセット・エリア・届け先・依頼の足りない物を作った"
            + (hw > 0 ? "（高速の届け先 " + hw + " 個）" : "") + "／ノベルの台本 " + novels + " 本を CSV から読み込んだ");
    }

    /// <summary>共通の画面のプレハブと、道路の絵。</summary>
    static void MakeShared(List<string> report)
    {
        List<string> made = new List<string>();
        if (LoadingScreenBuilder.EnsurePrefab()) made.Add("ロード画面");
        if (NovelScreenBuilder.EnsurePrefab()) made.Add("ノベル画面");
        if (PhotoStudioBuilder.EnsurePrefab()) made.Add("撮影スタジオ");
        SettingsUiBuilder.Prefab();   // 設定画面（各シーンに置く前に、デザインを書き込んでおく）
        RoadTextureBaker.Bake(false);
        report.Add("共通の画面：" + (made.Count > 0 ? string.Join("・", made) + " を作った" : "そろっている") + "／道路の絵：足りない物を書き出した");
        UiDesignBaker.BakeShared(false, report);
    }

    /// <summary>8 つのシーンを順に開き、無ければ作り、足りない部品と作り込みを足して保存する。</summary>
    static void MakeScenes(List<string> report)
    {
        if (!AssetDatabase.IsValidFolder(Folder))
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
        }
        int i = 0;
        foreach (KeyValuePair<string, Type> kv in Controllers)
        {
            string name = kv.Key, path = PathOf(name);
            Progress("シーン：" + name, 0.2f + 0.75f * i++ / Controllers.Count);
            if (name == GameScenes.DrivePhotograph && !PhotographSceneBuilder.EnsureCopy()) continue;   // 花吹雪走行のシーンを写して作る
            bool isNew = !File.Exists(path);
            Scene scene;
            if (isNew)
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                GameObject go = new GameObject(name);
                SceneManager.MoveGameObjectToScene(go, scene);
                go.AddComponent(kv.Value);
            }
            else scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            bool changed = isNew;
            List<string> parts = new List<string>();
            if (name == GameScenes.Title) changed |= TitleSceneBuilder.Build(scene);
            if (name == GameScenes.Opening) { OpeningSceneBuilder.Build(scene); changed = true; }
            if (name == GameScenes.Garage)
            {
                changed |= GarageSceneBuilder.Build(scene);
                if (!GarageDecorBuilder.Has(scene))
                {
                    Progress("シーン：" + name + "（作り込み）", 0.2f + 0.75f * (i - 0.5f) / Controllers.Count);
                    GarageDecorBuilder.Build(scene);
                    parts.Add("作り込みを置いた");
                    changed = true;
                }
            }
            if (name == GameScenes.Shop)
            {
                changed |= ShopSceneBuilder.Build(scene);
                if (!ShopDecorBuilder.Has(scene))
                {
                    ShopDecorBuilder.Build(scene);
                    parts.Add("作り込みを置いた");
                    changed = true;
                }
            }
            if (name == GameScenes.DriveTown) changed |= DriveSceneBuilder.Build(scene);
            if (name == GameScenes.DrivePromo) changed |= PromoSceneBuilder.Build(scene);
            if (name == GameScenes.DrivePetal) changed |= PetalSceneBuilder.Build(scene);
            if (name == GameScenes.DrivePhotograph) changed |= PhotographSceneBuilder.Build(scene);

            // 再生しなくても完成した見た目で見られるよう、画面のデザインを書き込む（書き込み済みの部品はそのまま）
            if (name != GameScenes.Opening && UiDesignBaker.BakeScene(scene, false) > 0)
            {
                parts.Add("画面のデザインを書き込んだ");
                changed = true;
            }

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, path);
            }
            report.Add("シーン " + name + "：" + (isNew ? "作った" : changed ? "足りない部品を足した" : "そろっている")
                + (parts.Count > 0 ? "（" + string.Join("・", parts) + "）" : ""));
        }
    }

    static bool HasUntitledScene()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path)) return true;
        return false;
    }

    /// <summary>作る前に開いていたシーンを開き直す（無題のシーンは戻せないので、ほかのシーンか SampleScene を開く）。</summary>
    internal static void RestoreScenes(SceneSetup[] setup)
    {
        List<SceneSetup> keep = new List<SceneSetup>();
        foreach (SceneSetup s in setup)
            if (!string.IsNullOrEmpty(s.path) && File.Exists(s.path)) keep.Add(s);
        if (keep.Count > 0)
        {
            if (!keep.Exists(s => s.isActive)) keep[0].isActive = true;
            EditorSceneManager.RestoreSceneManagerSetup(keep.ToArray());
            return;
        }
        string sample = PathOf(GameScenes.TestScene);
        if (File.Exists(sample)) EditorSceneManager.OpenScene(sample, OpenSceneMode.Single);
        else EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
    }

    /// <summary>Build Settings を GameScenes.BuildOrder の順に並べる（ほかに登録してあるシーンは後ろに残す）。</summary>
    internal static void RegisterBuildScenes()
    {
        List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>();
        HashSet<string> added = new HashSet<string>();
        foreach (string name in GameScenes.BuildOrder)
        {
            string path = PathOf(name);
            if (!File.Exists(path)) continue;
            list.Add(new EditorBuildSettingsScene(path, true));
            added.Add(path);
        }
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            if (!added.Contains(s.path)) list.Add(s);
        EditorBuildSettings.scenes = list.ToArray();
        AssetDatabase.SaveAssets();   // ProjectSettings のファイルにすぐ書く（書かれる前にコミットすると、シーンが登録から漏れる）
    }
}
