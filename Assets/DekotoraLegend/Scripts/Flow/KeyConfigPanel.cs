using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif
using Text = UnityEngine.UI.Text;
using Button = UnityEngine.UI.Button;
using Selectable = UnityEngine.UI.Selectable;
using Navigation = UnityEngine.UI.Navigation;
using ScrollRect = UnityEngine.UI.ScrollRect;

namespace DekotoraLegend
{
    /// <summary>
    /// 操作の割り当て（キーコンフィグ）。設定画面（SettingsPanel）の「操作の割り当て」から開く。
    /// 行のボタンを選んで決定すると、次に押したキー（ゲームパッドのボタン）をその操作に割り当てる。
    /// ゲームパッドは 2 つのボタンをほぼ同時に押すと同時押しになる（L＋R でハザードなど）。
    /// Esc（パッドは 6 秒待つ）で取り消し。B・Esc で設定画面に戻る。
    /// 「ボタンの位置合わせ」では、右側の 4 つのボタンを 下・右・上・左 の順に押してもらい、機種による位置の違いを直す（PadPositions）。
    /// 画面は SettingsUiBuilder が設定画面のプレハブの中に作る。行は開くたびに InputBindings.Defs から並べる。
    /// </summary>
    public class KeyConfigPanel : MonoBehaviour
    {
        [SerializeField] RectTransform rows;
        [SerializeField] KeyBindRow rowTemplate;
        [SerializeField] ScrollRect scroll;
        [SerializeField] Text statusText;
        [SerializeField] Button padCheckButton;
        [SerializeField] Button resetButton;
        [SerializeField] Button backButton;
        [SerializeField] Selectable returnTo;

        const float CaptureTimeout = 6f;
        const float PadChordWait = 0.25f;

        readonly List<KeyBindRow> made = new List<KeyBindRow>();
        KeyBindRow capRow;
        bool capPad;
        float capStart;
        bool capArmed;          // 決定に使ったキー・ボタンを離した
        float padFirstAt = -1f;
        readonly List<string> padPressed = new List<string>();
        int capEndFrame = -1;
        string defaultStatus;

        /// <summary>開いているか（設定画面は、その間 Esc・B で閉じない）。</summary>
        public static bool IsOpen { get; private set; }
        /// <summary>キー・ボタンを待っているか。</summary>
        public static bool Capturing { get; private set; }
        /// <summary>閉じたフレーム（同じ B・Esc で設定画面まで閉じないように）。</summary>
        public static int ClosedFrame { get; private set; } = -1;

