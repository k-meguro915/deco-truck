using UnityEngine;
using UnityEngine.EventSystems;

namespace DekotoraLegend
{
    /// <summary>
    /// パーツ一覧の1行（プレハブ。車庫は UI/Garage/PartItem、ショップは UI/Shop/ShopPartRow）。
    /// 中身は GarageScene・ShopScene が入れる。マウスを乗せると Hovered で知らせる（ショップで説明を広げるため）。
    /// </summary>
    public class PartItemView : MonoBehaviour, IPointerEnterHandler
    {
        public UnityEngine.UI.Text nameText;
        [Tooltip("ステータスの増減")]
        public UnityEngine.UI.Text effectText;
        [Tooltip("メリット・デメリット（ショップでは選んだ行だけ出す）")]
        public UnityEngine.UI.Text meritText;
        [Tooltip("車庫：装着・外す　ショップ：購入・装着・外す")]
        public UnityEngine.UI.Button actionButton;
        [Tooltip("ショップだけ：試着する・試着をやめる（車庫では空でよい）")]
        public UnityEngine.UI.Button subButton;
        [Tooltip("ショップだけ：選んでいる行の目印（背景など。空でよい）")]
        public UnityEngine.UI.Graphic highlight;

        // ---- 細い行（ShowroomLayout.SlimRow が作ったときに入れる）----
        /// <summary>名前の右の、値段（持っていれば「所有」など）。</summary>
        [System.NonSerialized] public UnityEngine.UI.Text priceText;
        /// <summary>選んでいる行だけ出す、「試着」「買う」の並び。</summary>
        [System.NonSerialized] public GameObject buttonRow;
        /// <summary>ボタンの出ていない行を、パッド・矢印キーで選ぶためのもの。</summary>
        [System.NonSerialized] public UnityEngine.UI.Selectable rowSelectable;

        public event System.Action<PartItemView> Hovered;

        public void OnPointerEnter(PointerEventData e) { if (Hovered != null) Hovered(this); }
    }
}
