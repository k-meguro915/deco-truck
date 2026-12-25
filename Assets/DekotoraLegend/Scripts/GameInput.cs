using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DekotoraLegend
{
    /// <summary>
    /// キーボード・マウス・ゲームパッド（Switch Pro コントローラーなど）の入力をまとめる。
    /// 新Input System / 旧Input Manager のどちらが有効でも動くようにしている。
    /// </summary>
    public static class GameInput
    {
#if ENABLE_INPUT_SYSTEM
        static bool Held(Key key)
        {
            Keyboard k = Keyboard.current;
            return k != null && k[key].isPressed;
        }

        static bool Down(Key key)
        {
            Keyboard k = Keyboard.current;
            return k != null && k[key].wasPressedThisFrame;
        }

        // ---- ゲームパッド（Nintendo Switch Pro コントローラーなど）----
        // ボタンは「位置」で読む。プロコンでは 下 = B、右 = A、左 = Y、上 = X。
        static Gamepad Pad { get { return Gamepad.current; } }
        public static bool PadConnected { get { return Pad != null; } }
        /// <summary>メニュー表示中は十字キーなどを運転の操作に使わない（GameManager が切り替える）。</summary>
        public static bool MenuMode;

        // パッドのボタンは、つながっているすべてのパッドをまとめた状態で読む（InputBindings.ControlDown）。
        // 1 台のパッドが 2 台の機器に見えるとき、1 回押しただけで 2 回効かないように。
        static bool PadHeld(System.Func<Gamepad, UnityEngine.InputSystem.Controls.ButtonControl> b)
        {
            Gamepad g = Pad;
            if (g == null) return false;
            string c = ControlName(b(g));
            return InputBindings.Tracked(c) ? InputBindings.ControlHeld(c) : b(g).isPressed;
        }

        static bool PadDown(System.Func<Gamepad, UnityEngine.InputSystem.Controls.ButtonControl> b)
        {
            Gamepad g = Pad;
            if (g == null) return false;
            string c = ControlName(b(g));
            return InputBindings.Tracked(c) ? InputBindings.ControlDown(c) : b(g).wasPressedThisFrame;
        }

        /// <summary>パッドの中でのボタンの名前（"/SwitchProControllerHID/dpad/up" → "dpad/up"）。</summary>
        static string ControlName(InputControl c)
        {
            string p = c.path;
            int i = p.IndexOf('/', 1);
            return i >= 0 ? p.Substring(i + 1) : p;
        }

        static bool DriveDown(System.Func<Gamepad, UnityEngine.InputSystem.Controls.ButtonControl> b) { return !MenuMode && PadDown(b); }

        static float Dead(float v, float dz = 0.12f)
        {
            float a = Mathf.Abs(v);
            return a < dz ? 0f : Mathf.Sign(v) * (a - dz) / (1f - dz);
        }

        // スティックと ZL/ZR も、つながっているすべてのパッドから、いちばん大きく倒している（押している）ものを読む。
        // Gamepad.current は「最後に信号が来たパッド」なので、2 台に見えるときに触っていない方へ切り替わり、
        // 倒しているのにハンドルが 0 になる瞬間があった。
        static Vector2 Stick(bool left)
        {
            Vector2 best = Vector2.zero;
            foreach (Gamepad g in Gamepad.all)
            {
                Vector2 v = left ? g.leftStick.ReadValue() : g.rightStick.ReadValue();
                if (v.sqrMagnitude > best.sqrMagnitude) best = v;
            }
            return best;
        }

        /// <summary>ZR（プラス）と ZL（マイナス）。</summary>
        static float TriggerAxis
        {
            get
            {
                float l = 0f, r = 0f;
                foreach (Gamepad g in Gamepad.all)
                {
                    l = Mathf.Max(l, g.leftTrigger.ReadValue());
                    r = Mathf.Max(r, g.rightTrigger.ReadValue());
                }
                return r - l;
            }
        }

        public static Vector2 LeftStick { get { return Stick(true); } }
        public static Vector2 RightStick { get { return Stick(false); } }

        // ---- 走行中の操作（キーコンフィグで変えられる。割り当ては InputBindings）----
        /// <summary>キーボードかゲームパッドで押した瞬間。ゲームパッドはメニュー表示中は効かない。</summary>
        static bool BindDown(BindAction a) { return InputBindings.KeyDown(a) || (!MenuMode && InputBindings.PadDown(a)); }
        static bool BindHeld(BindAction a) { return InputBindings.KeyHeld(a) || (!MenuMode && InputBindings.PadHeld(a)); }

        public static float Horizontal
        {
            get
            {
                float v = 0f;
                if (InputBindings.KeyHeld(BindAction.SteerLeft)) v -= 1f;
                if (InputBindings.KeyHeld(BindAction.SteerRight)) v += 1f;
                // 左スティックでハンドル（真ん中付近は少し鈍く、細かく切れるように）
                // 端まで倒しても 1 に届かないパッドがあるので、9 割で切り切ったことにする
                float st = Mathf.Clamp(Dead(LeftStick.x) / 0.9f, -1f, 1f);
                v += Mathf.Sign(st) * st * st * 0.35f + st * 0.65f;
                return Mathf.Clamp(v, -1f, 1f);
            }
        }

        /// <summary>アクセル（プラス）とブレーキ・バック（マイナス）。</summary>
        public static float Vertical
        {
            get
            {
                float v = 0f;
                if (BindHeld(BindAction.Brake)) v -= 1f;
                if (BindHeld(BindAction.Accel)) v += 1f;
                return Mathf.Clamp(v, -1f, 1f);
            }
        }

        /// <summary>撮影モードの前後の移動（W/S・↑↓、左スティックの上下、ZR/ZL）。走行の割り当てとは別。</summary>
        public static float PhotoForward
        {
            get
            {
                float v = 0f;
                if (Held(Key.W) || Held(Key.UpArrow)) v += 1f;
                if (Held(Key.S) || Held(Key.DownArrow)) v -= 1f;
                v += Dead(LeftStick.y) + TriggerAxis;
                return Mathf.Clamp(v, -1f, 1f);
            }
        }

        /// <summary>撮影モードの左右の移動（A/D・←→、左スティックの左右）。</summary>
        public static float PhotoSide
        {
            get
            {
                float v = 0f;
                if (Held(Key.A) || Held(Key.LeftArrow)) v -= 1f;
                if (Held(Key.D) || Held(Key.RightArrow)) v += 1f;
                v += Dead(LeftStick.x);
                return Mathf.Clamp(v, -1f, 1f);
            }
        }

        public static bool Handbrake { get { return BindHeld(BindAction.Handbrake); } }
        public static bool CameraPressed { get { return BindDown(BindAction.Camera); } }
        /// <summary>カセットの次の曲。</summary>
        public static bool MusicPressed { get { return BindDown(BindAction.MusicNext); } }
        /// <summary>カセットの前の曲。</summary>
        public static bool MusicPrevPressed { get { return BindDown(BindAction.MusicPrev); } }
        public static bool GiveUpPressed { get { return InputBindings.KeyDown(BindAction.GiveUp); } }
        /// <summary>一時停止・再開。一時停止メニューの中でも効くよう、メニュー表示中かどうかによらず読む。</summary>
        public static bool PausePressed { get { return InputBindings.KeyDown(BindAction.Pause) || InputBindings.PadDown(BindAction.Pause); } }
        /// <summary>テスト用の自動運転。デバッグ用なのでキーボードだけ。</summary>
        public static bool AutoPressed { get { return InputBindings.KeyDown(BindAction.Auto); } }
        public static bool MirrorPressed { get { return BindDown(BindAction.Mirror); } }
        public static bool LookLeft { get { return InputBindings.KeyHeld(BindAction.LookLeft); } }
        public static bool LookRight { get { return InputBindings.KeyHeld(BindAction.LookRight); } }
        public static bool RightMouseHeld
        {
            get
            {
                Mouse m = Mouse.current;
                return (m != null && m.rightButton.isPressed) || RightStick.sqrMagnitude > 0.04f;
            }
        }
        public static bool HornHeld { get { return BindHeld(BindAction.Horn); } }
        public static bool LeftBlinkerPressed { get { return BindDown(BindAction.BlinkerLeft); } }
        public static bool RightBlinkerPressed { get { return BindDown(BindAction.BlinkerRight); } }
        public static bool HazardPressed { get { return BindDown(BindAction.Hazard); } }
        public static bool LightPatternPressed { get { return BindDown(BindAction.LightPattern); } }
        public static bool YesPressed { get { return BindDown(BindAction.RadioYes); } }
        public static bool NoPressed { get { return BindDown(BindAction.RadioNo); } }
        public static bool PhotoPressed { get { return BindDown(BindAction.Photo); } }
        public static bool EscapePressed { get { return Down(Key.Escape) || DriveDown(p => p.buttonSouth); } }
        public static bool ShootPressed { get { return Down(Key.Space) || Down(Key.Enter) || Down(Key.NumpadEnter) || DriveDown(p => p.buttonEast); } }
        public static bool HelpPressed { get { return Down(Key.Tab) || DriveDown(p => p.buttonNorth); } }
        public static bool FastHeld { get { return Held(Key.LeftShift) || Held(Key.RightShift) || PadHeld(p => p.leftStickButton); } }
        public static bool LeftMouseHeld { get { Mouse m = Mouse.current; return m != null && m.leftButton.isPressed; } }
        /// <summary>撮影モードの上下（R：上、L：下）。</summary>
        public static bool PadUpHeld { get { return PadHeld(p => p.rightShoulder); } }
        public static bool PadDownHeld { get { return PadHeld(p => p.leftShoulder); } }

        // ---- メニューの操作（十字キー・左スティック、A で決定、B で戻る）----
        static float navRepeatAt;
        static Vector2Int navHeld;

        /// <summary>十字キー。フレームの間に押して離したものも拾う。</summary>
        static bool Dpad(string dir) { return InputBindings.ControlHeld("dpad/" + dir) || InputBindings.ControlDown("dpad/" + dir); }

        /// <summary>メニューで動かす向き（押した瞬間と、押し続けたときのくり返し）。x：左右、y：上がプラス。</summary>
        public static Vector2Int MenuMove
        {
            get
            {
                if (Pad == null) return Vector2Int.zero;
                Vector2 st = LeftStick;
                Vector2Int d = Vector2Int.zero;
                if (Dpad("up") || st.y > 0.5f) d.y = 1;
                else if (Dpad("down") || st.y < -0.5f) d.y = -1;
                else if (Dpad("right") || st.x > 0.5f) d.x = 1;
                else if (Dpad("left") || st.x < -0.5f) d.x = -1;
                float now = Time.unscaledTime;
                if (d == Vector2Int.zero) { navHeld = d; return d; }
                if (d != navHeld) { navHeld = d; navRepeatAt = now + 0.38f; return d; }
                if (now >= navRepeatAt) { navRepeatAt = now + 0.11f; return d; }
                return Vector2Int.zero;
            }
        }
        public static bool MenuOkPressed { get { return PadDown(p => p.buttonEast); } }       // A
        /// <summary>メニューの戻る（B）。MenuBackAssist が戻るボタンを選ぶ・押すのに使ったフレームは false。</summary>
        public static bool MenuBackPressed { get { return PadDown(p => p.buttonSouth) && MenuBackAssist.HandledFrame != Time.frameCount; } }    // B
        /// <summary>メニューのタブを左へ（Q・L ボタン）。</summary>
        public static bool MenuPrevTabPressed { get { return Down(Key.Q) || PadDown(p => p.leftShoulder); } }
        /// <summary>メニューのタブを右へ（E・R ボタン）。</summary>
        public static bool MenuNextTabPressed { get { return Down(Key.E) || PadDown(p => p.rightShoulder); } }

        // ---- ノベル（文字送り：クリック・Enter・Space・A、早送り：Ctrl・R を押し続ける）----
        public static bool NovelNextPressed
        {
            get { return Down(Key.Enter) || Down(Key.NumpadEnter) || Down(Key.Space) || PadDown(p => p.buttonEast) || LeftMouseDown; }
        }
        public static bool NovelSkipHeld { get { return Held(Key.LeftCtrl) || Held(Key.RightCtrl) || PadHeld(p => p.rightShoulder); } }

        /// <summary>このフレームの見回し（度）。マウスと右スティック。右・上がプラス。</summary>
        public static Vector2 LookDelta
        {
            get
            {
                Mouse m = Mouse.current;
                Vector2 v = m != null ? m.delta.ReadValue() * 0.12f : Vector2.zero;
                Vector2 rs = RightStick;
                if (rs.sqrMagnitude > 0.02f) v += new Vector2(Dead(rs.x, 0.15f), Dead(rs.y, 0.15f)) * 170f * Time.unscaledDeltaTime;
                return v;
            }
        }

        // ---- 止めたトラックを見る画面（ショップなど）のビュー操作 ----
        /// <summary>マウスの動き（度に近い量。スティックは入らない）。</summary>
        public static Vector2 PointerDelta { get { Mouse m = Mouse.current; return m != null ? m.delta.ReadValue() * 0.12f : Vector2.zero; } }
        public static bool LeftMouseDown { get { Mouse m = Mouse.current; return m != null && m.leftButton.wasPressedThisFrame; } }
        public static bool RightMouseDown { get { Mouse m = Mouse.current; return m != null && m.rightButton.wasPressedThisFrame; } }
        public static bool AnyMouseHeld { get { Mouse m = Mouse.current; return m != null && (m.leftButton.isPressed || m.rightButton.isPressed); } }
        /// <summary>画面上のマウスの位置（ピクセル）。</summary>
        public static Vector2 PointerPosition { get { Mouse m = Mouse.current; return m != null ? m.position.ReadValue() : Vector2.zero; } }
        /// <summary>カメラを回す（右スティック、遊びを除いた -1〜1）。</summary>
        public static Vector2 ViewStick
        {
            get { Vector2 rs = RightStick; return new Vector2(Dead(rs.x, 0.15f), Dead(rs.y, 0.15f)); }
        }
        /// <summary>寄る・引く（プラスで寄る）。ZR / ZL、キーの + / −。</summary>
        public static float ViewZoomAxis
        {
            get
            {
                float v = 0f;
                v += TriggerAxis;
                if (Held(Key.Equals) || Held(Key.NumpadPlus)) v += 1f;
                if (Held(Key.Minus) || Held(Key.NumpadMinus)) v -= 1f;
                return Mathf.Clamp(v, -1f, 1f);
            }
        }
        /// <summary>UI を隠してトラックだけを見る・戻す（Tab、パッドの上のボタン）。</summary>
        public static bool ViewTogglePressed { get { return Down(Key.Tab) || PadDown(p => p.buttonNorth); } }
        /// <summary>見る向きを順に切り替える（V、右スティック押し込み）。</summary>
        public static bool ViewCyclePressed { get { return Down(Key.V) || PadDown(p => p.rightStickButton); } }
        /// <summary>見え方を元に戻す（R、左スティック押し込み）。</summary>
        public static bool ViewResetPressed { get { return Down(Key.R) || PadDown(p => p.leftStickButton); } }

        // ---- リプレイのカメラ ----
        /// <summary>自由カメラの移動（WASD・左スティック。矢印キーは入らない）。x：右、y：前がプラス。</summary>
        public static Vector2 FlyMove
        {
            get
            {
                Vector2 v = Vector2.zero;
                if (Held(Key.A)) v.x -= 1f;
                if (Held(Key.D)) v.x += 1f;
                if (Held(Key.S)) v.y -= 1f;
                if (Held(Key.W)) v.y += 1f;
                Vector2 ls = LeftStick;
                v += new Vector2(Dead(ls.x), Dead(ls.y));
                return Vector2.ClampMagnitude(v, 1f);
            }
        }
        /// <summary>カメラの傾き（Z：左、X：右）。</summary>
        public static float RollAxis { get { return (Held(Key.X) ? 1f : 0f) - (Held(Key.Z) ? 1f : 0f); } }
        /// <summary>ぼかし（被写界深度）を切り替える（B）。</summary>
        public static bool DofPressed { get { return Down(Key.B); } }
        /// <summary>矢印キー・十字キーを押した向き（押した瞬間だけ。x：左右、y：上がプラス）。UI を隠しているときの切り替えに使う。</summary>
        public static Vector2Int DirPressed
        {
            get
            {
                Vector2Int d = Vector2Int.zero;
                if (Down(Key.LeftArrow) || PadDown(p => p.dpad.left)) d.x -= 1;
                if (Down(Key.RightArrow) || PadDown(p => p.dpad.right)) d.x += 1;
                if (Down(Key.UpArrow) || PadDown(p => p.dpad.up)) d.y += 1;
                if (Down(Key.DownArrow) || PadDown(p => p.dpad.down)) d.y -= 1;
                return d;
            }
        }

        /// <summary>ホイール（上に回すとプラス、1目盛りで 1）。撮影モードでは十字キーの上下でもズーム。</summary>
        public static float Scroll
        {
            get
            {
                Mouse m = Mouse.current;
                float v = m != null ? m.scroll.ReadValue().y / 120f : 0f;
                if (PadHeld(p => p.rightStickButton)) v += RightStick.y * 6f * Time.unscaledDeltaTime;
                return v;
            }
        }
#else
        public static float Horizontal
        {
            get
            {
                float v = 0f;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) v -= 1f;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) v += 1f;
                return v;
            }
        }

        public static float Vertical
        {
            get
            {
                float v = 0f;
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) v -= 1f;
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) v += 1f;
                return v;
            }
        }

        public static bool Handbrake { get { return Input.GetKey(KeyCode.Space); } }
        public static bool CameraPressed { get { return Input.GetKeyDown(KeyCode.C); } }
        public static bool MusicPressed { get { return Input.GetKeyDown(KeyCode.M); } }
        public static bool MusicPrevPressed { get { return false; } }
        public static float PhotoForward { get { return Vertical; } }
        public static float PhotoSide { get { return Horizontal; } }
        public static bool GiveUpPressed { get { return Input.GetKeyDown(KeyCode.Backspace); } }
        public static bool PausePressed { get { return Input.GetKeyDown(KeyCode.Escape); } }
        public static bool AutoPressed { get { return Input.GetKeyDown(KeyCode.P); } }
        public static bool MirrorPressed { get { return Input.GetKeyDown(KeyCode.V); } }
        public static bool LookLeft { get { return Input.GetKey(KeyCode.Q); } }
        public static bool LookRight { get { return Input.GetKey(KeyCode.E); } }
        public static bool RightMouseHeld { get { return Input.GetMouseButton(1); } }
        public static bool HornHeld { get { return Input.GetKey(KeyCode.H); } }
        public static bool LeftBlinkerPressed { get { return Input.GetKeyDown(KeyCode.Z); } }
        public static bool RightBlinkerPressed { get { return Input.GetKeyDown(KeyCode.X); } }
        public static bool HazardPressed { get { return Input.GetKeyDown(KeyCode.B); } }
        public static bool LightPatternPressed { get { return Input.GetKeyDown(KeyCode.L); } }
        public static bool YesPressed { get { return Input.GetKeyDown(KeyCode.Y); } }
        public static bool NoPressed { get { return Input.GetKeyDown(KeyCode.N); } }
        public static bool PhotoPressed { get { return Input.GetKeyDown(KeyCode.F); } }
        public static bool EscapePressed { get { return Input.GetKeyDown(KeyCode.Escape); } }
        public static bool ShootPressed { get { return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter); } }
        public static bool HelpPressed { get { return Input.GetKeyDown(KeyCode.Tab); } }
        public static bool FastHeld { get { return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift); } }
        public static bool LeftMouseHeld { get { return Input.GetMouseButton(0); } }
        public static bool PadConnected { get { return false; } }
        public static bool MenuMode;
        public static bool PadUpHeld { get { return false; } }
        public static bool PadDownHeld { get { return false; } }
        public static Vector2Int MenuMove { get { return Vector2Int.zero; } }
        public static bool MenuOkPressed { get { return false; } }
        public static bool MenuBackPressed { get { return false; } }
        public static Vector2 LookDelta { get { return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2f; } }
        public static Vector2 PointerDelta { get { return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2f; } }
        public static bool LeftMouseDown { get { return Input.GetMouseButtonDown(0); } }
        public static bool RightMouseDown { get { return Input.GetMouseButtonDown(1); } }
        public static bool AnyMouseHeld { get { return Input.GetMouseButton(0) || Input.GetMouseButton(1); } }
        public static Vector2 PointerPosition { get { return Input.mousePosition; } }
        public static Vector2 ViewStick { get { return Vector2.zero; } }
        public static float ViewZoomAxis
        {
            get
            {
                float v = 0f;
                if (Input.GetKey(KeyCode.Equals) || Input.GetKey(KeyCode.KeypadPlus)) v += 1f;
                if (Input.GetKey(KeyCode.Minus) || Input.GetKey(KeyCode.KeypadMinus)) v -= 1f;
                return v;
            }
        }
        public static bool ViewTogglePressed { get { return Input.GetKeyDown(KeyCode.Tab); } }
        public static bool ViewCyclePressed { get { return Input.GetKeyDown(KeyCode.V); } }
        public static bool ViewResetPressed { get { return Input.GetKeyDown(KeyCode.R); } }
        public static Vector2 FlyMove
        {
            get
            {
                Vector2 v = Vector2.zero;
                if (Input.GetKey(KeyCode.A)) v.x -= 1f;
                if (Input.GetKey(KeyCode.D)) v.x += 1f;
                if (Input.GetKey(KeyCode.S)) v.y -= 1f;
                if (Input.GetKey(KeyCode.W)) v.y += 1f;
                return Vector2.ClampMagnitude(v, 1f);
            }
        }
        public static float RollAxis { get { return (Input.GetKey(KeyCode.X) ? 1f : 0f) - (Input.GetKey(KeyCode.Z) ? 1f : 0f); } }
        public static bool DofPressed { get { return Input.GetKeyDown(KeyCode.B); } }
        public static Vector2Int DirPressed
        {
            get
            {
                Vector2Int d = Vector2Int.zero;
                if (Input.GetKeyDown(KeyCode.LeftArrow)) d.x -= 1;
                if (Input.GetKeyDown(KeyCode.RightArrow)) d.x += 1;
                if (Input.GetKeyDown(KeyCode.UpArrow)) d.y += 1;
                if (Input.GetKeyDown(KeyCode.DownArrow)) d.y -= 1;
                return d;
            }
        }
        public static float Scroll { get { return Input.mouseScrollDelta.y; } }
#endif
    }
}
