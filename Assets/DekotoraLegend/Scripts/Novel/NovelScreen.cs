using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// ノベルの画面（プレハブ Resources/UI/NovelScreen）。MainGameManager が1つだけ作って使い回す。
    /// 台本（NovelScript）を1行ずつ、1文字ずつ出す（タイプライター）。
    ///   ・クリック／Enter／Space／A：文字送り中なら全文を出す、出し終えていれば次の行へ
    ///   ・Ctrl（パッドは R）を押し続ける：早送り
    /// 背景は2枚を重ねてクロスフェードで切り替える。背景が無いときは、後ろにゲームの画面（車庫・町）が見える。
    /// プレハブはメニュー「デコトラ・レジェンド → ノベル → ノベル画面を作る」で作れる（無いときはエディタを開いたときに自動で作る）。
    /// 時間は Time.unscaledDeltaTime で進める（走行中に Time.timeScale を 0 にして止めても動く）。
    /// </summary>
    public class NovelScreen : MonoBehaviour
    {
        public const string ResourcePath = "UI/NovelScreen";

        [SerializeField] CanvasGroup group;
        [Header("背景（同じ位置・大きさで重ねる）")]
        [Tooltip("背景が無いときに、後ろのゲームの画面を少し暗くする幕")]
        [SerializeField] Image dim;
        [SerializeField] RawImage backLayer;
        [SerializeField] RawImage frontLayer;
        [Header("立ち絵")]
        [SerializeField] RawImage portrait;
        [SerializeField] AspectRatioFitter portraitFitter;
        [Header("メッセージウィンドウ")]
        [SerializeField] GameObject namePlate;
        [SerializeField] Text nameText;
        [SerializeField] Text bodyText;
        [Tooltip("出し終えたときに点滅させる印（▼）")]
        [SerializeField] Graphic nextMark;

        [Header("決まり")]
        [Tooltip("1秒あたりに出す文字数。0 以下なら一度に全文を出す")]
        [SerializeField] float charactersPerSecond = 30f;
        [Tooltip("背景の切り替えにかける時間（秒）")]
        [SerializeField] float backgroundFadeSeconds = 0.5f;
        [Tooltip("画面を出す・消すフェードの時間（秒）")]
        [SerializeField] float fadeSeconds = 0.35f;
        [Tooltip("早送りのとき、1行を出しておく時間（秒）")]
        [SerializeField] float skipLineSeconds = 0.06f;
        [Tooltip("背景が無いときの幕の濃さ")]
        [SerializeField, Range(0f, 1f)] float dimAlpha = 0.35f;

        /// <summary>
        /// 0〜1 を入れると、そのあいだ背景の暗さ（dimAlpha）の代わりに使う。-1 で元に戻す。
        /// 3D の場面を見せながら文を読ませるシーン（オープニングなど）が、画面を暗くしすぎないように使う。
        /// </summary>
        [System.NonSerialized] public float DimOverride = -1f;
        float Dim { get { return DimOverride >= 0f ? Mathf.Clamp01(DimOverride) : dimAlpha; } }

        Coroutine bgRoutine;
        bool aborted;

        /// <summary>
        /// 1行を出し始めたときに呼ばれる。演出の名前（NovelLine.cue）でカメラなどを切り替えたいシーンが受け取る。
        /// 受け取る側は、シーンを離れるときに外すこと。
        /// </summary>
        public static event System.Action<NovelLine> LineStarted;

        /// <summary>今の台本の残りを飛ばす（Play がすぐ終わる）。</summary>
        public void Abort() { aborted = true; }

        // =====================================================================
        // 出す・消す
        // =====================================================================
        /// <summary>画面を出す（フェードイン）。背景・立ち絵は空から始める。</summary>
        public IEnumerator Open()
        {
            gameObject.SetActive(true);
            aborted = false;
            ResetStage();
            SetName("");
            if (bodyText != null) bodyText.text = "";
            if (nextMark != null) nextMark.enabled = false;
            yield return FadeGroup(1f);
        }

        /// <summary>画面を消す（フェードアウト）。</summary>
        public IEnumerator Close()
        {
            yield return FadeGroup(0f);
            gameObject.SetActive(false);
        }

        /// <summary>台本を最初の行から最後まで読ませる（Open のあとに呼ぶ）。</summary>
        public IEnumerator Play(NovelScript script)
        {
            if (script == null) yield break;
            aborted = false;
            ResetStage();
            foreach (NovelLine line in script.lines)
            {
                if (aborted) break;
                if (line == null) continue;
                yield return ShowLine(line);
            }
            aborted = false;
        }

        IEnumerator FadeGroup(float to)
        {
            if (group == null) yield break;
            float from = group.alpha;
            for (float t = 0f; t < fadeSeconds; t += Time.unscaledDeltaTime)
            {
                group.alpha = Mathf.Lerp(from, to, t / fadeSeconds);
                yield return null;
            }
            group.alpha = to;
        }

        void ResetStage()
        {
            if (bgRoutine != null) { StopCoroutine(bgRoutine); bgRoutine = null; }
            SetLayer(backLayer, null, 0f);
            SetLayer(frontLayer, null, 0f);
            SetDim(Dim);
            ShowPortrait(null);
        }

        // =====================================================================
        // 1行
        // =====================================================================
        IEnumerator ShowLine(NovelLine line)
        {
            if (LineStarted != null) LineStarted(line);
            if (line.clearBackground) ChangeBackground(null);
            else if (line.background != null) ChangeBackground(line.background);
            if (line.hidePortrait) ShowPortrait(null);
            else if (line.portrait != null) ShowPortrait(line.portrait);
            SetName(line.speakerName);

            string full = line.text ?? "";
            int total = VisibleLength(full);
            float shown = charactersPerSecond > 0f ? 0f : total;
            if (nextMark != null) nextMark.enabled = false;

            // 文字送り（押されたら全文を出す）
            while (true)
            {
                if (GameInput.NovelSkipHeld || GameInput.NovelNextPressed) shown = total;
                else shown += charactersPerSecond * Time.unscaledDeltaTime;
                int count = Mathf.Min(total, Mathf.FloorToInt(shown));
                if (bodyText != null) bodyText.text = Reveal(full, count);
                if (count >= total) break;
                yield return null;
                if (aborted) yield break;
            }

            // 出し終えたら、次へ進む操作を待つ（全文を出した押下で、すぐ次へ行かないよう1フレーム空ける）
            float doneAt = Time.unscaledTime;
            if (nextMark != null) nextMark.enabled = true;
            while (true)
            {
                yield return null;
                if (aborted) break;
                if (nextMark != null) nextMark.enabled = Mathf.Repeat(Time.unscaledTime - doneAt, 0.9f) < 0.6f;
                if (GameInput.NovelNextPressed) break;
                if (GameInput.NovelSkipHeld && Time.unscaledTime - doneAt >= skipLineSeconds) break;
            }
            if (nextMark != null) nextMark.enabled = false;
        }

        void SetName(string speaker)
        {
            bool has = !string.IsNullOrEmpty(speaker);
            if (namePlate != null) namePlate.SetActive(has);
            if (nameText != null) nameText.text = has ? speaker : "";
        }

        // =====================================================================
        // 立ち絵
        // =====================================================================
        void ShowPortrait(Texture2D tex)
        {
            if (portrait == null) return;
            portrait.texture = tex;
            portrait.enabled = tex != null;
            if (tex != null && portraitFitter != null) portraitFitter.aspectRatio = tex.width / (float)Mathf.Max(1, tex.height);
        }

        // =====================================================================
        // 背景（後ろの1枚の上に次の1枚を重ねてフェードし、終わったら後ろへ移す）
        // =====================================================================
        void ChangeBackground(Texture2D tex)
        {
            if (backLayer == null || frontLayer == null) return;
            if (tex != null && backLayer.texture == tex && backLayer.color.a >= 1f) return;
            if (bgRoutine != null) StopCoroutine(bgRoutine);
            bgRoutine = StartCoroutine(FadeBackground(tex));
        }

        IEnumerator FadeBackground(Texture2D tex)
        {
            float dimFrom = dim != null ? dim.color.a : 0f;
            float dimTo = tex != null ? 0f : Dim;
            if (tex != null)
            {
                // 新しい絵を手前でフェードインする
                SetLayer(frontLayer, tex, 0f);
                for (float t = 0f; t < backgroundFadeSeconds; t += Time.unscaledDeltaTime)
                {
                    float k = t / backgroundFadeSeconds;
                    SetLayer(frontLayer, tex, k);
                    SetDim(Mathf.Lerp(dimFrom, dimTo, k));
                    yield return null;
                }
                SetLayer(backLayer, tex, 1f);
                SetLayer(frontLayer, null, 0f);
            }
            else
            {
                // 背景を消して、後ろのゲームの画面を見せる
                Texture old = backLayer.texture;
                for (float t = 0f; t < backgroundFadeSeconds; t += Time.unscaledDeltaTime)
                {
                    float k = t / backgroundFadeSeconds;
                    SetLayer(backLayer, old, 1f - k);
                    SetDim(Mathf.Lerp(dimFrom, dimTo, k));
                    yield return null;
                }
                SetLayer(backLayer, null, 0f);
            }
            SetDim(dimTo);
            bgRoutine = null;
        }

        static void SetLayer(RawImage img, Texture tex, float alpha)
        {
            if (img == null) return;
            img.texture = tex;
            Color c = img.color;
            c.a = alpha;
            img.color = c;
            img.enabled = tex != null && alpha > 0f;
        }

        void SetDim(float alpha)
        {
            if (dim == null) return;
            Color c = dim.color;
            c.a = alpha;
            dim.color = c;
        }

        // =====================================================================
        // 文字（リッチテキストのタグは数えずに、count 文字まで見せる）
        // 残りは透明にして並べておく（行の折り返しが途中で変わらないようにする）
        // =====================================================================
        static int VisibleLength(string s)
        {
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '<')
                {
                    int end = s.IndexOf('>', i);
                    if (end > i) { i = end; continue; }
                }
                n++;
            }
            return n;
        }

        static string Reveal(string s, int count)
        {
            StringBuilder sb = new StringBuilder(s.Length + 32);
            List<string> open = new List<string>();
            int n = 0, i = 0;
            for (; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '<')
                {
                    int end = s.IndexOf('>', i);
                    if (end > i)
                    {
                        if (n >= count) break;
                        string tag = s.Substring(i, end - i + 1);
                        sb.Append(tag);
                        if (tag.StartsWith("</")) { if (open.Count > 0) open.RemoveAt(open.Count - 1); }
                        else open.Add(TagName(tag));
                        i = end;
                        continue;
                    }
                }
                if (n >= count) break;
                sb.Append(c);
                n++;
            }
            for (int k = open.Count - 1; k >= 0; k--) sb.Append("</").Append(open[k]).Append('>');
            if (i < s.Length) sb.Append("<color=#00000000>").Append(StripTags(s.Substring(i))).Append("</color>");
            return sb.ToString();
        }

        static string TagName(string tag)
        {
            int e = 1;
            while (e < tag.Length && tag[e] != '=' && tag[e] != '>' && tag[e] != ' ') e++;
            return tag.Substring(1, e - 1);
        }

        static string StripTags(string s)
        {
            StringBuilder sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '<')
                {
                    int end = s.IndexOf('>', i);
                    if (end > i) { i = end; continue; }
                }
                sb.Append(s[i]);
            }
            return sb.ToString();
        }
    }
}
