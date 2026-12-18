using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 車種カテゴリ（データアセット）。TrafficCar の基本ステータスに、車種ごとの補正（倍率）をかける。
    /// どのモデルの車がこのカテゴリになるかは models に書く。
    /// アセットは Resources/Traffic/Categories に置く（TrafficCatalog が読む）。
    /// </summary>
    [CreateAssetMenu(menuName = "DekotoraLegend/Traffic/Vehicle Category", fileName = "VehicleCategory")]
    public class VehicleCategory : ScriptableObject
    {
        [Tooltip("ID（英数字）")]
        public string id = "standard";
        [Tooltip("表示名")]
        public string displayName = "乗用車";
        [Tooltip("このカテゴリになる車のモデル名（Car_Sedan など）")]
        public string[] models = new string[0];
        [Tooltip("この車種に決まった色（タクシー・バスなど）。空なら交通の顔ぶれ（TrafficProfile）の色から選ぶ")]
        public Color[] paintColors = new Color[0];

        [Header("走り（基本ステータスへの倍率）")]
        [Tooltip("巡航の速さ")]
        public float speedMul = 1f;
        [Tooltip("加速の強さ")]
        public float accelMul = 1f;
        [Tooltip("ブレーキの強さ（ふだんの減速・急ブレーキの両方）")]
        public float decelMul = 1f;
        [Tooltip("重さ")]
        public float massMul = 1f;

        [Header("車の操作（基本ステータスへの倍率）")]
        [Tooltip("止まるときに空ける車間（大きい車ほど長め）")]
        public float stopDistanceMul = 1f;
        [Tooltip("車線変更にかける時間（大きい車ほどゆっくり）")]
        public float laneChangeTimeMul = 1f;
        [Tooltip("前の車を追い越しにいく気になりやすさ")]
        public float overtakeMul = 1f;
        [Tooltip("追い越しの後に左の車線へ戻りやすさ")]
        public float keepLeftMul = 1f;
    }
}
