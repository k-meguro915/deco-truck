using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 花吹雪走行の精算。報酬は舞わせた枚数に比例し、上限は無い（まんなかの段階の枚数で依頼の報酬どおり）。
    /// 結果は配送と同じ JobSettlement に入れる（車庫で「前回の結果」に出すため）。
    /// </summary>
    public static class PetalSettlement
    {
        public static JobSettlement Done(PlayerState state, JobDef job, PetalField field, float elapsed, bool reached)
        {
            int count = field.Count;
            int goal = Mathf.Max(1, job.viewerGoal);
            int rank = PromoRules.Rank(goal, count);
            int pay = PromoRules.Pay(job.reward, count, goal);
            int safety = state.SafetyCost;
            JobSettlement r = new JobSettlement
            {
                delivered = true,
                title = PetalRules.Title(rank),
                areaId = job.areaId,
                elapsed = elapsed,
                timeLimit = job.timeLimitSec,
                cargo = 100f,
                income = pay - safety,
            };
            state.money += r.income;
            r.trustTotal = rank > 0 ? state.AddTrust(job.areaId, PromoRules.Trust(rank)) : 0;
            r.fameTotal = state.AddFame(job.areaId, count / PetalRules.PetalsPerFame);
            state.deliveries++;
            if (rank > 0) state.MarkCleared(job.id);

            r.AddFee("pay", "報酬", pay, count.ToString("N0") + "枚分");
            if (safety > 0) r.AddFee("safety", "保安コスト", -safety);

            r.Lines.Add(PetalRules.Comment(rank));
            if (rank < PromoRules.MaxRank)
                r.Lines.Add("<color=" + PromoRules.RankColor(rank + 1) + ">「" + PetalRules.Name(rank + 1) + "」まで あと "
                    + (PromoRules.Goal(goal, rank + 1) - count).ToString("N0") + "枚</color>");
            r.Lines.Add("");
            r.Lines.Add((reached ? "大鳥居まで走り抜けた　" + FlowUI.Time(elapsed) : "時間いっぱいまで、花びらを舞わせた") + "　／　平均 " + field.AverageKmh.ToString("F0") + "km/h・最高 " + field.TopKmh.ToString("F0") + "km/h");
            r.Lines.Add("");
            r.Lines.Add("報酬　+" + FlowUI.Yen(pay) + "（" + count.ToString("N0") + "枚分）");
            if (safety > 0) r.Lines.Add("<color=#ff6655>保安コスト　-" + FlowUI.Yen(safety) + "</color>");
            r.Lines.Add("<b>収益　" + (r.income >= 0 ? "+" : "-") + FlowUI.Yen(Mathf.Abs(r.income)) + "</b>");
            r.Lines.Add(AreaCatalog.Name(job.areaId) + "の評判（人気に加算）　" + FlowUI.Signed(r.fameTotal)
                + (r.trustTotal > 0 ? "　／　信頼　" + FlowUI.Signed(r.trustTotal) : ""));
            r.Finish(state);
            return r;
        }

        public static JobSettlement Failed(PlayerState state, JobDef job, string reason)
        {
            JobSettlement r = JobSettlement.Failed(state, job, reason);
            r.title = "雑誌の撮影 中止";
            r.destinationId = "";   // 届け先の出来事（ノベル）は起こさない
            return r;
        }
    }
}
