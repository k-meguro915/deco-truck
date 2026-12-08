// 依頼の CSV に行を足す（一括作成用。JobCsvTool の続き）
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;

public static partial class JobCsvTool
{
    /// <summary>CSV にある依頼の id（CSV が無ければ空）。</summary>
    public static HashSet<string> CsvIds()
    {
        HashSet<string> ids = new HashSet<string>();
        List<List<string>> table = ReadTable();
        if (table == null || table.Count == 0) return ids;
        int c = table[0].FindIndex(h => h.Trim().ToLowerInvariant() == "id");
        if (c < 0) return ids;
        for (int i = 1; i < table.Count; i++)
            if (c < table[i].Count && table[i][c].Trim().Length > 0) ids.Add(table[i][c].Trim());
        return ids;
    }

    static List<List<string>> ReadTable()
    {
        if (!File.Exists(CsvPath)) return null;
        string text;
        if (!ReadText(CsvPath, out text, new Result())) return null;
        return Parse(text);
    }

    /// <summary>
    /// CSV の最後に行を足し、取り込む。行は「列の名前 → 値」。同じ id の行が CSV にあれば足さない。
    /// CSV が無いときは、先に今の依頼のアセットを書き出す（CSV に無い依頼が一覧から外れないように）。
    /// 足りない列（origin_ic など）は見出しに足す。
    /// </summary>
    public static Result AppendRows(List<Dictionary<string, string>> rows, out int added, out int skipped)
    {
        added = 0;
        skipped = 0;
        if (!File.Exists(CsvPath)) Export(CsvPath);
        List<List<string>> table = ReadTable();
        if (table == null) { Result bad = new Result(); bad.errors.Add(CsvPath + " を読めません。"); return bad; }
        while (table.Count > 0 && table[table.Count - 1].TrueForAll(x => x.Trim().Length == 0)) table.RemoveAt(table.Count - 1);
        if (table.Count == 0) table.Add(new List<string>(Columns));

        List<string> header = table[0];
        foreach (string c in Columns)
            if (!header.Exists(h => h.Trim().ToLowerInvariant() == c)) header.Add(c);
        HashSet<string> ids = CsvIds();

        foreach (Dictionary<string, string> row in rows)
        {
            string id;
            if (!row.TryGetValue("id", out id) || ids.Contains(id)) { skipped++; continue; }
            ids.Add(id);
            List<string> cells = new List<string>();
            foreach (string h in header)
            {
                string v;
                cells.Add(row.TryGetValue(h.Trim().ToLowerInvariant(), out v) ? v : "");
            }
            table.Add(cells);
            added++;
        }

        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < table.Count; i++)
        {
            List<string> cells = table[i];
            while (cells.Count < header.Count) cells.Add("");
            for (int k = 0; k < cells.Count; k++) cells[k] = Quote(cells[k]);
            sb.Append(string.Join(",", cells)).Append("\r\n");
        }
        writing = true;
        try
        {
            File.WriteAllText(CsvPath, sb.ToString(), new UTF8Encoding(true));
            AssetDatabase.ImportAsset(CsvPath);
        }
        finally { writing = false; }
        return Import(CsvPath);
    }
}
