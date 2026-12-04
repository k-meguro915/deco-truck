using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>ヤンキーホーン。屋根に並ぶラッパの数と、鳴らす音を決める。</summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/パーツ/ヤンキーホーン", fileName = "NewHorn", order = 20)]
    public class HornPart : CustomPart
    {
        [Header("見た目")]
        [Tooltip("屋根に並ぶラッパの数")]
        [Range(1, 8)] public int trumpetCount = 2;

        [Header("音")]
        [Tooltip("鳴らす音（ループ再生する）。空ならラッパの数に合わせた和音をプログラムで作る")]
        public AudioClip sound;
        [Range(0f, 1f)] public float volume = 0.45f;
        [Range(0.5f, 2f)] public float pitch = 1f;

        void Reset() { category = PartCategory.Horn; }
    }
}
