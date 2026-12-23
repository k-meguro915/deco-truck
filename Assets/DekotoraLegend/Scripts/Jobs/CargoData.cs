using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>荷物の種類（一覧に出す絵。Lock は受けられない依頼の鍵の絵）。アセットが番号で覚えているので、新しい種類は最後に足す。</summary>
    public enum CargoKind { Box, Fish, Precision, Fragile, Frozen, Lock }

    /// <summary>
    /// 荷物1種類のデータ（アセット）。Resources/Cargo に置き、インスペクターで性質を直す。ファイル名が荷物の ID になる。
    /// 依頼（JobData）は「どの荷物を何 kg 運ぶか」だけを持ち、壊れやすさなどの性質はここから取る。
    /// 走行中の傷みと鮮度の計算は CargoState。
    /// </summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/荷物", fileName = "new_cargo")]
    public class CargoData : ScriptableObject
    {
        [Tooltip("画面に出す荷物の名前")]
        public string displayName = "新しい荷物";
        [Tooltip("種類（一覧に出す絵）。動きは下の性質で決まる")]
        public CargoKind kind = CargoKind.Box;
        [Tooltip("壊れやすさ（1.0 が標準。大きいほど荷崩れしやすい）")]
        [Range(0.1f, 4f)] public float fragility = 1f;
        [Tooltip("揺れに弱い（精密機器など）。急ブレーキ・急ハンドルでも荷物が傷む")]
        public bool delicate = false;
        [Tooltip("鮮度の落ちる速さ（0 なら鮮度なし。1 が標準、2 なら2倍の速さ）。荷室の冷凍装置で遅くなる")]
        [Range(0f, 4f)] public float freshRate = 0f;

        /// <summary>荷物の ID（アセットのファイル名）。</summary>
        public string Id { get { return name; } }

        /// <summary>この荷物の性質を、ゲーム中に受ける依頼に写す。</summary>
        public void Fill(JobDef j)
        {
            j.cargoId = Id;
            j.cargoName = displayName;
            j.cargoKind = kind;
            j.fragility = fragility;
            j.delicate = delicate;
            j.freshRate = freshRate;
        }
    }

    /// <summary>荷物の ID の文字列に付けると、インスペクターで荷物の一覧から選べる。</summary>
    public class CargoIdAttribute : PropertyAttribute { }
}
