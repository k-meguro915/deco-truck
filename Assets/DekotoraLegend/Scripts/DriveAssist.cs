using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 走行の操作アシスト（道のモデルを読まず、トラック自身の向き・回り方・速さだけで効く）。
    ///   ・直進安定：ハンドルを戻すと、ふらつきを止めて、そのときの向きを保つ（曲がるのはプレイヤーのハンドルだけ）
    ///   ・速度でハンドルを鈍く：速いときは、ハンドルを切り込む速さをゆっくりにする（戻す速さはそのまま）
    /// 強さは「切・弱・強」で、PlayerPrefs に保存する。エディタと開発用ビルドでは F9・F10 で切り替えられる。
    /// 後で道の中心線のデータができたら、直進安定の「保つ向き」を車線の向きに替えれば車線維持になる（HeadingHold.Target）。
    /// </summary>
    public static class DriveAssist
    {
        public enum Level { Off, Weak, Strong }
        public static readonly string[] LevelNames = { "切", "弱", "強" };

        const string HoldKey = "DriveAssist.HeadingHold";
        const string SpeedSteerKey = "DriveAssist.SpeedSteer";

        static bool loaded;
        static Level hold = Level.Weak, speedSteer = Level.Weak;

        /// <summary>直進安定の強さ。</summary>
        public static Level Hold
        {
            get { Load(); return hold; }
            set { Load(); hold = value; PlayerPrefs.SetInt(HoldKey, (int)value); }
        }

        /// <summary>速度でハンドルを鈍くする強さ。</summary>
        public static Level SpeedSteer
        {
            get { Load(); return speedSteer; }
            set { Load(); speedSteer = value; PlayerPrefs.SetInt(SpeedSteerKey, (int)value); }
        }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            hold = (Level)Mathf.Clamp(PlayerPrefs.GetInt(HoldKey, (int)Level.Weak), 0, 2);
            speedSteer = (Level)Mathf.Clamp(PlayerPrefs.GetInt(SpeedSteerKey, (int)Level.Weak), 0, 2);
        }

        public static Level Next(Level l) { return (Level)(((int)l + 1) % LevelNames.Length); }

        // ---- 速度でハンドルを鈍く ----

        /// <summary>
        /// ハンドルを動かす速さ（1秒あたり）。切り込むときだけ、速いほどゆっくりにする。
        /// baseRate：ふだんの速さ（疲れ・ハンドリング性能を含む）　speed：前向きの速さ（m/s）
        /// </summary>
        public static float SteerRate(float baseRate, float steer, float steerIn, float speed)
        {
            if (SpeedSteer == Level.Off) return baseRate;
            bool turningIn = Mathf.Abs(steerIn) > Mathf.Abs(steer) && steerIn * steer >= 0f;
            if (!turningIn) return baseRate;   // 戻すとき・反対に切り返すときは、すぐ戻せるようにそのまま
            float slow = SpeedSteer == Level.Strong ? 0.4f : 0.6f;   // いちばん速いときの倍率
            float t = Mathf.InverseLerp(8f, 33f, Mathf.Abs(speed));   // 約 30km/h から 120km/h にかけて鈍くする
            return baseRate * Mathf.Lerp(1f, slow, t);
        }
    }

    /// <summary>
    /// 直進安定（トラック1台ぶんの状態）。ハンドルを戻したら、
    ///   1. まず回り続けるのを止める（ふらつきを抑える）
    ///   2. 落ち着いたら、その向きを「保つ向き」にして、ずれたら少しだけハンドルを足して戻す
    /// ハンドルを切る・ブレーキで止まりかける・浮いている・大きくずれた（ぶつかった）ときは手を離す。
    /// 足すハンドルはタイヤの切れ角として返す（プレイヤーのハンドルの値 steer は変えない）。
    /// </summary>
    public class HeadingHold
    {
        const float MinSpeed = 8f;         // これより遅いときは効かない（m/s。約 30km/h）
        const float SettleTime = 0.6f;     // 回り方が落ち着くのを待つ最長の秒数
        const float SettleYaw = 0.04f;     // これより回り方が小さくなったら落ち着いたとみなす（rad/s）
        const float GiveUpAngle = 12f;     // 保つ向きからこれ以上ずれたら、向きを保つのをやめて止めるだけにする（度）

        readonly float wheelbase;
        bool active;          // ハンドルを戻している間
        bool locked;          // 保つ向きが決まっている
        float settledFor;
        Vector3 target;       // 保つ向き（水平）
        float assist;         // 今足している切れ角（度）

        /// <summary>保つ向き（決まっていなければ null）。</summary>
        public Vector3? Target { get { return locked ? target : (Vector3?)null; } }

        /// <summary>今足している切れ角（度）。</summary>
        public float Assist { get { return assist; } }

        public HeadingHold(float wheelbase) { this.wheelbase = Mathf.Max(1f, wheelbase); }

        public void Reset()
        {
            active = locked = false;
            settledFor = 0f;
            assist = 0f;
        }

        /// <summary>
        /// 足す切れ角（度）を返す。steerIn：プレイヤーのハンドル入力　maxAngle：今の速さでの最大の切れ角（度）
        /// usable：効かせてよいか（操作できる・自動運転でない・前に進んでいる・タイヤが着いている など）
        /// </summary>
        public float Step(Transform truck, Rigidbody body, float steerIn, float speed, float maxAngle, bool usable, float dt)
        {
            DriveAssist.Level level = DriveAssist.Hold;
            if (level == DriveAssist.Level.Off || !usable || speed < MinSpeed || Mathf.Abs(steerIn) > 0.05f)
            {
                active = locked = false;
                return Fade(dt);
            }

            Vector3 fwd = Flat(truck.forward);
            if (fwd == Vector3.zero) { Reset(); return 0f; }
            float yaw = body.angularVelocity.y;   // 右回りが正（rad/s）

            if (!active)
            {
                active = true;
                locked = false;
                settledFor = 0f;
            }
            if (!locked)
            {
                settledFor += dt;
                if (Mathf.Abs(yaw) < SettleYaw || settledFor >= SettleTime)
                {
                    locked = true;
                    target = fwd;
                }
            }

            bool strong = level == DriveAssist.Level.Strong;
            float tau = strong ? 0.8f : 1.4f;          // ずれを戻すのにかける秒数のめやす
            float gain = strong ? 0.85f : 0.55f;       // 足す量の強さ
            float maxShare = strong ? 0.45f : 0.25f;   // 足せる切れ角（最大の切れ角に対する割合）

            // 戻したい回り方：保つ向きとのずれを tau 秒で戻す（落ち着く前は、回るのを止めるだけ）
            float wantYaw = 0f;
            if (locked)
            {
                float err = Vector3.SignedAngle(target, fwd, Vector3.up);   // 右にずれていると正（度）
                if (Mathf.Abs(err) > GiveUpAngle)
                {
                    locked = false;          // ぶつかった・滑ったなど。保つ向きは決め直す
                    settledFor = 0f;
                }
                else wantYaw = Mathf.Clamp(-err * Mathf.Deg2Rad / tau, -0.12f, 0.12f);
            }

            // 回り方の差を消す切れ角：回り方 ≒ 速さ × tan(切れ角) ÷ ホイールベース
            float want = Mathf.Atan((wantYaw - yaw) * wheelbase / speed) * Mathf.Rad2Deg * gain;
            float limit = Mathf.Abs(maxAngle) * maxShare;
            want = Mathf.Clamp(want, -limit, limit);
            assist = Mathf.MoveTowards(assist, want, Mathf.Max(limit, 0.5f) * 4f * dt);   // 急に切らない
            return assist;
        }

        float Fade(float dt)
        {
            assist = Mathf.MoveTowards(assist, 0f, 40f * dt);
            return assist;
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.zero;
        }
    }

    /// <summary>
    /// 操作アシストを確かめるためのキー（エディタと開発用のビルドだけ）。
    ///   F9：直進安定（切 → 弱 → 強）　F10：速度でハンドルを鈍く（切 → 弱 → 強）
    /// 切り替えた強さは保存する。押すと左上に今の値を少しのあいだ出す。
    /// </summary>
    public class DriveAssistDebugKeys : MonoBehaviour
    {
        string message;
        float messageUntil;
        GUIStyle style;

        public static void AttachTo(GameObject go)
        {
            if (!Application.isEditor && !Debug.isDebugBuild) return;
            if (go.GetComponent<DriveAssistDebugKeys>() == null) go.AddComponent<DriveAssistDebugKeys>();
        }

        void Update()
        {
            if (Pressed(9))
            {
                DriveAssist.Hold = DriveAssist.Next(DriveAssist.Hold);
                Show("直進安定：" + DriveAssist.LevelNames[(int)DriveAssist.Hold]);
            }
            if (Pressed(10))
            {
                DriveAssist.SpeedSteer = DriveAssist.Next(DriveAssist.SpeedSteer);
                Show("速度でハンドルを鈍く：" + DriveAssist.LevelNames[(int)DriveAssist.SpeedSteer]);
            }
        }

        void Show(string text)
        {
            message = text + "　（F9 直進安定・F10 速度でハンドルを鈍く）";
            messageUntil = Time.unscaledTime + 3f;
            Debug.Log("[DriveAssist] " + text);
        }

        void OnGUI()
        {
            if (Time.unscaledTime > messageUntil || string.IsNullOrEmpty(message)) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.box) { fontSize = 22, alignment = TextAnchor.MiddleLeft };
                style.normal.textColor = Color.white;
            }
            GUI.Box(new Rect(20f, 70f, 820f, 44f), message, style);   // 環境のキーの表示（y=20）と重ならないように
        }

        static bool Pressed(int f)
        {
#if ENABLE_INPUT_SYSTEM
            UnityEngine.InputSystem.Keyboard k = UnityEngine.InputSystem.Keyboard.current;
            if (k == null) return false;
            return f == 9 ? k.f9Key.wasPressedThisFrame : k.f10Key.wasPressedThisFrame;
#else
            return Input.GetKeyDown(f == 9 ? KeyCode.F9 : KeyCode.F10);
#endif
        }
    }
}
