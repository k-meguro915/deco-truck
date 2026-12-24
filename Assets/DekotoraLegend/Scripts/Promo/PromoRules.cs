using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 宣伝走行の決まり（調整用の数値はここにまとめる）。
    /// 沿道の人と周りの車が、トラックに気づいたら「見てもらえた人」に 1 人ずつ数える（人数に上限は無い）。
    ///   ・注目度の段階が高いほど、遠くから気づく（NoticeRadius）
    ///   ・近くにいるあいだ、見た時間がたまる。速く走るほど、たまりにくい（SpeedFactor）
    ///   ・気づいた人は、トラックが離れてしばらくすると元に戻り、また来たときに数えられる（往復して稼いでもよい）
    ///   ・見た時間が、人ごとに決まった長さ（NeedMin〜NeedMax 秒）に届いたら 1 人
    /// </summary>
    public static class PromoRules
    {
        // ---- 速さの目安（km/h。画面の帯の色分けと同じ）----
        public const float SlowKmh = 20f;    // これより遅いと、よく見えるが、回れる範囲が狭くなる
        public const float GoodKmh = 40f;    // ここまでは、しっかり見てもらえる
        public const float FastKmh = 55f;    // これを超えると、ほとんど見てもらえない
        public const float BarMaxKmh = 80f;  // 帯の右端

        const float FastFactor = 0.5f, TooFastFactor = 0.15f;

        /// <summary>気づく距離（m）。注目度の段階ごと。</summary>
        static readonly float[] Radius = { 9f, 14f, 20f, 28f };

        /// <summary>気づくまでに見ている時間（秒）。人ごとにこの間で決まる。
        /// 長くすると、トラックが通り過ぎてから反応するようになり、見てもらえたことが分かりにくい。</summary>
        public const float NeedMin = 0.2f, NeedMax = 0.7f;
        /// <summary>周りの車が気づくまでの時間（秒）。</summary>
        public const float CarNeed = 0.5f;

        // ---- また数えられるようになるまで ----
        /// <summary>数えてからの時間（秒）。</summary>
        public const float ForgetSeconds = 12f;
        /// <summary>気づく距離の外へ、さらにこれだけ離れたら（m）。その場で止まっていても増えない。</summary>
        public const float ForgetDistance = 12f;

        // ---- 精算 ----
        /// <summary>見てもらえた人 この人数ごとに 評判 +1。</summary>
        public const int PeoplePerFame = 30;
        // ---- 目標（3 段階）と、評価の文言 ----
        // 依頼データの目標人数（viewer_goal）は、まんなかの段階の人数。1・3 段階目はそこからの倍率で決まる。
        // どの結果でも「だめだった」とは言わない。まだ届いていないときは、次の楽しみとして書く。
        static readonly float[] GoalRate = { 0.5f, 1f, 5f / 3f };
        static readonly int[] RankTrust = { 0, 1, 3, 5 };
        static readonly string[] RankNames = { "お披露目", "上々", "大盛況", "伝説" };
        static readonly string[] RankTitles = { "お披露目 完了！", "上々の評判！", "大盛況！", "伝説の一台！" };
        static readonly string[] RankComments =
        {
            "町のみんなに、この一台を知ってもらえた。",
            "「いいトラックを見た」と、あちこちで話が弾んでいる。",
            "通りは大にぎわい。大売り出しも大成功だ。",
            "今日の走りは、この町でずっと語り継がれるだろう。",
        };
        static readonly string[] RankColors = { "#9fd8ff", "#66ff99", "#ffd75a", "#ff9ed8" };

        /// <summary>段階の数（お披露目は含めない）。</summary>
        public const int MaxRank = 3;

        /// <summary>段階 rank（1〜3）の目標人数。10 人単位にそろえる。</summary>
        public static int Goal(int baseGoal, int rank)
        {
            return Mathf.Max(1, Mathf.RoundToInt(baseGoal * GoalRate[Mathf.Clamp(rank, 1, MaxRank) - 1] / 10f) * 10);
        }

        /// <summary>届いた段階。0（お披露目）〜 3（伝説）。</summary>
        public static int Rank(int baseGoal, int count)
        {
            int r = 0;
            while (r < MaxRank && count >= Goal(baseGoal, r + 1)) r++;
            return r;
        }

        public static string RankName(int rank) { return RankNames[rank]; }
        public static string RankTitle(int rank) { return RankTitles[rank]; }
        public static string RankComment(int rank) { return RankComments[rank]; }
        public static string RankColor(int rank) { return RankColors[rank]; }
        /// <summary>段階ごとの信頼。</summary>
        public static int Trust(int rank) { return RankTrust[rank]; }

        /// <summary>「上々 150人 ／ 大盛況 300人 ／ 伝説 500人」。</summary>
        public static string GoalList(int baseGoal)
        {
            string t = "";
            for (int r = 1; r <= MaxRank; r++) t += (r > 1 ? " ／ " : "") + RankNames[r] + " " + Goal(baseGoal, r) + "人";
            return t;
        }

        public static float NoticeRadius(int attentionLevel)
        {
            return Radius[Mathf.Clamp(attentionLevel, 0, Radius.Length - 1)];
        }

        /// <summary>見た時間のたまりやすさ（1 がふつう）。</summary>
        public static float SpeedFactor(float kmh)
        {
            return kmh <= GoodKmh ? 1f : kmh <= FastKmh ? FastFactor : TooFastFactor;
        }

        /// <summary>見てもらえた人数で入る評判。</summary>
        public static int Fame(int count) { return count / PeoplePerFame; }

        /// <summary>報酬。まんなかの段階の人数で依頼の報酬どおり、それより多ければ、その分だけ上限なしで増える。</summary>
        public static int Pay(int reward, int count, int goal)
        {
            return Mathf.RoundToInt((float)reward * count / Mathf.Max(1, goal) / 100f) * 100;
        }
    }
}
