using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// パーツ一覧の左の、カテゴリの列（カスタマイズ・パーツショップ）。
    /// 列そのもの（ボタンの見本・グループの見出しの見本）はメニューでシーンに置き、ここで見本からカテゴリの数だけボタンを並べる。
    /// 「すべて」（Selected が null）を一番上に置き、その下に「装飾」「性能」の見出しとカテゴリを並べる。
    /// </summary>
    public class PartCategoryColumn : MonoBehaviour
    {
        [Tooltip("カテゴリのボタンの見本（非表示にしておく）")]
        [SerializeField] Button buttonTemplate;
        [Tooltip("グループの見出し（装飾・性能）の見本（非表示にしておく）")]
        [SerializeField] Text groupLabelTemplate;

        /// <summary>選んでいるカテゴリ（null は「すべて」）。</summary>
        public PartCategory? Selected { get; private set; }

        /// <summary>カテゴリを選び直したとき。</summary>
        public event Action Changed;

        readonly List<KeyValuePair<PartCategory?, Button>> buttons = new List<KeyValuePair<PartCategory?, Button>>();
        Func<PartCategory, int> countOf;
        bool built;

        static readonly Color SelectedColor = new Color(0.78f, 0.16f, 0.14f, 1f);
        ColorBlock normalColors;

        /// <summary>はじめて呼んだときにボタンを並べる。2回目からは数とハイライトだけ直す。</summary>
        public void Setup(IEnumerable<PartCategory> categories, Func<PartCategory, int> count, PartCategory? initial)
        {
            countOf = count;
            if (!built)
            {
                built = true;
                Selected = initial;
                if (buttonTemplate != null)
                {
                    buttonTemplate.gameObject.SetActive(false);
                    normalColors = buttonTemplate.colors;
                }
                if (groupLabelTemplate != null) groupLabelTemplate.gameObject.SetActive(false);
                AddButton(null);
                string lastGroup = null;
                foreach (PartCategory c in categories)
                {
                    string group = c == PartCategory.Chassis ? "車種" : PartCategories.IsPerformance(c) ? "性能" : "装飾";
                    if (group != lastGroup && groupLabelTemplate != null)
                    {
                        Text g = Instantiate(groupLabelTemplate, transform);
                        g.gameObject.SetActive(true);
                        g.text = group;
                        lastGroup = group;
                    }
                    AddButton(c);
                }
            }
            Refresh();
        }

        void AddButton(PartCategory? c)
        {
            if (buttonTemplate == null) return;
            Button b = Instantiate(buttonTemplate, transform);
            b.gameObject.SetActive(true);
            b.gameObject.name = "Category_" + (c.HasValue ? c.Value.ToString() : "All");
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() => Select(c));
            buttons.Add(new KeyValuePair<PartCategory?, Button>(c, b));
        }

        public void Select(PartCategory? c)
        {
            if (Selected == c) return;
            Selected = c;
            Refresh();
            if (Changed != null) Changed();
        }

        /// <summary>このカテゴリを今の一覧に出すか。</summary>
        public bool Shows(PartCategory c) { return !Selected.HasValue || Selected.Value == c; }

        void Refresh()
        {
            int total = 0;
            foreach (KeyValuePair<PartCategory?, Button> kv in buttons)
                if (kv.Key.HasValue && countOf != null) total += countOf(kv.Key.Value);
            foreach (KeyValuePair<PartCategory?, Button> kv in buttons)
            {
                bool on = kv.Key == Selected;
                int n = kv.Key.HasValue ? (countOf != null ? countOf(kv.Key.Value) : 0) : total;
                string name = kv.Key.HasValue ? ShortName(kv.Key.Value) : "すべて";
                Text t = kv.Value.GetComponentInChildren<Text>();
                if (t != null)
                {
                    t.supportRichText = true;
                    t.text = name + "  <size=" + Mathf.RoundToInt(t.fontSize * 0.8f) + "><color=#" + (n > 0 ? "c8c8c8" : "6a6a6a") + ">" + n + "</color></size>";
                    t.alignment = TextAnchor.MiddleLeft;
                }
                // 選んでいるカテゴリは赤く（ボタンの色の組み合わせごと替える。画像の色だけだと暗い色と掛け合わさる）
                ColorBlock cb = normalColors;
                if (on)
                {
                    cb.normalColor = SelectedColor;
                    cb.highlightedColor = Color.Lerp(SelectedColor, Color.white, 0.15f);
                    cb.selectedColor = Color.Lerp(SelectedColor, Color.white, 0.15f);
                }
                kv.Value.colors = cb;
            }
        }

        /// <summary>列に入る短い名前。</summary>
        static string ShortName(PartCategory c)
        {
            switch (c)
            {
                case PartCategory.Chassis: return "車種";
                case PartCategory.DecoLights: return "ライト・電飾";
                case PartCategory.FuelTank: return "燃料タンク";
            }
            return PartCategories.Name(c);
        }
    }
}
