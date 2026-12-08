using System;
using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 長距離便の出発IC の解放表（アセット。Resources/HighwayOrigins）。
    /// 表にある IC だけが長距離便の出発IC になれる。信頼と人気が足りるまで、その IC 発の依頼は受けられない。
    /// 最初の行（必要な信頼・人気が 0）は車庫の最寄りIC。
    /// </summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/出発ICの解放表", fileName = ResourceName)]
    public class OriginIcTable : ScriptableObject
    {
        public const string ResourceName = "HighwayOrigins";

        [Serializable]
        public class Entry
        {
            [Tooltip("出発IC（路線の IC の表示名。例：東京IC）")]
            public string ic = "";
            [Tooltip("この IC 発の依頼を受けるのに必要な信頼")]
            public int requiredTrust = 0;
            [Tooltip("この IC 発の依頼を受けるのに必要な人気")]
            public int requiredPopularity = 0;
            [Tooltip("メモ（ゲームには出ない）")]
            public string note = "";
        }

        [Tooltip("路線データ（Resources の中のパス）")]
        public string highwayRoute = HighwayJobs.DefaultRoute;
        public List<Entry> entries = new List<Entry>();

        static OriginIcTable cached;

        /// <summary>Resources/HighwayOrigins の表（無ければ null）。</summary>
        public static OriginIcTable Load()
        {
            if (cached == null) cached = Resources.Load<OriginIcTable>(ResourceName);
            return cached;
        }

        public static void Reload() { cached = null; }

        public Entry Find(string ic)
        {
            foreach (Entry e in entries)
                if (e != null && e.ic == ic) return e;
            return null;
        }

        /// <summary>この IC 発の依頼を、今の信頼・人気で受けられるか（表に無い IC は受けられない）。</summary>
        public bool IsOpen(string ic, PlayerState s)
        {
            Entry e = Find(ic);
            return e != null && s != null && s.trust >= e.requiredTrust && s.Popularity >= e.requiredPopularity;
        }

        /// <summary>標準の表（車庫の最寄りの東京IC から、西へ順に解放）。</summary>
        public static void FillDefaults(OriginIcTable t)
        {
            t.highwayRoute = HighwayJobs.DefaultRoute;
            t.entries = new List<Entry>
            {
                new Entry { ic = "東京IC", note = "車庫の最寄り" },
                new Entry { ic = "横浜町田IC", requiredTrust = 20 },
                new Entry { ic = "厚木IC", requiredTrust = 40 },
                new Entry { ic = "御殿場IC", requiredTrust = 60, requiredPopularity = 10 },
                new Entry { ic = "静岡IC", requiredTrust = 90, requiredPopularity = 20 },
                new Entry { ic = "浜松IC", requiredTrust = 120, requiredPopularity = 30 },
                new Entry { ic = "名古屋IC", requiredTrust = 160, requiredPopularity = 40 },
            };
        }
    }
}
