using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>計器盤に出す、その時の値（DriveScene が毎フレーム作って渡す）。</summary>
    public struct MeterValues
    {
        public float kmh;            // 速さ
        public float rpm;            // エンジンの回転数
        public float fuel;           // 燃料（L）
        public float tank;           // タンクの容量（L）
        public float damage;         // 車両損傷（%）
        public float pedal;          // アクセル（+）・ブレーキ（-）の入力
        public bool handbrake;       // サイドブレーキ
        public Blinker blinker;
        public bool blinkOn;         // ウインカーの点滅の、点いている側か
        public float distanceM;      // 配送先までの距離（m）
        public float timeLeftSec;    // 納期までの残り（秒。マイナスは超過）
    }

    /// <summary>
    /// 走行中の計器盤（画面の下の中央、メーターフードに入れる）。国産の大型トラックによくある並び：
    ///   ・左に大きいタコメーター（0〜3500 回転、2800 から赤）、右に大きい速度計（0〜160km/h、100 から赤。下に数字も）
    ///   ・間に小さい計器：燃料（E〜F）、水温（C〜H。車両損傷が大きいと上がる）、エアー圧（0〜10。ブレーキを使うと下がり、離すと戻る）
    ///   ・上の端に、ウインカーの矢印と警告灯（給油・駐車・排気）
    ///   ・真ん中の下に、表示画面（配送先までの距離・納期までの残り）
    /// 水温・エアー圧は見た目だけ（遊びには効かない）。運転席の視点では車内の計器を見るので、DriveScene が隠す。
    /// 組み立てはメニュー「デコトラ・レジェンド → 走行（町）の UI を作る」（DriveSceneBuilder.BuildMeters）。
    /// </summary>
    public class DriveMeters : MonoBehaviour
    {
        /// <summary>燃料の残りがタンクのこの割合より少ないと「給油」ランプを点ける（3L より少ないときも）。</summary>
        public const float LowFuelShare = 0.15f;
        public const float TachMax = 3500f;
        public const float SpeedMax = 160f;
        public const float AirMax = 10f;

        [Header("大きい計器")]
        [SerializeField] AnalogGauge tachGauge;
        [SerializeField] AnalogGauge speedGauge;
        [SerializeField] Text speedDigits;

        [Header("小さい計器")]
        [SerializeField] AnalogGauge fuelGauge;
        [SerializeField] AnalogGauge waterGauge;
        [SerializeField] AnalogGauge airGauge;

        [Header("ランプ")]
        [SerializeField] Graphic leftArrow;
        [SerializeField] Graphic rightArrow;
        [SerializeField] Graphic fuelLamp;
        [SerializeField] Graphic parkLamp;
        [SerializeField] Graphic exhaustLamp;

        [Header("表示画面")]
        [SerializeField] Text displayText;

        [Header("ランプの色")]
        public Color arrowOn = new Color(0.25f, 1f, 0.42f, 1f);
        public Color arrowOff = new Color(0.12f, 0.2f, 0.14f, 0.9f);
        public Color amberOn = new Color(1f, 0.72f, 0.12f, 1f);
        public Color redOn = new Color(1f, 0.28f, 0.2f, 1f);
        public Color greenOn = new Color(0.35f, 1f, 0.5f, 1f);
        public Color lampOff = new Color(0.2f, 0.19f, 0.17f, 0.9f);

        [Header("水温・エアー圧の動き")]
        [Tooltip("走り出しの水温（0〜1。暖まるまで低い）")]
        public float coldWater = 0.15f;
        [Tooltip("水温が目標に近づく速さ（1 秒あたり）")]
        public float waterRate = 0.012f;
        [Tooltip("ふだんのエアー圧（この値まで戻す）")]
        public float airNormal = 8f;
        [Tooltip("ブレーキを踏み込むたびに減るエアー圧")]
        public float airPerApply = 0.5f;
        [Tooltip("ブレーキを踏んでいる間に減るエアー圧（1 秒あたり）")]
        public float airPerSecond = 0.35f;
        [Tooltip("コンプレッサーで戻るエアー圧（1 秒あたり）")]
        public float airRefill = 0.7f;

        float water = -1f, air = -1f;
        bool wasBraking;
        int shownKmh = -1;
        int shownDist = -1, shownSec = int.MinValue;

        /// <summary>計器に今の値を出す。</summary>
        public void Show(MeterValues v)
        {
            float dt = Time.deltaTime;   // 一時停止中（timeScale 0）は水温・エアー圧も止まる

            // ---- 大きい計器 ----
            if (tachGauge != null) tachGauge.Set(v.rpm);
            if (speedGauge != null) speedGauge.Set(v.kmh);
            int k = Mathf.RoundToInt(v.kmh);
            if (speedDigits != null && k != shownKmh) { shownKmh = k; speedDigits.text = k.ToString(); }

            // ---- 燃料 ----
            float tank = Mathf.Max(1f, v.tank);
            if (fuelGauge != null) fuelGauge.Set(Mathf.Clamp01(v.fuel / tank));
            bool low = v.fuel < Mathf.Max(3f, tank * LowFuelShare);
            bool fuelLit = low && (v.fuel > 0f || Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.4f);   // 空なら点滅
            SetLamp(fuelLamp, fuelLit, amberOn);

            // ---- 水温：走り出しは冷えていて、だんだん真ん中へ。損傷が大きいと上がる ----
            float waterTarget = 0.5f + 0.42f * Mathf.InverseLerp(40f, 100f, v.damage);
            if (water < 0f) water = coldWater;
            water = Mathf.MoveTowards(water, waterTarget, waterRate * dt);
            if (waterGauge != null) waterGauge.Set(water);

            // ---- エアー圧：ブレーキを使うと下がり、コンプレッサーで戻る ----
            bool braking = v.pedal < -0.05f && v.kmh > 3f;
            if (air < 0f) air = airNormal;
            if (braking && !wasBraking) air -= airPerApply;
            if (braking) air -= airPerSecond * dt;
            else if (air < airNormal) air = Mathf.Min(airNormal, air + airRefill * dt);
            air = Mathf.Clamp(air, 0f, AirMax);
            wasBraking = braking;
            if (airGauge != null) airGauge.Set(air);

            // ---- 警告灯 ----
            SetLamp(parkLamp, v.handbrake, redOn);
            SetLamp(exhaustLamp, v.pedal <= 0.05f && v.kmh > 20f, greenOn);   // アクセルを離して走っている間は排気ブレーキが効く（見た目だけ）
            bool l = v.blinkOn && (v.blinker == Blinker.Left || v.blinker == Blinker.Hazard);
            bool r = v.blinkOn && (v.blinker == Blinker.Right || v.blinker == Blinker.Hazard);
            if (leftArrow != null) leftArrow.color = l ? arrowOn : arrowOff;
            if (rightArrow != null) rightArrow.color = r ? arrowOn : arrowOff;

            // ---- 表示画面（変わったときだけ書き直す）----
            if (displayText != null)
            {
                int dist = Mathf.RoundToInt(v.distanceM / 100f);   // 0.1km 刻み
                int sec = Mathf.FloorToInt(v.timeLeftSec);
                if (dist != shownDist || sec != shownSec)
                {
                    shownDist = dist;
                    shownSec = sec;
                    string d = "配送先　" + (dist / 10f).ToString("F1") + "km";
                    string t = sec >= 0 ? "納期まで　" + FlowUI.Time(sec) : "<color=#ff6655>納期超過　" + FlowUI.Time(-sec) + "</color>";
                    displayText.text = d + "\n" + t;
                }
            }
        }

        void SetLamp(Graphic g, bool on, Color onColor)
        {
            if (g != null) g.color = on ? onColor : lampOff;
        }
    }
}
