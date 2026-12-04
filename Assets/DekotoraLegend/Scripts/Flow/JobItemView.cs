using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>案件選択の一覧の1行（プレハブ JobItem）。中身は GarageScene が入れる。</summary>
    public class JobItemView : MonoBehaviour
    {
        public UnityEngine.UI.Text titleText;
        public UnityEngine.UI.Text detailText;
        public UnityEngine.UI.Text descriptionText;
        [Tooltip("人気が足りなくて受けられないときの説明")]
        public UnityEngine.UI.Text lockedText;
        public UnityEngine.UI.Button acceptButton;
    }
}
