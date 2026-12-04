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

            // ---- 車体の装飾 ----
            CustomPart aero = Make<CustomPart>(l, "Aero_Large", "大型エアロ", PartCategory.Aero, 80000,
                "人気・注目度が上がる。風を切って少し速く、燃費も少し良くなる",
                "車高が下がり、段差や坂の入口で底を擦りやすい");
            aero.stats.looks = 25; aero.stats.massKg = 150f; aero.stats.clearanceM = -0.2f;
            aero.stats.speedKmh = 5f; aero.stats.fuelEconomyPercent = 3f;

            CustomPart chrome = Make<CustomPart>(l, "Chrome_Plating", "メッキパーツ", PartCategory.Chrome, 60000,
                "見栄えが上がる", "重くなり、加速・燃費・ハンドリングが悪くなる");
            chrome.stats.looks = 20; chrome.stats.massKg = 600f; chrome.stats.handling = -5;

            LightPart light = Make<LightPart>(l, "Light_Large", "大型ライト・電飾", PartCategory.DecoLights, 50000,
                "夜道で映える。前方も少し明るくなる", "1件ごとに保安コストがかかる。電気を食うので燃費が少し悪い");
            light.stats.looks = 20; light.stats.massKg = 100f; light.stats.safetyCostPerJob = 3000; light.stats.fuelEconomyPercent = -5f;

            CustomPart side = Make<CustomPart>(l, "Side_Bumper", "サイドパーツ", PartCategory.Side, 70000,
                "外観評価が上がる", "車幅が広がり、工事の狭路で接触しやすい。小回りが利かない");
            side.stats.looks = 20; side.stats.massKg = 250f; side.stats.widthM = 0.4f; side.stats.handling = -8;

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
