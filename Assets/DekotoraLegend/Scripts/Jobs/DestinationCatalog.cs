using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 届け先のデータの一覧。Resources/Destinations（サブフォルダも含む）の DestinationData を全部読み、ID で引く。
    /// アセットが1つも無いときは、DestinationDefaults の標準の3か所を使う（エディタでは自動でアセットが作られる）。
    /// </summary>
    public static class DestinationCatalog
    {
        public const string ResourceFolder = "Destinations";

        static List<DestinationData> all;
        static Dictionary<string, DestinationData> byId;

        public static IReadOnlyList<DestinationData> All { get { Ensure(); return all; } }

        /// <summary>ID の届け先（無ければ null）。</summary>
        public static DestinationData Get(string id)
        {
            Ensure();
            DestinationData d;
            return !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out d) ? d : null;
        }

        public static bool Has(string id) { return Get(id) != null; }

        /// <summary>アセットを読み直す（エディタで届け先を作り直したとき用）。</summary>
        public static void Reload() { all = null; byId = null; }

        static void Ensure()
        {
            if (all != null) return;
            DestinationData[] loaded = Resources.LoadAll<DestinationData>(ResourceFolder);
            if (loaded.Length == 0)
            {
                Debug.LogWarning("[DestinationCatalog] Resources/" + ResourceFolder + " に届け先のアセットが無いので、標準の届け先を使います。");
                all = DestinationDefaults.Create();
            }
            else all = new List<DestinationData>(loaded);
            all.Sort((a, b) => a.courseIndex != b.courseIndex ? a.courseIndex.CompareTo(b.courseIndex) : string.CompareOrdinal(a.Id, b.Id));
            byId = new Dictionary<string, DestinationData>();
            foreach (DestinationData d in all)
            {
                if (byId.ContainsKey(d.Id)) { Debug.LogWarning("[DestinationCatalog] 同じ ID の届け先があります：" + d.Id); continue; }
                byId[d.Id] = d;
            }
        }
    }

    /// <summary>標準の届け先（町の3か所）。エディタでは Resources/Destinations にアセットとして書き出す（DestinationAssetGenerator）。</summary>
    public static class DestinationDefaults
    {
        public const string Shotengai = "shotengai", Port = "port", Onsen = "onsen";

        /// <summary>前の版の届け先（enum Destination）の ID。</summary>
        public static string IdOf(Destination d)
        {
            switch (d)
            {
                case Destination.Port: return Port;
                case Destination.Onsen: return Onsen;
                default: return Shotengai;
            }
        }

        public static List<DestinationData> Create()
        {
            List<DestinationData> l = new List<DestinationData>();
            Make(l, Shotengai, "夜街道商店街", "まるかわ商店", 0, 3.3f, "まるかわ商店", "いつもありがとね！ 荷捌き場の前に停めてちょうだい。",
                "下道（信号5か所。2つ目を左折、5つ目を右折）→ 夜街道商店街の「まるかわ商店」荷捌き場で停車。");
            Make(l, Port, "夜街道漁港", "漁港の魚市場", 1, 2.9f, "漁協の源さん", "おう、セリが始まっちまうぞ！ 魚市場の前、緑の枠に着けてくれ！",
                "下道（最初の信号を右折）→ 高架をくぐって夜街道漁港 → 魚市場の前で停車。");
            Make(l, Onsen, "湯けむり温泉街", "湯けむり旅館", 2, 3.6f, "旅館の女将", "お待ちしておりました。湯けむり旅館の玄関前、緑の枠のところへお願いします。",
                "下道（信号5か所。2つ目を左折、5つ目を直進）→ 湯けむり温泉街の門 → 湯けむり旅館の前で停車。");
            return l;
        }

        static void Make(List<DestinationData> l, string id, string name, string place, int course, float km, string caller, string line, string route)
        {
            DestinationData d = ScriptableObject.CreateInstance<DestinationData>();
            d.name = id;
            d.displayName = name;
            d.placeName = place;
            d.courseIndex = course;
            d.approxKm = km;
            d.radioCaller = caller;
            d.radioLine = line;
            d.routeNote = route;
            l.Add(d);
        }
    }
}
