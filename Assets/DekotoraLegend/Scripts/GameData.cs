using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    public enum LoadBalance { Front = 0, Center = 1, Rear = 2 }

    /// <summary>前の版の届け先（下道の先の3か所）。今は届け先 ID（DestinationData）を使う。古い依頼のアセットを読むときだけ使う。</summary>
    public enum Destination { Shotengai = 0, Port = 1, Onsen = 2 }

    /// <summary>依頼の届け先の表示（高速の便は依頼に入っている名前、町の依頼は DestinationData から）。</summary>
    public static class Destinations
    {
        public static string Name(JobDef j)
        {
            if (j.highway) return j.destLabel;
            DestinationData d = DestinationCatalog.Get(j.destinationId);
            return d != null ? d.displayName : "（届け先 " + j.destinationId + " が無い）";
        }

        public static string Place(JobDef j)
        {
            if (j.highway) return j.destPlace;
            DestinationData d = DestinationCatalog.Get(j.destinationId);
            return d != null ? d.placeName : "";
        }
    }

    /// <summary>
    /// トラックのステータス。パーツ・ガレージの見た目・荷物から PlayerState.Stats() で計算する。
    /// 走りへの反映は TruckController.ApplyLoadout で行う。
    /// </summary>
    public struct TruckStats
    {
        public float topSpeedKmh;   // 最高速度
        public float powerMul;      // エンジン出力の倍率
        public int handling;        // ハンドリング性能（0〜100。重いほど下がる）
        public float handlingMul;   // ハンドル操作の効き（パーツだけで決まる倍率。重さは物理で効く）
        public float massKg;        // 総重量（車体＋パーツ＋荷物）
        public int looks;           // 見た目（かっこよさ）
        public float tankLiters;    // 燃料タンクの容量
        public float fuelUseMul;    // 燃料の減り方（パーツの倍率）
        public int efficiency;      // 燃費（0〜100。重さも含めた目安）

        /// <summary>0〜1 に直した値（画面のバー用）。</summary>
        public float SpeedBar { get { return Mathf.InverseLerp(110f, 190f, topSpeedKmh); } }
        public float MassBar { get { return Mathf.InverseLerp(6000f, 18000f, massKg); } }
        public float LooksBar { get { return Mathf.Clamp01(looks / 130f); } }
        public float TankBar { get { return Mathf.InverseLerp(0f, 80f, tankLiters); } }
    }

    /// <summary>配送案件。</summary>
    /// <summary>
    /// ゲーム中に受ける依頼1件（その夜の条件を入れたもの）。元のデータは JobData（Resources/Jobs のアセット）で、
    /// JobGenerator が作る。走行・精算はこれを使う。
    /// </summary>
    public class JobDef
    {
        public string id;               // 元の JobData の ID（高速の便は区間から作る）
        public string name;
        public string cargoName;
        public string description;
        public int reward;
        public float cargoKg;
        public float fragility;        // 荷物の壊れやすさ（1.0 が標準）
        public float timeLimitSec;     // 納期
        public int penalty;            // 荷物が全損したときの違約金
        public int requiredPopularity; // 受注に必要な人気
        public string destinationId = DestinationDefaults.Shotengai;   // 届け先の ID（DestinationData）

        // ---- 実在の高速道路の長距離便 ----
        public bool highway;            // true なら下の路線・IC で走る
        public string highwayRoute;     // Resources の路線データ（例 "Highways/tomei_meishin"）
        public int fromJoint, toJoint;  // HighwayRoute.Joints の番号
        public string destLabel;        // 届け先の表示名
        public string destPlace;
        public float realKm;            // 実際の距離（km）

        /// <summary>同じ中身の写し（雨の夜の条件などを入れるとき、元を変えないため）。</summary>
        public JobDef Clone() { return (JobDef)MemberwiseClone(); }
    }

    /// <summary>調整用の数値はここにまとめてある。</summary>
    public static class Tuning
    {
        public const float BaseMassKg = 8000f;
        public const float BaseWidth = 2.5f;
        public const float BaseClearance = 0.30f;

        public const float TankLiters = 40f;         // 標準の燃料タンク（パーツで増える。実際の容量は PlayerState.TankLiters）
        public const float BaseTopSpeedKmh = 150f;   // 標準の最高速度
        public const int BaseHandling = 60;          // 標準のハンドリング（空荷の素の車）
        public const float HandlingKgPerPoint = 250f; // 8t を超えた分、この重さごとにハンドリング -1
        public const int FuelPricePerLiter = 180;
        public const int RepairPricePerPercent = 1500;
        public const int TowPrice = 30000;            // 大破したときのレッカー・応急修理代
        public const float TowRepairDamage = 40f;     // 応急修理のあとに残る損傷（%）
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

    /// <summary>プレイヤーの進行状態（プレイ中のみ保持。セーブはまだない）。</summary>
    public class PlayerState
    {
        public int money = Tuning.StartMoney;
        /// <summary>信頼。下限は 0（マイナスにはならない。失敗が続いても町の依頼は受けられる）。</summary>
        public int trust
        {
            get { return trustValue; }
            set { trustValue = Mathf.Max(0, value); }
        }
        int trustValue = 0;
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
        public WeatherKind weather = WeatherKind.Clear;   // 今夜の天気（案件選択に戻るたびに決まる）
        /// <summary>雨か雪が降っているか（報酬が上がり、路面が滑り、荷崩れしやすい）。</summary>
        public bool raining { get { return Weather.Falls(weather); } }
        /// <summary>天気の説明（「今夜の天気：雨」など。降る夜は報酬・滑りやすさも）。</summary>
        public string WeatherLine
        {
            get
            {
                string name = Weather.NameOf(weather);
                if (raining) return "<color=#8ec9ff>今夜の天気：" + name + "</color>　報酬は" + Tuning.RainRewardRate.ToString("F1") + "倍。路面が滑り、荷崩れしやすい。";
                if (weather == WeatherKind.Fog) return "<color=#c8d0dc>今夜の天気：霧</color>　見通しが悪い。";
                if (weather == WeatherKind.AfterRain) return "<color=#9fc4e8>今夜の天気：雨上がり</color>　路面はまだ濡れている。";
                return "今夜の天気：" + name;
            }
        }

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

        // ---- カスタマイズパーツ（1カテゴリに1つ）----
        readonly HashSet<string> owned = new HashSet<string>();
        readonly Dictionary<PartCategory, CustomPart> equipped = new Dictionary<PartCategory, CustomPart>();

        /// <summary>内装の小物（シャンデリア・コサージュ）のかっこよさ。TruckLook.Coolness を GameManager が入れる。</summary>
        public int lookPopularity = 0;

        /// <summary>付けているパーツ（無ければ null）。</summary>
        public CustomPart Equipped(PartCategory c)
        {
            CustomPart p;
            return equipped.TryGetValue(c, out p) ? p : null;
        }

        /// <summary>付けているパーツを、その型で（例 Equipped&lt;LightPart&gt;(PartCategory.DecoLights)）。</summary>
        public T Equipped<T>(PartCategory c) where T : CustomPart { return Equipped(c) as T; }

        public bool IsEquipped(PartCategory c) { return Equipped(c) != null; }
        public bool IsEquipped(CustomPart p) { return p != null && Equipped(p.category) == p; }

        /// <summary>持っているか（値段 0 のパーツは最初から持っている）。</summary>
        public bool Owns(CustomPart p) { return p != null && (p.IsFree || owned.Contains(p.Id)); }

        public void MarkOwned(CustomPart p) { if (p != null) owned.Add(p.Id); }

        /// <summary>付ける。同じカテゴリの前のパーツは外れる。</summary>
        public void Equip(CustomPart p) { if (p != null) equipped[p.category] = p; }

        public void Unequip(PartCategory c) { equipped.Remove(c); }

        public IEnumerable<CustomPart> AllEquipped { get { return equipped.Values; } }

        /// <summary>見た目（かっこよさ）：パーツ＋内装の小物。配送実績の評判（fame）は含まない。</summary>
        public int Looks { get { return PartsPopularity + lookPopularity; } }

        /// <summary>燃料タンクの容量（大型タンクで増える）。</summary>
        public float TankLiters
        {
            get
            {
                float t = Tuning.TankLiters;
                foreach (CustomPart p in equipped.Values) t += p.stats.tankLiters;
                return Mathf.Max(5f, t);
            }
        }

        /// <summary>いまの装備と荷物でのステータス。</summary>
        public TruckStats Stats(float cargoKg)
        {
            TruckStats s = new TruckStats();
            float speed = Tuning.BaseTopSpeedKmh, power = 1f, fuelMul = 1f;
            int hand = 0;
            foreach (CustomPart p in equipped.Values)
            {
                speed += p.stats.speedKmh;
                power += p.stats.powerPercent / 100f;
                hand += p.stats.handling;
                fuelMul *= p.stats.FuelUseMul;
            }
            s.topSpeedKmh = Mathf.Max(40f, speed);
            s.powerMul = Mathf.Max(0.3f, power);
            s.massKg = Tuning.BaseMassKg + DecoMassKg + cargoKg;
            s.handlingMul = Mathf.Max(0.5f, 1f + hand / 100f);
            float overKg = Mathf.Max(0f, s.massKg - Tuning.BaseMassKg);
            s.handling = Mathf.Clamp(Tuning.BaseHandling + hand - Mathf.RoundToInt(overKg / Tuning.HandlingKgPerPoint), 0, 100);
            s.looks = Looks;
            s.tankLiters = TankLiters;
            s.fuelUseMul = fuelMul;
            // 燃料の減りは重さに比例する（TruckController）。10t・倍率1 を 50 点とする
            s.efficiency = Mathf.Clamp(Mathf.RoundToInt(50f * 10000f / (s.massKg * fuelMul)), 0, 100);
            return s;
        }

        public int PartsPopularity
        {
            get { int v = 0; foreach (CustomPart p in equipped.Values) v += p.stats.looks; return v; }
        }

        public int Popularity { get { return Looks + fame; } }

        public float DecoMassKg
        {
            get { float m = 0f; foreach (CustomPart p in equipped.Values) m += p.stats.massKg; return m; }
        }

        public float Width
        {
            get { float w = Tuning.BaseWidth; foreach (CustomPart p in equipped.Values) w += p.stats.widthM; return w; }
        }

        public float Clearance
        {
            get { float c = Tuning.BaseClearance; foreach (CustomPart p in equipped.Values) c += p.stats.clearanceM; return Mathf.Max(0.05f, c); }
        }

        public int SafetyCost
        {
            get { int c = 0; foreach (CustomPart p in equipped.Values) c += p.stats.safetyCostPerJob; return c; }
        }
    }
}
