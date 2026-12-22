using System;
using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 走行イベント（企画資料「走行イベント案②　滑らかな運転とルート知識」。ゲーム内の初期仕様案）。
    ///   ・新人、そっちは逆だ！：後ろを走る迷子の新人から、無線で JCT の道を聞かれる。標識を見て「分かれる方／まっすぐ」で答える。
    ///     分岐の直前は返事を保留できる（JCT を過ぎてから答えてもよい）。正しく案内すると新人との関係が深まり、
    ///     次の便からは走り出しに、この先の JCT の道を教えてくれる。
    /// 1 便に 1 回まで。結果の精算に 1 行足す（AddResultLines）。
    /// （「ラーメンが逃げる！」は 12/21 にやめた。）
    /// </summary>
    public class DriveEvents : MonoBehaviour
    {
        public const string Rookie = "新人・ハジメ";
        const string BondFlag = "rookie_bond_";   // 新人との関係（ストーリーのフラグ rookie_bond_1, _2, … の数）

        public TruckController truck;
        public RadioChatter radio;
        /// <summary>走っている（一時停止・撮影・結果・リプレイではない）。</summary>
        public Func<bool> Running;
        /// <summary>高速を走っている間の区間（町を走っているときは null）。</summary>
        public Func<RealHighwayBuilder.Result> Highway;
        /// <summary>届け先までの残り（m）。</summary>
        public Func<float> Remaining;
        /// <summary>SA・PA・給油所の中にいる。</summary>
        public Func<bool> InService;
        public Action<string> Toast;
        public Action<string, string> Moment;
        /// <summary>true の間は画面に出さない（撮影モードなど）。</summary>
        public Func<bool> Hidden;

        PlayerState state;
        JobDef job;
        float runTime;

        // ---- 新人、そっちは逆だ！ ----
        enum Guide { None, Asked, Right, Wrong, NoAnswer }
        Guide guide;
        RealHighwayBuilder.JctInfo guideJct, tipJct;
        bool wantsBranch;
        string target;
        bool tipGiven;
        int bondAtStart;              // 走り出したときの新人との関係（道路情報は、前の便までに案内できていたら）
        float wrongReportAt = -1f;

        /// <summary>新人との関係（正しく案内した回数）。</summary>
        public static int Bond(PlayerState s)
        {
            if (s == null) return 0;
            int n = 0;
            while (n < 99 && s.story.Has(BondFlag + (n + 1))) n++;
            return n;
        }

        public void BeginRun(PlayerState s, JobDef j)
        {
            RealHighwayBuilder.Result hw0 = Highway != null ? Highway() : null;
            Debug.Log("[走行イベント] 走り出し：JCT の分かれ道 " + (hw0 != null ? hw0.jcts.Count : 0) + " か所・新人との関係 " + Bond(s));
            state = s;
            job = j;
            runTime = 0f;
            guide = Guide.None;
            guideJct = tipJct = null;
            tipGiven = false;
            bondAtStart = Bond(s);
            wrongReportAt = -1f;
        }

        float PlayerS
        {
            get
            {
                RealHighwayBuilder.Result hw = Highway != null ? Highway() : null;
                return hw != null && hw.streamer != null ? hw.streamer.PlayerS : float.NaN;
            }
        }

        void Update()
        {
            if (state == null || truck == null || Running == null || !Running()) return;
            runTime += Time.deltaTime;
            UpdateGuide();
        }

        // =====================================================================
        // 新人、そっちは逆だ！
        // =====================================================================
        void UpdateGuide()
        {
            RealHighwayBuilder.Result hw = Highway != null ? Highway() : null;
            float ps = PlayerS;
            if (hw == null || float.IsNaN(ps) || hw.jcts.Count == 0 || radio == null) return;

            // 前の便で正しく案内してもらった新人が、走り出しにこの先の JCT を教えてくれる
            if (!tipGiven && bondAtStart > 0 && runTime > 7f && !radio.Busy)
            {
                tipGiven = true;
                foreach (RealHighwayBuilder.JctInfo j in hw.jcts)
                {
                    if (j.s < ps + 600f) continue;
                    tipJct = j;
                    radio.Say(Rookie, "先輩、この前はありがとうございました！ お礼に道路情報っす。この先の" + j.name + "は、「" + j.mainText + "」がまっすぐ、「" +
                        j.wrongText + "」は" + SideWord(j.side) + "へ分かれるっす！");
                    break;
                }
            }

            // 間違えた道を教えてしまったとき：しばらくして新人から悲鳴
            if (wrongReportAt > 0f && runTime > wrongReportAt && !radio.Busy)
            {
                wrongReportAt = -1f;
                radio.Say(Rookie, "先輩…「" + target + "」の看板が、どこにもないっす！ 逆に来ちゃいました〜！");
            }

            if (guide != Guide.None || radio.Busy || runTime < 12f) return;
            // JCT の 650〜1050m 手前で聞かれる（新人は後ろを走っている。標識は 300m・100m 手前に立っている）
            foreach (RealHighwayBuilder.JctInfo j in hw.jcts)
            {
                float ahead = j.s - ps;
                if (ahead < 650f || ahead > 1050f || j == tipJct) continue;
                Ask(j, ps);
                return;
            }
        }

        void Ask(RealHighwayBuilder.JctInfo j, float ps)
        {
            Debug.Log("[走行イベント] 新人の道案内：" + j.name + "（" + (j.s - ps).ToString("F0") + "m 手前）");
            guide = Guide.Asked;
            guideJct = j;
            wantsBranch = UnityEngine.Random.value < 0.5f;
            target = wantsBranch ? j.wrongText : j.mainText;
            string side = SideWord(j.side);
            float js = j.s;
            radio.Choose(Rookie,
                "先輩！ 新人のハジメっす。いま" + j.name + "の手前で迷子で…「" + target + "」に行きたいんすけど、" + side + "っすか？ まっすぐっすか？",
                side + "へ分かれる", "まっすぐ",
                () => Answer(true), () => Answer(false), NoAnswer,
                () => PlayerS > js + 450f,                                     // 新人が JCT に着くまで
                () => { float d = js - PlayerS; return d < 380f && d > -60f; },  // 分岐の直前は保留できる
                "分岐の直前：運転に集中。返事はあとでいい（保留中）");
            if (Toast != null) Toast("新人から無線：" + j.name + " の道を聞かれた（標識を見て答えよう）");
        }

        void Answer(bool saidBranch)
        {
            if (guide != Guide.Asked) return;
            if (saidBranch == wantsBranch)
            {
                guide = Guide.Right;
                state.story.Set(BondFlag + (Bond(state) + 1));
                radio.Say(Rookie, "了解っす！ …あっ、ほんとだ、看板に書いてありました！ 助かりました、先輩！");
                if (Toast != null) Toast("新人を正しい道へ案内した（新人との関係 " + Bond(state) + "・次の便から道路情報をくれる）");
                if (Moment != null) Moment("無線", "新人の道案内");
            }
            else
            {
                guide = Guide.Wrong;
                radio.Say(Rookie, "了解っす！ 行ってみます！");
                wrongReportAt = runTime + 10f;
            }
        }

        void NoAnswer()
        {
            if (guide != Guide.Asked) return;
            guide = Guide.NoAnswer;
            radio.Say(Rookie, "…あ、了解っす、自分で標識見てみます！");
        }

        static string SideWord(int side) { return side > 0 ? "右" : "左"; }

        // =====================================================================
        // 精算
        // =====================================================================
        /// <summary>結果の精算に、この便の走行イベントの行を足す（信頼などもここで足す）。</summary>
        public void AddResultLines(JobSettlement r)
        {
            if (r == null || state == null) return;
            List<string> add = new List<string>();
            if (guide == Guide.Right) add.Add("新人の道案内　正しい道へ導いた（新人との関係 " + Bond(state) + "）");
            else if (guide == Guide.Wrong) add.Add("<color=#ff8877>新人の道案内　逆の道を教えてしまった</color>");
            else if (guide == Guide.NoAnswer) add.Add("新人の道案内　返事をしなかった");
            if (add.Count == 0) return;
            r.Lines.InsertRange(Mathf.Max(0, r.Lines.Count - 1), add);
        }
    }
}
