// 依頼の CSV の値の読み取り（数・はい/いいえ。JobCsvTool の続き）
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;

public static partial class JobCsvTool
{
    static int Int(string s, int def, string name, List<string> bad)
    {
        if (s.Length == 0) return def;
        int v;
        string t = s.Replace(",", "").Replace("¥", "").Replace("円", "");
        if (int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
        bad.Add(name + "「" + s + "」が整数でない");
        return def;
    }

    static float Float(string s, float def, string name, List<string> bad)
    {
        if (s.Length == 0) return def;
        float v;
        if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
        bad.Add(name + "「" + s + "」が数でない");
        return def;
    }

    static bool Bool(string s, bool def, string name, List<string> bad)
    {
        if (s.Length == 0) return def;
        switch (s.ToLowerInvariant())
        {
            case "true": case "1": case "yes": case "on": case "○": case "はい": return true;
            case "false": case "0": case "no": case "off": case "×": case "いいえ": return false;
        }
        bad.Add(name + "「" + s + "」は TRUE か FALSE");
        return def;
    }

    static bool ReadBytes(string path, out byte[] bytes, Result r)
    {
        bytes = null;
        try { bytes = File.ReadAllBytes(path); return true; }
        catch (System.IO.IOException e)
        {
            r.errors.Add(path + " を読めません（開いたままなら閉じてください）：" + e.Message);
            return false;
        }
    }

    static bool DecodeUtf8(byte[] bytes, out string text)
    {
        text = null;
        try { text = new System.Text.UTF8Encoding(false, true).GetString(bytes); }
        catch (System.Text.DecoderFallbackException) { return false; }
        text = text.TrimStart((char)0xFEFF);
        return true;
    }

    static bool DecodeSjis(byte[] bytes, out string text)
    {
        text = null;
        try { text = System.Text.Encoding.GetEncoding(932).GetString(bytes); return true; }
        catch (System.Exception) { return false; }
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
    }
}
