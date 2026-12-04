using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 受けられる依頼（JobDef）を作るところ。依頼の元のデータ（JobData）は JobCatalog から読む。
    ///   ・町の依頼の一覧（Board）：データを写し、今夜の天気の条件を入れる
    ///   ・雨の夜の条件（Weathered）：報酬が上がり、荷物が崩れやすくなる
    ///   ・高速の長距離便（Highway）：選んだ IC の区間から、その場で作る
    /// 依頼の決め方（ランダムに入れ替える・日替わりにするなど）を変えるときは、ここを直す。
    /// </summary>
    public static class JobGenerator
    {
        /// <summary>案件選択に並べる町の依頼（雨の夜の条件を入れたもの）。人気が足りないものも含む。</summary>
        public static List<JobDef> Board(PlayerState state)
        {
            List<JobDef> list = new List<JobDef>();
            foreach (JobData d in JobCatalog.All)
            {
                if (!d.available) continue;
                list.Add(Weathered(d.ToJob(), state.raining));
            }
            return list;
        }

        /// <summary>人気が足りなくて、まだ受けられない依頼か。</summary>
        public static bool IsLocked(JobDef j, PlayerState state)
        {
            return state.Popularity < j.requiredPopularity;
        }

        /// <summary>動作確認用：一覧の最初の依頼（Garage を通らずに Drive_Town から再生したとき）。</summary>
        public static JobDef First(PlayerState state)
        {
            List<JobDef> board = Board(state);
            return board.Count > 0 ? board[0] : null;
        }

        /// <summary>雨の夜の条件を入れた依頼（報酬が上がり、荷物が崩れやすい）。晴れなら元の依頼をそのまま返す。</summary>
        public static JobDef Weathered(JobDef j, bool raining)
        {
            if (!raining || j == null) return j;
            JobDef w = j.Clone();
            w.reward = Mathf.RoundToInt(j.reward * Tuning.RainRewardRate / 1000f) * 1000;
            w.fragility = j.fragility * Tuning.RainFragility;
            return w;
        }

        // =====================================================================
        // 高速の長距離便（実在の高速道路。今は SampleScene だけ）
        // =====================================================================
        static readonly string[] HighwayCargo = { "精密機械", "冷凍食品", "家電製品", "自動車部品", "飲料", "雑貨", "地方の銘菓" };

        /// <summary>選んだ区間（出発と到着の出入口）の長距離便を作る。報酬と納期は距離から決まる。</summary>
        public static JobDef Highway(HighwayRoute r, string routeResource, int from, int to)
        {
            HighwayRoute.Joint a = r.Joints[from], b = r.Joints[to];
            float dir = b.s >= a.s ? 1f : -1f;
            float km = r.RealKmBetween(a.InS(dir), b.OutS(dir));
            int ci = Mathf.Abs((a.name + b.name).GetHashCode()) % HighwayCargo.Length;
            int reward = Mathf.RoundToInt((25000f + km * 420f) / 1000f) * 1000;
            return new JobDef
            {
                id = "Highway_" + from + "_" + to,
                name = a.Place + "→" + b.Place + " 長距離便",
                cargoName = HighwayCargo[ci],
                description = r.Name + "を " + a.Label + " から " + b.Label + " まで走る長距離便。実在の道のり・IC・トンネルを夜通し走る。",
                reward = reward,
                cargoKg = 2500f + (ci * 700f) % 3500f,
                fragility = 0.7f + (ci % 3) * 0.35f,
                timeLimitSec = Mathf.Round(HighwayDriveSec(r, a.InS(dir), b.OutS(dir)) * 1.22f + 50f),
                penalty = reward / 2,
                requiredPopularity = 0,
                highway = true,
                highwayRoute = routeResource,
                fromJoint = from,
                toJoint = to,
                destLabel = b.Label,
                destPlace = b.Place + "物流センター",
                realKm = km
            };
        }

        /// <summary>区間を走るのにかかる目安の秒数（首都高は 60km/h、東名・名神は約 77km/h。ランプの分も足す）。</summary>
        static float HighwayDriveSec(HighwayRoute r, float s0, float s1)
        {
            float lo = Mathf.Min(s0, s1), hi = Mathf.Max(s0, s1);
            float sh = Mathf.Max(0f, Mathf.Min(hi, r.ShutoEnd) - Mathf.Max(lo, 0f));
            float rest = (hi - lo) - sh;
            return sh / 14.5f + rest / 21.5f + 700f / 18f;
        }
    }
}
