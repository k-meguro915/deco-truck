using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// ボタンと切り替え（トグル）の見た目。UiTheme が全部のボタンに付ける。
    ///   ・ふだん：紺の塗り　・選択中（ON）：金の塗りに濃い文字　・お金を使う／出発：赤の塗り　・押せない：暗い紺に灰色の文字（選ぶと枠だけ付く。UiLock）
    /// 種類やタブのように ON が残るボタンは、カーソルが乗っただけのときは金の枠だけにして、ON と見分けられるようにする。
    /// 文字の大きさはボタンの高さに合わせ、入りきらないときは小さくする。
    /// </summary>
    [DisallowMultipleComponent]
    public class UiButtonSkin : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        static readonly Color Face = new Color32(0x1D, 0x29, 0x50, 0xFF);
        static readonly Color FaceHover = new Color32(0x32, 0x45, 0x8A, 0xFF);
        static readonly Color FaceOff = new Color32(0x13, 0x1B, 0x36, 0xFF);
        static readonly Color CardFace = new Color32(0x16, 0x20, 0x3F, 0xFF);
        static readonly Color RedFace = new Color32(0xC6, 0x2A, 0x18, 0xFF);
        static readonly Color RedHover = new Color32(0xE8, 0x3C, 0x26, 0xFF);
        static readonly Color OffText = new Color32(0x8E, 0x9A, 0xC4, 0xFF);

        Selectable sel;
        Toggle toggle;
        Image face, frame;
        Graphic mark;          // エリアのタブの「On」の印（出ているかだけ見て、絵は消す）
        Text label, sub;
        Text[] texts;
        bool card, inRow, ready, hasOn, on;
        // 今の文字の大きさを決めたときの文と広さ。シーンにも保存し、同じ間は大きさを決め直さない（手で直した大きさを残す）
        [SerializeField, HideInInspector] string fitText;
        [SerializeField, HideInInspector] Vector2 fitSize;
        float left = 14f;      // 文字の左右の空き

        static UiButtonSkin active;       // カーソルが乗っている、または選ばれているもの
        static GameObject lastSelected;
        static int stateFrame = -1;

        /// <summary>種類・場所・時間帯のように、選んだ状態が残るボタンの ON / OFF。</summary>
        public static void SetOn(Component button, bool value)
        {
            if (button == null) return;
            UiButtonSkin s = Of(button);
            s.hasOn = true;
            s.on = value;
        }

        public static UiButtonSkin Of(Component button)
        {
            UiButtonSkin s = button.GetComponent<UiButtonSkin>();
            if (s == null) s = button.gameObject.AddComponent<UiButtonSkin>();
            s.Prepare();
            return s;
        }

        /// <summary>中にいろいろ並んだ札（依頼の行など）か。</summary>
        public bool IsCard { get { Prepare(); return card; } }

        /// <summary>あとから文字を足したときに、もう一度中を調べる。</summary>
        public void Recollect() { Prepare(); CollectTexts(); fitText = null; }

        void Awake() { Prepare(); }

        void Prepare()
        {
            if (ready) return;
            ready = true;
            sel = GetComponent<Selectable>();
            toggle = sel as Toggle;
            face = GetComponent<Image>();
            if (face == null && sel != null) face = sel.targetGraphic as Image;
            inRow = GetComponentInParent<PartItemView>(true) != null;
            if (sel != null)
            {
                sel.transition = Selectable.Transition.None;
                if (sel.targetGraphic != null) sel.targetGraphic.CrossFadeColor(Color.white, 0f, true, true);
            }
            if (toggle != null)
            {
                if (toggle.graphic != null) { toggle.graphic.gameObject.SetActive(false); toggle.graphic = null; }
                hasOn = true;
            }
            Transform m = transform.Find("On");
            if (m != null) { mark = m.GetComponent<Graphic>(); hasOn = mark != null; }
            Transform accent = transform.Find("Accent");
            if (accent != null) accent.gameObject.SetActive(false);
            if (face != null)
            {
                // Instantiate で増やしたボタンと、シーンに書き込んであるボタンには、枠がもう付いている
                Transform old = transform.Find("SkinFrame");
                if (old == null || face.sprite == null)
                {
                    face.sprite = UiTheme.Chamfer;
                    face.type = Image.Type.Sliced;
                }
                if (old != null) frame = old.GetComponent<Image>();
                else
                {
                    RectTransform f = new GameObject("SkinFrame", typeof(RectTransform)).GetComponent<RectTransform>();
                    f.SetParent(transform, false);
                    f.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                    f.gameObject.layer = gameObject.layer;
                    f.anchorMin = Vector2.zero;
                    f.anchorMax = Vector2.one;
                    f.offsetMin = f.offsetMax = Vector2.zero;
                    f.SetAsFirstSibling();
                    frame = f.gameObject.AddComponent<Image>();
                    frame.sprite = UiTheme.ChamferFrame;
                    frame.type = Image.Type.Sliced;
                    frame.raycastTarget = false;
                }
            }
            CollectTexts();
        }

        void CollectTexts()
        {
            texts = GetComponentsInChildren<Text>(true);
            Transform l = transform.Find("Label");
            label = l != null ? l.GetComponent<Text>() : null;
            if (label == null && texts.Length > 0) label = texts[0];
            Transform s = transform.Find("Sub");
            sub = s != null ? s.GetComponent<Text>() : null;
            // 依頼の行のように、中にいろいろ並んでいるものは「札」として、枠と地の色だけ変える
            card = texts.Length > 2 && sub == null;
            if (card) return;
            foreach (Text t in texts)
                foreach (Shadow sh in t.GetComponents<Shadow>()) sh.enabled = false;
        }

        /// <summary>左に絵、下に小さい説明を足す（車庫のメニューの大きいボタン）。</summary>
        public void SetIcon(string icon, string subText, bool place = false)
        {
            Prepare();
            if (label == null) return;
            if (!place && sub != null && transform.Find("Icon") != null)
            {
                // もう並べてある：説明の文だけ替える
                if (sub.text != subText) { sub.text = subText; fitText = null; }
                return;
            }
            RectTransform me = (RectTransform)transform;
            Sprite sp = UiTheme.Icon(icon);
            Transform had = transform.Find("Icon");
            if (had == null && sp != null)
            {
                RectTransform ir = new GameObject("Icon", typeof(RectTransform)).GetComponent<RectTransform>();
                ir.SetParent(me, false);
                ir.anchorMin = ir.anchorMax = new Vector2(0f, 0.5f);
                ir.pivot = new Vector2(0f, 0.5f);
                ir.anchoredPosition = new Vector2(30f, 0f);
                ir.sizeDelta = new Vector2(54f, 54f);
                Image im = ir.gameObject.AddComponent<Image>();
                im.sprite = sp;
                im.raycastTarget = false;
            }
            RectTransform lr = label.rectTransform;
            lr.anchorMin = new Vector2(0f, 0f);
            lr.anchorMax = new Vector2(1f, 1f);
            lr.offsetMin = new Vector2(112f, 38f);
            lr.offsetMax = new Vector2(-20f, -8f);
            label.alignment = TextAnchor.MiddleLeft;
            if (sub == null)
            {
                sub = Instantiate(label, transform);
                sub.name = "Sub";
                RectTransform sr = sub.rectTransform;
                sr.offsetMin = new Vector2(112f, 12f);
                sr.offsetMax = new Vector2(-20f, 0f);
                sr.anchorMax = new Vector2(1f, 0f);
                sr.offsetMax = new Vector2(-20f, 42f);
            }
            sub.text = subText;
            CollectTexts();
            fitText = null;
        }

        public void OnPointerEnter(PointerEventData e) { active = this; }
        public void OnPointerExit(PointerEventData e) { if (active == this) { active = null; lastSelected = null; } }
        void OnDisable() { if (active == this) { active = null; lastSelected = null; } }

        static void TrackSelection()
        {
            if (stateFrame == Time.frameCount) return;
            stateFrame = Time.frameCount;
            GameObject now = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (now == lastSelected) return;
            lastSelected = now;
            active = now != null ? now.GetComponent<UiButtonSkin>() : null;
        }

        void LateUpdate()
        {
            TrackSelection();
            if (sel == null || face == null) return;
            Paint(active == this);
        }

        /// <summary>画面に書き込むとき（UiDesignBaker）用：選ばれていないときの色と、文字の大きさを付ける。redo なら形と大きさも決め直す。</summary>
        public void Bake(bool redo)
        {
            if (redo)
            {
                ready = false;
                fitText = null;
                if (face != null) face.sprite = null;
            }
            Prepare();
            if (sel != null && face != null) Paint(false);
        }

        void Paint(bool selected)
        {
            bool focus = selected && sel.IsInteractable();
            bool can = sel.IsInteractable() && !UiLock.IsLocked(sel);
            if (toggle != null) on = toggle.isOn;
            else if (mark != null) { on = mark.enabled; mark.canvasRenderer.SetAlpha(0f); }
            bool red = !card && !hasOn && label != null && IsRed(label.text);

            Color f, line = Color.clear, ink = Color.white;
            if (card) { f = focus ? FaceHover : CardFace; if (focus) line = UiTheme.Gold; }
            else if (!can) { f = FaceOff; ink = OffText; if (focus) line = inRow ? Color.white : UiTheme.Gold; }
            else if (hasOn)
            {
                f = on ? UiTheme.Gold : focus ? FaceHover : Face;
                if (on) ink = UiTheme.Ink;
                if (focus) line = on ? Color.white : UiTheme.Gold;
            }
            else if (red) { f = focus ? RedHover : RedFace; if (focus) line = Color.white; }
            else if (inRow) { f = focus ? FaceHover : Face; if (focus) line = Color.white; }
            else { f = focus ? UiTheme.Gold : Face; if (focus) ink = UiTheme.Ink; }

            if (face.color != f) face.color = f;
            if (frame != null)
            {
                bool show = line.a > 0f;
                if (frame.enabled != show) frame.enabled = show;
                if (show && frame.color != line) frame.color = line;
            }
            if (card) return;
            for (int i = 0; i < texts.Length; i++)
                if (texts[i] != null && texts[i].color != ink) texts[i].color = ink;
            Transform icon = sub != null ? transform.Find("Icon") : null;
            if (icon != null) icon.GetComponent<Image>().color = ink;
            Fit();
        }

        static bool IsRed(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            return s[0] == '¥' || s == "買う" || s == "出発する" || s == "この仕事を受ける" || s == "受ける";
        }

        /// <summary>文字の大きさをボタンの高さに合わせる（高さの 45% ほど。入らなければ小さくする）。</summary>
        void Fit()
        {
            if (label == null) return;
            Vector2 size = ((RectTransform)transform).rect.size;
            if (size.x < 10f || (label.text == fitText && size == fitSize)) return;
            fitText = label.text;
            fitSize = size;
            int want = sub != null ? 34 : Mathf.Clamp(Mathf.RoundToInt(size.y * 0.45f), 20, 34);
            label.resizeTextForBestFit = false;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.fontSize = want;
            float room = sub != null ? size.x - 132f : size.x - left * 2f;
            Text count = Count();
            if (count != null) room -= 40f;
            // 横に並んだ短いタブは、文字が入る幅を先に確保する
            if (mark != null) room = size.x - 6f;   // エリアのタブは7つ並ぶので、広げずに文字のほうを合わせる
            else if (transform.parent != null && transform.parent.GetComponent<HorizontalLayoutGroup>() != null)
            {
                LayoutElement le = GetComponent<LayoutElement>();
                if (le == null) le = gameObject.AddComponent<LayoutElement>();
                float need = Mathf.Ceil(label.preferredWidth) + 22f;
                if (le.minWidth < need && need < 190f)
                {
                    le.minWidth = need;
                    le.preferredWidth = Mathf.Max(le.preferredWidth, need);
                    room = Mathf.Max(room, need - 20f);
                }
            }
            while (label.fontSize > 16 && label.preferredWidth > room) label.fontSize--;
            if (sub != null) { sub.fontSize = 22; while (sub.fontSize > 16 && sub.preferredWidth > room) sub.fontSize--; }
            if (count != null) count.fontSize = 20;
        }

        Text Count()
        {
            if (sub != null || texts.Length != 2) return null;
            return texts[0] == label ? texts[1] : texts[0];
        }
    }
}
