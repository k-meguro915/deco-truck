// 設定画面（SettingsPanel）のプレハブを作り、タイトル・車庫・走行のシーンの Canvas に置く（エディタ専用）
// ・プレハブは Assets/DekotoraLegend/UI/Settings/SettingsPanel.prefab。3 つのシーンは同じプレハブを置くので、見た目はプレハブで直せば全部に効く
// ・すでにあるプレハブは作り直さない（手で直した内容を消さないため）。Items に無い項目の行だけを足す
// ・項目を足すときは、GameSettings の SettingKey と Defs に足してから、下の Items に 1 行足し、「シーンツール → 設定画面 → 足りない項目を足す」
// ・各シーンの「UI を作る」が、Canvas に設定画面とそれを開くボタンが無ければ置く
using System.Collections.Generic;
using DekotoraLegend;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using Text = UnityEngine.UI.Text;

public static class SettingsUiBuilder
{
    const string PrefabFolder = "Assets/DekotoraLegend/UI/Settings";
    const string PrefabPath = PrefabFolder + "/SettingsPanel.prefab";
    public const string PanelName = "SettingsPanel";
    public const string ButtonName = "SettingsButton";

    /// <summary>設定画面に並べる項目（上から順）。</summary>
    static readonly KeyValuePair<SettingKey, string>[] Items =
    {
        new KeyValuePair<SettingKey, string>(SettingKey.MasterVolume, "全体の音量"),
        new KeyValuePair<SettingKey, string>(SettingKey.BgmVolume, "BGM"),
        new KeyValuePair<SettingKey, string>(SettingKey.SeVolume, "効果音"),
    };

    [DekoTool(DekoToolKind.Scene, "設定画面", "足りない項目を足す", 70, "設定画面のプレハブが無ければ作り、Items にあってプレハブに無い項目の行を足す")]
    public static void EnsurePrefabFromMenu()
    {
        SettingsPanel p = Prefab();
        if (p != null) Selection.activeObject = p.gameObject;
    }

    /// <summary>設定画面のプレハブ（無ければ作る。あれば足りない項目の行だけ足す）。</summary>
    public static SettingsPanel Prefab()
    {
        SettingsPanel existing = AssetDatabase.LoadAssetAtPath<SettingsPanel>(PrefabPath);
        if (existing != null)
        {
            AddMissingRows();
            return AssetDatabase.LoadAssetAtPath<SettingsPanel>(PrefabPath);
        }
        UiFactory.EnsureFolder(PrefabFolder);

        // ---- 幕（後ろを押せないようにする）----
        RectTransform cover = UiFactory.Child(PanelName, null);
        UiFactory.Stretch(cover);
        UiFactory.Fill(cover, new Color(0f, 0f, 0f, 0.7f)).raycastTarget = true;
        SettingsPanel panel = cover.gameObject.AddComponent<SettingsPanel>();

        // ---- 窓 ----
        RectTransform window = UiFactory.Panel("Window", cover);
        UiFactory.Anchor(window, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(960f, 640f));
        window.GetComponent<UnityEngine.UI.Image>().color = new Color(0.02f, 0.02f, 0.04f, 0.97f);
        UnityEngine.UI.VerticalLayoutGroup v = window.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
        v.spacing = 14f;
        v.padding = new RectOffset(44, 44, 32, 32);
        UiFactory.Para("HeaderText", window, "設定", UiFactory.TitleSize, Color.white, true);
        UiFactory.Para("NoteText", window, "変えた値はすぐに効き、次に遊ぶときも残る。", UiFactory.SmallSize, UiFactory.SmallColor);
        UiFactory.Spacer(window, 6f).GetComponent<UnityEngine.UI.LayoutElement>().flexibleHeight = 0f;

        RectTransform items = UiFactory.Child("Items", window);
        UiFactory.Vertical(items, 10f);
        foreach (KeyValuePair<SettingKey, string> it in Items) BuildRow(items, it.Key, it.Value);

        UiFactory.Spacer(window, 12f);
        UnityEngine.UI.Button reset = UiFactory.Button("ResetButton", window, "はじめの値に戻す", 52f, 24);
        UnityEngine.UI.Button close = UiFactory.Button("CloseButton", window, "閉じる", 64f, 30);
        UnityEventTools.AddPersistentListener(reset.onClick, panel.ResetToDefaults);
        UnityEventTools.AddPersistentListener(close.onClick, panel.Close);

        SerializedObject so = new SerializedObject(panel);
        UiFactory.SetRef(so, "items", items);
        UiFactory.SetRef(so, "closeButton", close);
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(cover.gameObject, PrefabPath);
        Object.DestroyImmediate(cover.gameObject);
        Debug.Log("[SettingsUiBuilder] 設定画面のプレハブを " + PrefabPath + " に作りました。");
        return saved.GetComponent<SettingsPanel>();
    }

