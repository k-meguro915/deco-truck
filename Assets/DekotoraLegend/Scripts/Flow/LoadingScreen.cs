using System.Collections;
using UnityEngine;
using Text = UnityEngine.UI.Text;

namespace DekotoraLegend
{
    /// <summary>
    /// シーンを切り替えるあいだに出すロード画面（プレハブ Resources/UI/LoadingScreen）。
    /// MainGameManager が1つだけ作って使い回す。行き先の見出し・ヒント・進み具合を出す。
    /// プレハブは「シーンツール → 共通の画面 → ロード画面を作る」で作れる（無いときはエディタを開いたときに自動で作る）。
    /// </summary>
    public class LoadingScreen : MonoBehaviour
    {
        public const string ResourcePath = "UI/LoadingScreen";

        [SerializeField] CanvasGroup group;
        [Tooltip("行き先（「町へ出発」など）")]
        [SerializeField] Text headingText;
        [SerializeField] Text tipText;
        [SerializeField] Text loadingText;
        [SerializeField] Text percentText;
        [Tooltip("進み具合のバーの中身。横の長さ（右端のアンカー）を進み具合に合わせて変える")]
        [SerializeField] RectTransform progressFill;
        [Tooltip("回して「動いている」ことを見せる飾り")]
        [SerializeField] RectTransform spinner;

        [Header("決まり")]
        [Tooltip("ヒント。ロードのたびに1つを選んで出す")]
        [SerializeField, TextArea(2, 4)] string[] tips =
        {
            "派手に飾るほど人気は上がるが、重くなって曲がりにくくなる。性能パーツで走りを補おう。",
            "壊れやすい荷物は固定ベルトで守ろう。荷崩れのダメージが半分になる。",
            "雨の夜は報酬が上がるが、路面が滑り、荷崩れしやすい。カーブの手前でしっかり減速しよう。",
            "納期を守り、荷物を80%以上で届けると、看板車両ボーナスがもらえる。",
            "疲れがたまると視界が暗くなる。車庫のカスタマイズで仮眠と食事をとろう。",
            "重量配分：前寄りは曲がりやすいが坂で空転しやすい。後ろ寄りは坂に強いが曲がりにくい。",
            "C で視点を切り替え。運転席の視点では、車内のナビ画面に地図が映る。",
            "L で電飾の点灯パターンを切り替えられる。F で撮影モード。",
            "燃料が無くなると立ち往生して配送失敗。出発前に給油を忘れずに。",
        };
        [Tooltip("フェードの時間（秒）")]
        [SerializeField] float fadeSeconds = 0.3f;
        [Tooltip("一瞬で消えてちらつかないよう、最低これだけは出しておく（秒）")]
        [SerializeField] float minShowSeconds = 1.2f;

        public float MinShowSeconds { get { return minShowSeconds; } }

        int lastTip = -1;
        bool styled;

        void Awake() { Restyle(); }

        /// <summary>表紙絵を背景に敷き、見出し・バー・ヒントを表紙の配色に合わせる。</summary>
        void Restyle()
        {
            if (styled) return;
            styled = true;
            // 元の背景パネルを隠して表紙を見せる
            Canvas c0 = GetComponentInParent<Canvas>();
            Transform r0 = c0 != null ? c0.transform : transform;
            foreach (UnityEngine.UI.Image im in r0.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            {
                if (im == null) continue;
                RectTransform irt = im.transform as RectTransform;
                if (irt != null && irt.rect.width > 1200f && irt.rect.height > 600f)
                    im.gameObject.SetActive(false);
            }
            Canvas canvas = GetComponentInParent<Canvas>();
            Transform root = canvas != null ? canvas.transform : transform;
            Texture2D tex = Resources.Load<Texture2D>("Title/title_cover");
            if (tex != null && root.Find("LoadingCover") == null)
            {
                GameObject go = new GameObject("LoadingCover", typeof(RectTransform), typeof(UnityEngine.UI.RawImage));
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.SetParent(root, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                UnityEngine.UI.RawImage img = go.GetComponent<UnityEngine.UI.RawImage>();
                img.texture = tex;
                img.color = new Color(0.55f, 0.55f, 0.62f, 1f);   // 文字が読めるよう少し暗く
                img.raycastTarget = false;
                go.transform.SetAsFirstSibling();
            }
            if (headingText != null) { headingText.color = new Color(1f, 0.82f, 0.45f); headingText.fontStyle = FontStyle.Bold; }
            if (tipText != null) tipText.color = Color.white;
            if (loadingText != null) loadingText.color = Color.white;
            if (percentText != null) { percentText.color = new Color(1f, 0.82f, 0.45f); percentText.fontStyle = FontStyle.Bold; }
            if (progressFill != null)
            {
                UnityEngine.UI.Image fill = progressFill.GetComponent<UnityEngine.UI.Image>();
                if (fill != null) fill.color = new Color(0.92f, 0.3f, 0.16f, 1f);
            }
        }
        float dotsAt;
        int dots;

        /// <summary>ロード画面を出す（フェードイン）。</summary>
        public IEnumerator Show(string heading)
        {
            Restyle();
            if (headingText != null) headingText.text = heading;
            if (tipText != null && tips != null && tips.Length > 0)
            {
                int i = Random.Range(0, tips.Length);
                if (tips.Length > 1 && i == lastTip) i = (i + 1) % tips.Length;
                lastTip = i;
                tipText.text = tips[i];
            }
            SetProgress(0f);
            gameObject.SetActive(true);
            yield return FadeTo(1f);
        }

        /// <summary>ロード画面を消す（フェードアウト）。</summary>
        public IEnumerator Hide()
        {
            yield return FadeTo(0f);
            gameObject.SetActive(false);
        }

        /// <summary>進み具合（0〜1）。</summary>
        public void SetProgress(float p)
        {
            p = Mathf.Clamp01(p);
            if (progressFill != null)
            {
                progressFill.anchorMin = Vector2.zero;
                progressFill.anchorMax = new Vector2(p, 1f);
                progressFill.offsetMin = Vector2.zero;
                progressFill.offsetMax = Vector2.zero;
            }
            if (percentText != null) percentText.text = Mathf.RoundToInt(p * 100f) + "%";
        }

        IEnumerator FadeTo(float to)
        {
            if (group == null) yield break;
            group.blocksRaycasts = true;   // ロード中は後ろの画面を押せないようにする
            float from = group.alpha;
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(from, to, t / fadeSeconds);
                yield return null;
            }
            group.alpha = to;
            group.blocksRaycasts = to > 0.5f;
        }

        void Update()
        {
            // 一時停止中（timeScale 0）から抜けるときも動くよう、実時間で動かす
            if (spinner != null) spinner.Rotate(0f, 0f, -240f * Time.unscaledDeltaTime);
            if (loadingText != null && Time.unscaledTime > dotsAt)
            {
                dotsAt = Time.unscaledTime + 0.35f;
                dots = (dots + 1) % 4;
                loadingText.text = "読み込み中" + new string('・', dots);
            }
        }
    }
}
