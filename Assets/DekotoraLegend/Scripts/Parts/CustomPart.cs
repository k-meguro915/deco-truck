using System;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>パーツがトラックのステータスをどれだけ変えるか（インスペクターで設定する）。</summary>
    [Serializable]
    public class PartStatModifiers
    {
        [Tooltip("最高速度の変化 (km/h)")]
        public float speedKmh;
        [Tooltip("エンジン出力（加速）の変化 (%)")]
        public float powerPercent;
        [Tooltip("ハンドリングの変化（点）")]
        public int handling;
        [Tooltip("重量の変化 (kg)")]
        public float massKg;
        [Tooltip("見た目（かっこよさ）の変化（点）。人気にも入る")]
        public int looks;
        [Tooltip("燃料タンク容量の変化 (L)")]
        public float tankLiters;
        [Tooltip("燃費の変化 (%)。+20 なら燃料の減りが 1/1.2 になる。-10 なら減りが早くなる")]
        public float fuelEconomyPercent;
        [Tooltip("鮮度の落ち方を抑える割合 (%)。65 なら落ちる速さが 35% になる")]
        [Range(0f, 100f)] public float coolPercent;

        [Header("車体の大きさ・コスト")]
        [Tooltip("車高の変化 (m)。マイナスで低くなり、段差や坂の入口で底を擦りやすくなる")]
        public float clearanceM;
        [Tooltip("車幅の変化 (m)。広いと工事の狭路で接触しやすい")]
        public float widthM;
        [Tooltip("1件ごとにかかる保安コスト（円）")]
        public int safetyCostPerJob;

        /// <summary>燃料の減り方の倍率（1 より小さいほど燃費が良い）。</summary>
        public float FuelUseMul { get { return 1f / Mathf.Max(0.1f, 1f + fuelEconomyPercent / 100f); } }
    }

    /// <summary>
    /// カスタマイズパーツ。アセット（右クリック → 作成 → デコトラ・レジェンド → パーツ）で作り、
    /// Resources/Parts フォルダに置くとゲームに出てくる。ファイル名がパーツの ID になる。
    /// 細かい設定のあるパーツ（ライト・ホーンなど）は、このクラスを継承したクラスで作る。
    /// </summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/パーツ/基本パーツ（エアロ・メッキ・サイド・タンクなど）", fileName = "NewPart", order = 0)]
    public class CustomPart : ScriptableObject
    {
        [Header("基本")]
        public string displayName = "新しいパーツ";
        public PartCategory category = PartCategory.Aero;
        [Tooltip("値段（円）。0 なら最初から持っている")]
        public int price;
        [Tooltip("同じカテゴリの中での並び順（小さいほど上）")]
        public int sortOrder;
        [TextArea(1, 3)] public string merit;
        [TextArea(1, 3)] public string demerit;

        [Header("ステータスの変化")]
        public PartStatModifiers stats = new PartStatModifiers();

        [Header("車体の部品の色（エアロ・メッキ・サイドだけ）")]
        [Tooltip("車体に付く部品（エアロ・メッキ・サイド）の色を下の色に変える。オフなら元の色のまま")]
        public bool tintBody;
        [Tooltip("部品の色（メッキは金・黒などのメッキの色になる）")]
        public Color bodyTint = Color.white;

        [Header("車体の部品の形（エアロ・メッキ・電飾・サイドだけ）")]
        [Tooltip("モデルの部品に足す形。Standard なら足さない（BodyShapeKit で組む）")]
        public BodyShape shape = BodyShape.Standard;

        /// <summary>パーツの ID（アセットのファイル名）。</summary>
        public string Id { get { return name; } }

        public bool IsFree { get { return price <= 0; } }

        /// <summary>ステータスへの効果を短い文にしたもの（例「速度+15km/h　燃費-17%」）。</summary>
        public virtual string EffectText
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                void Add(string s) { if (sb.Length > 0) sb.Append("　"); sb.Append(s); }
                PartStatModifiers s0 = stats;
                if (s0.speedKmh != 0f) Add("速度" + s0.speedKmh.ToString("+0;-0") + "km/h");
                if (s0.powerPercent != 0f) Add("加速" + s0.powerPercent.ToString("+0;-0") + "%");
                if (s0.handling != 0) Add("ハンドリング" + s0.handling.ToString("+0;-0"));
                if (s0.massKg != 0f) Add("重量" + s0.massKg.ToString("+0;-0") + "kg");
                if (s0.tankLiters != 0f) Add("燃料" + s0.tankLiters.ToString("+0;-0") + "L");
                if (s0.fuelEconomyPercent != 0f) Add("燃費" + s0.fuelEconomyPercent.ToString("+0;-0") + "%");
                if (s0.coolPercent != 0f) Add("鮮度の落ち方-" + s0.coolPercent.ToString("F0") + "%");
                if (s0.clearanceM != 0f) Add("車高" + (s0.clearanceM * 100f).ToString("+0;-0") + "cm");
                if (s0.widthM != 0f) Add("車幅" + (s0.widthM * 100f).ToString("+0;-0") + "cm");
                if (s0.safetyCostPerJob != 0) Add("保安コスト" + FlowUI.Yen(s0.safetyCostPerJob) + "/件");
                if (s0.looks != 0) Add("かっこよさ" + s0.looks.ToString("+0;-0"));
                return sb.ToString();
            }
        }

        protected virtual void OnValidate()
        {
            if (string.IsNullOrEmpty(displayName)) displayName = name;
        }
    }
}
