using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 道路の中心線。制御点を Catmull-Rom 曲線でなめらかにつなぎ、
    /// 「起点からの距離 s」で位置・進行方向・右方向を引けるようにする。
    /// </summary>
    public class RoadPath
    {
        public readonly List<Vector3> points = new List<Vector3>();
        readonly List<float> dist = new List<float>();
        readonly List<Vector3> tangents = new List<Vector3>();

        public float Length { get; private set; }

        public RoadPath(IList<Vector3> control, float step = 3f)
        {
            int n = control.Count;
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 p0 = control[Mathf.Max(i - 1, 0)];
                Vector3 p1 = control[i];
                Vector3 p2 = control[i + 1];
                Vector3 p3 = control[Mathf.Min(i + 2, n - 1)];
                int count = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(p1, p2) / step));
                for (int k = 0; k < count; k++)
                {
                    float t = (float)k / count;
                    points.Add(CatmullRom(p0, p1, p2, p3, t));
                }
            }
            points.Add(control[n - 1]);

            float d = 0f;
            dist.Add(0f);
            for (int i = 1; i < points.Count; i++)
            {
                d += Vector3.Distance(points[i - 1], points[i]);
                dist.Add(d);
            }
            Length = d;

            for (int i = 0; i < points.Count; i++)
            {
                Vector3 a = points[Mathf.Max(i - 1, 0)];
                Vector3 b = points[Mathf.Min(i + 1, points.Count - 1)];
                tangents.Add((b - a).normalized);
            }
        }

        static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        int IndexAt(float s)
        {
            int lo = 0, hi = dist.Count - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (dist[mid] <= s) lo = mid; else hi = mid;
            }
            return lo;
        }

        public void Sample(float s, out Vector3 pos, out Vector3 tangent, out Vector3 right)
        {
            s = Mathf.Clamp(s, 0f, Length);
            int i = IndexAt(s);
            int j = Mathf.Min(i + 1, points.Count - 1);
            float seg = dist[j] - dist[i];
            float t = seg > 1e-5f ? (s - dist[i]) / seg : 0f;
            pos = Vector3.Lerp(points[i], points[j], t);
            tangent = Vector3.Slerp(tangents[i], tangents[j], t).normalized;
            right = Vector3.Cross(Vector3.up, tangent).normalized;
        }

        /// <summary>距離 s の地点から、右へ lateral、上へ dy ずらした位置。</summary>
        public Vector3 Point(float s, float lateral, float dy = 0f)
        {
            Vector3 pos, tan, right;
            Sample(s, out pos, out tan, out right);
            return pos + right * lateral + Vector3.up * dy;
        }

        public Quaternion Rotation(float s)
        {
            Vector3 pos, tan, right;
            Sample(s, out pos, out tan, out right);
            return Quaternion.LookRotation(tan, Vector3.up);
        }

        /// <summary>ワールドの z 座標から距離 s を求める（z が単調に増える道路専用）。</summary>
        public float SAtZ(float z)
        {
            for (int i = 0; i < points.Count - 1; i++)
            {
                if (points[i + 1].z >= z)
                {
                    float dz = points[i + 1].z - points[i].z;
                    float t = dz > 1e-5f ? Mathf.Clamp01((z - points[i].z) / dz) : 0f;
                    return Mathf.Lerp(dist[i], dist[i + 1], t);
                }
            }
            return Length;
        }

        /// <summary>s0〜s1 を一定間隔で刻んだ経路（車線のずれ lateral 付き）。</summary>
        public Vector3[] Polyline(float s0, float s1, float step, System.Func<float, float> lateral, float dy = 0f)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(s1 - s0) / step) + 1);
            Vector3[] result = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float s = Mathf.Lerp(s0, s1, (float)i / (n - 1));
                result[i] = Point(s, lateral(s), dy);
            }
            return result;
        }

        /// <summary>
        /// 地点 p（高さは見ない）が、この道の横 lmin〜lmax（右がプラス）・距離 s0〜s1 の帯の上にあるか。
        /// 建物が道路にかからないかを調べるのに使う。近い点はまず10点おきに探してから細かく探す。
        /// </summary>
        public bool Covers(Vector3 p, float lmin, float lmax, float s0 = 0f, float s1 = float.MaxValue)
        {
            int n = points.Count;
            if (n < 2) return false;
            int best = 0;
            float bestD = float.MaxValue;
            for (int i = 0; i < n; i += 10)
            {
                float dx = points[i].x - p.x, dz = points[i].z - p.z;
                float d = dx * dx + dz * dz;
                if (d < bestD) { bestD = d; best = i; }
            }
            int lo = Mathf.Max(0, best - 12), hi = Mathf.Min(n - 1, best + 12);
            for (int i = lo; i <= hi; i++)
            {
                float dx = points[i].x - p.x, dz = points[i].z - p.z;
                float d = dx * dx + dz * dz;
                if (d < bestD) { bestD = d; best = i; }
            }
            if (dist[best] < s0 - 2f || dist[best] > s1 + 2f) return false;
            Vector3 t = tangents[best];
            t.y = 0f;
            if (t.sqrMagnitude < 1e-6f) return false;
            t.Normalize();
            Vector3 local = p - points[best];
            local.y = 0f;
            float along = Vector3.Dot(local, t);
            if ((best == 0 && along < -2f) || (best == n - 1 && along > 2f)) return false;   // 道の端より先
            float lateral = Vector3.Dot(local, new Vector3(t.z, 0f, -t.x));
            return lateral >= lmin && lateral <= lmax;
        }
    }
}
