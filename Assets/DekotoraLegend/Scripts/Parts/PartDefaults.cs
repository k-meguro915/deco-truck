using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 標準のパーツ一式。エディタでは Resources/Parts にアセットとして書き出し（PartAssetGenerator）、
    /// 以後はアセットをインスペクターで直す。アセットが無いときだけ、ゲーム中にもここから作る。
    /// </summary>
    public static class PartDefaults
    {
        public static List<CustomPart> Create()
        {
            List<CustomPart> l = new List<CustomPart>();

            // ---- 車体の装飾（3段階。見た目は同じで、段階が上がるほど人気を取りやすく、性能は落ちる）----
            // 弱点はカテゴリで変える：エアロ＝車高と最高速度、メッキ＝重さ、電飾＝燃費と保安コスト、サイド＝車幅と小回り。
            // 段階が1つ上がると人気は約2倍になり、弱点も同じくらいか、それ以上に重くなる。真ん中の ID は前の版のまま（セーブ・リプレイが使う）。
            Tier<CustomPart>(l, "Aero_Small", "エアロ", PartCategory.Aero, 0, 40000,
                "車高は少し下がるが、段差で擦るほどではない",
                new PartStatModifiers { looks = 10, massKg = 80f, clearanceM = -0.04f });
            Tier<CustomPart>(l, "Aero_Large", "エアロ", PartCategory.Aero, 1, 80000,
                "車高が下がり、段差や坂の入口で底を擦る。風の抵抗で最高速度も少し落ちる",
                new PartStatModifiers { looks = 25, massKg = 150f, clearanceM = -0.12f, speedKmh = -4f, fuelEconomyPercent = -3f });
            Tier<CustomPart>(l, "Aero_Max", "エアロ", PartCategory.Aero, 2, 160000,
                "地面すれすれ。段差で大きく傷み、風の抵抗で最高速度と燃費も落ちる",
                new PartStatModifiers { looks = 45, massKg = 300f, clearanceM = -0.22f, speedKmh = -12f, fuelEconomyPercent = -8f });

            Tier<CustomPart>(l, "Chrome_Light", "メッキ", PartCategory.Chrome, 0, 30000,
                "少し重くなる",
                new PartStatModifiers { looks = 10, massKg = 400f, handling = -2 });
            Tier<CustomPart>(l, "Chrome_Plating", "メッキ", PartCategory.Chrome, 1, 60000,
                "重くなり、加速と止まりが鈍る。ハンドリングも落ちる",
                new PartStatModifiers { looks = 20, massKg = 1000f, handling = -5 });
            Tier<CustomPart>(l, "Chrome_Max", "メッキ", PartCategory.Chrome, 2, 130000,
                "とても重い。加速も止まりもはっきり鈍り、早めのブレーキが要る",
                new PartStatModifiers { looks = 40, massKg = 2200f, handling = -9 });

            Tier<LightPart>(l, "Light_Small", "電飾", PartCategory.DecoLights, 0, 25000,
                "燃費が少し落ち、1件ごとに保安コストがかかる",
                new PartStatModifiers { looks = 10, massKg = 50f, fuelEconomyPercent = -5f, safetyCostPerJob = 1500 });
            Tier<LightPart>(l, "Light_Large", "電飾", PartCategory.DecoLights, 1, 50000,
                "電気を食うので燃費が落ち、1件ごとに保安コストがかかる",
                new PartStatModifiers { looks = 20, massKg = 100f, fuelEconomyPercent = -12f, safetyCostPerJob = 4000 });
            Tier<LightPart>(l, "Light_Max", "電飾", PartCategory.DecoLights, 2, 120000,
                "燃費が大きく落ちる。長距離では給油が要り、保安コストも高い",
                new PartStatModifiers { looks = 40, massKg = 250f, fuelEconomyPercent = -22f, safetyCostPerJob = 9000 });

            Tier<CustomPart>(l, "Side_Small", "サイド", PartCategory.Side, 0, 35000,
                "車幅が少し広がる",
                new PartStatModifiers { looks = 10, massKg = 120f, widthM = 0.15f, handling = -4 });
            Tier<CustomPart>(l, "Side_Bumper", "サイド", PartCategory.Side, 1, 70000,
                "車幅が広がり、狭い所で接触しやすい。小回りも利かない",
                new PartStatModifiers { looks = 20, massKg = 250f, widthM = 0.35f, handling = -9 });
            Tier<CustomPart>(l, "Side_Max", "サイド", PartCategory.Side, 2, 150000,
                "車幅がとても広い。車線の中でも余裕が少なく、小回りも大きく落ちる",
                new PartStatModifiers { looks = 40, massKg = 500f, widthM = 0.55f, handling = -18 });

            // ---- 性能 ----
            EnginePart tune = Make<EnginePart>(l, "Engine_Tune", "エンジンチューン", PartCategory.Engine, 120000,
                "最高速度と加速が上がる。重い荷物でも坂や合流が楽", "燃料の減りが早くなる");
            tune.stats.looks = 5; tune.stats.massKg = 80f; tune.stats.speedKmh = 15f; tune.stats.powerPercent = 25f;
            tune.stats.fuelEconomyPercent = -17f; tune.soundPitch = 1.1f; tune.soundVolume = 1.25f;

            EnginePart eco = Make<EnginePart>(l, "Engine_Eco", "省燃費チューン", PartCategory.Engine, 70000,
                "燃料の減りが2割少なくなる", "最高速度と加速が落ちる");
            eco.sortOrder = 1;
            eco.stats.speedKmh = -10f; eco.stats.powerPercent = -10f; eco.stats.fuelEconomyPercent = 25f;
            eco.soundPitch = 0.92f; eco.soundVolume = 0.85f;

            TirePart tires = Make<TirePart>(l, "Tires_HighGrip", "ハイグリップタイヤ", PartCategory.Tires, 60000,
                "ハンドルの効きが良くなり、高速のカーブでも曲がりやすい", "転がりが重く、燃費が少し悪い");
            tires.stats.massKg = 40f; tires.stats.handling = 15; tires.stats.fuelEconomyPercent = -5f; tires.grip = 1.15f;

            CustomPart tank = Make<CustomPart>(l, "Tank_Large", "大型燃料タンク", PartCategory.FuelTank, 50000,
                "燃料を多く積めるので、長距離便で給油の回数が減る", "重くなる。外すと入りきらない燃料は捨てることになる");
            tank.stats.massKg = 200f; tank.stats.tankLiters = 30f;

            CustomPart cooler = Make<CustomPart>(l, "Cargo_Cooler", "冷凍装置", PartCategory.CargoBay, 90000,
                "海鮮の鮮度が落ちにくくなり、値下がりを抑えられる", "重くなり、燃費も落ちる。鮮度のない荷物では役に立たない");
            cooler.stats.massKg = 450f; cooler.stats.fuelEconomyPercent = -8f; cooler.stats.coolPercent = 65f;

            // ---- ガレージの小物（無料）----
            int[] hornCounts = { 2, 4, 6 };
            for (int i = 0; i < hornCounts.Length; i++)
            {
                HornPart h = Make<HornPart>(l, "Horn_" + hornCounts[i], hornCounts[i] + "連", PartCategory.Horn, 0, "", "");
                h.sortOrder = i; h.trumpetCount = hornCounts[i]; h.stats.looks = 3 * (i + 1);
            }

            VisorPart v1 = Make<VisorPart>(l, "Visor_Chrome", "メッキ", PartCategory.Visor, 0, "", "");
            v1.finish = VisorPart.Finish.Chrome; v1.stats.looks = 4;
            VisorPart v2 = Make<VisorPart>(l, "Visor_Body", "車体色", PartCategory.Visor, 0, "", "");
            v2.sortOrder = 1; v2.finish = VisorPart.Finish.BodyColor; v2.stats.looks = 4;
            VisorPart v3 = Make<VisorPart>(l, "Visor_Long", "ロング（電飾付き）", PartCategory.Visor, 0, "", "");
            v3.sortOrder = 2; v3.finish = VisorPart.Finish.Chrome; v3.depth = 0.62f; v3.bulbs = true; v3.stats.looks = 6;

            for (int i = 1; i <= 2; i++)
            {
                MarkerPart m = Make<MarkerPart>(l, "Marker_" + i, "+" + i + "段", PartCategory.Marker, 0, "", "");
                m.sortOrder = i; m.rows = i; m.stats.looks = 3 * i;
            }

            int[] spotCounts = { 2, 4 };
            for (int i = 0; i < spotCounts.Length; i++)
            {
                SpotlightPart s = Make<SpotlightPart>(l, "Spot_" + spotCounts[i], spotCounts[i] + "灯", PartCategory.Spotlight, 0, "", "");
                s.sortOrder = i; s.lampCount = spotCounts[i]; s.stats.looks = 3 * (i + 1);
            }

            MudflapPart f1 = Make<MudflapPart>(l, "Mudflap_Red", "赤", PartCategory.Mudflap, 0, "", "");
            f1.color = new Color(0.6f, 0.03f, 0.03f); f1.stats.looks = 2;
            MudflapPart f2 = Make<MudflapPart>(l, "Mudflap_White", "白", PartCategory.Mudflap, 0, "", "");
            f2.sortOrder = 1; f2.color = new Color(0.9f, 0.9f, 0.88f); f2.stats.looks = 2;
            MudflapPart f3 = Make<MudflapPart>(l, "Mudflap_Kinkazan", "金華山", PartCategory.Mudflap, 0, "", "");
            f3.sortOrder = 2; f3.kinkazan = true; f3.stats.looks = 2;

            return l;
        }

        static readonly string[] TierNames = { "控えめ", "本格", "全盛り" };
        static readonly string[] TierMerits = { "ひかえめに目立つ。人気が少し上がる", "しっかり目立つ。人気が上がる", "とにかく目立つ。人気が大きく上がる" };

        /// <summary>3段階の装飾パーツを1つ作る（tier 0〜2）。</summary>
        static void Tier<T>(List<CustomPart> list, string id, string kind, PartCategory c, int tier, int price, string demerit, PartStatModifiers stats)
            where T : CustomPart
        {
            T p = Make<T>(list, id, kind + "（" + TierNames[tier] + "）", c, price, TierMerits[tier], demerit);
            p.sortOrder = tier;
            p.stats = stats;
        }

        static T Make<T>(List<CustomPart> list, string id, string displayName, PartCategory c, int price, string merit, string demerit)
            where T : CustomPart
        {
            T p = ScriptableObject.CreateInstance<T>();
            p.name = id;
            p.displayName = displayName;
            p.category = c;
            p.price = price;
            p.merit = merit;
            p.demerit = demerit;
            list.Add(p);
            return p;
        }
    }
}
