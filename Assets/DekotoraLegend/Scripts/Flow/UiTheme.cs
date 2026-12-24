using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 全画面共通の UI テーマ。シーンが開くたび（と、後から作られた UI のため定期的に）
    /// ボタン・パネル・文字の色を、夜街道の配色（濃紺・赤・金）にそろえる。
    /// 配置は変えない。タイトル表紙（TitleCover）には触らない。
    /// </summary>
    public class UiTheme : MonoBehaviour
    {
        public static readonly Color Navy = new Color(0.07f, 0.09f, 0.16f, 0.94f);
        public static readonly Color NavyHover = new Color(0.45f, 0.08f, 0.1f, 1f);
        public static readonly Color Red = new Color(0.92f, 0.22f, 0.2f, 1f);
        public static readonly Color Gold = new Color(1f, 0.82f, 0.45f, 1f);
        public static readonly Color Panel = new Color(0.04f, 0.06f, 0.11f, 0.88f);

        float nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            GameObject go = new GameObject("UiTheme");
            DontDestroyOnLoad(go);
            go.AddComponent<UiTheme>();
            SceneManager.sceneLoaded += (scene, mode) => ApplyAll();
            ApplyAll();
        }

        void Update()
        {
            KeepFocus();
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 1f;
            ApplyAll();
        }

        /// <summary>
        /// 選択したボタンが消えたり、フォーカスが外れたりしたら、操作できる最初のボタンへ戻す。
        /// （マウスで押してパネルが切り替わると選択が消え、コントローラーで進めなくなるため）
        /// </summary>
        static void KeepFocus()
        {
            if (!GameInput.MenuMode) return;
            EventSystem es = EventSystem.current;
            if (es == null) return;
            GameObject sel = es.currentSelectedGameObject;
            if (sel != null && sel.activeInHierarchy)
            {
                Selectable s = sel.GetComponent<Selectable>();
                if (s != null && s.interactable) return;
            }
            foreach (Selectable s in FindObjectsByType<Selectable>(FindObjectsSortMode.None))
            {
                if (s == null || !s.interactable || !s.gameObject.activeInHierarchy) continue;
                if (s.GetComponentInParent<LoadingScreen>() != null) continue;
                es.SetSelectedGameObject(s.gameObject);
                return;
            }
        }

        static void ApplyAll()
        {
            // ヘッダー帯は画面見出しと重なるため出さない
            foreach (Button b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                StyleButton(b);
            foreach (Image img in FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                StylePanel(img);
            foreach (Text t in FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                StyleText(t);
        }

        /// <summary>車庫・ショップの上に、ロゴ入りの帯を出す（表紙と世界観をそろえる）。</summary>
        static void BuildHeader()
        {
            string scene = SceneManager.GetActiveScene().name;
            if (scene != GameScenes.Garage && scene != GameScenes.Shop) return;
            Canvas canvas = FindAnyObjectByType<Canvas>();
            if (canvas == null || canvas.transform.Find("UiHeader") != null) return;
            GameObject bar = new GameObject("UiHeader", typeof(RectTransform), typeof(Image));
            RectTransform rt = bar.GetComponent<RectTransform>();
            rt.SetParent(canvas.transform, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, 88f);
            Image img = bar.GetComponent<Image>();
            img.color = new Color(0.03f, 0.04f, 0.09f, 0.88f);
            img.raycastTarget = false;
            Texture2D tex = Resources.Load<Texture2D>("Title/title_logo");
            if (tex != null)
            {
                GameObject logo = new GameObject("Logo", typeof(RectTransform), typeof(RawImage));
                RectTransform lr = logo.GetComponent<RectTransform>();
                lr.SetParent(rt, false);
                lr.anchorMin = lr.anchorMax = new Vector2(0f, 0.5f);
                lr.pivot = new Vector2(0f, 0.5f);
                lr.anchoredPosition = new Vector2(24f, 0f);
                lr.sizeDelta = new Vector2(220f, 220f * tex.height / tex.width);
                RawImage ri = logo.GetComponent<RawImage>();
                ri.texture = tex;
                ri.raycastTarget = false;
            }
            GameObject line = new GameObject("GoldLine", typeof(RectTransform), typeof(Image));
            RectTransform lrt = line.GetComponent<RectTransform>();
            lrt.SetParent(rt, false);
            lrt.anchorMin = new Vector2(0f, 0f);
            lrt.anchorMax = new Vector2(1f, 0f);
            lrt.pivot = new Vector2(0.5f, 0f);
            lrt.anchoredPosition = Vector2.zero;
            lrt.sizeDelta = new Vector2(0f, 3f);
            Image li = line.GetComponent<Image>();
            li.color = Gold;
            li.raycastTarget = false;
            bar.transform.SetAsLastSibling();
        }

        static void StyleButton(Button b)
        {
            if (b == null) return;
            ColorBlock colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 0.72f, 0.72f, 1f);
            colors.selectedColor = new Color(1.25f, 0.72f, 0.72f, 1f);
            colors.pressedColor = new Color(1.4f, 0.5f, 0.5f, 1f);
            colors.disabledColor = new Color(0.45f, 0.47f, 0.55f, 0.7f);
            colors.fadeDuration = 0.08f;
            b.colors = colors;

            // 文字：大きさをそろえ、太字＋影で読みやすく
            Text bt = b.GetComponentInChildren<Text>(true);
            if (bt != null)
            {
                RectTransform brt2 = b.transform as RectTransform;
                float h = brt2 != null ? brt2.rect.height : 60f;
                bt.fontSize = h >= 64f ? 30 : h >= 48f ? 26 : 22;
                bt.fontStyle = FontStyle.Bold;
                if (bt.GetComponent<Shadow>() == null)
                {
                    Shadow sh = bt.gameObject.AddComponent<Shadow>();
                    sh.effectColor = new Color(0f, 0f, 0f, 0.65f);
                    sh.effectDistance = new Vector2(2f, -2f);
                }
            }
            Image face = b.GetComponent<Image>();
            if (face != null) { face.sprite = FaceSprite("UI/button_face", 14) ?? ChamferSprite(); face.type = Image.Type.Sliced; }
            // 既存の赤帯は消す
            Transform accent = b.transform.Find("Accent");
            if (accent != null) accent.gameObject.SetActive(false);
            // 狭いタブは文字が入る幅まで広げる
            RectTransform rt = b.transform as RectTransform;
            if (rt != null && bt != null && rt.rect.width < 190f)
            {
                LayoutElement le = b.GetComponent<LayoutElement>();
                if (le == null) le = b.gameObject.AddComponent<LayoutElement>();
                // 文字数から決めると広がりすぎて、となりの文字（パーツの名前など）がつぶれる。実際の文字の幅に合わせる
                le.minWidth = Mathf.Max(le.minWidth, Mathf.Ceil(bt.preferredWidth) + 36f);
                le.preferredWidth = Mathf.Max(le.preferredWidth, le.minWidth);
            }
        }

        static readonly System.Collections.Generic.Dictionary<string, Sprite> faceSprites =
            new System.Collections.Generic.Dictionary<string, Sprite>();

        static Sprite FaceSprite(string path, int border)
        {
            Sprite sp;
            if (faceSprites.TryGetValue(path, out sp)) return sp;
            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex == null) { faceSprites[path] = null; return null; }
            sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            faceSprites[path] = sp;
            return sp;
        }

        static Sprite chamfer;

        /// <summary>角を斜めに切ったボタンの形（右上と左下を切り欠く）。</summary>
        static Sprite ChamferSprite()
        {
            if (chamfer != null) return chamfer;
            const int n = 64, cut = 18;
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool cutTr = x + (n - 1 - y) > n - 1 + (n - cut);   // 右上
                    bool cutBl = (n - 1 - x) + y > n - 1 + (n - cut);   // 左下
                    px[y * n + x] = (cutTr || cutBl) ? new Color32(0, 0, 0, 0) : new Color32(255, 255, 255, 255);
                }
            tex.SetPixels32(px);
            tex.Apply();
            chamfer = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(cut, cut, cut, cut));
            return chamfer;
        }

        static void StylePanel(Image img)
        {
            if (img == null || img.gameObject.name == "Accent" || img.gameObject.name == "TitleCover") return;
            if (img.GetComponent<Button>() != null || img.GetComponent<Toggle>() != null) return;
            RectTransform rt = img.transform as RectTransform;
            if (rt == null) return;
            Vector2 size = rt.rect.size;
            if (size.x < 240f || size.y < 56f) return;   // パネルと一覧カードだけ
            if (size.x > 1500f && size.y > 800f) return;   // 画面全体の背景には触らない
            Color c = img.color;
            float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            // 白い一覧カードは暗いパネルに変える（写真のような絵は大きさで除外）
            bool whiteCard = lum > 0.45f && size.x > 300f && size.y >= 56f && size.y <= 220f;
            if (lum > 0.45f && !whiteCard) return;
            Sprite ps = FaceSprite("UI/panel_face", 16);
            if (ps != null) { img.sprite = ps; img.type = Image.Type.Sliced; img.color = new Color(1f, 1f, 1f, 0.96f); }
            else img.color = Panel;
            Outline outline = img.GetComponent<Outline>();
            if (outline != null) outline.enabled = false;   // 二重の薄い線を残さない
        }

        static void StyleText(Text t)
        {
            if (t == null) return;
            if (t.text != null && t.text.Contains("デコトラ")) return;   // ロゴは白のまま
            Color c = t.color;
            float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            if (lum < 0.08f) t.color = Color.white;   // 黒文字は暗いパネルで読めない
            else if (t.fontSize >= 34 && t.fontStyle == FontStyle.Bold && lum > 0.8f)
                t.color = Gold;   // 大きな見出しは金色
            // GPT・Claude案の文字階層：補助文字の最小は20
            if (t.fontSize > 0 && t.fontSize < 20) t.fontSize = 20;
        }
    }
}
