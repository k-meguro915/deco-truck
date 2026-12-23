using UnityEngine;
using Text = UnityEngine.UI.Text;

namespace DekotoraLegend
{
    /// <summary>
    /// 宣伝走行の走行中の画面：見てもらえた人（左上）・残り時間（右上）・速さの目安の帯（下）。
    /// 組み立ては PromoSceneBuilder。値は PromoScene が毎フレーム入れる。
    /// </summary>
    public class PromoHud : MonoBehaviour
    {
        [Header("見てもらえた人")]
        public Text countText;
        public Text goalText;
        public RectTransform countFill;
        public UnityEngine.UI.Image countFillImage;
        public Text attentionText;

        [Header("残り時間")]
        public Text timeText;

        [Header("速さの目安")]
        public Text speedText;
        public Text speedHintText;
        [Tooltip("今の速さを指す印（帯の上を左右に動く）")]
        public RectTransform speedMarker;

        int ticksFor;   // 区切りを置いた目標人数

        /// <summary>走り出すとき：注目度と、気づいてもらえる距離を出す。</summary>
        public void Begin(Attention level)
        {
            if (attentionText != null)
                attentionText.text = "注目度 <color=" + level.color + ">" + level.Stars + "</color>　約"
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
            if (goalText != null)
                goalText.text = rank < PromoRules.MaxRank
                    ? "<color=" + PromoRules.RankColor(rank + 1) + ">" + PromoRules.RankName(rank + 1) + "</color> まで " + (PromoRules.Goal(goal, rank + 1) - count) + "人"
                    : "<color=" + PromoRules.RankColor(rank) + ">" + PromoRules.RankName(rank) + " 達成！</color>";
            // 帯の右端が、いちばん上の段階
            float top = PromoRules.Goal(goal, PromoRules.MaxRank);
            if (countFill != null)
            {
                countFill.anchorMax = new Vector2(Mathf.Clamp01(count / top), 1f);
                if (ticksFor != goal)
                {
                    ticksFor = goal;
                    PlaceTicks((RectTransform)countFill.parent, goal, top);
                }
            }
            Color c;
            if (countFillImage != null && ColorUtility.TryParseHtmlString(PromoRules.RankColor(rank), out c)) countFillImage.color = c;

            if (timeText != null)
                timeText.text = (remain < 10f ? "<color=#ff6655>" : "<color=#ffffff>") + FlowUI.Time(Mathf.Max(0f, remain)) + "</color>";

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
