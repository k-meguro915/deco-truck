using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// ゲームに出てくるパーツの一覧。Resources/Parts フォルダ（サブフォルダも含む）の CustomPart アセットを全部読む。
    /// アセットが1つも無いときは、PartDefaults の標準のパーツを使う（エディタでは自動でアセットが作られる）。
    /// </summary>
    public static class PartCatalog
    {
        public const string ResourceFolder = "Parts";

        static List<CustomPart> all;
        static Dictionary<string, CustomPart> byId;

        public static IReadOnlyList<CustomPart> All { get { Ensure(); return all; } }

        public static CustomPart Get(string id)
        {
            Ensure();
            CustomPart p;
            return id != null && byId.TryGetValue(id, out p) ? p : null;
        }

        /// <summary>カテゴリのパーツ（並び順・値段の順）。</summary>
        public static List<CustomPart> InCategory(PartCategory c)
        {
            Ensure();
            List<CustomPart> list = new List<CustomPart>();
            foreach (CustomPart p in all) if (p.category == c) list.Add(p);
            return list;
        }

        /// <summary>アセットを読み直す（エディタでパーツを作り直したとき用）。</summary>
        public static void Reload() { all = null; byId = null; }

        static void Ensure()
        {
            if (all != null) return;
            CustomPart[] loaded = Resources.LoadAll<CustomPart>(ResourceFolder);
            if (loaded.Length == 0)
            {
                Debug.LogWarning("[PartCatalog] Resources/" + ResourceFolder + " にパーツのアセットが無いので、標準のパーツを使います。");
                all = PartDefaults.Create();
            }
            else all = new List<CustomPart>(loaded);
            all.Sort((a, b) =>
            {
                int c = a.category.CompareTo(b.category);
                if (c != 0) return c;
                c = a.sortOrder.CompareTo(b.sortOrder);
                return c != 0 ? c : a.price.CompareTo(b.price);
            });
            byId = new Dictionary<string, CustomPart>();
            foreach (CustomPart p in all)
            {
                if (byId.ContainsKey(p.Id)) { Debug.LogWarning("[PartCatalog] 同じ名前のパーツがあります：" + p.Id); continue; }
                byId[p.Id] = p;
            }
        }
    }
}
