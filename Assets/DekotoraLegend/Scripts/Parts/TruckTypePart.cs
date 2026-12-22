using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 車種（荷台の長さ違いの大型）。付けると、トラックのモデルが Resources の modelName に替わる。
    /// モデルは Tools/make_dekotora_types.py で作る（キャブは同じで、荷台の中ほどだけを伸び縮みさせたもの）。
    /// extendM はそのスクリプトの数字と同じにする。後ろの車輪・当たり判定・荷台に付く部品の位置はこの数字から求める。
    /// </summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/パーツ/車種", fileName = "NewTruckType", order = 5)]
    public class TruckTypePart : CustomPart
    {
        /// <summary>伸び縮みさせる範囲（Unity の z、m）。make_dekotora_types.py の ZF・ZR と同じ。</summary>
        public const float ZFront = 2.95f;
        public const float ZRear = -1.55f;

        [Header("車種")]
        [Tooltip("Resources に置いたモデルの名前（拡張子なし）。標準は DekotoraTruck")]
        public string modelName = "DekotoraTruck";
        [Tooltip("標準の大型より荷台が何 m 長いか（マイナスは短い）。make_dekotora_types.py の数字と同じにする")]
        public float extendM;

        /// <summary>標準の大型の z を、この車種の z に写す。</summary>
        public float MapZ(float z) { return Map(z, extendM); }

        /// <summary>標準の大型の z を、荷台を extend m 伸ばした車種の z に写す（make_dekotora_types.py の map_z と同じ式）。</summary>
        public static float Map(float z, float extend)
        {
            if (z >= ZFront) return z;
            if (z <= ZRear) return z - extend;
            float k = (ZFront - ZRear + extend) / (ZFront - ZRear);
            return ZFront + (z - ZFront) * k;
        }

        void Reset() { category = PartCategory.Chassis; }
    }
}
