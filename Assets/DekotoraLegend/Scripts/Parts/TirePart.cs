using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>タイヤ。ハンドリングの点数とは別に、実際のタイヤの食いつき（グリップ）を変える。</summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/パーツ/タイヤ", fileName = "NewTires", order = 80)]
    public class TirePart : CustomPart
    {
        [Header("タイヤ")]
        [Tooltip("グリップの倍率（1 が標準。雨の夜はこれにさらに雨の倍率がかかる）")]
        [Range(0.5f, 1.6f)] public float grip = 1.15f;

        void Reset() { category = PartCategory.Tires; }
    }
}
