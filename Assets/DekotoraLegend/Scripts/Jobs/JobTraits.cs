using System.Collections.Generic;

namespace DekotoraLegend
{
    /// <summary>一覧に出す荷物の絵。</summary>
    public enum CargoKind { Box, Fish, Precision, Fragile, Frozen, Lock }

    /// <summary>依頼が来た理由（依頼一覧の段）。信頼で開く依頼・人気で開く依頼・ふつうの依頼。</summary>
    public enum JobGroup { Trust, Popularity, Regular }

    /// <summary>
    /// 依頼一覧に出すための、依頼の見分け方：荷物の絵・運び方の注意・どの段に入れるか。
    /// どれも依頼のデータ（delicate・freshRate・fragility・荷物の名前・必要な信頼と人気）から決める。
    /// </summary>
    public static class JobTraits
    {
        /// <summary>荷物そのものの壊れやすさ（雨・雪の夜の割増を除く。天気で絵や札が変わらないように）。</summary>
        static float BaseFragility(JobDef j) { return j.raining ? j.fragility / Tuning.RainFragility : j.fragility; }

        static bool VeryFragile(JobDef j) { return JobDetailView.FragilityLevel(BaseFragility(j)) >= 3; }

        public static CargoKind Kind(JobDef j)
        {
            string c = j.cargoName ?? "";
            if (j.delicate || c.Contains("精密") || c.Contains("半導体")) return CargoKind.Precision;
            if (RoadsideTalk.IsFresh(j)) return CargoKind.Fish;
            if (c.Contains("冷凍")) return CargoKind.Frozen;
            return VeryFragile(j) ? CargoKind.Fragile : CargoKind.Box;
        }

        /// <summary>運び方の注意（黄色い札に出す短い言葉）。無ければ空。</summary>
        public static List<string> Cautions(JobDef j)
        {
            List<string> l = new List<string>();
            if (RoadsideTalk.IsFresh(j)) l.Add(j.freshRate > 1f ? "鮮度が早く落ちる" : "鮮度が落ちる");
            if (j.delicate) l.Add("揺れ厳禁");
            else if (VeryFragile(j)) l.Add("割れ物");
            return l;
        }

        /// <summary>どの段に入れるか（依頼そのものの条件で決める。出発IC の解放だけの長距離便は、ふつうの依頼）。</summary>
        public static JobGroup Group(JobDef j)
        {
            return j.requiredTrust > 0 ? JobGroup.Trust : j.requiredPopularity > 0 ? JobGroup.Popularity : JobGroup.Regular;
        }

        public static string GroupName(JobGroup g)
        {
            return g == JobGroup.Trust ? "腕を見込んだ依頼" : g == JobGroup.Popularity ? "魅せる指名" : "いつもの便";
        }

        /// <summary>1つの段。jobs は受けられる依頼が上、受けられない依頼は解禁に近い順。</summary>
        public class Section
        {
            public JobGroup group;
            public readonly List<JobDef> jobs = new List<JobDef>();
            /// <summary>次に解禁される条件（例「次は 人気 40 で解禁」）。全部受けられるなら空。</summary>
            public string next = "";
        }

        /// <summary>
        /// 依頼を段に分ける。並びはいつも ふつう・信頼・人気 の順（依頼の無い段は出さない）。
        /// </summary>
        public static List<Section> Sections(List<JobDef> board, PlayerState s)
        {
            List<Section> list = new List<Section>();
            foreach (JobGroup g in new[] { JobGroup.Regular, JobGroup.Trust, JobGroup.Popularity })
            {
                Section sec = new Section { group = g };
                List<KeyValuePair<JobDef, JobGenerator.Lock>> locked = new List<KeyValuePair<JobDef, JobGenerator.Lock>>();
                foreach (JobDef j in board)
                {
                    if (Group(j) != g) continue;
                    JobGenerator.Lock l = JobGenerator.LockOf(j, s);
                    if (!l.locked) { sec.jobs.Add(j); continue; }
                    // 近い順に差し込む（同じなら元の並びのまま）
                    int at = locked.Count;
                    while (at > 0 && locked[at - 1].Value.progress < l.progress) at--;
                    locked.Insert(at, new KeyValuePair<JobDef, JobGenerator.Lock>(j, l));
                }
                foreach (KeyValuePair<JobDef, JobGenerator.Lock> k in locked)
                {
                    sec.jobs.Add(k.Key);
                    if (sec.next.Length == 0 && k.Value.need > 0)
                        sec.next = "次は " + k.Value.NeedText + " で解禁";
                }
                if (sec.jobs.Count > 0) list.Add(sec);
            }
            return list;
        }
    }
}
