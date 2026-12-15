using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 1件の配送の精算（報酬・違約金・信頼・評判）。Apply でプレイヤーの状態に反映し、結果の文を Lines に入れる。
    /// 計算は SampleScene の GameManager.FinishJob と同じ決まり（ライバルと追加便の分はまだ無い）。
    /// </summary>
    public class JobSettlement
    {
        public bool delivered;
        public string title;
        public readonly List<string> Lines = new List<string>();
        public int income;
        public bool chapterCleared;
        /// <summary>届け先の ID（ノベルのイベントの条件に使う）。</summary>
        public string destinationId = "";
        /// <summary>この結果のノベル（章クリア・配送のあと）を車庫で流し終えたか。</summary>
        public bool storyPlayed;

        public static JobSettlement Delivered(PlayerState state, JobDef job, float elapsed, float timeLimit, float cargo)
        {
            JobSettlement r = new JobSettlement { delivered = true, destinationId = job.destinationId };
            int popularity = state.AreaPopularity(job.areaId);   // 看板車両ボーナスは、そのエリアでの人気
            int safety = state.SafetyCost;
            float late = elapsed - timeLimit;
            float timeFactor = (late <= 0f) ? 1f : (late <= 30f ? 0.6f : 0.3f);
            int basePay = Mathf.RoundToInt(job.reward * timeFactor);   // 雨の夜の割増は受けたときの案件に入っている
            int cargoLoss = Mathf.RoundToInt((100f - cargo) / 100f * job.penalty);
            bool showcase = late <= 0f && cargo >= 80f;
            int popBonus = showcase ? Mathf.RoundToInt(job.reward * popularity / 200f) : 0;
            r.income = basePay + popBonus - cargoLoss - safety;

            int trustDelta;
            if (late <= 0f && cargo >= 90f) trustDelta = 8;
            else if (late <= 0f) trustDelta = 4;
            else if (late <= 30f) trustDelta = -5;
            else trustDelta = -10;
            int fameDelta = showcase ? Mathf.RoundToInt(state.Looks / 10f) : 0;

            state.money += r.income;
            // 信頼と評判は、依頼のエリアに入る（下限 0 で止まった分は数えない）
            trustDelta = state.AddTrust(job.areaId, trustDelta);
            state.AddFame(job.areaId, fameDelta);
            state.deliveries++;
            state.MarkCleared(job.id);

            r.title = late <= 0f ? "納品完了" : "納品完了（遅延）";
            r.Lines.Add("所要時間　" + FlowUI.Time(elapsed) + " ／ 納期 " + FlowUI.Time(timeLimit)
                + (late > 0f ? "　<color=#ff6655>" + late.ToString("F0") + "秒遅れ</color>" : "　<color=#66ff99>間に合った</color>"));
            r.Lines.Add("荷物の状態　" + cargo.ToString("F0") + "%");
            r.Lines.Add("");
            r.Lines.Add("報酬　+" + FlowUI.Yen(basePay) + (timeFactor < 1f ? "（遅延で減額）" : ""));
            if (popBonus > 0) r.Lines.Add("看板車両ボーナス（人気 " + popularity + "）　+" + FlowUI.Yen(popBonus));
            else if (popularity > 0) r.Lines.Add("看板車両ボーナス　なし（納期を守り、荷物80%以上で発生）");
            if (cargoLoss > 0) r.Lines.Add("<color=#ff6655>荷物の損害　-" + FlowUI.Yen(cargoLoss) + "</color>");
            if (safety > 0) r.Lines.Add("<color=#ff6655>保安コスト　-" + FlowUI.Yen(safety) + "</color>");
            r.Lines.Add("<b>収益　" + (r.income >= 0 ? "+" : "-") + FlowUI.Yen(Mathf.Abs(r.income)) + "</b>");
            r.Lines.Add("");
            r.Lines.Add(AreaCatalog.Name(job.areaId) + "の信頼　" + FlowUI.Signed(trustDelta) + "　／　評判（人気に加算）　" + FlowUI.Signed(fameDelta));
            r.Finish(state);
            return r;
        }

        public static JobSettlement Failed(PlayerState state, JobDef job, string reason)
        {
            JobSettlement r = new JobSettlement { delivered = false, destinationId = job.destinationId };
            int fine = job.penalty / 2;
            int safety = state.SafetyCost;
            r.income = -(fine + safety);
            // 大破したらレッカーで車庫へ運び、応急修理をする（損傷100%のままだと、次の配送が出発してすぐ「大破」で終わってしまう）
            int tow = 0;
            if (state.damage >= 100f)
            {
                tow = Tuning.TowPrice;
                state.damage = Tuning.TowRepairDamage;
                r.income -= tow;
            }
            state.money += r.income;
            // 信頼は 0 より下げない（0 未満だと、信頼 0 で受けられる最初の便まで受けられなくなり、先へ進めなくなる）
            int trustLoss = -state.AddTrust(job.areaId, -15);   // 依頼のエリアの信頼が下がる
            r.title = "配送失敗";
            r.Lines.Add(reason);
            r.Lines.Add("");
            r.Lines.Add("<color=#ff6655>違約金　-" + FlowUI.Yen(fine) + "</color>");
            if (safety > 0) r.Lines.Add("<color=#ff6655>保安コスト　-" + FlowUI.Yen(safety) + "</color>");
            if (tow > 0) r.Lines.Add("<color=#ff6655>レッカー・応急修理　-" + FlowUI.Yen(tow) + "（損傷 " + Tuning.TowRepairDamage.ToString("F0") + "% まで直した）</color>");
            r.Lines.Add(AreaCatalog.Name(job.areaId) + "の信頼　-" + trustLoss);
            r.Finish(state);
            return r;
        }

        void Finish(PlayerState state)
        {
            Lines.Add("車両損傷　" + state.damage.ToString("F0") + "%　／　残り燃料　" + state.fuel.ToString("F1") + "L　／　疲労　" + state.fatigue.ToString("F0") + "%");
            if (!state.chapterCleared && state.deliveries >= Tuning.ChapterClearDeliveries && state.trust >= Tuning.ChapterClearTrust)
            {
                state.chapterCleared = true;
                chapterCleared = true;
                Lines.Add("");
                Lines.Add("<color=#ffd24a><b>章1「町の定期便」クリア！</b>　町で名前が知られてきた。次は商店街配送（章2・未実装）。</color>");
            }
        }
    }
}
