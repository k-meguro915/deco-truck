// 所持金の確認用の道具（エディタ専用。確認ツールのウィンドウに出る）
// ・テストプレーでパーツを買う・カスタマイズを試すときに、所持金を増やす
// ・再生中：今の所持金を増やす（車庫・店にいるときはセーブにも書く。画面の金額は開き直すと反映）
// ・止めているとき：セーブ（save.json）の所持金を直接増やす（次に「続きから」で遊ぶと増えている）
using DekotoraLegend;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class MoneyDebugMenu
{
    [DekoTool(DekoToolKind.Debug, "所持金", "所持金を +10万", 10, "再生中は今の所持金、止めているときはセーブの所持金を増やす")]
    static void Add100k() { Add(100000); }

    [DekoTool(DekoToolKind.Debug, "所持金", "所持金を +100万", 11, "同上（まとめてパーツを買って試すとき）")]
    static void Add1m() { Add(1000000); }

    static void Add(int yen)
    {
        if (EditorApplication.isPlaying)
        {
            PlayerState s = MainGameManager.Instance.State;
            if (s == null) { Debug.LogWarning("[MoneyDebugMenu] まだゲームの状態がありません（タイトルから進めてください）。"); return; }
            s.money += yen;
            string scene = SceneManager.GetActiveScene().name;
            bool savable = scene == GameScenes.Garage || scene == GameScenes.Shop;
            if (savable) MainGameManager.Instance.SaveNow();
            Debug.Log("[MoneyDebugMenu] 所持金 ¥" + s.money.ToString("N0") + "（+" + yen.ToString("N0") + "）"
                + (savable ? "。セーブにも書きました。" : "。車庫に戻るとセーブされます。") + "画面の金額は開き直すと反映されます。");
            return;
        }

        SaveData d = SaveGame.Read();
        if (d == null) { Debug.LogWarning("[MoneyDebugMenu] セーブがありません。一度「はじめる」で遊んでから使ってください。"); return; }
        d.money += yen;
        if (SaveGame.Write(d))
            Debug.Log("[MoneyDebugMenu] セーブの所持金を ¥" + d.money.ToString("N0") + " にしました（+" + yen.ToString("N0") + "）。「続きから」で遊ぶと反映されます。");
    }
}
