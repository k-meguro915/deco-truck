using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 運転席の視点のときだけ、画面の下の真ん中に出す小さな帯（速度・配送先までの距離・納期までの残り）。
    /// 運転席の視点では右上のナビと下の計器を隠すので、走るのに要る数字だけをここに出す。
    /// DriveScene が毎フレーム Show で値を渡す。
    /// 組み立ては「シーンツール → 走行（町） → UI を作る」（DriveSceneBuilder.BuildCabinHud）。
    /// </summary>
    public class CabinHud : MonoBehaviour
    {
        [SerializeField] Text speedText;
        [SerializeField] NaviArrivalBar arrival;   // 距離と納期は、ナビの帯と同じ書き方にする

        int shownKmh = -1;

        public void Show(float kmh, float distanceM, float timeLeftSec)
        {
            int k = Mathf.RoundToInt(kmh);
            if (speedText != null && k != shownKmh)
            {
                shownKmh = k;
                speedText.text = "<size=40><b>" + k + "</b></size> km/h";
            }
            if (arrival != null) arrival.Show(distanceM, timeLeftSec);
        }
    }
}
