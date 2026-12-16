using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// ノベルを流すきっかけ。アセットには番号で保存されるので、番号は変えない・詰めない
    /// （0 は前の版の「オープニング」。オープニングは Opening シーンで流すようにしたので空き番号）。
    /// </summary>
    public enum NovelTiming
    {
        [InspectorName("車庫に入ったとき")] GarageEnter = 1,
        [InspectorName("配送のあと（車庫に戻ったとき）")] AfterDelivery = 2,
        [InspectorName("章をクリアしたとき（車庫に戻ったとき）")] ChapterClear = 3,
        [InspectorName("走り出す前")] DriveStart = 4,
        [InspectorName("届け先に着いたとき（結果の前）")] Arrive = 5,
    }

    /// <summary>ノベルが終わったあとにすること。</summary>
    public enum NovelAfter
    {
        [InspectorName("何もしない（ゲームに戻る）")] None,
        [InspectorName("タイトルへ（エンディング用）")] GoToTitle,
    }

    /// <summary>
    /// ノベルのイベント1つ（アセット）。Resources/NovelEvents に置く。
    /// 「いつ（きっかけ）・どんな条件で・どの台本を流すか」を決める。
    /// 同じきっかけで条件に合うものが複数あれば、優先度の高いものを1つだけ流す。
    /// 新しいイベントは、右クリック「作成 → デコトラ・レジェンド → ノベルのイベント」で足せる。
    /// </summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/ノベルのイベント", fileName = "NewNovelEvent")]
    public class NovelEvent : ScriptableObject
    {
        [Header("流すもの")]
        public NovelScript script;
        public NovelTiming timing = NovelTiming.GarageEnter;
        [Tooltip("1回見たら、もう流さない")]
        public bool once = true;
        [Tooltip("同じきっかけで条件に合うものが複数あるとき、大きいほうを流す")]
        public int priority = 0;

        [Header("条件（0・空なら問わない）")]
        [Tooltip("配送した回数がこれ以上")]
        public int minDeliveries = 0;
        [Tooltip("信頼がこれ以上")]
        public int minTrust = 0;
        [Tooltip("人気がこれ以上")]
        public int minPopularity = 0;
        [Tooltip("届け先の ID（例：shotengai・port・onsen）。「走り出す前」「届け先に着いたとき」「配送のあと」で使う")]
        public string destinationId = "";
        [Tooltip("届けられたとき（配送が成功したとき）だけ流す。「届け先に着いたとき」「配送のあと」で使う")]
        public bool onlyWhenDelivered = true;
        [Tooltip("このフラグが立っているときだけ流す")]
        public string requiredFlag = "";
        [Tooltip("このフラグが立っていたら流さない")]
        public string blockedFlag = "";

        [Header("終わったら")]
        [Tooltip("流し終えたら立てるフラグ（ほかのイベントの条件に使う）")]
        public string setFlag = "";
        public NovelAfter after = NovelAfter.None;

        /// <summary>イベントの ID（アセットのファイル名）。</summary>
        public string Id { get { return name; } }

        /// <summary>今の状態で流してよいか。</summary>
        public bool Matches(NovelTiming t, PlayerState state, NovelContext ctx)
        {
            if (script == null || script.lines.Count == 0) return false;
            if (timing != t) return false;
            StoryState story = state.story;
            if (once && story.Seen(Id)) return false;
            if (state.deliveries < minDeliveries) return false;
            if (state.trust < minTrust) return false;
            if (minPopularity > 0 && state.Popularity < minPopularity) return false;
            if (!string.IsNullOrEmpty(requiredFlag) && !story.Has(requiredFlag)) return false;
            if (!string.IsNullOrEmpty(blockedFlag) && story.Has(blockedFlag)) return false;
            if (!string.IsNullOrEmpty(destinationId) && (ctx == null || ctx.destinationId != destinationId)) return false;
            if (onlyWhenDelivered && ctx != null && ctx.hasResult && !ctx.delivered) return false;
            return true;
        }
    }

    /// <summary>イベントを選ぶときの、その場の様子（届け先・配送の結果）。</summary>
    public class NovelContext
    {
        public string destinationId = "";
        /// <summary>配送の結果が決まっているか（決まっていれば delivered が使える）。</summary>
        public bool hasResult;
        public bool delivered;
    }
}
