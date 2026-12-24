using UnityEngine;
using UnityEngine.EventSystems;

namespace DekotoraLegend
{
    /// <summary>
    /// タイトル画面（Title シーン）の進行役。画面そのものはシーンに置いた Canvas（TitleCanvas）の UI。
    /// ボタンの OnClick からここの StartGame / ContinueGame / QuitGame を呼ぶ（インスペクターで付け替えられる）。
    /// UI は「シーンツール → タイトル → UI を作る」で作れる。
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
            if (!Baked()) RestyleTitle();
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

        /// <summary>見た目と配置を、シーンに書き込んであるか。</summary>
        static bool Baked()
        {
            foreach (UiBaked b in FindObjectsByType<UiBaked>(FindObjectsSortMode.None)) if (b.title) return true;
            return false;
        }

        /// <summary>
        /// タイトルの見た目を整える（シーンの UI はそのまま、色・余白・副題だけを足す）。
        /// ふだんは UiDesignBaker がシーンに書き込んでおく。書き込んでいないときだけ、再生時に呼ぶ。
        /// ボタンは濃紺に赤の左帯、選択・ホバーで赤く光る。副題はタイトルの下に置く。
        /// </summary>
        public void RestyleTitle()
        {
            BuildCover();
            UnityEngine.UI.Button[] buttons = FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None);
            buttons = System.Array.FindAll(buttons, x => x.GetComponentInParent<SettingsPanel>(true) == null);   // 設定画面の中は動かさない
            string[] order = { "はじめる", "続きから", "設定", "終わる" };
            System.Array.Sort(buttons, (a, b) => OrderOf(a, order).CompareTo(OrderOf(b, order)));
            for (int i = 0; i < buttons.Length; i++)
            {
                UnityEngine.UI.Button b = buttons[i];
                if (b == null) continue;
                // 左側に縦に並べる（右側は表紙のデコトラを見せる）。
                // 親のレイアウトに上書きされないよう、Canvas 直下へ移す
                Canvas canvas = b.GetComponentInParent<Canvas>();
                if (canvas != null && b.transform.parent != canvas.transform)
                    b.transform.SetParent(canvas.transform, false);
                RectTransform brt = b.transform as RectTransform;
                if (brt != null)
                {
                    brt.anchorMin = brt.anchorMax = new Vector2(0f, 0.5f);
                    brt.pivot = new Vector2(0f, 0.5f);
                    brt.anchoredPosition = new Vector2(110f, 40f - i * 96f);
                    brt.sizeDelta = new Vector2(430f, 74f);
                }
                UnityEngine.UI.Text bt = b.GetComponentInChildren<UnityEngine.UI.Text>(true);
                if (bt != null)
                {
                    bt.alignment = TextAnchor.MiddleLeft;
                    bt.fontSize = 34;   // 全ボタン同じ大きさにそろえる
                    RectTransform trt = bt.transform as RectTransform;
                    if (trt != null) { trt.offsetMin = new Vector2(36f, 0f); trt.offsetMax = new Vector2(-16f, 0f); }
                }
                UnityEngine.UI.ColorBlock colors = b.colors;
                colors.normalColor = new Color(0.1f, 0.12f, 0.2f, 0.96f);
                colors.highlightedColor = new Color(0.45f, 0.08f, 0.1f, 1f);
                colors.selectedColor = new Color(0.45f, 0.08f, 0.1f, 1f);
                colors.pressedColor = new Color(0.75f, 0.12f, 0.14f, 1f);
                colors.disabledColor = new Color(0.08f, 0.09f, 0.12f, 0.55f);
                colors.fadeDuration = 0.08f;
                b.colors = colors;
                RectTransform rt = b.transform as RectTransform;
                if (rt != null && rt.Find("Accent") == null)
                {
                    GameObject accent = new GameObject("Accent", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                    RectTransform ar = accent.GetComponent<RectTransform>();
                    ar.SetParent(rt, false);
                    ar.anchorMin = new Vector2(0f, 0f);
                    ar.anchorMax = new Vector2(0f, 1f);
                    ar.pivot = new Vector2(0f, 0.5f);
                    ar.anchoredPosition = Vector2.zero;
                    ar.sizeDelta = new Vector2(8f, 0f);
                    UnityEngine.UI.Image img = accent.GetComponent<UnityEngine.UI.Image>();
                    img.color = new Color(0.92f, 0.22f, 0.2f, 1f);
                    img.raycastTarget = false;
                }
            }

            UnityEngine.UI.Text title = null;
            foreach (UnityEngine.UI.Text t in FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None))
                if (t != null && t.text != null && t.text.Contains("デコトラ")) { title = t; break; }
            if (title == null || title.transform.parent == null) return;
            // ロゴ：左上に大きく、白文字＋赤い影（影はシーン側の Shadow をそのまま使う）
            Canvas titleCanvas = title.GetComponentInParent<Canvas>();
            if (titleCanvas != null && title.transform.parent != titleCanvas.transform)
                title.transform.SetParent(titleCanvas.transform, false);
            RectTransform titleRt = title.transform as RectTransform;
            if (titleRt != null)
            {
                titleRt.anchorMin = titleRt.anchorMax = new Vector2(0f, 1f);
                titleRt.pivot = new Vector2(0f, 1f);
                titleRt.anchoredPosition = new Vector2(100f, -80f);
                titleRt.sizeDelta = new Vector2(900f, 150f);
            }
            title.alignment = TextAnchor.MiddleLeft;
            title.fontSize = 96;
            title.fontStyle = FontStyle.Bold;
            title.color = Color.white;
            BuildLogo(title);
            if (title.transform.parent.Find("Subtitle") != null) return;
            GameObject sub = new GameObject("Subtitle", typeof(RectTransform), typeof(UnityEngine.UI.Text));
            RectTransform sr = sub.GetComponent<RectTransform>();
            RectTransform tr = title.transform as RectTransform;
            sr.SetParent(title.transform.parent, false);
            if (tr != null)
            {
                sr.anchorMin = sr.anchorMax = new Vector2(0f, 1f);
                sr.pivot = new Vector2(0f, 1f);
                sr.anchoredPosition = new Vector2(108f, -410f);
                sr.sizeDelta = new Vector2(760f, 44f);
            }
            UnityEngine.UI.Text st = sub.GetComponent<UnityEngine.UI.Text>();
            st.font = title.font;
            st.text = "夜街道を走る、電飾の伝説";
            st.fontSize = 30;
            st.fontStyle = FontStyle.Bold;
            st.alignment = TextAnchor.MiddleLeft;
            st.color = new Color(1f, 0.82f, 0.45f, 0.95f);
            st.raycastTarget = false;
        }

        /// <summary>ロゴ絵（Resources/Title/title_logo）を左上に置き、元のタイトル文字は隠す。</summary>
        void BuildLogo(UnityEngine.UI.Text title)
        {
            Canvas canvas = title.GetComponentInParent<Canvas>();
            if (canvas == null || canvas.transform.Find("TitleLogo") != null) return;
            Texture2D tex = Resources.Load<Texture2D>("Title/title_logo");
            if (tex == null) return;
            GameObject go = new GameObject("TitleLogo", typeof(RectTransform), typeof(UnityEngine.UI.RawImage));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(canvas.transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(70f, -60f);
            float w = 880f;
            rt.sizeDelta = new Vector2(w, w * tex.height / tex.width);
            UnityEngine.UI.RawImage img = go.GetComponent<UnityEngine.UI.RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            title.gameObject.SetActive(false);
        }

        static int OrderOf(UnityEngine.UI.Button b, string[] order)
        {
            UnityEngine.UI.Text t = b != null ? b.GetComponentInChildren<UnityEngine.UI.Text>(true) : null;
            if (t != null)
                for (int i = 0; i < order.Length; i++)
                    if (t.text != null && t.text.StartsWith(order[i])) return i;
            return order.Length;
        }

        /// <summary>表紙絵（Resources/Title/title_cover）を画面いっぱいに敷く。</summary>
        void BuildCover()
        {
            Canvas canvas = FindAnyObjectByType<Canvas>();
            if (canvas == null || canvas.transform.Find("TitleCover") != null) return;
            Texture2D tex = Resources.Load<Texture2D>("Title/title_cover");
            if (tex == null) return;
            GameObject go = new GameObject("TitleCover", typeof(RectTransform), typeof(UnityEngine.UI.RawImage));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(canvas.transform, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            UnityEngine.UI.RawImage img = go.GetComponent<UnityEngine.UI.RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            go.transform.SetAsFirstSibling();
            // 上下の赤線は消す
            foreach (UnityEngine.UI.Image line in canvas.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            {
                if (line == null || line.gameObject == go) continue;
                RectTransform lrt = line.transform as RectTransform;
                if (lrt != null && lrt.rect.width > 1000f && lrt.rect.height < 12f)
                    line.gameObject.SetActive(false);
            }
            // 元の背景パネルが表紙を覆わないよう、画面全体の画像は隠す
            foreach (UnityEngine.UI.Image other in canvas.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            {
                if (other == null || other.gameObject == go) continue;
                RectTransform ort = other.transform as RectTransform;
                if (ort != null && ort.rect.width > 1500f && ort.rect.height > 800f)
                    other.gameObject.SetActive(false);
            }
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
                Debug.LogWarning("[TitleScene] タイトル画面の UI がありません。「シーンツール → タイトル → UI を作る」で作ってください。");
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
