using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 1 回の配送の走りの記録（リプレイ）。トラックと周りの車の位置・向きを一定の間隔で持つ。
    /// 再生では物理を止め、記録から置き直すだけにする（物理は毎回同じ結果にならないので、入力の記録はしない）。
    /// ファイルへの保存・読み込みは ReplayFile。
    /// </summary>
    public class ReplayData
    {
        /// <summary>自分のトラックの 1 コマ（1 秒に 30 回）。</summary>
        public struct TruckSample
        {
            public float t;              // 記録を始めてからの時間（秒、ゲームの時間）
            public Vector3 pos;
            public Quaternion rot;
            public Vector3 vel;
            public float rpm, throttle, steer, damage;
            public Blinker blinker;
            public bool lampOn, horn;
            public int segment;          // どの区間か（高速 → 町へ移ると次の区間）
        }

        /// <summary>
        /// 区間：周りの車の顔ぶれが同じあいだ。長距離便で IC を降りて町へ移ると、次の区間になる。
        /// 周りの車は 1 秒に 10 回、全部の車をまとめて記録する。
        /// </summary>
        public class Segment
        {
            public bool highway;
            /// <summary>
            /// この区間の周りの車（コースの traffic の並びのまま）。ファイルから読んだときは、
            /// 同じ依頼で組み立てたコースの車を Bind で入れる（コースは毎回同じに作られるので、並びも同じ）。
            /// </summary>
            public TrafficCar[] cars;
            public readonly List<float> times = new List<float>();
            public readonly List<Vector3> pos = new List<Vector3>();       // times の 1 つごとに cars.Length 個
            public readonly List<Quaternion> rot = new List<Quaternion>();
            public readonly List<byte> flags = new List<byte>();           // FlagActive | FlagBraking | FlagSignalLeft | FlagSignalRight

            /// <summary>読み込んだ区間に、組み立てたコースの車を入れる（数が合わなければ、足りない車は出さない）。</summary>
            public void Bind(List<TrafficCar> traffic)
            {
                for (int i = 0; i < cars.Length; i++) cars[i] = traffic != null && i < traffic.Count ? traffic[i] : null;
                if (traffic == null || traffic.Count != cars.Length)
                    Debug.LogWarning("[Replay] 周りの車の数が記録と違う（記録 " + cars.Length + "・コース " + (traffic != null ? traffic.Count : 0) + "）。ゲームの版が違うかもしれない。");
            }
        }

        public const byte FlagActive = 1, FlagBraking = 2;
        /// <summary>一般車のウインカー（両方ならハザード）。この旗のない古い記録は、合図なしで再生される。</summary>
        public const byte FlagSignalLeft = 4, FlagSignalRight = 8;

        public static byte SignalFlags(Blinker b)
        {
            switch (b)
            {
                case Blinker.Left: return FlagSignalLeft;
                case Blinker.Right: return FlagSignalRight;
                case Blinker.Hazard: return (byte)(FlagSignalLeft | FlagSignalRight);
                default: return 0;
            }
        }

        public static Blinker SignalOf(byte flags)
        {
            bool l = (flags & FlagSignalLeft) != 0, r = (flags & FlagSignalRight) != 0;
            return l && r ? Blinker.Hazard : l ? Blinker.Left : r ? Blinker.Right : Blinker.Off;
        }

        public enum EventKind { Crash, Scrape }

        /// <summary>ぶつかった・こすったなど、起きた時だけの出来事（火花と音を出し直す）。</summary>
        public struct Event
        {
            public float t;
            public EventKind kind;
            public Vector3 point, normal, vel;
            public float strength;
        }

        /// <summary>依頼・見た目・天気・時間帯・結果など（再生するシーンを同じに組み立てるのに使う）。</summary>
        public ReplayHeader header = new ReplayHeader();
        /// <summary>荷台の絵柄（手描きの絵を含む）。記録したときの物。</summary>
        public CustomDesign design;
        /// <summary>記録を始めたときの Time.time（信号の色を合わせるのに使う）。</summary>
        public float clockStart;
        public int wheelCount;
        public readonly List<TruckSample> truck = new List<TruckSample>();
        /// <summary>車輪の見た目のトラックから見た位置・向き（truck の 1 コマごとに wheelCount 個）。</summary>
        public readonly List<Vector3> wheelPos = new List<Vector3>();
        public readonly List<Quaternion> wheelRot = new List<Quaternion>();
        public readonly List<Segment> segments = new List<Segment>();
        public readonly List<Event> events = new List<Event>();

        public float Duration { get { return truck.Count > 0 ? truck[truck.Count - 1].t : 0f; } }
        public bool Playable { get { return truck.Count >= 2 && Duration > 0.5f; } }

        /// <summary>t 以前でいちばん新しいコマの番号（times は小さい順）。</summary>
        public static int IndexAt(List<float> times, float t)
        {
            int lo = 0, hi = times.Count - 1;
            if (hi < 0) return -1;
            if (t <= times[0]) return 0;
            if (t >= times[hi]) return hi;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (times[mid] <= t) lo = mid; else hi = mid;
            }
            return lo;
        }

        /// <summary>時刻 t のトラックの位置・向き（コマの間はつなぐ。区間の変わり目はつながない）。</summary>
        public void TruckPoseAt(float t, out Vector3 pos, out Quaternion rot)
        {
            int i = TruckIndexAt(t);
            if (i < 0) { pos = Vector3.zero; rot = Quaternion.identity; return; }
            TruckSample a = truck[i];
            int j = Mathf.Min(i + 1, truck.Count - 1);
            TruckSample b = truck[j];
            float k = j != i && b.segment == a.segment && b.t > a.t ? Mathf.Clamp01((t - a.t) / (b.t - a.t)) : 0f;
            pos = Vector3.Lerp(a.pos, b.pos, k);
            rot = Quaternion.Slerp(a.rot, b.rot, k);
        }

        /// <summary>時刻 t の区間の番号。</summary>
        public int SegmentAt(float t)
        {
            int i = TruckIndexAt(t);
            return i < 0 ? 0 : truck[i].segment;
        }

        /// <summary>トラックの t 以前でいちばん新しいコマの番号。</summary>
        public int TruckIndexAt(float t)
        {
            int lo = 0, hi = truck.Count - 1;
            if (hi < 0) return -1;
            if (t <= truck[0].t) return 0;
            if (t >= truck[hi].t) return hi;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (truck[mid].t <= t) lo = mid; else hi = mid;
            }
            return lo;
        }
    }

    /// <summary>リプレイの見出し（ファイルの先頭に JSON で入れる）。</summary>
    [System.Serializable]
    public class ReplayHeader
    {
        public int format = ReplayFile.Format;
        public string gameVersion = "";
        public string savedAt = "";        // 保存した日時（表示用）
        public JobDef job;
        public TruckLook look;
        public string designJson = "";     // CustomDesign の JSON（手描きの絵はファイルの別の所）
        public string hornId = "";         // 付けていたホーンのパーツ
        public List<string> equippedIds = new List<string>();   // 付けていたパーツ全部（バイザー・マーカー・電飾など。見た目に出す）
        public int weather;                // WeatherKind
        public int timeOfDay;              // TimeOfDay.Mode
        public bool delivered;
        public string resultTitle = "";
        public float duration;

        public string JobName { get { return job != null ? job.name : "（不明な依頼）"; } }
    }
}
