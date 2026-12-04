#if ENABLE_INPUT_SYSTEM
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace DekotoraLegend
{
    /// <summary>
    /// 画面（uGUI）のゲームパッドの「決定」と「戻る」を、このゲームの決まりに合わせる。
    /// このゲームはボタンを位置で読み、右 = 決定（プロコンの A）、下 = 戻る（プロコンの B）。
    /// Input System の標準の UI 操作は 下 = 決定・右 = 戻る なので、シーンを読み込むたびに入れ替える。
    /// キーボードは Enter（テンキーの Enter も）で決定、Esc で戻る。
    /// 右スティックはカメラを回すのに使うので、UI の移動（Navigate）からは外す（左スティックと十字キーで動かす）。
    /// </summary>
    public static class UiPadButtons
    {
        static readonly HashSet<InputActionMap> done = new HashSet<InputActionMap>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            done.Clear();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (InputSystemUIInputModule m in Object.FindObjectsByType<InputSystemUIInputModule>(FindObjectsSortMode.None))
                Apply(m);
        }

        /// <summary>UI の決定・戻るの割り当てを入れ替える（同じ操作の組には1回だけ）。</summary>
        public static void Apply(InputSystemUIInputModule module)
        {
            InputAction submit = module.submit != null ? module.submit.action : null;
            InputAction cancel = module.cancel != null ? module.cancel.action : null;
            if (submit == null || cancel == null || submit.actionMap == null) return;
            InputActionMap map = submit.actionMap;
            if (!done.Add(map)) return;

            // 割り当てを足すときは、いったん止める必要がある
            bool wasEnabled = map.enabled;
            map.Disable();
            Rebind(submit, "*/{Submit}", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Gamepad>/buttonEast");
            Rebind(cancel, "*/{Cancel}", "<Keyboard>/escape", "<Gamepad>/buttonSouth");
            InputAction move = module.move != null ? module.move.action : null;
            if (move != null)
                for (int i = 0; i < move.bindings.Count; i++)
                    if (move.bindings[i].path != null && move.bindings[i].path.Contains("rightStick"))
                        move.ApplyBindingOverride(i, "");
            if (wasEnabled) map.Enable();
        }

        /// <summary>標準の割り当て（wildcard）を1つ目の割り当てに置き換え、残りを足す。</summary>
        static void Rebind(InputAction action, string wildcard, params string[] paths)
        {
            int index = -1;
            for (int i = 0; i < action.bindings.Count; i++)
                if (action.bindings[i].path == wildcard) { index = i; break; }
            if (index < 0) return;   // 自分で作った割り当てなら触らない
            action.ApplyBindingOverride(index, paths[0]);
            for (int i = 1; i < paths.Length; i++) action.AddBinding(paths[i]);
        }
    }
}
#endif
