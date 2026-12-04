namespace DekotoraLegend
{
    /// <summary>
    /// パーツの売り買いの決まり（買えるか・買う）。ショップ（Shop シーン）と SampleScene が使う。
    /// 付け外し（PlayerState.Equip / Unequip）は持っているパーツならどこでもできる。買うのはショップだけ。
    /// </summary>
    public static class PartShop
    {
        /// <summary>まだ持っていないパーツか（値段 0 のパーツは最初から持っている）。</summary>
        public static bool ForSale(PlayerState state, CustomPart p) { return p != null && !state.Owns(p); }

        /// <summary>買えるか（持っていなくて、お金が足りる）。</summary>
        public static bool CanBuy(PlayerState state, CustomPart p) { return ForSale(state, p) && state.money >= p.price; }

        /// <summary>買う。equip が true ならそのまま付ける。買えたら true。</summary>
        public static bool Buy(PlayerState state, CustomPart p, bool equip)
        {
            if (!CanBuy(state, p)) return false;
            state.money -= p.price;
            state.MarkOwned(p);
            if (equip) state.Equip(p);
            return true;
        }
    }
}
