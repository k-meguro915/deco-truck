using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 案件選択の左の一覧の1行（プレハブ JobRow。B案：一覧と詳細）。件名と報酬と、短い条件の1行だけを出す。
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
            SetPicked(false);
        }

        public void SetPicked(bool on)
        {
            if (frame != null) frame.color = on ? frameOn : frameOff;
        }
    }
}