        public void Open()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            IsOpen = true;
            if (statusText != null && defaultStatus == null) defaultStatus = statusText.text;
            Build();
            List<Selectable> first = LinkNavigation();
            if (EventSystem.current != null && first.Count > 0) EventSystem.current.SetSelectedGameObject(first[0].gameObject);
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        public void Close()
        {
            EndCapture();
            gameObject.SetActive(false);
            IsOpen = false;
            ClosedFrame = Time.frameCount;
            if (EventSystem.current != null && returnTo != null && returnTo.gameObject.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(returnTo.gameObject);
        }

        public void ResetToDefaults()
        {
            EndCapture();
            InputBindings.ResetAll();
            foreach (KeyBindRow r in made) r.Refresh();
            Status("はじめの割り当てに戻した。");
        }

        void OnDisable()
        {
            IsOpen = false;
            if (Capturing) EndCapture();
        }

        void Build()
        {
            if (rowTemplate == null || rows == null) return;
            rowTemplate.gameObject.SetActive(false);
            if (made.Count == 0)
            {
                foreach (InputBindings.Def d in InputBindings.Defs)
                {
                    if (d.hidden) continue;
                    KeyBindRow r = Instantiate(rowTemplate, rows);
                    r.name = "Row_" + d.action;
                    r.gameObject.SetActive(true);
                    r.Setup(d.action, this);
                    made.Add(r);
                }
            }
            foreach (KeyBindRow r in made) r.Refresh();
        }

        /// <summary>この行の割り当てを待ち始める（行のボタンから呼ぶ）。</summary>
        public void BeginCapture(KeyBindRow row, bool pad)
        {
            if (Capturing) EndCapture();
            capRow = row;
            capPad = pad;
            capStart = Time.unscaledTime;
            capArmed = false;
            padFirstAt = -1f;
            padPressed.Clear();
            Capturing = true;
            row.ShowWaiting(pad);
            // 待っている間は、決定・移動で画面のボタンが動かないようにする
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = false;
            Status(pad ? "「" + InputBindings.DefOf(row.Action).name + "」にするボタンを押してください（2 つ同時に押すと同時押し。6 秒で取り消し）"
                       : "「" + InputBindings.DefOf(row.Action).name + "」にするキーを押してください（Esc で取り消し）");
        }

        void EndCapture()
        {
            if (!Capturing) return;
            Capturing = false;
            capEndFrame = Time.frameCount;
            if (capRow != null) capRow.Refresh();
            capRow = null;
            EndPadCheck();
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = true;
        }

        void Status(string s)
        {
            if (statusText != null) statusText.text = s;
        }

        void Update()
        {
            if (Capturing) { UpdateCapture(); return; }
            if (Time.frameCount == capEndFrame) return;
            if (GameInput.MenuBackPressed || KeyEscape()) { Close(); return; }
            KeepSelectedVisible();
        }

#if ENABLE_INPUT_SYSTEM
        static bool KeyEscape() { Keyboard k = Keyboard.current; return k != null && k.escapeKey.wasPressedThisFrame; }

        void UpdateCapture()
        {
            float now = Time.unscaledTime;
            if (checkStep >= 0) { UpdatePadCheck(now); return; }
            if (now - capStart > CaptureTimeout) { EndCapture(); Status("取り消した。"); return; }
            if (!capPad) CaptureKey(); else CapturePad(now);
        }

        // ---- ボタンの位置合わせ ----
        const float PadCheckTimeout = 10f;
        int checkStep = -1;             // 今たずねている位置（PadPositions.Order の番号。-1 はしていない）
        Gamepad checkPad;               // 位置を合わせるパッド（最初に押されたもの）
        readonly List<string> checkRaw = new List<string>();

        /// <summary>位置合わせを始める（画面のボタンから呼ぶ）。</summary>
        public void BeginPadCheck()
        {
            if (Capturing) EndCapture();
            if (Gamepad.all.Count == 0) { Status("ゲームパッドが見つからない。つないでから、もう一度選んでください。"); return; }
            Capturing = true;
            capArmed = false;
            checkStep = 0;
            checkPad = null;
            checkRaw.Clear();
            PadPositions.Suspended = true;
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = false;
            AskPad("");
        }

        void EndPadCheck()
        {
            if (checkStep < 0) return;
            checkStep = -1;
            checkPad = null;
            PadPositions.Suspended = false;
        }

        void AskPad(string head)
        {
            capStart = Time.unscaledTime;
            Status(head + "右側の 4 つのボタンのうち、いちばん<b>" + PadPositions.OrderNames[checkStep] + "</b>のボタンを押してください（"
                + (checkStep + 1) + "/" + PadPositions.Order.Length + "）\n書いてある文字ではなく、位置で選ぶ。Esc で取り消し。");
        }

        void UpdatePadCheck(float now)
        {
            if (KeyEscape() || now - capStart > PadCheckTimeout || (checkPad != null && !checkPad.added))
            {
                EndCapture();
                Status("位置合わせを取り消した。前のまま。");
                return;
            }
            bool held = false;
            Gamepad pad = null;
            string pressed = null;
            foreach (Gamepad g in Gamepad.all)
            {
                if (checkPad != null && g != checkPad) continue;
                foreach (string c in PadPositions.Order)
                {
                    ButtonControl b = InputBindings.PadButton(g, c);
                    if (b == null || !b.isPressed) continue;
                    held = true;
                    pad = g;
                    pressed = c;
                }
            }
            if (!capArmed) { capArmed = !held; return; }   // 前のボタンを離すまで待つ
            if (!held) return;
            capArmed = false;
            if (checkRaw.Contains(pressed)) { AskPad("そのボタンはもう押した。"); return; }
            checkPad = pad;
            checkRaw.Add(pressed);
            checkStep++;
            if (checkStep < PadPositions.Order.Length) { AskPad(""); return; }
            bool saved = PadPositions.Save(pad, checkRaw);
            string name = PadPositions.NameOf(pad);
            EndCapture();
            Status(saved ? "「" + name + "」のボタンの位置を合わせた。次につないだときも同じ位置になる。" : "位置合わせに失敗した。もう一度選んでください。");
        }

        void CaptureKey()
        {
            Keyboard k = Keyboard.current;
            if (k == null) return;
            if (!capArmed) { capArmed = !k.anyKey.isPressed; return; }   // 決定に使った Enter を離すまで待つ
            foreach (KeyControl c in k.allKeys)
            {
                if (c == null || !c.wasPressedThisFrame) continue;
                if (c.keyCode == Key.Escape && capRow.Action != BindAction.Pause) { EndCapture(); Status("取り消した。"); return; }
                BindAction a = capRow.Action;
                string moved = InputBindings.SetKey(a, c.keyCode.ToString());
                EndCapture();
                Assigned(a, false, moved);
                return;
            }
        }

        void CapturePad(float now)
        {
            if (KeyEscape()) { EndCapture(); Status("取り消した。"); return; }
            if (Gamepad.all.Count == 0) return;
            bool any = false;   // すべてのパッドをまとめて読む
            foreach (string c in InputBindings.PadControls)
                if (InputBindings.ControlHeld(c)) any = true;
            if (!capArmed) { capArmed = !any; return; }   // 決定に使った A を離すまで待つ
            foreach (string c in InputBindings.PadControls)
            {
                if (!InputBindings.ControlDown(c) || padPressed.Contains(c)) continue;
                if (padFirstAt < 0f) padFirstAt = now;
                if (padPressed.Count < 2) padPressed.Add(c);
            }
            if (padFirstAt < 0f) return;
            // 2 つ目を少し待つ（同時押し）。2 つそろうか、待ち時間が過ぎるか、全部離したら決める
            if (padPressed.Count < 2 && now - padFirstAt < PadChordWait && any) return;
            BindAction a = capRow.Action;
            string moved = InputBindings.SetPad(a, padPressed.ToArray());
            EndCapture();
            Assigned(a, true, moved);
        }
#else
        static bool KeyEscape() { return Input.GetKeyDown(KeyCode.Escape); }
        void UpdateCapture() { EndCapture(); }
        public void BeginPadCheck() { }
        void EndPadCheck() { }
#endif

        void Assigned(BindAction a, bool pad, string moved)
        {
            foreach (KeyBindRow r in made) r.Refresh();
            string s = "「" + InputBindings.DefOf(a).name + "」を " + InputBindings.Describe(a, pad) + " にした。";
            if (moved != null) s += "（同じ割り当てだった「" + moved + "」からは外した）";
            Status(s);
        }

        /// <summary>行のボタンの上下左右の移動を、この画面の中だけで回るようにする。戻り値は最初に選ぶもの。</summary>
        List<Selectable> LinkNavigation()
        {
            List<Selectable[]> grid = new List<Selectable[]>();
            foreach (KeyBindRow r in made) grid.Add(new Selectable[] { r.KeyButton, r.PadButton });
            if (padCheckButton != null) grid.Add(new Selectable[] { padCheckButton, null });
            if (resetButton != null || backButton != null) grid.Add(new Selectable[] { resetButton, backButton });
            System.Func<int, int, Selectable> at = (row, col) =>
            {
                Selectable[] g = grid[row];
                Selectable s = g[col];
                if (s != null && s.interactable) return s;
                s = g[1 - col];
                return s != null && s.interactable ? s : null;
            };
            System.Func<int, int, int, Selectable> step = (row, col, d) =>
            {
                for (int k = 1; k <= grid.Count; k++)
                {
                    Selectable s = at((row + d * k + grid.Count * k) % grid.Count, col);
                    if (s != null) return s;
                }
                return null;
            };
            List<Selectable> order = new List<Selectable>();
            for (int i = 0; i < grid.Count; i++)
                for (int c = 0; c < 2; c++)
                {
                    Selectable s = grid[i][c];
                    if (s == null) continue;
                    Navigation n = new Navigation { mode = Navigation.Mode.Explicit };
                    n.selectOnUp = step(i, c, -1);
                    n.selectOnDown = step(i, c, 1);
                    Selectable other = grid[i][1 - c];
                    if (other != null && other.interactable) { if (c == 0) n.selectOnRight = other; else n.selectOnLeft = other; }
                    s.navigation = n;
                    if (s.interactable) order.Add(s);
                }
            return order;
        }

        /// <summary>選んでいる行がスクロールの外に出たら、見える所までずらす。</summary>
        void KeepSelectedVisible()
        {
            if (scroll == null || scroll.content == null || scroll.viewport == null || EventSystem.current == null) return;
            GameObject sel = EventSystem.current.currentSelectedGameObject;
            if (sel == null || !sel.transform.IsChildOf(scroll.content)) return;
            RectTransform rt = sel.transform as RectTransform;
            RectTransform vp = scroll.viewport;
            Vector3[] c = new Vector3[4];
            rt.GetWorldCorners(c);
            Vector3 top = vp.InverseTransformPoint(c[1]), bottom = vp.InverseTransformPoint(c[0]);
            Rect r = vp.rect;
            float shift = 0f;
            if (top.y > r.yMax) shift = top.y - r.yMax + 8f;
            else if (bottom.y < r.yMin) shift = bottom.y - r.yMin - 8f;
            if (Mathf.Abs(shift) < 0.5f) return;
            Vector2 p = scroll.content.anchoredPosition;
            p.y -= shift;
            float max = Mathf.Max(0f, scroll.content.rect.height - r.height);
            p.y = Mathf.Clamp(p.y, 0f, max);
            scroll.content.anchoredPosition = p;
        }
    }
}
