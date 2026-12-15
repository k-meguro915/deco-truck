using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 車庫のハブの右下に出す「章の目標」カード。章をクリアするのに要るもの（配送件数・信頼）と、
    /// 次の依頼が増える人気を、進み具合のメーターで見せる。会社の成績（信頼・人気・配送件数）はここだけに出す。
    /// GarageScene が画面を出すとき・値が変わったときに Show を呼ぶ。
    /// 組み立てはメニュー「デコトラ・レジェンド → 車庫の UI を作る」（GarageSceneBuilder.BuildGoalCard）。
    /// </summary>
    public class ChapterGoalCard : MonoBehaviour
    {
        [SerializeField] Text titleText;

        [Header("配送件数")]
        [SerializeField] RectTransform deliveriesFill;
        [SerializeField] Text deliveriesText;
        [SerializeField] Text deliveriesCheck;

        [Header("信頼")]
        [SerializeField] RectTransform trustFill;
        [SerializeField] Text trustText;
        [SerializeField] Text trustCheck;

        [Header("人気（次の依頼の解放）")]
        [SerializeField] RectTransform popularityFill;
        [SerializeField] Text popularityText;
        [SerializeField] Text popularityNote;

        [SerializeField] Text footerText;

        [Header("色")]
        public Color going = new Color(0.36f, 0.62f, 1f, 1f);
        public Color done = new Color(0.29f, 0.89f, 0.48f, 1f);
        public Color pop = new Color(1f, 0.42f, 0.62f, 1f);

        /// <summary>今の状態を出す。</summary>
        public void Show(PlayerState s)
        {
            if (s == null) return;
            if (titleText != null) titleText.text = "章1「町の定期便」" + (s.chapterCleared ? "　<color=#66ff99>クリア済み</color>" : "");

            int dNeed = Tuning.ChapterClearDeliveries, tNeed = Tuning.ChapterClearTrust;
            bool dOk = s.deliveries >= dNeed, tOk = s.trust >= tNeed;
            Bar(deliveriesFill, (float)s.deliveries / dNeed, dOk ? done : going);
            Set(deliveriesText, s.deliveries + "<size=18> / " + dNeed + " 件</size>");
            Set(deliveriesCheck, dOk ? "<color=#66ff99>✔</color>" : "");
            Bar(trustFill, (float)s.trust / tNeed, tOk ? done : going);
            Set(trustText, s.trust + "<size=18> / " + tNeed + "</size>");
            Set(trustCheck, tOk ? "<color=#66ff99>✔</color>" : "");

            // 人気：次に解放される町の依頼まで
            JobDef next = NextUnlock(s);
            int popNeed = next != null ? next.requiredPopularity : 0;
            Bar(popularityFill, next != null ? (float)s.Popularity / Mathf.Max(1, popNeed) : 1f, pop);
            Set(popularityText, s.Popularity + (next != null ? "<size=18> / " + popNeed + "</size>" : ""));
            Set(popularityNote, next != null ? "人気 " + popNeed + " で「" + next.name + "」が受けられる" : "町の依頼はぜんぶ受けられる");

            string foot;
            if (s.chapterCleared) foot = "章2「商店街配送」は準備中。町の配送は続けられる。";
            else if (dOk && tOk) foot = "条件はそろった。次の配送を終えるとクリア。";
            else foot = "納期を守り、荷物を傷めずに届けると信頼が上がる。";
            Set(footerText, foot);
        }

        /// <summary>まだ受けられない町の依頼のうち、いちばん少ない人気で解放されるもの（無ければ null）。</summary>
        static JobDef NextUnlock(PlayerState s)
        {
            JobDef best = null;
            List<JobDef> board = JobGenerator.Board(s);
            foreach (JobDef j in board)
            {
                if (j.highway || j.requiredPopularity <= s.Popularity) continue;
                if (best == null || j.requiredPopularity < best.requiredPopularity) best = j;
            }
            return best;
        }

        static void Bar(RectTransform fill, float share, Color c)
        {
            if (fill == null) return;
            fill.anchorMax = new Vector2(Mathf.Clamp01(share), 1f);
            Graphic g = fill.GetComponent<Graphic>();
            if (g != null) g.color = c;
        }

        static void Set(Text t, string s)
        {
            if (t != null) t.text = s;
        }
    }
}
