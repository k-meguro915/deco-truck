using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>今夜の天気に合わせて、車庫の水たまりを出し、雨音を鳴らす（シーンに置いてあるものを出し入れするだけ）。</summary>
    public class GarageWeatherFX : MonoBehaviour
    {
        public GameObject puddles;
        public AudioSource rain;

        void Start()
        {
            MainGameManager gm = MainGameManager.Instance;
            WeatherKind w = gm != null && gm.State != null ? gm.State.weather : WeatherKind.Clear;
            if (puddles != null) puddles.SetActive(w == WeatherKind.Rain || w == WeatherKind.AfterRain);
            if (rain != null && rain.clip != null && w == WeatherKind.Rain) rain.Play();
        }
    }
}
