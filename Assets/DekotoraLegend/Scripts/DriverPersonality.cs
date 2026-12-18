using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 運転手の性格（データアセット）。TrafficCar が車を操作するときに、この補正をかける。
    /// 譲りやすい車・我の強い車といった、車ごとの違いを作る。
    /// アセットは Resources/Traffic/Personalities に置く（TrafficCatalog が読む）。
    /// </summary>
    [CreateAssetMenu(menuName = "DekotoraLegend/Traffic/Driver Personality", fileName = "DriverPersonality")]
    public class DriverPersonality : ScriptableObject
    {
        [Tooltip("ID（英数字）")]
        public string id = "normal";
        [Tooltip("表示名")]
        public string displayName = "普通";
        [TextArea] public string description = "";
        [Tooltip("出てくる割合（重み）。全部の性格の合計に対する比")]
        public float weight = 1f;

        [Header("走り（基本ステータスへの倍率）")]
        [Tooltip("出したい速さ")]
        public float speedMul = 1f;
        [Tooltip("アクセルの踏み方")]
        public float accelMul = 1f;
        [Tooltip("ブレーキの踏み方（大きいほど強く踏む）")]
        public float decelMul = 1f;

        [Header("車間と視野（基本ステータスへの倍率）")]
        [Tooltip("止まるときに空ける車間")]
        public float stopDistanceMul = 1f;
        [Tooltip("走っているときの車間（秒）")]
        public float headwayMul = 1f;
        [Tooltip("視野：前の車に気づく距離・車線変更で後ろを見る距離")]
        public float viewMul = 1f;

        [Header("譲る・譲らない")]
        [Tooltip("プレイヤーに道を譲りやすさ（譲る確率への倍率）")]
        public float yieldMul = 1f;
        [Tooltip("譲るときに落とす速さの幅（基本ステータスへの倍率）")]
        public float yieldMarginMul = 1f;
        [Range(0f, 1f), Tooltip("譲らないと決めたとき、速さを上げて車間を詰める確率")]
        public float assertiveness = 0.15f;

        [Header("車線変更")]
        [Tooltip("車線変更を考える回数（大きいほどよく考える）")]
        public float laneChangeMul = 1f;
        [Tooltip("車線変更に要る隙間（小さいほど狭い所へも入る）")]
        public float laneGapMul = 1f;
        [Tooltip("車線変更にかける時間（小さいほど素早く寄る）")]
        public float laneChangeTimeMul = 1f;
        [Tooltip("車線変更を終えてから次の車線変更までの間（基本ステータスへの倍率）。小さいほど続けて車線を変える")]
        public float laneChangeCooldownMul = 1f;
        [Tooltip("遅い車の後ろで我慢する時間（秒）。過ぎると追い越しにいく")]
        public float patience = 6f;
        [Range(0f, 1f), Tooltip("追い越しの後に左の車線へ戻りやすさ")]
        public float keepLeft = 0.6f;

        [Header("合図（ウインカー）の癖")]
        [Range(0f, 1f), Tooltip("車線変更で合図を出す確率")]
        public float signalChance = 0.97f;
        [Tooltip("合図を出してから動き出すまで（秒）。小さいほど出すのが遅い")]
        public float signalLead = 1.5f;
        [Tooltip("移り終えてから合図を消すまで（秒）")]
        public float signalOffDelay = 0.3f;
        [Range(0f, 1f), Tooltip("合図を消し忘れる確率")]
        public float signalForget = 0.02f;
        [Tooltip("消し忘れたとき、点けっぱなしにしている時間（秒）")]
        public float signalForgetTime = 10f;

        [Header("思考吹き出し")]
        [Tooltip("吹き出しの縁の色（性格が見分けられるように）")]
        public Color bubbleTint = new Color(0.55f, 0.7f, 0.9f);
        [Tooltip("きっかけごとのセリフと出し方。無いきっかけでは吹き出しを出さない")]
        public System.Collections.Generic.List<ThoughtLines> thoughts = new System.Collections.Generic.List<ThoughtLines>();

        /// <summary>きっかけ trigger のセリフ（無ければ null）。</summary>
        public ThoughtLines Thought(ThoughtTrigger trigger)
        {
            if (thoughts == null) return null;
            foreach (ThoughtLines t in thoughts) if (t != null && t.trigger == trigger) return t;
            return null;
        }
    }
}
