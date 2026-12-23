using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 案件選択の左の一覧の1行（プレハブ JobRow）。
    ///   左：荷物の絵（運び方に注意が要る荷物は黄色）。右下に、信頼で来た依頼は盾・人気で来た依頼は星
    ///   真ん中：件名と、注意の札・重さ・距離（受けられない依頼は、解禁の条件と、あといくつ要るか）
    ///   右：報酬と納期
    /// 押す・ゲームパッドで選ぶと onPicked を呼び、GarageScene が右の詳細（JobDetailView）に中身を出す。
    /// 組み立てはメニュー「車庫の UI を作る」（GarageSceneBuilder.JobRowPrefab）。
    /// </summary>
    public class JobRowView : MonoBehaviour, ISelectHandler
    {
        public Text titleText;
        public Text rewardText;
        public Text subText;
        public Graphic frame;          // 選んでいる行の縁
        public Button button;

        [Header("荷物の絵")]
        public Image tileBack;
        public CargoIcon cargoIcon;
        [Tooltip("信頼・人気の依頼の印（丸い下地ごと出し入れする）")]
        public GameObject badge;
        public StatIcon badgeIcon;

        [Header("下の行：受けられる依頼（注意の札・重さ・距離）")]
        public GameObject openLine;
        [Tooltip("注意の札（2枚）と、その文字")]
        public GameObject[] cautionTags;
        public Text[] cautionTexts;
        public Text plainText;

        [Header("下の行：受けられない依頼（解禁の条件）")]
        public GameObject lockLine;
        public CargoIcon lockIcon;
        public Text needText;
        public GameObject lockMeter;
        public Image lockFill;
        public Text leftText;

        [Header("右")]
        public Text timeText;

        // 信頼・人気の色は、エリアの見出し（信頼度・人気度）と同じ
        static readonly Color TrustColor = new Color(0.35f, 0.85f, 1f), PopularityColor = new Color(1f, 0.62f, 0.88f);
        static readonly Color PlainColor = new Color(0.79f, 0.8f, 0.86f), CautionColor = new Color(1f, 0.72f, 0.29f);
        static readonly Color TileCaution = new Color(0.23f, 0.17f, 0.07f), TilePlain = new Color(0.2f, 0.22f, 0.3f);

        public static Color GroupColor(JobGroup g)
        {
            return g == JobGroup.Trust ? TrustColor : g == JobGroup.Popularity ? PopularityColor : PlainColor;
        }

        public Color frameOn = new Color(1f, 0.45f, 0.35f, 1f);
        public Color frameOff = new Color(0f, 0f, 0f, 0f);

        /// <summary>この行を選んだときに呼ぶ。</summary>
        public System.Action<JobRowView> onPicked;
        public JobDef Job { get; private set; }
        public bool Locked { get; private set; }

        void Awake()
        {
            if (button != null) button.onClick.AddListener(() => { if (onPicked != null) onPicked(this); });
        }

        public void OnSelect(BaseEventData e) { if (onPicked != null) onPicked(this); }

        public void Show(JobDef j, PlayerState s, bool locked)
        {
            Job = j;
            Locked = locked;
            if (titleText != null)
            {
                titleText.text = (locked ? "<color=#8a8d98>" : "") + j.name + (locked ? "</color>" : "");
            }
            if (rewardText != null) rewardText.text = locked ? "<color=#8a8d98>" + FlowUI.Yen(j.reward) + "</color>" : FlowUI.Yen(j.reward);
            if (subText != null)
            {
                if (locked) subText.text = "<color=#ff6655>" + JobGenerator.LockOf(j, s).brief + "</color>";
                else subText.text = (j.highway ? "<color=#9fd8ff>長距離 " + j.realKm.ToString("F0") + "km</color>　" : "")
                    + "<color=#" + ColorUtility.ToHtmlStringRGB(JobDetailView.FragilityColor(j.fragility)) + ">"
                    + JobDetailView.Dots(JobDetailView.FragilityLevel(j.fragility)) + "</color>　"
                    + (j.cargoKg / 1000f).ToString("F1") + "t";
            }
            if (cargoIcon != null) ShowDetail(j, s, locked);
            SetPicked(false);
        }

        /// <summary>荷物の絵・注意の札・解禁の条件・納期。</summary>
        void ShowDetail(JobDef j, PlayerState s, bool locked)
        {
            System.Collections.Generic.List<string> cautions = JobTraits.Cautions(j);
            Color icon = cautions.Count > 0 ? CautionColor : PlainColor, tile = cautions.Count > 0 ? TileCaution : TilePlain;
            cargoIcon.Kind = j.cargoKind;
            cargoIcon.color = locked ? Color.Lerp(tile, icon, 0.6f) : icon;   // 受けられない依頼は沈んだ色に
            if (tileBack != null) tileBack.color = tile;

            JobGroup g = JobTraits.Group(j);
            if (badge != null) badge.SetActive(g != JobGroup.Regular);
            if (badgeIcon != null)
            {
                badgeIcon.kind = g == JobGroup.Popularity ? StatIcon.Kind.Star : StatIcon.Kind.Shield;
                badgeIcon.color = GroupColor(g);
                badgeIcon.SetVerticesDirty();
            }

            if (timeText != null)
                timeText.text = locked && j.highway ? "<color=#9fd8ff>長距離</color>"
                    : "<color=#a9aec0>" + (j.kind != JobKind.Delivery ? "制限" : "納期") + "</color> <b>" + FlowUI.Time(j.timeLimitSec) + "</b>";

            if (openLine != null) openLine.SetActive(!locked);
            if (lockLine != null) lockLine.SetActive(locked);
            if (!locked)
            {
                for (int i = 0; cautionTags != null && i < cautionTags.Length; i++)
                {
                    bool on = i < cautions.Count;
                    if (cautionTags[i] != null) cautionTags[i].SetActive(on);
                    if (on && cautionTexts[i] != null) cautionTexts[i].text = cautions[i];
                }
                if (plainText != null)
                    plainText.text = j.kind == JobKind.Promo ? "<color=#ff9ed8>目標 " + PromoRules.Goal(j.viewerGoal, 1) + "人〜</color>"
                        : j.kind == JobKind.Petal ? "<color=#ff9ed8>目標 " + PromoRules.Goal(j.viewerGoal, 1).ToString("N0") + "枚〜</color>" : (j.cargoKg / 1000f).ToString("F1") + "t"
                        + (j.highway && j.realKm > 0f ? "　<color=#9fd8ff>" + j.realKm.ToString("F0") + "km</color>" : "");
                return;
            }

            JobGenerator.Lock l = JobGenerator.LockOf(j, s);
            Color c = l.need == 0 ? PlainColor : l.needIsTrust ? TrustColor : PopularityColor;
            if (lockIcon != null) lockIcon.color = c;
            if (needText != null)
            {
                needText.text = l.need == 0 ? "まだ受けられない" : l.NeedText + (l.more ? " ほか" : " で解禁");
                needText.color = c;
            }
            if (lockMeter != null) lockMeter.SetActive(l.need > 0);
            if (lockFill != null)
            {
                lockFill.color = c;
                lockFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((float)l.now / Mathf.Max(1, l.need)), 1f);
            }
            if (leftText != null)
            {
                leftText.gameObject.SetActive(l.need > 0);
                leftText.text = "あと <b><color=#ffffff>" + (l.need - l.now) + "</color></b>";
            }
        }

        public void SetPicked(bool on)
        {
            if (frame != null) frame.color = on ? frameOn : frameOff;
        }
    }
}
