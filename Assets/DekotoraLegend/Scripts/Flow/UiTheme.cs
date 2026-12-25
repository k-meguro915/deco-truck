using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 全画面共通の UI テーマ。シーンが開くたび（と、後から作られた UI のため定期的に）
    /// ボタン・パネル・文字の色を、夜街道の配色（紺・金・赤）にそろえる。ボタンは UiButtonSkin。
    /// 配置は変えない。タイトル表紙（TitleCover）には触らない。
    /// シーンに書き込んである物（UiBaked）には、再生中は触らない。
    /// </summary>
    public class UiTheme : MonoBehaviour
    {
        public static readonly Color Gold = new Color32(0xFF, 0xD1, 0x66, 0xFF);       // 選択中・見出し・金額
        public static readonly Color GoldLine = new Color32(0xB5, 0x8A, 0x3A, 0xFF);   // 帯の線
        public static readonly Color Ink = new Color32(0x0A, 0x10, 0x22, 0xFF);        // 金の上の文字
        public static readonly Color Back = new Color32(0x0A, 0x10, 0x22, 0xFF);       // 一覧の地
        public static readonly Color PanelNavy = new Color32(0x12, 0x1B, 0x38, 0xFF);  // 帯・パネル
        static readonly Color PanelSoft = new Color(0.071f, 0.106f, 0.22f, 0.985f);

        float nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            GameObject go = new GameObject("UiTheme");
            DontDestroyOnLoad(go);
            go.AddComponent<UiTheme>();
            SceneManager.sceneLoaded += (scene, mode) =>
            {
                baked.RemoveWhere(g => g == null);   // 前のシーンの分
                ApplyAll();
            };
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
        /// 選択したボタンが消えたり、フォーカスが外れたりしたら、操作できるボタンを選び直す。
        /// （マウスで押してパネルが切り替わると選択が消え、コントローラーで進めなくなるため）
        /// 選んでいたボタンがまだ使えればそれを、消えていれば、同じ枠の中のいちばん近いボタンを選ぶ。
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
                if (s != null && s.interactable) { Remember(s); return; }
            }
            Selectable next = lastFocus != null && CanFocus(lastFocus) ? lastFocus : null;
            for (int i = 0; next == null && i < lastParents.Count; i++)
                if (lastParents[i] != null && lastParents[i].gameObject.activeInHierarchy)
                    next = Nearest(lastParents[i].GetComponentsInChildren<Selectable>());
            if (next == null) next = Nearest(FindObjectsByType<Selectable>(FindObjectsSortMode.None));
            if (next != null) es.SetSelectedGameObject(next.gameObject);
        }

        // 最後に選んでいたボタンと、その場所・親（内側から順。ボタンが消えたあとに、近くを探すため）
        static Selectable lastFocus;
        static Vector3 lastPos;
        static readonly System.Collections.Generic.List<Transform> lastParents = new System.Collections.Generic.List<Transform>();

        static void Remember(Selectable s)
        {
            lastPos = Center(s);
            if (s == lastFocus) return;
            lastFocus = s;
            lastParents.Clear();
            for (Transform t = s.transform.parent; t != null; t = t.parent) lastParents.Add(t);
        }

        static Vector3 Center(Selectable s)
        {
            RectTransform r = s.transform as RectTransform;
            return r != null ? r.TransformPoint(r.rect.center) : s.transform.position;
        }

        static bool CanFocus(Selectable s)
        {
            return s.isActiveAndEnabled && s.IsInteractable() && !(s is Scrollbar) && s.navigation.mode != Navigation.Mode.None
                && s.GetComponentInParent<LoadingScreen>() == null;
        }

        static Selectable Nearest(Selectable[] list)
        {
            Selectable best = null;
            float min = float.MaxValue;
            foreach (Selectable s in list)
            {
                if (!CanFocus(s)) continue;
                float d = (Center(s) - lastPos).sqrMagnitude;
                if (d < min) { min = d; best = s; }
            }
            return best;
        }

        static readonly System.Collections.Generic.HashSet<Graphic> baked = new System.Collections.Generic.HashSet<Graphic>();
        static readonly System.Collections.Generic.HashSet<UiBaked> known = new System.Collections.Generic.HashSet<UiBaked>();

        /// <summary>シーンやプレハブに書き込んである物を覚える（新しく現れた画面の分だけ足す）。</summary>
        static void CollectBaked()
        {
            known.RemoveWhere(b => b == null);
            foreach (UiBaked b in FindObjectsByType<UiBaked>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (known.Add(b)) baked.UnionWith(b.graphics);
        }

        public static void ApplyAll()
        {
            CollectBaked();
            foreach (Button b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                StyleButton(b);
            foreach (Toggle t in FindObjectsByType<Toggle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                StyleToggle(t);
            foreach (Slider s in FindObjectsByType<Slider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!IsBaked(s)) StyleSlider(s);
            foreach (Image img in FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!baked.Contains(img)) StylePanel(img);
            foreach (Text t in FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!baked.Contains(t)) StyleText(t);
        }

        static bool IsBaked(Slider s)
        {
            Graphic fill = s.fillRect != null ? s.fillRect.GetComponent<Graphic>() : null;
            return fill != null && baked.Contains(fill);
        }

        /// <summary>
        /// 画面に書き込むとき（UiDesignBaker）用：root の中で今見えている物に、見た目を付ける。
        /// done にある物は飛ばし、付けた物を足す。
        /// </summary>
        public static void ApplyShown(Transform root, System.Collections.Generic.HashSet<Component> done)
        {
            foreach (Button b in root.GetComponentsInChildren<Button>()) if (done.Add(b)) StyleButton(b);
            foreach (Toggle t in root.GetComponentsInChildren<Toggle>()) if (done.Add(t)) StyleToggle(t);
            foreach (Slider s in root.GetComponentsInChildren<Slider>()) if (done.Add(s)) StyleSlider(s);
            foreach (Image img in root.GetComponentsInChildren<Image>()) if (done.Add(img)) StylePanel(img);
            foreach (Text t in root.GetComponentsInChildren<Text>()) if (done.Add(t)) StyleText(t);
        }

        /// <summary>作ったばかりの部品に、次の見回りを待たずに見た目を付ける（一瞬だけ前の見た目で出るのを防ぐ）。</summary>
        public static void ApplyTo(GameObject root)
        {
            if (root == null) return;
            foreach (Button b in root.GetComponentsInChildren<Button>(true)) StyleButton(b);
            foreach (Toggle t in root.GetComponentsInChildren<Toggle>(true)) StyleToggle(t);
            foreach (Slider s in root.GetComponentsInChildren<Slider>(true)) StyleSlider(s);
            foreach (Image img in root.GetComponentsInChildren<Image>(true)) StylePanel(img);
            foreach (Text t in root.GetComponentsInChildren<Text>(true)) StyleText(t);
        }

        static void StyleButton(Button b)
        {
            // UiKeep は、画面の側で決めた見た目のままにする印
            if (b == null || b.GetComponent<UiKeep>() != null || IsInvisible(b)) return;
            UiButtonSkin.Of(b);
        }

        /// <summary>画面いっぱいの透明なボタン（演出を飛ばす所など）。色を付けると画面が塗りつぶされるので触らない。</summary>
        static bool IsInvisible(Button b)
        {
            RectTransform rt = b.transform as RectTransform;
            if (rt != null && rt.rect.width > 900f && rt.rect.height > 500f) return true;
            return b.GetComponent<UiButtonSkin>() == null && b.targetGraphic != null && b.targetGraphic.color.a < 0.02f;
        }

        /// <summary>音量などのつまみ。入っている分は金、選んでいるつまみも金。</summary>
        static void StyleSlider(Slider s)
        {
            if (s == null || !s.interactable) return;
            Image fill = s.fillRect != null ? s.fillRect.GetComponent<Image>() : null;
            if (fill != null) fill.color = Gold;
            ColorBlock c = s.colors;
            if (c.selectedColor == Gold) return;
            c.normalColor = Color.white;
            c.highlightedColor = c.selectedColor = c.pressedColor = Gold;
            c.colorMultiplier = 1f;
            s.colors = c;
        }

        /// <summary>文字の入った大きい切り替え（重量配分・時間帯・固定ベルト）だけ、ボタンと同じ見た目にする。</summary>
        static void StyleToggle(Toggle t)
        {
            if (t == null || !(t.transform is RectTransform)) return;
            if (t.GetComponent<Image>() == null || t.transform.Find("Label") == null) return;
            if (t.GetComponent<UiButtonSkin>() == null && t.graphic != null && t.graphic.name != "Checkmark") return;
            UiButtonSkin.Of(t);
        }

        // =====================================================================
        // 形（角を斜めに切った板と、その枠）・絵・文字の形
        // =====================================================================
        /// <summary>形の絵を置く Resources の中の場所。シーンに書き込めるよう、ファイルにしてある（無ければその場で作る）。</summary>
        public const string ShapeFolder = "UI/shapes/";
        /// <summary>板と枠の、伸ばさない角の幅（画素）。</summary>
        public const float ChamferBorder = 18f;

        static Sprite chamfer, chamferFrame;
        public static Sprite Chamfer { get { if (chamfer == null) chamfer = Shape("chamfer", ChamferBorder); return chamfer; } }
        public static Sprite ChamferFrame { get { if (chamferFrame == null) chamferFrame = Shape("chamfer_frame", ChamferBorder); return chamferFrame; } }

        static Sprite Shape(string name, float border)
        {
            Sprite sp = Resources.Load<Sprite>(ShapeFolder + name);
            if (sp != null) return sp;
            Texture2D tex = DrawShape(name);
            sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, Vector4.one * border);
            sp.hideFlags = HideFlags.DontSave;
            return sp;
        }

        /// <summary>形の絵を描く（chamfer・chamfer_frame・circle）。</summary>
        public static Texture2D DrawShape(string name)
        {
            return name == "circle" ? DrawCircle() : DrawChamfer(name == "chamfer_frame");
        }

        /// <summary>絵を読み直す（ツールが絵のファイルを作ったあとに呼ぶ）。</summary>
        public static void ForgetSprites()
        {
            chamfer = chamferFrame = circle = null;
            icons.Clear();
        }

        /// <summary>右上と左下の角を切った形。縁はなめらかにする。frame なら太さ 4 の枠だけ。</summary>
        static Texture2D DrawChamfer(bool frame)
        {
            const int n = 64;
            const float cut = 14f, line = 4f;
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.DontSave;
            tex.wrapMode = TextureWrapMode.Clamp;
            Color32[] px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float px0 = x + 0.5f, py0 = y + 0.5f;
                    float d = Mathf.Min(Mathf.Min(px0, n - px0), Mathf.Min(py0, n - py0)) + 0.5f;   // 縁からの距離
                    d = Mathf.Min(d, ((n - px0) + (n - py0) - cut) * 0.7071f + 0.5f);   // 右上
                    d = Mathf.Min(d, (px0 + py0 - cut) * 0.7071f + 0.5f);               // 左下
                    float a = Mathf.Clamp01(d);
                    if (frame) a *= 1f - Mathf.Clamp01(d - line);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static Sprite circle;
        static Sprite Circle { get { if (circle == null) circle = Shape("circle", 0f); return circle; } }

        static Texture2D DrawCircle()
        {
            const int n = 64;
            Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.DontSave;
            Color32[] px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2(x + 0.5f - n * 0.5f, y + 0.5f - n * 0.5f).magnitude;
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(n * 0.5f - d) * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        static readonly System.Collections.Generic.Dictionary<string, Sprite> icons =
            new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>白い線の絵（Resources/UI/icons）。</summary>
        public static Sprite Icon(string name)
        {
            Sprite sp;
            if (icons.TryGetValue(name, out sp) && sp != null) return sp;
            sp = Resources.Load<Sprite>("UI/icons/" + name);
            Texture2D tex = sp == null ? Resources.Load<Texture2D>("UI/icons/" + name) : null;
            if (sp == null) sp = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f)) : null;
            icons[name] = sp;
            return sp;
        }

        static Font legacy, medium, bold;

        /// <summary>はじめからの文字（パソコンごとに形が変わる）を、ゲームに入れた読みやすいゴシックに替える。</summary>
        static bool SetFont(Text t)
        {
            if (legacy == null) legacy = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (medium == null) medium = Resources.Load<Font>("Fonts/DekotoraUI-Medium");
            if (bold == null) bold = Resources.Load<Font>("Fonts/DekotoraUI-Bold");
            bool strong = t.fontStyle == FontStyle.Bold || (bold != null && t.font == bold);
            if (medium == null || bold == null || (t.font != legacy && t.font != medium && t.font != bold)) return strong;
            Font want = strong ? bold : medium;
            if (t.font != want) t.font = want;
            if (t.fontStyle == FontStyle.Bold) t.fontStyle = FontStyle.Normal;   // 太い字形を使うので、重ねて太らせない
            return strong;
        }

        static void StylePanel(Image img)
        {
            if (img == null || img.gameObject.name == "Accent" || img.gameObject.name == "TitleCover") return;
            if (img.GetComponent<Button>() != null || img.GetComponent<Toggle>() != null) return;
            if (img.GetComponentInParent<UiKeep>(true) != null || img.name == "SkinFrame") return;
            if (img.GetComponentInParent<ResultSheetView>(true) != null) return;   // 結果の伝票は紙の色のまま（失敗の影を濃くすると、紙が隠れて読めない）
            RectTransform rt = img.transform as RectTransform;
            if (rt == null) return;
            if (img.name == "Moon" || img.name == "MoonShade")
            {
                // 天気の月。角丸の四角を重ねた絵は「L」に見えるので、まるにして三日月に見せる
                img.sprite = Circle;
                img.type = Image.Type.Simple;
                return;
            }
            if (img.name == "Frame" && img.transform.parent != null && img.transform.parent.GetComponent<RectMask2D>() != null)
            {
                img.sprite = Chamfer;
                img.type = Image.Type.Sliced;
                img.color = GoldLine;   // 依頼の中身を出すパネルの縁
                return;
            }
            Vector2 size = rt.rect.size;
            if (size.x < 240f || size.y < 56f) return;   // パネルと一覧カードだけ
            if (size.x > 1500f && size.y > 800f) return;   // 画面全体の背景には触らない
            Color c = img.color;
            float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            // 白い一覧カードは暗いパネルに変える（写真のような絵は大きさで除外）
            bool whiteCard = lum > 0.45f && size.x > 300f && size.y >= 56f && size.y <= 220f;
            if (lum > 0.45f && !whiteCard) return;
            img.sprite = Chamfer;
            img.type = Image.Type.Sliced;
            img.color = img.name == "Inner" ? PanelNavy : PanelSoft;   // 縁の付いたパネルの中は、縁の色が透けないように
            Outline outline = img.GetComponent<Outline>();
            if (outline != null) outline.enabled = false;   // 二重の薄い線を残さない
        }

        static void StyleText(Text t)
        {
            if (t == null) return;
            bool strong = SetFont(t);
            if (t.GetComponentInParent<UiKeep>(true) != null) return;
            UiButtonSkin skin = t.GetComponentInParent<UiButtonSkin>(true);
            if (skin != null && !skin.IsCard) return;   // ボタンの文字は UiButtonSkin が決める
            if (t.GetComponentInParent<ResultSheetView>(true) != null) return;   // 紙の上の黒い文字
            if (t.text != null && t.text.Contains("デコトラ")) return;   // ロゴは白のまま
            Color c = t.color;
            float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            if (lum < 0.08f) t.color = Color.white;   // 黒文字は暗いパネルで読めない
            else if (t.fontSize >= 34 && strong && lum > 0.8f)
                t.color = Gold;   // 大きな見出しは金色
            // GPT・Claude案の文字階層：補助文字の最小は20
            if (t.fontSize > 0 && t.fontSize < 20) t.fontSize = 20;
        }
    }
}
