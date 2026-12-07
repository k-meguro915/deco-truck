using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 案件選択の右の詳細（B案：一覧と詳細）。左の一覧で選んだ依頼を、ゆったり縦に並べて出す：
    ///   件名・天気の効き方・道すじ（車庫 → 届け先）・荷物・重さ（目盛り）・壊れやすさ（●3つ）・納期・違約金・説明・報酬と「この仕事を受ける」
    /// 受けられない依頼は、ボタンの代わりに解放に要る人気とメーターを出す。
    /// GarageScene が Show で中身を入れる。組み立てはメニュー「車庫の UI を作る」（GarageSceneBuilder.BuildJobDetail）。
    /// </summary>
    public class JobDetailView : MonoBehaviour
    {
        public Text titleText;
        public Text weatherText;
        public Text destText;
        public Text cargoText;
        public Text weightText;
        public Graphic[] weightSegments;
        public Text fragilityText;
        public Graphic[] fragilityDots;
        public Text timeText;
        public Text penaltyText;
        public Text descriptionText;
        public Text rewardText;
        public Button acceptButton;
        public GameObject lockBox;
        public Text lockedText;
        public RectTransform lockFill;
        [Tooltip("依頼が1つも無いときに隠すもの")]
        public GameObject body;

        public Color segOn = new Color(0.55f, 0.78f, 1f, 1f);
        public Color segOff = new Color(0.22f, 0.24f, 0.3f, 1f);

        /// <summary>重さの目盛り1つぶん（kg）。</summary>
        public const float KgPerSegment = 2000f;

        /// <summary>壊れやすさの段（1：丈夫 2：ふつう 3：とても壊れやすい。FlowUI.Fragility と同じ区切り）。</summary>
        public static int FragilityLevel(float f) { return f < 0.8f ? 1 : f < 1.5f ? 2 : 3; }

        public static Color FragilityColor(float f)
        {
            int l = FragilityLevel(f);
            return l == 1 ? new Color(0.29f, 0.89f, 0.48f) : l == 2 ? new Color(0.94f, 0.69f, 0.19f) : new Color(1f, 0.3f, 0.25f);
        }

        public static string Dots(int level) { return new string('●', level) + new string('○', 3 - level); }

        /// <summary>依頼の中身を出す（j が null なら中身を隠す）。</summary>
        public void Show(JobDef j, PlayerState s, bool locked)
        {
            if (body != null) body.SetActive(j != null);
            if (j == null) return;

            if (titleText != null) titleText.text = j.name;
            if (weatherText != null)
            {
                weatherText.gameObject.SetActive(s.raining);
                weatherText.text = "今夜は" + Weather.NameOf(s.weather) + "：報酬 " + Tuning.RainRewardRate.ToString("F1") + "倍。路面が滑り、荷崩れしやすい。";
            }
            string dest = j.highway ? j.destLabel : Destinations.Name(j.destination);
            string place = j.highway ? j.destPlace : Destinations.Place(j.destination);
            if (destText != null) destText.text = dest
                + (string.IsNullOrEmpty(place) ? "" : "\n<size=19><color=#ccd1e0>" + place + "</color></size>")
                + (j.highway && j.realKm > 0f ? "<size=19><color=#ccd1e0>　約 " + j.realKm.ToString("F0") + "km</color></size>" : "");
            if (cargoText != null) cargoText.text = j.cargoName;

            if (weightText != null) weightText.text = (j.cargoKg / 1000f).ToString("F1") + "t";
            if (weightSegments != null)
            {
                int lit = Mathf.Clamp(Mathf.CeilToInt(j.cargoKg / KgPerSegment - 0.001f), 1, weightSegments.Length);
                for (int i = 0; i < weightSegments.Length; i++)
                    if (weightSegments[i] != null) weightSegments[i].color = i < lit ? segOn : segOff;
            }
            int level = FragilityLevel(j.fragility);
            Color fc = FragilityColor(j.fragility);
            if (fragilityDots != null)
                for (int i = 0; i < fragilityDots.Length; i++)
                    if (fragilityDots[i] != null) fragilityDots[i].color = i < level ? fc : segOff;
            if (fragilityText != null) fragilityText.text = FlowUI.Fragility(j.fragility);
            if (timeText != null) timeText.text = FlowUI.Time(j.timeLimitSec);
            if (penaltyText != null) penaltyText.text = FlowUI.Yen(j.penalty) + "<size=18><color=#ccd1e0>（荷物が全部だめになったとき）</color></size>";
            if (descriptionText != null) descriptionText.text = j.description;
            if (rewardText != null) rewardText.text = FlowUI.Yen(j.reward);

            if (acceptButton != null) acceptButton.gameObject.SetActive(!locked);
            if (lockBox != null) lockBox.SetActive(locked);
            if (lockedText != null) lockedText.text = "人気 " + j.requiredPopularity + " で受けられる（いま " + s.Popularity + "）";
            if (lockFill != null)
                lockFill.anchorMax = new Vector2(Mathf.Clamp01((float)s.Popularity / Mathf.Max(1, j.requiredPopularity)), 1f);
        }
    }
}
