using System;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// リプレイの再生。トラックと周りの車の物理・AI を止め、記録から位置を置き直す（コマの間はなめらかにつなぐ）。
    /// 時間は実時間 × 速さで進める（撮影モードで時間が止まっている間は、呼ぶ側が進めない）。
    /// 好きな時刻へすぐ飛べる。火花と音は、前へふつうの速さで再生している時だけ出し直す。
    /// </summary>
    public class ReplayPlayer
    {
        public static readonly float[] Speeds = { 0.25f, 0.5f, 1f, 2f, 4f };
        const int NormalSpeed = 2;

        readonly ReplayData data;
        readonly TruckController truck;
        readonly TruckSignals signals;
        readonly DamageEffects effects;

        public float Time { get; private set; }
        public bool Playing { get; set; }
        public int SpeedIndex { get; private set; }
        public float Speed { get { return Speeds[SpeedIndex]; } }
        public float Duration { get { return data.Duration; } }
        public bool Active { get; private set; }

        /// <summary>見せる区間が変わったとき（高速 ⇔ 町）。引数は高速か。</summary>
        public event Action<bool> SegmentShown;

        int shownSegment = -1;
        /// <summary>いま見せている区間の番号。</summary>
        public int ShownSegment { get { return shownSegment; } }
        public int SegmentCount { get { return data.segments.Count; } }
        int eventCursor;

        public ReplayPlayer(ReplayData data, TruckController truck, TruckSignals signals, DamageEffects effects)
        {
            this.data = data;
            this.truck = truck;
            this.signals = signals;
            this.effects = effects;
        }

        public void Begin()
        {
            Active = true;
            truck.BeginReplay();
            if (signals != null) signals.BeginReplay();
            foreach (ReplayData.Segment s in data.segments)
                foreach (TrafficCar c in s.cars)
                    if (c != null) c.BeginReplay();
            SpeedIndex = NormalSpeed;
            Playing = true;
            shownSegment = -1;
            Seek(0f);
        }

        /// <summary>再生を終える。トラック・車は最後のコマ（走り終えた所）に戻す。</summary>
        public void End()
        {
            if (!Active) return;
            Apply(data.Duration, false);
            Active = false;
            truck.EndReplay();
            if (signals != null) signals.EndReplay();
            foreach (ReplayData.Segment s in data.segments)
                foreach (TrafficCar c in s.cars)
                    if (c != null) c.EndReplay();
            TrafficSignal.ClockOverride = float.NaN;
        }

        public void Seek(float t)
        {
            Time = Mathf.Clamp(t, 0f, data.Duration);
            eventCursor = FirstEventAfter(Time);
            Apply(Time, false);
        }

        public void ChangeSpeed(int delta)
        {
            SpeedIndex = Mathf.Clamp(SpeedIndex + delta, 0, Speeds.Length - 1);
        }

        /// <summary>実時間 dt だけ進める。</summary>
        public void Tick(float dt)
        {
            if (!Active) return;
            if (Playing)
            {
                Time = Mathf.Min(data.Duration, Time + dt * Speed);
                if (Time >= data.Duration) Playing = false;   // 最後で止める
            }
            Apply(Time, Playing && Speed <= 2f);
        }

        int FirstEventAfter(float t)
        {
            int i = 0;
            while (i < data.events.Count && data.events[i].t <= t) i++;
            return i;
        }

        void Apply(float t, bool effectsOn)
        {
            TrafficSignal.ClockOverride = data.clockStart + t;
            int i = data.TruckIndexAt(t);
            if (i < 0) return;
            ReplayData.TruckSample a = data.truck[i];
            int j = Mathf.Min(i + 1, data.truck.Count - 1);
            ReplayData.TruckSample b = data.truck[j];
            // 区間の変わり目（町へ置き直した所）はつながないで飛ぶ
            float k = 0f;
            if (j != i && b.segment == a.segment && b.t > a.t) k = Mathf.Clamp01((t - a.t) / (b.t - a.t));
            else j = i;

            if (a.segment != shownSegment)
            {
                shownSegment = a.segment;
                ShowSegment(a.segment);
            }

            Vector3 pos = Vector3.Lerp(a.pos, b.pos, k);
            Quaternion rot = Quaternion.Slerp(a.rot, b.rot, k);
            truck.ApplyReplay(pos, rot, Vector3.Lerp(a.vel, b.vel, k), Mathf.Lerp(a.rpm, b.rpm, k),
                Mathf.Lerp(a.throttle, b.throttle, k), Mathf.Lerp(a.steer, b.steer, k), Mathf.Lerp(a.damage, b.damage, k));
            int n = data.wheelCount;
            for (int w = 0; w < n; w++)
            {
                Transform wt = truck.WheelVisual(w);
                if (wt == null) continue;
                Vector3 lp = Vector3.Lerp(data.wheelPos[i * n + w], data.wheelPos[j * n + w], k);
                Quaternion lr = Quaternion.Slerp(data.wheelRot[i * n + w], data.wheelRot[j * n + w], k);
                wt.SetPositionAndRotation(truck.transform.TransformPoint(lp), rot * lr);
            }
            if (signals != null) signals.ApplyReplay(a.blinker, a.lampOn, a.horn && Playing, effectsOn);

            ApplyTraffic(data.segments[a.segment], t);

            // 火花と音（前へふつうの速さで再生している時だけ）
            if (!effectsOn) { eventCursor = FirstEventAfter(t); return; }
            while (eventCursor < data.events.Count && data.events[eventCursor].t <= t)
            {
                ReplayData.Event e = data.events[eventCursor++];
                if (effects == null) continue;
                if (e.kind == ReplayData.EventKind.Crash) effects.PlayCrash(e.point, e.normal, e.vel, e.strength);
                else effects.PlayScrape(e.point, e.normal, e.vel, e.strength, 2.5f);
            }
        }

        void ShowSegment(int index)
        {
            // ほかの区間の車は隠す
            for (int s = 0; s < data.segments.Count; s++)
            {
                if (s == index) continue;
                foreach (TrafficCar c in data.segments[s].cars)
                    if (c != null && c.gameObject.activeSelf) c.gameObject.SetActive(false);
            }
            if (SegmentShown != null) SegmentShown(data.segments[index].highway);
        }

        static void ApplyTraffic(ReplayData.Segment s, float t)
        {
            int count = s.cars.Length;
            if (count == 0 || s.times.Count == 0) return;
            int i = ReplayData.IndexAt(s.times, t);
            int j = Mathf.Min(i + 1, s.times.Count - 1);
            float k = j != i && s.times[j] > s.times[i] ? Mathf.Clamp01((t - s.times[i]) / (s.times[j] - s.times[i])) : 0f;
            for (int c = 0; c < count; c++)
            {
                TrafficCar car = s.cars[c];
                if (car == null) continue;
                byte fa = s.flags[i * count + c], fb = s.flags[j * count + c];
                bool on = (fa & ReplayData.FlagActive) != 0;
                if (!on) { car.ApplyReplay(Vector3.zero, Quaternion.identity, false, false); continue; }
                Vector3 pa = s.pos[i * count + c], pb = s.pos[j * count + c];
                // 次のコマで消えたか、遠くへ置き直された（走り直し）ときは、つながない
                bool join = (fb & ReplayData.FlagActive) != 0 && (pb - pa).sqrMagnitude < 40f * 40f;
                float kk = join ? k : 0f;
                car.ApplyReplay(Vector3.Lerp(pa, pb, kk), Quaternion.Slerp(s.rot[i * count + c], s.rot[j * count + c], kk),
                    true, (fa & ReplayData.FlagBraking) != 0, ReplayData.SignalOf(fa));
            }
        }
    }
}
