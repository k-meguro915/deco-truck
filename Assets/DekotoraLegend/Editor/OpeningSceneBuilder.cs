// オープニング（Opening シーン）の中身を置く（エディタ専用）
// ・本番のシーンを作るとき（GameSceneGenerator）に呼ばれる。「シーンツール → オープニング → シーンを整える」でも実行できる
//   （あるものはそのまま使い、足りないものだけ足す）
// ・置くもの：
//   カメラ（走行と同じ夜の屋外の設定。再生中は OpeningStage が運転手の目の位置へ動かす）
//   月明かり（Moonlight）・月（Moon）・環境（Environment：本編と同じ環境プリセットで空・明るさ・霧・画面の仕上げを決める。はじめは Night）
//   舞台（OpeningStage）と、その下の道（Scenery：道の区切り Strip_* と対向車 Oncoming_*）
//   進行役（OpeningScene）。台本 Resources/Novel/Scripts/op があればつなぐ
// ・環境のプリセットは Environment のインスペクターで替えられる（「このプリセットをシーンにかける」で見え方を確かめる）
// ・道の作りを変えたいときは、メニュー「ノベル/オープニングの道を作り直す」（Scenery を消して作り直す。手で動かした分は消える）
// ・トラック（運転席・ミラー）とデコトラは、再生時に OpeningStage が作る
// ・文字の画面はノベルの画面（Resources/UI/NovelScreen）を使うので、シーンには置かない
using DekotoraLegend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class OpeningSceneBuilder
{
    const string StageName = "OpeningStage";

    [DekoTool(DekoToolKind.Scene, "オープニング", "シーンを整える", 60, "Opening の足りない物を足す", Scene = "Opening")]
    public static void BuildFromMenu()
    {
        Scene scene;
        if (!UiFactory.OpenSceneForEdit(GameScenes.Opening, out scene)) return;
        Build(scene);
        EditorSceneManager.SaveScene(scene);
    }

    [DekoTool(DekoToolKind.Scene, "オープニング", "道を作り直す", 61, "オープニングの道（Scenery）を消して作り直す", Scene = "Opening")]
    public static void RebuildSceneryFromMenu()
    {
        Scene scene;
        if (!UiFactory.OpenSceneForEdit(GameScenes.Opening, out scene)) return;
        OpeningStage stage = UiFactory.FindOrCreateRoot<OpeningStage>(scene, StageName);
        Transform old = stage.transform.Find(OpeningStage.SceneryName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        OpeningStage.BuildScenery(stage.transform);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[OpeningSceneBuilder] オープニングの道を作り直しました。");
    }

    /// <summary>シーンにカメラ・明かり・環境・舞台・進行役を置き、台本をつなぐ（あるものはそのまま使う）。</summary>
    public static void Build(Scene scene)
    {
        // カメラ：はじめて整えるとき（背景が黒いだけのカメラのとき）は、走行と同じ夜の屋外の設定にする
        Camera cam = UiFactory.EnsureCamera(scene, Color.black);
        if (cam.farClipPlane < 1399f)   // SetupCamera で 1400 になる
        {
            DriveSceneBuilder.SetupCamera(cam);
            // エディタのゲーム画面でも、運転席のあたりから前を見た絵にしておく
            cam.transform.position = TruckController.CabEye + new Vector3(0f, 0.07f, 0.32f);
            cam.transform.rotation = Quaternion.Euler(4.5f, 0f, 0f);
            cam.fieldOfView = 66f;
            cam.nearClipPlane = 0.05f;
        }

        // 月明かり・月・環境（本編と同じ環境プリセット）
        GameObject moonlight = UiFactory.FindRoot(scene, "Moonlight");
        if (moonlight == null) moonlight = DriveSceneBuilder.BuildMoonlight(scene);
        GameObject moon = UiFactory.FindRoot(scene, "Moon");
        if (moon == null) moon = DriveSceneBuilder.BuildMoon(scene);
        EnvironmentAssetGenerator.EnsureSceneEnvironment(scene, cam, moonlight.GetComponent<Light>(),
            EnvironmentCatalog.Night, moon, SceneEnvironment.Source.Fixed);

        // 舞台と道
        OpeningStage stage = UiFactory.FindOrCreateRoot<OpeningStage>(scene, StageName);
        if (stage.transform.Find(OpeningStage.SceneryName) == null) OpeningStage.BuildScenery(stage.transform);

        // 進行役と台本
        OpeningScene controller = UiFactory.FindOrCreateRoot<OpeningScene>(scene, GameScenes.Opening);
        SerializedObject so = new SerializedObject(controller);
        SerializedProperty p = so.FindProperty("script");
        if (p != null && p.objectReferenceValue == null)
        {
            NovelScript op = AssetDatabase.LoadAssetAtPath<NovelScript>(NovelCsvTool.ScriptFolder + "/op.asset");
            if (op != null)
            {
                p.objectReferenceValue = op;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[OpeningSceneBuilder] オープニングのシーン（" + scene.path + "）を整えました。");
    }
}
