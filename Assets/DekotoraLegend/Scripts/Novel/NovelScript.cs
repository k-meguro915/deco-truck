using System;
using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// ノベルの1行分。セリフにも地の文にも使う（地の文は話す人を空にする）。
    /// 背景・立ち絵は、その行で変えたいときだけ入れる（空なら前の行のまま）。
    /// </summary>
    [Serializable]
    public class NovelLine
    {
        [Tooltip("話す人の名前。空なら地の文")]
        public string speakerName;

        [TextArea(2, 5)]
        public string text;

        [Tooltip("任意。この行で背景を切り替える（フェードで変わる）。空なら今の背景のまま")]
        public Texture2D background;

        [Tooltip("任意。この行で立ち絵を変える。空なら今の立ち絵のまま")]
        public Texture2D portrait;

        [Tooltip("この行で立ち絵を消す")]
        public bool hidePortrait;

        [Tooltip("この行で背景を消して、ゲームの画面（車庫・町）を後ろに見せる")]
        public bool clearBackground;

        [Tooltip("任意。この行で始める演出の名前（オープニングの 3D のカメラの切り替えなど）。空なら今の演出のまま")]
        public string cue;
    }

    /// <summary>
    /// ノベルで読み進める台本1本分（オープニング・エンディング・途中のイベント）。
    /// Data/Novel の CSV から作る（メニュー「デコトラ・レジェンド → ノベル → CSV から台本を読み込む」）。
    /// 右クリック「作成 → デコトラ・レジェンド → ノベル台本」で空の台本も作れる。
    /// </summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/ノベル台本", fileName = "NewNovelScript")]
    public class NovelScript : ScriptableObject
    {
        public List<NovelLine> lines = new List<NovelLine>();
    }
}
