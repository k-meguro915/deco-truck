// 依頼の CSV の読み込み・書き出し（エディタ専用）
// ・依頼の中身は CSV（Assets/DekotoraLegend/Data/Csv/jobs.csv）で管理し、ここで JobData アセット（Data/Resources/Jobs）に取り込む
// ・荷物は Unity で作る CargoData（Resources/Cargo）。CSV の cargo に荷物の ID か名前を書く（壊れやすさなどは荷物のアセットで直す）
// ・届け先は Unity で作る DestinationData（Resources/Destinations）。CSV の destination_id でつなぐ
// ・宣伝走行のブランドは BrandData（Resources/Brands）。CSV の brand にブランドの ID か名前を書く
// ・CSV を保存し直すと自動で取り込む。「データツール → 依頼 → …」からも実行できる
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DekotoraLegend;
using UnityEditor;
using UnityEngine;

public static partial class JobCsvTool
{
    public const string CsvPath = "Assets/DekotoraLegend/Data/Csv/jobs.csv";
    const string JobFolder = "Assets/DekotoraLegend/Data/Resources/" + JobCatalog.ResourceFolder;

    /// <summary>CSV の列（1行目の見出し）。並び順は自由。id・name・destination_id は必須。</summary>
    static readonly string[] Columns =
    {
        "id", "name", "cargo", "area", "destination_id", "origin_ic", "reward", "penalty", "cargo_kg",
        "time_limit_sec", "required_popularity", "required_trust", "sort_order", "available", "description",
        "kind", "viewer_goal", "required_fame", "brand",
    };
    static readonly string[] Required = { "id", "name", "destination_id" };

    static bool writing;   // 書き出し中は自動の取り込みをしない

    [DekoTool(DekoToolKind.Data, "依頼", "CSV から読み込む", 21, "CSV の内容で依頼のアセットを作る・直す")]
    public static void ImportFromMenu()
    {
        if (!File.Exists(CsvPath))
        {
            if (EditorUtility.DisplayDialog("依頼の CSV", CsvPath + " がありません。\n今の依頼のアセットから CSV を書き出しますか？", "書き出す", "やめる"))
                ExportFromMenu();
            return;
        }
        Result r = Import(CsvPath);
        EditorUtility.DisplayDialog("依頼の CSV を読み込みました", r.Summary(), "OK");
    }

    [DekoTool(DekoToolKind.Data, "依頼", "CSV に書き出す", 22, "今の依頼のアセットを CSV に書き出す")]
    public static void ExportFromMenu()
    {
        if (File.Exists(CsvPath) && !EditorUtility.DisplayDialog("依頼の CSV", CsvPath + " を今の依頼のアセットの内容で上書きします。\nCSV だけで直した所があれば消えます。", "上書きする", "やめる"))
            return;
        int n = Export(CsvPath);
        EditorUtility.DisplayDialog("依頼の CSV を書き出しました", n + " 件を " + CsvPath + " に書き出しました（UTF-8）。", "OK");
        EditorUtility.RevealInFinder(CsvPath);
    }

    [DekoTool(DekoToolKind.Data, "依頼", "CSV を開く", 20, "依頼の CSV を開く（保存し直すと自動で取り込む）")]
    public static void OpenCsv()
    {
        if (!File.Exists(CsvPath)) { ImportFromMenu(); return; }
        EditorUtility.OpenWithDefaultApp(CsvPath);
    }

    /// <summary>CSV を保存し直したら自動で取り込む。</summary>
    class AutoImport : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (writing) return;
            foreach (string p in imported)
            {
                if (!string.Equals(p.Replace('\\', '/'), CsvPath, StringComparison.OrdinalIgnoreCase)) continue;
                EditorApplication.delayCall += () =>   // アセットの作成は、取り込みの処理が終わってから
                {
                    Result r = Import(CsvPath);
                    if (r.errors.Count > 0) Debug.LogError("[JobCsvTool] " + r.Summary());
                    else Debug.Log("[JobCsvTool] " + r.Summary());
                };
                return;
            }
        }
    }

    public class Result
    {
        public int created, updated, hidden, rows;
        public readonly List<string> errors = new List<string>();
        public readonly List<string> hiddenIds = new List<string>();

        public string Summary()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(rows).Append(" 行を読みました。新しく作った依頼 ").Append(created).Append(" 件・更新 ").Append(updated).Append(" 件");
            if (hidden > 0) sb.Append("・CSV に無いので一覧から外した依頼 ").Append(hidden).Append(" 件（").Append(string.Join("、", hiddenIds)).Append("）");
            sb.Append("。");
            if (errors.Count > 0)
            {
                sb.Append("\n\n読み込めなかった行が ").Append(errors.Count).Append(" つあります（その行の依頼は変えていません）：");
                for (int i = 0; i < errors.Count && i < 20; i++) sb.Append("\n・").Append(errors[i]);
                if (errors.Count > 20) sb.Append("\n…ほか ").Append(errors.Count - 20).Append(" 件（コンソールに全部出しています）");
                foreach (string e in errors) Debug.LogWarning("[JobCsvTool] " + e);
            }
            return sb.ToString();
        }
    }
}
