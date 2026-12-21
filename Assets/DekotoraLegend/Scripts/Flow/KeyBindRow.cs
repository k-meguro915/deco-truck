using UnityEngine;
using Text = UnityEngine.UI.Text;
using Button = UnityEngine.UI.Button;

namespace DekotoraLegend
{
    /// <summary>
    /// 操作の割り当て（キーコンフィグ）の 1 行：操作の名前・キーボードの割り当て・ゲームパッドの割り当て。
    /// 行は KeyConfigPanel が、ひな形（RowTemplate）を複製して InputBindings.Defs の順に作る。
    /// </summary>
    public class KeyBindRow : MonoBehaviour
    {
        [SerializeField] Text label;
        [SerializeField] Button keyButton;
        [SerializeField] Button padButton;

        public BindAction Action { get; private set; }
        public Button KeyButton { get { return keyButton; } }
        public Button PadButton { get { return padButton; } }

        public void Setup(BindAction a, KeyConfigPanel panel)
        {
            Action = a;
            InputBindings.Def d = InputBindings.DefOf(a);
            if (label != null) label.text = d.name;
            keyButton.onClick.RemoveAllListeners();
            padButton.onClick.RemoveAllListeners();
            keyButton.onClick.AddListener(() => panel.BeginCapture(this, false));
            padButton.onClick.AddListener(() => panel.BeginCapture(this, true));
            keyButton.interactable = d.keyAllowed;
            padButton.interactable = d.padAllowed;
            Refresh();
        }

        /// <summary>今の割り当てを出す。</summary>
        public void Refresh()
        {
            InputBindings.Def d = InputBindings.DefOf(Action);
            SetText(keyButton, d.keyAllowed ? InputBindings.Describe(Action, false) : "―");
            SetText(padButton, d.padAllowed ? InputBindings.Describe(Action, true) : Fixed(Action));
        }

        /// <summary>割り当てを待っている間の文字。</summary>
        public void ShowWaiting(bool pad)
        {
            SetText(pad ? padButton : keyButton, pad ? "ボタンを押す…" : "キーを押す…");
        }

        /// <summary>ゲームパッドで変えられない操作の説明。</summary>
        static string Fixed(BindAction a)
        {
            switch (a)
            {
                case BindAction.SteerLeft:
                case BindAction.SteerRight: return "左スティック";
                case BindAction.LookLeft:
                case BindAction.LookRight: return "右スティック";
                case BindAction.GiveUp: return "一時停止メニューから";
            }
            return "―";
        }

        static void SetText(Button b, string s)
        {
            if (b == null) return;
            Text t = b.GetComponentInChildren<Text>(true);
            if (t != null) t.text = s;
        }
    }
}
