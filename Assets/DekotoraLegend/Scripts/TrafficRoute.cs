using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 一般車が走る道。起点からの距離 d と横位置（右がプラス）で、位置と向きを引く。
    /// 同じ道を走る車は cars に入り、前の車・隣の車線の車をお互いに見られる。
    /// </summary>
    public abstract class TrafficRoute
    {
        /// <summary>この道を走っている車（TrafficCar が自分で出入りする）。</summary>
        public readonly List<TrafficCar> cars = new List<TrafficCar>();

        public abstract float Length { get; }

        /// <summary>車線の数。1 なら車線変更をしない。</summary>
        public virtual int LaneCount { get { return 1; } }
        public bool HasLanes { get { return LaneCount > 1; } }

        /// <summary>距離 d での、車線 lane の横位置。</summary>
        public virtual float LaneLateral(int lane, float d) { return 0f; }

        /// <summary>距離 d で、車線 lane に入ってよいか（工事・事故・車線減少で閉じていないか）。</summary>
        public virtual bool LaneOpen(int lane, float d) { return lane == 0; }

        /// <summary>距離 d・横位置 lateral の地点と、道の向き。</summary>
        public abstract void Sample(float d, float lateral, out Vector3 pos, out Vector3 forward);

        /// <summary>地点 p を、この道の距離 d と横位置に直す（guess の近くを探す）。道から遠ければ false。</summary>
        public abstract bool Project(Vector3 p, float guess, out float d, out float lateral);

        /// <summary>道の全体から、地点 p にいちばん近い所を探して Project する（最初の 1 回や、見失ったとき）。</summary>
        public bool ProjectGlobal(Vector3 p, out float d, out float lateral)
        {
            float best = 0f, bestDist = float.MaxValue;
            float step = Mathf.Max(10f, Length / 400f);
            Vector3 pos, fwd;
            for (float x = 0f; x <= Length; x += step)
            {
                Sample(x, 0f, out pos, out fwd);
                float dd = (pos - p).sqrMagnitude;
                if (dd < bestDist) { bestDist = dd; best = x; }
            }
            return Project(p, best, out d, out lateral);
        }
    }

    /// <summary>点の列をたどるだけの道（車線なし）。町の道・対向車線の車などに使う。</summary>
    public class PolylineRoute : TrafficRoute
    {
        readonly Vector3[] pts;
        readonly float[] cum;

        public PolylineRoute(Vector3[] points)
        {
            pts = points;
            cum = new float[pts.Length];
            for (int i = 1; i < pts.Length; i++) cum[i] = cum[i - 1] + Vector3.Distance(pts[i - 1], pts[i]);
        }

        public override float Length { get { return cum[cum.Length - 1]; } }

        int SegmentAt(float d)
        {
            int lo = 0, hi = cum.Length - 1;
            while (hi - lo > 1)
            {
                int m = (lo + hi) / 2;
                if (cum[m] <= d) lo = m; else hi = m;
            }
            return Mathf.Min(lo, pts.Length - 2);
        }

        public override void Sample(float d, float lateral, out Vector3 pos, out Vector3 forward)
        {
            d = Mathf.Clamp(d, 0f, Length);
            int i = SegmentAt(d);
            float seg = cum[i + 1] - cum[i];
            pos = Vector3.Lerp(pts[i], pts[i + 1], seg > 1e-4f ? (d - cum[i]) / seg : 0f);
            Vector3 dir = pts[i + 1] - pts[i];
            forward = dir.sqrMagnitude > 1e-8f ? dir.normalized : Vector3.forward;
            if (lateral != 0f) pos += Vector3.Cross(Vector3.up, forward).normalized * lateral;
        }

        public override bool Project(Vector3 p, float guess, out float d, out float lateral)
        {
            int c = SegmentAt(Mathf.Clamp(guess, 0f, Length));
            int from = Mathf.Max(0, c - 20), to = Mathf.Min(pts.Length - 2, c + 20);
            float best = float.MaxValue;
            d = guess;
            lateral = 0f;
            for (int i = from; i <= to; i++)
            {
                Vector3 a = pts[i], ab = pts[i + 1] - a;
                float len2 = ab.sqrMagnitude;
                float t = len2 > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2) : 0f;
                Vector3 q = a + ab * t;
                float dist = (p - q).sqrMagnitude;
                if (dist < best)
                {
                    best = dist;
                    d = cum[i] + (cum[i + 1] - cum[i]) * t;
                    Vector3 right = Vector3.Cross(Vector3.up, ab).normalized;
                    lateral = Vector3.Dot(p - q, right);
                }
            }
            return best < 25f * 25f;
        }
    }

    /// <summary>
    /// 車線のある道（高速の本線）。道の中心線 M の s0〜s1 を走る。
    /// 車線ごとの「ふだんの横位置」（nominal）と、場所によるずれ（lateral(s, ふだんの横位置)）を持つ。
    /// 工事・事故・車線の減少で、ふだんの位置から大きくずれている車線は閉じているとみなす。
    /// </summary>
    public class LaneRoute : TrafficRoute
    {
        /// <summary>ふだんの位置からこれ以上ずれた車線は閉じている（m）。</summary>
        const float ClosedShift = 1.2f;

        readonly RoadPath M;
        readonly float s0, length;
        readonly float[] nominal;
        readonly System.Func<float, float, float> lateral;

        public LaneRoute(RoadPath m, float s0, float s1, float[] nominal, System.Func<float, float, float> lateral)
        {
            M = m;
            this.s0 = s0;
            length = Mathf.Max(1f, s1 - s0);
            this.nominal = nominal;
            this.lateral = lateral;
        }

        public override float Length { get { return length; } }
        public override int LaneCount { get { return nominal.Length; } }

        public override float LaneLateral(int lane, float d)
        {
            float b = nominal[Mathf.Clamp(lane, 0, nominal.Length - 1)];
            return lateral != null ? lateral(s0 + d, b) : b;
        }

        public override bool LaneOpen(int lane, float d)
        {
            if (lane < 0 || lane >= nominal.Length) return false;
            return Mathf.Abs(LaneLateral(lane, d) - nominal[lane]) < ClosedShift;
        }

        public override void Sample(float d, float lat, out Vector3 pos, out Vector3 forward)
        {
            Vector3 right;
            M.Sample(s0 + Mathf.Clamp(d, 0f, length), out pos, out forward, out right);
            pos += right * lat;
        }

        public override bool Project(Vector3 p, float guess, out float d, out float lat)
        {
            float s = s0 + Mathf.Clamp(guess, 0f, length);
            Vector3 pos, tan, right;
            float along = 0f;
            for (int i = 0; i < 5; i++)
            {
                M.Sample(s, out pos, out tan, out right);
                along = Vector3.Dot(p - pos, tan);
                s = Mathf.Clamp(s + along, s0, s0 + length);
                if (Mathf.Abs(along) < 0.05f) break;
            }
            M.Sample(s, out pos, out tan, out right);
            d = s - s0;
            lat = Vector3.Dot(p - pos, right);
            along = Vector3.Dot(p - pos, tan);
            return Mathf.Abs(along) < 3f && Mathf.Abs(lat) < 25f && Mathf.Abs(p.y - pos.y) < 6f;
        }
    }
}
