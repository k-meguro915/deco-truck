// カスタマイズパーツの標準アセットを Resources/Parts に作る（エディタ専用）
// ・パーツのアセットが1つも無いときは、エディタを開いたときに自動で作る
// ・メニュー「デコトラ・レジェンド → パーツの標準アセットを作る」で、足りないものだけ作り直せる（既存のアセットは上書きしない）
using System.IO;
using DekotoraLegend;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class PartAssetGenerator
{
    const string Folder = "Assets/DekotoraLegend/Data/Resources/Parts";

    static PartAssetGenerator()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.FindAssets("t:" + nameof(CustomPart), new[] { "Assets" }).Length == 0) Generate();
        };
    }

    [MenuItem("デコトラ・レジェンド/パーツの標準アセットを作る")]
    public static void Generate()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
        }
        int made = 0;
        foreach (CustomPart p in PartDefaults.Create())
        {
            string path = Folder + "/" + p.name + ".asset";
            if (File.Exists(path)) { Object.DestroyImmediate(p); continue; }
            AssetDatabase.CreateAsset(p, path);
            made++;
        }
        AssetDatabase.SaveAssets();
        PartCatalog.Reload();
        Debug.Log("[PartAssetGenerator] パーツのアセットを " + made + " 個作りました（" + Folder + "）");
    }
}
