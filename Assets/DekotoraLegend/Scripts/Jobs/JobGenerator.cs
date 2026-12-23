using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 受けられる依頼（JobDef）を作るところ。依頼の元のデータ（JobData）は JobCatalog から読む。
    ///   ・町の依頼の一覧（Board）：データを写し、今夜の天気の条件を入れる
    ///   ・雨の夜の条件（Weathered）：依頼のエリアの今夜が雨・雪なら、報酬が上がり、荷物が崩れやすくなる
    ///   ・高速の長距離便（Highway）：選んだ IC の区間から、その場で作る
    /// 依頼の決め方（ランダムに入れ替える・日替わりにするなど）を変えるときは、ここを直す。
    /// </summary>
    public static class JobGenerator
    {
        /// <summary>
        /// CSV の長距離便（高速の届け先の依頼）を一覧に並べるか。ふだんは並べる。
        /// エディタでは、メニュー「依頼 → 確認用：長距離便を車庫に並べる」のチェックを外すと、町の依頼だけになる。
        /// </summary>
        public static bool IncludeHighway
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.EditorPrefs.GetBool(IncludeHighwayPref, true);
#else
                return true;
#endif
            }
        }
        public const string IncludeHighwayPref = "DekotoraLegend.IncludeHighway";

        /// <summary>案件選択に並べる町の依頼（雨の夜の条件を入れたもの）。人気が足りないものも含む。</summary>
        public static List<JobDef> Board(PlayerState state)
        {
            List<JobDef> list = new List<JobDef>();
            foreach (JobData d in JobCatalog.All)
            {
                if (!d.available) continue;
                if (d.IsHighway && !IncludeHighway) continue;
                // 天気は依頼のエリアの今夜の天気（エリアの週間の天気。AreaData.week）
                JobDef j = d.ToJob();
                j.weather = state.AreaWeather(j.areaId);
                list.Add(Weathered(j, j.raining));
            }
            return list;
        }

        /// <summary>人気が足りなくて、まだ受けられない依頼か。</summary>
        public static bool IsLocked(JobDef j, PlayerState state)
        {
            return LockOf(j, state).locked;
        }

        /// <summary>受けられない依頼の、わけと解放までの進み具合。</summary>
        public struct Lock
        {
            public bool locked;
            /// <summary>一覧の1行に出す短い文（例「静岡IC 発：信頼 90 で解放」）。</summary>
            public string brief;
            /// <summary>詳細に出す文（足りないものを全部、いまの値つきで）。</summary>
            public string detail;
            /// <summary>解放までの進み具合（0〜1。足りないもののうち一番遠いもの）。</summary>
            public float progress;
            // ---- 一覧の行・段の見出しに出す条件（足りないもののうち一番遠いもの）----
            /// <summary>信頼の条件か・評判の条件か（どちらも false なら人気）。</summary>
            public bool needIsTrust, needIsFame;
            /// <summary>必要な値と、いまの値。need が 0 なら、数字の条件ではない（解放表に無い IC）。</summary>
            public int need, now;
            /// <summary>足りないものが、ほかにもあるか。</summary>
            public bool more;
            /// <summary>「人気 40」「信頼 60」「評判 10」。</summary>
            public string NeedText { get { return (needIsTrust ? "信頼 " : needIsFame ? "評判 " : "人気 ") + need; } }
        }

        /// <summary>
        /// 依頼を受けられるか調べる：依頼の必要な信頼・人気と、長距離便は出発IC の解放（出発ICの解放表の信頼・人気）。
        /// 信頼は全エリアの合計（よそのエリアで積んだ信頼でも水準の高い依頼を受けられる）、
        /// 人気はその依頼のエリアでの人気（見た目＋そのエリアでの評判）で比べる。
        /// </summary>
        public static Lock LockOf(JobDef j, PlayerState s)
        {
            Lock l = new Lock { progress = 1f };
            List<string> need = new List<string>();
            string prefix = "";
            int trustNeed = j.requiredTrust, popNeed = j.requiredPopularity;
            if (j.highway)
            {
                string origin = HighwayJobs.OriginLabel(j);
                OriginIcTable t = OriginIcTable.Load();
                OriginIcTable.Entry e = t != null && origin != null ? t.Find(origin) : null;
                if (e == null)
                {
                    l.locked = true;
                    l.progress = 0f;
                    l.brief = (origin ?? "出発IC") + " 発の便はまだ受けられない";
                    l.detail = (origin ?? "出発IC") + " は出発ICの解放表に無い";
                    return l;
                }
                prefix = origin + " 発：";
                trustNeed = Mathf.Max(trustNeed, e.requiredTrust);
                popNeed = Mathf.Max(popNeed, e.requiredPopularity);
            }
            if (s.trust < trustNeed)
            {
                need.Add("信頼 " + trustNeed + "（いま " + s.trust + "）");
                l.progress = Mathf.Min(l.progress, (float)s.trust / Mathf.Max(1, trustNeed));
                l.needIsTrust = true;
                l.need = trustNeed;
                l.now = s.trust;
            }
            int pop = s.AreaPopularity(j.areaId);
            if (pop < popNeed)
            {
                need.Add(AreaCatalog.Name(j.areaId) + "の人気 " + popNeed + "（いま " + pop + "）");
                float p = (float)pop / Mathf.Max(1, popNeed);
                if (l.need == 0 || p < l.progress)
                {
                    l.needIsTrust = false;
                    l.need = popNeed;
                    l.now = pop;
                }
                l.progress = Mathf.Min(l.progress, p);
            }
            int fame = s.AreaFame(j.areaId);
            if (fame < j.requiredFame)
            {
                need.Add(AreaCatalog.Name(j.areaId) + "での評判 " + j.requiredFame + "（いま " + fame + "。依頼をこなすと増える）");
                float p = (float)fame / Mathf.Max(1, j.requiredFame);
                if (l.need == 0 || p < l.progress)
                {
                    l.needIsTrust = false;
                    l.needIsFame = true;
                    l.need = j.requiredFame;
                    l.now = fame;
                }
                l.progress = Mathf.Min(l.progress, p);
            }
            l.locked = need.Count > 0;
            l.more = need.Count > 1;
            if (!l.locked) return l;
            l.progress = Mathf.Clamp01(l.progress);
            string first = need[0].Substring(0, need[0].IndexOf('（'));
            l.brief = prefix + first + (need.Count > 1 ? " ほか" : "") + " で解放";
            l.detail = (prefix.Length > 0 ? prefix.Replace("：", "の便は ") : "") + string.Join("・", need) + " で受けられる";
            return l;
        }

        /// <summary>動作確認用：一覧の最初の依頼（Garage を通らずに Drive_Town から再生したとき）。</summary>
        public static JobDef First(PlayerState state)
        {
            return Board(state).Find(j => j.kind == JobKind.Delivery);
        }

        /// <summary>動作確認用：宣伝走行の依頼（Garage を通らずに Drive_Promo から再生したとき）。アセットが無ければ標準の依頼。</summary>
        public static JobDef FirstPromo(PlayerState state)
        {
            JobDef j = Board(state).Find(x => x.kind == JobKind.Promo);
            return j ?? JobDefaults.Create().Find(x => x.kind == JobKind.Promo).ToJob();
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
        static readonly string[] HighwayCargo = { "clothes", "frozen_food", "appliances", "auto_parts", "drinks", "sundries", "local_sweets" };

        /// <summary>選んだ区間（出発と到着の出入口）の長距離便を作る。報酬と納期は距離から決まる。</summary>
        public static JobDef Highway(HighwayRoute r, string routeResource, int from, int to)
        {
            HighwayRoute.Joint a = r.Joints[from], b = r.Joints[to];
            float dir = b.s >= a.s ? 1f : -1f;
            float km = r.RealKmBetween(a.InS(dir), b.OutS(dir));
            int ci = Mathf.Abs((a.name + b.name).GetHashCode()) % HighwayCargo.Length;
            int reward = Mathf.RoundToInt((25000f + km * 420f) / 1000f) * 1000;
            JobDef j = new JobDef
            {
                id = "Highway_" + from + "_" + to,
                name = a.Place + "→" + b.Place + " 長距離便",
                description = r.Name + "を " + a.Label + " から " + b.Label + " まで走る長距離便。実在の道のり・IC・トンネルを夜通し走る。",
                reward = reward,
                cargoKg = 2500f + (ci * 700f) % 3500f,
                timeLimitSec = Mathf.Round(HighwayDriveSec(r, a.InS(dir), b.OutS(dir)) * 1.22f + 50f),
                penalty = reward / 2,
                requiredPopularity = 0,
                areaId = AreaCatalog.HomeId,
                highway = true,
                highwayRoute = routeResource,
                fromJoint = from,
                toJoint = to,
                destLabel = b.Label,
                destPlace = b.Place + "物流センター",
                realKm = km
            };
            CargoData c = CargoCatalog.Get(HighwayCargo[ci]);
            if (c != null) c.Fill(j);
            else j.cargoName = "荷物";
            return j;
        }

        /// <summary>区間を走るのにかかる目安の秒数（首都高は 60km/h、東名・名神は約 77km/h。ランプの分も足す）。</summary>
        public static float HighwayDriveSec(HighwayRoute r, float s0, float s1)
        {
            float lo = Mathf.Min(s0, s1), hi = Mathf.Max(s0, s1);
            float sh = Mathf.Max(0f, Mathf.Min(hi, r.ShutoEnd) - Mathf.Max(lo, 0f));
            float rest = (hi - lo) - sh;
            return sh / 14.5f + rest / 21.5f + 700f / 18f;
        }
    }
}
