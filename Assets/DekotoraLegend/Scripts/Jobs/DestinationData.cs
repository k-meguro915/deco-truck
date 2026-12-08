using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 届け先1か所のデータ（アセット）。Resources/Destinations に置き、Unity のインスペクターで作る・直す。
    /// アセットのファイル名が届け先の ID になる（例：port）。依頼（JobData・CSV の destination_id）はこの ID で届け先を指す。
    ///   ・表示：町の名前・店の名前
    ///   ・走る道：町の道筋の番号（TownBuilder が作る届け先の道筋。今は 0 商店街・1 漁港・2 温泉街）
    ///   ・無線：近づいたときに話しかけてくる相手とセリフ
    ///   ・案内：一時停止の画面などに出す道の説明
    /// 種類が「高速」の届け先は長距離便用：路線・到着IC・物流センター、降りた後の町の届け先（任意）を持つ。
    /// 新しい届け先は、Project ウィンドウの右クリック「作成 → デコトラ・レジェンド → 届け先」で足せる
    /// （道筋をシーンで作れるようになるまでは、今ある道筋の番号から選ぶ）。
    /// </summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/届け先", fileName = "new_destination")]
    public class DestinationData : ScriptableObject
    {
        [Header("種類")]
        [Tooltip("町：町の中の納品場所へ走る。高速：実在の高速道路の到着IC で降りる（長距離便）")]
        public DestinationKind kind = DestinationKind.Town;

        [Header("表示")]
        [Tooltip("町の名前（一覧・ナビに出す）")]
        public string displayName = "新しい届け先";
        [Tooltip("届ける店・場所の名前")]
        public string placeName = "";

        [Header("走る道")]
        [Tooltip("町の道筋の番号（TownBuilder の届け先の順。0 商店街・1 漁港・2 温泉街）")]
        public int courseIndex = 0;
        [Tooltip("車庫からのおおよその道のり（km。案内の文に出す）")]
        public float approxKm = 3f;

        [Header("無線（近づいたとき）")]
        public string radioCaller = "";
        [TextArea(2, 4)]
        public string radioLine = "";

        [Header("案内")]
        [Tooltip("下道に降りてからの道の説明（一時停止の画面などに出す）")]
        [TextArea(2, 4)]
        public string routeNote = "";

        [Header("高速（種類が「高速」のとき）")]
        [Tooltip("路線データ（Resources の中のパス）")]
        public string highwayRoute = HighwayJobs.DefaultRoute;
        [Tooltip("到着IC（路線の IC の表示名。例：名古屋IC）")]
        public string exitIc = "";
        [Tooltip("物流センターの名前（町の届け先が無いとき、ここで納品する）")]
        public string centerName = "";
        [Tooltip("IC を降りた後に走る町の届け先の ID（空なら高速だけ走り、出口の先の物流センターで納品）")]
        public string townDestinationId = "";

        /// <summary>届け先の ID（アセットのファイル名）。</summary>
        public string Id { get { return name; } }

        public bool IsHighway { get { return kind == DestinationKind.Highway; } }
    }

    public enum DestinationKind
    {
        [InspectorName("町")] Town = 0,
        [InspectorName("高速")] Highway = 1,
    }
}
