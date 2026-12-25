// 依頼の標準アセットを Resources/Jobs に作る（エディタ専用）
// ・依頼のアセットが1つも無いときは、エディタを開いたときに自動で作る
// ・「データツール → 標準アセット → 依頼」（届け先も同じ所）で、足りないものだけ作り直せる（既存のアセットは上書きしない）
using System.IO;
using DekotoraLegend;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class JobAssetGenerator
{
    const string Folder = "Assets/DekotoraLegend/Data/Resources/" + JobCatalog.ResourceFolder;
    const string DestFolder = "Assets/DekotoraLegend/Data/Resources/" + DestinationCatalog.ResourceFolder;
    const string CargoFolder = "Assets/DekotoraLegend/Data/Resources/" + CargoCatalog.ResourceFolder;
    const string BrandFolder = "Assets/DekotoraLegend/Data/Resources/" + BrandCatalog.ResourceFolder;
    const string AreaFolder = "Assets/DekotoraLegend/Data/Resources/" + AreaCatalog.ResourceFolder;

    static JobAssetGenerator()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.FindAssets("t:" + nameof(AreaData), new[] { "Assets" }).Length == 0) GenerateAreas();
            if (AssetDatabase.FindAssets("t:" + nameof(DestinationData), new[] { "Assets" }).Length == 0) GenerateDestinations();
            if (AssetDatabase.FindAssets("t:" + nameof(CargoData), new[] { "Assets" }).Length == 0) GenerateCargos();
            if (AssetDatabase.FindAssets("t:" + nameof(BrandData), new[] { "Assets" }).Length == 0) GenerateBrands();
            if (AssetDatabase.FindAssets("t:" + nameof(JobData), new[] { "Assets" }).Length == 0) Generate();
            if (AssetDatabase.FindAssets("t:" + nameof(OriginIcTable), new[] { "Assets" }).Length == 0) HighwayAssetTool.EnsureOriginTable();
        };
    }

    [DekoTool(DekoToolKind.Data, "標準アセット", "エリア", 12, "足りないエリアだけ作る（あるもの・写した地図の形は上書きしない）")]
    public static void GenerateAreas()
    {
        if (!AssetDatabase.IsValidFolder(AreaFolder))
        {
            Directory.CreateDirectory(AreaFolder);
            AssetDatabase.Refresh();
        }
        int made = 0;
        foreach (AreaData a in AreaDefaults.Create())
        {
            string path = AreaFolder + "/" + a.name + ".asset";
            if (File.Exists(path)) { Object.DestroyImmediate(a); continue; }
            AssetDatabase.CreateAsset(a, path);
            made++;
        }
        AssetDatabase.SaveAssets();
        AreaCatalog.Reload();
        Debug.Log("[JobAssetGenerator] エリアのアセットを " + made + " 個作りました（" + AreaFolder + "）");
    }

    [DekoTool(DekoToolKind.Data, "標準アセット", "届け先", 13, "足りない届け先だけ作る")]
    public static void GenerateDestinations()
    {
        if (!AssetDatabase.IsValidFolder(DestFolder))
        {
            Directory.CreateDirectory(DestFolder);
            AssetDatabase.Refresh();
        }
        int made = 0;
        foreach (DestinationData d in DestinationDefaults.Create())
        {
            string path = DestFolder + "/" + d.name + ".asset";
            if (File.Exists(path)) { Object.DestroyImmediate(d); continue; }
            AssetDatabase.CreateAsset(d, path);
            made++;
        }
        AssetDatabase.SaveAssets();
        DestinationCatalog.Reload();
        Debug.Log("[JobAssetGenerator] 届け先のアセットを " + made + " 個作りました（" + DestFolder + "）");
    }

    [DekoTool(DekoToolKind.Data, "標準アセット", "荷物", 14, "足りない荷物だけ作る")]
    public static void GenerateCargos()
    {
        if (!AssetDatabase.IsValidFolder(CargoFolder))
        {
            Directory.CreateDirectory(CargoFolder);
            AssetDatabase.Refresh();
        }
        int made = 0;
        foreach (CargoData c in CargoDefaults.Create())
        {
            string path = CargoFolder + "/" + c.name + ".asset";
            if (File.Exists(path)) { Object.DestroyImmediate(c); continue; }
            AssetDatabase.CreateAsset(c, path);
            made++;
        }
        AssetDatabase.SaveAssets();
        CargoCatalog.Reload();
        Debug.Log("[JobAssetGenerator] 荷物のアセットを " + made + " 個作りました（" + CargoFolder + "）");
    }

    [DekoTool(DekoToolKind.Data, "標準アセット", "ブランド", 16, "宣伝走行のブランドの、足りないものだけ作る")]
    public static void GenerateBrands()
    {
        if (!AssetDatabase.IsValidFolder(BrandFolder))
        {
            Directory.CreateDirectory(BrandFolder);
            AssetDatabase.Refresh();
        }
        int made = 0;
        foreach (BrandData b in BrandDefaults.Create())
        {
            string path = BrandFolder + "/" + b.name + ".asset";
            if (File.Exists(path)) { Object.DestroyImmediate(b); continue; }
            AssetDatabase.CreateAsset(b, path);
            made++;
        }
        AssetDatabase.SaveAssets();
        BrandCatalog.Reload();
        Debug.Log("[JobAssetGenerator] ブランドのアセットを " + made + " 個作りました（" + BrandFolder + "）");
    }

    [DekoTool(DekoToolKind.Data, "標準アセット", "依頼", 15, "足りない依頼だけ作る")]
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
