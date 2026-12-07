using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 車庫のハブメニューの「出発前の確認」カード。依頼を受ける前に必ず見るものを、文字を読まなくても分かる形で出す。
    ///   ・所持金：コインの印と大きい金額
    ///   ・天気：絵（晴れの夜は月、雨・雪・霧・雨上がり）と名前、遊びへの効き方
    ///   ・燃料：E〜F の目盛り（少ないと黄 → 赤）と「26/40L」
    ///   ・損傷：横から見たトラックの絵（緑 → 黄 → 赤。デジタコと同じ色分け）と %
    ///   ・疲労：コーヒーカップ5つ（疲れるほど減る）と %
    ///   ・下の1行：会社の成績（信頼の★・人気のメーター・配送件数）
    /// GarageScene が画面を出すとき・修理などで値が変わったときに Show を呼ぶ。
    /// 組み立てはメニュー「デコトラ・レジェンド → 車庫の UI を作る」（GarageSceneBuilder.BuildStatusCard）。
    /// </summary>
    public class GarageStatusCard : MonoBehaviour
    {
        [Header("所持金")]
        [SerializeField] Text moneyText;

        [Header("天気")]
        [SerializeField] GameObject[] weatherIcons;   // WeatherKind の順（晴れ・雨・雨上がり・霧・雪）
        [SerializeField] Text weatherName;
        [SerializeField] Text weatherNote;

        [Header("燃料")]
        [SerializeField] Graphic[] fuelSegments;      // 左（E）から
        [SerializeField] Text fuelText;

        [Header("損傷")]
        [SerializeField] Graphic[] truckParts;
        [SerializeField] Text damageText;

        [Header("疲労")]
        [SerializeField] Graphic[] cups;              // 左から、本体と取っ手の組
        [SerializeField] Text fatigueText;

        [Header("会社の成績")]
        [SerializeField] Text trustStars;
        [SerializeField] Text trustText;
        [SerializeField] RectTransform popularityFill;
        [SerializeField] Text popularityText;
        [SerializeField] Text deliveriesText;

        [Header("色")]
        public Color good = new Color(0.29f, 0.89f, 0.48f, 1f);
        public Color caution = new Color(0.94f, 0.69f, 0.19f, 1f);
        public Color bad = new Color(1f, 0.3f, 0.25f, 1f);
        public Color empty = new Color(0.2f, 0.21f, 0.25f, 1f);
        public Color cupFull = new Color(0.91f, 0.69f, 0.29f, 1f);
        public Color value = Color.white;
        public Color rainColor = new Color(0.56f, 0.79f, 1f, 1f);

        [Header("会社の成績の目盛り")]
        [Tooltip("★1つぶんの信頼")]
        public int trustPerStar = 10;
        [Tooltip("人気のメーターがいっぱいになる値")]
        public int popularityFull = 100;

        /// <summary>燃料の残りがタンクのこの割合より少ないと黄色、さらに半分で赤。</summary>
        public const float LowFuelShare = 0.3f;

        /// <summary>今の状態を出す。</summary>
        public void Show(PlayerState s)
        {
            if (s == null) return;

            // ---- 所持金 ----
            if (moneyText != null)
            {
                moneyText.text = FlowUI.Yen(s.money);
                moneyText.color = s.money < 0 ? bad : new Color(1f, 0.85f, 0.35f, 1f);
            }

            // ---- 天気 ----
            int w = (int)s.weather;
            if (weatherIcons != null)
                for (int i = 0; i < weatherIcons.Length; i++)
                    if (weatherIcons[i] != null) weatherIcons[i].SetActive(i == w);
            if (weatherName != null)
            {
                weatherName.text = Weather.NameOf(s.weather);
                weatherName.color = s.raining ? rainColor : value;
            }
            if (weatherNote != null) weatherNote.text = WeatherNote(s.weather);

            // ---- 燃料 ----
            float tank = Mathf.Max(1f, s.TankLiters);
            float share = Mathf.Clamp01(s.fuel / tank);
            Color fc = share < LowFuelShare * 0.5f ? bad : share < LowFuelShare ? caution : good;
            if (fuelSegments != null)
            {
                int n = fuelSegments.Length;
                int lit = Mathf.CeilToInt(share * n - 0.001f);
                for (int i = 0; i < n; i++)
                    if (fuelSegments[i] != null) fuelSegments[i].color = i < lit ? fc : empty;
            }
            if (fuelText != null)
            {
                fuelText.text = s.fuel.ToString("F0") + "<size=18>/" + tank.ToString("F0") + "L</size>";
                fuelText.color = share < LowFuelShare ? fc : value;
            }

            // ---- 損傷（デジタコと同じ色分け）----
            Color tc = s.damage >= DriveMeters.EngineWarnDamage ? bad : s.damage >= 30f ? caution : good;
            if (truckParts != null) foreach (Graphic g in truckParts) if (g != null) g.color = tc;
            if (damageText != null)
            {
                damageText.text = s.damage.ToString("F0") + "%";
                damageText.color = s.damage >= 30f ? tc : value;
            }

            // ---- 疲労：カップ（20% ごとに1つ減る）----
            int full = Mathf.Clamp(Mathf.CeilToInt((100f - s.fatigue) / 20f - 0.001f), 0, 5);
            Color cupColor = s.fatigue >= Tuning.FatigueEffectStart ? bad : cupFull;
            if (cups != null)
                for (int i = 0; i < cups.Length; i++)
                    if (cups[i] != null) cups[i].color = i / 2 < full ? cupColor : empty;
            if (fatigueText != null)
            {
                fatigueText.text = s.fatigue.ToString("F0") + "%";
                fatigueText.color = s.fatigue >= Tuning.FatigueEffectStart ? bad : value;
            }

            // ---- 会社の成績 ----
            if (trustStars != null)
            {
                int stars = Mathf.Clamp(s.trust / Mathf.Max(1, trustPerStar), 0, 5);
                trustStars.text = "<color=#ffd24a>" + new string('★', stars) + "</color><color=#4a4d58>" + new string('★', 5 - stars) + "</color>";
            }
            if (trustText != null) trustText.text = s.trust.ToString();
            if (popularityFill != null)
            {
                float p = Mathf.Clamp01((float)s.Popularity / Mathf.Max(1, popularityFull));
                popularityFill.anchorMax = new Vector2(p, 1f);
            }
            if (popularityText != null) popularityText.text = s.Popularity.ToString();
            if (deliveriesText != null) deliveriesText.text = s.deliveries + "<size=18>件</size>";
        }

        /// <summary>天気の遊びへの効き方（短く）。</summary>
        static string WeatherNote(WeatherKind k)
        {
            switch (k)
            {
                case WeatherKind.Rain:
                case WeatherKind.Snow:
                    return "報酬 " + Tuning.RainRewardRate.ToString("F1") + "倍\n路面が滑る";
                case WeatherKind.Fog: return "見通しが悪い";
                case WeatherKind.AfterRain: return "路面が濡れている";
                default: return "走りやすい夜";
            }
        }
    }
}
