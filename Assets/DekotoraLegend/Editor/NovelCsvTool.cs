// ノベルの台本を CSV から作る（エディタ専用）
// ・Data/Csv/Novel の CSV 1つが台本（NovelScript）1つになる。ファイル名が台本の名前（Resources/Novel/Scripts/<ファイル名>.asset）
// ・op.csv はオープニング（Opening シーン）の台本。ほかはイベント（Resources/NovelEvents）から流す
// ・CSV の1行目は見出し。列：Speaker（話す人）, Text（文）, Background（背景）, Portrait（立ち絵）, Cue（演出）
//   （日本語の見出し「話す人・文・背景・立ち絵・演出」でもよい。Text 以外の列は無くてもよい）
//   ・演出は、その行で始める演出の名前（オープニングのカメラの切り替えなど。名前は OpeningStage を参照）
//   ・話す人が空なら地の文
//   ・背景・立ち絵は、画像のファイル名（拡張子なし）。プロジェクトの中から探す（Novel フォルダの中を先に見る）
//   ・背景に「-」と書くと背景を消して、後ろのゲームの画面を見せる。立ち絵に「-」と書くと立ち絵を消す
// ・Excel で直すときは「CSV UTF-8（コンマ区切り）」で保存する。セルの中の改行はそのまま1行の中の改行になる
// ・すでにある台本は中身だけ入れ替える（イベントからの参照は切れない）
// ・台本がまだ1つも無いときは、エディタを開いたときに自動で読み込み、サンプルのイベントも作る
using System.Collections.Generic;
using System.IO;
using System.Text;
using DekotoraLegend;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class NovelCsvTool
{
    public const string CsvFolder = "Assets/DekotoraLegend/Data/Csv/Novel";
    public const string ScriptFolder = "Assets/DekotoraLegend/Data/Resources/Novel/Scripts";
    public const string ArtFolder = "Assets/DekotoraLegend/Novel";
    public const string EventFolder = "Assets/DekotoraLegend/Data/Resources/" + NovelDirector.EventsPath;

    static NovelCsvTool()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.IsValidFolder(ScriptFolder) || !Directory.Exists(CsvFolder)) return;
            ImportAll();
            MakeSampleEvents();
        };
    }

    [DekoTool(DekoToolKind.Data, "ノベル", "CSV から台本を読み込む", 50, "Data/Novel の CSV から台本を作る")]
    public static void ImportFromMenu()
    {
        int n = ImportAll();
        EditorUtility.DisplayDialog("ノベルの台本", n + " 本の台本を読み込みました（" + CsvFolder + " → " + ScriptFolder + "）。\n警告はコンソールに出ています。", "OK");
    }

    [DekoTool(DekoToolKind.Data, "ノベル", "サンプルのイベントを作る", 51, "確かめ用のノベルのイベントを作る")]
    public static void SampleEventsFromMenu()
    {
        int n = MakeSampleEvents();
        Debug.Log("[NovelCsvTool] サンプルのイベントを " + n + " 個作りました（あるものはそのまま）：" + EventFolder);
    }

    // =====================================================================
    // 台本の読み込み
    // =====================================================================
    public static int ImportAll()
    {
        if (!Directory.Exists(CsvFolder)) { Debug.LogWarning("[NovelCsvTool] " + CsvFolder + " がありません。"); return 0; }
        EnsureFolder(ScriptFolder);
        int count = 0;
        foreach (string path in Directory.GetFiles(CsvFolder, "*.csv"))
        {
            string csvPath = path.Replace('\\', '/');
            string name = Path.GetFileNameWithoutExtension(csvPath);
            List<NovelLine> lines = Parse(csvPath);
            if (lines == null) continue;

            string assetPath = ScriptFolder + "/" + name + ".asset";
            NovelScript script = AssetDatabase.LoadAssetAtPath<NovelScript>(assetPath);
            if (script == null)
            {
                script = ScriptableObject.CreateInstance<NovelScript>();
                script.lines = lines;
                AssetDatabase.CreateAsset(script, assetPath);
            }
            else
            {
                Undo.RecordObject(script, "CSV から台本を読み込む");
                script.lines = lines;
                EditorUtility.SetDirty(script);
            }
            count++;
            Debug.Log("[NovelCsvTool] " + csvPath + " → " + assetPath + "（" + lines.Count + " 行）");
        }
        AssetDatabase.SaveAssets();
        return count;
    }

    static List<NovelLine> Parse(string csvPath)
    {
        List<List<string>> rows = ParseCsvContent(File.ReadAllText(csvPath, Encoding.UTF8));
        if (rows.Count == 0) { Debug.LogWarning("[NovelCsvTool] " + csvPath + " が空です。"); return null; }

        List<string> header = rows[0];
        int speakerCol = Column(header, "Speaker", "話す人");
        int textCol = Column(header, "Text", "文");
        int bgCol = Column(header, "Background", "背景");
        int portraitCol = Column(header, "Portrait", "立ち絵");
        int cueCol = Column(header, "Cue", "演出");
        if (textCol < 0)
        {
            Debug.LogError("[NovelCsvTool] " + csvPath + "：1行目（見出し）に Text（文）の列がありません。");
            return null;
        }

        List<NovelLine> result = new List<NovelLine>();
        for (int i = 1; i < rows.Count; i++)
        {
            List<string> row = rows[i];
            string text = Cell(row, textCol);
            string speaker = Cell(row, speakerCol).Trim();
            string bg = Cell(row, bgCol).Trim();
            string portrait = Cell(row, portraitCol).Trim();
            if (string.IsNullOrWhiteSpace(text) && speaker.Length == 0 && bg.Length == 0 && portrait.Length == 0) continue;   // 空の行

            NovelLine line = new NovelLine { speakerName = speaker, text = text, cue = Cell(row, cueCol).Trim() };
            if (bg == "-") line.clearBackground = true;
            else if (bg.Length > 0)
            {
                line.background = FindTexture(bg);
                if (line.background == null) Debug.LogWarning("[NovelCsvTool] " + csvPath + " の " + (i + 1) + " 行目：背景の画像「" + bg + "」が見つかりません。");
            }
            if (portrait == "-") line.hidePortrait = true;
            else if (portrait.Length > 0)
            {
                line.portrait = FindTexture(portrait);
                if (line.portrait == null) Debug.LogWarning("[NovelCsvTool] " + csvPath + " の " + (i + 1) + " 行目：立ち絵の画像「" + portrait + "」が見つかりません。");
            }
            result.Add(line);
        }
        return result;
    }

    static int Column(List<string> header, string en, string ja)
    {
        for (int i = 0; i < header.Count; i++)
        {
            string h = header[i] != null ? header[i].Trim() : "";
            if (string.Equals(h, en, System.StringComparison.OrdinalIgnoreCase) || h == ja) return i;
        }
        return -1;
    }

    static string Cell(List<string> row, int col)
    {
        return col >= 0 && col < row.Count && row[col] != null ? row[col] : "";
    }

    /// <summary>名前が一致する画像を探す（Novel フォルダの中を先に見る。ファイル名が完全に一致するものだけ）。</summary>
    static Texture2D FindTexture(string name)
    {
        Texture2D found = null;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D " + name))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(path) != name) continue;
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) continue;
            if (path.StartsWith(ArtFolder + "/")) return tex;
            if (found == null) found = tex;
        }
        return found;
    }

    /// <summary>ダブルクォートで囲まれたセルの中の改行・カンマに対応した CSV の読み取り。</summary>
    static List<List<string>> ParseCsvContent(string content)
    {
        List<List<string>> rows = new List<List<string>>();
        List<string> row = new List<string>();
        StringBuilder field = new StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < content.Length; i++)
        {
            char c = content[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < content.Length && content[i + 1] == '"') { field.Append('"'); i++; }
                    else inQuotes = false;
                }
                else if (c != '\r') field.Append(c);
            }
            else if (c == '"') inQuotes = true;
            else if (c == ',') { row.Add(field.ToString()); field.Length = 0; }
            else if (c == '\r') { }
            else if (c == '\n')
            {
                row.Add(field.ToString());
                field.Length = 0;
                rows.Add(row);
                row = new List<string>();
            }
            else if (c != '﻿') field.Append(c);
        }
        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }
        return rows;
    }

    // =====================================================================
    // サンプルのイベント（Data/Csv/Novel のサンプルの台本を流す）
    // =====================================================================
    static int MakeSampleEvents()
    {
        EnsureFolder(EventFolder);
        int n = 0;
        n += SampleEvent("10_FirstDriveStart", "drive_start_first", NovelTiming.DriveStart, null);
        n += SampleEvent("20_ArrivePort", "arrive_port", NovelTiming.Arrive, e => { e.destinationId = "port"; });
        n += SampleEvent("30_FirstDelivery", "first_delivery", NovelTiming.AfterDelivery, e => { e.minDeliveries = 1; });
        n += SampleEvent("90_Chapter1Clear", "ch1_clear", NovelTiming.ChapterClear, e => { e.priority = 10; e.setFlag = "ch1_cleared"; });
        AssetDatabase.SaveAssets();
        return n;
    }

    static int SampleEvent(string id, string scriptName, NovelTiming timing, System.Action<NovelEvent> setup)
    {
        string path = EventFolder + "/" + id + ".asset";
        if (AssetDatabase.LoadAssetAtPath<NovelEvent>(path) != null) return 0;
        NovelScript script = AssetDatabase.LoadAssetAtPath<NovelScript>(ScriptFolder + "/" + scriptName + ".asset");
        if (script == null) { Debug.LogWarning("[NovelCsvTool] サンプルの台本「" + scriptName + "」がありません。"); return 0; }
        NovelEvent e = ScriptableObject.CreateInstance<NovelEvent>();
        e.script = script;
        e.timing = timing;
        if (setup != null) setup(e);
        AssetDatabase.CreateAsset(e, path);
        return 1;
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
    }
}
