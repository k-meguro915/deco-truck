using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Selectable = UnityEngine.UI.Selectable;
using Navigation = UnityEngine.UI.Navigation;

namespace DekotoraLegend
{
    /// <summary>
    /// 設定画面（タイトル・車庫・走行の一時停止から開く、同じプレハブ UI/Settings/SettingsPanel）。
    /// 項目の行（SettingsSliderRow）は Items の下に並べる。値は動かしたときに変わり、閉じるときに保存する。
    /// Esc（パッドは B）でも閉じる。閉じたら、開く前に選んでいたボタンに戻す。
    /// 画面は「シーンツール → 設定画面」または各シーンの「UI を作る」で作る。
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        [Tooltip("項目の行を並べる場所")]
        [SerializeField] RectTransform items;
        [SerializeField] UnityEngine.UI.Button closeButton;

        GameObject returnTo;
        static int closedFrame = -1;

        /// <summary>項目の行を並べる場所。</summary>
        public RectTransform Items { get { return items; } }

        /// <summary>設定画面が開いているか。</summary>
        public static bool IsOpen { get; private set; }

        /// <summary>
        /// Esc・B を、後ろの画面（一時停止など）が使ってはいけないとき（開いている間と、それで閉じたフレーム）。
        /// </summary>
        public static bool BlocksBack { get { return IsOpen || Time.frameCount == closedFrame; } }

        public void Open()
        {
            if (IsOpen && gameObject.activeSelf) return;
            returnTo = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            IsOpen = true;
            foreach (SettingsSliderRow r in GetComponentsInChildren<SettingsSliderRow>(true)) r.Refresh();
            List<Selectable> chain = LinkNavigation();
            if (EventSystem.current != null && chain.Count > 0) EventSystem.current.SetSelectedGameObject(chain[0].gameObject);
        }

        public void Close()
        {
            if (!gameObject.activeSelf) return;
            KeyConfigPanel kc = GetComponentInChildren<KeyConfigPanel>(true);
            if (kc != null && kc.gameObject.activeSelf) kc.Close();
            GameSettings.Save();
            gameObject.SetActive(false);
            closedFrame = Time.frameCount;
            if (EventSystem.current != null && returnTo != null && returnTo.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(returnTo);
            returnTo = null;
        }

        /// <summary>はじめの値に戻す（ボタンを置いたとき用）。</summary>
        public void ResetToDefaults()
        {
            GameSettings.ResetAll();
            foreach (SettingsSliderRow r in GetComponentsInChildren<SettingsSliderRow>(true)) r.Refresh();
        }

        void Update()
        {
            if (KeyConfigPanel.IsOpen || Time.frameCount == KeyConfigPanel.ClosedFrame) return;   // 操作の割り当ての画面が、戻る・取り消しを受ける
            if (GameInput.PausePressed || GameInput.MenuBackPressed) Close();
        }

        void OnDisable()
        {
            if (IsOpen) closedFrame = Time.frameCount;
            IsOpen = false;
            GameSettings.Save();
        }

        /// <summary>
        /// 上下の選択を、この画面の中だけで回るようにする（後ろの画面のボタンへ抜けないように）。
        /// スライダーの左右は値を変える。戻り値は上から順の選べるもの。
        /// </summary>
        List<Selectable> LinkNavigation()
        {
            List<Selectable> chain = new List<Selectable>();
            foreach (Selectable s in GetComponentsInChildren<Selectable>(false))
                if (s.interactable && s.navigation.mode != Navigation.Mode.None) chain.Add(s);
            for (int i = 0; i < chain.Count; i++)
            {
                Navigation n = new Navigation { mode = Navigation.Mode.Explicit };
                n.selectOnUp = chain[(i - 1 + chain.Count) % chain.Count];
                n.selectOnDown = chain[(i + 1) % chain.Count];
                chain[i].navigation = n;
            }
            return chain;
        }
    }
}
