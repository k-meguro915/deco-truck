using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>大型ライト・電飾。ヘッドライトの明るさと届く距離、電飾の光り方を決める。</summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/パーツ/ライト・電飾", fileName = "NewLight", order = 10)]
    public class LightPart : CustomPart
    {
        [Header("ライト")]
        [Tooltip("ヘッドライトの明るさ（付けていないときは 60）")]
        public float headlightIntensity = 90f;
        [Tooltip("ヘッドライトが届く距離 (m)（付けていないときは 80）")]
        public float headlightRange = 110f;

        [Header("電飾")]
        [Tooltip("電飾の球の光る強さ（1 が標準）")]
        [Range(0.2f, 3f)] public float bulbGlow = 1f;
        [Tooltip("電飾がまわりを照らす光の強さ（1 が標準）")]
        [Range(0f, 3f)] public float glowLight = 1f;

        void Reset() { category = PartCategory.DecoLights; }
    }
}
