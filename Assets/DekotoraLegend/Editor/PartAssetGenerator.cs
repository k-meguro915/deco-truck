// カスタマイズパーツの標準アセットを Resources/Parts に作る（エディタ専用）
// ・標準のパーツ（PartDefaults）のうちアセットが無いものは、エディタを開いたとき（スクリプトを読み直したとき）に自動で作る
// ・「データツール → 標準アセット → パーツ」で、足りないものだけ作り直せる（既存のアセットは上書きしない）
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
            // 標準のパーツが増えたら（PartDefaults に足したら）、足りない分だけ自動で作る
            if (AnyMissing()) Generate();
        };
    }

    /// <summary>PartDefaults にあって、まだアセットになっていないパーツがあるか。</summary>
    static bool AnyMissing()
    {
        bool missing = false;
        foreach (CustomPart p in PartDefaults.Create())
        {
            if (!File.Exists(Folder + "/" + p.name + ".asset")) missing = true;
            Object.DestroyImmediate(p);
        }
        return missing;
    }

    [DekoTool(DekoToolKind.Data, "標準アセット", "パーツ", 10, "足りないパーツのアセットだけ作る（あるものは上書きしない）")]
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
