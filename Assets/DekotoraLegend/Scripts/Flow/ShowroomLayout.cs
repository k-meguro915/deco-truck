using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// パーツショップと車庫のカスタマイズの画面の並べ方。シーンに置いた部品はそのままに、位置と大きさだけを開いたときに決める。
    ///   左：種類の列とパーツの一覧　　右上：トラック　　右下：付けたときの変化（6項目・車高と車幅・メリットとデメリット）
    /// そのあと Slim（ShowroomLayout.Shop.cs）で、トラックを大きく見せるため一覧と下の帯をさらに細くし、場所・時間帯・向きのボタンは右上に畳む。
    /// </summary>
    public static partial class ShowroomLayout
    {
        const float PanelWidth = 880f, TopHeight = 88f, EnvHeight = 64f;
        static readonly Color RowFace = new Color32(0x16, 0x20, 0x3F, 0xFF);
        static readonly Color SoftText = new Color32(0xD3, 0xDB, 0xF2, 0xFF);

        /// <summary>並べ直した画面の、あとから使う部品。</summary>
        [System.Serializable]
        public class Refs
        {
            public Text info;      // 上の帯の右（燃料・損傷・所持金）。車庫には無い
            public Text detail;    // メリット・デメリット
            public GameObject clearTrials;
            public Text head;      // 車庫のカスタマイズの見出し（所持金も出す）
            // 右上に畳んだボタンと、開いたときに出る列（場所はショップだけ）
            public GameObject foldBar;
            public Button placeButton, viewButton;
            public GameObject placeMenu, viewMenu;
        }

        public static Refs Apply(Transform canvas, bool shop)
        {
            Refs r = new Refs();
            if (canvas == null) return r;
            // シーンに書き込んであれば、並べ直さない（画面を作り直して部品が無くなっているときは、並べ直す）
            UiBaked baked = canvas.GetComponent<UiBaked>();
            if (baked != null && baked.showroom && (shop ? baked.layout.info : baked.layout.head) != null)
            {
                // 並べ方が新しくなっているときは、その分だけ直す
                if (baked.slimVersion != SlimVersion || baked.layout.foldBar == null) Slim(canvas, baked.layout, shop);
                return baked.layout;
            }
            float top = shop ? TopHeight : 0f;
            float strip = shop ? 316f : 340f;
            if (shop) r.info = TopBar(canvas.Find("StatusBar") as RectTransform);
            LeftPanel(canvas.Find(shop ? "ShopPanel" : "PrepPanel") as RectTransform, top, shop);
            Transform prep = shop ? null : canvas.Find("PrepPanel");
            if (prep != null) r.head = Find(prep, "HeaderText");
            Strip(canvas.Find("StatusStrip") as RectTransform, strip, r);

            RectTransform env = canvas.Find("EnvBar") as RectTransform;
            if (env != null)
            {
                Place(env, Vector2.zero, new Vector2(1f, 0f), new Vector2(PanelWidth, strip), new Vector2(0f, strip + EnvHeight));
                Solid(env, UiTheme.Back);
                HorizontalLayoutGroup h = env.GetComponent<HorizontalLayoutGroup>();
                if (h != null) { h.padding = new RectOffset(20, 20, 8, 8); h.spacing = 6f; }
                foreach (string n in new[] { "SpotLabel", "TimeLabel" })
                {
                    Transform t = env.Find(n);
                    LayoutElement le = t != null ? t.GetComponent<LayoutElement>() : null;
                    if (le != null) le.minWidth = le.preferredWidth = n == "SpotLabel" ? 48f : 68f;
                }
            }
            RectTransform bar = canvas.Find("ViewBar") as RectTransform;
            if (bar != null)
            {
                bar.anchoredPosition = new Vector2(-32f, -top - 20f);
                bar.sizeDelta = new Vector2(780f, 56f);
                Keep(bar);
                Image im = bar.GetComponent<Image>();
                if (im != null) im.enabled = false;
                HorizontalLayoutGroup h = bar.GetComponent<HorizontalLayoutGroup>();
                if (h != null) { h.padding = new RectOffset(0, 0, 0, 0); h.spacing = 8f; }
            }
            RectTransform help = canvas.Find("ViewHelpText") as RectTransform;
            if (help != null)
            {
                help.anchoredPosition = new Vector2(-34f, -top - 84f);
                Text t = help.GetComponent<Text>();
                if (t != null && t.GetComponent<Outline>() == null)
                {
                    t.color = Color.white;
                    t.fontSize = 20;
                    int cut = t.text.IndexOf("　Tab");   // 「UI を隠す」はボタンがあるので省く（長くて一覧にかかるため）
                    if (cut > 0) t.text = t.text.Substring(0, cut);
                    Outline o = t.gameObject.AddComponent<Outline>();
                    o.effectColor = new Color(0f, 0f, 0f, 0.8f);
                    o.effectDistance = new Vector2(1.5f, -1.5f);
                }
            }
            Slim(canvas, r, shop);
            return r;
        }

        static Text TopBar(RectTransform bar)
        {
            if (bar == null) return null;
            bar.sizeDelta = new Vector2(0f, TopHeight);
            Solid(bar, UiTheme.PanelNavy);
            Line(bar, false);
            Text title = Find(bar, "StatusText");
            if (title == null) return null;
            title.fontSize = 38;
            title.fontStyle = FontStyle.Bold;
            title.color = UiTheme.Gold;
            title.rectTransform.offsetMin = new Vector2(40f, 0f);
            title.rectTransform.offsetMax = new Vector2(-1200f, 0f);
            Button b = bar.GetComponentInChildren<Button>(true);
            if (b != null)
            {
                RectTransform br = (RectTransform)b.transform;
                br.anchoredPosition = new Vector2(-32f, 0f);
                br.sizeDelta = new Vector2(180f, 56f);
            }
            Text info = Find(bar, "InfoText");   // もう一度並べるときは、前に作った物を使う
            if (info == null) info = Object.Instantiate(title, bar);
            info.name = "InfoText";
            info.fontStyle = title.fontStyle;
            info.alignment = TextAnchor.MiddleRight;
            info.fontSize = 26;
            info.color = Color.white;
            info.rectTransform.offsetMin = new Vector2(420f, 0f);
            info.rectTransform.offsetMax = new Vector2(-248f, 0f);
            return info;
        }

        static void LeftPanel(RectTransform p, float top, bool shop)
        {
            if (p == null) return;
            Place(p, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(PanelWidth, -top));
            Solid(p, UiTheme.Back);
            VerticalLayoutGroup v = p.GetComponent<VerticalLayoutGroup>();
            if (v != null) { v.padding = new RectOffset(32, 24, 24, 28); v.spacing = shop ? 18f : 10f; }
            Hide(p, "NoteText");
            if (shop) Hide(p, "HeaderText");
            else
            {
                Hide(p, "ServiceHeader");
                Height(p.Find("RepairButton"), 50f);
                Height(p.Find("FuelButton"), 50f);
                Text head = Find(p, "HeaderText");
                if (head != null) { head.fontSize = 38; head.color = UiTheme.Gold; }
            }
            Height(p.Find(shop ? "BackToGarageButton" : "BackToHubButton"), shop ? 68f : 60f);

            Transform browser = p.Find("PartBrowser");
            if (browser == null) return;
            HorizontalLayoutGroup h = browser.GetComponent<HorizontalLayoutGroup>();
            if (h != null) h.spacing = 20f;
            Transform col = browser.Find("CategoryColumn");
            if (col != null)
            {
                LayoutElement le = col.GetComponent<LayoutElement>();
                if (le != null) le.minWidth = le.preferredWidth = 248f;
                VerticalLayoutGroup cv = col.GetComponent<VerticalLayoutGroup>();
                if (cv != null) { cv.spacing = shop ? 8f : 6f; cv.padding = new RectOffset(0, 0, 0, 0); }
                Height(col.Find("CategoryButtonTemplate"), shop ? 62f : 54f);
            }
            Transform content = browser.Find("PartScroll/Viewport/Content");
            VerticalLayoutGroup lv = content != null ? content.GetComponent<VerticalLayoutGroup>() : null;
            if (lv != null) lv.spacing = 12f;
        }

        static void Strip(RectTransform s, float height, Refs r)
        {
            if (s == null) return;
            Place(s, Vector2.zero, new Vector2(1f, 0f), new Vector2(PanelWidth, 0f), new Vector2(0f, height));
            Solid(s, UiTheme.PanelNavy);
            Line(s, true);
            Off(s);
            Text compare = Find(s, "CompareText");
            if (compare != null)
            {
                compare.fontSize = 26;
                compare.horizontalOverflow = HorizontalWrapMode.Overflow;
                compare.alignment = TextAnchor.MiddleLeft;
                Place(compare.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(36f, -70f), new Vector2(-260f, -18f));
            }
            RectTransform body = s.Find("StripBody") as RectTransform;
            if (body == null) return;
            Off(body);
            Place(body, new Vector2(0f, 1f), Vector2.one, new Vector2(36f, -214f), new Vector2(-32f, -82f));
            int n = 0;
            foreach (StatRowView cell in body.GetComponentsInChildren<StatRowView>(true)) Cell(cell, n++);

            RectTransform side = null;
            foreach (Transform t in body) if (t.name == "TrialColumn" || t.name == "InfoColumn") side = (RectTransform)t;
            if (side == null) return;
            Off(side);
            Place(side, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, Vector2.zero);
            float y = -6f;
            Text size = Find(side, "SizeText");
            if (size != null) { Row(size, y, 28f); y -= 30f; }
            Text load = Find(side, "LoadText");
            if (load != null) { Row(load, y, 28f); y -= 30f; }
            Text trial = Find(side, "TrialText");
            if (trial != null) { Row(trial, y, 56f); trial.color = UiTheme.Gold; }
            if (size != null)
            {
                r.detail = Find(side, "DetailText");
                if (r.detail == null) r.detail = Object.Instantiate(size, side);
                r.detail.name = "DetailText";
                r.detail.text = "";
                Row(r.detail, y, 56f);
            }
            Transform clear = side.Find("ClearTrialsButton");
            if (clear == null) clear = s.Find("ClearTrialsButton");
            if (clear != null)
            {
                clear.SetParent(s, false);
                Place((RectTransform)clear, Vector2.one, Vector2.one, new Vector2(-248f, -70f), new Vector2(-32f, -18f));
                r.clearTrials = clear.gameObject;
            }
        }

        static void Cell(StatRowView c, int i)
        {
            Off(c.transform);
            LayoutElement le = c.GetComponent<LayoutElement>();
            if (le != null) le.minWidth = 0f;
            int col = i % 3, row = i / 3;
            Place((RectTransform)c.transform, new Vector2(col / 3f, 1f), new Vector2((col + 1) / 3f, 1f),
                new Vector2(col == 0 ? 0f : 14f, -56f - row * 68f), new Vector2(col == 2 ? 0f : -14f, -row * 68f));
            c.nameText.fontSize = 22;
            c.nameText.color = SoftText;
            c.nameText.alignment = TextAnchor.LowerLeft;
            c.nameText.horizontalOverflow = HorizontalWrapMode.Overflow;
            Place(c.nameText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0f, 18f), Vector2.zero);
            c.valueText.fontSize = 23;
            c.valueText.fontStyle = FontStyle.Bold;
            c.valueText.color = Color.white;
            c.valueText.alignment = TextAnchor.LowerRight;
            c.valueText.horizontalOverflow = HorizontalWrapMode.Overflow;
            Place(c.valueText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0f, 18f), Vector2.zero);
            RectTransform back = c.fill != null ? c.fill.parent as RectTransform : null;
            if (back != null) Place(back, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 10f));
        }

        // =====================================================================
        // パーツの1行
        // =====================================================================
        /// <summary>行の大きさと並べ方（作ったときに1回）。</summary>
        public static void Row(PartItemView v)
        {
            Keep(v.transform);
            VerticalLayoutGroup g = v.GetComponent<VerticalLayoutGroup>();
            if (g != null) { g.padding = new RectOffset(24, 18, 12, 12); g.spacing = 4f; }
            Height(v.transform, 112f);
            Image back = v.GetComponent<Image>();
            if (back != null) { back.sprite = UiTheme.Chamfer; back.type = Image.Type.Sliced; }
            if (v.highlight != null) v.highlight.gameObject.SetActive(false);
            v.nameText.fontStyle = FontStyle.Bold;
            v.nameText.resizeTextForBestFit = true;   // 長い名前は少し小さくして収める
            v.nameText.resizeTextMinSize = 19;
            v.nameText.resizeTextMaxSize = 26;
            Height(v.nameText.transform, 56f);
            Height(v.actionButton.transform, 56f);
            if (v.subButton != null) Height(v.subButton.transform, 56f);
            v.effectText.fontSize = 20;
            v.effectText.horizontalOverflow = HorizontalWrapMode.Overflow;
            v.meritText.gameObject.SetActive(false);
            RowFocus(v, false);
        }

        /// <summary>選んでいる行は金の塗りに濃い文字。</summary>
        public static void RowFocus(PartItemView v, bool on)
        {
            Image back = v.GetComponent<Image>();
            if (back != null) back.color = on ? UiTheme.Gold : RowFace;
            v.nameText.color = on ? UiTheme.Ink : Color.white;
            v.effectText.color = on ? UiTheme.Ink : SoftText;
        }

        /// <summary>行に出す短い効果（かっこよさと、ほか2つまで。全部は右下に出る）。</summary>
        public static string ShortEffect(CustomPart p, int max = 3)
        {
            string fx = p.EffectText;
            if (string.IsNullOrEmpty(fx)) return "";
            List<string> all = new List<string>(fx.Split('　')), use = new List<string>();
            foreach (string s in all) if (s.StartsWith("かっこよさ")) use.Add(s);
            foreach (string s in all) if (use.Count < max && !use.Contains(s)) use.Add(s);
            return string.Join("　", use.ToArray());
        }

        public static string Merit(CustomPart p)
        {
            if (p == null) return "";
            string s = string.IsNullOrEmpty(p.merit) ? "" : "<color=#7FE0A0>▲</color> " + p.merit;
            if (!string.IsNullOrEmpty(p.demerit)) s += (s.Length > 0 ? "\n" : "") + "<color=#FF9B8A>▼ " + p.demerit + "</color>";
            return s;
        }

        // =====================================================================
        // 車庫のメニュー
        // =====================================================================
        public static void Hub(RectTransform hub)
        {
            if (hub == null) return;
            UiBaked baked = UiBaked.Of(hub);
            if (baked != null && baked.hub) return;   // シーンに書き込んである
            hub.offsetMin = new Vector2(40f, 40f);
            hub.offsetMax = new Vector2(700f, -40f);
            VerticalLayoutGroup v = hub.GetComponent<VerticalLayoutGroup>();
            if (v != null) { v.padding = new RectOffset(28, 28, 26, 28); v.spacing = 14f; }
            Text head = Find(hub, "HeaderText");
            if (head != null) head.fontSize = 40;
            Hide(hub, "CustomizeNoteText");
            Hide(hub, "ShopNoteText");
            Hide(hub, "StatusCard/CardTitle");
            int at = hub.Find("StatusCard") != null ? hub.Find("StatusCard").GetSiblingIndex() + 1 : 1;
            foreach (string n in new[] { "JobsButton", "CustomizeButton", "ShopButton", "RestButton" })
            {
                Transform t = hub.Find(n);
                if (t == null) continue;
                Height(t, 104f);
                t.SetSiblingIndex(at);
                at = t.GetSiblingIndex() + 1;
            }
            Icon(hub, "JobsButton", "job", "荷物を選んで出発する");
            Icon(hub, "CustomizeButton", "custom", "パーツの付け外し・修理・給油");
            Icon(hub, "ShopButton", "shop", "新しいパーツを買う・試着する");
            Height(hub.Find("TitleButton"), 60f);
        }

        static void Icon(Transform hub, string name, string icon, string sub)
        {
            Transform t = hub.Find(name);
            if (t != null) UiButtonSkin.Of(t).SetIcon(icon, sub, true);
        }

        // =====================================================================
        // 小さい道具
        // =====================================================================
        static void Place(RectTransform rt, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
        }

        static void Row(Text t, float y, float h)
        {
            t.fontSize = 20;
            t.alignment = TextAnchor.UpperLeft;
            t.color = SoftText;
            Place(t.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, y - h), new Vector2(0f, y));
        }

        static void Off(Component c)
        {
            LayoutGroup g = c.GetComponent<LayoutGroup>();
            if (g != null) g.enabled = false;
        }

        static void Keep(Component c) { if (c.GetComponent<UiKeep>() == null) c.gameObject.AddComponent<UiKeep>(); }

        static void Solid(RectTransform rt, Color c)
        {
            Keep(rt);
            Image im = rt.GetComponent<Image>();
            if (im == null) return;
            im.sprite = null;
            im.color = c;
            Outline o = im.GetComponent<Outline>();
            if (o != null) o.enabled = false;
        }

        static void Line(RectTransform rt, bool top)
        {
            if (rt.Find("GoldLine") != null) return;
            RectTransform l = new GameObject("GoldLine", typeof(RectTransform)).GetComponent<RectTransform>();
            l.SetParent(rt, false);
            l.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            float y = top ? 1f : 0f;
            Place(l, new Vector2(0f, y), new Vector2(1f, y), new Vector2(0f, top ? -3f : 0f), new Vector2(0f, top ? 0f : 3f));
            Image im = l.gameObject.AddComponent<Image>();
            im.color = UiTheme.GoldLine;
            im.raycastTarget = false;
        }

        static void Height(Component c, float h)
        {
            if (c == null) return;
            LayoutElement le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = h;
        }

        static void Hide(Transform p, string name)
        {
            Transform t = p.Find(name);
            if (t != null) t.gameObject.SetActive(false);
        }

        static Text Find(Transform p, string name)
        {
            Transform t = p.Find(name);
            return t != null ? t.GetComponent<Text>() : null;
        }
    }
}
