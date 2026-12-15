// 長距離便の確認用メニュー（エディタ専用）
// ・長距離便を車庫の一覧に並べる／並べない（ふだんは並べる。町の依頼だけで確かめたいときに外す）
// ・再生中に信頼と人気を増やす・減らす（出発IC の解放を確かめる用。依頼一覧を開き直すと反映される）
using DekotoraLegend;
using UnityEditor;
using UnityEngine;

public static class HighwayDebugMenu
{
    const string ToggleMenu = "デコトラ・レジェンド/依頼/確認用：長距離便を車庫に並べる";

    [MenuItem(ToggleMenu, false, 200)]
    static void ToggleInclude()
    {
        bool on = !EditorPrefs.GetBool(JobGenerator.IncludeHighwayPref, true);
        EditorPrefs.SetBool(JobGenerator.IncludeHighwayPref, on);
        Debug.Log("[HighwayDebugMenu] 長距離便を車庫に" + (on ? "並べます" : "並べません") + "（依頼一覧を開き直すと反映）");
    }

    [MenuItem(ToggleMenu, true)]
    static bool ToggleIncludeCheck()
    {
        Menu.SetChecked(ToggleMenu, EditorPrefs.GetBool(JobGenerator.IncludeHighwayPref, true));
        return true;
    }

    [MenuItem("デコトラ・レジェンド/依頼/確認用：信頼と人気を +20（再生中）", false, 201)]
    static void Up() { Add(20); }

    [MenuItem("デコトラ・レジェンド/依頼/確認用：信頼と人気を -20（再生中）", false, 202)]
    static void Down() { Add(-20); }

    [MenuItem("デコトラ・レジェンド/依頼/確認用：信頼と人気を +20（再生中）", true)]
    [MenuItem("デコトラ・レジェンド/依頼/確認用：信頼と人気を -20（再生中）", true)]
    static bool PlayingOnly() { return Application.isPlaying; }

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
