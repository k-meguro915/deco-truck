using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 依頼のデータの一覧。Resources/Jobs フォルダ（サブフォルダも含む）の JobData アセットを全部読む。
    /// アセットが1つも無いときは、JobDefaults の標準の依頼を使う（エディタでは自動でアセットが作られる）。
    /// </summary>
    public static class JobCatalog
    {
        public const string ResourceFolder = "Jobs";

        static List<JobData> all;
        static Dictionary<string, JobData> byId;

        /// <summary>全部の依頼（並び順・必要な人気・報酬の順）。</summary>
        public static IReadOnlyList<JobData> All { get { Ensure(); return all; } }

        public static JobData Get(string id)
        {
            Ensure();
            JobData j;
            return id != null && byId.TryGetValue(id, out j) ? j : null;
        }

        /// <summary>アセットを読み直す（エディタで依頼を作り直したとき用）。</summary>
        public static void Reload() { all = null; byId = null; }

        static void Ensure()
        {
            if (all != null) return;
            JobData[] loaded = Resources.LoadAll<JobData>(ResourceFolder);
            if (loaded.Length == 0)
            {
                Debug.LogWarning("[JobCatalog] Resources/" + ResourceFolder + " に依頼のアセットが無いので、標準の依頼を使います。");
                all = JobDefaults.Create();
            }
            else all = new List<JobData>(loaded);
            all.Sort((a, b) =>
            {
                int c = a.sortOrder.CompareTo(b.sortOrder);
                if (c != 0) return c;
                c = a.requiredPopularity.CompareTo(b.requiredPopularity);
                return c != 0 ? c : a.reward.CompareTo(b.reward);
            });
            byId = new Dictionary<string, JobData>();
            foreach (JobData j in all)
            {
                if (byId.ContainsKey(j.Id)) { Debug.LogWarning("[JobCatalog] 同じ名前の依頼があります：" + j.Id); continue; }
                byId[j.Id] = j;
            }
        }
    }
}
