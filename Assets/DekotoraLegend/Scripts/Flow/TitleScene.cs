using UnityEngine;
using UnityEngine.EventSystems;

namespace DekotoraLegend
{
    /// <summary>
    /// タイトル画面（Title シーン）の進行役。画面そのものはシーンに置いた Canvas（TitleCanvas）の UI。
    /// ボタンの OnClick からここの StartGame / ContinueGame / QuitGame を呼ぶ（インスペクターで付け替えられる）。
    /// UI はメニュー「デコトラ・レジェンド → タイトル画面の UI を作る」で作れる。
    /// </summary>
    public class TitleScene : MonoBehaviour
    {
        [Tooltip("最初に選ばれているボタン（ゲームパッドやキーボードで選ぶときの開始位置）")]
        [SerializeField] UnityEngine.UI.Button firstSelected;
        [Tooltip("「続きから」ボタン。セーブが無いあいだは押せなくする")]
        [SerializeField] UnityEngine.UI.Button continueButton;

        void Awake()
        {
            GameInput.MenuMode = true;
            // セーブ・ロードはまだ無い
            if (continueButton != null) continueButton.interactable = false;
        }

        void Start()
        {
            if (firstSelected == null)
            {
                Debug.LogWarning("[TitleScene] タイトル画面の UI がありません。メニュー「デコトラ・レジェンド → タイトル画面の UI を作る」で作ってください。");
                return;
            }
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(firstSelected.gameObject);
        }

        /// <summary>はじめる：新しいプレイで、オープニング（Opening シーン）を通って車庫へ。</summary>
        public void StartGame()
        {
            MainGameManager gm = MainGameManager.Instance;
            if (gm.Loading) return;
            gm.NewGame();
            gm.GoTo(GameScenes.Opening);
        }

        /// <summary>続きから：セーブを入れたときに作る。</summary>
        public void ContinueGame()
        {
            Debug.Log("[TitleScene] 続きから（セーブは未実装）");
        }

        /// <summary>終わる。</summary>
        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
