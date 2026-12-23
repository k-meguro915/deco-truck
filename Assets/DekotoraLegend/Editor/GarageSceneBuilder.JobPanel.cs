using DekotoraLegend;
using UnityEditor;
using UnityEngine;
using Text = UnityEngine.UI.Text;

/// <summary>
/// 依頼一覧の改修（2026-12-22）：
///   ・一覧の行の文字を大きく（依頼名・報酬 30、下の行 22、行の高さ 100。エリア名「東京」の 36 よりは小さい）。
///   ・地図の下の短い詳細をやめて、地図を列の下まで広げる。
///   ・依頼を決定すると、地図の上に詳細の枠（JobPanel）が開く。枠はいつも同じ所。キャンセルで閉じる。
///     （選んだ行と枠をつなぐ帯は、一覧をスクロールしたときに崩れるのでやめた。前の版の帯は RemoveJobPanelBridge が消す）
/// </summary>
public static partial class GarageSceneBuilder
{
    const float RowHeight = 100f;
    static readonly Color PanelInner = new Color(0.14f, 0.15f, 0.22f, 1f);   // 行のふだんの色と同じ（つながって見える）
    static readonly Color PanelEdge = new Color(1f, 0.45f, 0.35f, 1f);      // 選んだ行の縁と同じ
    static readonly Color PanelCardBack = new Color(0.09f, 0.1f, 0.15f, 1f);

