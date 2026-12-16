using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// エリア（都道府県）1つのデータ（アセット）。Resources/Areas に置き、Unity のインスペクターで作る・直す。
    /// アセットのファイル名がエリアの ID になる（例：tokyo）。依頼（JobData の areaId・CSV の area 列）・
    /// プレイヤーのエリアごとの信頼と評判（PlayerState.AreaProgress）・セーブは、この ID でエリアを指す。
    /// ID は後から変えない（変えると、その ID の依頼と進み具合がつながらなくなる）。
    /// 新しいエリアは、Project ウィンドウの右クリック「作成 → デコトラ・レジェンド → エリア」で足せる。
    /// 依頼一覧のタブと地図は、ここにあるエリアから再生時に並べる（シーンを作り直さなくてよい）。
    /// </summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/エリア", fileName = "new_area")]
    public class AreaData : ScriptableObject
    {
        [Header("表示")]
        [Tooltip("エリアの名前（タブ・見出し・地図に出す。例：東京）")]
        public string displayName = "新しいエリア";
        [Tooltip("タブの並び（小さいほど左。L / R でこの順に切り替える）")]
        public int sortOrder = 0;

        [Header("地図")]
        [Tooltip("地図の形（頂点。左上が原点で y は下向き。単位はおおよそ画面の点。ほかのエリアと同じ座標で描く）。3つ未満なら地図に出さない")]
        public Vector2[] outline = new Vector2[0];
        [Tooltip("地図に名前を置く位置（outline と同じ座標）")]
        public Vector2 labelPosition;

        [Header("天気（1週間）")]
        [Tooltip("月曜から日曜までの、毎晩の天気（7つ）。ゲームの1日目が月曜で、車庫に戻るたびに1日進む。足りない日は晴れ")]
        public WeatherKind[] week = new WeatherKind[7];

        [Header("メモ")]
        [TextArea(2, 4)]
        [Tooltip("ゲームには出ない")]
        public string note = "";

        /// <summary>エリアの ID（アセットのファイル名）。</summary>
        public string Id { get { return name; } }

        public bool HasOutline { get { return outline != null && outline.Length >= 3; } }

        /// <summary>その日（0 から数える）の夜の天気。</summary>
        public WeatherKind WeatherOn(int day)
        {
            int w = Weather.WeekdayOf(day);
            return week != null && w < week.Length ? week[w] : WeatherKind.Clear;
        }
    }

    /// <summary>
    /// 文字列のフィールドを、インスペクターでエリアの一覧から選べるようにする（中身はエリアの ID）。
    /// 選び方はエディタの AreaIdDrawer。
    /// </summary>
    public class AreaIdAttribute : PropertyAttribute { }
}
