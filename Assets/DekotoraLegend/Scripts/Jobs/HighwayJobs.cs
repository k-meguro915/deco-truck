using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 長距離便（高速の届け先の依頼）の計算とチェック。CSV の取り込み・一括作成・ゲーム中の依頼づくりで同じものを使う。
    ///   ・IC は番号ではなく表示名（例：名古屋IC）で探す（路線データを作り直しても番号のずれに負けない）
    ///   ・報酬・納期は距離から決める（JobGenerator.Highway と同じ式。町の届け先が付いていればその道のりも足す）
    /// </summary>
    public static class HighwayJobs
    {
        public const string DefaultRoute = "Highways/tomei_meishin";

        /// <summary>路線の IC を表示名（または元の名前）で探す。見つからなければ -1。</summary>
        public static int FindIc(HighwayRoute r, string ic)
        {
            if (r == null || string.IsNullOrEmpty(ic)) return -1;
            for (int i = 0; i < r.Joints.Count; i++)
                if (r.Joints[i].Label == ic) return i;
            for (int i = 0; i < r.Joints.Count; i++)
                if (r.Joints[i].name == ic) return i;
            return -1;
        }

        /// <summary>この区間を走れないわけ（走れるなら null）。IC 選びの画面と同じ決まり。</summary>
        public static string Problem(HighwayRoute r, int from, int to)
        {
            if (r == null) return "路線データが無い";
            if (from < 0 || to < 0) return "IC が路線に無い";
            if (from == to) return "出発と到着が同じ IC";
            HighwayRoute.Joint a = r.Joints[from], b = r.Joints[to];
            float dir = b.s >= a.s ? 1f : -1f;
            string way = dir > 0f ? "下り（西）" : "上り（都心）";
            if (!a.CanEnter(dir)) return a.Label + " には" + way + "方面の入口が無い";
            if (!b.CanExit(dir)) return b.Label + " には" + way + "方面の出口が無い";
            if ((b.OutS(dir) - a.InS(dir)) * dir < 500f || r.RealKmBetween(a.InS(dir), b.OutS(dir)) < 1.5f)
                return "出発と到着が近すぎる（1.5km 以上はなす）";
            return null;
        }

        /// <summary>高速の部分の実際の距離（km）。</summary>
        public static float Km(HighwayRoute r, int from, int to)
        {
            HighwayRoute.Joint a = r.Joints[from], b = r.Joints[to];
            float dir = b.s >= a.s ? 1f : -1f;
            return r.RealKmBetween(a.InS(dir), b.OutS(dir));
        }

        /// <summary>降りた後の町の届け先（無ければ null）。</summary>
        public static DestinationData Town(DestinationData d)
        {
            if (d == null || string.IsNullOrEmpty(d.townDestinationId)) return null;
            DestinationData t = DestinationCatalog.Get(d.townDestinationId);
            return t != null && !t.IsHighway ? t : null;
        }

        /// <summary>距離から決めた報酬（町の道のりも含める）。</summary>
        public static int AutoReward(float km)
        {
            return Mathf.RoundToInt((25000f + km * 420f) / 1000f) * 1000;
        }

        /// <summary>距離から決めた納期（秒）。町の届け先が付いていれば、その道のりの分を足す。</summary>
        public static float AutoTime(HighwayRoute r, int from, int to, DestinationData town)
        {
            HighwayRoute.Joint a = r.Joints[from], b = r.Joints[to];
            float dir = b.s >= a.s ? 1f : -1f;
            float sec = JobGenerator.HighwayDriveSec(r, a.InS(dir), b.OutS(dir)) * 1.22f + 50f;
            if (town != null) sec += town.approxKm * 1000f / 11f;
            return Mathf.Round(sec);
        }

        /// <summary>長距離便の出発IC の表示名（長距離便でなければ null）。</summary>
        public static string OriginLabel(JobDef j)
        {
            return JointLabel(j, j != null ? j.fromJoint : -1);
        }

        /// <summary>長距離便の到着IC の表示名（長距離便でなければ null）。</summary>
        public static string ExitLabel(JobDef j)
        {
            return JointLabel(j, j != null ? j.toJoint : -1);
        }

        static string JointLabel(JobDef j, int index)
        {
            if (j == null || !j.highway || string.IsNullOrEmpty(j.highwayRoute)) return null;
            HighwayRoute r = HighwayRoute.Load(j.highwayRoute);
            return r != null && index >= 0 && index < r.Joints.Count ? r.Joints[index].Label : null;
        }

        /// <summary>経路の1行（例「東京IC → 名古屋IC」）。長距離便でなければ null。</summary>
        public static string RouteLine(JobDef j)
        {
            string a = OriginLabel(j), b = ExitLabel(j);
            return a != null && b != null ? a + " → " + b : null;
        }

        /// <summary>長距離便の高速料金（大型車・ETC。円）。長距離便でないか、区間が読めなければ 0。</summary>
        public static int Toll(JobDef j)
        {
            if (j == null || !j.highway) return 0;
            HighwayRoute r = HighwayRoute.Load(j.highwayRoute);
            if (Problem(r, j.fromJoint, j.toJoint) != null) return 0;
            return RealHighwayBuilder.TollYen(r, j.fromJoint, j.toJoint);
        }

        /// <summary>
        /// 依頼に長距離便の中身（路線・IC の番号・届け先の表示・距離）を入れる。走れない区間なら false（依頼はそのまま）。
        /// </summary>
        public static bool Fill(JobDef j, DestinationData d, string originIc)
        {
            if (j == null || d == null || !d.IsHighway) return false;
            HighwayRoute r = HighwayRoute.Load(d.highwayRoute);
            int from = FindIc(r, originIc), to = FindIc(r, d.exitIc);
            if (Problem(r, from, to) != null) return false;
            DestinationData town = Town(d);
            j.highway = true;
            j.highwayRoute = d.highwayRoute;
            j.fromJoint = from;
            j.toJoint = to;
            j.destLabel = r.Joints[to].Label;
            j.destPlace = town != null ? town.placeName : (d.centerName.Length > 0 ? d.centerName : r.Joints[to].Place + "物流センター");
            j.realKm = Km(r, from, to) + (town != null ? town.approxKm : 0f);
            return true;
        }
    }
}
