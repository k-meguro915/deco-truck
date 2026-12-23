using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 注目度に合わせて、周りの車が反応する。
    ///   ・対向車・後ろの車：パッシング（前照灯をチカチカ）
    ///   ・前を走る車：ハザードを2回
    ///   ・隣の車線の車：しばらく速さを合わせて並び、眺めてから先へ行く
    /// 会話・返事・通知は無く、景色として起きるだけ（走行のじゃまをしない）。
    /// 並んでいる車は、トラックがその側へ合図を出す・寄るとすぐにやめて先へ行く。
    /// </summary>
    public class AttentionReactions : MonoBehaviour
    {
        public TruckController truck;
        public TruckSignals signals;
        public System.Func<CourseInfo> Course;
        public System.Func<bool> Running;

        public Attention Level { get; private set; }
        /// <summary>この便で反応した車の数。</summary>
        public int Count { get; private set; }

        const float ForgetDistance = 160f;   // これより離れたら、次に会ったときまた決める
        readonly HashSet<TrafficCar> judgedPass = new HashSet<TrafficCar>();     // パッシング・ハザードを決めた車
        readonly HashSet<TrafficCar> judgedAdmire = new HashSet<TrafficCar>();   // 並ぶかを決めた車
        readonly List<TrafficCar> admirers = new List<TrafficCar>();
        float nextScan, nextReaction;

        /// <summary>走り出すとき：今の派手さで段階を決め、数を 0 に戻す。</summary>
        public void BeginRun(int looks)
        {
            Level = Attention.Of(looks);
            Count = 0;
            judgedPass.Clear();
            judgedAdmire.Clear();
            admirers.Clear();
            nextReaction = Time.time + 5f;
            TrafficCar.SawTruckMul = Level.thoughtMul;
        }

        void OnDestroy() { TrafficCar.SawTruckMul = 1f; }

        void Update()
        {
            if (truck == null || Level == null || Level.level == 0) return;
            if (Running != null && !Running()) return;
            ReleaseAdmirers();
            if (Time.time < nextScan) return;
            nextScan = Time.time + 0.2f;
            Scan();
        }

        /// <summary>トラックが寄りたい側にいる車は、並ぶのをやめて先へ行く。</summary>
        void ReleaseAdmirers()
        {
            for (int i = admirers.Count - 1; i >= 0; i--)
            {
                TrafficCar car = admirers[i];
                if (car == null || !car.Admiring) { admirers.RemoveAt(i); continue; }
                float x = truck.transform.InverseTransformPoint(car.transform.position).x;
                Blinker b = signals != null ? signals.Mode : Blinker.Off;
                bool wantsIn = (b == Blinker.Left && x < 0f) || (b == Blinker.Right && x > 0f);
                if (wantsIn || Mathf.Abs(x) < 2.7f)
                {
                    car.StopAdmiring();
                    admirers.RemoveAt(i);
                }
            }
        }

        void Scan()
        {
            CourseInfo course = Course != null ? Course() : null;
            if (course == null) return;
            Transform tt = truck.transform;
            foreach (TrafficCar car in course.traffic)
            {
                if (car == null) continue;
                Vector3 rel = tt.InverseTransformPoint(car.transform.position);
                if (!car.running || !car.gameObject.activeInHierarchy || rel.sqrMagnitude > ForgetDistance * ForgetDistance)
                {
                    judgedPass.Remove(car);
                    judgedAdmire.Remove(car);
                    continue;
                }
                if (Time.time < nextReaction || Mathf.Abs(rel.y) > 6f) continue;
                float facing = Vector3.Dot(car.transform.forward, tt.forward);
                if (facing < -0.6f) TryFlash(car, rel.z > 25f && rel.z < 90f && Mathf.Abs(rel.x) < 30f);
                else if (facing > 0.8f)
                {
                    float ax = Mathf.Abs(rel.x);
                    if (ax > 2.7f && ax < 5f && rel.z > -9f && rel.z < 10f) TryAdmire(car);
                    else if (ax < 9f && rel.z > 10f && rel.z < 45f) TryGreet(car);
                    else if (ax < 9f) TryFlash(car, rel.z > -40f && rel.z < -10f);
                }
            }
        }

        void TryFlash(TrafficCar car, bool inRange)
        {
            if (!inRange || !judgedPass.Add(car) || Random.value >= Level.flashChance) return;
            car.FlashLamps(Level.level >= 3 ? 3 : 2);
            Reacted();
        }

        void TryGreet(TrafficCar car)
        {
            if (!judgedPass.Add(car) || Random.value >= Level.greetChance) return;
            if (car.Greet()) Reacted();
        }

        void TryAdmire(TrafficCar car)
        {
            if (admirers.Count >= Level.maxAdmirers) return;
            // トラックが合図を出している間は並ばない（車線変更のじゃまになる）
            if (signals != null && signals.Mode != Blinker.Off) return;
            if (truck.ForwardSpeed < TrafficCar.AdmireMinSpeed || !judgedAdmire.Add(car) || Random.value >= Level.admireChance) return;
            if (!car.Admire(Random.Range(4f, 7f))) return;
            admirers.Add(car);
            Reacted();
        }

        void Reacted()
        {
            Count++;
            nextReaction = Time.time + Level.interval * Random.Range(0.8f, 1.3f);
        }
    }
}
