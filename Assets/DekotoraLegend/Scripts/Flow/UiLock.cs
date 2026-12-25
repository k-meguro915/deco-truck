using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 条件が合わなくて今は押せないボタン（お金が足りない・もう満タンなど）。
    /// 選ぶこと（フォーカス）はでき、決定・クリックだけが効かない。暗い見た目は UiButtonSkin が付ける。
    /// Button.interactable を false にすると選ぶこともできなくなり、選んでいた最中なら選択が別のボタンへ飛ぶので、
    /// 条件で押せなくなるボタンには interactable ではなくこれを使う（UiLock.Set）。
    /// 押せない間は Button.onClick を空の物に差し替えてあるので、呼び先は Set より前に登録しておくこと。
    /// </summary>
    [DisallowMultipleComponent]
    public class UiLock : MonoBehaviour
    {
        Button button;
        Button.ButtonClickedEvent action;   // 押せるようになったら戻す呼び先
        bool locked;

        public static void Set(Button b, bool locked)
        {
            if (b == null) return;
            b.interactable = true;
            UiLock l = b.GetComponent<UiLock>();
            if (l == null)
            {
                if (!locked) return;
                l = b.gameObject.AddComponent<UiLock>();
                l.button = b;
            }
            if (l.locked == locked) return;
            l.locked = locked;
            if (locked)
            {
                l.action = l.button.onClick;
                l.button.onClick = new Button.ButtonClickedEvent();
            }
            else l.button.onClick = l.action;
        }

        public static bool IsLocked(Component c)
        {
            UiLock l;
            return c != null && c.TryGetComponent(out l) && l.locked;
        }
    }
}
