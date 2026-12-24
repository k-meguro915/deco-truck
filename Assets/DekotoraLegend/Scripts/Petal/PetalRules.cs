using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 花吹雪走行の決まり（数値の調整はここ）。
    ///   ・走っているあいだ、速さに応じて花びらが舞い、舞った枚数がそのまま得点になる。道に置いた物を拾う遊びではない
    ///   ・ゴールまで 1m 進むごとに数え、速いほど 1m あたりの枚数が多い（PerMetre）。カーブで速さを落とさないほど伸びる
    ///   ・派手な車（注目度が高い）ほど、多く舞う
    /// </summary>
    public static class PetalRules
    {
        // ---- 速さと舞い方 ----
        public const float WeakKmh = 40f;    // ここまでは、そっと舞う
        public const float StrongKmh = 80f;  // ここから、花吹雪になる
        public const float BarMaxKmh = 120f; // 帯の右端
        /// <summary>これより遅いと舞わない。</summary>
        public const float MinKmh = 8f;

        /// <summary>1m 進むごとに舞う枚数。80km/h で PetalsAtStrong、速さの 2 乗で増える（60km/h で約半分、100km/h で約 1.6 倍）。</summary>
        const float PetalsAtStrong = 1.55f;
        public static float PerMetre(float kmh)
        {
            if (kmh < MinKmh) return 0f;
            float k = kmh / StrongKmh;
            return PetalsAtStrong * k * k;
        }

        /// <summary>舞う絵の強さ。40km/h で 0.35、80km/h で 1、120km/h で 1.6。</summary>
        public static float Power(float kmh)
        {
            if (kmh < MinKmh) return 0f;
            if (kmh < WeakKmh) return Mathf.Lerp(0.05f, 0.35f, Mathf.InverseLerp(MinKmh, WeakKmh, kmh));
            if (kmh < StrongKmh) return Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(WeakKmh, StrongKmh, kmh));
            return Mathf.Lerp(1f, 1.6f, Mathf.InverseLerp(StrongKmh, BarMaxKmh, kmh));
        }

        /// <summary>車の見た目：注目度 1 段階ごとに、舞う枚数の割合が増える。</summary>
        public static float LookRate(int attentionLevel) { return 1f + 0.08f * attentionLevel; }

        // ---- 精算 ----
        /// <summary>この枚数ごとに 評判 +1。</summary>
        public const int PetalsPerFame = 300;

        // ---- 評価の文言（段階の人数の決め方と色・信頼は、宣伝走行と同じ PromoRules）----
        static readonly string[] Names = { "ひとひら", "満開", "花吹雪", "千本桜" };
        static readonly string[] Titles = { "ひとひらの風！", "満開の走り！", "見事な花吹雪！", "伝説の千本桜！" };
        static readonly string[] Comments =
        {
            "通ったあとに、やさしい風が残った。",
            "祭りの後の並木道が、もう一度にぎわった。",
            "片付けの手を止めて、みんなが見とれている。",
            "この夜の桜は、来年の祭りでも語られるだろう。",
        };
        // ---- 雑誌の誌面 ----
        static readonly string[] Placements = { "読者の一枚", "見開き掲載", "巻頭特集", "表紙" };
        static readonly string[] Headlines = { "小さな春を、連れて走る。", "満開の夜を、駆け抜ける。", "花吹雪、街道を染める。", "千本桜、伝説の一夜。" };
        public static string Placement(int rank) { return Placements[rank]; }
        public static string Headline(int rank) { return Headlines[rank]; }

        public static string Name(int rank) { return Names[rank]; }
        public static string Title(int rank) { return Titles[rank]; }
        public static string Comment(int rank) { return Comments[rank]; }

        /// <summary>「満開 1,000枚 ／ …」。</summary>
        public static string GoalList(int baseGoal)
        {
            string t = "";
            for (int r = 1; r <= PromoRules.MaxRank; r++) t += (r > 1 ? " ／ " : "") + Names[r] + " " + PromoRules.Goal(baseGoal, r).ToString("N0") + "枚";
            return t;
        }
    }
}
