using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace DekotoraLegend
{
    /// <summary>
    /// 走行中の操作（キーコンフィグで変えられるもの）。足すときは、ここと InputBindings の Defs に 1 行ずつ足し、
    /// GameInput で読む。設定画面の「操作の割り当て」には Defs の順に並ぶ（hidden のものは出さない）。
    /// </summary>
    public enum BindAction
    {
        Accel, Brake, SteerLeft, SteerRight, Camera, LookLeft, LookRight,
        BlinkerLeft, BlinkerRight, Hazard, Horn, MusicPrev, MusicNext, LightPattern,
        Photo, Pause, RadioYes, RadioNo, GiveUp, Handbrake, Mirror, Auto,
    }

    /// <summary>
    /// 操作の割り当て（キーボードとゲームパッド）。プレイヤーが設定画面で変えられ、PlayerPrefs に覚える。
    ///
    /// ゲームパッドのボタンは「位置」で持つ（Input System の名前：buttonSouth など）。
    /// Nintendo Switch Pro コントローラーでは 下 = B、右 = A、左 = Y、上 = X。画面には Pro コントローラーの名前で出す。
    ///
    /// 同時押し（L＋R でハザードなど）：2 つのボタンを 0.12 秒以内に押すと同時押しの操作になる。
    /// 同時押しに使うボタンだけを割り当てた操作（L：左ウインカーなど）は、押してから 0.12 秒待つか、その前に離したときに効く
    /// （待たないと、同時押しのつもりでもウインカーが先に出てしまうため）。
    /// </summary>
    public static class InputBindings
    {
        /// <summary>同時押しとみなす時間（秒）。</summary>
        public const float ChordWindow = 0.12f;

        public struct Def
        {
            public BindAction action;
            public string name;         // 設定画面に出す名前
            public string[] keys;       // キーボードのはじめの割り当て（Input System の Key の名前。どれかを押せばよい）
            public string[] pad;        // ゲームパッドのはじめの割り当て（2 つなら同時押し）
            public bool padAllowed;     // ゲームパッドに割り当てられるか（スティックで操作するものなどは false）
            public bool keyAllowed;     // キーボードに割り当てられるか
            public bool hidden;         // 設定画面に出さない（デバッグ用）
        }

        static Def D(BindAction a, string name, string[] keys, string[] pad, bool padAllowed = true, bool keyAllowed = true, bool hidden = false)
        {
            return new Def { action = a, name = name, keys = keys ?? new string[0], pad = pad ?? new string[0], padAllowed = padAllowed, keyAllowed = keyAllowed, hidden = hidden };
        }

        static string[] K(params string[] k) { return k; }

        /// <summary>はじめの割り当て（Pro コントローラーの名前で：B アクセル、Y ブレーキ・バック、X 視点、L/R ウインカー、L＋R ハザード…）。</summary>
        public static readonly Def[] Defs =
        {
            D(BindAction.Accel,        "アクセル",             K("W", "UpArrow"),       K("buttonSouth")),
            D(BindAction.Brake,        "ブレーキ・バック",     K("S", "DownArrow"),     K("buttonWest")),
            D(BindAction.SteerLeft,    "ハンドル 左",          K("A", "LeftArrow"),     null, padAllowed: false),
            D(BindAction.SteerRight,   "ハンドル 右",          K("D", "RightArrow"),    null, padAllowed: false),
            D(BindAction.Camera,       "視点の切り替え",       K("C"),                  K("buttonNorth")),
            D(BindAction.LookLeft,     "左を見る",             K("Q"),                  null, padAllowed: false),
            D(BindAction.LookRight,    "右を見る",             K("E"),                  null, padAllowed: false),
            D(BindAction.BlinkerLeft,  "左ウインカー",         K("Z"),                  K("leftShoulder")),
            D(BindAction.BlinkerRight, "右ウインカー",         K("X"),                  K("rightShoulder")),
            D(BindAction.Hazard,       "ハザード",             K("B"),                  K("leftShoulder", "rightShoulder")),
            D(BindAction.Horn,         "ホーン",               K("H"),                  K("rightStickPress")),
            D(BindAction.MusicPrev,    "カセット 前の曲",      null,                    K("dpad/left")),
            D(BindAction.MusicNext,    "カセット 次の曲",      K("M"),                  K("dpad/right")),
            D(BindAction.LightPattern, "電飾の光り方",         K("L"),                  K("dpad/down")),
            D(BindAction.Photo,        "撮影モード",           K("F"),                  K("select")),
            D(BindAction.Pause,        "一時停止",             K("Escape"),             K("start")),
            // 無線は本編では使わない（動作確認用の SampleScene だけ）ので、設定画面には出さない
            D(BindAction.RadioYes,     "無線に答える（受ける）", K("Y"),                K("buttonEast"), hidden: true),
            D(BindAction.RadioNo,      "無線に答える（断る）", K("N"),                  K("dpad/up"), hidden: true),
            D(BindAction.GiveUp,       "配送を断念",           K("Backspace"),          null, padAllowed: false),
            D(BindAction.Handbrake,    "サイドブレーキ",       K("Space"),              null),
            D(BindAction.Mirror,       "サイドミラー",         K("V"),                  null),
            D(BindAction.Auto,         "自動運転（テスト用）", K("P"),                  null, padAllowed: false, hidden: true),
        };

        public static Def DefOf(BindAction a) { return Defs[(int)a]; }

        // ---- 今の割り当て ----
        static string[][] keys, pads;
        public static event Action Changed;

        const string Prefix = "DekotoraLegend.Bind.";

        static void Load()
        {
            if (keys != null) return;
            int n = Defs.Length;
            keys = new string[n][];
            pads = new string[n][];
            for (int i = 0; i < n; i++)
            {
                keys[i] = Split(Prefix + Defs[i].action + ".Key", Defs[i].keys);
                pads[i] = Split(Prefix + Defs[i].action + ".Pad", Defs[i].pad);
                if (!Defs[i].keyAllowed) keys[i] = new string[0];
                if (!Defs[i].padAllowed) pads[i] = new string[0];
            }
        }

        /// <summary>覚えている割り当て（覚えていなければはじめの割り当て）。
        /// 注意：PlayerPrefs.GetString の既定値に null を渡しても "" が返るので、HasKey で調べる（"" は「割り当て無し」の意味）。</summary>
        static string[] Split(string pref, string[] fallback)
        {
            if (!PlayerPrefs.HasKey(pref)) return (string[])fallback.Clone();
            string saved = PlayerPrefs.GetString(pref, "");
            return saved.Length == 0 ? new string[0] : saved.Split(',');
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init() { keys = null; pads = null; }

        public static string[] Keys(BindAction a) { Load(); return keys[(int)a]; }
        public static string[] Pad(BindAction a) { Load(); return pads[(int)a]; }

        static void Store(int i)
        {
            PlayerPrefs.SetString(Prefix + Defs[i].action + ".Key", string.Join(",", keys[i]));
            PlayerPrefs.SetString(Prefix + Defs[i].action + ".Pad", string.Join(",", pads[i]));
        }

        static bool Same(string[] a, string[] b)
        {
            if (a.Length != b.Length) return false;
            List<string> x = new List<string>(a), y = new List<string>(b);
            x.Sort(); y.Sort();
            for (int i = 0; i < x.Count; i++) if (x[i] != y[i]) return false;
            return true;
        }

        /// <summary>キーボードの割り当てを変える。同じキーを使っていたほかの操作からは外す。外した操作の名前を返す（無ければ null）。</summary>
        public static string SetKey(BindAction a, string key)
        {
            Load();
            string moved = null;
            for (int i = 0; i < Defs.Length; i++)
            {
                if (i == (int)a || Array.IndexOf(keys[i], key) < 0) continue;
                List<string> l = new List<string>(keys[i]);
                l.Remove(key);
                keys[i] = l.ToArray();
                Store(i);
                if (!Defs[i].hidden) moved = Defs[i].name;
            }
            keys[(int)a] = new[] { key };
            Store((int)a);
            PlayerPrefs.Save();
            Fire();
            return moved;
        }

        /// <summary>ゲームパッドの割り当てを変える（2 つなら同時押し）。まったく同じ割り当てのほかの操作からは外す。</summary>
        public static string SetPad(BindAction a, string[] controls)
        {
            Load();
            string moved = null;
            for (int i = 0; i < Defs.Length; i++)
            {
                if (i == (int)a || pads[i].Length == 0 || !Same(pads[i], controls)) continue;
                pads[i] = new string[0];
                Store(i);
                if (!Defs[i].hidden) moved = Defs[i].name;
            }
            pads[(int)a] = (string[])controls.Clone();
            Store((int)a);
            PlayerPrefs.Save();
            Fire();
            return moved;
        }

        /// <summary>割り当てを外す。</summary>
        public static void Clear(BindAction a, bool pad)
        {
            Load();
            if (pad) pads[(int)a] = new string[0]; else keys[(int)a] = new string[0];
            Store((int)a);
            PlayerPrefs.Save();
            Fire();
        }

        /// <summary>すべて、はじめの割り当てに戻す。</summary>
        public static void ResetAll()
        {
            for (int i = 0; i < Defs.Length; i++)
            {
                PlayerPrefs.DeleteKey(Prefix + Defs[i].action + ".Key");
                PlayerPrefs.DeleteKey(Prefix + Defs[i].action + ".Pad");
            }
            PlayerPrefs.Save();
            keys = null; pads = null;
            Fire();
        }

        static void Fire() { if (Changed != null) Changed(); }

        // =====================================================================
        // 画面に出す名前
        // =====================================================================
        /// <summary>ゲームパッドのボタンの名前（Pro コントローラーの呼び方）。</summary>
        public static string PadName(string control)
        {
            switch (control)
            {
                case "buttonSouth": return "B";
                case "buttonEast": return "A";
                case "buttonWest": return "Y";
                case "buttonNorth": return "X";
                case "leftShoulder": return "L";
                case "rightShoulder": return "R";
                case "leftTrigger": return "ZL";
                case "rightTrigger": return "ZR";
                case "leftStickPress": return "Lスティック押し込み";
                case "rightStickPress": return "Rスティック押し込み";
                case "start": return "＋";
                case "select": return "−";
                case "dpad/up": return "十字↑";
                case "dpad/down": return "十字↓";
                case "dpad/left": return "十字←";
                case "dpad/right": return "十字→";
            }
            return control;
        }

        /// <summary>キーの名前（短く）。</summary>
        public static string KeyName(string key)
        {
            switch (key)
            {
                case "UpArrow": return "↑";
                case "DownArrow": return "↓";
                case "LeftArrow": return "←";
                case "RightArrow": return "→";
                case "Escape": return "Esc";
                case "Enter": return "Enter";
                case "LeftShift": return "左Shift";
                case "RightShift": return "右Shift";
                case "LeftCtrl": return "左Ctrl";
                case "RightCtrl": return "右Ctrl";
                case "LeftAlt": return "左Alt";
                case "RightAlt": return "右Alt";
            }
            if (key.StartsWith("Digit")) return key.Substring(5);
            if (key.StartsWith("Numpad")) return "テンキー" + key.Substring(6);
            return key;
        }

        /// <summary>今の割り当ての文字（「B」「L・R 同時押し」「W / ↑」。無ければ「―」）。</summary>
        public static string Describe(BindAction a, bool pad)
        {
            Load();
            string[] b = pad ? pads[(int)a] : keys[(int)a];
            if (b.Length == 0) return "―";
            List<string> names = new List<string>();
            foreach (string s in b) names.Add(pad ? PadName(s) : KeyName(s));
            if (pad) return names.Count >= 2 ? string.Join("・", names.ToArray()) + " 同時押し" : names[0];
            return string.Join(" / ", names.ToArray());
        }

        /// <summary>操作説明の 1 項目（「B：アクセル」）。割り当てが無ければ空。</summary>
        public static string Help(BindAction a, bool pad, string label = null)
        {
            string d = Describe(a, pad);
            return d == "―" ? "" : d + "：" + (label ?? DefOf(a).name);
        }

        /// <summary>2 つの操作をまとめた説明（「L/R：左右ウインカー」）。</summary>
        public static string Help2(BindAction a, BindAction b, bool pad, string label)
        {
            string x = Describe(a, pad), y = Describe(b, pad);
            if (x == "―" && y == "―") return "";
            return x + "/" + y + "：" + label;
        }

        /// <summary>説明の項目を「　」でつなぐ（空の項目は飛ばす）。</summary>
        public static string Join(params string[] items)
        {
            List<string> l = new List<string>();
            foreach (string s in items) if (!string.IsNullOrEmpty(s)) l.Add(s);
            return string.Join("　", l.ToArray());
        }

#if ENABLE_INPUT_SYSTEM
        // =====================================================================
        // 押されたかどうか（1 フレームに 1 回まとめて調べる）
        // =====================================================================
        /// <summary>割り当てに使えるゲームパッドのボタン。</summary>
        public static readonly string[] PadControls =
        {
            "buttonSouth", "buttonEast", "buttonWest", "buttonNorth", "leftShoulder", "rightShoulder", "leftTrigger", "rightTrigger",
            "leftStickPress", "rightStickPress", "start", "select", "dpad/up", "dpad/down", "dpad/left", "dpad/right",
        };

        static int frame = -1;
        static bool[] padDown, padHeld;
        static bool[] chordOn;
        static readonly Dictionary<string, float> pressedAt = new Dictionary<string, float>();
        static readonly HashSet<string> fired = new HashSet<string>();      // 同時押しを待っていた単独の操作が、もう効いた
        static readonly HashSet<string> consumed = new HashSet<string>();   // 同時押しに使われた（離すまで単独の操作にしない）

        public static ButtonControl PadButton(Gamepad g, string control)
        {
            return g != null ? g.TryGetChildControl<ButtonControl>(control) : null;
        }

        /// <summary>
        /// つながっているすべてのゲームパッドをまとめた、ボタン 1 つの状態（押している・押した・離した）。
        /// Gamepad.current だけを見ると、1 台のパッドが 2 台の機器に見えるとき（Switch の Pro コントローラーを
        /// Steam などと一緒に使うとき）、それぞれが別のフレームで「押した」を出し、1 回押しただけで 2 回効いていた
        /// （視点の切り替えが一瞬で元に戻る）。どれかのパッドで押していれば「押している」とし、押した・離したは
        /// そのまとめた状態の変わり目から作る。パッドが 2 台以上に見えるときだけ、離してすぐ（Debounce 秒以内）の「押した」を
        /// 同じ押下の重なりとして捨てる（「押している」は捨てない。捨てるとアクセルが途切れる）。
        ///
        /// ボタンの変化は入力が届くたびに集めておく（Collect）。フレームごとに今の状態を見るだけだと、
        /// 処理が重いときに、フレームの間に押して離したボタンを読み落とす。
        /// </summary>
        struct PadState { public bool held, down, up; }
        const float Debounce = 0.08f;
        static readonly Dictionary<string, bool> prevHeld = new Dictionary<string, bool>();
        static readonly Dictionary<string, float> releasedAt = new Dictionary<string, float>();
        static readonly Dictionary<string, PadState> padState = new Dictionary<string, PadState>();
        static bool anyPad;
        static int padCount;
        static readonly HashSet<string> tapped = new HashSet<string>();   // 前に読んでから、一度でも押されたボタン

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Listen()
        {
            tapped.Clear(); prevHeld.Clear(); releasedAt.Clear(); padState.Clear(); pressedAt.Clear(); fired.Clear(); consumed.Clear();
            frame = -1;
            padCount = 0;
            InputSystem.onAfterUpdate -= Collect;
            InputSystem.onAfterUpdate += Collect;
        }

        /// <summary>入力が届くたびに：押されたボタンを、次に読むまで覚えておく。</summary>
        static void Collect()
        {
            if (!Application.isPlaying) return;
            // 描画の直前などの更新では数えない（同じ押下を 2 回数えないように）
            UnityEngine.InputSystem.LowLevel.InputUpdateType t = UnityEngine.InputSystem.LowLevel.InputState.currentUpdateType;
            if (t != UnityEngine.InputSystem.LowLevel.InputUpdateType.Dynamic && t != UnityEngine.InputSystem.LowLevel.InputUpdateType.Fixed) return;
            foreach (Gamepad g in Gamepad.all)
                foreach (string c in PadControls)
                {
                    ButtonControl b = PadButton(g, c);
                    if (b != null && b.wasPressedThisFrame) tapped.Add(c);
                }
        }

        static void ReadPads(float now)
        {
            anyPad = Gamepad.all.Count > 0;
            if (Gamepad.all.Count != padCount)
            {
                padCount = Gamepad.all.Count;
                List<string> names = new List<string>();
                foreach (Gamepad g in Gamepad.all) names.Add(g.displayName + "（" + g.layout + "）");
                Debug.Log("[パッド] " + padCount + " 台：" + string.Join("、", names.ToArray()));
            }
            foreach (string c in PadControls)
            {
                bool held = false, exists = false;
                foreach (Gamepad g in Gamepad.all)
                {
                    ButtonControl b = PadButton(g, c);
                    if (b == null) continue;
                    exists = true;
                    if (b.isPressed) { held = true; break; }
                }
                bool was;
                prevHeld.TryGetValue(c, out was);
                PadState s = new PadState { held = held };
                bool tap = tapped.Contains(c);
                float r;
                bool echo = Gamepad.all.Count > 1 && releasedAt.TryGetValue(c, out r) && now - r < Debounce;   // 2 台目から遅れて届いた、同じ押下
                if (held && !was) s.down = !echo;
                else if (!held && was) { s.up = true; releasedAt[c] = now; }
                else if (held && was && tap && Gamepad.all.Count == 1) s.down = true;                          // 読む前に離して、また押した
                else if (!held && tap && !echo) { s.down = true; s.up = true; releasedAt[c] = now; }           // 読む前に押して離した
                prevHeld[c] = held;
                if (exists) padState[c] = s; else padState.Remove(c);
            }
            tapped.Clear();
        }

        static bool Has(string c, out PadState s) { return padState.TryGetValue(c, out s); }

        /// <summary>すべてのパッドをまとめて、このボタン（"buttonEast"・"dpad/up" など）をこのフレームで押したか。</summary>
        public static bool ControlDown(string c) { Tick(); PadState s; return Has(c, out s) && s.down; }
        /// <summary>すべてのパッドをまとめて、このボタンを押しているか。</summary>
        public static bool ControlHeld(string c) { Tick(); PadState s; return Has(c, out s) && s.held; }
        /// <summary>PadControls にあるボタンか（まとめた状態で読めるか）。</summary>
        public static bool Tracked(string c) { return Array.IndexOf(PadControls, c) >= 0; }

        static void Tick()
        {
            if (frame == Time.frameCount && padDown != null) return;
            frame = Time.frameCount;
            Load();
            int n = Defs.Length;
            if (padDown == null || padDown.Length != n) { padDown = new bool[n]; padHeld = new bool[n]; chordOn = new bool[n]; }
            Array.Clear(padDown, 0, n);
            Array.Clear(padHeld, 0, n);
            float now = Time.unscaledTime;
            ReadPads(now);
            if (!anyPad) return;

            // 同時押しに使われているボタン
            HashSet<string> chordCtl = new HashSet<string>();
            for (int i = 0; i < n; i++) if (pads[i].Length >= 2) foreach (string c in pads[i]) chordCtl.Add(c);

            foreach (string c in PadControls)
            {
                PadState b;
                if (!Has(c, out b)) continue;
                if (b.down) { pressedAt[c] = now; fired.Remove(c); }
                if (!b.held && !b.up) consumed.Remove(c);
            }

            // 同時押し：全部押されていて、押した時刻の差が ChordWindow 以内
            for (int i = 0; i < n; i++)
            {
                string[] p = pads[i];
                if (p.Length < 2) continue;
                bool all = true;
                float first = float.MaxValue, last = float.MinValue;
                foreach (string c in p)
                {
                    PadState b;
                    if (!Has(c, out b) || !b.held) { all = false; break; }
                    float t;
                    if (!pressedAt.TryGetValue(c, out t)) t = -999f;
                    first = Mathf.Min(first, t); last = Mathf.Max(last, t);
                }
                if (!all) { chordOn[i] = false; continue; }
                if (!chordOn[i] && last - first <= ChordWindow)
                {
                    bool fresh = false;
                    foreach (string c in p) if (!fired.Contains(c) && !consumed.Contains(c)) fresh = true;
                    if (fresh)
                    {
                        chordOn[i] = true;
                        padDown[i] = true;
                        foreach (string c in p) consumed.Add(c);
                    }
                }
                padHeld[i] = chordOn[i];
            }

            // 単独のボタン
            for (int i = 0; i < n; i++)
            {
                string[] p = pads[i];
                if (p.Length != 1) continue;
                string c = p[0];
                PadState b;
                if (!Has(c, out b)) continue;
                if (!chordCtl.Contains(c)) { padDown[i] = b.down; padHeld[i] = b.held; continue; }
                // 同時押しにも使うボタン：同時押しでないと分かってから効かせる
                if (consumed.Contains(c)) continue;
                if (b.held)
                {
                    float t;
                    if (!pressedAt.TryGetValue(c, out t)) t = now;
                    if (!fired.Contains(c) && now - t >= ChordWindow) { fired.Add(c); padDown[i] = true; }
                    padHeld[i] = fired.Contains(c);
                }
                else if (b.up && !fired.Contains(c))
                {
                    fired.Add(c);
                    padDown[i] = true;   // 待っている間に離した（短く押した）
                }
            }
        }

        public static bool PadDown(BindAction a) { Tick(); return padDown[(int)a]; }
        public static bool PadHeld(BindAction a) { Tick(); return padHeld[(int)a]; }

        public static bool KeyDown(BindAction a)
        {
            Keyboard k = Keyboard.current;
            if (k == null) return false;
            foreach (string s in Keys(a)) { Key key; if (Enum.TryParse(s, out key) && key != Key.None && k[key].wasPressedThisFrame) return true; }
            return false;
        }

        public static bool KeyHeld(BindAction a)
        {
            Keyboard k = Keyboard.current;
            if (k == null) return false;
            foreach (string s in Keys(a)) { Key key; if (Enum.TryParse(s, out key) && key != Key.None && k[key].isPressed) return true; }
            return false;
        }
#else
        public static bool PadDown(BindAction a) { return false; }
        public static bool PadHeld(BindAction a) { return false; }
        public static bool KeyDown(BindAction a)
        {
            foreach (string s in Keys(a)) { KeyCode k; if (Enum.TryParse(Legacy(s), out k) && Input.GetKeyDown(k)) return true; }
            return false;
        }
        public static bool KeyHeld(BindAction a)
        {
            foreach (string s in Keys(a)) { KeyCode k; if (Enum.TryParse(Legacy(s), out k) && Input.GetKey(k)) return true; }
            return false;
        }
        static string Legacy(string s)
        {
            switch (s) { case "Enter": return "Return"; case "Digit1": return "Alpha1"; }
            return s;
        }
#endif
    }
}
