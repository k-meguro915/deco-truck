using DekotoraLegend;
using UnityEditor;
using UnityEngine;
using Text = UnityEngine.UI.Text;

/// <summary>
/// 車庫の案件選択を「エリア別」にする：左に都道府県のタブ・エリアの見出し・依頼の一覧、右に関東の地図と短い詳細。
/// タブ（L / R）でエリアを切り替えると、一覧がそのエリアの依頼になり、地図のその都県がハイライトされる。
/// </summary>
public static partial class GarageSceneBuilder
{
    const float AreaColumnWidth = 600f;
    const float AreaTabsHeight = 52f;
    const float AreaHeaderHeight = 140f;
    const float AreaListTop = AreaTabsHeight + 12f + AreaHeaderHeight + 14f;
    const float AreaDetailHeight = 200f;

    static readonly Color AreaAccent = new Color(1f, 0.45f, 0.35f, 1f);
    static readonly Color MeterBack = new Color(0.15f, 0.16f, 0.22f, 1f);
    static readonly Color IconBack = new Color(0.11f, 0.12f, 0.18f, 1f);   // 天気の絵の丸い台

    /// <summary>
    /// 案件選択に地図が無ければ、エリア別の配置にする（一覧のプレハブ JobRow はそのまま使う）。作ったら true。
    /// 前の詳細（JobDetail）は消して、地図の下の短い詳細に作り直す。
    /// </summary>
    static bool EnsureAreaJobs(Transform canvas, GarageScene controller)
    {
        SerializedObject so = new SerializedObject(controller);
        // 今の版（タブと地図をエリアのアセットから再生時に並べる）なら、そのまま
        AreaMapView oldMap = so.FindProperty("areaMap").objectReferenceValue as AreaMapView;
        AreaPanelView oldPanel = so.FindProperty("areaPanel").objectReferenceValue as AreaPanelView;
        bool hasForecast = oldMap != null && oldMap.transform.parent != null && oldMap.transform.parent.Find("WeekForecast") != null;   // 前の版の週間予報の帯
        if (oldMap != null && oldMap.labelTemplate != null && oldMap.iconTemplate != null && !hasForecast
            && oldPanel != null && oldPanel.tabTemplate != null) return false;
        Transform jobs = canvas.Find("JobsPanel");
        RectTransform body = jobs != null ? jobs.Find("JobBody") as RectTransform : null;
        if (body == null) return false;
        RectTransform scroll = body.Find("JobScroll") as RectTransform;
        if (scroll == null) scroll = body.Find("AreaColumn/JobScroll") as RectTransform;
        if (scroll == null) return false;

        // パネルを画面の横いっぱいに（右に地図を置く）
        UiFactory.AnchorOffsets((RectTransform)jobs, Vector2.zero, Vector2.one, new Vector2(0f, 1f), new Vector2(40f, 40f), new Vector2(-40f, -90f));
        Transform header = jobs.Find("HeaderText");
        Text headerText = header != null ? header.GetComponent<Text>() : null;
        if (headerText != null) headerText.text = "依頼一覧";

        // 前の詳細・作りかけを片付ける（一覧はいったん JobBody へ戻す）
        scroll.SetParent(body, false);
        foreach (string n in new[] { "JobDetail", "AreaColumn", "MapColumn" })
        {
            Transform old = body.Find(n);
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }

        // ---- 左：タブ・見出し・一覧 ----
        RectTransform left = UiFactory.Child("AreaColumn", body);
        UiFactory.AnchorOffsets(left, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(AreaColumnWidth, 0f));
        AreaPanelView panel = BuildAreaPanel(left);
        scroll.SetParent(left, false);
        UiFactory.AnchorOffsets(scroll, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0f, -AreaListTop));
        panel.emptyText.transform.SetAsLastSibling();

        // ---- 右：地図と短い詳細 ----
        RectTransform right = UiFactory.Child("MapColumn", body);
        UiFactory.AnchorOffsets(right, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(AreaColumnWidth + 24f, 0f), Vector2.zero);
        AreaMapView map = BuildAreaMap(right);
        JobDetailView detail = BuildCompactJobDetail(right);

