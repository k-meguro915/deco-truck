using UnityEngine;
using Text = UnityEngine.UI.Text;

namespace DekotoraLegend
{
    /// <summary>
    /// 宣伝走行の走行中の画面：見てもらえた人（左上）・残り時間（右上）・計器盤とミラー（下。ModeCockpit）。
    /// 左上は、依頼のブランドの色・マーク・宣伝文句のカード（PromoBrandCard）。
    /// 組み立ては PromoSceneBuilder。値は PromoScene が毎フレーム入れる。
    /// </summary>
    public class PromoHud : MonoBehaviour
    {
        [Header("計器盤とミラー")]
        public ModeCockpit cockpit;

        [Header("ブランドのカード")]
        public PromoBrandCard card;

        [Header("見てもらえた人")]
        public Text countText;
        public Text goalText;
        public RectTransform countFill;
        public UnityEngine.UI.Image countFillImage;
        public Text attentionText;

        [Header("残り時間")]
        public Text timeText;

        [Header("速さの目安（前の版の画面の帯。今は計器盤で見せる）")]
        public Text speedText;
        public Text speedHintText;
        [Tooltip("今の速さを指す印（帯の上を左右に動く）")]
        public RectTransform speedMarker;

        int ticksFor;   // 区切りを置いた目標人数

        static readonly Color Slow = new Color(0.62f, 0.85f, 1f), Good = new Color(0.4f, 1f, 0.6f), Fast = new Color(1f, 0.84f, 0.35f), TooFast = new Color(1f, 0.4f, 0.33f);

        /// <summary>走り出すとき：注目度と、気づいてもらえる距離を出す。</summary>
        public void Begin(Attention level, BrandData brand, SideMirrors mirrors)
        {
            if (cockpit != null)
                cockpit.Begin(mirrors, new GaugeBand(0f, PromoRules.SlowKmh, Slow), new GaugeBand(PromoRules.SlowKmh, PromoRules.GoodKmh, Good),
                    new GaugeBand(PromoRules.GoodKmh, PromoRules.FastKmh, Fast), new GaugeBand(PromoRules.FastKmh, DriveMeters.SpeedMax, TooFast));
            if (card != null) card.Begin(brand);
            if (attentionText != null)
                attentionText.text = "注目度 " + (card != null ? card.ColorTag : "<color=" + level.color + ">") + level.Stars + "</color>　約"
                    + PromoRules.NoticeRadius(level.level).ToString("F0") + "m先から気づかれる";
        }

        /// <summary>goal は依頼の目標人数（まんなかの段階）。</summary>
        public void Show(int count, int goal, float sinceGain, float remain, float kmh)
        {
            int rank = PromoRules.Rank(goal, count);
            if (countText != null)
            {
                countText.text = count + "<size=30>人</size>";
                countText.rectTransform.localScale = Vector3.one * (1f + 0.18f * Mathf.Clamp01(1f - sinceGain / 0.25f));
            }
            if (card != null)
            {
                card.Show(goal, rank);
                if (goalText != null)
                    goalText.text = rank < PromoRules.MaxRank
                        ? PromoRules.RankName(rank + 1) + "まで\n" + card.ColorTag + "<b><size=30>" + (PromoRules.Goal(goal, rank + 1) - count) + "人</size></b></color>"
                        : card.ColorTag + "<b><size=30>" + PromoRules.RankName(rank) + "</size></b></color>\n達成！";
            }
            else if (goalText != null)
                goalText.text = rank < PromoRules.MaxRank
                    ? "<color=" + PromoRules.RankColor(rank + 1) + ">" + PromoRules.RankName(rank + 1) + "</color> まで " + (PromoRules.Goal(goal, rank + 1) - count) + "人"
                    : "<color=" + PromoRules.RankColor(rank) + ">" + PromoRules.RankName(rank) + " 達成！</color>";
            // 帯の右端が、いちばん上の段階
            float top = PromoRules.Goal(goal, PromoRules.MaxRank);
            if (countFill != null)
            {
                countFill.anchorMax = new Vector2(Mathf.Clamp01(count / top), 1f);
                if (card == null && ticksFor != goal)
                {
                    ticksFor = goal;
                    PlaceTicks((RectTransform)countFill.parent, goal, top);
                }
            }
            Color c;
            if (card == null && countFillImage != null && ColorUtility.TryParseHtmlString(PromoRules.RankColor(rank), out c)) countFillImage.color = c;

            if (timeText != null)
                timeText.text = (remain < 10f ? "<color=#ff6655>" : "<color=#ffffff>") + FlowUI.Time(Mathf.Max(0f, remain)) + "</color>";

            if (cockpit != null)
            {
                if (kmh < PromoRules.SlowKmh) cockpit.Hint("ゆっくり", Slow);
                else if (kmh <= PromoRules.GoodKmh) cockpit.Hint("ちょうどいい速さ", Good);
                else if (kmh <= PromoRules.FastKmh) cockpit.Hint("速め", Fast);
                else cockpit.Hint("速すぎ", TooFast);
            }
            if (speedText != null) speedText.text = kmh.ToString("F0") + "<size=22> km/h</size>";
            if (speedMarker != null)
            {
                float x = Mathf.Clamp01(kmh / PromoRules.BarMaxKmh);
                speedMarker.anchorMin = new Vector2(x, 0f);
                speedMarker.anchorMax = new Vector2(x, 1f);
            }
            if (speedHintText != null)
                speedHintText.text = kmh < PromoRules.SlowKmh ? "<color=#9fd8ff>よく見てもらえるが、あまり回れない</color>"
                    : kmh <= PromoRules.GoodKmh ? "<color=#66ff99>しっかり見てもらえる</color>"
                    : kmh <= PromoRules.FastKmh ? "<color=#ffd75a>速い：見逃す人が出る</color>"
                    : "<color=#ff6655>速すぎる：ほとんど見てもらえない</color>";
        }

        /// <summary>帯の上に、1・2 段階目の位置の区切りを置く。</summary>
        internal static void PlaceTicks(RectTransform bar, int goal, float top)
        {
            for (int r = 1; r < PromoRules.MaxRank; r++)
            {
                string name = "RankTick" + r;
                RectTransform t = bar.Find(name) as RectTransform;
                if (t == null)
                {
                    GameObject go = new GameObject(name, typeof(RectTransform));
                    go.layer = bar.gameObject.layer;
                    t = (RectTransform)go.transform;
                    t.SetParent(bar, false);
                    UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
                    img.color = Color.white;
                    img.raycastTarget = false;
                }
                float x = PromoRules.Goal(goal, r) / top;
                t.anchorMin = new Vector2(x, 0f);
                t.anchorMax = new Vector2(x, 1f);
                t.sizeDelta = new Vector2(3f, 8f);
                t.anchoredPosition = Vector2.zero;
            }
        }
    }
}
