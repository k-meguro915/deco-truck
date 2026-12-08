// 依頼の CSV を行と列に分ける（JobCsvTool の続き）
using System.Collections.Generic;
using System.Text;

public static partial class JobCsvTool
{
    static string Quote(string s)
    {
        if (s == null) return "";
        if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return s;
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }

    /// <summary>UTF-8（BOM の有無どちらも）で読み、読めなければ Shift_JIS で読む。</summary>
    static bool ReadText(string path, out string text, Result r)
    {
        text = null;
        byte[] bytes;
        if (!ReadBytes(path, out bytes, r)) return false;
        if (DecodeUtf8(bytes, out text)) return true;
        if (DecodeSjis(bytes, out text)) return true;
        r.errors.Add("CSV の文字コードが読めません。UTF-8 で保存してください。");
        return false;
    }

    /// <summary>CSV を行と列に分ける（"" の中のコンマ・改行と、"" の重ね書きに対応）。</summary>
    static List<List<string>> Parse(string text)
    {
        List<List<string>> rows = new List<List<string>>();
        List<string> row = new List<string>();
        StringBuilder cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (quoted)
            {
                if (c != '"') { cell.Append(c); continue; }
                if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else quoted = false;
                continue;
            }
            if (c == '"') quoted = true;
            else if (c == ',') { row.Add(cell.ToString()); cell.Length = 0; }
            else if (c == '\r' || c == '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(cell.ToString());
                cell.Length = 0;
                rows.Add(row);
                row = new List<string>();
            }
            else cell.Append(c);
        }
        if (cell.Length > 0 || row.Count > 0)
        {
            row.Add(cell.ToString());
            rows.Add(row);
        }
        return rows;
    }
}
