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

    const float JobsBackHeight = 48f, JobsBackGap = 10f;

    /// <summary>
    /// 上の帯を外した分、依頼一覧のパネルを上へ伸ばす。「ハブに戻る」は一覧の列の下（一覧と同じ幅）へ移し、
    /// 空いた右下は依頼内容（地図の下の詳細）を縦に伸ばして使う。直したら true。
    /// </summary>
    const float JobsDetailHeight = AreaDetailHeight + JobsBackHeight + 8f;   // 前の版の「ハブに戻る」（とその上の間）の分を足す

    static bool TidyJobsLayout(Transform canvas)
    {
        Transform jobs = canvas.Find("JobsPanel");
        RectTransform left = jobs != null ? jobs.Find("JobBody/AreaColumn") as RectTransform : null;
        if (left == null) return false;   // エリア別でない
        bool changed = false;

        // 「ハブに戻る」：一覧の列の下に 1 つだけ（前の版の作り直しで増えたものは消す）
        Transform back = null;
        for (int i = 0; i < left.childCount; i++)
        {
            Transform c = left.GetChild(i);
            if (c.name != "BackToHubButton") continue;
            if (back == null) back = c;
            else { Object.DestroyImmediate(c.gameObject); i--; changed = true; }
        }
        Transform panelBack = jobs.Find("BackToHubButton");
        if (panelBack != null)
        {
            if (back == null) { back = panelBack; back.SetParent(left, false); }
            else Object.DestroyImmediate(panelBack.gameObject);
            changed = true;
        }
        if (back == null) return changed;

        RectTransform jobsRt = (RectTransform)jobs;
        if (canvas.Find("StatusBar") == null && jobsRt.offsetMax.y != -40f)
        {
            jobsRt.offsetMax = new Vector2(jobsRt.offsetMax.x, -40f);   // 上の帯を外した分、上へ
            changed = true;
        }

        RectTransform backRt = (RectTransform)back;
        UnityEngine.UI.LayoutElement le = back.GetComponent<UnityEngine.UI.LayoutElement>();
        if (le != null) le.ignoreLayout = true;
        UiFactory.Anchor(backRt, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, JobsBackHeight));
        RectTransform scroll = left.Find("JobScroll") as RectTransform;
        if (scroll != null) scroll.offsetMin = new Vector2(scroll.offsetMin.x, JobsBackHeight + JobsBackGap);

        // 空いた右下は依頼内容に（何度実行しても同じ高さ）
        Transform right = jobs.Find("JobBody/MapColumn");
        RectTransform detail = right != null ? right.Find("JobDetail") as RectTransform : null;
        RectTransform map = right != null ? right.Find("AreaMap") as RectTransform : null;
        if (detail != null && detail.sizeDelta.y != JobsDetailHeight)
        {
            detail.sizeDelta = new Vector2(detail.sizeDelta.x, JobsDetailHeight);
            changed = true;
        }
        if (detail != null && map != null && map.offsetMin.y != JobsDetailHeight + 14f)   // 詳細を地図の上の枠にした版では、地図は下まで
        {
            map.offsetMin = new Vector2(map.offsetMin.x, JobsDetailHeight + 14f);
            changed = true;
        }
        if (changed) Debug.Log("[GarageSceneBuilder] 依頼一覧を上へ伸ばし、「ハブに戻る」を一覧の下へ移して、空いた分を依頼内容に使いました。");
        return changed;
    }

    /// <summary>
    /// 地図の下の依頼内容を、伸ばした高さに合わせて並べ直す：文字を一回り大きく、説明は下の端まで、
    /// 「この仕事を受ける」（と解放の条件）は右下に。直したら true（もう今の大きさならそのまま）。
    /// </summary>
    static bool RelayoutJobDetail(Transform canvas)
    {
        RectTransform body = canvas.Find("JobsPanel/JobBody/MapColumn/JobDetail/Body") as RectTransform;
        if (body == null) return false;
        Text title = Find<Text>(body, "TitleText");
        if (title == null || title.fontSize >= 34) return false;

        const float x0 = 24f, pad = 16f;
        Restyle(body, "TitleText", x0, 14f, 790f, 46f, 34);
        Restyle(body, "DestText", x0, 62f, 790f, 36f, 25);
        Restyle(body, "CargoName", x0, 106f, 64f, 36f, 21);
        Restyle(body, "CargoText", x0 + 64f, 106f, 230f, 36f, 24);
        Restyle(body, "TimeName", x0 + 310f, 106f, 64f, 36f, 21);
        Restyle(body, "TimeText", x0 + 374f, 106f, 140f, 36f, 24);
        Restyle(body, "PenaltyName", x0 + 530f, 106f, 86f, 36f, 21);
        Restyle(body, "PenaltyText", x0 + 616f, 106f, 180f, 36f, 24);

        // 説明：行の下から、枠の下の端まで
        Text desc = Find<Text>(body, "DescriptionText");
        if (desc != null)
        {
            desc.fontSize = 21;
            desc.lineSpacing = 1.1f;
            UiFactory.AnchorOffsets(desc.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x0, pad), new Vector2(x0 + 790f, -152f));
        }

        // 受けるボタンと解放の条件：右下に
        Vector2 br = new Vector2(1f, 0f);
        Transform accept = body.Find("AcceptButton");
        if (accept != null) UiFactory.Anchor((RectTransform)accept, br, br, br, new Vector2(-24f, pad), new Vector2(300f, 64f));
        Text acceptLabel = accept != null ? accept.GetComponentInChildren<Text>(true) : null;
        if (acceptLabel != null) acceptLabel.fontSize = 26;
        Transform lockBox = body.Find("LockBox");
        if (lockBox != null) UiFactory.Anchor((RectTransform)lockBox, br, br, br, new Vector2(-24f, pad), new Vector2(300f, 64f));
        Debug.Log("[GarageSceneBuilder] 依頼内容の文字を大きくし、「この仕事を受ける」を右下へ下げました。");
        return true;
    }

    static T Find<T>(Transform parent, string name) where T : Component
    {
        Transform t = parent.Find(name);
        return t != null ? t.GetComponent<T>() : null;
    }

    static void Restyle(Transform parent, string name, float x, float y, float w, float h, int size)
    {
        Text t = Find<Text>(parent, name);
        if (t == null) return;
        t.fontSize = size;
        Place(t.rectTransform, x, y, w, h);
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
        FillAreaHeader(hdr.transform, v);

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

    /// <summary>
    /// 見出しの中身：左にエリア名と依頼数、右に信頼度・人気度の列（印と項目名・大きい数字・棒）。
    /// 高さは AreaHeaderHeight のまま（一覧の広さを変えない）。
    /// </summary>
    static void FillAreaHeader(Transform hdr, AreaPanelView v)
    {
        v.nameText = Txt(hdr, "AreaName", "東京", 22f, 16f, 176f, 48f, 36, FontStyle.Bold, Color.white);
        v.countText = Txt(hdr, "AreaCount", "依頼 0 / 0", 22f, 82f, 176f, 40f, 24, FontStyle.Normal, Color.white);
        v.trustText = StatColumn(hdr, "Trust", "信頼度", StatIcon.Kind.Shield, 204f, new Color(0.35f, 0.85f, 1f), out v.trustFill);
        v.popularityText = StatColumn(hdr, "Popularity", "人気度", StatIcon.Kind.Star, 400f, new Color(1f, 0.62f, 0.88f), out v.popularityFill);
    }

    /// <summary>見出しの中の1列（左の仕切り・印・項目名・大きい数字・棒）。x は仕切りの位置。値の Text を返す。</summary>
    static Text StatColumn(Transform parent, string key, string label, StatIcon.Kind kind, float x, Color on, out RectTransform fill)
    {
        Box(parent, key + "Line", x, 18f, 2f, 104f, StatBack);
        float left = x + 18f, w = 164f;
        RectTransform iconRt = UiFactory.Child(key + "Icon", parent);
        Place(iconRt, left, 18f, 26f, 26f);
        StatIcon icon = iconRt.gameObject.AddComponent<StatIcon>();
        icon.kind = kind;
        icon.color = on;
        icon.raycastTarget = false;
        Txt(parent, key + "Name", label, left + 34f, 14f, w - 34f, 34f, 23, FontStyle.Bold, Color.white);
        Text value = Txt(parent, key + "Value", "0", left, 46f, w, 60f, 46, FontStyle.Bold, on);
        UnityEngine.UI.Image meter = Box(parent, key + "Meter", left, 112f, w, 12f, StatBack, true);
        fill = UiFactory.Child("Fill", meter.transform);
        UiFactory.AnchorOffsets(fill, Vector2.zero, new Vector2(0.3f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        UiFactory.Fill(fill, on, true);
        return value;
    }

    static readonly Color StatBack = new Color(0.19f, 0.21f, 0.29f, 1f);   // 見出しの仕切りと、棒の下地

    /// <summary>前の版の見出し（細い棒が2行）を、信頼度・人気度を大きく並べた形に作り替える。替えたら true。</summary>
    static bool EnsureAreaHeader(Transform canvas)
    {
        AreaPanelView v = canvas.GetComponentInChildren<AreaPanelView>(true);
        Transform hdr = v != null ? v.transform.Find("AreaHeader") : null;
        if (hdr == null || hdr.Find("TrustIcon") != null) return false;
        for (int i = hdr.childCount - 1; i >= 0; i--) Object.DestroyImmediate(hdr.GetChild(i).gameObject);
        FillAreaHeader(hdr, v);
        EditorUtility.SetDirty(v);
        Debug.Log("[GarageSceneBuilder] 依頼一覧のエリアの見出しを、信頼度・人気度を大きく並べた形にしました。");
        return true;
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
