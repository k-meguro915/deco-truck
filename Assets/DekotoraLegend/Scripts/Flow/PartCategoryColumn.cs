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

        /// <summary>ボタンの右端に数を出すか（列が細い画面では出さない。Setup の前に決める）。</summary>
        public bool ShowCounts { get; set; } = true;

        /// <summary>選んでいるカテゴリ（null は「すべて」）。</summary>
        public PartCategory? Selected { get; private set; }

        /// <summary>カテゴリを選び直したとき。</summary>
        public event Action Changed;

        readonly List<KeyValuePair<PartCategory?, Button>> buttons = new List<KeyValuePair<PartCategory?, Button>>();
        Func<PartCategory, int> countOf;
        bool built;


        /// <summary>はじめて呼んだときにボタンを並べる。2回目からは数とハイライトだけ直す。</summary>
        public void Setup(IEnumerable<PartCategory> categories, Func<PartCategory, int> count, PartCategory? initial)
        {
            countOf = count;
            if (!built)
            {
                built = true;
                Selected = initial;
                if (buttonTemplate != null)
                    buttonTemplate.gameObject.SetActive(false);
                if (groupLabelTemplate != null) groupLabelTemplate.gameObject.SetActive(false);
                AddButton(null);
                string lastGroup = null;
                foreach (PartCategory c in categories)
                {
                    string group = c == PartCategory.Chassis ? "車種" : PartCategories.IsPerformance(c) ? "性能" : "装飾";
                    if (group != lastGroup && group != "車種" && groupLabelTemplate != null)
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
            // 右端に数。名前とは別の文字にして、右でそろえる
            Text label = b.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                Text count = ShowCounts ? Instantiate(label, b.transform) : null;
                label.alignment = TextAnchor.MiddleLeft;
                label.rectTransform.offsetMin = new Vector2(16f, 0f);
                if (count != null)
                {
                    count.name = "Count";
                    count.alignment = TextAnchor.MiddleRight;
                    count.rectTransform.offsetMax = new Vector2(-14f, 0f);
                }
                UiButtonSkin.Of(b).Recollect();
                UiTheme.ApplyTo(b.gameObject);
            }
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
                Transform label = kv.Value.transform.Find("Label"), count = kv.Value.transform.Find("Count");
                if (label != null) label.GetComponent<Text>().text = name;
                if (count != null) count.GetComponent<Text>().text = n.ToString();
                UiButtonSkin.SetOn(kv.Value, on);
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
