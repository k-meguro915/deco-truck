using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>行灯の上のスポットライト。行灯（ライト・電飾）を付けていないときは出ない。</summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/パーツ/スポットライト", fileName = "NewSpotlight", order = 50)]
    public class SpotlightPart : CustomPart
    {
        [Header("見た目")]
        [Tooltip("灯の数")]
        [Range(1, 6)] public int lampCount = 2;
        public Color lensColor = new Color(1f, 0.95f, 0.8f);
        [Tooltip("レンズの光る強さ")]
        [Range(0f, 12f)] public float lensGlow = 4f;

        void Reset() { category = PartCategory.Spotlight; }
    }
}
