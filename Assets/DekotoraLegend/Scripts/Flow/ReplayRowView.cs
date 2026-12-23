using System;
using UnityEngine;
using Text = UnityEngine.UI.Text;
using Button = UnityEngine.UI.Button;

namespace DekotoraLegend
{
    /// <summary>
    /// リプレイの一覧の 1 行（日時・依頼・結果・長さ・天気と時間帯、「見る」「消す」）。
    /// 「消す」は 1 回目で「本当に消す？」に変わり、2 回目で消す。
    /// </summary>
    public class ReplayRowView : MonoBehaviour
    {
        [SerializeField] Text label;
        [SerializeField] Button watchButton;
        [SerializeField] Button deleteButton;

        ReplayFile.Entry entry;
        Action<ReplayFile.Entry> onWatch, onDelete;
        bool confirming;

        public GameObject FirstButton { get { return watchButton != null ? watchButton.gameObject : null; } }
        public Button WatchButton { get { return watchButton; } }
        public Button DeleteButton { get { return deleteButton; } }

        public void Show(ReplayFile.Entry e, Action<ReplayFile.Entry> watch, Action<ReplayFile.Entry> delete)
        {
            entry = e;
            onWatch = watch;
            onDelete = delete;
            confirming = false;
            ReplayHeader h = e.header;
            string result = h.delivered ? "<color=#66ff99>" + Short(h.resultTitle, "納品") + "</color>" : "<color=#ff6655>" + Short(h.resultTitle, "失敗") + "</color>";
            string when = string.IsNullOrEmpty(h.savedAt) ? e.written.ToString("yyyy/MM/dd HH:mm") : h.savedAt;
            string time = TimeOfDay.Names[Mathf.Clamp(h.timeOfDay, 0, TimeOfDay.Names.Length - 1)];
            string sub = when + "　" + Weather.NameOf((WeatherKind)h.weather) + "・" + time + "　" + FlowUI.Time(h.duration)
                + "　" + (e.bytes / 1024) + "KB";
            if (e.OtherVersion) sub += "　<color=#ffd24a>（別の版のゲームで記録。走りがずれることがある）</color>";
            label.text = "<b>" + h.JobName + "</b>　" + result + "\n<size=20><color=#b8bcc8>" + sub + "</color></size>";
            SetDeleteLabel("消す");

            watchButton.onClick.RemoveAllListeners();
            watchButton.onClick.AddListener(() => { if (onWatch != null) onWatch(entry); });
            deleteButton.onClick.RemoveAllListeners();
            deleteButton.onClick.AddListener(PressDelete);
        }

        void PressDelete()
        {
            if (!confirming)
            {
                confirming = true;
                SetDeleteLabel("本当に消す？");
                return;
            }
            if (onDelete != null) onDelete(entry);
        }

        void SetDeleteLabel(string s)
        {
            Text t = deleteButton != null ? deleteButton.GetComponentInChildren<Text>() : null;
            if (t != null) t.text = s;
        }

        static string Short(string title, string fallback)
        {
            return string.IsNullOrEmpty(title) ? fallback : title;
        }
    }
}
