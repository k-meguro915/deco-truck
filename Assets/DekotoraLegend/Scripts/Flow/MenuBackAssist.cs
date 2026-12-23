using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using Button = UnityEngine.UI.Button;

namespace DekotoraLegend
{
    /// <summary>
    /// すべてのメニューの「戻る」の操作補助（ゲームパッドのキャンセル＝B）。
    ///   ・戻るボタン以外を選んでいるとき：その画面の戻るボタン（「戻る」「閉じる」「ハブに戻る」「走行に戻る」など）を選ぶ
    ///   ・戻るボタンを選んでいるとき：そのボタンを押す（B を 2 回で戻れる）
    /// 「その画面」は、選んでいるものの親を上へたどり、最初に戻るボタンが見つかった所。
    /// 戻るボタンは名前で見分ける（BackNames）。名前の違うボタンを戻るボタンにしたいときは MenuBackTarget を付ける。
    /// 画面ごとに別の動きにしたいとき（依頼の「受ける」で B なら、依頼の行へ戻るなど）は Override に登録する。
    /// ここで B を使ったフレームは、GameInput.MenuBackPressed が false になる（各画面の B の処理と二重に動かないように）。
    /// キーボードの Esc は今までどおり各画面が受ける（一時停止の Esc などと重ならないように）。
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class MenuBackAssist : MonoBehaviour
    {
        /// <summary>戻るボタンとみなす名前（ビルダーが付ける名前）。</summary>
        static readonly HashSet<string> BackNames = new HashSet<string>
        {
            "BackButton", "BackToGarageButton", "BackToHubButton", "BackToJobsButton", "BackToPrepButton", "CloseButton", "ResumeButton",
        };

        /// <summary>画面ごとの B の動き。選んでいるものを受け取り、自分で処理したら true を返す。</summary>
        public static event Func<GameObject, bool> Override;

        /// <summary>B をここで使ったフレーム。</summary>
        public static int HandledFrame { get; private set; } = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (FindAnyObjectByType<MenuBackAssist>() != null) return;
            GameObject go = new GameObject("MenuBackAssist");
            go.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(go);
            go.AddComponent<MenuBackAssist>();
        }

        void Update()
        {
            if (!CancelPressed() || !GameInput.MenuMode || KeyConfigPanel.Capturing || EventSystem.current == null) return;
            GameObject sel = EventSystem.current.currentSelectedGameObject;
            if (sel == null || !sel.activeInHierarchy) return;
            if (Override != null)
                foreach (Delegate d in Override.GetInvocationList())
                    if (((Func<GameObject, bool>)d)(sel)) { HandledFrame = Time.frameCount; return; }
            Button back = FindBack(sel.transform);
            if (back == null) return;
            HandledFrame = Time.frameCount;
            if (back.gameObject == sel) back.onClick.Invoke();
            else EventSystem.current.SetSelectedGameObject(back.gameObject);
        }

        static bool CancelPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return InputBindings.ControlDown("buttonSouth");   // すべてのパッドをまとめて読む
#else
            return false;
#endif
        }

        /// <summary>選んでいるものから親をたどり、最初に見つかった戻るボタン（見えていて押せるもの）。</summary>
        public static Button FindBack(Transform from)
        {
            for (Transform t = from; t != null; t = t.parent)
            {
                if (IsBack(t.GetComponent<Button>())) return t.GetComponent<Button>();
                foreach (Button b in t.GetComponentsInChildren<Button>(false))
                    if (IsBack(b)) return b;
            }
            return null;
        }

        static bool IsBack(Button b)
        {
            if (b == null || !b.isActiveAndEnabled || !b.interactable) return false;
            return BackNames.Contains(b.name) || b.GetComponent<MenuBackTarget>() != null;
        }
    }
}
