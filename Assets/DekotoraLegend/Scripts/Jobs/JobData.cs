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
        [Tooltip("荷物の名前")]
        public string cargoName = "日用品";
        [TextArea(2, 5)]
        public string description = "";
        [Tooltip("一覧に並べる順（小さいほど上。同じなら必要な人気・報酬の順）")]
        public int sortOrder = 0;

        [Header("届け先")]
        public Destination destination = Destination.Shotengai;

        [Header("お金")]
        [Tooltip("報酬（円）。雨の夜は割増になる")]
        public int reward = 30000;
        [Tooltip("荷物が全損したときの違約金（円）。配送に失敗したときはこの半分")]
        public int penalty = 10000;

        [Header("荷物")]
        [Tooltip("荷物の重さ（kg）。重いほど曲がりにくく、燃費が悪くなる")]
        public float cargoKg = 2000f;
        [Tooltip("壊れやすさ（1.0 が標準。大きいほど荷崩れしやすい）")]
        [Range(0.1f, 4f)] public float fragility = 1f;

        [Header("条件")]
        [Tooltip("納期（秒）")]
        public float timeLimitSec = 300f;
        [Tooltip("受けるのに必要な人気")]
        public int requiredPopularity = 0;
        [Tooltip("オフにすると一覧に出さない（作りかけの依頼など）")]
        public bool available = true;

        /// <summary>依頼の ID（アセットのファイル名）。</summary>
        public string Id { get { return name; } }

        /// <summary>ゲーム中に受ける依頼を作る（このアセットの値をそのまま写す）。</summary>
        public JobDef ToJob()
        {
            return new JobDef
            {
                id = Id,
                name = displayName,
                cargoName = cargoName,
                description = description,
                destination = destination,
                reward = reward,
                penalty = penalty,
                cargoKg = cargoKg,
                fragility = fragility,
                timeLimitSec = timeLimitSec,
                requiredPopularity = requiredPopularity,
            };
        }
    }
}
