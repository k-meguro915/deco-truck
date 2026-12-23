using UnityEditor;
using UnityEngine;
using Text = UnityEngine.UI.Text;
using DekotoraLegend;

/// <summary>
/// 依頼一覧の行と段の見出し：
///   行（JobRow）：左に荷物の絵、真ん中に件名と「注意の札・重さ・距離」または「解禁の条件」、右に報酬と納期
///   見出し（JobSection）：腕を見込んだ依頼・魅せる指名・いつもの便
/// 数は 1920×1080 の画面での大きさ。
/// </summary>
public static partial class GarageSceneBuilder
{
    const float RowTextLeft = 104f, RowRight = 14f, RowRewardWidth = 160f;
    static readonly Color BadgeBack = new Color(0.07f, 0.08f, 0.115f, 1f);
    static readonly Color CautionBack = new Color(0.23f, 0.17f, 0.07f, 1f), CautionText = new Color(1f, 0.72f, 0.29f, 1f);

    /// <summary>依頼の行のプレハブに、荷物の絵・注意の札・解禁の条件・納期を足す。直したら true（もうあればそのまま）。</summary>
    static bool DetailJobRows()
    {
        string path = PrefabFolder + "/JobRow.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return false;
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            JobRowView v = root.GetComponent<JobRowView>();
            if (v == null || v.titleText == null || v.rewardText == null || v.cargoIcon != null) return false;
            Transform t = root.transform;

            // ---- 左：荷物の絵と、信頼・人気の印 ----
            v.tileBack = Box(t, "Tile", 12f, 12f, 76f, 76f, CautionBack, true);
            v.cargoIcon = CargoIconAt(v.tileBack.transform, "CargoIcon", 14f, 14f, 48f);
            UnityEngine.UI.Image badge = Box(t, "Badge", 68f, 64f, 30f, 30f, BadgeBack);
            badge.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            v.badge = badge.gameObject;
            RectTransform star = UiFactory.Child("StatIcon", badge.transform);
            Place(star, 5f, 5f, 20f, 20f);
            v.badgeIcon = star.gameObject.AddComponent<StatIcon>();
            v.badgeIcon.raycastTarget = false;

            // ---- 件名と報酬 ----
            Vector2 top0 = new Vector2(0f, 1f), top1 = new Vector2(1f, 1f);
            v.titleText.fontSize = 28;
            UiFactory.AnchorOffsets(v.titleText.rectTransform, top0, top1, top0,
                new Vector2(RowTextLeft, -50f), new Vector2(-(RowRight + RowRewardWidth + 4f), -8f));
            Fit(v.titleText, 20);
            PlaceRight(v.rewardText.rectTransform, RowRight, 8f, RowRewardWidth, 42f);
            v.timeText = Txt(t, "TimeText", "納期 0:00", 0f, 0f, 0f, 0f, 20, FontStyle.Normal, Color.white, TextAnchor.MiddleRight);
            PlaceRight(v.timeText.rectTransform, RowRight, 55f, 130f, 32f);
            if (v.subText != null) Object.DestroyImmediate(v.subText.gameObject);
            v.subText = null;

            // ---- 下の行：受けられる依頼 ----
            RectTransform open = RowLine(t, "OpenLine");
            v.openLine = open.gameObject;
            v.cautionTags = new GameObject[2];
            v.cautionTexts = new Text[2];
            for (int i = 0; i < 2; i++)
            {
                RectTransform tag = UiFactory.Child("Caution" + (i + 1), open);
                UiFactory.Fill(tag, CautionBack, true);
                UiFactory.Height(tag, 30f);
                UnityEngine.UI.HorizontalLayoutGroup h = Row(tag, 0f);
                h.padding = new RectOffset(10, 10, 0, 0);
                v.cautionTags[i] = tag.gameObject;
                v.cautionTexts[i] = UiFactory.Label("Text", tag, "揺れ厳禁", 19, FontStyle.Bold, CautionText, TextAnchor.MiddleLeft);
            }
            v.plainText = UiFactory.Label("PlainText", open, "0.0t", 20, FontStyle.Normal, UiFactory.SmallColor, TextAnchor.MiddleLeft);

            // ---- 下の行：受けられない依頼 ----
            RectTransform lk = RowLine(t, "LockLine");
            v.lockLine = lk.gameObject;
            v.lockIcon = CargoIconAt(lk, "LockIcon", 0f, 0f, 22f);
            v.lockIcon.Kind = CargoKind.Lock;
            v.lockIcon.lineWidth = 2.2f;
            Width(v.lockIcon, 22f, 22f);
            v.needText = UiFactory.Label("NeedText", lk, "人気 0 で解禁", 20, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            RectTransform meter = UiFactory.Child("LockMeter", lk);
            UiFactory.Fill(meter, StatBack, true);
            Width(meter, 76f, 12f);
            v.lockMeter = meter.gameObject;
            RectTransform fill = UiFactory.Child("Fill", meter);
            UiFactory.AnchorOffsets(fill, Vector2.zero, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
            v.lockFill = UiFactory.Fill(fill, Color.white, true);
            v.leftText = UiFactory.Label("LeftText", lk, "あと 0", 20, FontStyle.Normal, UiFactory.SmallColor, TextAnchor.MiddleLeft);
            lk.gameObject.SetActive(false);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log("[GarageSceneBuilder] 依頼の行に、荷物の絵・注意の札・解禁の条件・納期を足しました。");
            return true;
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    /// <summary>段の見出しのプレハブが無ければ作って、つなぐ。変えたら true。</summary>
    static bool EnsureJobSections(GarageScene controller)
    {
        JobSectionView prefab = JobSectionPrefab();
        SerializedObject so = new SerializedObject(controller);
        if (so.FindProperty("jobSectionPrefab").objectReferenceValue == prefab) return false;
        UiFactory.SetRef(so, "jobSectionPrefab", prefab);
        so.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[GarageSceneBuilder] 依頼一覧を、3つの段（腕を見込んだ依頼・魅せる指名・いつもの便）に分けました。");
        return true;
    }

    static JobSectionView JobSectionPrefab()
    {
        JobSectionView existing = LoadPrefab<JobSectionView>("JobSection");
        if (existing != null) return existing;
        UiFactory.EnsureFolder(PrefabFolder);
        RectTransform rt = UiFactory.Child("JobSection", null);
        rt.sizeDelta = new Vector2(580f, 42f);
        JobSectionView v = rt.gameObject.AddComponent<JobSectionView>();
        UiFactory.Height(rt, 42f);
        RectTransform icon = UiFactory.Child("StatIcon", rt);
        Place(icon, 4f, 7f, 26f, 26f);
        v.statIcon = icon.gameObject.AddComponent<StatIcon>();
        v.statIcon.raycastTarget = false;
        v.boxIcon = CargoIconAt(rt, "BoxIcon", 4f, 7f, 26f);
        v.nameText = Txt(rt, "NameText", "いつもの便", 40f, 2f, 280f, 36f, 23, FontStyle.Bold, Color.white);
        v.nextText = Txt(rt, "NextText", "次は 人気 0 で解禁", 0f, 0f, 0f, 0f, 19, FontStyle.Normal, UiFactory.SmallColor, TextAnchor.MiddleRight);
        PlaceRight(v.nextText.rectTransform, 4f, 2f, 240f, 36f);
        RectTransform line = UiFactory.Child("Line", rt);
        UiFactory.AnchorOffsets(line, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 2f));
        v.line = UiFactory.Fill(line, Color.white);
        return SavePrefab<JobSectionView>(rt.gameObject);
    }

    static CargoIcon CargoIconAt(Transform parent, string name, float x, float y, float size)
    {
        RectTransform rt = UiFactory.Child(name, parent);
        Place(rt, x, y, size, size);
        CargoIcon c = rt.gameObject.AddComponent<CargoIcon>();
        c.raycastTarget = false;
        return c;
    }

    /// <summary>行の下半分（件名の下）の、左から詰めて並べる帯。</summary>
    static RectTransform RowLine(Transform parent, string name)
    {
        RectTransform rt = UiFactory.Child(name, parent);
        UiFactory.AnchorOffsets(rt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(RowTextLeft, -88f), new Vector2(-126f, -54f));
        Row(rt, 8f);
        return rt;
    }

    static UnityEngine.UI.HorizontalLayoutGroup Row(RectTransform rt, float spacing)
    {
        UnityEngine.UI.HorizontalLayoutGroup h = rt.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        return h;
    }

    static void Width(Component c, float w, float h)
    {
        UnityEngine.UI.LayoutElement le = UiFactory.Height(c, h);
        le.minWidth = w;
        le.preferredWidth = w;
    }
}
