using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>バイザー（フロントガラスの上のひさし）。</summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/パーツ/バイザー", fileName = "NewVisor", order = 30)]
    public class VisorPart : CustomPart
    {
        public enum Finish { Chrome, BodyColor }

        [Header("見た目")]
        [Tooltip("仕上げ：メッキか、キャブと同じ色か")]
        public Finish finish = Finish.Chrome;
        [Tooltip("前に出る長さ (m)")]
        [Range(0.2f, 1f)] public float depth = 0.36f;
        [Tooltip("先端に電球を並べる")]
        public bool bulbs;

        void Reset() { category = PartCategory.Visor; }
    }
}
