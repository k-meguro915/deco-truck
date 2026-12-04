using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>エンジンのチューン。速度・加速・燃費はステータスの変化で、ここでは音を決める。</summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/パーツ/エンジン", fileName = "NewEngine", order = 70)]
    public class EnginePart : CustomPart
    {
        [Header("音")]
        [Tooltip("エンジン音の高さの倍率（1 が標準）")]
        [Range(0.6f, 1.6f)] public float soundPitch = 1f;
        [Tooltip("エンジン音の大きさの倍率（1 が標準）")]
        [Range(0f, 2f)] public float soundVolume = 1f;

        void Reset() { category = PartCategory.Engine; }
    }
}
