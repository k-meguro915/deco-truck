using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 天気の絵（晴れ・雨・雨上がり・霧・雪の5枚から1枚だけ出す）。依頼一覧の天気予報（地図・週間予報）で使う。
    /// 絵は GarageSceneBuilder.WeatherIcons で四角を組んで作る。
    /// </summary>
    public class WeatherIconView : MonoBehaviour
    {
        [Tooltip("WeatherKind の順（晴れ・雨・雨上がり・霧・雪）")]
        public GameObject[] icons = new GameObject[5];

        public void Set(WeatherKind k)
        {
            if (icons == null) return;
            for (int i = 0; i < icons.Length; i++)
                if (icons[i] != null) icons[i].SetActive(i == (int)k);
        }
    }
}
