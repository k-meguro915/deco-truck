// 撮影走行（Drive_Photograph）のシーンと UI を作る（エディタ専用）
using System.IO;
using DekotoraLegend;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Text = UnityEngine.UI.Text;
using Button = UnityEngine.UI.Button;

/// <summary>
/// 花吹雪走行（Drive_Petal）のシーンを写して、撮影走行のシーンにする。
///   1. 進行役を PetalScene から PhotographScene に替え、枚数・残り時間・結果の画面を外す
///   2. 一時停止のボタンを、撮影走行の文字とつなぎ先に直す
/// あるものは作り直さない。撮影スタジオの画面は共通のプレハブなので、ここでは置かない（PhotoStudioBuilder）。
/// </summary>
public static class PhotographSceneBuilder
{
    const string CanvasName = "PhotographCanvas", PetalCanvasName = "PetalCanvas";

    [DekoTool(DekoToolKind.Scene, "撮影走行", "シーンと UI を作る", 58,
        "Drive_Photograph のシーンが無ければ Drive_Petal を写して作り、撮影走行の UI に直して保存する", Scene = "Drive_Photograph")]
    public static void BuildFromMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("[PhotographSceneBuilder] 再生中は作れません。再生を止めてからもう一度実行してください。");
            return;
        }
        PhotoStudioBuilder.EnsurePrefab();
        if (!EnsureCopy()) return;
        Scene scene;
        if (!UiFactory.OpenSceneForEdit(GameScenes.DrivePhotograph, out scene)) return;
        bool changed = Build(scene);
        if (UiDesignBaker.BakeScene(scene, false) > 0) changed = true;
        if (changed) EditorSceneManager.SaveScene(scene);
        GameSceneGenerator.RegisterBuildScenes();
    }

    /// <summary>シーンのファイルが無ければ、花吹雪走行のシーンを写す。使えるシーンがあれば true。</summary>
    public static bool EnsureCopy()
    {
        string path = GameSceneGenerator.PathOf(GameScenes.DrivePhotograph), from = GameSceneGenerator.PathOf(GameScenes.DrivePetal);
        if (File.Exists(path)) return true;
        if (File.Exists(from) && AssetDatabase.CopyAsset(from, path)) return true;
        Debug.LogWarning("[PhotographSceneBuilder] 写す元のシーン（" + from + "）がありません。先に「花吹雪走行 → シーンと UI を作る」で作ってください。");
        return false;
    }

    /// <summary>足りないものを置く。何か変えたら true。</summary>
    public static bool Build(Scene scene)
    {
        bool changed = false;
        PhotographScene controller = null;
        PetalScene petal = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (controller == null) controller = root.GetComponentInChildren<PhotographScene>(true);
            if (petal == null) petal = root.GetComponentInChildren<PetalScene>(true);
        }
        GameObject canvasGo = UiFactory.FindRoot(scene, CanvasName);
        if (canvasGo == null) canvasGo = UiFactory.FindRoot(scene, PetalCanvasName);
        if (canvasGo == null || (controller == null && petal == null))
        {
            Debug.LogWarning("[PhotographSceneBuilder] このシーンは花吹雪走行の写しではないので、作れません。Drive_Photograph.unity を消してから、もう一度実行してください。");
            return false;
        }
        RectTransform canvas = (RectTransform)canvasGo.transform;
        if (petal != null)
        {
            controller = Replace(petal, controller);
            Strip(canvas);
            FixPause(canvas, controller);
            canvasGo.name = CanvasName;
            changed = true;
        }
        // 前の版は、撮影スタジオの画面をシーンに置いていた。今は共通のプレハブを使うので外す
        Transform old = canvas.Find("StudioPanel");
        if (old != null) { Object.DestroyImmediate(old.gameObject); changed = true; }
        if (changed)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[PhotographSceneBuilder] 撮影走行のシーンに、足りない物を置きました。");
        }
        else Debug.Log("[PhotographSceneBuilder] 撮影走行のシーンはそろっています（作り直しません）。");
        return changed;
    }

    /// <summary>進行役を替える。同じ名前の参照（カメラ・明かり・画面）は引き継ぐ。</summary>
    static PhotographScene Replace(PetalScene petal, PhotographScene controller)
    {
        GameObject go = petal.gameObject;
        if (controller == null) controller = go.AddComponent<PhotographScene>();
        SerializedObject from = new SerializedObject(petal), to = new SerializedObject(controller);
        foreach (string name in new[] { "sceneCamera", "mainLight", "moon", "environment", "hudGroup", "hud", "naviMap", "helpText", "toast", "toastText", "pausePanel", "resumeButton" })
            UiFactory.SetRef(to, name, from.FindProperty(name).objectReferenceValue);
        to.ApplyModifiedPropertiesWithoutUndo();
        Object.DestroyImmediate(petal);
        go.name = GameScenes.DrivePhotograph;
        return controller;
    }

    /// <summary>使わない画面（枚数・残り時間・雑誌の誌面の結果）を外し、地図を右上へ寄せる。</summary>
    static void Strip(RectTransform canvas)
    {
        foreach (string name in new[] { "HUD/CountPanel", "HUD/TimePanel", "ResultPanel" })
        {
            Transform t = canvas.Find(name);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        RectTransform navi = canvas.Find("HUD/NaviFrame") as RectTransform;
        if (navi != null) navi.anchoredPosition = new Vector2(-28f, -28f);
    }

    static void FixPause(RectTransform canvas, PhotographScene controller)
    {
        RectTransform box = canvas.Find("PausePanel/PauseBox") as RectTransform;
        if (box == null) return;
        Wire(box, "ResumeButton", null, controller.Resume);
        Wire(box, "GiveUpButton", "ここで走り終えて、撮影へ", controller.GiveUp);
        Wire(box, "TitleButton", "タイトルへ", controller.QuitToTitle);
        Button garage = UiFactory.Button("GarageButton", box, "車庫へ戻る", 52f, 26);
        UnityEventTools.AddPersistentListener(garage.onClick, controller.BackToGarage);
        Transform title = box.Find("TitleButton");
        if (title != null) garage.transform.SetSiblingIndex(title.GetSiblingIndex());
        box.sizeDelta += new Vector2(0f, 66f);
    }

    static void Wire(Transform box, string name, string label, UnityEngine.Events.UnityAction action)
    {
        Transform t = box.Find(name);
        Button b = t != null ? t.GetComponent<Button>() : null;
        if (b == null) return;
        for (int i = b.onClick.GetPersistentEventCount() - 1; i >= 0; i--) UnityEventTools.RemovePersistentListener(b.onClick, i);
        UnityEventTools.AddPersistentListener(b.onClick, action);
        Transform text = t.Find("Label");
        if (label != null && text != null) text.GetComponent<Text>().text = label;
        EditorUtility.SetDirty(b);
    }
}
