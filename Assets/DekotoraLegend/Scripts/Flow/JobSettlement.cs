using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 1件の配送の精算（報酬・違約金・信頼・評判）。Apply でプレイヤーの状態に反映し、結果の文を Lines に入れる。
    /// 計算は SampleScene の GameManager.FinishJob と同じ決まり（ライバルと追加便の分はまだ無い）。
    /// 高速料金（toll）は出口の料金所で所持金から引き済みなので、ここでは引かずに行と収益にだけ入れる。
    /// </summary>
    public class JobSettlement
    {
        public bool delivered;
        public string title;
        public readonly List<string> Lines = new List<string>();
        public int income;
        /// <summary>届け先の ID（ノベルのイベントの条件に使う）。</summary>
        public string destinationId = "";
        /// <summary>この結果のノベル（配送のあと）を車庫で流し終えたか。</summary>
        public bool storyPlayed;

        // ---- 結果画面（運送伝票・運転日報）に出す内訳。Lines と同じ中身を、項目ごとに持つ ----
        /// <summary>お金の 1 項目。yen は足す分が +、引く分が -。kind は pay・bonus・loss・safety・toll・fresh・fine・tow。</summary>
        public class Fee
        {
            public string kind, label, note;
            public int yen;
            /// <summary>額の無い項目（「看板車両ボーナス なし」など）。</summary>
            public bool none;
        }
        /// <summary>運転中の出来事など、特記事項の 1 行（運転日報では 1 行ずつ並べる）。</summary>
        public class Note
        {
            public string mark, text, result;
            public int tone;
        }
        public const int Good = 0, Bad = 1, Info = 2, Plain = 3;

        public readonly List<Fee> Fees = new List<Fee>();
        public readonly List<Note> Notes = new List<Note>();
        public string areaId = "", reason = "";
        public float elapsed, timeLimit, cargo;
        public bool late;
        /// <summary>この便で、依頼のエリアに入った信頼・評判の合計（運転マナー・出前ラーメンの分も入れる）。</summary>
        public int trustTotal, fameTotal;

        // ---- 注目度（今の見た目の派手さで得した分）----
        public Attention attention;
        /// <summary>看板車両ボーナスのうち、今の見た目の分・積み上げた評判の分。</summary>
        public int lookBonus, fameBonus;
        /// <summary>遅れ・荷物の傷みで取り逃した、見た目の分のボーナス。</summary>
        public int missedLookBonus;
        /// <summary>見た目で増えた評判。</summary>
        public int lookFame;
        /// <summary>反応した周りの車の数。</summary>
        public int reactions;
        /// <summary>初めてこの段階で届けたか。</summary>
        public bool attentionUp;

        public void AddFee(string kind, string label, int yen, string note = null)
        {
            Fees.Add(new Fee { kind = kind, label = label, yen = yen, note = note });
        }
        public void AddNote(string mark, string text, string result, int tone)
        {
            Notes.Add(new Note { mark = mark, text = text, result = result ?? "", tone = tone });
        }
        public Fee FindFee(string kind)
        {
            foreach (Fee f in Fees) if (f.kind == kind) return f;
            return null;
        }

        public static JobSettlement Delivered(PlayerState state, JobDef job, float elapsed, float timeLimit, float cargo, int toll = 0)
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

            r.lookBonus = showcase ? Mathf.Min(popBonus, Mathf.RoundToInt(job.reward * state.Looks / 200f)) : 0;
            r.fameBonus = popBonus - r.lookBonus;
            r.missedLookBonus = showcase ? 0 : Mathf.RoundToInt(job.reward * state.Looks / 200f);
            r.lookFame = fameDelta;

            state.money += r.income;
            r.income -= toll;
            // 信頼と評判は、依頼のエリアに入る（下限 0 で止まった分は数えない）
            trustDelta = state.AddTrust(job.areaId, trustDelta);
            state.AddFame(job.areaId, fameDelta);
            state.deliveries++;
            state.MarkCleared(job.id);

            r.title = late <= 0f ? "納品完了" : "納品完了（遅延）";
            r.areaId = job.areaId;
            r.elapsed = elapsed;
            r.timeLimit = timeLimit;
            r.cargo = cargo;
            r.late = late > 0f;
            r.trustTotal = trustDelta;
            r.fameTotal = fameDelta;
            r.AddFee("pay", "報酬", basePay, timeFactor < 1f ? "遅延で減額" : null);
            if (popBonus > 0) r.AddFee("bonus", "看板車両ボーナス（人気 " + popularity + "）", popBonus);
            else if (popularity > 0) r.Fees.Add(new Fee { kind = "bonus", label = "看板車両ボーナス", note = "納期を守り、荷物80%以上で発生", none = true });
            if (cargoLoss > 0) r.AddFee("loss", "荷物の損害", -cargoLoss);
            if (safety > 0) r.AddFee("safety", "保安コスト", -safety);
            if (toll > 0) r.AddFee("toll", "高速料金（ETC）", -toll, "出口で精算済み");
            r.Lines.Add("所要時間　" + FlowUI.Time(elapsed) + " ／ 納期 " + FlowUI.Time(timeLimit)
                + (late > 0f ? "　<color=#ff6655>" + late.ToString("F0") + "秒遅れ</color>" : "　<color=#66ff99>間に合った</color>"));
            r.Lines.Add("荷物の状態　" + cargo.ToString("F0") + "%");
            r.Lines.Add("");
            r.Lines.Add("報酬　+" + FlowUI.Yen(basePay) + (timeFactor < 1f ? "（遅延で減額）" : ""));
            if (popBonus > 0) r.Lines.Add("看板車両ボーナス（人気 " + popularity + "）　+" + FlowUI.Yen(popBonus));
            else if (popularity > 0) r.Lines.Add("看板車両ボーナス　なし（納期を守り、荷物80%以上で発生）");
            if (cargoLoss > 0) r.Lines.Add("<color=#ff6655>荷物の損害　-" + FlowUI.Yen(cargoLoss) + "</color>");
            if (safety > 0) r.Lines.Add("<color=#ff6655>保安コスト　-" + FlowUI.Yen(safety) + "</color>");
            if (toll > 0) r.Lines.Add("<color=#ff6655>高速料金（ETC・出口で精算済み）　-" + FlowUI.Yen(toll) + "</color>");
            r.Lines.Add("<b>収益　" + (r.income >= 0 ? "+" : "-") + FlowUI.Yen(Mathf.Abs(r.income)) + "</b>");
            r.Lines.Add("");
            r.Lines.Add(AreaCatalog.Name(job.areaId) + "の信頼　" + FlowUI.Signed(trustDelta) + "　／　評判（人気に加算）　" + FlowUI.Signed(fameDelta));
            r.Finish(state);
            return r;
        }

        public static JobSettlement Failed(PlayerState state, JobDef job, string reason, int toll = 0)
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
            r.income -= toll;
            // 信頼は 0 より下げない（0 未満だと、信頼 0 で受けられる最初の便まで受けられなくなり、先へ進めなくなる）
            int trustLoss = -state.AddTrust(job.areaId, -15);   // 依頼のエリアの信頼が下がる
            r.title = "配送失敗";
            r.areaId = job.areaId;
            r.reason = reason;
            r.trustTotal = -trustLoss;
            r.AddFee("fine", "違約金", -fine);
            if (safety > 0) r.AddFee("safety", "保安コスト", -safety);
            if (toll > 0) r.AddFee("toll", "高速料金（ETC）", -toll, "出口で精算済み");
            if (tow > 0) r.AddFee("tow", "レッカー・応急修理", -tow, "損傷 " + Tuning.TowRepairDamage.ToString("F0") + "% まで直した");
            r.Lines.Add(reason);
            r.Lines.Add("");
            r.Lines.Add("<color=#ff6655>違約金　-" + FlowUI.Yen(fine) + "</color>");
            if (safety > 0) r.Lines.Add("<color=#ff6655>保安コスト　-" + FlowUI.Yen(safety) + "</color>");
            if (toll > 0) r.Lines.Add("<color=#ff6655>高速料金（ETC・出口で精算済み）　-" + FlowUI.Yen(toll) + "</color>");
            if (tow > 0) r.Lines.Add("<color=#ff6655>レッカー・応急修理　-" + FlowUI.Yen(tow) + "（損傷 " + Tuning.TowRepairDamage.ToString("F0") + "% まで直した）</color>");
            r.Lines.Add(AreaCatalog.Name(job.areaId) + "の信頼　-" + trustLoss);
            r.Finish(state);
            return r;
        }

        /// <summary>
        /// 追加の精算（企画資料 第2版）：運転マナー（LaneEtiquette）・鮮魚の鮮度・届け先での出会い。
        /// Delivered・Failed のあとに呼ぶ。行は最後の「車両損傷…」の行の前に入れる。
        /// </summary>
        public static void AddExtras(JobSettlement r, PlayerState state, JobDef job, float elapsed, float timeLimit, float cargo, LaneEtiquette manners)
        {
            if (r == null || job == null) return;
            List<string> add = new List<string>();
            if (r.delivered && CargoState.IsFresh(job))
            {
                // 鮮度のある荷物は鮮度で値が変わる（100% で満額、20% で 6 割）
                float late = elapsed - timeLimit;
                float timeFactor = (late <= 0f) ? 1f : (late <= 30f ? 0.6f : 0.3f);
                int basePay = Mathf.RoundToInt(job.reward * timeFactor);
                float fresh = CargoState.Freshness(job, state, elapsed, timeLimit);
                int delta = Mathf.RoundToInt(basePay * (Mathf.Lerp(0.6f, 1f, (fresh - 20f) / 80f) - 1f));
                state.money += delta;
                r.income += delta;
                add.Add("鮮度　" + fresh.ToString("F0") + "%" + (delta < 0 ? "　<color=#ff6655>" + FlowUI.Yen(delta) + "（鮮度で値下がり）</color>" : "　満額"));
                if (delta < 0) r.AddFee("fresh", "鮮度で値下がり", delta);
                r.AddNote("鮮", "荷物の鮮度 " + fresh.ToString("F0") + "%", delta < 0 ? FlowUI.Yen(delta) : "満額", delta < 0 ? Bad : Good);
                // 先に書いた「収益」の行を、値下がりを入れた額に直す
                for (int i = 0; i < r.Lines.Count; i++)
                    if (r.Lines[i].StartsWith("<b>収益　"))
                        r.Lines[i] = "<b>収益　" + (r.income >= 0 ? "+" : "-") + FlowUI.Yen(Mathf.Abs(r.income)) + "</b>";
            }
            if (manners != null && manners.Summary().Length > 0)
            {
                int trust = state.AddTrust(job.areaId, manners.TrustDelta);
                int fame = state.AddFame(job.areaId, manners.FameDelta);
                add.Add(manners.Summary() + "　（信頼 " + FlowUI.Signed(trust) + "・評判 " + FlowUI.Signed(fame) + "）");
                r.trustTotal += trust;
                r.fameTotal += fame;
                r.AddNote("運", manners.Summary(), "信頼 " + FlowUI.Signed(trust) + "・評判 " + FlowUI.Signed(fame), trust < 0 ? Bad : Good);
            }
            if (r.delivered)
            {
                string meet = RoadsideTalk.Encounter(Destinations.Name(job) + Destinations.Place(job), job.cargoKind, elapsed <= timeLimit, cargo);
                if (meet.Length > 0)
                {
                    add.Add("<color=#ffe08a>" + meet + "</color>");
                    r.AddNote("会", meet, "", Info);
                }
            }
            if (add.Count == 0) return;
            int at = Mathf.Max(0, r.Lines.Count - 1);
            r.Lines.InsertRange(at, add);
        }

        /// <summary>注目度の段階・反応した車の数を入れる。Delivered・Failed のあとに呼ぶ。お金は変えない（ボーナスは Delivered で入れてある）。</summary>
        public void AddAttention(PlayerState state, JobDef job, int reactionCount)
        {
            attention = Attention.Of(state.Looks);
            reactions = reactionCount;
            if (delivered && attention.level > state.bestAttention)
            {
                attentionUp = true;
                state.bestAttention = attention.level;
            }
            string text = "注目度「" + attention.name + "」" + (reactions > 0 ? "　周りの車 " + reactions + " 台が反応した" : "");
            string gain = lookBonus > 0 ? "見た目で +" + FlowUI.Yen(lookBonus) : "";
            AddNote(AttentionMark, text, gain, Info);
            Lines.Insert(Mathf.Max(0, Lines.Count - 1), "<color=" + attention.color + ">" + text + (gain.Length > 0 ? "　" + gain : "") + "</color>");
        }
        /// <summary>注目度の行の印。</summary>
        public const string AttentionMark = "注";

        /// <summary>最後の「車両損傷…」の行を入れる（宣伝走行の精算 PromoSettlement からも呼ぶ）。</summary>
        internal void Finish(PlayerState state)
        {
            Lines.Add("車両損傷　" + state.damage.ToString("F0") + "%　／　残り燃料　" + state.fuel.ToString("F1") + "L　／　疲労　" + state.fatigue.ToString("F0") + "%");
        }
    }
}
