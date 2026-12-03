using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 段差・坂の入口。車高が足りない車は徐行しないと底を擦る。
    /// 速すぎると荷物が跳ねる。判定は TruckController 側で行う。
    /// </summary>
    public class BumpZone : MonoBehaviour
    {
        public string label = "段差";
        public float requiredClearance = 0.25f; // これより低い車高は徐行が必要
        public float lowCarSafeKmh = 10f;       // 低い車が安全に越えられる速度
        public float cargoSafeKmh = 30f;        // これより速いと荷物が跳ねる
        public float kick = 0.4f;               // 乗り越えたときの突き上げ (m/s)

        [System.NonSerialized] public float lastHitTime = -100f;
    }
}