    /// <summary>名前・スライダー・値の 1 行。</summary>
    static SettingsSliderRow BuildRow(Transform parent, SettingKey key, string name)
    {
        RectTransform row = UiFactory.Child("Row_" + key, parent);
        UiFactory.Height(row, 72f);
        UiFactory.Fill(row, UiFactory.ItemColor, true);
        UnityEngine.UI.HorizontalLayoutGroup h = row.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        h.padding = new RectOffset(24, 24, 10, 10);
        h.spacing = 24f;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;

        Text label = UiFactory.Label("Label", row, name, UiFactory.BodySize, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
        label.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredWidth = 220f;
        UnityEngine.UI.Slider slider = UiFactory.Slider("Slider", row, 40f);
        slider.GetComponent<UnityEngine.UI.LayoutElement>().flexibleWidth = 1f;
        Text value = UiFactory.Label("ValueText", row, "100", UiFactory.BodySize, FontStyle.Bold, Color.white, TextAnchor.MiddleRight);
        value.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredWidth = 80f;

        SettingsSliderRow view = row.gameObject.AddComponent<SettingsSliderRow>();
        SerializedObject so = new SerializedObject(view);
        so.FindProperty("key").enumValueIndex = (int)key;
        UiFactory.SetRef(so, "label", label);
        UiFactory.SetRef(so, "slider", slider);
        UiFactory.SetRef(so, "valueText", value);
        so.ApplyModifiedPropertiesWithoutUndo();
        return view;
    }

    /// <summary>プレハブに無い項目の行を、Items の順になるよう足す（手で直したほかの行はそのまま）。</summary>
    static void AddMissingRows()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        bool changed = false;
        try
        {
            SettingsPanel panel = root.GetComponent<SettingsPanel>();
            Transform items = panel != null && panel.Items != null ? panel.Items : root.transform;
            HashSet<SettingKey> have = new HashSet<SettingKey>();
            foreach (SettingsSliderRow r in root.GetComponentsInChildren<SettingsSliderRow>(true)) have.Add(r.Key);
            int index = 0;
            foreach (KeyValuePair<SettingKey, string> it in Items)
            {
                if (have.Contains(it.Key))
                {
                    foreach (SettingsSliderRow r in items.GetComponentsInChildren<SettingsSliderRow>(true))
                        if (r.Key == it.Key && r.transform.parent == items) index = r.transform.GetSiblingIndex() + 1;
                    continue;
                }
                SettingsSliderRow row = BuildRow(items, it.Key, it.Value);
                row.transform.SetSiblingIndex(Mathf.Min(index, items.childCount - 1));
                index = row.transform.GetSiblingIndex() + 1;
                changed = true;
            }
            if (changed)
            {
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log("[SettingsUiBuilder] 設定画面のプレハブに足りない項目の行を足しました。");
            }
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    /// <summary>Canvas に設定画面（プレハブ）を置く。無ければ置き、あればそれを返す。added は置いたら true。</summary>
    public static SettingsPanel EnsureIn(Transform canvas, out bool added)
    {
        added = false;
        Transform found = canvas.Find(PanelName);
        SettingsPanel panel = found != null ? found.GetComponent<SettingsPanel>() : null;
        if (panel != null) return panel;
        SettingsPanel prefab = Prefab();
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab.gameObject, canvas);
        go.name = PanelName;
        RectTransform rt = (RectTransform)go.transform;
        UiFactory.Stretch(rt);
        rt.SetAsLastSibling();
        go.SetActive(false);
        added = true;
        return go.GetComponent<SettingsPanel>();
    }

    /// <summary>設定を開くボタンを作る（OnClick に panel.Open をつなぐ）。</summary>
    public static UnityEngine.UI.Button MakeOpenButton(Transform parent, SettingsPanel panel, float height, int fontSize)
    {
        UnityEngine.UI.Button b = UiFactory.Button(ButtonName, parent, "設定", height, fontSize);
        UnityEventTools.AddPersistentListener(b.onClick, panel.Open);
        return b;
    }
}
