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

        [Tooltip("「はじめる」ボタン。セーブがあるときは、1 回目の押下で上書きの確認を出す")]
        [SerializeField] UnityEngine.UI.Button startButton;

        float confirmUntil = -1f;      // この時刻まで、「はじめる」をもう一度押すとセーブを消してはじめる
        string startLabel;

        void Awake()
        {
            GameInput.MenuMode = true;
            bool has = SaveGame.Exists;
            if (continueButton != null)
            {
                continueButton.interactable = has;
                string at = has ? SaveGame.SavedAt : "";
                UnityEngine.UI.Text t = continueButton.GetComponentInChildren<UnityEngine.UI.Text>();
                if (t != null && !string.IsNullOrEmpty(at)) t.text = t.text + "<size=" + Mathf.RoundToInt(t.fontSize * 0.55f) + ">　" + at + "</size>";
            }
            if (has && continueButton != null) firstSelected = continueButton;   // セーブがあれば「続きから」を選んでおく
        }

        void Update()
        {
            if (confirmUntil > 0f && Time.unscaledTime > confirmUntil) SetStartConfirm(false);
        }

        UnityEngine.UI.Text StartText()
        {
            return startButton != null ? startButton.GetComponentInChildren<UnityEngine.UI.Text>() : null;
        }

        void SetStartConfirm(bool on)
        {
            UnityEngine.UI.Text t = StartText();
            if (t != null)
            {
                if (startLabel == null) startLabel = t.text;
                t.text = on ? "セーブを消してはじめる？（もう一度押す）" : startLabel;
            }
            confirmUntil = on ? Time.unscaledTime + 4f : -1f;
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
            // セーブがあるときは、もう一度押してもらってから消す（ボタンが無いときは確認なしで進む）
            if (SaveGame.Exists && StartText() != null && confirmUntil < 0f)
            {
                SetStartConfirm(true);
                return;
            }
            gm.StartNewGame();
            gm.GoTo(GameScenes.Opening);
        }

        /// <summary>続きから：自動セーブを読んで車庫へ。</summary>
        public void ContinueGame()
        {
            MainGameManager gm = MainGameManager.Instance;
            if (gm.Loading) return;
            if (!gm.LoadGame())
            {
                Debug.LogWarning("[TitleScene] セーブを読めませんでした。");
                if (continueButton != null) continueButton.interactable = false;
                return;
            }
            gm.GoTo(GameScenes.Garage);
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
