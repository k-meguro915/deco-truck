// 依頼の標準アセットを Resources/Jobs に作る（エディタ専用）
// ・依頼のアセットが1つも無いときは、エディタを開いたときに自動で作る
// ・メニュー「デコトラ・レジェンド → 依頼の標準アセットを作る」で、足りないものだけ作り直せる（既存のアセットは上書きしない）
using System.IO;
using DekotoraLegend;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class JobAssetGenerator
{
    const string Folder = "Assets/DekotoraLegend/Resources/" + JobCatalog.ResourceFolder;

    static JobAssetGenerator()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.FindAssets("t:" + nameof(JobData), new[] { "Assets" }).Length == 0) Generate();
        };
    }

    [MenuItem("デコトラ・レジェンド/依頼の標準アセットを作る")]
    public static void Generate()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
        }
        int made = 0;
        foreach (JobData j in JobDefaults.Create())
        {
            string path = Folder + "/" + j.name + ".asset";
            if (File.Exists(path)) { Object.DestroyImmediate(j); continue; }
            AssetDatabase.CreateAsset(j, path);
            made++;
        }
        AssetDatabase.SaveAssets();
        JobCatalog.Reload();
        Debug.Log("[JobAssetGenerator] 依頼のアセットを " + made + " 個作りました（" + Folder + "）");
    }
}
