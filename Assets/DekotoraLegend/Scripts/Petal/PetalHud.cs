using UnityEngine;
using Text = UnityEngine.UI.Text;

namespace DekotoraLegend
{
    /// <summary>
    /// 花吹雪走行の走行中の画面：舞わせた花びら（左上）・残り時間（右上）・舞い方の帯（下）。
    /// 組み立ては PetalSceneBuilder。値は PetalScene が毎フレーム入れる。
    /// </summary>
    public class PetalHud : MonoBehaviour
    {
        [Header("舞わせた花びら")]
        public Text countText;
        public Text goalText;
        public RectTransform countFill;
        public UnityEngine.UI.Image countFillImage;
        public Text attentionText;

        [Header("残り時間")]
        public Text timeText;

        [Header("舞い方の目安")]
        public Text speedText;
        public Text speedHintText;
        [Tooltip("今の速さを指す印（帯の上を左右に動く）")]
        public RectTransform speedMarker;

        int ticksFor;
        Text goalDistanceText;   // ゴールまでの距離。再生時に地図の下へ作る

        /// <summary>走り出すとき。map は地図の絵（その下の端に、ゴールまでの距離を出す）。</summary>
        public void Begin(Attention level, UnityEngine.UI.RawImage map)
        {
            if (map != null && timeText != null && goalDistanceText == null)
            {
                goalDistanceText = Instantiate(timeText, map.transform.parent);
                goalDistanceText.name = "GoalDistanceText";
                goalDistanceText.fontSize = 28;
                goalDistanceText.alignment = TextAnchor.MiddleRight;
                RectTransform rt = goalDistanceText.rectTransform;
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, -4f);
                rt.sizeDelta = new Vector2(0f, 40f);
                UnityEngine.UI.Shadow shadow = goalDistanceText.gameObject.AddComponent<UnityEngine.UI.Shadow>();
                shadow.effectDistance = new Vector2(2f, -2f);
            }
            // 前に作ったシーンの画面を、今の決まりに合わせる
            Transform chain = transform.Find("ChainPanel");
            if (chain != null) Destroy(chain.gameObject);
            if (speedMarker != null) LayoutBands((RectTransform)speedMarker.parent);

            if (attentionText != null)
                attentionText.text = "注目度 <color=" + level.color + ">" + level.Stars + "</color>　"
                    + (level.level > 0 ? "舞う花びら +" + Mathf.RoundToInt((PetalRules.LookRate(level.level) - 1f) * 100f) + "%" : "派手な車ほど、よく舞う");
        }

        /// <summary>速さの帯の色分けと目盛りを、PetalRules の速さに合わせて並べる（画面を作るツールも使う）。</summary>
        public static void LayoutBands(RectTransform bar)
        {
            float[] kmh = { 0f, PetalRules.WeakKmh, PetalRules.StrongKmh, PetalRules.BarMaxKmh };
            string[] names = { "Weak", "Good", "Strong" };
            for (int i = 0; i < names.Length; i++)
            {
                RectTransform band = bar.Find(names[i]) as RectTransform;
                if (band == null) continue;
                band.anchorMin = new Vector2(kmh[i] / PetalRules.BarMaxKmh, 0f);
                band.anchorMax = new Vector2(kmh[i + 1] / PetalRules.BarMaxKmh, 1f);
            }
            int mark = 1;
            foreach (Transform t in bar)
            {
                Text label = t.name.StartsWith("Mark") ? t.GetComponent<Text>() : null;
                if (label == null || mark > 2) continue;     // 「Marker」（今の速さの印）は文字ではない
                float x = kmh[mark] / PetalRules.BarMaxKmh;
                label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(x, 0f);
                label.text = kmh[mark++].ToString("F0");
            }
        }

        /// <summary>goal は依頼の目標枚数（まんなかの段階）。</summary>
        public void Show(int count, int goal, PetalField field, float remain, float kmh, float goalMeters)
        {
            int rank = PromoRules.Rank(goal, count);
            if (countText != null)
                countText.text = count.ToString("N0") + "<size=30>枚</size>";
            if (goalText != null)
                goalText.text = rank < PromoRules.MaxRank
                    ? "<color=" + PromoRules.RankColor(rank + 1) + ">" + PetalRules.Name(rank + 1) + "</color> まで " + (PromoRules.Goal(goal, rank + 1) - count).ToString("N0") + "枚"
                    : "<color=" + PromoRules.RankColor(rank) + ">" + PetalRules.Name(rank) + " 達成！</color>";
            float top = PromoRules.Goal(goal, PromoRules.MaxRank);
            if (countFill != null)
            {
                countFill.anchorMax = new Vector2(Mathf.Clamp01(count / top), 1f);
                if (ticksFor != goal)
                {
                    ticksFor = goal;
                    PromoHud.PlaceTicks((RectTransform)countFill.parent, goal, top);
                }
            }
            Color c;
            if (countFillImage != null && ColorUtility.TryParseHtmlString(PromoRules.RankColor(rank), out c)) countFillImage.color = c;

            if (timeText != null)
                timeText.text = (remain < 10f ? "<color=#ff6655>" : "<color=#ffffff>") + FlowUI.Time(Mathf.Max(0f, remain)) + "</color>";

            if (goalDistanceText != null)
                goalDistanceText.text = goalMeters > 0f ? "ゴールまで " + goalMeters.ToString("N0") + "m" : "<color=#ff9ed8>ゴール！</color>";

            if (speedText != null) speedText.text = kmh.ToString("F0") + "<size=22> km/h</size>";
            if (speedMarker != null)
            {
                float x = Mathf.Clamp01(kmh / PetalRules.BarMaxKmh);
                speedMarker.anchorMin = new Vector2(x, 0f);
                speedMarker.anchorMax = new Vector2(x, 1f);
            }
            if (speedHintText != null)
                speedHintText.text = "<size=20><color=#ccd1e0>毎秒 " + field.PerSecond.ToString("F0") + "枚</color></size>　" + (kmh < PetalRules.WeakKmh ? "<color=#ffd9e6>そっと舞う</color>"
                    : kmh < PetalRules.StrongKmh ? "<color=#ff9ed8>よく舞う</color>"
                    : "<color=#ffd75a>花吹雪！</color>");
        }
    }
}
