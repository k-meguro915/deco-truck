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
        public const string TestScene = "SampleScene";

        /// <summary>Build Settings に並べる順（先頭がゲームを起動したときに開くシーン）。</summary>
        public static readonly string[] BuildOrder = { Title, Opening, Garage, Shop, DriveTown, TestScene };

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
                default: return sceneName;
            }
        }
    }
}
