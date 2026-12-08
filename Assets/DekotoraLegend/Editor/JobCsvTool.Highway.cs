// 依頼の CSV の長距離便の行のチェック（JobCsvTool の続き）
using System.Collections.Generic;
using DekotoraLegend;

public static partial class JobCsvTool
{
    /// <summary>長距離便の行を調べた結果（距離から決めた報酬・納期）。</summary>
    class HighwayCheck
    {
        public float km;
        public int reward;
        public float timeSec;
    }

    static bool IsAuto(string s)
    {
        return s.Length == 0 || s.ToLowerInvariant() == "auto";
    }

    /// <summary>
    /// 長距離便の行を調べる：出発IC が解放表と路線にあるか、その向きに入口・出口があるか、近すぎないか、町の届け先があるか。
    /// 間違いがあれば bad に足して null を返す。
    /// </summary>
    static HighwayCheck CheckHighway(DestinationData d, string origin, List<string> bad)
    {
        int before = bad.Count;
        HighwayRoute r = HighwayRoute.Load(d.highwayRoute);
        if (r == null) { bad.Add("届け先「" + d.Id + "」の路線データ「" + d.highwayRoute + "」が無い"); return null; }
        if (origin.Length == 0) bad.Add("origin_ic（出発IC）が空");
        else
        {
            OriginIcTable table = OriginIcTable.Load();
            if (table == null) bad.Add("出発ICの解放表（Resources/" + OriginIcTable.ResourceName + "）が無い");
            else if (table.Find(origin) == null) bad.Add("出発IC「" + origin + "」が解放表に無い");
        }
        int from = HighwayJobs.FindIc(r, origin);
        int to = HighwayJobs.FindIc(r, d.exitIc);
        if (origin.Length > 0 && from < 0) bad.Add("出発IC「" + origin + "」が路線に無い");
        if (to < 0) bad.Add("届け先「" + d.Id + "」の到着IC「" + d.exitIc + "」が路線に無い");
        if (from >= 0 && to >= 0)
        {
            string p = HighwayJobs.Problem(r, from, to);
            if (p != null) bad.Add(p);
        }
        if (d.townDestinationId.Length > 0 && HighwayJobs.Town(d) == null)
            bad.Add("届け先「" + d.Id + "」の町の届け先「" + d.townDestinationId + "」が無い（または高速の届け先）");
        if (bad.Count > before) return null;

        DestinationData town = HighwayJobs.Town(d);
        HighwayCheck c = new HighwayCheck();
        c.km = HighwayJobs.Km(r, from, to) + (town != null ? town.approxKm : 0f);
        c.reward = HighwayJobs.AutoReward(c.km);
        c.timeSec = HighwayJobs.AutoTime(r, from, to, town);
        return c;
    }
}
