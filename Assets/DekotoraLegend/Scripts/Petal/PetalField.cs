using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 舞わせた花びらの枚数を数える。ゴールへ向かって進んだ 1m ごとに、そのときの速さに応じた枚数を足す（PetalRules.PerMetre）。
    /// 道のどこを走っても同じで、カーブで速さを落とさないほど多くなる。戻った分や、同じ所を走り直した分は数えない。
    /// 舞う絵は PetalStorm。
    /// </summary>
    public class PetalField : MonoBehaviour
    {
        PetalCourse course;
        TruckController truck;
        PetalStorm storm;
        int level;
        float exact, start, farthest, seconds;

        /// <summary>数えるか（走行中だけ）。</summary>
        public bool Running;
        /// <summary>舞わせた花びらの枚数。</summary>
        public int Count { get { return Mathf.FloorToInt(exact); } }
        /// <summary>今の速さで、1 秒に舞う枚数。</summary>
        public float PerSecond { get { return Running ? PetalRules.PerMetre(truck.SpeedKmh) * PetalRules.LookRate(level) * truck.SpeedKmh / 3.6f : 0f; } }
        public float TopKmh { get; private set; }
        public float AverageKmh { get { return seconds > 0f ? (farthest - start) / seconds * 3.6f : 0f; } }

        public static PetalField Create(Transform parent, PetalCourse course, TruckController truck, PetalStorm storm)
        {
            GameObject go = new GameObject("PetalField");
            go.transform.SetParent(parent, false);
            PetalField f = go.AddComponent<PetalField>();
            f.course = course;
            f.truck = truck;
            f.storm = storm;
            return f;
        }

        /// <summary>走り出すとき（トラックを出発の位置に置いてから呼ぶ）。</summary>
        public void BeginRun(int attentionLevel)
        {
            level = attentionLevel;
            exact = seconds = TopKmh = 0f;
            start = farthest = At();
        }

        float At() { return course.Path.SAtZ(truck.transform.position.z); }

        void Update()
        {
            if (truck == null || !Running) return;
            float kmh = truck.SpeedKmh, s = At();
            seconds += Time.deltaTime;
            TopKmh = Mathf.Max(TopKmh, kmh);
            if (s > farthest)
            {
                exact += (s - farthest) * PetalRules.PerMetre(kmh) * PetalRules.LookRate(level);
                farthest = s;
            }
            storm.Wake(PetalRules.Power(kmh), Time.deltaTime);
        }
    }
}
