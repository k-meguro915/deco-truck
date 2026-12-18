using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 走行中にリプレイを記録する（DriveScene が付ける）。
    /// トラックは 1 秒に 30 回、周りの車は 1 秒に 10 回。時間はゲームの時間なので、一時停止・撮影モードの間は進まない。
    /// 見た目（車輪の動き・補間された位置）を取りたいので、LateUpdate で記録する。
    /// </summary>
    public class ReplayRecorder : MonoBehaviour
    {
        const float TruckStep = 1f / 30f;
        const float TrafficStep = 1f / 10f;
        const float ScrapeStep = 0.05f;          // こすった出来事は 1 秒に 20 回まで
        const float MaxSeconds = 90f * 60f;      // これより長い走りは、ここで記録を止める（メモリを使いすぎない）

        TruckController truck;
        TruckSignals signals;
        DamageEffects effects;

        public ReplayData Data { get; private set; }
        public bool Recording { get; private set; }

        float nextTruck, nextTraffic, lastScrape = -1f;
        ReplayData.Segment segment;

        public static ReplayRecorder Attach(GameObject host, TruckController truck, TruckSignals signals, DamageEffects effects)
        {
            ReplayRecorder r = host.AddComponent<ReplayRecorder>();
            r.truck = truck;
            r.signals = signals;
            r.effects = effects;
            if (effects != null)
            {
                effects.Crashed += r.OnCrash;
                effects.Scraped += r.OnScrape;
            }
            return r;
        }

        float Now { get { return Time.time - Data.clockStart; } }

        /// <summary>記録を始める（前の記録は捨てる）。header は依頼・見た目など、design は荷台の絵柄。</summary>
        public void Begin(ReplayHeader header, CustomDesign design, List<TrafficCar> traffic, bool highway)
        {
            Data = new ReplayData { header = header, design = design, clockStart = Time.time, wheelCount = truck.WheelCount };
            Recording = true;
            nextTruck = 0f;
            nextTraffic = 0f;
            lastScrape = -1f;
            NewSegment(traffic, highway);
        }

        /// <summary>周りの車の顔ぶれが変わったとき（高速 → 町）。</summary>
        public void NewSegment(List<TrafficCar> traffic, bool highway)
        {
            if (!Recording) return;
            segment = new ReplayData.Segment { highway = highway, cars = traffic != null ? traffic.ToArray() : new TrafficCar[0] };
            Data.segments.Add(segment);
            nextTraffic = 0f;
            Sample(true);
        }

        public void Stop()
        {
            if (!Recording) return;
            Sample(true);   // 止まった瞬間を最後のコマにする
            Recording = false;
        }

        void LateUpdate()
        {
            if (Recording) Sample(false);
        }

        void Sample(bool force)
        {
            float t = Now;
            if (t > MaxSeconds) { Recording = false; return; }
            int seg = Data.segments.Count - 1;
            if (force || t >= nextTruck)
            {
                // 同じ時刻のコマは置き換える（区間の変わり目では、新しい区間のコマを残す）
                List<ReplayData.TruckSample> list = Data.truck;
                if (list.Count > 0 && list[list.Count - 1].t >= t - 1e-4f && list[list.Count - 1].segment == seg)
                {
                    list.RemoveAt(list.Count - 1);
                    Data.wheelPos.RemoveRange(Data.wheelPos.Count - Data.wheelCount, Data.wheelCount);
                    Data.wheelRot.RemoveRange(Data.wheelRot.Count - Data.wheelCount, Data.wheelCount);
                }
                Transform tr = truck.transform;
                list.Add(new ReplayData.TruckSample
                {
                    t = t,
                    pos = tr.position,
                    rot = tr.rotation,
                    vel = truck.Velocity,
                    rpm = truck.EngineRpm,
                    throttle = truck.ThrottleInput,
                    steer = truck.SteerAngle,
                    damage = truck.ShownDamage,
                    blinker = signals != null ? signals.Mode : Blinker.Off,
                    lampOn = signals != null && signals.LampOn,
                    horn = signals != null && signals.HornHeld,
                    segment = seg,
                });
                Quaternion inv = Quaternion.Inverse(tr.rotation);
                for (int i = 0; i < Data.wheelCount; i++)
                {
                    Transform w = truck.WheelVisual(i);
                    Data.wheelPos.Add(w != null ? tr.InverseTransformPoint(w.position) : Vector3.zero);
                    Data.wheelRot.Add(w != null ? inv * w.rotation : Quaternion.identity);
                }
                nextTruck = Mathf.Max(nextTruck + TruckStep, t + TruckStep * 0.5f);
            }
            if (segment != null && (force || t >= nextTraffic))
            {
                if (segment.times.Count == 0 || segment.times[segment.times.Count - 1] < t - 1e-4f)
                {
                    segment.times.Add(t);
                    foreach (TrafficCar c in segment.cars)
                    {
                        bool on = c != null && c.gameObject.activeInHierarchy;
                        segment.pos.Add(c != null ? c.transform.position : Vector3.zero);
                        segment.rot.Add(c != null ? c.transform.rotation : Quaternion.identity);
                        segment.flags.Add((byte)((on ? ReplayData.FlagActive : 0) | (c != null && c.Braking ? ReplayData.FlagBraking : 0) | (c != null ? ReplayData.SignalFlags(c.Signal) : 0)));
                    }
                }
                nextTraffic = Mathf.Max(nextTraffic + TrafficStep, t + TrafficStep * 0.5f);
            }
        }

        void OnCrash(Vector3 point, Vector3 normal, Vector3 relVel, float hit)
        {
            if (!Recording) return;
            Data.events.Add(new ReplayData.Event { t = Now, kind = ReplayData.EventKind.Crash, point = point, normal = normal, vel = relVel, strength = hit });
        }

        void OnScrape(Vector3 point, Vector3 normal, Vector3 slide, float speed)
        {
            if (!Recording) return;
            float t = Now;
            if (t - lastScrape < ScrapeStep) return;
            lastScrape = t;
            Data.events.Add(new ReplayData.Event { t = t, kind = ReplayData.EventKind.Scrape, point = point, normal = normal, vel = slide, strength = speed });
        }

        void OnDestroy()
        {
            if (effects != null)
            {
                effects.Crashed -= OnCrash;
                effects.Scraped -= OnScrape;
            }
        }
    }
}
