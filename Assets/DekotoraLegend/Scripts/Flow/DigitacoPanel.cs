using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>デジタコの画面に出す、その時の値（DriveScene が毎フレーム作って渡す）。</summary>
    public struct DigitacoValues
    {
        public float cargo;          // 荷物の状態（%）
        public bool strapped;        // 荷物をベルトで固定しているか
        public float damage;         // 車両損傷（%）
        public float fatigue;        // 疲労（%）
        public float fatigueWarn;    // この疲労から「休憩しませんか」を点ける
        public Vector3 velocity;     // トラックの速さ（向きつき）
        public Vector3 forward;      // トラックの前の向き
        public Vector3 right;        // トラックの右の向き
        public bool braking;         // ブレーキを踏んでいるか
        public bool moving;          // 走っているか（連続運転の時間を数える）
        public bool resting;         // 休憩所で停まっているか（連続運転の時間を 0 に戻す）
        public bool fresh;           // 鮮度のある荷物（鮮魚）か
        public float freshness;      // 鮮度（%）。fresh のときだけ出す
    }

    /// <summary>
    /// 走行中の左上の「デジタコ（運行記録計）」風の機器。実際のトラックでは運転席の上に付いていることが多い。
    ///   ・荷物：荷台の絵（荷物が傷むほど箱が傾き、ずれる）と %、ベルトで固定しているか
    ///   ・損傷：トラックの横から見た絵（緑 → 黄 → 赤）と %
    ///   ・疲労：コーヒーカップ5つ（疲れるほど減る）と連続運転の時間（休憩所で停まると 0 に戻る）。疲れたら「休憩しませんか」
    ///   ・警告：急ブレーキ（踏み続けた）・急ハンドル・衝撃を、警告音（ピピッ）と一緒に少しのあいだ出す（荷物が傷む前に気付けるように）
    /// 組み立ては「シーンツール → 走行（町） → UI を作る」（DriveSceneBuilder.BuildDigitaco）。
    /// </summary>
    public class DigitacoPanel : MonoBehaviour
    {
        [Header("荷物")]
        [SerializeField] RectTransform[] boxes;      // 荷台の箱（後ろのものほど大きく傾く）
        [SerializeField] Text cargoText;
        [SerializeField] Graphic strapLamp;
        [Tooltip("鮮度（鮮魚のときだけ出す）")]
        [SerializeField] Text freshText;

        [Header("損傷")]
        [SerializeField] Graphic[] truckParts;       // トラックの絵の部品（色を変える）
        [SerializeField] Text damageText;

        [Header("疲労")]
        [SerializeField] Graphic[] cups;             // コーヒーカップ（左から、本体と取っ手の組）
        [SerializeField] Text driveTimeText;
        [SerializeField] Graphic restLamp;           // 「休憩しませんか」の枠
        [SerializeField] Text restText;

        [Header("警告")]
        [SerializeField] Graphic warnBox;
        [SerializeField] Text warnText;
        [SerializeField] Graphic led;                // 右上の小さいランプ（ふだん緑、警告のとき赤く点滅）

        [Header("色")]
        public Color lcd = new Color(0.62f, 0.91f, 0.71f, 1f);
        public Color good = new Color(0.29f, 0.89f, 0.48f, 1f);
        public Color caution = new Color(0.94f, 0.69f, 0.19f, 1f);
        public Color bad = new Color(1f, 0.3f, 0.25f, 1f);
        public Color cupFull = new Color(0.91f, 0.69f, 0.29f, 1f);
        public Color cupEmpty = new Color(0.22f, 0.2f, 0.14f, 1f);
        public Color dim = new Color(0.2f, 0.29f, 0.23f, 1f);
        public Color warnOn = new Color(1f, 0.79f, 0.29f, 1f);
        public Color warnBoxOn = new Color(0.94f, 0.69f, 0.19f, 1f);

        [Header("急な操作の見きわめ")]
        [Tooltip("走りながらブレーキをこの秒数より長く踏み続けたら「急ブレーキ」（ボタン操作なので、強さではなく長さで見る）")]
        public float hardBrakeHold = 2.5f;
        [Tooltip("横にこれより強くかかったら「急ハンドル」（m/s²）")]
        public float hardTurn = 3.5f;
        [Tooltip("これより強い揺れは「衝撃」（ぶつかったなど）（m/s²）")]
        public float impact = 12f;
        [Tooltip("警告を出しておく秒数")]
        public float warnSeconds = 2f;

        // 加速の測り方：0.1 秒ごとの速さの変化（物理の更新と画面の更新のずれで、値が跳ねないように）
        const float SampleSeconds = 0.1f;
        Vector3 lastVelocity;
        float sampleTimer = -1f;
        float warnUntil = -1f, lastBeep = -10f;
        float brakeHeld;          // ブレーキを踏み続けている秒数
        bool brakeWarned;         // この踏み込みで、もう急ブレーキを出したか
        float driveSeconds;
        int shownCargo = -1, shownDamage = -1, shownDrive = -1, shownFresh = -2;
        AudioSource beep;

        void Awake()
        {
            beep = gameObject.AddComponent<AudioSource>();
            beep.playOnAwake = false;
            beep.spatialBlend = 0f;
            beep.volume = 0.35f;
            beep.clip = MakeBeep();
        }

        /// <summary>デジタコに今の値を出す。</summary>
        public void Show(DigitacoValues v)
        {
            float dt = Time.deltaTime;

            // ---- 荷物：傷むほど後ろの箱から傾き、ずれる ----
            float hurt = 1f - Mathf.Clamp01(v.cargo / 100f);
            if (boxes != null)
                for (int i = 0; i < boxes.Length; i++)
                {
                    if (boxes[i] == null) continue;
                    float share = (i + 1f) / boxes.Length;   // 後ろの箱ほど大きく
                    boxes[i].localRotation = Quaternion.Euler(0f, 0f, -38f * hurt * share);
                }
            int c = Mathf.RoundToInt(v.cargo);
            if (cargoText != null && c != shownCargo) { shownCargo = c; cargoText.text = c + "%"; }
            if (cargoText != null) cargoText.color = v.cargo < 50f ? bad : v.cargo < 80f ? caution : lcd;
            if (strapLamp != null) strapLamp.color = v.strapped ? good : dim;
            if (freshText != null)
            {
                int f = v.fresh ? Mathf.RoundToInt(v.freshness) : -1;
                if (f != shownFresh) { shownFresh = f; freshText.text = f >= 0 ? "鮮度　" + f + "%" : ""; }
                if (f >= 0) freshText.color = v.freshness < 50f ? bad : v.freshness < 70f ? caution : lcd;
            }

            // ---- 損傷 ----
            Color tc = v.damage >= DriveMeters.EngineWarnDamage ? bad : v.damage >= 30f ? caution : good;
            if (truckParts != null) foreach (Graphic g in truckParts) if (g != null) g.color = tc;
            int d = Mathf.RoundToInt(v.damage);
            if (damageText != null && d != shownDamage) { shownDamage = d; damageText.text = d + "%"; }

            // ---- 疲労：カップ（20% ごとに1つ減る）と連続運転の時間 ----
            int full = Mathf.Clamp(Mathf.CeilToInt((100f - v.fatigue) / 20f - 0.001f), 0, 5);
            if (cups != null)
                for (int i = 0; i < cups.Length; i++)
                    if (cups[i] != null) cups[i].color = i / 2 < full ? cupFull : cupEmpty;
            if (v.resting) driveSeconds = 0f;
            else if (v.moving) driveSeconds += dt;
            int s = Mathf.FloorToInt(driveSeconds);
            if (driveTimeText != null && s != shownDrive) { shownDrive = s; driveTimeText.text = FlowUI.Time(s); }
            bool tired = v.fatigue >= v.fatigueWarn;
            bool restOn = tired && Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.8f;
            if (restLamp != null) restLamp.color = restOn ? warnBoxOn : dim;
            if (restText != null) restText.color = restOn ? warnOn : dim;

            // ---- 急な操作 ----
            if (dt > 0f) Sample(v, dt);
            bool warning = Time.time < warnUntil;
            if (warnBox != null) warnBox.color = warning ? warnBoxOn : dim;
            if (warnText != null)
            {
                warnText.color = warning ? warnOn : dim;
                if (!warning && warnText.text != "安全運転") warnText.text = "安全運転";
            }
            if (led != null) led.color = warning && Mathf.Repeat(Time.time, 0.3f) < 0.15f ? bad : good;
        }

        void Sample(DigitacoValues v, float dt)
        {
            if (sampleTimer < 0f) { lastVelocity = v.velocity; sampleTimer = 0f; return; }
            sampleTimer += dt;
            if (sampleTimer < SampleSeconds) return;
            float sampled = sampleTimer;
            Vector3 acc = (v.velocity - lastVelocity) / sampled;
            lastVelocity = v.velocity;
            sampleTimer = 0f;

            float side = Mathf.Abs(Vector3.Dot(acc, v.right));
            bool moving = v.velocity.magnitude > 1f;
            // 急ブレーキ：走りながらブレーキを踏み続けた長さで見る。1 回の踏み込みで 1 回だけ。離したら数え直す
            if (v.braking && moving) brakeHeld += sampled;
            else if (!v.braking) { brakeHeld = 0f; brakeWarned = false; }

            string msg = null;
            if (acc.magnitude > impact) msg = "衝撃";
            else if (!brakeWarned && brakeHeld >= hardBrakeHold) { msg = "急ブレーキ"; brakeWarned = true; }
            else if (side > hardTurn) msg = "急ハンドル";
            if (msg == null) return;

            warnUntil = Time.time + warnSeconds;
            if (warnText != null) warnText.text = msg;
            if (Time.time - lastBeep > 1.2f)
            {
                lastBeep = Time.time;
                if (beep != null && beep.clip != null) beep.Play();
            }
        }

        /// <summary>デジタコの警告音（ピピッ：2000Hz を2回）。</summary>
        static AudioClip MakeBeep()
        {
            const int rate = 44100;
            float[] tones = { 0f, 0.07f, 0.11f, 0.18f };   // 鳴る・止む・鳴る・止む
            int n = Mathf.CeilToInt(0.2f * rate);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                bool on = (t >= tones[0] && t < tones[1]) || (t >= tones[2] && t < tones[3]);
                if (!on) continue;
                float local = t < tones[1] ? t - tones[0] : t - tones[2];
                float env = Mathf.Clamp01(local / 0.004f) * Mathf.Clamp01(((t < tones[1] ? tones[1] : tones[3]) - t) / 0.004f);
                data[i] = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 2000f * t)) * 0.25f * env;   // 少し角のある電子音
            }
            AudioClip clip = AudioClip.Create("DigitacoBeep", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
