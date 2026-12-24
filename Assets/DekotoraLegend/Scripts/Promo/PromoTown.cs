using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 宣伝走行で、町のどこにどれくらい人が立つか。場所はいつも同じなので、覚えるほど効率よく回れる。
    /// 間隔（m）が小さいほど人が多い。道の両側に、この間隔で並べる（PromoCrowd）。
    /// </summary>
    public static class PromoTown
    {
        public struct Spot
        {
            public string name;
            public Vector3 a, b;      // 道路の中心線
            public float spacing;
            public Spot(string name, float ax, float az, float bx, float bz, float spacing)
            {
                this.name = name;
                a = new Vector3(ax, 0f, az);
                b = new Vector3(bx, 0f, bz);
                this.spacing = spacing;
            }
        }

        const float XA = TownBuilder.XA, XB = TownBuilder.XB, ZW = TownBuilder.ZW, Z1 = TownBuilder.Z1, Z6 = TownBuilder.Z6;
        const float X3 = 66.3f, X4 = -13.7f;   // 西へ向かう通りの、途中の 2 つの交差点

        public static readonly Spot[] Spots =
        {
            // ---- 人の多い場所 ----
            new Spot("商店街", XB, ZW + 18f, XB, Z6 - 14f, 2.2f),                             // いちばん多いが、いちばん遠い
            new Spot("温泉街", -194f, ZW, TownBuilder.OnsenEndX + 6f, ZW, 3.2f),              // さらに西の奥
            new Spot("漁港", 210f, Z1, TownBuilder.PortEndX - 3f, Z1, 4f),                    // 出発してすぐ右。奥の岸壁で折り返せる
            new Spot("駅前の交差点", X3 - 42f, ZW, X3 + 42f, ZW, 5f),
            // ---- ふつうの通り ----
            new Spot("抜け道", XA - 12f, Z1, 44f, Z1, 8f),                                    // I1 を左折。南の通りから駅前へ抜けられる
            new Spot("抜け道の先", X3, 2640f, X3, ZW - 14f, 8f),
            new Spot("西の交差点", X4 - 30f, ZW, X4 + 30f, ZW, 9f),
            new Spot("商店街の北", XB + 14f, Z6, -14f, Z6, 9f),
            // ---- まばら ----
            new Spot("出口の通り", XA, 2542f, XA, ZW - 18f, 24f),
            new Spot("出口の通りの北", XA, ZW + 18f, XA, 2822f, 24f),
            new Spot("西へ向かう通り", XA - 18f, ZW, X3 + 42f, ZW, 20f),
            new Spot("駅前の北", X3, ZW + 14f, X3, 2798f, 16f),
            new Spot("西の交差点の北", X4, ZW + 14f, X4, 2798f, 20f),
            new Spot("西の交差点の南", X4, 2642f, X4, ZW - 14f, 20f),
            new Spot("商店街の南", XB, 2642f, XB, ZW - 18f, 16f),
            new Spot("温泉街への道", XB - 18f, ZW, -186f, ZW, 14f),
        };
    }
}
