// 本番のシーン（Title・Opening・Garage・Shop・Drive_Town）を Assets/Scenes に作り、Build Settings に登録する（エディタ専用）
// ・どれかのシーンが無いときは、エディタを開いたときに自動で作る
// ・「シーンツール → 全体 → 本番のシーンを作る」で、足りないシーンだけ作り直し、Build Settings を並べ直す
// ・各シーンには、そのシーンを進める部品（TitleScene など）を付けた空のオブジェクトを1つ置くだけ。中身は再生時に組み立てる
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
    };

    static GameSceneGenerator()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (string name in Controllers.Keys)
                if (!File.Exists(PathOf(name)))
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

    static string PathOf(string sceneName) { return Folder + "/" + sceneName + ".unity"; }

    [DekoTool(DekoToolKind.Scene, "全体", "本番のシーンを作る", 10, "足りないシーンだけ作り直し、Build Settings を並べ直す")]
    public static void Generate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[GameSceneGenerator] 再生中はシーンを作れません。再生を止めてからもう一度実行してください。");
            return;
        }
        // 保存していない無題のシーンが開いていると、新しいシーンを横に開けない（Unity の決まり）。
        // その場合は保存するか聞き、無題のままなら開いているシーンを入れ替えながら作って、あとで元に戻す
        bool untitled = HasUntitledScene();
        if (untitled && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        untitled = HasUntitledScene();
        SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();

        if (!AssetDatabase.IsValidFolder(Folder))
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
        }

        int made = 0;
        foreach (KeyValuePair<string, Type> kv in Controllers)
        {
            string path = PathOf(kv.Key);
            if (File.Exists(path)) continue;
            // ふだんは開いているシーンを閉じずに、横に開いた新しいシーンに作って保存し、閉じる
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, untitled ? NewSceneMode.Single : NewSceneMode.Additive);
            GameObject go = new GameObject(kv.Key);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent(kv.Value);
            if (kv.Key == GameScenes.Title) TitleSceneBuilder.Build(scene);   // タイトル画面の UI も置く
            if (kv.Key == GameScenes.Opening) OpeningSceneBuilder.Build(scene); // カメラと台本も置く
            if (kv.Key == GameScenes.Garage) GarageSceneBuilder.Build(scene);  // 車庫の建物と画面も置く
            if (kv.Key == GameScenes.Shop) ShopSceneBuilder.Build(scene);      // ショップの建物と画面も置く
            if (kv.Key == GameScenes.DriveTown) DriveSceneBuilder.Build(scene); // 走行の画面なども置く
            EditorSceneManager.SaveScene(scene, path);
            if (!untitled) EditorSceneManager.CloseScene(scene, true);
            made++;
        }
        if (untitled && made > 0) RestoreScenes(setup);
        AssetDatabase.Refresh();
        RegisterBuildScenes();
        Debug.Log("[GameSceneGenerator] 本番のシーンを " + made + " 個作り、Build Settings を " + string.Join(" → ", GameScenes.BuildOrder) + " の順に並べました。");
    }

    static bool HasUntitledScene()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
            if (string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path)) return true;
        return false;
    }

    /// <summary>作る前に開いていたシーンを開き直す（無題のシーンは戻せないので、ほかのシーンか SampleScene を開く）。</summary>
    static void RestoreScenes(SceneSetup[] setup)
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
    static void RegisterBuildScenes()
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
    }
}
