using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// エリアのデータの一覧。Resources/Areas（サブフォルダも含む）の AreaData を全部読み、ID で引く。
    /// 並びはタブの順（sortOrder → ID）。アセットが1つも無いときは AreaDefaults の関東7都県を使う
    /// （エディタでは自動でアセットが作られる。JobAssetGenerator）。
    /// </summary>
    public static class AreaCatalog
    {
        public const string ResourceFolder = "Areas";

        static List<AreaData> all;
        static Dictionary<string, AreaData> byId;

        /// <summary>全部のエリア（タブの順）。</summary>
        public static IReadOnlyList<AreaData> All { get { Ensure(); return all; } }

        /// <summary>ID のエリア（無ければ null）。</summary>
        public static AreaData Get(string id)
        {
            Ensure();
            AreaData a;
            return !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out a) ? a : null;
        }

        public static bool Has(string id) { return Get(id) != null; }

        /// <summary>最初に開くエリア（車庫のあるところ。無ければ並びの最初）の ID。</summary>
        public static string HomeId
        {
            get
            {
                Ensure();
                if (byId.ContainsKey(AreaDefaults.Home)) return AreaDefaults.Home;
                return all.Count > 0 ? all[0].Id : AreaDefaults.Home;
            }
        }

        /// <summary>依頼などに書いてある ID を、あるエリアの ID にする（空・無い ID は最初に開くエリア）。</summary>
        public static string Resolve(string id) { return Has(id) ? id : HomeId; }

        /// <summary>エリアの名前（無い ID はそのまま）。</summary>
        public static string Name(string id)
        {
            AreaData a = Get(id);
            return a != null ? a.displayName : id;
        }

        /// <summary>タブの並びで n 個となりのエリアの ID（端から端へ回る）。</summary>
        public static string Step(string id, int n)
        {
            Ensure();
            int c = all.Count;
            if (c == 0) return id;
            int i = all.FindIndex(a => a.Id == id);
            if (i < 0) i = 0;
            return all[((i + n) % c + c) % c].Id;
        }

        /// <summary>CSV などの値を ID にする（ID・名前・「東京都」のような名前のどれでもよい）。無ければ false。</summary>
        public static bool TryParse(string s, out string id)
        {
            id = null;
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim();
            if (Has(s)) { id = s; return true; }
            string lower = s.ToLowerInvariant();
            string bare = s.EndsWith("都") || s.EndsWith("道") || s.EndsWith("府") || s.EndsWith("県") ? s.Substring(0, s.Length - 1) : s;
            foreach (AreaData a in All)
                if (a.Id.ToLowerInvariant() == lower || a.displayName == s || a.displayName == bare) { id = a.Id; return true; }
            return false;
        }

        /// <summary>アセットを読み直す（エディタでエリアを足した・直したとき用）。</summary>
        public static void Reload() { all = null; byId = null; }

        static void Ensure()
        {
            if (all != null) return;
            AreaData[] loaded = Resources.LoadAll<AreaData>(ResourceFolder);
            if (loaded.Length == 0)
            {
                Debug.LogWarning("[AreaCatalog] Resources/" + ResourceFolder + " にエリアのアセットが無いので、標準のエリア（関東）を使います。");
                all = AreaDefaults.Create();
            }
            else all = new List<AreaData>(loaded);
            all.Sort((a, b) => a.sortOrder != b.sortOrder ? a.sortOrder.CompareTo(b.sortOrder) : string.CompareOrdinal(a.Id, b.Id));
            byId = new Dictionary<string, AreaData>();
            foreach (AreaData a in all)
            {
                if (byId.ContainsKey(a.Id)) { Debug.LogWarning("[AreaCatalog] 同じ ID のエリアがあります：" + a.Id); continue; }
                byId[a.Id] = a;
            }
        }
    }

    /// <summary>標準のエリア（関東の7都県）。エディタでは Resources/Areas にアセットとして書き出す（JobAssetGenerator）。</summary>
    public static class AreaDefaults
    {
        public const string Home = "tokyo";

        public static List<AreaData> Create()
        {
            List<AreaData> l = new List<AreaData>();
            // 形は大まかな多角形（名前の位置 x, y のあとに、頂点の x, y を並べる）
            // 天気は月曜から日曜（C 晴れ・R 雨・A 雨上がり・F 霧・S 雪）
            Make(l, "gunma", "群馬", 0, "CCSSACC", 140, 120, 40, 110, 80, 50, 150, 30, 210, 60, 240, 110, 230, 160, 200, 185, 150, 190, 100, 200, 60, 180);
            Make(l, "tochigi", "栃木", 1, "CFCRACC", 305, 100, 210, 60, 260, 20, 330, 15, 380, 50, 385, 120, 360, 170, 300, 185, 240, 175, 230, 160, 240, 110);
            Make(l, "ibaraki", "茨城", 2, "CCFRRAC", 420, 190, 380, 50, 420, 60, 455, 110, 470, 190, 480, 260, 460, 300, 400, 290, 360, 260, 340, 230, 330, 190, 360, 170, 385, 120);
            Make(l, "saitama", "埼玉", 3, "CRACCFC", 220, 222, 90, 240, 100, 200, 150, 190, 200, 185, 240, 175, 300, 185, 360, 170, 330, 190, 340, 230, 300, 248, 230, 252, 150, 252);
            Make(l, "tokyo", "東京", 4, "CRACCRA", 215, 276, 115, 275, 120, 252, 150, 252, 230, 252, 300, 248, 340, 230, 345, 260, 335, 290, 300, 300, 250, 295, 200, 290, 150, 285);
            Make(l, "kanagawa", "神奈川", 5, "RACCFCR", 225, 340, 135, 310, 150, 285, 200, 290, 250, 295, 300, 300, 315, 320, 300, 350, 290, 385, 250, 390, 210, 375, 170, 370, 140, 345);
            Make(l, "chiba", "千葉", 6, "RRACCCF", 400, 345, 340, 230, 360, 260, 400, 290, 460, 300, 470, 330, 440, 360, 420, 410, 380, 430, 350, 410, 345, 370, 330, 330, 335, 290, 345, 260);
            return l;
        }

        static void Make(List<AreaData> l, string id, string name, int order, string week, params float[] v)
        {
            AreaData a = ScriptableObject.CreateInstance<AreaData>();
            a.week = new WeatherKind[7];
            for (int i = 0; i < 7 && i < week.Length; i++) a.week[i] = (WeatherKind)Mathf.Max(0, "CRAFS".IndexOf(week[i]));
            a.name = id;
            a.displayName = name;
            a.sortOrder = order;
            a.labelPosition = new Vector2(v[0], v[1]);
            a.outline = new Vector2[(v.Length - 2) / 2];
            for (int i = 0; i < a.outline.Length; i++) a.outline[i] = new Vector2(v[2 + i * 2], v[3 + i * 2]);
            l.Add(a);
        }
    }
}
