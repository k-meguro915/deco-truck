using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 宣伝走行の出発地点と、テスト用の自動運転の道筋（遊ぶ人には見せない。どこを走ってもよい）。
    /// 町のコース（CourseBuilder）の商店街への道を、高速の出口の下から始め、
    /// 商店街の北の端まで通り抜ける形に作り直す（町の道・建物はそのまま使う）。
    /// </summary>
    public static class PromoCourse
    {
        /// <summary>終点（商店街の北の端の手前）の z。</summary>
        public const float EndZ = 2972f;
        const float TownSpeed = 12.5f, ShopSpeed = 8.6f;   // 自動運転の速さ（m/s）。約 45km/h・31km/h

        /// <summary>道筋・案内・出発地点を入れ替える。NaviMap を作る前に呼ぶ。</summary>
        public static void Apply(CourseInfo course)
        {
            course.Select(0);   // 商店街（まるかわ商店）への道筋
            foreach (CourseInfo.DestCourse d in course.destinations)
                if (d.zone != null) d.zone.SetActive(false);   // 納品はしない

            Vector3 start = new Vector3(TownBuilder.XA - TownBuilder.LaneOff, 0f, TownBuilder.StartZ);
            int from = course.NearestIndex(start);
            List<Vector3> route = new List<Vector3>();
            List<float> speed = new List<float>();
            for (int i = from; i < course.route.Length; i++)
            {
                route.Add(course.route[i]);
                bool shop = InShoppingStreet(course.route[i]);
                speed.Add(Mathf.Min(shop ? ShopSpeed : TownSpeed, course.routeSpeed[i]));
            }
            // 納品場所の先へ、まっすぐ北の端まで延ばす
            Vector3 p = route[route.Count - 1];
            for (float z = p.z + 5f; z <= EndZ + 10f; z += 5f)
            {
                route.Add(new Vector3(p.x, p.y, z));
                speed.Add(ShopSpeed);
            }

            // 信号の停止線（切り落とした分だけ番号をずらす）
            List<int> stop = new List<int>();
            List<TrafficSignal> signal = new List<TrafficSignal>();
            List<int> axis = new List<int>();
            for (int i = 0; i < course.routeStopIndex.Length; i++)
            {
                if (course.routeStopIndex[i] < from) continue;
                stop.Add(course.routeStopIndex[i] - from);
                signal.Add(course.routeStopSignal[i]);
                axis.Add(course.routeStopAxis[i]);
            }

            course.route = route.ToArray();
            course.routeSpeed = speed.ToArray();
            course.routeDist = new float[route.Count];
            for (int i = 1; i < route.Count; i++)
                course.routeDist[i] = course.routeDist[i - 1] + Vector3.Distance(route[i - 1], route[i]);
            course.routeStopIndex = stop.ToArray();
            course.routeStopSignal = signal.ToArray();
            course.routeStopAxis = axis.ToArray();
            course.cues = new List<NaviCue>();   // 曲がり角の案内は出さない
            course.goalPosition = route[route.Count - 1];
            course.startPosition = start;
            course.startRotation = Quaternion.identity;   // 北向き
        }

        /// <summary>商店街の通り（アーチの手前から北の端まで）か。</summary>
        public static bool InShoppingStreet(Vector3 p)
        {
            return Mathf.Abs(p.x - TownBuilder.XB) < 12f && p.z > ShopStartZ;
        }

        /// <summary>商店街の通りの始まり（交差点の北側）。</summary>
        public const float ShopStartZ = TownBuilder.ZW + 18f;
    }
}
