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

            // ---- 車種（荷台の長さ違い。モデルは Tools/make_dekotora_types.py）----
            AddTruckTypes(l);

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

            CustomPart cooler = Make<CustomPart>(l, "Cargo_Cooler", "冷凍装置", PartCategory.CargoBay, 90000,
                "海鮮の鮮度が落ちにくくなり、値下がりを抑えられる", "重くなり、燃費も落ちる。鮮度のない荷物では役に立たない");
            cooler.stats.massKg = 450f; cooler.stats.fuelEconomyPercent = -8f; cooler.stats.coolPercent = 65f;

            // =====================================================================
            // 12/22 追加：カテゴリごとに10個前後に増やした分
            // （車体の部品は同じ形で、色（tintBody）と性能で差をつける）
            // =====================================================================
            AddAero(l);
            AddChrome(l);
            AddLights(l);
            AddSide(l);
            AddEngines(l);
            AddTires(l);
            AddTanks(l);

            // 12/22 追加：形が違う車体の部品（モデルの部品に BodyShapeKit の形を足す）
            AddShapes(l);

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

        // ---- 色 ----
        static readonly Color White = new Color(0.92f, 0.92f, 0.9f);
        static readonly Color Black = new Color(0.06f, 0.06f, 0.07f);
        static readonly Color Red = new Color(0.72f, 0.05f, 0.06f);
        static readonly Color Blue = new Color(0.1f, 0.25f, 0.75f);
        static readonly Color Purple = new Color(0.42f, 0.12f, 0.6f);
        static readonly Color Pink = new Color(0.95f, 0.55f, 0.7f);
        static readonly Color Green = new Color(0.08f, 0.5f, 0.22f);
        static readonly Color Gold = new Color(1f, 0.76f, 0.3f);
        static readonly Color RoseGold = new Color(0.95f, 0.66f, 0.58f);
        static readonly Color Titan = new Color(0.55f, 0.5f, 0.85f);
        static readonly Color Silver = new Color(0.8f, 0.82f, 0.85f);
        static readonly Color Carbon = new Color(0.16f, 0.16f, 0.18f);

        /// <summary>車体の部品（エアロ・メッキ・サイド）。tint を渡すとその色に染める。</summary>
        static CustomPart Body(List<CustomPart> l, string id, string name, PartCategory c, int order, int price,
            string merit, string demerit, int looks, float massKg, Color? tint)
        {
            CustomPart p = Make<CustomPart>(l, id, name, c, price, merit, demerit);
            p.sortOrder = order;
            p.stats.looks = looks;
            p.stats.massKg = massKg;
            if (tint.HasValue) { p.tintBody = true; p.bodyTint = tint.Value; }
            return p;
        }

        // ---- エアロ ----
        static void AddAero(List<CustomPart> l)
        {
            const PartCategory A = PartCategory.Aero;
            CustomPart p;
            p = Body(l, "Aero_Short", "ショートエアロ", A, 1, 30000, "安くて軽い。車高もあまり下がらない", "目立ち方は控えめ", 8, 50f, null);
            p.stats.clearanceM = -0.08f; p.stats.speedKmh = 2f; p.stats.fuelEconomyPercent = 1f;
            p = Body(l, "Aero_White", "ホワイトエアロ", A, 2, 70000, "白で清潔感がある。昼も夜も映える", "車高が下がり、底を擦りやすい", 22, 150f, White);
            p.stats.clearanceM = -0.2f; p.stats.speedKmh = 5f; p.stats.fuelEconomyPercent = 3f;
            p = Body(l, "Aero_Black", "ブラックエアロ", A, 3, 75000, "黒で引き締まって見える", "車高が下がり、底を擦りやすい", 23, 150f, Black);
            p.stats.clearanceM = -0.2f; p.stats.speedKmh = 5f; p.stats.fuelEconomyPercent = 3f;
            p = Body(l, "Aero_Red", "レッドエアロ", A, 4, 75000, "赤で派手。人気が上がりやすい", "車高が下がり、底を擦りやすい", 24, 150f, Red);
            p.stats.clearanceM = -0.2f; p.stats.speedKmh = 5f; p.stats.fuelEconomyPercent = 3f;
            p = Body(l, "Aero_Sakura", "桜色エアロ", A, 5, 90000, "やさしい桜色で目を引く", "車高が下がり、底を擦りやすい", 26, 150f, Pink);
            p.stats.clearanceM = -0.2f; p.stats.speedKmh = 5f; p.stats.fuelEconomyPercent = 3f;
            p = Body(l, "Aero_Shakotan", "シャコタンエアロ", A, 6, 110000, "地面すれすれで迫力がある", "かなり低い。段差や坂の入口でよく底を擦る", 30, 180f, null);
            p.stats.clearanceM = -0.35f; p.stats.speedKmh = 6f; p.stats.fuelEconomyPercent = 4f;
            p = Body(l, "Aero_Racing", "レーシングエアロ", A, 7, 140000, "風をよく切って、速さと燃費が上がる。少し曲がりやすい", "車高がかなり下がる", 20, 140f, Carbon);
            p.stats.clearanceM = -0.28f; p.stats.speedKmh = 10f; p.stats.fuelEconomyPercent = 6f; p.stats.handling = 3;
            p = Body(l, "Aero_Carbon", "カーボンエアロ", A, 8, 160000, "とても軽い。速さと燃費も上がる", "値段が高い。見た目は地味め", 18, 20f, Carbon);
            p.stats.clearanceM = -0.18f; p.stats.speedKmh = 6f; p.stats.fuelEconomyPercent = 5f;
            p = Body(l, "Aero_Gold", "金エアロ", A, 9, 150000, "金色でとにかく目立つ", "重い。車高が下がる", 32, 180f, Gold);
            p.stats.clearanceM = -0.2f; p.stats.speedKmh = 4f; p.stats.fuelEconomyPercent = 2f;
            p = Body(l, "Aero_Kaido", "街道レーサー仕様", A, 10, 200000, "紫の街道レーサー風。人気がとても上がる", "重く低い。底を擦りやすく、少し曲がりにくい", 40, 260f, Purple);
            p.stats.clearanceM = -0.3f; p.stats.speedKmh = 3f; p.stats.handling = -3;
        }

        // ---- メッキ ----
        static void AddChrome(List<CustomPart> l)
        {
            const PartCategory C = PartCategory.Chrome;
            CustomPart p;
            p = Body(l, "Chrome_Bumper", "バンパーだけメッキ", C, 1, 25000, "安くて軽い", "見栄えの上がり方は小さい", 8, 200f, null);
            p.stats.handling = -2;
            p = Body(l, "Chrome_Alumi", "アルミ削り出し", C, 2, 110000, "軽いのに光る", "メッキほどは目立たない", 18, 250f, Silver);
            p.stats.handling = -2;
            p = Body(l, "Chrome_Black", "ブラックメッキ", C, 3, 90000, "黒く渋く光る", "重くなり、加速・燃費・ハンドリングが悪くなる", 24, 600f, Black);
            p.stats.handling = -5;
            p = Body(l, "Chrome_Blue", "ブルーメッキ", C, 4, 100000, "青く光って夜に映える", "重くなり、加速・燃費・ハンドリングが悪くなる", 24, 600f, Blue);
            p.stats.handling = -5;
            p = Body(l, "Chrome_Red", "レッドメッキ", C, 5, 100000, "赤く光って派手", "重くなり、加速・燃費・ハンドリングが悪くなる", 24, 600f, Red);
            p.stats.handling = -5;
            p = Body(l, "Chrome_Green", "グリーンメッキ", C, 6, 100000, "緑に光る珍しい色", "重くなり、加速・燃費・ハンドリングが悪くなる", 24, 600f, Green);
            p.stats.handling = -5;
            p = Body(l, "Chrome_RoseGold", "ローズゴールド", C, 7, 120000, "上品なピンクの金色", "重くなり、加速・燃費・ハンドリングが悪くなる", 27, 600f, RoseGold);
            p.stats.handling = -5;
            p = Body(l, "Chrome_Titan", "チタン焼け", C, 8, 130000, "焼けた紫の色で、少し軽い", "値段が高い", 26, 450f, Titan);
            p.stats.handling = -4;
            p = Body(l, "Chrome_Gold", "金メッキ", C, 9, 140000, "金色に光る。注目度が大きく上がる", "重くなり、加速・燃費・ハンドリングが悪くなる", 30, 600f, Gold);
            p.stats.handling = -5;
            p = Body(l, "Chrome_Full", "総メッキ", C, 10, 220000, "全部メッキで最高に目立つ", "とても重い。曲がりにくく、燃料の減りも早い", 42, 1000f, null);
            p.stats.handling = -10; p.stats.fuelEconomyPercent = -6f;
        }

        // ---- ライト・電飾 ----
        static LightPart Lamp(List<CustomPart> l, string id, string name, int order, int price, string merit, string demerit,
            int looks, float massKg, int safety, float eco, float headI, float headR, float bulb, float glow)
        {
            LightPart p = Make<LightPart>(l, id, name, PartCategory.DecoLights, price, merit, demerit);
            p.sortOrder = order;
            p.stats.looks = looks; p.stats.massKg = massKg; p.stats.safetyCostPerJob = safety; p.stats.fuelEconomyPercent = eco;
            p.headlightIntensity = headI; p.headlightRange = headR; p.bulbGlow = bulb; p.glowLight = glow;
            return p;
        }

        static void AddLights(List<CustomPart> l)
        {
            Lamp(l, "Light_Small", "小型電飾", 1, 20000, "安い。保安コストも少ない", "光は控えめ", 8, 60f, 1000, -2f, 75f, 95f, 0.6f, 0.5f);
            Lamp(l, "Light_Eco", "エコ電飾", 2, 45000, "電気をあまり食わず、燃費が落ちにくい", "派手さは少し足りない", 15, 80f, 1500, -1f, 85f, 105f, 0.9f, 0.8f);
            Lamp(l, "Light_Soft", "やさしい電飾", 3, 40000, "ほんのり光って上品", "目立ち方は控えめ", 14, 90f, 1500, -3f, 85f, 105f, 0.8f, 0.7f);
            Lamp(l, "Light_Retro", "昭和の電球", 4, 60000, "まわりを温かく照らす", "重く、電気を食う", 24, 160f, 3000, -6f, 90f, 110f, 1.1f, 1.4f);
            Lamp(l, "Light_HID", "HIDライト＋電飾", 5, 70000, "前がよく見える", "1件ごとに保安コストがかかる", 18, 100f, 3000, -5f, 130f, 150f, 1f, 1f);
            Lamp(l, "Light_Fog", "フォグランプ＋電飾", 6, 80000, "近くが明るく、雨の夜でも足元が見やすい", "遠くまでは届かない", 18, 110f, 3000, -5f, 125f, 90f, 1f, 1f);
            Lamp(l, "Light_LED", "LED電飾", 7, 90000, "よく光るのに電気をあまり食わない", "値段が高め", 22, 70f, 2500, -1f, 95f, 115f, 1.3f, 1.2f);
            Lamp(l, "Light_Long", "遠くまで照らすライト", 8, 100000, "ずっと先の道まで見える", "電飾は普通", 16, 110f, 3000, -5f, 100f, 160f, 1f, 1f);
            Lamp(l, "Light_Bright", "爆光電飾", 9, 150000, "まぶしいほど光る。人気がとても上がる", "保安コストが高く、燃費も悪い", 32, 150f, 6000, -9f, 100f, 120f, 2.2f, 2.2f);
            Lamp(l, "Light_Max", "全灯フルセット", 10, 250000, "前も電飾も全部最大。夜の主役になれる", "重く、保安コストがとても高い。燃費も悪い", 45, 250f, 9000, -12f, 120f, 140f, 3f, 3f);
        }

        // ---- サイド ----
        static void AddSide(List<CustomPart> l)
        {
            const PartCategory S = PartCategory.Side;
            CustomPart p;
            p = Body(l, "Side_Slim", "スリムサイド", S, 1, 35000, "安い。車幅があまり広がらない", "見栄えの上がり方は小さい", 10, 120f, null);
            p.stats.widthM = 0.15f; p.stats.handling = -3;
            p = Body(l, "Side_White", "白サイド", S, 2, 75000, "白で明るく見える", "車幅が広がり、狭路で接触しやすい", 22, 250f, White);
            p.stats.widthM = 0.4f; p.stats.handling = -8;
            p = Body(l, "Side_Black", "黒サイド", S, 3, 75000, "黒で引き締まる", "車幅が広がり、狭路で接触しやすい", 22, 250f, Black);
            p.stats.widthM = 0.4f; p.stats.handling = -8;
            p = Body(l, "Side_Red", "赤サイド", S, 4, 80000, "赤で派手", "車幅が広がり、狭路で接触しやすい", 23, 250f, Red);
            p.stats.widthM = 0.4f; p.stats.handling = -8;
            p = Body(l, "Side_Blue", "青サイド", S, 5, 80000, "青で爽やか", "車幅が広がり、狭路で接触しやすい", 23, 250f, Blue);
            p.stats.widthM = 0.4f; p.stats.handling = -8;
            p = Body(l, "Side_Purple", "紫サイド", S, 6, 85000, "紫で妖しく目立つ", "車幅が広がり、狭路で接触しやすい", 24, 250f, Purple);
            p.stats.widthM = 0.4f; p.stats.handling = -8;
            p = Body(l, "Side_Alumi", "アルミサイド", S, 7, 110000, "軽いので、曲がりにくさが小さい", "値段が高め", 18, 80f, Silver);
            p.stats.widthM = 0.35f; p.stats.handling = -5;
            p = Body(l, "Side_Mirror", "鏡面ステンレス", S, 8, 130000, "鏡のように光る", "車幅が広がり、狭路で接触しやすい", 26, 300f, White * 1.08f);
            p.stats.widthM = 0.4f; p.stats.handling = -8;
            p = Body(l, "Side_Gold", "金サイド", S, 9, 150000, "金色でとても目立つ", "重く、車幅も広がる", 30, 300f, Gold);
            p.stats.widthM = 0.4f; p.stats.handling = -9;
            p = Body(l, "Side_Wide", "ワイドサイド", S, 10, 120000, "幅広で迫力がある", "車幅がかなり広がる。狭路で接触しやすく、小回りが利かない", 32, 350f, null);
            p.stats.widthM = 0.6f; p.stats.handling = -12;
        }

        // ---- エンジン ----
        static EnginePart Engine(List<CustomPart> l, string id, string name, int order, int price, string merit, string demerit,
            float speed, float power, float eco, float massKg, float pitch, float volume)
        {
            EnginePart p = Make<EnginePart>(l, id, name, PartCategory.Engine, price, merit, demerit);
            p.sortOrder = order;
            p.stats.speedKmh = speed; p.stats.powerPercent = power; p.stats.fuelEconomyPercent = eco; p.stats.massKg = massKg;
            p.soundPitch = pitch; p.soundVolume = volume;
            return p;
        }

        static void AddEngines(List<CustomPart> l)
        {
            Engine(l, "Engine_Light", "ライトチューン", 2, 40000, "安い。少し速くなる", "燃料の減りが少し早い", 5f, 8f, -5f, 20f, 1.03f, 1.08f);
            Engine(l, "Engine_Clean", "クリーンディーゼル", 3, 85000, "燃料の減りが少なく、音も静か", "速さはほとんど変わらない", 0f, 5f, 15f, 30f, 0.96f, 0.8f);
            Engine(l, "Engine_Torque", "トルク重視チューン", 4, 90000, "重い荷物でも坂や発進が楽", "最高速度は変わらない。燃料の減りが早い", 0f, 30f, -10f, 50f, 0.95f, 1.2f);
            Engine(l, "Engine_Balance", "バランスチューン", 5, 100000, "速さも加速も燃費も少しずつ良くなる", "どれも大きくは伸びない", 8f, 12f, 5f, 40f, 1.04f, 1.05f);
            Engine(l, "Engine_Highway", "高速巡航チューン", 6, 110000, "高速道路で伸びる", "加速はあまり変わらない", 20f, 5f, -5f, 40f, 1.06f, 1.1f);
            Engine(l, "Engine_SuperEco", "超省燃費チューン", 7, 120000, "燃料の減りが大きく減る。長距離向き", "遅くなり、加速もかなり落ちる", -15f, -18f, 40f, 20f, 0.88f, 0.75f);
            Engine(l, "Engine_Turbo", "ターボ", 8, 160000, "加速がとても良くなる", "燃料の減りがかなり早い", 12f, 35f, -20f, 60f, 1.15f, 1.3f);
            Engine(l, "Engine_V8", "V8載せ替え", 9, 280000, "速さも加速も大きく上がる。音が太い", "重く、燃料をたくさん食う", 25f, 45f, -30f, 300f, 0.85f, 1.6f);
            EnginePart race = Engine(l, "Engine_Race", "競技用エンジン", 10, 350000, "いちばん速い", "燃料をとても食い、扱いが少し難しい", 30f, 50f, -35f, 120f, 1.3f, 1.5f);
            race.stats.handling = -3;
        }

        // ---- タイヤ ----
        static TirePart Tire(List<CustomPart> l, string id, string name, int order, int price, string merit, string demerit,
            float grip, int handling, float eco, float massKg)
        {
            TirePart p = Make<TirePart>(l, id, name, PartCategory.Tires, price, merit, demerit);
            p.sortOrder = order;
            p.grip = grip; p.stats.handling = handling; p.stats.fuelEconomyPercent = eco; p.stats.massKg = massKg;
            return p;
        }

        static void AddTires(List<CustomPart> l)
        {
            Tire(l, "Tires_Budget", "格安タイヤ", 1, 15000, "とにかく安い", "少し滑りやすい", 0.95f, -2, 0f, 0f);
            Tire(l, "Tires_Eco", "低燃費タイヤ", 2, 40000, "転がりが軽く、燃料の減りが少ない", "滑りやすく、曲がりにくい", 0.92f, -3, 8f, 0f);
            Tire(l, "Tires_LongLife", "ロングライフタイヤ", 3, 35000, "燃費が少し良い", "グリップは普通", 1f, 2, 4f, 10f);
            Tire(l, "Tires_Comfort", "コンフォートタイヤ", 4, 45000, "少し曲がりやすく、燃費も少し良い", "大きくは変わらない", 1.03f, 3, 3f, 10f);
            Tire(l, "Tires_AllSeason", "オールシーズンタイヤ", 5, 55000, "ほどよく食いつく。燃費もあまり落ちない", "スポーツ向けほどは曲がらない", 1.08f, 6, -1f, 20f);
            Tire(l, "Tires_Sport", "スポーツタイヤ", 6, 90000, "よく食いついて曲がりやすい", "燃費が悪くなる", 1.22f, 20, -8f, 50f);
            Tire(l, "Tires_Wide", "極太タイヤ", 7, 110000, "太くて食いつきが強い", "重く、燃費が悪い。最高速度が少し落ちる", 1.25f, 18, -10f, 120f).stats.speedKmh = -3f;
            Tire(l, "Tires_Premium", "プレミアムタイヤ", 8, 200000, "よく曲がるのに、燃費があまり落ちない", "値段が高い", 1.3f, 24, -3f, 40f);
            Tire(l, "Tires_Racing", "レーシングタイヤ", 9, 150000, "いちばん食いつく。高速のカーブも怖くない", "燃費がかなり悪い", 1.35f, 28, -14f, 60f);
        }

        // ---- 燃料タンク ----
        static CustomPart Tank(List<CustomPart> l, string id, string name, int order, int price, string merit, string demerit,
            float liters, float massKg, int handling)
        {
            CustomPart p = Make<CustomPart>(l, id, name, PartCategory.FuelTank, price, merit, demerit);
            p.sortOrder = order;
            p.stats.tankLiters = liters; p.stats.massKg = massKg; p.stats.handling = handling;
            return p;
        }

        static void AddTanks(List<CustomPart> l)
        {
            const string Drop = "外すと入りきらない燃料は捨てることになる";
            Tank(l, "Tank_Sub", "サブタンク", 1, 20000, "安い。少しだけ多く積める", "増える量は少ない。" + Drop, 10f, 60f, 0);
            Tank(l, "Tank_Medium", "中型タンク", 2, 35000, "ほどよく増える", "少し重くなる。" + Drop, 20f, 130f, 0);
            Tank(l, "Tank_Alumi", "アルミタンク", 4, 110000, "大型と同じだけ積めて軽い", "値段が高い。" + Drop, 30f, 90f, 0);
            Tank(l, "Tank_EcoKit", "省燃費キット付きタンク", 5, 60000, "少し多く積めて、燃費も少し良くなる", "増える量は少なめ。" + Drop, 15f, 100f, 0).stats.fuelEconomyPercent = 3f;
            Tank(l, "Tank_XL", "特大タンク", 6, 90000, "たくさん積める", "重く、少し曲がりにくい。" + Drop, 50f, 340f, -2);
            Tank(l, "Tank_AlumiXL", "アルミ特大タンク", 7, 180000, "たくさん積めて軽め", "値段が高い。" + Drop, 50f, 160f, 0);
            Tank(l, "Tank_Carbon", "カーボンタンク", 8, 260000, "とても軽い", "値段がとても高い。" + Drop, 40f, 60f, 0);
            Tank(l, "Tank_Twin", "ダブルタンク", 9, 140000, "左右2つで、とても多く積める", "とても重く、曲がりにくい。" + Drop, 70f, 480f, -4);
            Tank(l, "Tank_Monster", "長距離専用タンク", 10, 220000, "給油なしでかなり遠くまで走れる", "とても重く、曲がりにくい。" + Drop, 100f, 700f, -6);
        }

        // ---- 形違い（エアロ・メッキ・電飾・サイド）----
        static CustomPart Shaped(CustomPart p, BodyShape shape) { p.shape = shape; return p; }

        static void AddShapes(List<CustomPart> l)
        {
            const PartCategory A = PartCategory.Aero, C = PartCategory.Chrome, S = PartCategory.Side;
            CustomPart p;

            // エアロ
            p = Shaped(Body(l, "Aero_RoofWing", "ルーフウイング", A, 11, 95000, "キャブの屋根にウイング。少し曲がりやすい", "車高が下がる", 26, 120f, null), BodyShape.AeroRoofWing);
            p.stats.clearanceM = -0.15f; p.stats.speedKmh = 3f; p.stats.fuelEconomyPercent = 2f; p.stats.handling = 2;
            p = Shaped(Body(l, "Aero_LongChin", "出っ歯エアロ", A, 12, 120000, "アゴが長く前に出て迫力がある。先に電球付き", "アゴが低く、段差や坂の入口でよく擦る", 30, 160f, null), BodyShape.AeroLongChin);
            p.stats.clearanceM = -0.3f; p.stats.speedKmh = 4f; p.stats.fuelEconomyPercent = 3f;
            p = Shaped(Body(l, "Aero_RearWing", "リアウイング", A, 13, 100000, "荷台の後ろにウイングと赤い電球。少し曲がりやすい", "車高が下がる", 24, 110f, null), BodyShape.AeroRearWing);
            p.stats.clearanceM = -0.18f; p.stats.speedKmh = 4f; p.stats.fuelEconomyPercent = 4f; p.stats.handling = 2;
            p = Shaped(Body(l, "Aero_Tsuno", "角エアロ", A, 14, 130000, "屋根の角に、先が光る角が2本。とても目立つ", "車高が下がる", 34, 140f, null), BodyShape.AeroTsuno);
            p.stats.clearanceM = -0.2f; p.stats.speedKmh = 2f; p.stats.fuelEconomyPercent = 1f;
            p = Shaped(Body(l, "Aero_Canard", "カナードエアロ", A, 15, 85000, "バンパーの横にカナード。曲がりやすくなる", "車高が下がる", 22, 100f, null), BodyShape.AeroCanard);
            p.stats.clearanceM = -0.18f; p.stats.speedKmh = 4f; p.stats.fuelEconomyPercent = 3f; p.stats.handling = 4;
            p = Shaped(Body(l, "Aero_SharkFin", "シャークフィン", A, 16, 70000, "荷台の屋根にヒレが並ぶ。速さと燃費が少し上がる", "車高が少し下がる", 20, 90f, null), BodyShape.AeroSharkFin);
            p.stats.clearanceM = -0.15f; p.stats.speedKmh = 5f; p.stats.fuelEconomyPercent = 4f;

            // メッキ
            p = Shaped(Body(l, "Chrome_BullBar", "グリルガード", C, 11, 90000, "顔の前にメッキのガード。いかつく見える", "重くなり、曲がりにくい", 26, 750f, null), BodyShape.ChromeBullBar);
            p.stats.handling = -6;
            p = Shaped(Body(l, "Chrome_Stacks", "煙突マフラー", C, 12, 110000, "キャブの後ろにメッキの煙突が2本", "重くなり、車幅も少し広がる", 30, 680f, null), BodyShape.ChromeStacks);
            p.stats.handling = -6; p.stats.widthM = 0.1f;
            p = Shaped(Body(l, "Chrome_Ladder", "リアはしご", C, 13, 50000, "荷台の後ろにメッキのはしご。安い", "後ろの絵が少し隠れる", 16, 350f, null), BodyShape.ChromeLadder);
            p.stats.handling = -3;
            p = Shaped(Body(l, "Chrome_CabRails", "メッキの手すり", C, 14, 60000, "キャブの横と屋根にメッキの手すり", "少し重くなる", 18, 400f, null), BodyShape.ChromeCabRails);
            p.stats.handling = -4;
            p = Shaped(Body(l, "Chrome_RearBumper", "大型リアバンパー", C, 15, 100000, "後ろに太いメッキのバンパーと赤い電球", "重くなり、曲がりにくい", 28, 750f, null), BodyShape.ChromeRearBumper);
            p.stats.handling = -6;

            // ライト・電飾
            Shaped(Lamp(l, "Light_RoofLamps", "屋根の灯体", 11, 110000, "荷台の屋根の前に、大きな灯体が6つ並ぶ", "保安コストがかかり、燃費が悪くなる", 30, 160f, 4000, -6f, 100f, 120f, 1.2f, 1.3f), BodyShape.LightRoofLamps);
            Shaped(Lamp(l, "Light_SideNeon", "横のネオン管", 12, 95000, "荷台の横と床下にネオン管。ネオンの色に光る", "保安コストがかかる", 28, 80f, 3500, -4f, 90f, 110f, 1f, 1.5f), BodyShape.LightSideNeon);
            Shaped(Lamp(l, "Light_RearFrame", "後ろの電飾フレーム", 13, 90000, "荷台の後ろの縁を電球で囲む", "保安コストがかかる", 27, 120f, 3500, -5f, 90f, 110f, 1.2f, 1.2f), BodyShape.LightRearFrame);
            Shaped(Lamp(l, "Light_CabPillars", "キャブの縦電飾", 14, 80000, "キャブの前の角に電球を縦に並べる", "保安コストがかかる", 25, 70f, 3000, -4f, 90f, 110f, 1.1f, 1.1f), BodyShape.LightCabPillars);
            Shaped(Lamp(l, "Light_Andon2", "二段行灯", 15, 140000, "荷台の上にもう1つ行灯を載せる", "重く、保安コストが高い", 36, 180f, 5000, -7f, 95f, 115f, 1.3f, 1.4f), BodyShape.LightAndon2);

            // サイド
            p = Shaped(Body(l, "Side_Steps", "ステップ付きサイド", S, 11, 60000, "キャブの横にメッキの2段ステップ", "車幅が少し広がる", 16, 200f, null), BodyShape.SideSteps);
            p.stats.widthM = 0.25f; p.stats.handling = -5;
            p = Shaped(Body(l, "Side_DoubleBar", "二段サイドバンパー", S, 12, 120000, "荷台の下にメッキのバーが2段", "車幅が広がり、狭路で接触しやすい", 30, 380f, null), BodyShape.SideDoubleBar);
            p.stats.widthM = 0.45f; p.stats.handling = -10;
            p = Shaped(Body(l, "Side_Wave", "波形サイド", S, 13, 100000, "波の形の板が並ぶ", "車幅が広がり、狭路で接触しやすい", 27, 260f, null), BodyShape.SideWave);
            p.stats.widthM = 0.4f; p.stats.handling = -8;
            p = Shaped(Body(l, "Side_Fins", "ウロコサイド", S, 14, 110000, "斜めのメッキの板がウロコのように並ぶ", "車幅が広がり、狭路で接触しやすい", 28, 280f, null), BodyShape.SideFins);
            p.stats.widthM = 0.45f; p.stats.handling = -8;
            p = Shaped(Body(l, "Side_BulbBar", "電球付きサイドバンパー", S, 15, 130000, "太いメッキのバーに電球がずらり", "車幅が広がる。1件ごとに保安コストが少しかかる", 32, 300f, null), BodyShape.SideBulbBar);
            p.stats.widthM = 0.45f; p.stats.handling = -9; p.stats.safetyCostPerJob = 1500;
        }

        // ---- 車種 ----
        static TruckTypePart TruckType(List<CustomPart> l, string id, string name, int order, int price, string merit, string demerit,
            string model, float extend, float massKg, int handling, int looks)
        {
            TruckTypePart p = Make<TruckTypePart>(l, id, name, PartCategory.Chassis, price, merit, demerit);
            p.sortOrder = order;
            p.modelName = model; p.extendM = extend;
            p.stats.massKg = massKg; p.stats.handling = handling; p.stats.looks = looks;
            return p;
        }

        static void AddTruckTypes(List<CustomPart> l)
        {
            TruckType(l, "Truck_Standard", "大型（標準）", 0, 0, "全長10m。いちばん扱いやすい長さ", "",
                "DekotoraTruck", 0f, 0f, 0, 0);
            TruckType(l, "Truck_Short", "大型ショート", 1, 150000, "全長が1.5m短く、軽い。小回りが利き、狭い道や駐車が楽", "荷台の絵が小さくなり、かっこよさが少し下がる",
                "DekotoraTruck_Short", -1.5f, -900f, 8, -5);
            TruckType(l, "Truck_Long", "大型ロング", 2, 300000, "荷台が1.8m長く、迫力がある。人気が上がる", "重い。曲がるときに後ろが内側を通るので、狭い道で引っかけやすい",
                "DekotoraTruck_Long", 1.8f, 1100f, -8, 15);
            // 4t：Tools/make_truck4t.py で作った別のモデル（後ろ1軸・4輪）
            TruckTypePart t4 = TruckType(l, "Truck_4t", "4t（中型）", 3, 180000, "全長8.4mで幅も細い。軽くて、とてもよく曲がる。青いキャブに丸目4灯", "荷台が小さく、かっこよさが少し下がる。燃料タンクも小さい",
                "DekotoraTruck_4t", 0f, -3200f, 14, -4);
            t4.truckClass = TruckTypePart.TruckClass.Medium4t;
            t4.ownPaint = true;
            t4.stats.widthM = -0.25f; t4.stats.tankLiters = -10f;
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
