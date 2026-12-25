using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// ショップと車庫のカスタマイズの、右上に畳んだ「場所」「向き」の動きと、向きごとのトラックの映し方。
    /// ボタンを押すと下に列が開く。もう一度押す・一覧に戻る・B・Esc で閉じる。並べ方は ShowroomLayout。
    /// </summary>
    public class ShowroomFold
    {
        readonly ShowroomLayout.Refs layout;
        readonly GameObject list;    // 左の一覧（ここに戻ったら列を閉じる）
        readonly bool shop;
        GameObject open;             // 開いている列（無ければ null）
        GarageView shownView;
        bool framed;

        public ShowroomFold(ShowroomLayout.Refs layout, GameObject list, bool shop)
        {
            this.layout = layout;
            this.list = list;
            this.shop = shop;
            if (layout.placeButton != null) layout.placeButton.onClick.AddListener(() => Toggle(layout.placeMenu));
            if (layout.viewButton != null) layout.viewButton.onClick.AddListener(() => Toggle(layout.viewMenu));
            Open(null);
        }

        void Toggle(GameObject menu)
        {
            if (open == menu) { Open(null); return; }
            Open(menu);
            ShowroomUI.SelectFirst(menu);
        }

        /// <summary>menu だけを出す（null なら全部閉じる）。</summary>
        void Open(GameObject menu)
        {
            open = menu;
            Set(layout.placeButton, layout.placeMenu);
            Set(layout.viewButton, layout.viewMenu);
        }

        void Set(Button button, GameObject menu)
        {
            bool on = menu != null && menu == open;
            if (menu != null) menu.SetActive(on);
            if (button != null) UiButtonSkin.SetOn(button, on);
        }

        /// <summary>B・Esc：列を開いていれば閉じて、元のボタンに戻す。開いていなければ false。</summary>
        public bool Back()
        {
            if (open == null) return false;
            Button b = open == layout.placeMenu ? layout.placeButton : layout.viewButton;
            Open(null);
            if (b != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(b.gameObject);
            return true;
        }

        /// <summary>選んでいるものが変わったとき：一覧に戻っていたら、列を閉じる。</summary>
        public void Selected(GameObject sel)
        {
            if (open != null && sel != null && list != null && sel.transform.IsChildOf(list.transform)) Open(null);
        }

        /// <summary>右上のボタンを出す・隠す（列はどちらでも閉じる）。</summary>
        public void Show(bool on)
        {
            if (layout.foldBar == null) return;
            layout.foldBar.SetActive(on);
            Open(null);
        }

        /// <summary>畳んである物か（UI を戻しても、出しっぱなしにしない）。</summary>
        public bool IsFolded(GameObject g)
        {
            return layout.foldBar != null && g != null && (g == layout.placeMenu || g == layout.viewMenu || g.name == "ViewHelpText");
        }

        /// <summary>場所のボタンの文字。</summary>
        public void SetPlace(string label)
        {
            if (layout.placeButton != null) ShowroomUI.SetButton(layout.placeButton, "場所：" + label, true);
        }

        /// <summary>画面を開き直したとき：次の Frame でもう一度映し方を決める。</summary>
        public void Reframe() { framed = false; }

        /// <summary>今の向きに合わせて、トラックが一覧のわきに大きく入るようにする。向きのボタンの文字も直す（毎フレーム呼んでよい）。</summary>
        public void Frame(ChaseCamera cam, ShowroomViewControl view, float basePitch)
        {
            if (cam == null || view == null || (framed && view.View == shownView)) return;
            framed = true;
            shownView = view.View;
            Vector3 f = ShowroomLayout.TruckFrame(shownView, shop);
            cam.garageWide = f.x;
            cam.garageShift = f.y;
            cam.garagePitch = basePitch + f.z;
            string name = shownView == GarageView.Side ? "横" : shownView == GarageView.Front ? "前" : shownView == GarageView.Rear ? "後ろ" : "上";
            if (layout.viewButton != null) ShowroomUI.SetButton(layout.viewButton, "向き：" + name, true);
        }

        /// <summary>開いた行のボタンを選ぶ（試着できればそれを、持っているパーツなら付け外しを）。選んだものを返す。</summary>
        public static GameObject SelectRowButton(PartItemView v)
        {
            Button b = v.subButton != null && v.subButton.gameObject.activeSelf ? v.subButton : v.actionButton;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(b.gameObject);
            return b.gameObject;
        }

        /// <summary>今選んでいるものが、この行の中か（行を移ると前の行のボタンは消えるので、選んでいる所も移すため）。</summary>
        public static bool HasSelection(PartItemView v)
        {
            GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return v != null && sel != null && sel.transform.IsChildOf(v.transform);
        }
    }
}
