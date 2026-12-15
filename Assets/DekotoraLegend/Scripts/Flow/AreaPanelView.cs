using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 依頼一覧の左上：エリアのタブ（L / R で切り替え）と、選んでいるエリアの見出し
    /// （エリア名・依頼数「クリア / 上限」・そのエリアの信頼度・人気度）。
    /// タブはエリア（AreaCatalog）の数だけ、再生時に tabTemplate を写して並べる（エリアを足せばタブも増える）。
    /// タブを押すと onPick を呼び、GarageScene が一覧と地図を切り替える。
    /// 組み立てはメニュー「車庫の UI を作る」（GarageSceneBuilder.BuildAreaPanel）。
    /// </summary>
    public class AreaPanelView : MonoBehaviour
    {
        [Tooltip("タブを並べる行（横に並べるレイアウト付き）")]
        public RectTransform tabRow;
        [Tooltip("タブの見本（非表示のまま置いておく）。子に、選んでいるときの塗り「On」と文字「Label」を持つ")]
        public Button tabTemplate;
        public Button prevButton;
        public Button nextButton;

        [Header("見出し")]
        public Text nameText;
        public Text countText;
        public Text trustText;
        public RectTransform trustFill;
        public Text popularityText;
        public RectTransform popularityFill;
        [Tooltip("このエリアに依頼が無いときに出す文")]
        public Text emptyText;

        [Header("色")]
        public Color tabOnText = new Color(0.1f, 0.04f, 0.03f, 1f);
        public Color tabOffText = new Color(0.79f, 0.8f, 0.85f, 1f);

        [Header("メーターの目安")]
        [Tooltip("信頼度のメーターがいっぱいになる値（そのエリアの信頼）")]
        public int trustFull = 100;
        [Tooltip("人気度のメーターがいっぱいになる値（そのエリアの人気）")]
        public int popularityFull = 100;

        /// <summary>タブ・L・R で選んだエリアの ID を渡す。</summary>
        public System.Action<string> onPick;

        class Tab { public string id; public Graphic mark; public Text label; }
        readonly List<Tab> tabs = new List<Tab>();
        string current = "";
        bool built;

        void Awake()
        {
            if (prevButton != null) prevButton.onClick.AddListener(() => Pick(AreaCatalog.Step(current, -1)));
            if (nextButton != null) nextButton.onClick.AddListener(() => Pick(AreaCatalog.Step(current, 1)));
            BuildTabs();
        }

        void Pick(string id) { if (onPick != null) onPick(id); }

        void BuildTabs()
        {
            if (built || tabRow == null || tabTemplate == null) return;
            built = true;
            tabTemplate.gameObject.SetActive(false);
            foreach (AreaData a in AreaCatalog.All)
            {
                Button b = Instantiate(tabTemplate, tabRow);
                b.name = "Tab_" + a.Id;
                b.gameObject.SetActive(true);
                string id = a.Id;
                b.onClick.AddListener(() => Pick(id));
                Transform mark = b.transform.Find("On");
                Transform label = b.transform.Find("Label");
                Tab t = new Tab
                {
                    id = id,
                    mark = mark != null ? mark.GetComponent<Graphic>() : null,
                    label = label != null ? label.GetComponent<Text>() : null,
                };
                if (t.label != null) t.label.text = a.displayName;
                tabs.Add(t);
            }
        }

        /// <summary>エリアの見出しとタブを出す。cleared・total は依頼数（クリア / 上限）。</summary>
        public void Show(string areaId, PlayerState s, int cleared, int total)
        {
            BuildTabs();
            current = areaId;
            foreach (Tab t in tabs)
            {
                bool on = t.id == areaId;
                if (t.mark != null) t.mark.enabled = on;
                if (t.label != null) t.label.color = on ? tabOnText : tabOffText;
            }
            if (nameText != null) nameText.text = AreaCatalog.Name(areaId) + "<size=20><color=#a9aec0>  エリア</color></size>";
            if (countText != null) countText.text = "<color=#a9aec0>依頼</color>  <b>" + cleared + "</b> / " + total;
            int trust = s != null ? s.AreaTrust(areaId) : 0;
            int pop = s != null ? s.AreaPopularity(areaId) : 0;
            if (trustText != null) trustText.text = trust.ToString();
            if (popularityText != null) popularityText.text = pop.ToString();
            SetFill(trustFill, (float)trust / Mathf.Max(1, trustFull));
            SetFill(popularityFill, (float)pop / Mathf.Max(1, popularityFull));
            if (emptyText != null) emptyText.gameObject.SetActive(total == 0);
        }

        static void SetFill(RectTransform fill, float t)
        {
            if (fill != null) fill.anchorMax = new Vector2(Mathf.Clamp01(t), 1f);
        }
    }
}
