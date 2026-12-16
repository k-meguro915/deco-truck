// パーツショップ（Shop シーン）の最初の場所を「下町の用品店の車庫」にして、エディターでシーンに置いて保存する（エディタ専用）
// ・「シーンツール → ショップ → 作り込みを置く」で Shop.unity を開き、ショールーム（ShopBuilding）の下の
//   「ShopDecor」に、古いオープンガレージ・ホームセンター風の店舗・駐車場・通り（ShopYard）を置いて保存する。
//   ショールームの部屋（壁・ステージ・ネオン）は隠す。ゲーム中には作らない
// ・屋外なので、時間帯（朝・昼・夕方・夜）を選べる場所にする。映り込みはトラックの映り込み（毎フレーム写す）を使う
// ・作った材質・看板の絵は Assets/DekotoraLegend/Materials/Shop/Decor に保存する
// ・もう一度実行すると、ShopDecor と Decor フォルダを消して作り直す（ここに手で加えた変更は消える）
// ・保存・静的の印は GarageDecorBuilder と同じものを使う
using DekotoraLegend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ShopDecorBuilder
{
    const string RootName = "ShopDecor";
    const string Folder = "Assets/DekotoraLegend/Materials/Shop/Decor";

    [DekoTool(DekoToolKind.Scene, "ショップ", "作り込みを置く", 42, "ショールーム（ShopBuilding）の置き物を置き直す", Scene = "Shop")]
    public static void BuildFromMenu()
    {
        Scene scene;
        if (!UiFactory.OpenSceneForEdit(GameScenes.Shop, out scene)) return;
        try
        {
            EditorUtility.DisplayProgressBar("ショップの作り込み", "作っています…", 0.1f);
            Build(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[ShopDecorBuilder] ショップの作り込みを置いて保存しました。");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    /// <summary>作り込み（ShopDecor）がもう置いてあるか（ショールームの下も探す）。</summary>
    public static bool Has(Scene scene)
    {
        foreach (GameObject r in scene.GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                if (t.name == RootName) return true;
        return false;
    }

    /// <summary>作り込みを置き直す（前のものは消す）。保存は呼ぶ側で。</summary>
    public static void Build(Scene scene)
    {
        // 前に置いたもの（ショールームの下。前の版ではシーンの直下）を全部消す
        foreach (GameObject r in scene.GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name == RootName) Object.DestroyImmediate(t.gameObject);
        if (AssetDatabase.IsValidFolder(Folder)) AssetDatabase.DeleteAsset(Folder);
        UiFactory.EnsureFolder(Folder);
        Prim.ClearCache();

        GameObject rootGo = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(rootGo, scene);
        // ショールーム（ShopBuilding）と一緒に出し入れされるように、その下に置く（屋外の場所を選ぶとショールームは隠れる）
        GameObject building = UiFactory.FindRoot(scene, ShopSpotsBuilder.ShowroomName);
        Transform root = rootGo.transform;
        if (building != null) root.SetParent(building.transform, false);
        ShopYard.Build(root);
        if (building != null)
        {
            ShopSpot spot = building.GetComponent<ShopSpot>();
            if (spot != null)
            {
                spot.displayName = "用品センター";
                spot.indoor = false;
                spot.defaultTime = TimeOfDay.Mode.Night;
                spot.farClip = 900f;
                EditorUtility.SetDirty(spot);
            }
        }

        EditorUtility.DisplayProgressBar("ショップの作り込み", "材質を保存しています…", 0.4f);
        GarageDecorBuilder.SaveAssets(root, Folder);
        GarageDecorBuilder.MarkStatic(root);
        GarageDecorBuilder.MarkBuildingStatic(scene, ShopSpotsBuilder.ShowroomName);
    }
}
