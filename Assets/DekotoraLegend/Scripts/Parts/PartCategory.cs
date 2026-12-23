namespace DekotoraLegend
{
    /// <summary>
    /// カスタマイズパーツのカテゴリ。1つのカテゴリには1つだけ付けられる（新しく付けると前のものは外れる）。
    /// パーツのアセットが番号で覚えているので、並べ替えず、新しいカテゴリは最後に足す。画面に並ぶ順は PartCategories.All で決める。
    /// </summary>
    public enum PartCategory
    {
        // ---- 車両準備の画面で買う（車体の装飾）----
        Aero,
        Chrome,
        DecoLights,
        Side,
        // ---- 車両準備の画面で買う（性能）----
        Engine,
        Tires,
        FuelTank,
        // ---- ガレージの「パーツ」タブで選ぶ（見た目の小物）----
        Horn,
        Visor,
        Marker,
        Spotlight,
        Mudflap,
        // ---- 車両準備の画面で買う（性能。番号を変えないよう最後に足した）----
        CargoBay,
        // ---- 車両準備の画面で買う（車種。荷台の長さ違い。パーツのアセットが 100 で覚えている）----
        Chassis = 100,
    }

    /// <summary>カテゴリの表示名と、どの画面で扱うか。</summary>
    public static class PartCategories
    {
        public static string Name(PartCategory c)
        {
            switch (c)
            {
                case PartCategory.Chassis: return "車種（荷台の長さ）";
                case PartCategory.Aero: return "エアロ";
                case PartCategory.Chrome: return "メッキ";
                case PartCategory.DecoLights: return "ライト・電飾";
                case PartCategory.Side: return "サイド";
                case PartCategory.Engine: return "エンジン";
                case PartCategory.Tires: return "タイヤ";
                case PartCategory.FuelTank: return "燃料タンク";
                case PartCategory.CargoBay: return "荷室";
                case PartCategory.Horn: return "ヤンキーホーン（屋根）";
                case PartCategory.Visor: return "バイザー（フロントガラスの上）";
                case PartCategory.Marker: return "マーカーランプの段（荷台）";
                case PartCategory.Spotlight: return "スポットライト（行灯の上）";
                case PartCategory.Mudflap: return "泥除け（後輪）";
            }
            return c.ToString();
        }

        /// <summary>ガレージで選ぶカテゴリか（false なら車両準備の画面で買う）。</summary>
        public static bool InGarage(PartCategory c) { return c >= PartCategory.Horn && c <= PartCategory.Mudflap; }

        /// <summary>見た目の変わらない性能パーツか。</summary>
        public static bool IsPerformance(PartCategory c) { return (c >= PartCategory.Engine && c <= PartCategory.FuelTank) || c == PartCategory.CargoBay; }

        /// <summary>車体モデルに付いている部品（TruckController の Part_Aero など）の番号。無ければ -1。</summary>
        public static int BodyPartIndex(PartCategory c)
        {
            switch (c)
            {
                case PartCategory.Aero: return 0;
                case PartCategory.Chrome: return 1;
                case PartCategory.DecoLights: return 2;
                case PartCategory.Side: return 3;
            }
            return -1;
        }

        /// <summary>画面に並べる順（車種を先頭に）。</summary>
        public static readonly PartCategory[] All =
        {
            PartCategory.Chassis,
            PartCategory.Aero, PartCategory.Chrome, PartCategory.DecoLights, PartCategory.Side,
            PartCategory.Engine, PartCategory.Tires, PartCategory.FuelTank, PartCategory.CargoBay,
            PartCategory.Horn, PartCategory.Visor, PartCategory.Marker, PartCategory.Spotlight, PartCategory.Mudflap,
        };
    }
}
