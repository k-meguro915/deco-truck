using UnityEngine;

namespace DekotoraLegend
{
    public enum PartId { Aero = 0, Chrome = 1, Lights = 2, Side = 3 }

    public enum LoadBalance { Front = 0, Center = 1, Rear = 2 }

    /// <summary>届け先。下道の先にある3か所。</summary>
    public enum Destination { Shotengai = 0, Port = 1, Onsen = 2 }

    public static class Destinations
    {
        public static readonly string[] Names = { "夜街道商店街", "夜街道漁港", "湯けむり温泉街" };
        public static readonly string[] Places = { "まるかわ商店", "漁港の魚市場", "湯けむり旅館" };
        public static string Name(Destination d) { return Names[(int)d]; }
        public static string Place(Destination d) { return Places[(int)d]; }
    }

    /// <summary>装飾パーツ。見た目（人気）と性能を同時に変える。</summary>
    public class PartDef
    {
        public PartId id;
        public string name;
        public string merit;
        public string demerit;
        public int price;
        public int popularity;
        public float massKg;
        public float clearanceDelta;   // 車高の変化 (m)。マイナスで低くなる
        public float widthDelta;       // 車幅の変化 (m)
        public int safetyCostPerJob;   // 保安コスト（1件ごと）
    }

    /// <summary>配送案件。</summary>
    public class JobDef
    {
        public string name;
        public string cargoName;
        public string description;
        public int reward;
        public float cargoKg;
        public float fragility;        // 荷物の壊れやすさ（1.0 が標準）
        public float timeLimitSec;     // 納期
        public int penalty;            // 荷物が全損したときの違約金
        public int requiredPopularity; // 受注に必要な人気
        public Destination destination = Destination.Shotengai;

        // ---- 実在の高速道路の長距離便 ----
        public bool highway;            // true なら下の路線・IC で走る
        public string highwayRoute;     // Resources の路線データ（例 "Highways/tomei_meishin"）
        public int fromJoint, toJoint;  // HighwayRoute.Joints の番号
        public string destLabel;        // 届け先の表示名
        public string destPlace;
        public float realKm;            // 実際の距離（km）
    }

    /// <summary>調整用の数値はここにまとめてある。</summary>
    public static class Tuning
    {
        public const float BaseMassKg = 8000f;
        public const float BaseWidth = 2.5f;
        public const float BaseClearance = 0.30f;

        public const float TankLiters = 40f;
        public const int FuelPricePerLiter = 180;
        public const int RepairPricePerPercent = 1500;
        public const int StrapPrice = 5000;
        public const int RestPrice = 3000;

        public const int StartMoney = 3000000;   // テストプレイ用に多め（本来は 150000）
        public const float StartFuel = 18f;

        public const float FatiguePerSecond = 1f / 6f;
        public const float FatigueEffectStart = 50f;

        public const float RainChance = 0.35f;        // 夜ごとに雨になる確率
        public const float RainRewardRate = 1.3f;     // 雨の夜は報酬が上がる
        public const float RainGrip = 0.72f;          // 雨で滑りやすくなる（タイヤのグリップの倍率）
        public const float RainFragility = 1.2f;      // 雨は荷崩れもしやすい

        public const int ChapterClearDeliveries = 3;
        public const int ChapterClearTrust = 15;
    }

    public static class Catalog
    {
        public static readonly PartDef[] Parts =
        {
            new PartDef
            {
                id = PartId.Aero, name = "大型エアロ", price = 80000, popularity = 25,
                massKg = 150f, clearanceDelta = -0.20f, widthDelta = 0f, safetyCostPerJob = 0,
                merit = "人気・注目度が上がる",
                demerit = "車高が下がり、段差や坂の入口で底を擦りやすい"
            },
            new PartDef
            {
                id = PartId.Chrome, name = "メッキパーツ", price = 60000, popularity = 20,
                massKg = 600f, clearanceDelta = 0f, widthDelta = 0f, safetyCostPerJob = 0,
                merit = "見栄えが上がる",
                demerit = "重くなり、加速と燃費が悪くなる"
            },
            new PartDef
            {
                id = PartId.Lights, name = "大型ライト・電飾", price = 50000, popularity = 20,
                massKg = 100f, clearanceDelta = 0f, widthDelta = 0f, safetyCostPerJob = 3000,
                merit = "夜道で映える。前方も少し明るくなる",
                demerit = "1件ごとに保安コストがかかる"
            },
            new PartDef
            {
                id = PartId.Side, name = "サイドパーツ", price = 70000, popularity = 20,
                massKg = 250f, clearanceDelta = 0f, widthDelta = 0.40f, safetyCostPerJob = 0,
                merit = "外観評価が上がる",
                demerit = "車幅が広がり、工事の狭路で接触しやすい"
            },
        };

