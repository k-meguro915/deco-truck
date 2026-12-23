// 長距離便の一括作成（エディタ専用）
// 出発IC（解放表から）× 高速の届け先 の組み合わせを CSV に行として足し、取り込む。
// 走れない組み合わせ（入口・出口が無い、近すぎる）と、CSV にもうある id は足さない。
using System.Collections.Generic;
using System.Globalization;
using DekotoraLegend;
using UnityEditor;
using UnityEngine;

public class HighwayJobBulkWindow : EditorWindow
{
    [SerializeField] List<string> origins = new List<string>();
    [SerializeField] List<string> dests = new List<string>();
    [SerializeField] bool townOnly;
    [SerializeField] string cargoList = "衣料品, 冷凍食品, 家電製品, 自動車部品, 飲料, 雑貨, 地方の銘菓";
    [SerializeField] float rewardRate = 1f;
    [SerializeField] string idPattern = "lh_{from}_{to}";
    [SerializeField] string namePattern = "{to}へ{cargo}";
    [SerializeField] int sortOrder = 100;
    [SerializeField] int requiredPopularity = 0;
    [SerializeField] bool initialized;
    Vector2 scroll;

    class Plan
    {
        public readonly List<Dictionary<string, string>> rows = new List<Dictionary<string, string>>();
        public int impossible, existing;
        public readonly List<string> reasons = new List<string>();
    }

    [DekoTool(DekoToolKind.Data, "依頼", "長距離便の一括作成", 23, "長距離便をまとめて作るウィンドウを開く")]
    public static void Open()
    {
        GetWindow<HighwayJobBulkWindow>("長距離便の一括作成").minSize = new Vector2(520f, 560f);
    }

    void OnEnable()
    {
        if (initialized) return;
        initialized = true;
        OriginIcTable t = OriginIcTable.Load();
        if (t != null) foreach (OriginIcTable.Entry e in t.entries) if (e != null && e.ic.Length > 0) origins.Add(e.ic);
        foreach (DestinationData d in DestinationCatalog.All) if (d.IsHighway) dests.Add(d.Id);
    }

