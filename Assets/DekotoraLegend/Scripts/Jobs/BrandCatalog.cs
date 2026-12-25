using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// ブランドの一覧。Resources/Brands の BrandData を全部読み、ID か名前で引く。
    /// アセットが1つも無いときは、BrandDefaults の標準のブランドを使う（エディタでは自動でアセットが作られる）。
    /// </summary>
    public static class BrandCatalog
    {
        public const string ResourceFolder = "Brands";

        static List<BrandData> all;

        public static IReadOnlyList<BrandData> All { get { Ensure(); return all; } }

        /// <summary>ID か、画面に出す名前からブランドを探す（無ければ null）。</summary>
        public static BrandData Find(string idOrName)
        {
            if (string.IsNullOrEmpty(idOrName)) return null;
            Ensure();
            return all.Find(b => b.Id == idOrName) ?? all.Find(b => b.displayName == idOrName);
        }

        /// <summary>依頼のブランド。決まっていない・見つからないときは商店街。</summary>
        public static BrandData Of(JobDef job)
        {
            BrandData b = Find(job != null ? job.brandId : null);
            if (b == null && job != null && !string.IsNullOrEmpty(job.brandId))
                Debug.LogWarning("[BrandCatalog] " + job.id + "：ブランド「" + job.brandId + "」のアセットが無いので、商店街の表示にします。");
            return b ?? Find(BrandDefaults.Shotengai) ?? All[0];
        }

        /// <summary>アセットを読み直す（エディタでブランドを作り直したとき用）。</summary>
        public static void Reload() { all = null; }

        static void Ensure()
        {
            if (all != null) return;
            all = new List<BrandData>(Resources.LoadAll<BrandData>(ResourceFolder));
            if (all.Count == 0) all = BrandDefaults.Create();
            all.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
        }
    }

    /// <summary>標準のブランド。エディタでは Resources/Brands にアセットとして書き出し（JobAssetGenerator）、以後はアセットを直す。</summary>
    public static class BrandDefaults
    {
        public const string Shotengai = "shotengai";

        public static List<BrandData> Create()
        {
            List<BrandData> l = new List<BrandData>();
            Make(l, Shotengai, "夜街道商店街", "大売り出し、開催中", BrandMark.Bag, new Color32(0x2F, 0x6B, 0x3C, 255), new Color32(0xF4, 0xF9, 0xF1, 255));
            Make(l, "marufuku", "麺処 まる福", "新しい味噌ラーメン、はじめました", BrandMark.Bowl, new Color32(0xB8, 0x32, 0x1F, 255), new Color32(0xFF, 0xF4, 0xE6, 255));
            Make(l, "soranoki", "ソラノキ", "冬のコート、入荷しました", BrandMark.Shirt, new Color32(0x1F, 0x6F, 0x8B, 255), new Color32(0xF2, 0xF7, 0xF8, 255));
            return l;
        }

        static void Make(List<BrandData> l, string id, string name, string slogan, BrandMark mark, Color color, Color paper)
        {
            BrandData b = ScriptableObject.CreateInstance<BrandData>();
            b.name = id;
            b.displayName = name;
            b.slogan = slogan;
            b.mark = mark;
            b.color = color;
            b.paper = paper;
            l.Add(b);
        }
    }
}