        public static readonly JobDef[] Jobs =
        {
            new JobDef
            {
                name = "町の定期便", cargoName = "日用品", destination = Destination.Shotengai,
                description = "夜街道を走って、商店街のまるかわ商店へ日用品を届けるいつもの便。納期に余裕があり、荷物も丈夫。",
                reward = 30000, cargoKg = 2000f, fragility = 0.6f,
                timeLimitSec = 320f, penalty = 10000, requiredPopularity = 0
            },
            new JobDef
            {
                name = "朝市の鮮魚便", cargoName = "鮮魚", destination = Destination.Port,
                description = "漁港の朝市のセリに間に合わせる鮮魚の便。重く、納期が厳しい。",
                reward = 55000, cargoKg = 3500f, fragility = 1.0f,
                timeLimitSec = 255f, penalty = 30000, requiredPopularity = 0
            },
            new JobDef
            {
                name = "旅館の地酒便", cargoName = "地酒の一升瓶", destination = Destination.Onsen,
                description = "温泉街の老舗旅館へ、宴会に出す地酒を届ける。瓶が割れやすいので丁寧に。",
                reward = 65000, cargoKg = 1800f, fragility = 1.6f,
                timeLimitSec = 330f, penalty = 40000, requiredPopularity = 10
            },
            new JobDef
            {
                name = "冷凍マグロの特急便", cargoName = "冷凍マグロ", destination = Destination.Port,
                description = "初セリに出す大物。とても重いので、坂と合流は余裕をもって。",
                reward = 85000, cargoKg = 6000f, fragility = 0.8f,
                timeLimitSec = 270f, penalty = 50000, requiredPopularity = 25
            },
            new JobDef
            {
                name = "祭りの提灯とガラス細工", cargoName = "提灯・ガラス細工", destination = Destination.Onsen,
                description = "温泉街の湯けむり祭りの実行委員会からの指名。看板になる車にだけ声がかかる。荷物はとても壊れやすい。",
                reward = 90000, cargoKg = 1500f, fragility = 2.2f,
                timeLimitSec = 345f, penalty = 60000, requiredPopularity = 40
            },
        };
    }

    /// <summary>プレイヤーの進行状態（プレイ中のみ保持。セーブはまだない）。</summary>
    public class PlayerState
    {
        public int money = Tuning.StartMoney;
        public int trust = 0;        // 信頼
        public int fame = 0;         // 配送実績で積み上がる評判（人気に加算）
        public float fuel = Tuning.StartFuel;
        public float damage = 0f;    // 車両損傷 0-100
        public float fatigue = 0f;   // 疲労 0-100
        public int deliveries = 0;
        public bool chapterCleared = false;

        // 銀河丸との勝負の成績
        public int rivalWins = 0;
        public int rivalLosses = 0;
        public int rivalStreak = 0;          // いまの連勝数
        public bool raining = false;         // 今夜の天気（案件選択に戻るたびに決まる）

        /// <summary>勝ち星に応じた称号（なければ空）。</summary>
        public string RivalTitle
        {
            get
            {
                if (rivalWins >= 10) return "夜街道の帝王";
                if (rivalWins >= 6) return "銀河を越えた男";
                if (rivalWins >= 3) return "夜街道の一番星";
                if (rivalWins >= 1) return "銀河丸に勝った新人";
                return "";
            }
        }

        public readonly bool[] owned = new bool[4];
        public readonly bool[] equipped = new bool[4];

        public bool IsEquipped(PartId id) { return equipped[(int)id]; }

        public int PartsPopularity
        {
            get
            {
                int p = 0;
                for (int i = 0; i < Catalog.Parts.Length; i++)
                    if (equipped[i]) p += Catalog.Parts[i].popularity;
                return p;
            }
        }

        public int Popularity { get { return PartsPopularity + fame; } }

        public float DecoMassKg
        {
            get
            {
                float m = 0f;
                for (int i = 0; i < Catalog.Parts.Length; i++)
                    if (equipped[i]) m += Catalog.Parts[i].massKg;
                return m;
            }
        }

        public float Width
        {
            get
            {
                float w = Tuning.BaseWidth;
                for (int i = 0; i < Catalog.Parts.Length; i++)
                    if (equipped[i]) w += Catalog.Parts[i].widthDelta;
                return w;
            }
        }

        public float Clearance
        {
            get
            {
                float c = Tuning.BaseClearance;
                for (int i = 0; i < Catalog.Parts.Length; i++)
                    if (equipped[i]) c += Catalog.Parts[i].clearanceDelta;
                return Mathf.Max(0.05f, c);
            }
        }

        public int SafetyCost
        {
            get
            {
                int c = 0;
                for (int i = 0; i < Catalog.Parts.Length; i++)
                    if (equipped[i]) c += Catalog.Parts[i].safetyCostPerJob;
                return c;
            }
        }
    }
}
