using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>出口を通り過ぎた先や、JCT の間違った方の道に置く判定。ここに入ると配送失敗になる。</summary>
    public class MissZone : MonoBehaviour
    {
        /// <summary>失敗の理由（空なら「出口を通り過ぎた」）。</summary>
        public string reason = "";

        /// <summary>トラックが入った判定の理由（MissedExit と一緒に TruckController が覚える）。</summary>
        public static string Reason(string r)
        {
            return string.IsNullOrEmpty(r) ? "出口を通り過ぎた。次の出口は30km先…" : r;
        }
    }
}
