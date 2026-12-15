using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// ノベルのイベントを選ぶ役。Resources/NovelEvents のイベントから、
    /// きっかけと条件に合うものを1つ選ぶ（優先度が高いもの、同じならファイル名の順）。
    /// 流すのは MainGameManager.PlayNovels（シーンをまたいで残る画面で流す）。
    /// </summary>
    public static class NovelDirector
    {
        public const string EventsPath = "NovelEvents";

        static NovelEvent[] all;

        public static NovelEvent[] All
        {
            get
            {
                if (all == null)
                {
                    all = Resources.LoadAll<NovelEvent>(EventsPath);
                    System.Array.Sort(all, (a, b) => string.CompareOrdinal(a.name, b.name));
                }
                return all;
            }
        }

        /// <summary>このきっかけで流すイベント（無ければ null）。</summary>
        public static NovelEvent Pick(NovelTiming timing, PlayerState state, NovelContext ctx)
        {
            NovelEvent best = null;
            foreach (NovelEvent ev in All)
            {
                if (ev == null || !ev.Matches(timing, state, ctx)) continue;
                if (best == null || ev.priority > best.priority) best = ev;
            }
            return best;
        }

        /// <summary>車庫に入ったときに見るきっかけ（章クリア → 配送のあと → 車庫）。オープニングは Opening シーンで流す。</summary>
        public static List<NovelTiming> GarageTimings(JobSettlement last)
        {
            List<NovelTiming> list = new List<NovelTiming>();
            if (last != null && !last.storyPlayed)
            {
                if (last.chapterCleared) list.Add(NovelTiming.ChapterClear);
                list.Add(NovelTiming.AfterDelivery);
            }
            list.Add(NovelTiming.GarageEnter);
            return list;
        }
    }
}
