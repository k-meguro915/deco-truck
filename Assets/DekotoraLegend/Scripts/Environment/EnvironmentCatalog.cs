using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 環境プリセットの一覧。Resources/Environments の EnvironmentPreset アセットを全部読む。
    /// アセットが1つも無いときは EnvironmentDefaults の標準の設定を使う（空の材質と画面の仕上げは無し）。
    /// エディタでは EnvironmentAssetGenerator が自動でアセットを作る。
    /// </summary>
    public static class EnvironmentCatalog
    {
        public const string ResourceFolder = "Environments";

        // 時間帯ごとのプリセットの ID（TimeOfDay.Mode の順：朝・昼・夕方・夜）
        public const string Morning = "Morning", Day = "Day", Evening = "Evening", Night = "Night";
        public static readonly string[] TimeIds = { Morning, Day, Evening, Night };

        // 場所のプリセットの ID
        public const string IndoorGarage = "Indoor_Garage", IndoorShowroom = "Indoor_Showroom";
        public const string NightShotengai = "Night_Shotengai", NightPort = "Night_Port";
        public const string Title = "Title";

        static Dictionary<string, EnvironmentPreset> byId;

        public static EnvironmentPreset Get(string id)
        {
            Ensure();
            EnvironmentPreset p;
            return id != null && byId.TryGetValue(id, out p) ? p : null;
        }

        /// <summary>時間帯のプリセット（無ければ夜）。</summary>
        public static EnvironmentPreset ForTime(TimeOfDay.Mode m)
        {
            int i = Mathf.Clamp((int)m, 0, TimeIds.Length - 1);
            return Get(TimeIds[i]) ?? Get(Night);
        }

        public static IEnumerable<EnvironmentPreset> All { get { Ensure(); return byId.Values; } }

        /// <summary>アセットを読み直す（エディタで作り直したとき用）。</summary>
        public static void Reload() { byId = null; }

        static void Ensure()
        {
            if (byId != null) return;
            byId = new Dictionary<string, EnvironmentPreset>();
            EnvironmentPreset[] loaded = Resources.LoadAll<EnvironmentPreset>(ResourceFolder);
            if (loaded.Length == 0)
            {
                Debug.LogWarning("[EnvironmentCatalog] Resources/" + ResourceFolder + " に環境プリセットが無いので、標準の設定を使います（空・画面の仕上げなし）。");
                loaded = EnvironmentDefaults.Create().ToArray();
            }
            foreach (EnvironmentPreset p in loaded)
            {
                if (byId.ContainsKey(p.Id)) { Debug.LogWarning("[EnvironmentCatalog] 同じ名前のプリセットがあります：" + p.Id); continue; }
                byId[p.Id] = p;
            }
        }
    }
}
