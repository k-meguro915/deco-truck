using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 荷物のデータの一覧。Resources/Cargo（サブフォルダも含む）の CargoData を全部読み、ID か名前で引く。
    /// アセットが1つも無いときは、CargoDefaults の標準の荷物を使う（エディタでは自動でアセットが作られる）。
    /// </summary>
    public static class CargoCatalog
    {
        public const string ResourceFolder = "Cargo";

        static List<CargoData> all;
        static Dictionary<string, CargoData> byId;

        public static IReadOnlyList<CargoData> All { get { Ensure(); return all; } }

        /// <summary>ID の荷物（無ければ null）。</summary>
        public static CargoData Get(string id)
        {
            Ensure();
            CargoData c;
            return !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out c) ? c : null;
        }

        /// <summary>ID か、画面に出す名前から荷物を探す（無ければ null）。CSV と前の版の依頼用。</summary>
        public static CargoData Find(string idOrName)
        {
            CargoData c = Get(idOrName);
            if (c != null || string.IsNullOrEmpty(idOrName)) return c;
            return all.Find(x => x.displayName == idOrName);
        }

        /// <summary>アセットを読み直す（エディタで荷物を作り直したとき用）。</summary>
        public static void Reload() { all = null; byId = null; }

        static void Ensure()
        {
            if (all != null) return;
            CargoData[] loaded = Resources.LoadAll<CargoData>(ResourceFolder);
            if (loaded.Length == 0)
            {
                Debug.LogWarning("[CargoCatalog] Resources/" + ResourceFolder + " に荷物のアセットが無いので、標準の荷物を使います。");
                all = CargoDefaults.Create();
            }
            else all = new List<CargoData>(loaded);
            all.Sort((a, b) => a.kind != b.kind ? a.kind.CompareTo(b.kind) : string.CompareOrdinal(a.Id, b.Id));
            byId = new Dictionary<string, CargoData>();
            foreach (CargoData c in all)
            {
                if (byId.ContainsKey(c.Id)) { Debug.LogWarning("[CargoCatalog] 同じ ID の荷物があります：" + c.Id); continue; }
                byId[c.Id] = c;
            }
        }
    }

    /// <summary>標準の荷物。エディタでは Resources/Cargo にアセットとして書き出し（JobAssetGenerator）、以後はアセットを直す。</summary>
    public static class CargoDefaults
    {
        public static List<CargoData> Create()
        {
            List<CargoData> l = new List<CargoData>();
            // ID・名前・種類・壊れやすさ・揺れに弱い・鮮度の落ちる速さ
            Make(l, "daily_goods", "日用品", CargoKind.Box, 0.6f, false, 0f);
            Make(l, "sundries", "雑貨", CargoKind.Box, 1.4f, false, 0f);
            Make(l, "clothes", "衣料品", CargoKind.Box, 0.7f, false, 0f);
            Make(l, "drinks", "飲料", CargoKind.Box, 1.05f, false, 0f);
            Make(l, "local_sweets", "地方の銘菓", CargoKind.Box, 0.7f, false, 0f);
            Make(l, "appliances", "家電製品", CargoKind.Box, 1.4f, false, 0f);
            Make(l, "auto_parts", "自動車部品", CargoKind.Box, 0.7f, false, 0f);
            Make(l, "promo_banners", "宣伝ののぼり", CargoKind.Box, 0.3f, false, 0f);
            Make(l, "photo_gear", "撮影機材", CargoKind.Box, 0.3f, false, 0f);
            Make(l, "sake", "地酒の一升瓶", CargoKind.Fragile, 1.6f, false, 0f);
            Make(l, "lantern_glass", "提灯・ガラス細工", CargoKind.Fragile, 2.2f, false, 0f);
            Make(l, "precision", "精密機器", CargoKind.Precision, 2.4f, true, 0f);
            Make(l, "chip_machine", "半導体の製造装置", CargoKind.Precision, 2.4f, true, 0f);
            Make(l, "fresh_fish", "鮮魚", CargoKind.Fish, 1f, false, 1f);
            Make(l, "live_seafood", "活きのいい海鮮", CargoKind.Fish, 1f, false, 2f);
            Make(l, "raw_tuna", "生マグロ", CargoKind.Fish, 1f, false, 2.5f);
            Make(l, "frozen_food", "冷凍食品", CargoKind.Frozen, 1.05f, false, 0.5f);
            Make(l, "frozen_tuna", "冷凍マグロ", CargoKind.Frozen, 0.8f, false, 0.5f);
            return l;
        }

        static void Make(List<CargoData> l, string id, string name, CargoKind kind, float fragility, bool delicate, float freshRate)
        {
            CargoData c = ScriptableObject.CreateInstance<CargoData>();
            c.name = id;
            c.displayName = name;
            c.kind = kind;
            c.fragility = fragility;
            c.delicate = delicate;
            c.freshRate = freshRate;
            l.Add(c);
        }
    }
}