        UiFactory.SetRef(so, "areaPanel", panel);
        UiFactory.SetRef(so, "areaMap", map);
        UiFactory.SetRef(so, "jobDetail", detail);
        if (so.FindProperty("jobRowPrefab").objectReferenceValue == null) UiFactory.SetRef(so, "jobRowPrefab", JobRowPrefab());
        so.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[GarageSceneBuilder] 案件選択をエリア別（左に都道府県のタブと一覧・右に地図）にしました。");
        return true;
    }

    /// <summary>エリアのタブ（L・エリアの数だけ・R）と、エリアの見出し。</summary>
    static AreaPanelView BuildAreaPanel(RectTransform left)
    {
        AreaPanelView v = left.gameObject.AddComponent<AreaPanelView>();
        Color small = UiFactory.SmallColor;

        // ---- タブ ----
        RectTransform row = UiFactory.Child("AreaTabs", left);
        Place(row, 0f, 0f, AreaColumnWidth, AreaTabsHeight);
        v.prevButton = SmallButton(row, "PrevAreaButton", "L", 0f, 52f);
        v.nextButton = SmallButton(row, "NextAreaButton", "R", AreaColumnWidth - 52f, 52f);
        // タブはエリアのアセットから再生時に並べる（ここでは行と見本だけ）
        v.tabRow = UiFactory.Child("TabRow", row);
        Place(v.tabRow, 58f, 0f, AreaColumnWidth - 116f, AreaTabsHeight);
        UnityEngine.UI.HorizontalLayoutGroup h = v.tabRow.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        h.spacing = 4f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        UnityEngine.UI.Button tab = SmallButton(v.tabRow, "TabTemplate", "エリア", 0f, 60f);
        tab.GetComponent<UnityEngine.UI.LayoutElement>().minWidth = 40f;
        RectTransform mark = UiFactory.Child("On", tab.transform);
        UiFactory.Stretch(mark);
        mark.SetAsFirstSibling();   // 文字より奥
        UiFactory.Fill(mark, AreaAccent, true).enabled = false;
        tab.gameObject.SetActive(false);
        v.tabTemplate = tab;

        // ---- 見出し：エリア名・依頼数・信頼度・人気度 ----
        UnityEngine.UI.Image hdr = Box(left, "AreaHeader", 0f, AreaTabsHeight + 12f, AreaColumnWidth, AreaHeaderHeight, UiFactory.ItemColor, true);
        v.nameText = Txt(hdr.transform, "AreaName", "東京", 22f, 12f, 360f, 48f, 36, FontStyle.Bold, Color.white);
        v.countText = Txt(hdr.transform, "AreaCount", "依頼 0 / 0", 0f, 0f, 0f, 0f, 24, FontStyle.Normal, Color.white, TextAnchor.MiddleRight);
        PlaceRight(v.countText.rectTransform, 22f, 18f, 220f, 40f);
        v.trustText = MeterRowFor(hdr.transform, "Trust", "信頼度", 72f, new Color(0.35f, 0.85f, 1f), out v.trustFill);
        v.popularityText = MeterRowFor(hdr.transform, "Popularity", "人気度", 104f, new Color(1f, 0.62f, 0.88f), out v.popularityFill);

        // ---- 依頼が無いときの文 ----
        v.emptyText = Txt(left, "EmptyText", "このエリアの依頼はまだありません", 0f, AreaListTop + 24f, AreaColumnWidth, 40f, 21, FontStyle.Normal, small, TextAnchor.MiddleCenter);
        v.emptyText.gameObject.SetActive(false);
        EditorUtility.SetDirty(v);
        return v;
    }

    /// <summary>決まった場所に置く小さいボタン（文字の左右の余白を狭く）。</summary>
    static UnityEngine.UI.Button SmallButton(RectTransform parent, string name, string label, float x, float w)
    {
        UnityEngine.UI.Button b = UiFactory.Button(name, parent, label, AreaTabsHeight, 20);
        Place((RectTransform)b.transform, x, 0f, w, AreaTabsHeight);
        RectTransform t = (RectTransform)b.transform.Find("Label");
        t.offsetMin = new Vector2(2f, 0f);
        t.offsetMax = new Vector2(-2f, 0f);
        return b;
    }

    /// <summary>見出しの中の「名前・メーター・値」の1行。値の Text を返す。</summary>
    static Text MeterRowFor(Transform parent, string key, string label, float y, Color on, out RectTransform fill)
    {
        Txt(parent, key + "Name", label, 22f, y, 90f, 28f, 19, FontStyle.Normal, UiFactory.SmallColor);
        UnityEngine.UI.Image meter = Box(parent, key + "Meter", 116f, y + 9f, AreaColumnWidth - 116f - 100f, 10f, MeterBack, true);
        fill = UiFactory.Child("Fill", meter.transform);
        UiFactory.AnchorOffsets(fill, Vector2.zero, new Vector2(0.3f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        UiFactory.Fill(fill, on, true);
        Text value = Txt(parent, key + "Value", "0", 0f, 0f, 0f, 0f, 21, FontStyle.Bold, on, TextAnchor.MiddleRight);
        PlaceRight(value.rectTransform, 22f, y, 70f, 28f);
        return value;
    }

    /// <summary>右の地図（エリアの形と名前は再生時に並べる）。</summary>
    static AreaMapView BuildAreaMap(RectTransform right)
    {
        RectTransform box = UiFactory.Child("AreaMap", right);
        UiFactory.AnchorOffsets(box, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, AreaDetailHeight + 14f), Vector2.zero);
        UiFactory.Fill(box, new Color(0.06f, 0.07f, 0.125f, 0.92f), true);
        Txt(box, "MapTitle", "関東　今夜の天気", 20f, 12f, 260f, 26f, 17, FontStyle.Normal, UiFactory.SmallColor);

        RectTransform map = UiFactory.Child("Map", box);
        Vector2 c = new Vector2(0.5f, 0.5f);
        UiFactory.Anchor(map, c, c, c, Vector2.zero, new Vector2(540f, 440f));   // 大きさは再生時にエリアの形から決める
        AreaMapView v = box.gameObject.AddComponent<AreaMapView>();
        v.map = map;

        // 形と名前はエリアのアセットから再生時に並べる（ここでは名前の見本だけ）
        Text label = UiFactory.Label("LabelTemplate", map, "エリア", 17, FontStyle.Normal, v.offLabel, TextAnchor.MiddleCenter);
        UiFactory.Anchor(label.rectTransform, TopLeft, TopLeft, c, Vector2.zero, new Vector2(120f, 30f));
        label.gameObject.SetActive(false);
        v.labelTemplate = label;

        // 今夜の天気の絵の見本（名前の横に出す。丸い台の上に小さく）
        RectTransform icon = UiFactory.Child("WeatherTemplate", map);
        UiFactory.Anchor(icon, TopLeft, TopLeft, c, Vector2.zero, new Vector2(46f, 42f));
        v.iconTemplate = WeatherIconIn(icon);
        icon.gameObject.SetActive(false);
        EditorUtility.SetDirty(v);
        return v;
    }

    /// <summary>parent（46×42）を丸い台にして、天気の絵（5枚）を縮めて置き、出し分けの部品を付ける。</summary>
    static WeatherIconView WeatherIconIn(RectTransform parent)
    {
        UiFactory.Fill(parent, IconBack, true);
        GameObject[] icons = WeatherIcons(parent, 0f, 0f);
        RectTransform box = (RectTransform)icons[0].transform.parent;
        Vector2 c = new Vector2(0.5f, 0.5f);
        UiFactory.Anchor(box, c, c, c, Vector2.zero, new Vector2(72f, 64f));
        box.localScale = new Vector3(0.56f, 0.56f, 1f);
        // 三日月の欠けは台の色で塗る
        Transform shade = box.Find("Clear/MoonShade");
        if (shade != null) shade.GetComponent<UnityEngine.UI.Graphic>().color = IconBack;
        WeatherIconView v = parent.gameObject.AddComponent<WeatherIconView>();
        v.icons = icons;
        return v;
    }

    /// <summary>地図の下の短い詳細（件名・届け先・荷物・納期・違約金・説明、右に報酬と受けるボタン）。</summary>
    static JobDetailView BuildCompactJobDetail(RectTransform right)
    {
        RectTransform root = UiFactory.Child("JobDetail", right);
        UiFactory.Anchor(root, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, AreaDetailHeight));
        UiFactory.Fill(root, UiFactory.ItemColor, true);
        JobDetailView v = root.gameObject.AddComponent<JobDetailView>();
        v.compact = true;
        Color small = UiFactory.SmallColor;

        RectTransform body = UiFactory.Child("Body", root);
        UiFactory.Stretch(body);
        v.body = body.gameObject;

        // ---- 左：件名・届け先・条件・説明 ----
        v.titleText = Txt(body, "TitleText", "案件名", 24f, 12f, 780f, 42f, 30, FontStyle.Bold, Color.white);
        v.destText = Txt(body, "DestText", "届け先", 24f, 56f, 780f, 32f, 22, FontStyle.Normal, Color.white);
        Txt(body, "CargoName", "荷物", 24f, 96f, 56f, 32f, 19, FontStyle.Normal, small);
        v.cargoText = Txt(body, "CargoText", "-", 80f, 96f, 210f, 32f, 21, FontStyle.Bold, Color.white);
        Txt(body, "TimeName", "納期", 300f, 96f, 56f, 32f, 19, FontStyle.Normal, small);
        v.timeText = Txt(body, "TimeText", "-", 356f, 96f, 130f, 32f, 21, FontStyle.Bold, Color.white);
        Txt(body, "PenaltyName", "違約金", 500f, 96f, 76f, 32f, 19, FontStyle.Normal, small);
        v.penaltyText = Txt(body, "PenaltyText", "-", 576f, 96f, 210f, 32f, 21, FontStyle.Bold, Color.white);
        v.descriptionText = UiFactory.Label("DescriptionText", body, "案件の説明", 18, FontStyle.Normal, small, TextAnchor.UpperLeft);
        Place(v.descriptionText.rectTransform, 24f, 136f, 780f, 54f);
        v.descriptionText.horizontalOverflow = HorizontalWrapMode.Wrap;
        v.descriptionText.verticalOverflow = VerticalWrapMode.Truncate;

        // ---- 右：報酬と受けるボタン（受けられないときは解放の条件）----
        Text rewardName = Txt(body, "RewardName", "報酬", 0f, 0f, 0f, 0f, 18, FontStyle.Normal, small, TextAnchor.MiddleRight);
        PlaceRight(rewardName.rectTransform, 24f, 12f, 280f, 24f);
        v.rewardText = Txt(body, "RewardText", "¥0", 0f, 0f, 0f, 0f, 42, FontStyle.Bold, new Color(1f, 0.85f, 0.35f), TextAnchor.MiddleRight);
        PlaceRight(v.rewardText.rectTransform, 24f, 36f, 300f, 54f);
        v.acceptButton = UiFactory.Button("AcceptButton", body, "この仕事を受ける", 60f, 24);
        PlaceRight((RectTransform)v.acceptButton.transform, 24f, 116f, 280f, 60f);
        RectTransform lockBox = UiFactory.Child("LockBox", body);
        PlaceRight(lockBox, 24f, 110f, 300f, 64f);
        v.lockedText = Txt(lockBox, "LockedText", "人気 0 で受けられる", 0f, 0f, 300f, 28f, 18, FontStyle.Bold, UiFactory.Warn, TextAnchor.MiddleRight);
        UnityEngine.UI.Image meter = Box(lockBox, "LockMeter", 60f, 40f, 240f, 12f, MeterBack, true);
        v.lockFill = UiFactory.Child("LockFill", meter.transform);
        UiFactory.AnchorOffsets(v.lockFill, Vector2.zero, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        UiFactory.Fill(v.lockFill, new Color(1f, 0.42f, 0.62f), true);
        v.lockBox = lockBox.gameObject;
        lockBox.gameObject.SetActive(false);

        EditorUtility.SetDirty(v);
        return v;
    }
}
