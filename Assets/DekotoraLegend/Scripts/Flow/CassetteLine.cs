using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// デジタコの下の、カセット（BGM）の1行：「♪ 02 高速ブルース　RND」。
    /// 今かけている曲は EngineAudio（NowNumber・NowTitle・NowShuffle）を見て、変わったときだけ書き直す。
    /// デジタコの子なので、デジタコと一緒に出たり隠れたりする。曲が1つも無いときは出さない。
    /// 組み立ては「シーンツール → 走行（町） → UI を作る」（DriveSceneBuilder.BuildCassetteLine）。
    /// </summary>
    public class CassetteLine : MonoBehaviour
    {
        [Tooltip("曲の番号と曲名")]
        public Text titleText;
        [Tooltip("選び方の印（RND：ランダム、RPT：くり返し、OFF：止めている）")]
        public Text modeText;
        [Tooltip("中身（曲が無いときはこれごと隠す）")]
        public GameObject body;

        int shown = -1;

        void OnEnable() { shown = -1; }

        void Update()
        {
            if (shown == EngineAudio.NowVersion) return;
            shown = EngineAudio.NowVersion;
            if (body != null) body.SetActive(EngineAudio.HasTapes);
            bool off = EngineAudio.NowNumber <= 0;
            if (titleText != null)
                titleText.text = off ? "停止中" : EngineAudio.NowNumber.ToString("00") + " " + EngineAudio.NowTitle;
            if (modeText != null) modeText.text = off ? "OFF" : EngineAudio.NowShuffle ? "RND" : "RPT";
        }
    }
}
