using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>ブランドのマーク（白い形の絵）。アセットが番号で覚えているので、新しい絵は最後に足す。描き方は BrandIcon。</summary>
    public enum BrandMark { Bag, Bowl, Shirt, Cup }

    /// <summary>
    /// 宣伝走行の依頼主（飲食店・服の店など）のデータ（アセット）。Resources/Brands に置く。ファイル名がブランドの ID になる。
    /// 走行中の左上のカードが、このブランドの色・マーク・宣伝文句になる。
    /// </summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/ブランド（宣伝走行）", fileName = "new_brand")]
    public class BrandData : ScriptableObject
    {
        [Tooltip("画面に出すブランドの名前")]
        public string displayName = "新しいブランド";
        [Tooltip("宣伝文句（17 文字くらいまで）")]
        public string slogan = "";
        [Tooltip("ブランドの色。上に白い文字が乗るので、濃いめの色にする")]
        public Color color = new Color(0.12f, 0.43f, 0.55f);
        [Tooltip("カードの地の色。上に黒い文字が乗るので、白に近い色にする")]
        public Color paper = Color.white;
        [Tooltip("マークの絵")]
        public BrandMark mark = BrandMark.Bag;
        [Tooltip("ロゴの画像（背景が透明の、白一色の絵）。入れると、上のマークの代わりに使う。色は画面が付ける")]
        public Sprite logo;

        /// <summary>ブランドの ID（アセットのファイル名）。</summary>
        public string Id { get { return name; } }
    }

    /// <summary>ブランドの ID の文字列に付けると、インスペクターでブランドの一覧から選べる。</summary>
    public class BrandIdAttribute : PropertyAttribute { }
}
