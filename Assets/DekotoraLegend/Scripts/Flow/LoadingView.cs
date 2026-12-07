using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 車庫の積み込み画面の絵とメーター（選んだ積み方が、トラックの絵ですぐ分かるようにする）：
    ///   ・上：依頼の札（件名・届け先・納期・重さ・壊れやすさ・報酬）
    ///   ・トラックの横からの絵：荷台の箱が「後ろ寄り・中央・前寄り」の位置へ動き、下に重心の印と前輪・後輪の荷重の割合
    ///   ・「曲がりやすさ」「坂道の強さ」の5段のメーター
    ///   ・固定ベルト：使うと箱に赤いベルトが掛かり、払った後の所持金を出す
    ///   ・出発前の確認：燃料（少ないと赤）と疲労
    /// 切り替えのボタン（トグル）と出発のボタンは GarageScene のもの。GarageScene の RefreshLoading が Show を呼ぶ。
    /// 組み立てはメニュー「車庫の UI を作る」（GarageSceneBuilder.BuildLoadingPanel）。
    /// </summary>
    public class LoadingView : MonoBehaviour
    {
        [Header("依頼の札")]
        [SerializeField] Text jobTitle;
        [SerializeField] Text jobReward;
        [SerializeField] Text jobDest;
        [SerializeField] Text jobTime;
        [SerializeField] Text jobWeight;
        [SerializeField] Text jobFragility;

        [Header("トラックの絵")]
        [SerializeField] RectTransform cargo;          // 荷台の箱（まとめて左右に動かす）
        [SerializeField] GameObject belts;             // 固定ベルト
        [SerializeField] RectTransform cgMarker;       // 重心の印
        [SerializeField] Text frontLoadText;
        [SerializeField] Text rearLoadText;

        [Header("効き方のメーター")]
        [SerializeField] Graphic[] steerSegments;
        [SerializeField] Graphic[] hillSegments;

        [Header("固定ベルト・出発前の確認")]
        [SerializeField] Text moneyText;
        [SerializeField] Text fuelText;
        [SerializeField] Text fatigueText;

        [Header("積み方ごとの見せ方（前寄り・中央・後ろ寄り の順）")]
        [Tooltip("箱を動かす量（右が前）")]
        public float[] cargoShift = { 110f, 0f, -110f };
        [Tooltip("前輪にかかる荷重の割合（%）の目安")]
        public int[] frontLoad = { 60, 45, 30 };
        [Tooltip("曲がりやすさ（1〜5）")]
        public int[] steer = { 5, 4, 2 };
        [Tooltip("坂道の強さ（1〜5）")]
        public int[] hill = { 2, 4, 5 };

        [Header("色")]
        public Color segOn = new Color(0.55f, 0.78f, 1f, 1f);
        public Color segOff = new Color(0.22f, 0.24f, 0.3f, 1f);
        public Color warn = new Color(1f, 0.4f, 0.33f, 1f);
        public Color value = Color.white;

        Vector2 cargoHome, cgHome;
        bool homeKnown;

        public void Show(JobDef j, PlayerState s, LoadBalance balance, bool strapped)
        {
            if (j == null || s == null) return;
            if (!homeKnown)
            {
                homeKnown = true;
                if (cargo != null) cargoHome = cargo.anchoredPosition;
                if (cgMarker != null) cgHome = cgMarker.anchoredPosition;
            }

            // ---- 依頼の札 ----
            if (jobTitle != null) jobTitle.text = j.name;
            if (jobReward != null) jobReward.text = FlowUI.Yen(j.reward);
            if (jobDest != null) jobDest.text = j.highway ? j.destLabel : Destinations.Name(j.destination);
            if (jobTime != null) jobTime.text = "納期 " + FlowUI.Time(j.timeLimitSec);
            if (jobWeight != null) jobWeight.text = j.cargoName + " " + (j.cargoKg / 1000f).ToString("F1") + "t";
            if (jobFragility != null)
                jobFragility.text = "<color=#" + ColorUtility.ToHtmlStringRGB(JobDetailView.FragilityColor(j.fragility)) + ">"
                    + JobDetailView.Dots(JobDetailView.FragilityLevel(j.fragility)) + "</color> " + FlowUI.Fragility(j.fragility);

            // ---- 積み方 ----
            int b = Mathf.Clamp((int)balance, 0, 2);
            float shift = At(cargoShift, b);
            if (cargo != null) cargo.anchoredPosition = cargoHome + new Vector2(shift, 0f);
            if (cgMarker != null) cgMarker.anchoredPosition = cgHome + new Vector2(shift, 0f);
            int f = Mathf.RoundToInt(At(frontLoad, b));
            if (frontLoadText != null) frontLoadText.text = "前輪 " + f + "%";
            if (rearLoadText != null) rearLoadText.text = "後輪 " + (100 - f) + "%";
            Meter(steerSegments, Mathf.RoundToInt(At(steer, b)));
            Meter(hillSegments, Mathf.RoundToInt(At(hill, b)));

            // ---- 固定ベルト ----
            if (belts != null) belts.SetActive(strapped);
            if (moneyText != null)
            {
                bool short_ = strapped && s.money < Tuning.StrapPrice;
                moneyText.text = strapped
                    ? "所持金 " + FlowUI.Yen(s.money) + " → " + FlowUI.Yen(s.money - Tuning.StrapPrice) + (short_ ? "　足りない" : "")
                    : "所持金 " + FlowUI.Yen(s.money) + "（そのまま）";
                moneyText.color = short_ ? warn : UnityEngine.Color.Lerp(value, Color.gray, 0.25f);
            }

            // ---- 出発前の確認 ----
            bool low = s.fuel < 8f;
            if (fuelText != null)
            {
                fuelText.text = "燃料 " + s.fuel.ToString("F0") + "/" + s.TankLiters.ToString("F0") + "L" + (low ? "　ガス欠に注意" : "");
                fuelText.color = low ? warn : value;
            }
            if (fatigueText != null)
            {
                bool tired = s.fatigue >= Tuning.FatigueEffectStart;
                fatigueText.text = "疲労 " + s.fatigue.ToString("F0") + "%" + (tired ? "　休憩したほうがいい" : "");
                fatigueText.color = tired ? warn : value;
            }
        }

        void Meter(Graphic[] segs, int n)
        {
            if (segs == null) return;
            for (int i = 0; i < segs.Length; i++)
                if (segs[i] != null) segs[i].color = i < n ? segOn : segOff;
        }

        static float At(float[] a, int i) { return a != null && i < a.Length ? a[i] : 0f; }
        static float At(int[] a, int i) { return a != null && i < a.Length ? a[i] : 0f; }
    }
}
