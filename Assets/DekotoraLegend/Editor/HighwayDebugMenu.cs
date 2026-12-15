// 長距離便の確認用の道具（エディタ専用。確認ツールのウィンドウに出る）
// ・長距離便を車庫の一覧に並べる／並べない（ふだんは並べる。町の依頼だけで確かめたいときに外す）
// ・再生中に信頼と人気を増やす・減らす（出発IC の解放を確かめる用。依頼一覧を開き直すと反映される）
using DekotoraLegend;
using UnityEditor;
using UnityEngine;

public static class HighwayDebugMenu
{
    [DekoTool(DekoToolKind.Debug, "長距離便", "長距離便を車庫に並べる", 10, "オン・オフ。外すと町の依頼だけになる（依頼一覧を開き直すと反映）", Checked = nameof(IncludeOn))]
    static void ToggleInclude()
    {
        bool on = !EditorPrefs.GetBool(JobGenerator.IncludeHighwayPref, true);
        EditorPrefs.SetBool(JobGenerator.IncludeHighwayPref, on);
        Debug.Log("[HighwayDebugMenu] 長距離便を車庫に" + (on ? "並べます" : "並べません") + "（依頼一覧を開き直すと反映）");
    }

    static bool IncludeOn() { return EditorPrefs.GetBool(JobGenerator.IncludeHighwayPref, true); }

    [DekoTool(DekoToolKind.Debug, "信頼と人気", "信頼と人気を +20", 20, "東京の分を増やす。出発 IC の解放の確かめ用（依頼一覧を開き直すと反映）", PlayOnly = true)]
    static void Up() { Add(20); }

    [DekoTool(DekoToolKind.Debug, "信頼と人気", "信頼と人気を -20", 21, "東京の分を減らす", PlayOnly = true)]
    static void Down() { Add(-20); }

    /// <summary>
    /// 信頼と評判（人気に足される）を変える。人気は見た目の分もあるので、評判だけを動かす。
    /// エリアごとに持つので、最初に開くエリア（東京）の分を動かす。
    /// </summary>
    static void Add(int d)
    {
        PlayerState s = MainGameManager.Instance.State;
        if (s == null) return;
        s.AddTrust(AreaCatalog.HomeId, d);
        s.AddFame(AreaCatalog.HomeId, d);
        Debug.Log("[HighwayDebugMenu] 信頼 " + s.trust + "・人気 " + s.Popularity + "（依頼一覧を開き直すと反映）");
    }
}
