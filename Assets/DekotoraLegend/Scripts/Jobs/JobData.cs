using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 依頼1件のデータ（アセット）。Resources/Jobs に置き、インスペクターで報酬・荷物・納期などを直す。
    /// アセットのファイル名が依頼の ID になる。
    /// ゲーム中に受ける依頼（JobDef）は JobGenerator がここから作る（雨の夜の割増などはそのときに入れる）。
    /// 新しい依頼は、Project ウィンドウの右クリック「作成 → デコトラ・レジェンド → 依頼」で足せる。
    /// </summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/依頼", fileName = "NewJob")]
    public class JobData : ScriptableObject
    {
        [Header("表示")]
        [Tooltip("依頼の名前（一覧の見出し）")]
        public string displayName = "新しい依頼";
        [TextArea(2, 5)]
        public string description = "";
        [Tooltip("一覧に並べる順（小さいほど上。同じなら必要な人気・報酬の順）")]
        public int sortOrder = 0;

        [Header("エリア")]
        [Tooltip("依頼を受けるエリア（Resources/Areas の AreaData のファイル名）。依頼一覧ではエリアごとのタブに並ぶ。空なら最初に開くエリア")]
        [AreaId] public string areaId = "";

        /// <summary>依頼のエリアの ID（空・無い ID なら最初に開くエリア）。</summary>
        public string AreaId { get { return AreaCatalog.Resolve(areaId); } }

        [Header("届け先")]
        [Tooltip("届け先の ID（Resources/Destinations の DestinationData のファイル名。例：shotengai・port・onsen）")]
        public string destinationId = "";
        [Tooltip("前の版の届け先（destinationId が空のときだけ使う）")]
        [UnityEngine.Serialization.FormerlySerializedAs("destination")]
        [HideInInspector] public Destination legacyDestination = Destination.Shotengai;

        /// <summary>届け先の ID（空なら前の版の届け先から読み替える）。</summary>
        public string DestinationId
        {
            get { return string.IsNullOrEmpty(destinationId) ? DestinationDefaults.IdOf(legacyDestination) : destinationId; }
        }

        [Header("長距離便（届け先の種類が「高速」のとき）")]
        [Tooltip("出発IC（路線の IC の表示名。例：東京IC）。出発ICの解放表にある IC だけ使える")]
        public string originIc = "";
        [Tooltip("報酬を距離から自動で決めた（CSV では auto と書く）")]
        public bool autoReward;
        [Tooltip("違約金を報酬から自動で決めた（報酬の半分。CSV では auto と書く）")]
        public bool autoPenalty;
        [Tooltip("納期を距離から自動で決めた（CSV では auto と書く）")]
        public bool autoTimeLimit;

        [Header("お金")]
        [Tooltip("報酬（円）。雨の夜は割増になる")]
        public int reward = 30000;
        [Tooltip("荷物が全損したときの違約金（円）。配送に失敗したときはこの半分")]
        public int penalty = 10000;

        [Header("荷物")]
        [Tooltip("運ぶ荷物（Resources/Cargo の CargoData）。壊れやすさ・揺れ・鮮度は荷物のアセットで決まる")]
        [CargoId] public string cargoId = "";
        [Tooltip("前の版の荷物の名前（cargoId が空のときだけ使う）")]
        [UnityEngine.Serialization.FormerlySerializedAs("cargoName")]
        [HideInInspector] public string legacyCargoName = "";
        [Tooltip("荷物の重さ（kg）。重いほど曲がりにくく、燃費が悪くなる")]
        public float cargoKg = 2000f;

        [Header("遊び方")]
        [Tooltip("Delivery：荷物を届ける　Promo：宣伝走行（町を自由に走って、見てもらえた人数で決まる。納期は、全体の制限時間になる）　Petal：花吹雪走行（桜並木をゴールまで走り、舞わせた花びらの枚数で決まる）")]
        public JobKind kind = JobKind.Delivery;
        [Tooltip("宣伝走行：上の報酬どおりになる人数。花吹雪走行：同じく枚数（それより多いと、その分だけ報酬が増える。上限なし）")]
        public int viewerGoal = 0;
        [Tooltip("宣伝走行：宣伝するブランド（Resources/Brands の BrandData）。走行中の左上のカードがこのブランドの見た目になる")]
        [BrandId] public string brandId = "";

        [Header("条件")]
        [Tooltip("納期（秒）")]
        public float timeLimitSec = 300f;
        [Tooltip("受けるのに必要な人気")]
        public int requiredPopularity = 0;
        [Tooltip("受けるのに必要な信頼（全エリアの合計）。難しい依頼ほど高くする")]
        public int requiredTrust = 0;
        [Tooltip("受けるのに必要な評判（依頼のエリアで積み上げた分だけ。見た目の分は入らないので、パーツを買うだけでは届かない）")]
        public int requiredFame = 0;
        [Tooltip("オフにすると一覧に出さない（作りかけの依頼など）")]
        public bool available = true;

        /// <summary>依頼の ID（アセットのファイル名）。</summary>
        public string Id { get { return name; } }

        /// <summary>運ぶ荷物（無ければ null）。cargoId が空なら、前の版の荷物の名前から探す。</summary>
        public CargoData Cargo { get { return CargoCatalog.Find(string.IsNullOrEmpty(cargoId) ? legacyCargoName : cargoId); } }

        /// <summary>届け先が「高速」の依頼（長距離便）か。</summary>
        public bool IsHighway
        {
            get { DestinationData d = DestinationCatalog.Get(DestinationId); return d != null && d.IsHighway; }
        }

        /// <summary>ゲーム中に受ける依頼を作る（このアセットの値をそのまま写す。長距離便は路線・IC も入れる）。</summary>
        public JobDef ToJob()
        {
            JobDef j = new JobDef
            {
                id = Id,
                name = displayName,
                description = description,
                destinationId = DestinationId,
                areaId = AreaId,
                reward = reward,
                penalty = penalty,
                cargoKg = cargoKg,
                timeLimitSec = timeLimitSec,
                requiredPopularity = requiredPopularity,
                requiredTrust = requiredTrust,
                requiredFame = requiredFame,
                kind = kind,
                viewerGoal = viewerGoal,
                brandId = brandId,
            };
            CargoData c = Cargo;
            if (c != null) c.Fill(j);
            else
            {
                j.cargoName = "荷物";
                Debug.LogWarning("[JobData] " + Id + "：荷物「" + cargoId + "」のアセットが無いので、ふつうの荷物として扱います。");
            }
            DestinationData d = DestinationCatalog.Get(j.destinationId);
            // 本物の地図の下道を走る分だけ、納期を延ばす
            if (d != null && d.IsHighway) j.timeLimitSec += RealTown.ExtraSec(originIc, true) + RealTown.ExtraSec(d.exitIc, false);
            if (d != null && d.IsHighway && !HighwayJobs.Fill(j, d, originIc))
                Debug.LogWarning("[JobData] " + Id + "：長距離便の区間（" + originIc + " → " + d.exitIc + "）が走れません。");
            return j;
        }
    }
}
