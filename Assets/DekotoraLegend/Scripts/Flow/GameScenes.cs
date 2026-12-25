namespace DekotoraLegend
{
    /// <summary>
    /// シーンの名前（Build Settings に登録する名前と同じ）。
    /// SampleScene は動作確認用で、全部入りの GameManager が動く。本番のシーンは MainGameManager が進める。
    /// </summary>
    public static class GameScenes
    {
        public const string Title = "Title";
        public const string Opening = "Opening";
        public const string Garage = "Garage";
        public const string Shop = "Shop";
        public const string DriveTown = "Drive_Town";
        /// <summary>宣伝走行（評判で受けられる依頼。町は同じで、進め方・画面が配送と違う）。</summary>
        public const string DrivePromo = "Drive_Promo";
        /// <summary>花吹雪走行（評判で受けられる依頼。祭りの後の川沿いの桜並木）。</summary>
        public const string DrivePetal = "Drive_Petal";
        /// <summary>撮影走行（自由に走って、走り終えたら撮影スタジオで写真に残す。依頼ではなく、車庫から行く）。</summary>
        public const string DrivePhotograph = "Drive_Photograph";
        public const string TestScene = "SampleScene";

        /// <summary>Build Settings に並べる順（先頭がゲームを起動したときに開くシーン）。</summary>
        public static readonly string[] BuildOrder = { Title, Opening, Garage, Shop, DriveTown, DrivePromo, DrivePetal, DrivePhotograph, TestScene };

        /// <summary>依頼を走るシーン。</summary>
        public static string DriveFor(JobDef job)
        {
            if (job == null) return DriveTown;
            return job.kind == JobKind.Promo ? DrivePromo : job.kind == JobKind.Petal ? DrivePetal : DriveTown;
        }

        /// <summary>ロード画面に出す見出し（行き先）。</summary>
        public static string Heading(string sceneName)
        {
            switch (sceneName)
            {
                case Title: return "タイトルへ";
                case Opening: return "物語のはじまり";
                case Garage: return "車庫へ";
                case Shop: return "パーツショップへ";
                case DriveTown: return "町へ出発";
                case DrivePromo: return "宣伝走行へ出発";
                case DrivePetal: return "雑誌の撮影へ出発";
                case DrivePhotograph: return "桜並木の撮影へ出発";
                default: return sceneName;
            }
        }
    }
}