    void OnGUI()
    {
        OriginIcTable table = OriginIcTable.Load();
        List<DestinationData> hw = new List<DestinationData>();
        foreach (DestinationData d in DestinationCatalog.All) if (d.IsHighway) hw.Add(d);

        if (table == null || hw.Count == 0)
        {
            EditorGUILayout.HelpBox("出発ICの解放表か、高速の届け先がまだありません。", MessageType.Warning);
            if (table == null && GUILayout.Button("出発ICの解放表を作る")) { HighwayAssetTool.EnsureOriginTable(); initialized = false; OnEnable(); }
            if (hw.Count == 0 && GUILayout.Button("高速の届け先を IC からまとめて作る")) { HighwayAssetTool.CreateDestinations(HighwayJobs.DefaultRoute); initialized = false; OnEnable(); }
            return;
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("出発IC（解放表から）", EditorStyles.boldLabel);
        foreach (OriginIcTable.Entry e in table.entries)
        {
            if (e == null || e.ic.Length == 0) continue;
            string label = e.ic + "（信頼 " + e.requiredTrust + "・人気 " + e.requiredPopularity + "）";
            Toggle(origins, e.ic, label);
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("到着（高速の届け先）", EditorStyles.boldLabel);
        townOnly = EditorGUILayout.ToggleLeft("町の届け先が付いたものだけ", townOnly);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("すべて選ぶ")) { dests.Clear(); foreach (DestinationData d in hw) dests.Add(d.Id); }
        if (GUILayout.Button("すべて外す")) dests.Clear();
        EditorGUILayout.EndHorizontal();
        foreach (DestinationData d in hw)
        {
            if (townOnly && d.townDestinationId.Length == 0) continue;
            Toggle(dests, d.Id, d.exitIc + (d.townDestinationId.Length > 0 ? " → 町：" + d.townDestinationId : "") + "（" + d.Id + "）");
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("中身", EditorStyles.boldLabel);
        cargoList = EditorGUILayout.TextField("荷物の候補（, で区切る）", cargoList);
        rewardRate = EditorGUILayout.FloatField(new GUIContent("報酬の倍率", "1 なら auto（取り込むときに距離から決める）。それ以外は計算した額を数字で書く"), rewardRate);
        idPattern = EditorGUILayout.TextField(new GUIContent("id の形", "{from} 出発IC の地名・{to} 到着IC の地名"), idPattern);
        namePattern = EditorGUILayout.TextField(new GUIContent("名前の形", "{from}・{to}・{cargo} が使える"), namePattern);
        sortOrder = EditorGUILayout.IntField("並び順", sortOrder);
        requiredPopularity = EditorGUILayout.IntField("必要な人気", requiredPopularity);

        Plan plan = Build(table, hw);
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("足す行 " + plan.rows.Count + " 件　／　走れない組み合わせ " + plan.impossible + " 件　／　CSV にもうある id " + plan.existing + " 件（どちらも足さない）",
            plan.rows.Count > 0 ? MessageType.Info : MessageType.Warning);
        for (int i = 0; i < plan.rows.Count && i < 12; i++)
        {
            Dictionary<string, string> r = plan.rows[i];
            EditorGUILayout.LabelField("・" + r["id"] + "　" + r["name"] + "　" + r["origin_ic"] + " → " + r["destination_id"] + "　報酬 " + r["reward"]);
        }
        if (plan.rows.Count > 12) EditorGUILayout.LabelField("…ほか " + (plan.rows.Count - 12) + " 件");
        if (plan.reasons.Count > 0)
        {
            EditorGUILayout.LabelField("足せないもの：", EditorStyles.miniBoldLabel);
            for (int i = 0; i < plan.reasons.Count && i < 8; i++) EditorGUILayout.LabelField("　" + plan.reasons[i], EditorStyles.miniLabel);
        }
        EditorGUILayout.EndScrollView();

        GUI.enabled = plan.rows.Count > 0;
        if (GUILayout.Button("CSV に " + plan.rows.Count + " 行を足して取り込む", GUILayout.Height(32f)))
        {
            int added, skipped;
            JobCsvTool.Result res = JobCsvTool.AppendRows(plan.rows, out added, out skipped);
            EditorUtility.DisplayDialog("長距離便の一括作成", added + " 行を " + JobCsvTool.CsvPath + " に足しました。\n\n" + res.Summary(), "OK");
        }
        GUI.enabled = true;
    }

    static void Toggle(List<string> list, string key, string label)
    {
        bool on = list.Contains(key);
        bool now = EditorGUILayout.ToggleLeft(label, on);
        if (now && !on) list.Add(key);
        else if (!now && on) list.Remove(key);
    }

    Plan Build(OriginIcTable table, List<DestinationData> hw)
    {
        Plan plan = new Plan();
        HashSet<string> have = CachedCsvIds();
        HashSet<string> mine = new HashSet<string>();
        List<CargoData> cargos = new List<CargoData>();
        foreach (string c in cargoList.Split(',', '、'))
        {
            if (c.Trim().Length == 0) continue;
            CargoData found = CargoCatalog.Find(c.Trim());
            if (found != null) cargos.Add(found);
            else plan.reasons.Add("荷物「" + c.Trim() + "」のアセットが無い（Resources/Cargo）");
        }
        if (cargos.Count == 0) return plan;
        CultureInfo ci = CultureInfo.InvariantCulture;

        foreach (OriginIcTable.Entry e in table.entries)
        {
            if (e == null || !origins.Contains(e.ic)) continue;
            foreach (DestinationData d in hw)
            {
                if (!dests.Contains(d.Id) || (townOnly && d.townDestinationId.Length == 0)) continue;
                HighwayRoute r = HighwayRoute.Load(d.highwayRoute);
                int from = HighwayJobs.FindIc(r, e.ic), to = HighwayJobs.FindIc(r, d.exitIc);
                string problem = HighwayJobs.Problem(r, from, to);
                if (problem != null)
                {
                    if (from != to) { plan.impossible++; plan.reasons.Add(e.ic + " → " + d.exitIc + "：" + problem); }
                    continue;
                }
                string fromPlace = r.Joints[from].Place, toPlace = r.Joints[to].Place;
                int h = StableHash(e.ic + d.exitIc);
                CargoData cargo = cargos[h % cargos.Count];
                int k = h % 7;
                string id = idPattern.Replace("{from}", fromPlace).Replace("{to}", toPlace).Replace(" ", "");
                if (have.Contains(id) || mine.Contains(id)) { plan.existing++; continue; }
                mine.Add(id);

                DestinationData town = HighwayJobs.Town(d);
                float km = HighwayJobs.Km(r, from, to) + (town != null ? town.approxKm : 0f);
                string reward = Mathf.Approximately(rewardRate, 1f) ? "auto"
                    : (Mathf.RoundToInt(HighwayJobs.AutoReward(km) * rewardRate / 1000f) * 1000).ToString(ci);

                Dictionary<string, string> row = new Dictionary<string, string>();
                row["id"] = id;
                row["name"] = namePattern.Replace("{from}", fromPlace).Replace("{to}", toPlace).Replace("{cargo}", cargo.displayName);
                row["cargo"] = cargo.Id;
                row["destination_id"] = d.Id;
                row["origin_ic"] = e.ic;
                row["reward"] = reward;
                row["penalty"] = "auto";
                row["cargo_kg"] = (2500f + (k * 700f) % 3500f).ToString(ci);
                row["time_limit_sec"] = "auto";
                row["required_popularity"] = requiredPopularity.ToString(ci);
                row["sort_order"] = sortOrder.ToString(ci);
                row["available"] = "TRUE";
                row["description"] = r.Name + "を " + e.ic + " から " + d.exitIc + " まで走る長距離便。"
                    + (town != null ? "降りたら " + town.placeName + " まで届ける。" : "");
                plan.rows.Add(row);
            }
        }
        return plan;
    }

    HashSet<string> csvIds;
    System.DateTime csvTime;

    /// <summary>CSV の id（画面を描くたびに読まないよう、ファイルが変わったときだけ読み直す）。</summary>
    HashSet<string> CachedCsvIds()
    {
        System.DateTime t = System.IO.File.Exists(JobCsvTool.CsvPath) ? System.IO.File.GetLastWriteTimeUtc(JobCsvTool.CsvPath) : System.DateTime.MinValue;
        if (csvIds == null || t != csvTime) { csvIds = JobCsvTool.CsvIds(); csvTime = t; }
        return csvIds;
    }

    static int StableHash(string s)
    {
        int h = 17;
        foreach (char c in s) h = unchecked(h * 31 + c);
        return h & 0x7fffffff;
    }
}
