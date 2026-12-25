// 依頼の CSV の読み込み・書き出しの中身（JobCsvTool の続き）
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
    /// <summary>CSV を読み、ID ごとに JobData を作る・更新する。CSV に無い依頼はアセットを消さず、一覧に出さない（available を切る）。</summary>
    public static Result Import(string path)
    {
        Result r = new Result();
        string text;
        if (!ReadText(path, out text, r)) return r;
        List<List<string>> table = Parse(text);
        if (table.Count == 0) { r.errors.Add("CSV が空です。"); return r; }

        Dictionary<string, int> col = new Dictionary<string, int>();
        for (int i = 0; i < table[0].Count; i++)
        {
            string h = table[0][i].Trim().ToLowerInvariant();
            if (h.Length > 0 && !col.ContainsKey(h)) col[h] = i;
        }
        foreach (string req in Required)
            if (!col.ContainsKey(req)) r.errors.Add("1行目の見出しに「" + req + "」の列がありません。");
        if (r.errors.Count > 0) return r;

        DestinationCatalog.Reload();
        CargoCatalog.Reload();
        BrandCatalog.Reload();
        OriginIcTable.Reload();
        Dictionary<string, JobData> existing = ExistingJobs();
        HashSet<string> seen = new HashSet<string>();
        EnsureFolder(JobFolder);

        AssetDatabase.StartAssetEditing();
        try
        {
            for (int row = 1; row < table.Count; row++)
            {
                List<string> cells = table[row];
                if (cells.TrueForAll(c => c.Trim().Length == 0)) continue;   // 空の行
                r.rows++;
                Func<string, string> get = name =>
                {
                    int i;
                    return col.TryGetValue(name, out i) && i < cells.Count ? cells[i].Trim() : "";
                };
                List<string> bad = new List<string>();

                string id = get("id");
                if (id.Length == 0) bad.Add("id が空");
                else if (id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || id.Contains(" ")) bad.Add("id「" + id + "」にファイル名に使えない文字・空白がある");
                else if (seen.Contains(id)) bad.Add("id「" + id + "」が上の行と同じ");
                string name = get("name");
                if (name.Length == 0) bad.Add("name が空");
                CargoData cargo = CargoCatalog.Find(get("cargo"));
                if (cargo == null) bad.Add(get("cargo").Length == 0 ? "cargo が空" : "cargo「" + get("cargo") + "」の荷物が無い（Resources/Cargo のファイル名か名前）");
                string dest = get("destination_id");
                if (dest.Length == 0) bad.Add("destination_id が空");
                else if (!DestinationCatalog.Has(dest)) bad.Add("destination_id「" + dest + "」の届け先が無い（Resources/Destinations）");
                DestinationData destData = DestinationCatalog.Get(dest);
                bool highway = destData != null && destData.IsHighway;
                string origin = get("origin_ic");
                // エリア（ID の tokyo か、名前の 東京 など。空なら最初に開くエリア）。列が無い CSV なら、アセットの今のエリアのまま
                bool hasArea = col.ContainsKey("area");
                string area = "";
                string areaText = get("area");
                if (areaText.Length > 0 && !AreaCatalog.TryParse(areaText, out area))
                    bad.Add("area「" + areaText + "」のエリアが無い（Resources/Areas のファイル名か名前）");

                // 長距離便は、報酬・違約金・納期を空か auto にすると距離から決める
                bool autoReward = highway && IsAuto(get("reward"));
                bool autoPenalty = highway && IsAuto(get("penalty"));
                bool autoTime = highway && IsAuto(get("time_limit_sec"));
                if (!highway)
                {
                    foreach (string c in new[] { "reward", "penalty", "time_limit_sec" })
                        if (get(c).ToLowerInvariant() == "auto") bad.Add(c + " の auto は長距離便（高速の届け先）だけ");
                    if (origin.Length > 0 && destData != null) bad.Add("origin_ic は長距離便（高速の届け先）だけ");
                }
                HighwayCheck hc = highway ? CheckHighway(destData, origin, bad) : null;

                int reward = autoReward ? (hc != null ? hc.reward : 0) : Int(get("reward"), 30000, "reward", bad);
                int penalty = autoPenalty ? reward / 2 : Int(get("penalty"), 10000, "penalty", bad);
                float kg = Float(get("cargo_kg"), 2000f, "cargo_kg", bad);
                float timeSec = autoTime ? (hc != null ? hc.timeSec : 0f) : Float(get("time_limit_sec"), 300f, "time_limit_sec", bad);
                int popularity = Int(get("required_popularity"), 0, "required_popularity", bad);
                int trust = Int(get("required_trust"), 0, "required_trust", bad);
                // 宣伝走行の列（空なら、ふつうの配送）
                JobKind kind = JobKind.Delivery;
                string kindText = get("kind").ToLowerInvariant();
                if (kindText == "promo") kind = JobKind.Promo;
                else if (kindText == "petal") kind = JobKind.Petal;
                else if (kindText.Length > 0 && kindText != "delivery") bad.Add("kind「" + get("kind") + "」は delivery・promo・petal のどれか");
                int viewers = Int(get("viewer_goal"), 0, "viewer_goal", bad);
                int fame = Int(get("required_fame"), 0, "required_fame", bad);
                if (kind != JobKind.Delivery && viewers <= 0) bad.Add("宣伝走行・花吹雪走行は viewer_goal（目標の人数・枚数）を 1 以上に");
                BrandData brand = BrandCatalog.Find(get("brand"));
                if (get("brand").Length > 0 && brand == null) bad.Add("brand「" + get("brand") + "」のブランドが無い（Resources/Brands のファイル名か名前）");
                if (kind != JobKind.Delivery && highway) bad.Add("宣伝走行・花吹雪走行は町の届け先だけ");
                int order = Int(get("sort_order"), 0, "sort_order", bad);
                bool available = Bool(get("available"), true, "available", bad);
                if (timeSec <= 0f && !(autoTime && hc == null)) bad.Add("time_limit_sec は 0 より大きく");

                if (bad.Count > 0)
                {
                    r.errors.Add((row + 1) + " 行目" + (id.Length > 0 ? "（" + id + "）" : "") + "：" + string.Join("・", bad));
                    if (id.Length > 0) seen.Add(id);   // 間違いのある行の依頼は、一覧から外さない
                    continue;
                }
                seen.Add(id);

                JobData j;
                if (!existing.TryGetValue(id, out j))
                {
                    j = ScriptableObject.CreateInstance<JobData>();
                    AssetDatabase.CreateAsset(j, JobFolder + "/" + id + ".asset");
                    r.created++;
                }
                else r.updated++;
                j.displayName = name;
                j.cargoId = cargo.Id;
                j.legacyCargoName = "";
                j.description = get("description");
                j.destinationId = dest;
                if (hasArea) j.areaId = area ?? "";
                j.originIc = highway ? origin : "";
                j.autoReward = autoReward;
                j.autoPenalty = autoPenalty;
                j.autoTimeLimit = autoTime;
                j.reward = reward;
                j.penalty = penalty;
                j.cargoKg = kg;
                j.timeLimitSec = timeSec;
                j.requiredPopularity = popularity;
                // 列が無い前の版の CSV なら、アセットの今の値のまま
                if (col.ContainsKey("required_trust")) j.requiredTrust = trust;
                if (col.ContainsKey("kind")) j.kind = kind;
                if (col.ContainsKey("viewer_goal")) j.viewerGoal = viewers;
                if (col.ContainsKey("required_fame")) j.requiredFame = fame;
                if (col.ContainsKey("brand")) j.brandId = brand != null ? brand.Id : "";
                j.sortOrder = order;
                j.available = available;
                EditorUtility.SetDirty(j);
            }

            // CSV に無い依頼は、消さずに一覧から外す（過去の結果やシーンが参照していても壊れないように）
            foreach (KeyValuePair<string, JobData> kv in existing)
            {
                if (seen.Contains(kv.Key) || !kv.Value.available) continue;
                kv.Value.available = false;
                EditorUtility.SetDirty(kv.Value);
                r.hidden++;
                r.hiddenIds.Add(kv.Key);
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        AssetDatabase.SaveAssets();
        JobCatalog.Reload();
        return r;
    }

    static Dictionary<string, JobData> ExistingJobs()
    {
        Dictionary<string, JobData> d = new Dictionary<string, JobData>();
        foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(JobData), new[] { "Assets" }))
        {
            JobData j = AssetDatabase.LoadAssetAtPath<JobData>(AssetDatabase.GUIDToAssetPath(guid));
            if (j != null && !d.ContainsKey(j.Id)) d[j.Id] = j;
        }
        return d;
    }

    /// <summary>今の依頼のアセットを CSV に書き出す（UTF-8 BOM 付き。Excel でも文字化けしない）。書いた件数を返す。</summary>
    public static int Export(string path)
    {
        List<JobData> jobs = new List<JobData>(ExistingJobs().Values);
        jobs.Sort((a, b) => a.sortOrder != b.sortOrder ? a.sortOrder.CompareTo(b.sortOrder) : string.CompareOrdinal(a.Id, b.Id));
        StringBuilder sb = new StringBuilder();
        sb.Append(string.Join(",", Columns)).Append("\r\n");
        CultureInfo ci = CultureInfo.InvariantCulture;
        foreach (JobData j in jobs)
        {
            string[] v =
            {
                j.Id, j.displayName, j.Cargo != null ? j.Cargo.Id : j.cargoId, j.areaId, j.DestinationId, j.originIc,
                j.autoReward ? "auto" : j.reward.ToString(ci), j.autoPenalty ? "auto" : j.penalty.ToString(ci),
                j.cargoKg.ToString(ci),
                j.autoTimeLimit ? "auto" : j.timeLimitSec.ToString(ci), j.requiredPopularity.ToString(ci),
                j.requiredTrust.ToString(ci), j.sortOrder.ToString(ci),
                j.available ? "TRUE" : "FALSE", j.description,
                j.kind == JobKind.Promo ? "promo" : j.kind == JobKind.Petal ? "petal" : "", j.viewerGoal > 0 ? j.viewerGoal.ToString(ci) : "",
                j.requiredFame > 0 ? j.requiredFame.ToString(ci) : "", j.brandId,
            };
            for (int i = 0; i < v.Length; i++) v[i] = Quote(v[i]);
            sb.Append(string.Join(",", v)).Append("\r\n");
        }
        EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        writing = true;
        try
        {
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
            AssetDatabase.ImportAsset(path);
        }
        finally { writing = false; }
        return jobs.Count;
    }
}
