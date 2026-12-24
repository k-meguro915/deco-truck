using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 車種（荷台の長さ違いの大型と、4t）。付けると、トラックのモデルが Resources の modelName に替わる。
    /// モデルは Tools/make_dekotora_types.py で作る（キャブは同じで、荷台の中ほどだけを伸び縮みさせたもの）。
    /// 4t（truckClass = Medium4t）は Tools/make_truck4t.py で作る別のモデルで、寸法・車輪の数・運転席の位置も違う（MapPoint4t）。
    /// extendM はそのスクリプトの数字と同じにする。後ろの車輪・当たり判定・荷台に付く部品の位置はこの数字から求める。
    /// </summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/パーツ/車種", fileName = "NewTruckType", order = 5)]
    public class TruckTypePart : CustomPart
    {
        /// <summary>伸び縮みさせる範囲（Unity の z、m）。make_dekotora_types.py の ZF・ZR と同じ。</summary>
        public const float ZFront = 2.95f;
        public const float ZRear = -1.55f;

        /// <summary>車の大きさ。Large は大型（後ろ2軸・6輪の扱い）、Medium4t は 4t（後ろ1軸・4輪）。</summary>
        public enum TruckClass { Large = 0, Medium4t = 1 }

        [Header("車種")]
        [Tooltip("車の大きさ。4t は寸法・車輪・運転席の位置が大型と違う")]
        public TruckClass truckClass = TruckClass.Large;
        [Tooltip("キャブの色を選んでいないとき（ガレージの色が最初の赤のまま）、この車種の色で塗る")]
        public bool ownPaint;
        public Color cabPaint = new Color(0.02f, 0.07f, 0.4f);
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

        // ---- 4t：大型の寸法で決めてある位置を、4t の車体に写す（make_truck4t.py の寸法に合わせた対応表）----
        static readonly float[] ZL = { -6.2f, -5.07f, 3.05f, 3.25f, 5.05f, 5.45f, 6.2f }, ZM = { -5.0f, -4.02f, 2.08f, 2.24f, 3.97f, 4.3f, 4.95f };
        static readonly float[] ZLow = { -6.2f, -5.07f, -4.45f, -1.7f, 2.7f, 3.25f, 5.05f, 5.45f, 6.2f }, ZMow = { -5.0f, -4.02f, -2.3f, -1.12f, 1.86f, 2.24f, 3.97f, 4.3f, 4.95f };
        static readonly float[] YCabL = { 0f, 0.3f, 0.9f, 1.5f, 2.06f, 2.94f, 3.15f, 3.6f, 4.2f }, YCabM = { 0f, 0.28f, 0.75f, 1.17f, 1.5f, 2.2f, 2.5f, 2.98f, 3.45f };
        static readonly float[] YBoxL = { 0f, 0.5f, 1.1f, 1.25f, 3.65f, 4.1f }, YBoxM = { 0f, 0.45f, 0.95f, 1.05f, 3.2f, 3.6f };

        static float Table(float[] a, float[] b, float x)
        {
            int n = a.Length;
            if (x <= a[0]) return b[0] + (x - a[0]);
            for (int i = 1; i < n; i++)
                if (x <= a[i]) return Mathf.Lerp(b[i - 1], b[i], (x - a[i - 1]) / (a[i] - a[i - 1]));
            return b[n - 1] + (x - a[n - 1]);
        }

        /// <summary>標準の大型での位置（トラックのローカル座標）を、4t の車体の位置に写す。</summary>
        public static Vector3 MapPoint4t(Vector3 p)
        {
            float z = p.y < 1.2f ? Table(ZLow, ZMow, p.z) : Table(ZL, ZM, p.z);
            float y = p.z > 3.1f ? Table(YCabL, YCabM, p.y) : Table(YBoxL, YBoxM, p.y);
            return new Vector3(p.x * 0.9f, y, z);
        }

        void Reset() { category = PartCategory.Chassis; }
    }
}