    /// <summary>依頼の行のプレハブを、大きい文字にする。直したら true（もう大きければそのまま）。</summary>
    static bool EnlargeJobRows()
    {
        string path = PrefabFolder + "/JobRow.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return false;
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            JobRowView v = root.GetComponent<JobRowView>();
            if (v == null || v.titleText == null || v.titleText.fontSize >= 30 || v.cargoIcon != null) return false;
            UiFactory.Height(root.transform, RowHeight);
            ((RectTransform)root.transform).sizeDelta = new Vector2(((RectTransform)root.transform).sizeDelta.x, RowHeight);
            Vector2 top0 = new Vector2(0f, 1f), top1 = new Vector2(1f, 1f);
            // 依頼名：左上から、報酬の手前まで（長い名前は少し縮める）
            v.titleText.fontSize = 30;
            UiFactory.AnchorOffsets(v.titleText.rectTransform, top0, top1, top0, new Vector2(16f, -54f), new Vector2(-196f, -10f));
            Fit(v.titleText, 22);
            if (v.subText != null)
            {
                v.subText.fontSize = 22;
                UiFactory.AnchorOffsets(v.subText.rectTransform, top0, top1, top0, new Vector2(16f, -92f), new Vector2(-196f, -58f));
                Fit(v.subText, 16);
            }
            if (v.rewardText != null)
            {
                v.rewardText.fontSize = 30;
                PlaceRight(v.rewardText.rectTransform, 16f, 30f, 176f, 40f);
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log("[GarageSceneBuilder] 依頼の行の文字を大きくしました（依頼名・報酬 30、下の行 22、行の高さ 100）。");
            return true;
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void Fit(Text t, int min)
    {
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = min;
        t.resizeTextMaxSize = t.fontSize;
    }

    /// <summary>前の版の、行と枠をつなぐ帯を消す。消したら true。</summary>
    static bool RemoveJobPanelBridge(Transform canvas)
    {
        Transform bridge = canvas.Find("JobsPanel/JobBody/JobPanel/Bridge");
        if (bridge == null) return false;
        JobPanelView v = bridge.GetComponentInParent<JobPanelView>(true);
        Object.DestroyImmediate(bridge.gameObject);
        if (v != null) { v.bridge = null; EditorUtility.SetDirty(v); }
        Debug.Log("[GarageSceneBuilder] 依頼の行と詳細の枠をつなぐ帯を消しました。");
        return true;
    }

    /// <summary>
    /// 地図の下の短い詳細を、地図の上に開く詳細の枠に替える。替えたら true（もう枠があればそのまま）。
    /// </summary>
    static bool EnsureJobPanel(Transform canvas, GarageScene controller)
    {
        RectTransform body = canvas.Find("JobsPanel/JobBody") as RectTransform;
        RectTransform right = body != null ? body.Find("MapColumn") as RectTransform : null;
        if (right == null || body.Find("JobPanel") != null) return false;

        Transform oldDetail = right.Find("JobDetail");
        if (oldDetail != null) Object.DestroyImmediate(oldDetail.gameObject);
        RectTransform map = right.Find("AreaMap") as RectTransform;
        if (map != null) map.offsetMin = new Vector2(map.offsetMin.x, 0f);   // 地図を列の下まで

        JobPanelView panel = BuildJobPanel(body, right);
        SerializedObject so = new SerializedObject(controller);
        UiFactory.SetRef(so, "jobPanel", panel);
        UiFactory.SetRef(so, "jobDetail", panel.detail);
        so.ApplyModifiedPropertiesWithoutUndo();
        panel.gameObject.SetActive(false);
        Debug.Log("[GarageSceneBuilder] 依頼の詳細を、決定で地図の上に開く枠にしました（地図は列の下まで広げました）。");
        return true;
    }

    /// <summary>詳細の枠：JobBody いっぱいの入れ物に、地図の列と同じ大きさの枠（Clip）。</summary>
    static JobPanelView BuildJobPanel(RectTransform body, RectTransform mapColumn)
    {
        RectTransform root = UiFactory.Child("JobPanel", body);
        UiFactory.Stretch(root);
        root.SetAsLastSibling();
        JobPanelView v = root.gameObject.AddComponent<JobPanelView>();

        // ---- 枠（地図の列と同じ所。左から右へ見せていく）----
        RectTransform clip = UiFactory.Child("Clip", root);
        UiFactory.AnchorOffsets(clip, mapColumn.anchorMin, mapColumn.anchorMax, new Vector2(0.5f, 0.5f), mapColumn.offsetMin, mapColumn.offsetMax);
        v.clip = clip.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
        RectTransform frame = UiFactory.Child("Frame", clip);
        UiFactory.Stretch(frame);
        UiFactory.Fill(frame, PanelEdge, true).raycastTarget = true;   // 枠の上を押しても、後ろの地図に届かない
        RectTransform inner = UiFactory.Child("Inner", frame);
        UiFactory.Stretch(inner);
        inner.offsetMin = new Vector2(3f, 3f);
        inner.offsetMax = new Vector2(-3f, -3f);
        UiFactory.Fill(inner, PanelInner, true);
        v.detail = BuildPanelDetail(inner, out v.closeButton);

        EditorUtility.SetDirty(v);
        return v;
    }

    /// <summary>枠の中身：上に依頼名と報酬、届け先、荷物・納期・違約金のカード、説明、右下に「閉じる」「この仕事を受ける」。</summary>
    static JobDetailView BuildPanelDetail(RectTransform parent, out UnityEngine.UI.Button close)
    {
        JobDetailView v = parent.gameObject.AddComponent<JobDetailView>();
        v.compact = true;
        Color small = UiFactory.SmallColor;
        Color gold = new Color(1f, 0.85f, 0.35f);
        RectTransform body = UiFactory.Child("Body", parent);
        UiFactory.Stretch(body);
        v.body = body.gameObject;
        Vector2 t0 = new Vector2(0f, 1f), t1 = new Vector2(1f, 1f);

        // ---- 上：依頼名・報酬 ----
        v.titleText = UiFactory.Label("TitleText", body, "案件名", 40, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
        UiFactory.AnchorOffsets(v.titleText.rectTransform, t0, t1, t0, new Vector2(32f, -84f), new Vector2(-360f, -24f));
        Fit(v.titleText, 28);
        Text rewardName = Txt(body, "RewardName", "報酬", 0f, 0f, 0f, 0f, 20, FontStyle.Normal, small, TextAnchor.MiddleRight);
        PlaceRight(rewardName.rectTransform, 32f, 20f, 300f, 26f);
        v.rewardText = Txt(body, "RewardText", "¥0", 0f, 0f, 0f, 0f, 48, FontStyle.Bold, gold, TextAnchor.MiddleRight);
        PlaceRight(v.rewardText.rectTransform, 32f, 44f, 320f, 60f);

        // ---- 届け先（長距離は道筋・距離・高速料金・難度の行も）----
        v.destText = UiFactory.Label("DestText", body, "届け先", 25, FontStyle.Normal, Color.white, TextAnchor.UpperLeft);
        UiFactory.AnchorOffsets(v.destText.rectTransform, t0, t1, t0, new Vector2(32f, -206f), new Vector2(-32f, -104f));
        v.destText.horizontalOverflow = HorizontalWrapMode.Wrap;
        v.destText.verticalOverflow = VerticalWrapMode.Truncate;
        v.destText.lineSpacing = 1.1f;

        // ---- 荷物・納期・違約金のカード ----
        RectTransform cards = UiFactory.Child("Cards", body);
        UiFactory.AnchorOffsets(cards, t0, t1, t0, new Vector2(32f, -340f), new Vector2(-32f, -220f));
        string[] names = { "荷物", "納期", "違約金" };
        Text[] values = new Text[3];
        Text[] subs = new Text[3];
        for (int i = 0; i < 3; i++)
        {
            RectTransform card = UiFactory.Child("Card" + (i + 1), cards);
            UiFactory.AnchorOffsets(card, new Vector2(i / 3f, 0f), new Vector2((i + 1) / 3f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(i == 0 ? 0f : 8f, 0f), new Vector2(i == 2 ? 0f : -8f, 0f));
            UiFactory.Fill(card, PanelCardBack, true);
            Txt(card, "Name", names[i], 18f, 10f, 200f, 26f, 19, FontStyle.Normal, small);
            values[i] = UiFactory.Label("Value", card, "-", 28, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            UiFactory.AnchorOffsets(values[i].rectTransform, t0, t1, t0, new Vector2(18f, -76f), new Vector2(-12f, -38f));
            Fit(values[i], 18);
            subs[i] = UiFactory.Label("Sub", card, "", 20, FontStyle.Normal, small, TextAnchor.MiddleLeft);
            UiFactory.AnchorOffsets(subs[i].rectTransform, t0, t1, t0, new Vector2(18f, -110f), new Vector2(-12f, -80f));
            Fit(subs[i], 14);
        }
        v.cargoText = values[0];
        v.fragilityText = subs[0];   // 荷物のカードの下の行：左に壊れやすさ、右に重さ
        v.weightText = UiFactory.Label("Weight", subs[0].transform.parent, "", 20, FontStyle.Bold, small, TextAnchor.MiddleRight);
        UiFactory.AnchorOffsets(v.weightText.rectTransform, t0, t1, t0, new Vector2(18f, -110f), new Vector2(-16f, -80f));
        v.timeText = values[1];
        Object.DestroyImmediate(subs[1].gameObject);
        v.penaltyText = values[2];
        subs[2].text = "荷物が全部だめになったとき";

        // ---- 雨の夜の注意・説明 ----
        v.weatherText = UiFactory.Label("WeatherText", body, "", 21, FontStyle.Bold, new Color(0.62f, 0.85f, 1f), TextAnchor.MiddleLeft);
        UiFactory.AnchorOffsets(v.weatherText.rectTransform, t0, t1, t0, new Vector2(32f, -392f), new Vector2(-32f, -356f));
        Fit(v.weatherText, 16);
        v.descriptionText = UiFactory.Label("DescriptionText", body, "案件の説明", 25, FontStyle.Normal, new Color(0.84f, 0.85f, 0.9f), TextAnchor.UpperLeft);
        UiFactory.AnchorOffsets(v.descriptionText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(32f, 116f), new Vector2(-32f, -404f));
        v.descriptionText.horizontalOverflow = HorizontalWrapMode.Wrap;
        v.descriptionText.verticalOverflow = VerticalWrapMode.Truncate;
        v.descriptionText.lineSpacing = 1.2f;

        // ---- 右下：閉じる・受ける（受けられないときは解放の条件）----
        Vector2 br = new Vector2(1f, 0f);
        v.acceptButton = UiFactory.Button("AcceptButton", body, "この仕事を受ける", 72f, 28);
        UiFactory.Anchor((RectTransform)v.acceptButton.transform, br, br, br, new Vector2(-32f, 28f), new Vector2(340f, 72f));
        close = UiFactory.Button("CloseButton", body, "閉じる", 72f, 26);
        UiFactory.Anchor((RectTransform)close.transform, br, br, br, new Vector2(-388f, 28f), new Vector2(200f, 72f));
        RectTransform lockBox = UiFactory.Child("LockBox", body);
        UiFactory.Anchor(lockBox, br, br, br, new Vector2(-32f, 28f), new Vector2(340f, 72f));
        v.lockedText = Txt(lockBox, "LockedText", "人気 0 で受けられる", 0f, 0f, 340f, 32f, 20, FontStyle.Bold, UiFactory.Warn, TextAnchor.MiddleRight);
        UnityEngine.UI.Image meter = Box(lockBox, "LockMeter", 60f, 46f, 280f, 12f, MeterBack, true);
        v.lockFill = UiFactory.Child("LockFill", meter.transform);
        UiFactory.AnchorOffsets(v.lockFill, Vector2.zero, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        UiFactory.Fill(v.lockFill, new Color(1f, 0.42f, 0.62f), true);
        v.lockBox = lockBox.gameObject;
        lockBox.gameObject.SetActive(false);
        EditorUtility.SetDirty(v);
        return v;
    }
}
