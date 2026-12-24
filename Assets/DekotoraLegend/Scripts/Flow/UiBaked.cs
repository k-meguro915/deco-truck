using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 「見た目と配置を、シーン（プレハブ）に書き込んである」印。画面のいちばん上に付く。
    /// 付けるのは「シーンツール → 全体 → 画面のデザインを書き込む」（UiDesignBaker）。
    /// graphics にある物には、再生中に UiTheme が色や文字の大きさを付け直さない（インスペクターで直した値がそのまま出る）。
    /// ここに無い物（あとから足した部品・再生中に作る行）には、今までどおり再生中に付ける。
    /// </summary>
    public class UiBaked : MonoBehaviour
    {
        [Tooltip("見た目を書き込んである絵と文字")]
        public List<Graphic> graphics = new List<Graphic>();

        [Header("配置を書き込んであるか（オフにすると、再生時に並べ直す）")]
        public bool title;
        public bool hub;
        public bool showroom;
        [Tooltip("書き込んだショップ・カスタマイズの配置の版（ShowroomLayout.SlimVersion と違えば、並べ直す）")]
        [UnityEngine.Serialization.FormerlySerializedAs("shopVersion")]
        public int slimVersion;
        [Tooltip("ショップ・カスタマイズの並べ直しで作った部品")]
        public ShowroomLayout.Refs layout = new ShowroomLayout.Refs();

        /// <summary>c が入っている画面の印（無ければ null）。</summary>
        public static UiBaked Of(Component c) { return c != null ? c.GetComponentInParent<UiBaked>(true) : null; }

        /// <summary>この絵・文字の見た目は、書き込み済みか（ツールが、前の色に戻さないために見る）。</summary>
        public static bool Covers(Graphic g)
        {
            UiBaked b = Of(g);
            return b != null && b.graphics.Contains(g);
        }
    }
}
