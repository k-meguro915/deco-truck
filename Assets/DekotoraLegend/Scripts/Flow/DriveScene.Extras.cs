using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 走行シーンの追加分（企画資料 第2版）。SampleScene の GameManager に入れたものを、本番の流れにも入れる。
    ///   ・LaneEtiquette：合図と車間で一般車が譲る・割り込み・サンキューハザード・出口の先読み・難所 JCT の案内
    ///   ・走行ダイジェスト：見せ場（追い抜き・譲ってもらった合流・サンキューハザード・JCT）に印を付け、
    ///     納品後にリプレイの仕組みで 3 カット（車内／追走／空撮）だけをつないで見せる
    ///   ・ショーケース：RunDigest の回転台で愛車を見せる（前・後・左・右・撮影・走行で残った傷）
    ///   ・PA の顔なじみとの会話、鮮魚の鮮度、届け先での出会い（RoadsideTalk）、カセット（EngineAudio）
    ///   ・走行イベント（企画資料 走行イベント案②）：ラーメンが逃げる！・新人、そっちは逆だ！（DriveEvents・無線は RadioChatter）
    /// 結果の画面のボタン（走行ダイジェスト・ショーケース）は「シーンツール → 走行（町） → UI を作る」で足す。
    /// </summary>
    public partial class DriveScene
    {
        LaneEtiquette manners;
        RunDigest showcase;
        RadioChatter radio;
        DriveEvents events;     // 走行イベント（ラーメンが逃げる！・新人、そっちは逆だ！）
        ServiceZone talkedZone;

        struct Moment { public float t; public string kind, label; }
        readonly List<Moment> moments = new List<Moment>();

        struct DigestCut { public float from, to; public int view; public string title; }
        readonly List<DigestCut> digestCuts = new List<DigestCut>();
        bool digesting;
        int digestIndex;
        bool showcaseOpen;

        void SetupExtras()
        {
            manners = truck.gameObject.AddComponent<LaneEtiquette>();
            manners.truck = truck;
            manners.signals = signals;
            manners.Course = () => course;
            manners.NaviIndex = () => navi != null ? navi.CurrentIndex : 0;
            manners.Running = () => phase == Phase.Driving && !photo.Active && watching == null;
            manners.Toast = ShowToast;
            manners.Moment = Mark;

            showcase = gameObject.AddComponent<RunDigest>();
            showcase.truck = truck;
            showcase.chase = cam;
            showcase.Traffic = () => course != null ? course.traffic : null;
            truck.Incident += showcase.OnIncident;

            // 無線と走行イベント（企画資料 走行イベント案②）
            radio = RadioChatter.Attach(gameObject, truck);
            radio.Hidden = () => photo.Active || phase != Phase.Driving;
            events = gameObject.AddComponent<DriveEvents>();
            events.truck = truck;
            events.radio = radio;
            events.Running = () => phase == Phase.Driving && !photo.Active && watching == null;
            events.Highway = () => hw;
            events.Remaining = () => remainingDistance;
            events.InService = () => ServiceZone.Current != null;
            events.Toast = ShowToast;
            events.Moment = Mark;
            events.Hidden = () => photo.Active || phase != Phase.Driving;
            // 揺れゲージはデジタコの下の液晶（RamenLine）に出す。無い前の版の画面だけ、OnGUI で描く
            RamenLine ramenLine = digitaco != null ? digitaco.GetComponentInChildren<RamenLine>(true) : null;
            if (ramenLine != null)
            {
                ramenLine.events = events;
                events.drawGui = false;
            }
        }

        void ExtrasOnStart()
        {
            manners.ResetRun();
            moments.Clear();
            showcase.BeginRun();
            talkedZone = null;
            radio.Clear();
            events.BeginRun(state, job);
        }

        /// <summary>精算に、運転マナー・鮮度・届け先での出会いを足す。</summary>
        void ExtrasOnFinish()
        {
            showcase.EndRun();
            if (result != null) JobSettlement.AddExtras(result, state, job, elapsed, job.timeLimitSec, truck.CargoIntegrity, manners);
            if (result != null) events.AddResultLines(result);   // 出前ラーメン・新人の道案内
            radio.Clear();
        }

        void Mark(string kind, string label)
        {
            if (recorder == null || !recorder.Recording || recorder.Data == null) return;
            moments.Add(new Moment { t = Time.time - recorder.Data.clockStart, kind = kind, label = label });
        }

        /// <summary>銀河丸などを追い抜いたとき（呼ぶ側があれば）。</summary>
        public void MarkOvertake(string label) { Mark("追い抜き", label); }

        // ---- PA の顔なじみ ----
        void TalkAtRest(ServiceZone z)
        {
            if (talkedZone == z) return;
            talkedZone = z;
            List<string> lines = new List<string>();
            bool fan;
            RoadsideTalk.PaTalk((who, line) => lines.Add(who + "：" + line), state.Looks, out fan);
            if (fan)
            {
                state.AddFame(job != null ? job.areaId : "", 1);
                lines.Add("（愛車を撮ってもらった：評判 +1）");
            }
            ShowToast(string.Join("\n", lines.ToArray()));
            toastUntil = Time.time + 7f;
        }

        string FreshnessText()
        {
            if (!RoadsideTalk.IsFresh(job)) return "";
            float f = RoadsideTalk.Freshness(elapsed, job.timeLimitSec);
            return f < 70f ? "　<color=#ff6655>鮮度 " + f.ToString("F0") + "%</color>" : "　鮮度 " + f.ToString("F0") + "%";
        }

        // =====================================================================
        // 走行ダイジェスト（リプレイの仕組みで、見せ場だけをつなぐ）
        // =====================================================================
        /// <summary>結果の画面の「走行ダイジェスト」。</summary>
        public void StartDigest()
        {
            if (phase != Phase.Result || recorder == null || recorder.Data == null || !recorder.Data.Playable) return;
            BuildDigest(recorder.Data.Duration);
            if (digestCuts.Count == 0) return;
            BeginReplay(recorder.Data);
            digesting = true;
            digestIndex = 0;
            StartDigestCut();
        }

        void BuildDigest(float end)
        {
            digestCuts.Clear();
            // カット1：車内（夜道・無線・電飾）。走りの中ほど
            float t1 = end * 0.35f;
            digestCuts.Add(new DigestCut { from = Mathf.Max(0f, t1 - 3f), to = Mathf.Min(end, t1 + 4f), view = 1, title = "カット1　車内（夜道・電飾）" });
            // カット2：追い抜き・譲ってもらった合流・サンキューハザード（無ければ後半）
            Moment m2;
            float t2 = Find(new[] { "追い抜き", "合流", "サンキュー" }, out m2) ? m2.t : end * 0.6f;
            digestCuts.Add(new DigestCut { from = Mathf.Max(0f, t2 - 4f), to = Mathf.Min(end, t2 + 3f), view = 0,
                title = "カット2　" + (m2.label ?? "走りっぷり") + "（車体・電飾・光跡）" });
            // カット3：JCT（無ければ着く前）。空撮
            Moment m3;
            float t3 = Find(new[] { "JCT" }, out m3) ? m3.t : end * 0.88f;
            digestCuts.Add(new DigestCut { from = Mathf.Max(0f, t3 - 4f), to = Mathf.Min(end, t3 + 3f), view = AerialView(),
                title = "カット3　" + (m3.label ?? "届け先へ") + "（車線と進路）" });
        }

        bool Find(string[] kinds, out Moment found)
        {
            foreach (string k in kinds)
                foreach (Moment m in moments)
                    if (m.kind == k) { found = m; return true; }
            found = default(Moment);
            return false;
        }

        static int AerialView()
        {
            for (int i = 0; i < ReplayShots.Length; i++) if (ReplayShots[i] == ReplayCamera.Shot.Aerial) return i;
            return 0;
        }

        void StartDigestCut()
        {
            DigestCut c = digestCuts[digestIndex];
            replay.Seek(c.from);
            replay.Playing = true;
            SetReplayView(c.view);
        }

        /// <summary>リプレイの毎フレーム（UpdateReplay から）。カットの終わりで次へ、最後で結果の画面へ戻る。</summary>
        void DigestTick()
        {
            if (!digesting || replay == null) return;
            DigestCut c = digestCuts[digestIndex];
            if (replay.Time < c.to - 0.02f && replay.Time < replay.Duration - 0.05f) return;
            digestIndex++;
            if (digestIndex >= digestCuts.Count) { EndReplay(); return; }
            StartDigestCut();
        }

        string DigestTitle()
        {
            return digesting && digestIndex < digestCuts.Count
                ? "ダイジェスト " + (digestIndex + 1) + "/" + digestCuts.Count : null;
        }

        /// <summary>ダイジェスト中のカットの説明（下の帯の右側に出す。視点の欄は狭いので分ける）。</summary>
        string DigestCaption()
        {
            if (!digesting || digestIndex >= digestCuts.Count) return null;
            string t = digestCuts[digestIndex].title;
            int i = t.IndexOf('　');
            return i >= 0 ? t.Substring(i + 1) : t;
        }

        // =====================================================================
        // ショーケース
        // =====================================================================
        /// <summary>結果の画面の「ショーケース」。</summary>
        public void StartShowcase()
        {
            if (phase != Phase.Result || showcase.Busy) return;
            SetActive(resultPanel, false);
            Deselect();
            showcase.Showcase();
            showcaseOpen = true;
        }

        void LateUpdate()
        {
            // ショーケースを閉じたら、結果の画面に戻す
            if (showcaseOpen && !showcase.Busy)
            {
                showcaseOpen = false;
                if (phase == Phase.Result)
                {
                    SetActive(resultPanel, true);
                    Select(resultBackButton);
                }
            }
        }
    }
}
