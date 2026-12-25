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
        public float SpeedBar { get { return Mathf.InverseLerp(90f, 160f, topSpeedKmh); } }
        public float MassBar { get { return Mathf.InverseLerp(6000f, 18000f, massKg); } }
        public float LooksBar { get { return Mathf.Clamp01(looks / 210f); } }
        public float TankBar { get { return Mathf.InverseLerp(0f, 80f, tankLiters); } }
    }

    /// <summary>依頼の種類（遊び方）。アセットが番号で覚えているので、足すときは最後に。</summary>
    public enum JobKind { Delivery, Promo, Petal }

    /// <summary>配送案件。</summary>
    /// <summary>
    /// ゲーム中に受ける依頼1件（その夜の条件を入れたもの）。元のデータは JobData（Resources/Jobs のアセット）で、
    /// JobGenerator が作る。走行・精算はこれを使う。
    /// </summary>
    [System.Serializable]   // リプレイのファイルに入れる
    public class JobDef
    {
        public string id;               // 元の JobData の ID（高速の便は区間から作る）
        public string name;
        // 荷物の性質は CargoData（Resources/Cargo）から写したもの
        public string cargoId;
        public string cargoName;
        public CargoKind cargoKind;    // 種類（一覧の絵）
        public string description;
        public int reward;
        public float cargoKg;
        public float fragility = 1f;   // 荷物の壊れやすさ（1.0 が標準）
        public float timeLimitSec;     // 納期
        public int penalty;            // 荷物が全損したときの違約金
        public int requiredPopularity; // 受注に必要な人気
        public int requiredTrust;      // 受注に必要な信頼（全エリアの合計）
        public int requiredFame;       // 受注に必要な評判（依頼のエリアで積み上げた分だけ。見た目の分は入らない）
        public JobKind kind;           // 遊び方（配送・宣伝走行・花吹雪走行）
        public int viewerGoal;         // 宣伝走行：見てもらう人数／花吹雪走行：舞わせる枚数の目標（3 段階のまんなか。PromoRules）
        public string brandId;         // 宣伝走行：宣伝するブランドの ID（BrandData）
        public bool delicate;          // 揺れに弱い（急ブレーキ・急ハンドルでも傷む）
        public float freshRate;        // 鮮度の落ちる速さ（0 は鮮度なし、1 が標準）
        public string destinationId = DestinationDefaults.Shotengai;   // 届け先の ID（DestinationData）
        public string areaId = AreaDefaults.Home;   // 依頼のエリアの ID（AreaData。依頼一覧のタブ）

        // ---- 実在の高速道路の長距離便 ----
        public bool highway;            // true なら下の路線・IC で走る
        public string highwayRoute;     // Resources の路線データ（例 "Highways/tomei_meishin"）
        public int fromJoint, toJoint;  // HighwayRoute.Joints の番号
        public string destLabel;        // 届け先の表示名
        public string destPlace;
        public float realKm;            // 実際の距離（km）
        public WeatherKind weather;     // 依頼のエリアの今夜の天気（一覧を作るときに入れる）
        /// <summary>雨か雪の夜の依頼か（報酬が上がり、路面が滑り、荷崩れしやすい）。</summary>
        public bool raining { get { return Weather.Falls(weather); } }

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
        public const float BaseTopSpeedKmh = 120f;   // 標準の最高速度（一般車は高速で 90km/h ほど）
        public const int BaseHandling = 60;          // 標準のハンドリング（空荷の素の車）
        public const float HandlingKgPerPoint = 250f; // 8t を超えた分、この重さごとにハンドリング -1
        public const int FuelPricePerLiter = 180;
        public const int RepairPricePerPercent = 1500;
        public const int TowPrice = 30000;            // 大破したときのレッカー・応急修理代
        public const float TowRepairDamage = 40f;     // 応急修理のあとに残る損傷（%）
        public const int StrapPrice = 5000;
        public const int RestPrice = 3000;

        public const int StartMoney = 150000;
        public const float StartFuel = 18f;

        public const float FatiguePerSecond = 1f / 6f;
        public const float FatigueEffectStart = 50f;

        public const float RainChance = 0.35f;        // 夜ごとに雨になる確率
        public const float RainRewardRate = 1.3f;     // 雨の夜は報酬が上がる
        public const float RainGrip = 0.72f;          // 雨で滑りやすくなる（タイヤのグリップの倍率）
        public const float RainFragility = 1.2f;      // 雨は荷崩れもしやすい
    }

    /// <summary>
    /// エリア1つの進み具合（信頼と評判）。エリアの ID（AreaData のファイル名）で引く。
    /// セーブではこのまま書き出す（JsonUtility で読み書きできる形）。エリアのアセットが消えても、ID ごと残しておく。
    /// </summary>
    [System.Serializable]
    public class AreaProgress
    {
        public string areaId = "";
        /// <summary>このエリアの信頼（0 より下がらない）。プレイヤーの信頼は全エリアの合計。</summary>
        public int trust;
        /// <summary>このエリアでの評判（配送実績。このエリアの人気に足される）。</summary>
        public int fame;
    }

    /// <summary>プレイヤーの進行状態。セーブは ToSave / FromSave で SaveData にして書く（SaveGame）。</summary>
    public class PlayerState
    {
        /// <summary>所持金。0 より下には減らない（足りないときの払い方は、まだ決めていない。足りない分は払わずに済む）。</summary>
        public int money { get { return moneyValue; } set { moneyValue = Mathf.Max(0, value); } }
        [SerializeField] int moneyValue = Tuning.StartMoney;
        // ---- エリアごとの信頼・評判 ----
        [SerializeField] List<AreaProgress> areaProgress = new List<AreaProgress>();

        /// <summary>エリアごとの進み具合（セーブ用。まだ配送していないエリアは入っていないこともある）。</summary>
        public IReadOnlyList<AreaProgress> AreaProgressList { get { return areaProgress; } }

        /// <summary>エリアの進み具合（無ければ作る）。</summary>
        public AreaProgress Area(string areaId)
        {
            string id = AreaCatalog.Resolve(areaId);
            foreach (AreaProgress p in areaProgress)
                if (p.areaId == id) return p;
            AreaProgress n = new AreaProgress { areaId = id };
            areaProgress.Add(n);
            return n;
        }

        public int AreaTrust(string areaId) { return Area(areaId).trust; }
        public int AreaFame(string areaId) { return Area(areaId).fame; }

        /// <summary>そのエリアの人気（見た目のかっこよさ＋そのエリアでの評判）。</summary>
        public int AreaPopularity(string areaId) { return Looks + AreaFame(areaId); }

        /// <summary>エリアの信頼を増やす・減らす（0 より下げない）。実際に変わった分を返す。</summary>
        public int AddTrust(string areaId, int delta)
        {
            AreaProgress p = Area(areaId);
            int before = p.trust;
            p.trust = Mathf.Max(0, p.trust + delta);
            return p.trust - before;
        }

        /// <summary>エリアの評判を増やす・減らす（0 より下げない）。実際に変わった分を返す。</summary>
        public int AddFame(string areaId, int delta)
        {
            AreaProgress p = Area(areaId);
            int before = p.fame;
            p.fame = Mathf.Max(0, p.fame + delta);
            return p.fame - before;
        }

        /// <summary>信頼（全エリアの合計。出発IC の解放・ノベルの条件に使う）。</summary>
        public int trust
        {
            get { int t = 0; foreach (AreaProgress p in areaProgress) t += p.trust; return t; }
        }

        /// <summary>評判（全エリアの合計。人気に加算）。</summary>
        public int fame
        {
            get { int f = 0; foreach (AreaProgress p in areaProgress) f += p.fame; return f; }
        }
        public float fuel = Tuning.StartFuel;
        public float damage = 0f;    // 車両損傷 0-100
        public float fatigue = 0f;   // 疲労 0-100
        public int deliveries = 0;
        /// <summary>届け終えた依頼の ID（エリアの依頼数「クリア / 上限」に使う。セーブ用にリストで持つ）。</summary>
        [SerializeField] List<string> clearedJobs = new List<string>();
        public void MarkCleared(string jobId) { if (!string.IsNullOrEmpty(jobId) && !clearedJobs.Contains(jobId)) clearedJobs.Add(jobId); }
        public bool HasCleared(string jobId) { return !string.IsNullOrEmpty(jobId) && clearedJobs.Contains(jobId); }
        /// <summary>物語の進み具合（見たノベルのイベントとフラグ）。</summary>
        public readonly StoryState story = new StoryState();

        // 銀河丸との勝負の成績
        public int rivalWins = 0;
        public int rivalLosses = 0;
        public int rivalStreak = 0;          // いまの連勝数
        /// <summary>
        /// いまいる所の今夜の天気。車庫ではいつものエリア（AreaCatalog.HomeId）、依頼を受けたらその依頼のエリアの天気。
        /// 走る画面の雨・路面はこれを使う。エリアごとの天気は AreaWeather。
        /// </summary>
        public WeatherKind weather = WeatherKind.Clear;
        /// <summary>何日目か（0 から。ゲームの1日目は月曜）。車庫に戻るたびに1日進み、エリアの天気が切り替わる。</summary>
        public int day { get { return dayValue; } set { dayValue = Mathf.Max(0, value); } }
        [SerializeField] int dayValue = 0;

        /// <summary>エリアの、今夜から daysAhead 日あとの夜の天気。</summary>
        public WeatherKind AreaWeather(string areaId, int daysAhead = 0)
        {
            AreaData a = AreaCatalog.Get(AreaCatalog.Resolve(areaId));
            return a != null ? a.WeatherOn(day + daysAhead) : WeatherKind.Clear;
        }
        /// <summary>雨か雪が降っているか（報酬が上がり、路面が滑り、荷崩れしやすい）。</summary>
        public bool raining { get { return Weather.Falls(weather); } }
        /// <summary>天気の説明（「今夜の天気：雨」など。降る夜は報酬・滑りやすさも）。</summary>
        public string WeatherLine { get { return WeatherLineOf(weather, "今夜の天気"); } }

        /// <summary>天気の説明（head は「今夜の天気」「東京の今夜の天気」など）。</summary>
        public static string WeatherLineOf(WeatherKind weather, string head)
        {
            string name = Weather.NameOf(weather);
            if (Weather.Falls(weather)) return "<color=#8ec9ff>" + head + "：" + name + "</color>　報酬は" + Tuning.RainRewardRate.ToString("F1") + "倍。路面が滑り、荷崩れしやすい。";
            if (weather == WeatherKind.Fog) return "<color=#c8d0dc>" + head + "：霧</color>　見通しが悪い。";
            if (weather == WeatherKind.AfterRain) return "<color=#9fc4e8>" + head + "：雨上がり</color>　路面はまだ濡れている。";
            return head + "：" + name;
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

        /// <summary>これまでに届けた便の、いちばん高い注目度の段階（Attention.level）。上がったとき、結果画面で祝う。</summary>
        public int bestAttention;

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

        // ---- セーブ ----
        /// <summary>セーブに書く形にする（見た目は MainGameManager が足す）。</summary>
        public SaveData ToSave()
        {
            SaveData d = new SaveData
            {
                money = money, fuel = fuel, damage = damage, fatigue = fatigue,
                deliveries = deliveries, day = day,
                rivalWins = rivalWins, rivalLosses = rivalLosses, rivalStreak = rivalStreak,
                bestAttention = bestAttention,
            };
            foreach (AreaProgress p in areaProgress) d.areas.Add(new AreaProgress { areaId = p.areaId, trust = p.trust, fame = p.fame });
            d.clearedJobs.AddRange(clearedJobs);
            d.ownedParts.AddRange(owned);
            foreach (CustomPart p in equipped.Values) if (p != null) d.equippedParts.Add(p.Id);
            d.seenEvents.AddRange(story.SeenEvents);
            d.storyFlags.AddRange(story.Flags);
            return d;
        }

        /// <summary>セーブから戻す。今のゲームに無いパーツ・エリアの ID は、パーツは捨て、エリアはそのまま残す。</summary>
        public static PlayerState FromSave(SaveData d)
        {
            PlayerState s = new PlayerState();
            if (d == null) return s;
            s.money = d.money;
            s.fuel = d.fuel;
            s.damage = Mathf.Clamp(d.damage, 0f, 100f);
            s.fatigue = Mathf.Clamp(d.fatigue, 0f, 100f);
            s.deliveries = d.deliveries;
            s.day = d.day;
            s.rivalWins = d.rivalWins; s.rivalLosses = d.rivalLosses; s.rivalStreak = d.rivalStreak;
            s.bestAttention = Mathf.Clamp(d.bestAttention, 0, Attention.MaxLevel);
            if (d.areas != null)
                foreach (AreaProgress p in d.areas)
                    if (p != null && !string.IsNullOrEmpty(p.areaId)) s.areaProgress.Add(new AreaProgress { areaId = p.areaId, trust = Mathf.Max(0, p.trust), fame = Mathf.Max(0, p.fame) });
            if (d.clearedJobs != null) foreach (string id in d.clearedJobs) s.MarkCleared(id);
            if (d.ownedParts != null) foreach (string id in d.ownedParts) if (!string.IsNullOrEmpty(id)) s.owned.Add(id);
            if (d.equippedParts != null)
                foreach (string id in d.equippedParts)
                {
                    CustomPart p = PartCatalog.Get(id);
                    if (p != null && s.Owns(p)) s.Equip(p);
                }
            if (d.seenEvents != null) foreach (string id in d.seenEvents) s.story.MarkSeen(id);
            if (d.storyFlags != null) foreach (string f in d.storyFlags) s.story.Set(f);
            s.fuel = Mathf.Clamp(s.fuel, 0f, s.TankLiters);
            return s;
        }

        /// <summary>見た目（かっこよさ）：パーツ＋内装の小物。配送実績の評判（fame）は含まない。</summary>
        public int Looks { get { return PartsPopularity + lookPopularity; } }

        /// <summary>鮮度の落ち方の倍率（冷凍装置で小さくなる。何も無ければ 1）。</summary>
        public float FreshFallMul
        {
            get
            {
                float m = 1f;
                foreach (CustomPart p in equipped.Values) m *= Mathf.Clamp01(1f - p.stats.coolPercent / 100f);
                return m;
            }
        }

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

        /// <summary>人気（見た目＋全エリアの評判）。依頼の解放などエリアで決まるものは AreaPopularity。</summary>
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
