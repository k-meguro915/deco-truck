// 長距離便のアセットを作る（エディタ専用）
// ・高速の届け先：路線の出口のある IC ごとに hw_○○IC を Resources/Destinations に作る（あるものは上書きしない）
// ・出発ICの解放表：Resources/HighwayOrigins が無ければ標準の表で作る
using System.IO;
using DekotoraLegend;
using UnityEditor;
using UnityEngine;

public static class HighwayAssetTool
{
    const string DestFolder = "Assets/DekotoraLegend/Data/Resources/" + DestinationCatalog.ResourceFolder + "/Highway";
    public const string OriginPath = "Assets/DekotoraLegend/Data/Resources/" + OriginIcTable.ResourceName + ".asset";

    /// <summary>IC の表示名から作る届け先の ID（例：名古屋IC → hw_名古屋IC）。</summary>
    public static string DestId(string icLabel)
    {
        string s = icLabel.Replace("/", "_").Replace(" ", "");
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return "hw_" + s;
    }

    [DekoTool(DekoToolKind.Data, "高速", "届け先を IC からまとめて作る", 30, "高速の IC から、届け先のアセットをまとめて作る")]
    public static void CreateDestinationsFromMenu()
    {
        int made = CreateDestinations(HighwayJobs.DefaultRoute);
        EditorUtility.DisplayDialog("高速の届け先", made + " 個の届け先を " + DestFolder + " に作りました（あるものはそのまま）。", "OK");
    }

    public static int CreateDestinations(string routeResource)
    {
        HighwayRoute r = HighwayRoute.Load(routeResource);
        if (r == null) { Debug.LogError("[HighwayAssetTool] 路線データが無い：" + routeResource); return 0; }
        if (!AssetDatabase.IsValidFolder(DestFolder))
        {
            Directory.CreateDirectory(DestFolder);
            AssetDatabase.Refresh();
        }
        int made = 0;
        foreach (HighwayRoute.Joint j in r.Joints)
        {
            if (!j.Selectable || !(j.CanExit(1f) || j.CanExit(-1f))) continue;
            string id = DestId(j.Label);
            if (DestinationCatalog.Has(id)) continue;
            string path = DestFolder + "/" + id + ".asset";
            if (File.Exists(path)) continue;
            DestinationData d = ScriptableObject.CreateInstance<DestinationData>();
            d.kind = DestinationKind.Highway;
            d.highwayRoute = routeResource;
            d.exitIc = j.Label;
            d.centerName = j.Place + "物流センター";
            d.displayName = j.Label;
            d.placeName = d.centerName;
            d.courseIndex = 0;
            d.approxKm = 0f;
            d.radioCaller = d.centerName;
            d.radioLine = "お疲れさまです！ 出口を降りたら、そのまま搬入口へお願いします。";
            AssetDatabase.CreateAsset(d, path);
            made++;
        }
        AssetDatabase.SaveAssets();
        DestinationCatalog.Reload();
        return made;
    }

    [DekoTool(DekoToolKind.Data, "高速", "出発ICの解放表を開く", 31, "信頼・人気でどの出発 IC が開くかの表を、Project で選んで開く")]
    public static void OpenOriginTable()
    {
        Selection.activeObject = EnsureOriginTable();
        EditorGUIUtility.PingObject(Selection.activeObject);
    }

    /// <summary>出発ICの解放表（無ければ標準の表で作る）。</summary>
    public static OriginIcTable EnsureOriginTable()
    {
        OriginIcTable t = AssetDatabase.LoadAssetAtPath<OriginIcTable>(OriginPath);
        if (t != null) return t;
        t = ScriptableObject.CreateInstance<OriginIcTable>();
        OriginIcTable.FillDefaults(t);
        AssetDatabase.CreateAsset(t, OriginPath);
        AssetDatabase.SaveAssets();
        OriginIcTable.Reload();
        return t;
    }
}
