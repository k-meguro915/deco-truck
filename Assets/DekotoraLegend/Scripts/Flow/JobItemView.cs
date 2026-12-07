using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 案件選択の一覧の1件（プレハブ JobItem）。1件を1枚の札にして、横に読めるようにする：
    ///   左：荷物の絵（受けられない依頼は鍵）
    ///   真ん中：件名（雨の夜は「雨 1.5倍」）と、届け先・納期・重さ（目盛り）・壊れやすさ（●3つ）の小さい札
    ///   右：報酬（大きく）・違約金・「受ける」ボタン（受けられない依頼は、解放に要る人気とメーター）
    /// 説明文は、札にマウスを乗せたとき・ボタンを選んだときだけ、札の下に出す。
    /// 中身は GarageScene が Show で入れる。組み立てはメニュー「車庫の UI を作る」（GarageSceneBuilder.JobItemPrefab）。
    /// </summary>
    public class JobItemView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public Text titleText;
        public Text rewardText;
        public Text penaltyText;
        public Text destText;
        public Text timeText;
        public Text weightText;
        [Tooltip("重さの目盛り（左から。1つ 2t）")]
        public Graphic[] weightSegments;
        public Text fragilityText;
        [Tooltip("壊れやすさの●（左から3つ）")]
        public Graphic[] fragilityDots;
        public Text descriptionText;
        [Tooltip("人気が足りなくて受けられないときの説明")]
        public Text lockedText;
        public GameObject lockMeter;
        public RectTransform lockFill;
        public GameObject cargoIcon;
        public GameObject lockIcon;
        public Button acceptButton;
        [Tooltip("札の高さ（説明文を出すと descriptionHeight だけ伸びる）")]
        public LayoutElement layout;
        public float height = 128f;
        public float descriptionHeight = 30f;

        [Header("色")]
        public Color segOn = new Color(0.55f, 0.78f, 1f, 1f);
        public Color segOff = new Color(0.22f, 0.24f, 0.3f, 1f);
        public Color sturdy = new Color(0.29f, 0.89f, 0.48f, 1f);
        public Color normal = new Color(0.94f, 0.69f, 0.19f, 1f);
        public Color fragile = new Color(1f, 0.3f, 0.25f, 1f);

        /// <summary>重さの目盛り1つぶん（kg）。</summary>
        public const float KgPerSegment = 2000f;

        bool hovered, expanded;

        /// <summary>依頼の中身を出す。locked なら受けられない（ボタンの代わりに解放の条件を出す）。</summary>
        public void Show(JobDef j, PlayerState s, bool locked)
        {
            string rain = s.raining ? "　<size=20><color=#8ec9ff>" + Weather.NameOf(s.weather) + " 報酬" + Tuning.RainRewardRate.ToString("F1") + "倍</color></size>" : "";
            if (titleText != null) titleText.text = j.name + rain;
            if (rewardText != null) rewardText.text = FlowUI.Yen(j.reward);
            if (penaltyText != null) penaltyText.text = "違約金 " + FlowUI.Yen(j.penalty);

            string dest = j.highway ? j.destLabel : Destinations.Name(j.destination);
            string place = j.highway ? j.destPlace : Destinations.Place(j.destination);
            if (destText != null) destText.text = dest + (string.IsNullOrEmpty(place) ? "" : "<size=16>（" + place + "）</size>")
                + (j.highway && j.realKm > 0f ? "<size=16>　" + j.realKm.ToString("F0") + "km</size>" : "");
            if (timeText != null) timeText.text = "納期 " + FlowUI.Time(j.timeLimitSec);

            // 重さ：数字と目盛り
            if (weightText != null) weightText.text = (j.cargoKg / 1000f).ToString("F1") + "t";
            if (weightSegments != null)
            {
                int lit = Mathf.Clamp(Mathf.CeilToInt(j.cargoKg / KgPerSegment - 0.001f), 1, weightSegments.Length);
                for (int i = 0; i < weightSegments.Length; i++)
                    if (weightSegments[i] != null) weightSegments[i].color = i < lit ? segOn : segOff;
            }

            // 壊れやすさ：3段（FlowUI.Fragility と同じ区切り）
            int level = j.fragility < 0.8f ? 1 : j.fragility < 1.5f ? 2 : 3;
            Color fc = level == 1 ? sturdy : level == 2 ? normal : fragile;
            if (fragilityDots != null)
                for (int i = 0; i < fragilityDots.Length; i++)
                    if (fragilityDots[i] != null) fragilityDots[i].color = i < level ? fc : segOff;
            if (fragilityText != null) fragilityText.text = FlowUI.Fragility(j.fragility);

            if (descriptionText != null) descriptionText.text = j.description;

            // 受けられるか
            if (acceptButton != null) acceptButton.gameObject.SetActive(!locked);
            if (cargoIcon != null) cargoIcon.SetActive(!locked);
            if (lockIcon != null) lockIcon.SetActive(locked);
            if (lockedText != null)
            {
                lockedText.gameObject.SetActive(locked);
                lockedText.text = "人気 " + j.requiredPopularity + " で解放（いま " + s.Popularity + "）";
            }
            if (lockMeter != null) lockMeter.SetActive(locked);
            if (lockFill != null)
                lockFill.anchorMax = new Vector2(Mathf.Clamp01((float)s.Popularity / Mathf.Max(1, j.requiredPopularity)), 1f);
            SetExpanded(false);
        }

        public void OnPointerEnter(PointerEventData e) { hovered = true; }
        public void OnPointerExit(PointerEventData e) { hovered = false; }

        void Update()
        {
            bool selected = acceptButton != null && EventSystem.current != null
                && EventSystem.current.currentSelectedGameObject == acceptButton.gameObject;
            bool want = hovered || selected;
            if (want != expanded) SetExpanded(want);
        }

        /// <summary>説明文を出す・しまう（札の高さも変える）。</summary>
        void SetExpanded(bool on)
        {
            expanded = on;
            bool hasText = descriptionText != null && !string.IsNullOrEmpty(descriptionText.text);
            if (descriptionText != null) descriptionText.gameObject.SetActive(on && hasText);
            if (layout != null)
            {
                float h = height + (on && hasText ? descriptionHeight : 0f);
                layout.minHeight = h;
                layout.preferredHeight = h;
            }
        }
    }
}
