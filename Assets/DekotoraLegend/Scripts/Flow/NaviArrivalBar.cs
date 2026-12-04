using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// ナビの地図の下の到着情報の帯（実際のカーナビの、画面の下の残り距離・到着の表示と同じ置き場所）。
    /// 左に配送先までの距離、右に納期までの残り（過ぎたら赤字で「納期超過」）。DriveScene が毎フレーム Show で値を渡す。
    /// 組み立てはメニュー「デコトラ・レジェンド → 走行（町）の UI を作る」（DriveSceneBuilder.AddNaviBar）。
    /// </summary>
    public class NaviArrivalBar : MonoBehaviour
    {
        [SerializeField] Text distanceText;
        [SerializeField] Text timeLabel;
        [SerializeField] Text timeText;

        public Color valueColor = new Color(0.9f, 0.96f, 1f, 1f);
        public Color labelColor = new Color(0.5f, 0.71f, 0.87f, 1f);
        public Color lateColor = new Color(1f, 0.4f, 0.33f, 1f);

        int shownDist = -1, shownSec = int.MinValue;

        /// <summary>distanceM：配送先までの距離（m）　timeLeftSec：納期までの残り（秒。マイナスは超過）</summary>
        public void Show(float distanceM, float timeLeftSec)
        {
            int dist = Mathf.RoundToInt(distanceM / 100f);   // 0.1km 刻み
            if (distanceText != null && dist != shownDist)
            {
                shownDist = dist;
                distanceText.text = (dist / 10f).ToString("F1") + "km";
            }
            int sec = Mathf.FloorToInt(timeLeftSec);
            if (sec == shownSec) return;
            bool lateBefore = shownSec < 0 && shownSec != int.MinValue;
            shownSec = sec;
            bool late = sec < 0;
            if (timeText != null)
            {
                timeText.text = FlowUI.Time(late ? -sec : sec);
                timeText.color = late ? lateColor : valueColor;
            }
            if (timeLabel != null && (late != lateBefore || timeLabel.text.Length == 0))
            {
                timeLabel.text = late ? "納期超過" : "納期まで";
                timeLabel.color = late ? lateColor : labelColor;
            }
        }
    }
}
