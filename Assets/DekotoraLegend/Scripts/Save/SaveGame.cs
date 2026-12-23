// セーブ（自動セーブ 1 つ）
// ・保存先：Application.persistentDataPath/Save/save.json（JSON。壊れたときのため、書くときは一度 .tmp に書いてから置き換える）
// ・自作の絵柄（CustomDesign）は Application.persistentDataPath/Design/ にあり、これもセーブの一部として扱う（はじめからで消す）
// ・いつ保存するか：車庫・店のシーンに着いたとき、車庫・店から別のシーンへ移るとき、見た目を保存したとき、車庫・店にいるままゲームを閉じたとき（MainGameManager）
// ・走っている途中は保存しない（続きからは、いつも車庫から始まる）
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>セーブの中身（JsonUtility で読み書きする）。</summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentFormat = 1;

        public int format = CurrentFormat;
        public string gameVersion = "";
        public string savedAt = "";          // 保存した日時（yyyy-MM-dd HH:mm）

        public int money;
        public float fuel, damage, fatigue;
        public int deliveries;
        public int day;
        public List<AreaProgress> areas = new List<AreaProgress>();
        public List<string> clearedJobs = new List<string>();
        public List<string> ownedParts = new List<string>();
        public List<string> equippedParts = new List<string>();
        public List<string> seenEvents = new List<string>();
        public List<string> storyFlags = new List<string>();
        public int rivalWins, rivalLosses, rivalStreak;
        public int bestAttention;           // これまでの便の、いちばん高い注目度（Attention.level）
        public string lookJson = "";         // トラックの見た目（TruckLook の JSON）
    }

    public static class SaveGame
    {
        static string Dir { get { return Path.Combine(Application.persistentDataPath, "Save"); } }
        static string FilePath { get { return Path.Combine(Dir, "save.json"); } }
        static string DesignDir { get { return Path.Combine(Application.persistentDataPath, "Design"); } }

        public static bool Exists { get { return File.Exists(FilePath); } }

        /// <summary>セーブの保存日時（無ければ空）。タイトルの「続きから」に出す。</summary>
        public static string SavedAt
        {
            get
            {
                SaveData d = Read();
                return d != null ? d.savedAt : "";
            }
        }

        public static bool Write(SaveData data)
        {
            if (data == null) return false;
            try
            {
                data.format = SaveData.CurrentFormat;
                data.gameVersion = Application.version;
                data.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                Directory.CreateDirectory(Dir);
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(data, true));
                if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                else File.Move(tmp, FilePath);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveGame] 保存できなかった: " + e.Message);
                return false;
            }
        }

        /// <summary>セーブを読む（無い・壊れているときは null）。</summary>
        public static SaveData Read()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                SaveData d = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
                if (d == null) return null;
                if (d.format > SaveData.CurrentFormat)
                    Debug.LogWarning("[SaveGame] 新しい版のゲームで作ったセーブです（形式 " + d.format + "）。読める所だけ読みます。");
                return d;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveGame] セーブを読めなかった: " + e.Message);
                return null;
            }
        }

        /// <summary>はじめから遊ぶとき：セーブと自作の絵柄を消す。</summary>
        public static void Delete()
        {
            try
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
                if (Directory.Exists(DesignDir)) Directory.Delete(DesignDir, true);
            }
            catch (Exception e) { Debug.LogWarning("[SaveGame] セーブを消せなかった: " + e.Message); }
        }
    }
}
