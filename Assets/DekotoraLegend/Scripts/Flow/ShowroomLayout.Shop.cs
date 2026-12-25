using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// ショップと車庫のカスタマイズの並べ方：トラックを大きく見せるため、左の一覧と下の帯を細くする。
    ///   左（幅 640）：種類の列と一覧。「試着」「買う」「装着する」は選んでいる行だけに出す
    ///   下（高さ 156。車庫は荷物・保安コストの1行が増えて 186）：付けたときの変化を1列に　　右上：場所・時間帯（ショップだけ）と向きは畳み、押したときだけ列を出す（ShowroomFold）
    /// 共通の並べ方（Apply）のあとに直す。何度呼んでも同じになる。
    /// </summary>
    public static partial class ShowroomLayout
    {
        /// <summary>この並べ方の版。変えたら 1 増やす（書き込み済みのシーンも、再生時と「画面のデザインを書き込む」で並べ直される）。</summary>
        public const int SlimVersion = 1;

        const float SlimWidth = 640f, SlimStripHeight = 156f, LoadLine = 30f, FoldHeight = 48f;
        const float RowClosed = 84f, RowOpen = 146f;

        /// <summary>向きごとの、カメラの画角に足す量・左右のずらし・上へのずらし（度）。トラックが一覧のわきの真ん中に大きく入る値。</summary>
        public static Vector3 TruckFrame(GarageView v, bool shop)
        {
            Vector3 f = ShopFrame(v);
            if (!shop) f.z += v == GarageView.Side ? 2f : 3f;   // 車庫は上の帯が無いので、その分も上へ
            return f;
        }

        static Vector3 ShopFrame(GarageView v)
        {
            switch (v)
            {
                case GarageView.Side: return new Vector3(-11f, -3f, -1f);
                case GarageView.Rear: return new Vector3(-7f, 6.5f, -2f);
                case GarageView.Top: return new Vector3(0f, 6.5f, -2f);
                default: return new Vector3(-5f, 4f, -2f);
            }
        }

        static void Slim(Transform canvas, Refs r, bool shop)
        {
            float top = shop ? TopHeight : 0f;
            RectTransform panel = canvas.Find(shop ? "ShopPanel" : "PrepPanel") as RectTransform;
            if (panel != null) SlimPanel(panel, top, shop);
            RectTransform strip = canvas.Find("StatusStrip") as RectTransform;
            if (strip != null) SlimStrip(strip, r, shop);
            Fold(canvas, r, top, shop);
            // お知らせは、トラックの見える場所の真ん中の上に（車庫はほかの画面と共用なので、そのまま）
            RectTransform toast = shop ? canvas.Find("Toast") as RectTransform : null;
            if (toast != null) toast.anchoredPosition = new Vector2(SlimWidth * 0.5f, -TopHeight - 84f);
        }

        // =====================================================================
        // 左の一覧
        // =====================================================================
        static void SlimPanel(RectTransform p, float top, bool shop)
        {
            Place(p, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(SlimWidth, -top));
            VerticalLayoutGroup v = p.GetComponent<VerticalLayoutGroup>();
            if (v != null) { v.padding = new RectOffset(20, 14, 20, 20); v.spacing = shop ? 16f : 10f; }
            Height(p.Find(shop ? "BackToGarageButton" : "BackToHubButton"), 60f);
            Transform browser = p.Find("PartBrowser");
            if (browser == null) return;
            HorizontalLayoutGroup h = browser.GetComponent<HorizontalLayoutGroup>();
            if (h != null) h.spacing = 14f;
            Transform col = browser.Find("CategoryColumn");
            if (col != null)
            {
                LayoutElement le = col.GetComponent<LayoutElement>();
                if (le != null) le.minWidth = le.preferredWidth = shop ? 164f : 184f;   // 車庫は、持っている数も出す
                Height(col.Find("CategoryButtonTemplate"), shop ? 58f : 54f);
            }
            Transform content = browser.Find("PartScroll/Viewport/Content");
            VerticalLayoutGroup lv = content != null ? content.GetComponent<VerticalLayoutGroup>() : null;
            if (lv != null) lv.spacing = 10f;
        }

        /// <summary>一覧の1行：上に名前と値段、その下に効果。ボタンは選んでいるときだけ、いちばん下に並ぶ。</summary>
        public static void SlimRow(PartItemView v)
        {
            Row(v);
            VerticalLayoutGroup g = v.GetComponent<VerticalLayoutGroup>();
            if (g != null) { g.padding = new RectOffset(18, 16, 8, 8); g.spacing = 2f; }

            Transform top = v.nameText.transform.parent;
            v.priceText = Object.Instantiate(v.nameText, top);
            v.priceText.name = "PriceText";
            v.priceText.transform.SetAsLastSibling();
            v.priceText.alignment = TextAnchor.MiddleRight;
            v.priceText.resizeTextForBestFit = false;
            v.priceText.fontSize = 24;
            v.priceText.horizontalOverflow = HorizontalWrapMode.Overflow;
            Height(v.priceText.transform, 36f);
            v.priceText.GetComponent<LayoutElement>().flexibleWidth = 0f;
            v.nameText.resizeTextMinSize = 16;
            Height(v.nameText.transform, 36f);

            v.effectText.resizeTextForBestFit = true;
            v.effectText.resizeTextMinSize = 15;
            v.effectText.resizeTextMaxSize = 20;
            v.effectText.horizontalOverflow = HorizontalWrapMode.Wrap;
            v.effectText.verticalOverflow = VerticalWrapMode.Truncate;
            Height(v.effectText.transform, 30f);

            RectTransform row = new GameObject("ButtonRow", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(v.transform, false);
            HorizontalLayoutGroup h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10f;
            h.padding = new RectOffset(0, 0, 6, 0);
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            Height(row, 58f);
            foreach (Button b in new[] { v.subButton, v.actionButton })
            {
                if (b == null) continue;
                b.transform.SetParent(row, false);
                LayoutElement le = b.GetComponent<LayoutElement>();
                if (le != null) { le.minHeight = le.preferredHeight = 52f; le.minWidth = le.preferredWidth = 120f; le.flexibleWidth = 1f; }
            }
            v.buttonRow = row.gameObject;

            // ボタンの出ていない行にも、パッド・矢印キーで移れるように（移ると画面の側が行を開き、ボタンを選ぶ）
            v.rowSelectable = v.GetComponent<Selectable>();
            if (v.rowSelectable == null) v.rowSelectable = v.gameObject.AddComponent<Selectable>();
            v.rowSelectable.transition = Selectable.Transition.None;
            SlimRowFocus(v, false);
        }

        /// <summary>選んでいる行を開く（ボタンを出す）・閉じる。</summary>
        public static void SlimRowFocus(PartItemView v, bool on)
        {
            RowFocus(v, on);
            if (v.priceText != null)
            {
                v.priceText.color = on ? UiTheme.Ink : UiTheme.Gold;
                LayoutElement le = v.priceText.GetComponent<LayoutElement>();
                le.minWidth = le.preferredWidth = Mathf.Ceil(v.priceText.preferredWidth) + 2f;   // 名前が長くても、値段は縮めない
            }
            if (v.buttonRow != null) v.buttonRow.SetActive(on);
            if (v.rowSelectable != null) v.rowSelectable.interactable = !on;   // 開いた行では、ボタンのほうを選ぶ
            Height(v.transform, on ? RowOpen : RowClosed);
        }

        // =====================================================================
        // 下の帯：1段目に比べの見出しと車高・車幅、2段目に長所と短所、（車庫だけ荷物と保安コスト、）いちばん下に6項目
        // =====================================================================
        static void SlimStrip(RectTransform s, Refs r, bool shop)
        {
            float right = shop ? -250f : -28f;   // ショップは右上に「試着を全部やめる」が入る
            Place(s, Vector2.zero, new Vector2(1f, 0f), new Vector2(SlimWidth, 0f), new Vector2(0f, SlimStripHeight + (shop ? 0f : LoadLine)));
            Text compare = Find(s, "CompareText");
            if (compare != null)
            {
                Place(compare.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -44f), new Vector2(510f, -10f));
                FitLine(compare, 22, TextAnchor.MiddleLeft);
            }
            RectTransform body = s.Find("StripBody") as RectTransform;
            if (body == null) return;
            Place(body, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            int i = 0;
            foreach (StatRowView c in body.GetComponentsInChildren<StatRowView>(true))
            {
                // 名前・値・棒を縦に重ねる（横に6つ並べるため）
                const float inset = 28f, gap = 11f;
                Place((RectTransform)c.transform, new Vector2(i / 6f, 0f), new Vector2((i + 1) / 6f, 0f),
                    new Vector2(i == 0 ? inset : gap, 12f), new Vector2(i == 5 ? -inset : -gap, 74f));
                i++;
                Place(c.nameText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -24f), Vector2.zero);
                c.nameText.alignment = TextAnchor.MiddleLeft;
                c.nameText.fontSize = 20;
                Place(c.valueText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -50f), new Vector2(0f, -24f));
                c.valueText.alignment = TextAnchor.MiddleLeft;
                c.valueText.fontSize = 21;
                RectTransform back = c.fill != null ? c.fill.parent as RectTransform : null;
                if (back != null) Place(back, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 9f));
            }

            RectTransform side = body.Find(shop ? "TrialColumn" : "InfoColumn") as RectTransform;
            if (side != null)
            {
                Place(side, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                Text size = Find(side, "SizeText");
                if (size != null)
                {
                    Place(size.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(530f, -44f), new Vector2(right, -10f));
                    FitLine(size, 20, TextAnchor.MiddleLeft);
                }
                foreach (Text t in new[] { Find(side, "TrialText"), r.detail })
                {
                    if (t == null) continue;
                    Place(t.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(28f, -76f), new Vector2(right, -44f));
                    FitLine(t, 20, TextAnchor.MiddleLeft);
                }
                Text load = Find(side, "LoadText");
                if (load != null)
                {
                    Place(load.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(28f, -108f), new Vector2(right, -76f));
                    FitLine(load, 20, TextAnchor.MiddleLeft);
                }
            }
            if (r.clearTrials != null)
                Place((RectTransform)r.clearTrials.transform, Vector2.one, Vector2.one, new Vector2(-232f, -66f), new Vector2(-28f, -14f));
        }

        /// <summary>1行に収める（長ければ文字を小さくする）。</summary>
        static void FitLine(Text t, int size, TextAnchor align)
        {
            t.fontSize = size;
            t.alignment = align;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 14;
            t.resizeTextMaxSize = size;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
        }

        // =====================================================================
        // 右上：場所・時間帯と、向きを畳むボタン
        // =====================================================================
        static void Fold(Transform canvas, Refs r, float top, bool shop)
        {
            RectTransform view = canvas.Find("ViewBar") as RectTransform, env = canvas.Find("EnvBar") as RectTransform;
            RectTransform bar = canvas.Find("FoldBar") as RectTransform;
            Transform hide = bar != null ? bar.Find("HideUiButton") : null;
            if (hide == null && view != null) hide = view.Find("HideUiButton");
            if (hide == null) return;   // ビュー操作の無い前の版の画面
            if (view != null && hide.parent != view) Hide(view, "HideUiButton");   // 向きの列だけ作り直したとき、2つ並ばないように
            if (bar == null)
            {
                bar = new GameObject("FoldBar", typeof(RectTransform)).GetComponent<RectTransform>();
                bar.gameObject.layer = canvas.gameObject.layer;
                bar.SetParent(canvas, false);
            }
            Place(bar, Vector2.one, Vector2.one, new Vector2(-632f, -top - 20f - FoldHeight), new Vector2(-32f, -top - 20f));
            Keep(bar);
            r.foldBar = bar.gameObject;
            r.placeButton = env != null ? FoldButton(bar, hide, "PlaceMenuButton", "場所", 0f, 296f) : null;
            r.viewButton = FoldButton(bar, hide, "ViewMenuButton", "向き：横", 304f, 454f);
            hide.SetParent(bar, false);
            Place((RectTransform)hide, Vector2.zero, new Vector2(0f, 1f), new Vector2(462f, 0f), new Vector2(600f, 0f));

            float menuTop = -top - 20f - FoldHeight - 8f;
            if (view != null)
            {
                Place(view, Vector2.one, Vector2.one, new Vector2(-632f, menuTop - 64f), new Vector2(-32f, menuTop));
                HorizontalLayoutGroup h = view.GetComponent<HorizontalLayoutGroup>();
                if (h != null) h.padding = new RectOffset(8, 8, 8, 8);
                Image im = view.GetComponent<Image>();
                if (im != null) im.enabled = true;
                Solid(view, UiTheme.Back);
                view.gameObject.SetActive(false);
                r.viewMenu = view.gameObject;
            }
            if (env != null)
            {
                Place(env, Vector2.one, Vector2.one, new Vector2(-1100f, menuTop - 64f), new Vector2(-32f, menuTop));
                env.gameObject.SetActive(false);
                r.placeMenu = env.gameObject;
            }
            bar.gameObject.SetActive(shop);   // 車庫は、カスタマイズを開いたときだけ出す（ShowroomFold.Show）
            Hide(canvas, "ViewHelpText");   // 操作の説明は、UI を隠したときに下に出る
        }

        /// <summary>「UI を隠す」と同じ形のボタンを作る（押したときの動きは ShowroomFold が付ける）。</summary>
        static Button FoldButton(RectTransform bar, Transform like, string name, string text, float x0, float x1)
        {
            Transform t = bar.Find(name);
            if (t == null)
            {
                t = Object.Instantiate(like, bar);
                t.name = name;
                t.GetComponent<Button>().onClick = new Button.ButtonClickedEvent();   // 写した元の「UI を隠す」を外す
            }
            Place((RectTransform)t, Vector2.zero, new Vector2(0f, 1f), new Vector2(x0, 0f), new Vector2(x1, 0f));
            Button b = t.GetComponent<Button>();
            ShowroomUI.SetButton(b, text, true);
            return b;
        }
    }
}
