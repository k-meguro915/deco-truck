using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>後輪の泥除け。</summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/パーツ/泥除け", fileName = "NewMudflap", order = 60)]
    public class MudflapPart : CustomPart
    {
        [Header("見た目")]
        public Color color = new Color(0.6f, 0.03f, 0.03f);
        [Tooltip("色の代わりに金華山（赤）の生地にする")]
        public bool kinkazan;

        void Reset() { category = PartCategory.Mudflap; }
    }
}
