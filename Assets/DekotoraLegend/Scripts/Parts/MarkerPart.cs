using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>荷台の横に足すマーカーランプの段。</summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/パーツ/マーカーランプ", fileName = "NewMarker", order = 40)]
    public class MarkerPart : CustomPart
    {
        public enum BulbColor { Amber, Red, Blue }

        [Header("見た目")]
        [Tooltip("足す段の数（1 は荷台の下、2 は下と上）")]
        [Range(1, 2)] public int rows = 1;
        [Tooltip("電球の色（電飾の色の設定と点灯パターンに従う）")]
        public BulbColor color = BulbColor.Amber;
        [Tooltip("電球の間隔 (m)")]
        [Range(0.15f, 0.8f)] public float spacing = 0.3f;

        void Reset() { category = PartCategory.Marker; }
    }
}
