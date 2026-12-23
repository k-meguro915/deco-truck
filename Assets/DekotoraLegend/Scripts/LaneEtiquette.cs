using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 合図と車間で一般車が譲る・割り込みを見張る・サンキューハザード・分岐の先読み（企画資料 7・8 枚目）。
    ///
    /// ・ウインカーを出すと、出した側の隣の車線で後ろ〜横にいる一般車が「譲るか」を決める。
    ///   早く合図するほど（1〜3 秒）、車間に余裕があるほど、速度差が小さいほど譲りやすい。急に寄ると譲らない。
    ///   譲る車は速度を落として、トラックが入れる車間を空ける。
    /// ・トラックが隣の車線の車の前へ入ったとき：譲ってもらった → 6 秒のあいだハザードでお礼ができる（評判 +1）。
    ///   合図なし、または譲ってもらえないのに近すぎる → 割り込み（信頼 -1）。
    /// ・出口の分岐：300m・150m 手前で車線の案内。分岐の直前（60m 以内）に車線を移ると危険（信頼 -1）。
    /// 便ごとの成績は TrustDelta・FameDelta・Summary で納品の結果に足す。
    /// </summary>
    public class LaneEtiquette : MonoBehaviour
    {
        public TruckController truck;
        public TruckSignals signals;
        public System.Func<CourseInfo> Course;
        public System.Func<int> NaviIndex;
        public System.Func<bool> Running;
        public System.Action<string> Toast;
        /// <summary>見せ場の印（RunDigest.Mark）：kind・説明。</summary>
        public System.Action<string, string> Moment;

        /// <summary>譲る確率に足す分（注目度。Attention.yieldBonus）。</summary>
        public float YieldBonus;

        // 便ごとの成績
        public int Yielded { get; private set; }
        public int Thanked { get; private set; }
        public int CutIns { get; private set; }
        public int LateChanges { get; private set; }
        public int TrustDelta { get { return -(CutIns + LateChanges); } }
        public int FameDelta { get { return Thanked; } }

        const float LaneMin = 2.2f, LaneMax = 5.9f, SameLane = 1.7f;

        class CarState
        {
            public bool decided, yields, adjacent;
            public int side;            // -1 左・+1 右（トラックから見て）
            public float lastSeen;
            public bool toldYield;
        }

        readonly Dictionary<TrafficCar, CarState> cars = new Dictionary<TrafficCar, CarState>();
        Blinker lastMode = Blinker.Off;
        float blinkOnAt = -100f;
        float lastLeftAt = -100f, lastRightAt = -100f;
        float thankUntil = -1f;
        bool hazardWasOn;
        float nextScan;
        // 分岐の案内
        int cueAnnounced300 = -1, cueAnnounced150 = -1, cueLateJudged = -1, jctAnnounced = -1;
        float offsetAtWindow = float.NaN;

        public void ResetRun()
        {
            Yielded = Thanked = CutIns = LateChanges = 0;
            cars.Clear();
            thankUntil = -1f;
            cueAnnounced300 = cueAnnounced150 = cueLateJudged = jctAnnounced = -1;
            lastIdx = -1;
            offsetAtWindow = float.NaN;
        }

        /// <summary>結果画面の 1 行（何もなければ空）。</summary>
        public string Summary()
        {
            if (Yielded + Thanked + CutIns + LateChanges == 0) return "";
            string s = "運転マナー　譲ってもらった " + Yielded + " 回・サンキューハザード " + Thanked + " 回";
            if (CutIns > 0) s += "・<color=#ff6655>割り込み " + CutIns + " 回</color>";
            if (LateChanges > 0) s += "・<color=#ff6655>分岐直前の車線変更 " + LateChanges + " 回</color>";
            return s;
        }

        void Say(string m)
        {
            if (Toast != null) Toast(m);
            Debug.Log("[マナー] " + m);
        }

        void Mark(string kind, string label) { if (Moment != null) Moment(kind, label); }
        int lastIdx = -1;

        int BlinkSide(Blinker b) { return b == Blinker.Left ? -1 : (b == Blinker.Right ? 1 : 0); }

        void Update()
        {
            if (truck == null || signals == null) return;
            bool run = Running == null || Running();
            Blinker mode = signals.Mode;
            if (mode != lastMode)
            {
                if (mode == Blinker.Left || mode == Blinker.Right) blinkOnAt = Time.time;
                lastMode = mode;
            }
            if (mode == Blinker.Left) lastLeftAt = Time.time;
            if (mode == Blinker.Right) lastRightAt = Time.time;

            // サンキューハザード
            bool hazard = mode == Blinker.Hazard;
            if (run && hazard && !hazardWasOn && Time.time < thankUntil)
            {
                Thanked++;
                thankUntil = -1f;
                Mark("サンキュー", "サンキューハザード");
                Say("サンキューハザード！ 後ろの車がパッシングで返した（評判 +1）");
            }
            hazardWasOn = hazard;

            if (!run) return;
            if (Time.time >= nextScan)
            {
                nextScan = Time.time + 0.1f;
                ScanCars(mode);
            }
            CheckBranch();
        }

        void ScanCars(Blinker mode)
        {
            CourseInfo course = Course != null ? Course() : null;
            if (course == null) return;
            Transform tt = truck.transform;
            float truckSpeed = Mathf.Max(0f, truck.ForwardSpeed);
            int signalSide = BlinkSide(mode);
            float held = Time.time - blinkOnAt;
            foreach (TrafficCar car in course.traffic)
            {
                if (car == null || !car.running || !car.gameObject.activeInHierarchy) continue;
                Vector3 rel = tt.InverseTransformPoint(car.transform.position);
                if (rel.z < -45f || rel.z > 12f || Mathf.Abs(rel.x) > 8f || Mathf.Abs(rel.y) > 4f)
                {
                    cars.Remove(car);
                    continue;
                }
                // 向きが逆の車（対向車）は見ない
                if (Vector3.Dot(car.transform.forward, tt.forward) < 0.5f) continue;
                CarState st;
                if (!cars.TryGetValue(car, out st))
                {
                    st = new CarState();
                    cars[car] = st;
                }
                st.lastSeen = Time.time;
                float ax = Mathf.Abs(rel.x);
                int side = rel.x < 0f ? -1 : 1;
                bool adjacentNow = ax > LaneMin && ax < LaneMax;

                // 譲るかどうかを決める（合図をした側の隣の車線で、後ろ〜横にいる車）
                if (adjacentNow && side == signalSide && rel.z < 4f && rel.z > -38f && !st.decided && held > 0.25f)
                {
                    bool late = held < 1.0f && LateralDrift(side);
                    if (held >= 1.0f || late)
                    {
                        float p = 0.25f + 0.45f * Mathf.Clamp01((held - 1f) / 2f);
                        if (rel.z < -12f) p += 0.2f;
                        else if (rel.z > -6f) p -= 0.3f;
                        float dv = car.Speed - truckSpeed;
                        if (dv > 5f) p -= 0.2f;
                        else if (Mathf.Abs(dv) < 3f) p += 0.1f;
                        p += YieldBonus;
                        if (late) p *= 0.3f;
                        st.decided = true;
                        // 譲るかは車（運転手の性格）が決める。譲らない我の強い車は、速さを上げて車間を詰めることもある
                        st.yields = car.DecideYield(Mathf.Clamp(p, 0.05f, 0.95f));
                        if (!st.yields) car.Assert();
                        st.side = side;
                    }
                }
                // 合図をやめたら、決め直せるようにする（譲る車はしばらく待ってくれる）
                if (st.decided && signalSide != st.side && Time.time - (st.side < 0 ? lastLeftAt : lastRightAt) > 4f && adjacentNow)
                    st.decided = st.yields = false;

                if (st.decided && st.yields && adjacentNow && rel.z < 6f)
                {
                    car.YieldTo(truckSpeed, st.side);
                    if (!st.toldYield && rel.z < 0f)
                    {
                        st.toldYield = true;
                        Say("後ろの車が車間を空けてくれた。今のうちに入ろう");
                    }
                }

                // トラックが、隣の車線にいた車の前へ入った
                if (st.adjacent && ax < SameLane && rel.z < -3f && rel.z > -28f)
                {
                    int merged = side;
                    float signaledAgo = Time.time - (st.side != 0 ? (st.side < 0 ? lastLeftAt : lastRightAt) : Mathf.Max(lastLeftAt, lastRightAt));
                    if (st.decided && st.yields)
                    {
                        Yielded++;
                        thankUntil = Time.time + 6f;
                        Mark("合流", "譲ってもらって合流");
                        Say("譲ってもらって合流できた。ハザードでお礼をしよう");
                    }
                    else if (signaledAgo > 3f)
                    {
                        CutIns++;
                        Say("合図なしの割り込み！ 後ろの車が急ブレーキ（信頼 -1）");
                        car.ThinkAbout(ThoughtTrigger.TruckCutIn);
                    }
                    else if (rel.z > -10f)
                    {
                        CutIns++;
                        Say("無理な割り込み！ 車間が足りない（信頼 -1）");
                        car.ThinkAbout(ThoughtTrigger.TruckCutIn);
                    }
                    st.decided = st.yields = false;
                    st.toldYield = false;
                }
                st.adjacent = adjacentNow;
            }
        }

        /// <summary>トラックが side の側へ寄っているか（ハンドルを切っている）。</summary>
        bool LateralDrift(int side)
        {
            return truck.SteerAmount * side > 0.08f;
        }

        // ---- 出口の分岐の先読み ----
        void CheckBranch()
        {
            CourseInfo course = Course != null ? Course() : null;
            if (course == null || course.cues == null || course.routeDist == null || NaviIndex == null) return;
            int idx = NaviIndex();
            // JCT を通ったら見せ場の印
            if (lastIdx >= 0 && idx > lastIdx)
                foreach (NaviCue c in course.cues)
                    if (c.text.Contains("JCT") && c.index > lastIdx && c.index <= idx) Mark("JCT", c.text.Replace("　直進", "") + "を通過");
            lastIdx = idx;
            // 難所 JCT の手前（約 500m）で、難度と気をつけることを知らせる
            for (int i = 0; i < course.cues.Count; i++)
            {
                NaviCue c = course.cues[i];
                if (c.index <= idx || !c.text.Contains("JCT")) continue;
                float dj = course.routeDist[c.index] - course.routeDist[Mathf.Clamp(idx, 0, course.routeDist.Length - 1)];
                if (dj > 650f) break;
                if (dj > 350f && jctAnnounced != i)
                {
                    jctAnnounced = i;
                    // 案内の文は「大橋JCT　直進」か、分かれ道のある JCT は「大橋JCT　左へ（C2 新宿・品川）」
                    int sp = c.text.IndexOf('　');
                    string name = sp > 0 ? c.text.Substring(0, sp) : c.text;
                    string way = sp > 0 ? c.text.Substring(sp + 1) : "直進";
                    int st = JctDifficulty.BaseOf(name);
                    Say("500m先 " + name + "（難度 " + JctDifficulty.Stars(st) + "）：" + JctDifficulty.NoteOf(name) + "。"
                        + (way == "直進" ? "車線はこのまま直進" : way + "。分かれ道を間違えると配送失敗だ"));
                }
                break;
            }
            NaviCue cue = default(NaviCue);
            int ci = -1;
            for (int i = 0; i < course.cues.Count; i++)
            {
                NaviCue c = course.cues[i];
                if (c.index <= idx) continue;
                if ((c.icon == NaviIcon.KeepLeft || c.icon == NaviIcon.KeepRight) && c.text.Contains("出口")) { cue = c; ci = i; }
                break;
            }
            if (ci < 0) return;
            float d = course.routeDist[cue.index] - course.routeDist[Mathf.Clamp(idx, 0, course.routeDist.Length - 1)];
            string sideWord = cue.icon == NaviIcon.KeepLeft ? "左" : "右";
            float off = Mathf.Abs(OffsetFromRoute(course, idx));
            if (d < 320f && d > 200f && cueAnnounced300 != ci)
            {
                cueAnnounced300 = ci;
                Say("300m先 " + cue.text + "。大型車は二つ手前から位置取り：" + sideWord + "の車線へ");
            }
            if (d < 170f && d > 80f && cueAnnounced150 != ci)
            {
                cueAnnounced150 = ci;
                Say(off > 2.2f ? "150m先 分岐。まだ" + sideWord + "の車線に入っていない！ 急いで、でも安全に"
                               : "150m先 分岐。車線はこのままで OK");
            }
            // 分岐の 60m 手前から、車線を移ったら「直前の変更」
            if (d < 60f && d > -10f)
            {
                if (float.IsNaN(offsetAtWindow)) offsetAtWindow = off;
                if (cueLateJudged != ci && offsetAtWindow > 2.4f && off < 1.2f)
                {
                    cueLateJudged = ci;
                    LateChanges++;
                    Say("分岐の直前で車線変更！ 危険（信頼 -1）");
                }
            }
            else offsetAtWindow = float.NaN;
        }

        /// <summary>トラックが道順の線から横にどれだけずれているか（m、右が +）。</summary>
        float OffsetFromRoute(CourseInfo course, int idx)
        {
            Vector3[] r = course.route;
            if (r == null || r.Length < 2) return 0f;
            int i = Mathf.Clamp(idx, 0, r.Length - 2);
            Vector3 a = r[i], b = r[i + 1];
            Vector3 dir = b - a;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return 0f;
            dir.Normalize();
            Vector3 p = truck.transform.position - a;
            p.y = 0f;
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            return Vector3.Dot(p, right);
        }
    }
}
