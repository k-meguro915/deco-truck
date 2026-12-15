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

        static bool PadHeld(System.Func<Gamepad, UnityEngine.InputSystem.Controls.ButtonControl> b)
        {
            Gamepad g = Pad;
            return g != null && b(g).isPressed;
        }

        static bool PadDown(System.Func<Gamepad, UnityEngine.InputSystem.Controls.ButtonControl> b)
        {
            Gamepad g = Pad;
            return g != null && b(g).wasPressedThisFrame;
        }

        static bool DriveDown(System.Func<Gamepad, UnityEngine.InputSystem.Controls.ButtonControl> b) { return !MenuMode && PadDown(b); }

        static float Dead(float v, float dz = 0.12f)
        {
            float a = Mathf.Abs(v);
            return a < dz ? 0f : Mathf.Sign(v) * (a - dz) / (1f - dz);
        }

        public static Vector2 LeftStick { get { Gamepad g = Pad; return g != null ? g.leftStick.ReadValue() : Vector2.zero; } }
        public static Vector2 RightStick { get { Gamepad g = Pad; return g != null ? g.rightStick.ReadValue() : Vector2.zero; } }

        public static float Horizontal
        {
            get
            {
                float v = 0f;
                if (Held(Key.A) || Held(Key.LeftArrow)) v -= 1f;
                if (Held(Key.D) || Held(Key.RightArrow)) v += 1f;
                // 左スティックでハンドル（真ん中付近は少し鈍く、細かく切れるように）
                float st = Dead(LeftStick.x);
                v += Mathf.Sign(st) * st * st * 0.35f + st * 0.65f;
                return Mathf.Clamp(v, -1f, 1f);
            }
        }

        public static float Vertical
        {
            get
            {
                float v = 0f;
                if (Held(Key.S) || Held(Key.DownArrow)) v -= 1f;
                if (Held(Key.W) || Held(Key.UpArrow)) v += 1f;
                Gamepad g = Pad;
                if (g != null) v += g.rightTrigger.ReadValue() - g.leftTrigger.ReadValue();   // ZR：アクセル、ZL：ブレーキ・バック
                return Mathf.Clamp(v, -1f, 1f);
            }
        }

        public static bool Handbrake { get { return Held(Key.Space) || (!MenuMode && PadHeld(p => p.buttonSouth)); } }   // B
        public static bool CameraPressed { get { return Down(Key.C) || DriveDown(p => p.buttonNorth); } }                // X
        public static bool MusicPressed { get { return Down(Key.M) || DriveDown(p => p.dpad.right); } }
        public static bool GiveUpPressed { get { return Down(Key.Backspace); } }
        public static bool PausePressed { get { return Down(Key.Escape); } }
        public static bool AutoPressed { get { return Down(Key.P) || DriveDown(p => p.selectButton); } }                  // −
        public static bool MirrorPressed { get { return Down(Key.V) || DriveDown(p => p.dpad.down); } }
        public static bool LookLeft { get { return Held(Key.Q); } }
        public static bool LookRight { get { return Held(Key.E); } }
        public static bool RightMouseHeld
        {
            get
            {
                Mouse m = Mouse.current;
                return (m != null && m.rightButton.isPressed) || RightStick.sqrMagnitude > 0.04f;
            }
        }
        public static bool HornHeld { get { return Held(Key.H) || (!MenuMode && PadHeld(p => p.buttonWest)); } }          // Y
        public static bool LeftBlinkerPressed { get { return Down(Key.Z) || DriveDown(p => p.leftShoulder); } }           // L
        public static bool RightBlinkerPressed { get { return Down(Key.X) || DriveDown(p => p.rightShoulder); } }         // R
        public static bool HazardPressed { get { return Down(Key.B) || DriveDown(p => p.dpad.left); } }
        public static bool LightPatternPressed { get { return Down(Key.L) || DriveDown(p => p.dpad.up); } }
        public static bool YesPressed { get { return Down(Key.Y) || DriveDown(p => p.buttonEast); } }                     // A
        public static bool NoPressed { get { return Down(Key.N) || DriveDown(p => p.buttonSouth); } }                     // B
        public static bool PhotoPressed { get { return Down(Key.F) || DriveDown(p => p.startButton); } }                  // ＋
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

        /// <summary>メニューで動かす向き（押した瞬間と、押し続けたときのくり返し）。x：左右、y：上がプラス。</summary>
        public static Vector2Int MenuMove
        {
            get
            {
                Gamepad g = Pad;
                if (g == null) return Vector2Int.zero;
                Vector2 st = g.leftStick.ReadValue();
                Vector2Int d = Vector2Int.zero;
                if (g.dpad.up.isPressed || st.y > 0.6f) d.y = 1;
                else if (g.dpad.down.isPressed || st.y < -0.6f) d.y = -1;
                else if (g.dpad.right.isPressed || st.x > 0.6f) d.x = 1;
                else if (g.dpad.left.isPressed || st.x < -0.6f) d.x = -1;
                float now = Time.unscaledTime;
                if (d == Vector2Int.zero) { navHeld = d; return d; }
                if (d != navHeld) { navHeld = d; navRepeatAt = now + 0.38f; return d; }
                if (now >= navRepeatAt) { navRepeatAt = now + 0.11f; return d; }
                return Vector2Int.zero;
            }
        }
        public static bool MenuOkPressed { get { return PadDown(p => p.buttonEast); } }       // A
        public static bool MenuBackPressed { get { return PadDown(p => p.buttonSouth); } }    // B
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
                Gamepad g = Pad;
                if (g != null) v += g.rightTrigger.ReadValue() - g.leftTrigger.ReadValue();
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
                Gamepad g = Pad;
                if (Down(Key.LeftArrow) || (g != null && g.dpad.left.wasPressedThisFrame)) d.x -= 1;
                if (Down(Key.RightArrow) || (g != null && g.dpad.right.wasPressedThisFrame)) d.x += 1;
                if (Down(Key.UpArrow) || (g != null && g.dpad.up.wasPressedThisFrame)) d.y += 1;
                if (Down(Key.DownArrow) || (g != null && g.dpad.down.wasPressedThisFrame)) d.y -= 1;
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
                Gamepad g = Pad;
                if (g != null && g.rightStickButton.isPressed) v += g.rightStick.ReadValue().y * 6f * Time.unscaledDeltaTime;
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
