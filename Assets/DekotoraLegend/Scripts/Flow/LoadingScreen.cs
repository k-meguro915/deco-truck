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
        [Tooltip("今の配置をプレハブに書き込んであるか（オフにすると、出すときに並べ直す）")]
        [SerializeField] bool styled;

        void Awake() { Restyle(); }

        [Tooltip("荷物・納期・報酬（並べ直すときに作る）")]
        [SerializeField] Text detailText;

        /// <summary>
        /// 上に表紙の絵をそのまま見せ、下の帯に行き先・荷物・進み具合・ヒントをまとめる。
        /// プレハブの部品（見出し・ヒント・バー・%）はそのまま使い、置き場所だけを決める。
        /// </summary>
        void Restyle() { Restyle(false); }

        /// <summary>redo なら、書き込んであっても並べ直す（プレハブに書き込むツール用）。並べたら true。</summary>
        public bool Restyle(bool redo)
        {
            if (styled && !redo) return false;
            styled = true;
            if (GetComponent<UiKeep>() == null) gameObject.AddComponent<UiKeep>();
            RectTransform root = (RectTransform)transform;
            foreach (string n in new[] { "AccentLineTop", "Spinner", "LoadingText" })
            {
                Transform t = root.Find(n);
                if (t != null) t.gameObject.SetActive(false);
            }
            Transform bg = root.Find("Background");
            UnityEngine.UI.Image bgImage = bg != null ? bg.GetComponent<UnityEngine.UI.Image>() : null;
            if (bgImage != null) { bgImage.sprite = null; bgImage.color = UiTheme.Back; }

            // 表紙の絵（縦横の比は変えず、画面いっぱいに広げる。下が帯に隠れる分、少し上へ）
            Texture2D tex = Resources.Load<Texture2D>("Title/title_cover");
            if (tex != null)
            {
                RectTransform area = Child("CoverArea", root);
                Place(area, Vector2.zero, Vector2.one, new Vector2(0f, StripHeight * 0.3f), new Vector2(0f, StripHeight * 0.3f));
                RectTransform rt = Child("LoadingCover", area);
                UnityEngine.UI.RawImage img = Need<UnityEngine.UI.RawImage>(rt);
                img.texture = tex;
                img.raycastTarget = false;
                UnityEngine.UI.AspectRatioFitter fit = Need<UnityEngine.UI.AspectRatioFitter>(rt);
                fit.aspectRatio = (float)tex.width / tex.height;
                fit.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.EnvelopeParent;
                area.SetSiblingIndex(bg != null ? bg.GetSiblingIndex() + 1 : 0);
            }

            // 下の帯
            RectTransform strip = Child("Strip", root);
            Place(strip, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, StripHeight));
            Need<UnityEngine.UI.Image>(strip).color = UiTheme.Back;
            RectTransform line = Child("Line", strip);
            Place(line, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -4f), Vector2.zero);
            Need<UnityEngine.UI.Image>(line).color = UiTheme.GoldLine;

            if (headingText != null)
            {
                foreach (UnityEngine.UI.Shadow sh in headingText.GetComponents<UnityEngine.UI.Shadow>()) sh.enabled = false;
                Put(headingText, strip, 68, UiTheme.Gold, TextAnchor.LowerLeft, true);
                Place(headingText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(96f, -116f), new Vector2(-300f, -28f));
                if (detailText == null) detailText = Instantiate(headingText, strip);
                detailText.name = "DetailText";
                Put(detailText, strip, 28, Color.white, TextAnchor.LowerLeft, true);
            }
            if (percentText != null)
            {
                Put(percentText, strip, 48, UiTheme.Gold, TextAnchor.LowerRight, true);
                Place(percentText.rectTransform, Vector2.one, Vector2.one, new Vector2(-296f, -116f), new Vector2(-96f, -28f));
            }
            if (progressFill != null)
            {
                RectTransform bar = (RectTransform)progressFill.parent;
                bar.SetParent(strip, false);
                Place(bar, new Vector2(0f, 1f), Vector2.one, new Vector2(96f, -156f), new Vector2(-96f, -136f));
                UnityEngine.UI.Image back = bar.GetComponent<UnityEngine.UI.Image>(), fill = progressFill.GetComponent<UnityEngine.UI.Image>();
                if (back != null) { back.sprite = null; back.color = new Color32(0x26, 0x34, 0x5F, 0xFF); }
                if (fill != null) { fill.sprite = null; fill.color = UiTheme.Gold; }
            }
            if (tipText != null)
            {
                Transform panel = tipText.transform.parent;
                Put(tipText, strip, 30, Color.white, TextAnchor.UpperLeft, false);
                tipText.horizontalOverflow = HorizontalWrapMode.Wrap;
                Place(tipText.rectTransform, Vector2.zero, Vector2.one, new Vector2(96f, 20f), new Vector2(-96f, -184f));
                if (panel != null && panel != transform && panel != strip) panel.gameObject.SetActive(false);
            }
            UiTheme.ApplyTo(gameObject);
            return true;
        }

        static T Need<T>(Component c) where T : Component
        {
            T t = c.GetComponent<T>();
            return t != null ? t : c.gameObject.AddComponent<T>();
        }

        const float StripHeight = 300f;

        /// <summary>parent の中の name（無ければ作る）。</summary>
        RectTransform Child(string name, Transform parent)
        {
            RectTransform had = parent.Find(name) as RectTransform;
            if (had != null) return had;
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        static void Place(RectTransform rt, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
        }

        static void Put(Text t, Transform parent, int size, Color color, TextAnchor align, bool strong)
        {
            t.transform.SetParent(parent, false);
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = strong ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
        }

        /// <summary>荷物・納期・報酬を、見出しのすぐ右に置く。</summary>
        void ShowDetail(string detail)
        {
            if (detailText == null || headingText == null) return;
            detailText.text = detail;
            detailText.gameObject.SetActive(!string.IsNullOrEmpty(detail));
            float x = 96f + headingText.preferredWidth + 40f;
            Place(detailText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -110f), new Vector2(x + 700f, -40f));
        }
        float dotsAt;
        int dots;

        /// <summary>ロード画面を出す（フェードイン）。</summary>
        public IEnumerator Show(string heading, string detail = "")
        {
            Restyle();
            if (headingText != null) headingText.text = heading;
            ShowDetail(detail);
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
