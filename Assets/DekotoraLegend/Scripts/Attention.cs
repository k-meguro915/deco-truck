using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 注目度：今の車の派手さ（PlayerState.Looks）だけで決まる段階。走り込んで積み上げる「評判」とは分ける。
    /// 見た目パーツ4つを同じ段階でそろえると、控えめ＝ちょっと目立つ、本格＝道の人気者、全盛り＝街の主役になる。
    /// 段階ごとの周りの車の反応の強さも、ここの表で決める（AttentionReactions が使う）。
    /// </summary>
    public class Attention
    {
        /// <summary>0（ふつうのトラック）〜3（街の主役）。</summary>
        public int level;
        public string name;
        /// <summary>この段階になる派手さ。</summary>
        public int minLooks;
        /// <summary>結果画面での色。</summary>
        public string color;

        // ---- 周りの車の反応 ----
        /// <summary>対向車・後ろの車がパッシングする確率（1台につき1回だけ決める）。</summary>
        public float flashChance;
        /// <summary>前を走る車がハザードで合図する確率。</summary>
        public float greetChance;
        /// <summary>隣の車線の車が並んで眺める確率。</summary>
        public float admireChance;
        /// <summary>反応と反応の間のいちばん短い時間（秒）。反応の多さは、ほぼこれで決まる。</summary>
        public float interval;
        /// <summary>同時に並んで眺める車の数。</summary>
        public int maxAdmirers;
        /// <summary>道を譲る確率に足す分。性能の低下を打ち消さないよう、少しだけ。</summary>
        public float yieldBonus;
        /// <summary>「おっ、デコトラだ」の吹き出しの出やすさ（性格の確率への倍率）。</summary>
        public float thoughtMul;

        static readonly Attention[] Levels =
        {
            new Attention { level = 0, name = "ふつうのトラック", minLooks = 0, color = "#c7ccd8", interval = 60f },
            new Attention { level = 1, name = "ちょっと目立つ", minLooks = 30, color = "#8fd3ff",
                flashChance = 0.25f, greetChance = 0.1f, interval = 25f, yieldBonus = 0.02f, thoughtMul = 0.7f },
            new Attention { level = 2, name = "道の人気者", minLooks = 75, color = "#ff9ed8",
                flashChance = 0.5f, greetChance = 0.25f, admireChance = 0.35f, interval = 12f, maxAdmirers = 1, yieldBonus = 0.04f, thoughtMul = 1.2f },
            new Attention { level = 3, name = "街の主役", minLooks = 150, color = "#ffd75a",
                flashChance = 0.8f, greetChance = 0.45f, admireChance = 0.6f, interval = 6f, maxAdmirers = 2, yieldBonus = 0.06f, thoughtMul = 2f },
        };

        public const int MaxLevel = 3;

        public static Attention Of(int looks)
        {
            for (int i = Levels.Length - 1; i > 0; i--) if (looks >= Levels[i].minLooks) return Levels[i];
            return Levels[0];
        }

        /// <summary>「★★☆」</summary>
        public string Stars { get { return new string('★', level) + new string('☆', MaxLevel - level); } }
    }
}
