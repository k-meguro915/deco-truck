using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// ライバルのデコトラ「銀河丸」。同じ商店街を目指して競争する。
    /// 決まった道筋（高速は主に中央車線、出口の手前で左車線へ）をなぞって走り、
    /// 信号を守り、前の車がいれば車間をあけて減速する。高速では、遅い車（プレイヤーも）に詰まると、
    /// 隣の車線が空いていれば出て追い越し、抜いたら元の車線へ戻る。
    /// 物理では動かさない（キネマティック）。プレイヤーがぶつかると、プレイヤー側が損傷する。
    /// </summary>
    public class RivalTruck : MonoBehaviour
    {
        public const string RivalName = "銀河丸";

        /// <summary>プレイヤーのトラック。カーブでも突っ込まないよう、位置を直接見て止まる。</summary>
        public static Transform Player;

        Vector3[] path;
        float[] speeds;
        float[] dist;              // 点ごとの、起点からの距離
        int[] stopIndex;
        TrafficSignal[] stopSignal;
        int[] stopAxis;
        int goalIndex;

        Rigidbody body;
        /// <summary>道筋の点ごとの、追い越しで横へ出られる幅（右が正）。null なら追い越さない。</summary>
        public float[] passRoom;
        float offset, targetOffset, blockedTime, clearTime;
        float traveled;
        float speed;
        float launchAt = -1f;

        public bool Running { get; private set; }
        public bool Delivered { get; private set; }
        public float Traveled { get { return traveled; } }
        public float GoalDistance { get { return dist[goalIndex]; } }
        public float SpeedKmh { get { return speed * 3.6f; } }
        public Vector3 Forward { get { return transform.forward; } }

        public static RivalTruck Create(Transform parent, Vector3[] path, float[] speeds, int goalIndex,
            int[] stopIndex, TrafficSignal[] stopSignal, int[] stopAxis)
        {
            GameObject go = new GameObject("Rival_" + RivalName);
            go.transform.SetParent(parent, false);
            RivalTruck r = go.AddComponent<RivalTruck>();
            r.SetPath(path, speeds, goalIndex, stopIndex, stopSignal, stopAxis);

            r.body = go.AddComponent<Rigidbody>();
            r.body.isKinematic = true;
            r.body.interpolation = RigidbodyInterpolation.Interpolate;
            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.9f, 0f);
            col.size = new Vector3(2.5f, 3.4f, 9.6f);

            GameObject model = TruckController.CreateRivalModel(go.transform);
            if (model == null)
                Prim.Box("RivalBody", go.transform, new Vector3(0f, 1.9f, 0f), new Vector3(2.5f, 3.4f, 9.6f), Prim.Mat(new Color(0.1f, 0.2f, 0.6f)));
            // 電飾の光（周りを青く照らす）
            Light l = new GameObject("RivalGlow").AddComponent<Light>();
            l.transform.SetParent(go.transform, false);
            l.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            l.type = LightType.Point;
            l.color = new Color(0.35f, 0.55f, 1f);
            l.range = 9f;
            l.intensity = 10f;
            l.shadows = LightShadows.None;
            r.Park();
            return r;
        }

        /// <summary>走る道筋を入れ替える（届け先が変わったとき）。</summary>
        public void SetPath(Vector3[] path, float[] speeds, int goalIndex, int[] stopIndex, TrafficSignal[] stopSignal, int[] stopAxis)
        {
            this.path = path;
            this.speeds = speeds;
            this.goalIndex = Mathf.Clamp(goalIndex, 1, path.Length - 1);
            this.stopIndex = stopIndex;
            this.stopSignal = stopSignal;
            this.stopAxis = stopAxis;
            dist = new float[path.Length];
            for (int i = 1; i < path.Length; i++) dist[i] = dist[i - 1] + Vector3.Distance(path[i - 1], path[i]);
        }

        /// <summary>出発前の位置（startDistance m 先）に置いて止める。</summary>
        public void Park(float startDistance = 30f)
        {
            gameObject.SetActive(true);
            Running = false;
            Delivered = false;
            launchAt = -1f;
            speed = 0f;
            traveled = startDistance;
            offset = targetOffset = blockedTime = clearTime = 0f;
            Place(true);
        }

        /// <summary>delay 秒後に走り出す。</summary>
        public void Launch(float delay)
        {
            launchAt = Time.time + delay;
            Running = true;
            speed = CourseInfo.RivalStartSpeed;   // 走り出した瞬間から約80km/h
        }

        public void Stop()
        {
            Running = false;
            launchAt = -1f;
            speed = 0f;
        }

        /// <summary>前が詰まっていて、隣の車線が空いていれば出る。抜き終わって元の車線が空けば戻る。</summary>
        void UpdatePassing(float cruise, float want, float dt, int i0)
        {
            float room = passRoom != null && passRoom.Length > 0 ? passRoom[Mathf.Clamp(i0, 0, passRoom.Length - 1)] : 0f;
            bool blocked = want < cruise - 4f && cruise > 12f;
            if (Mathf.Abs(room) < 2.5f)
            {
                // 横へ出られない所（合流・出口の近く）では元の車線へ
                if (targetOffset != 0f && LaneClear(0f)) targetOffset = 0f;
                blockedTime = 0f;
            }
            else if (targetOffset == 0f)
            {
                blockedTime = blocked ? blockedTime + dt : 0f;
                if (blockedTime > 1.0f && LaneClear(room)) { targetOffset = room; clearTime = 0f; }
            }
            else
            {
                // 追い越し中：前が空いていて、元の車線に誰もいなければ戻る
                clearTime = blocked ? 0f : clearTime + dt;
                if (clearTime > 3f && LaneClear(0f)) targetOffset = 0f;
            }
            offset = Mathf.MoveTowards(offset, targetOffset, 1.5f * dt);
        }

        /// <summary>道筋から lat (m) 横の車線に、前後の車がいないか。</summary>
        bool LaneClear(float lat)
        {
            Vector3 right = transform.right;
            Vector3 c = transform.position + right * (lat - offset) + Vector3.up * 1.5f + transform.forward * 4f;
            Collider[] hits = Physics.OverlapBox(c, new Vector3(1.3f, 1.2f, 14f), transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            foreach (Collider h in hits)
            {
                if (h.attachedRigidbody == null || h.attachedRigidbody == body) continue;
                return false;
            }
            return true;
        }

        int IndexAt(float d)
        {
            int lo = 0, hi = dist.Length - 1;
            while (lo < hi - 1)
            {
                int mid = (lo + hi) / 2;
                if (dist[mid] <= d) lo = mid; else hi = mid;
            }
            return lo;
        }

        Vector3 PointAt(float d)
        {
            d = Mathf.Clamp(d, 0f, dist[dist.Length - 1]);
            int i = IndexAt(d);
            int j = Mathf.Min(i + 1, path.Length - 1);
            float seg = dist[j] - dist[i];
            float t = seg > 1e-4f ? (d - dist[i]) / seg : 0f;
            return Vector3.Lerp(path[i], path[j], t);
        }

        void Place(bool snap)
        {
            Vector3 p = PointAt(traveled);
            Vector3 ahead = PointAt(traveled + 5f);
            Vector3 behind = PointAt(traveled - 4f);
            Vector3 fwd = ahead - behind;
            if (fwd.sqrMagnitude < 1e-4f) fwd = transform.forward;
            Quaternion rot = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            if (Mathf.Abs(offset) > 0.01f)
            {
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                p += right * offset;
                // 車線を移っている間は、少しだけ斜めを向く
                float lean = Mathf.Clamp((targetOffset - offset) * 0.06f, -0.12f, 0.12f);
                rot = rot * Quaternion.Euler(0f, lean * Mathf.Rad2Deg, 0f);
            }
            if (snap || body == null)
            {
                transform.SetPositionAndRotation(p, rot);
                if (body != null) { body.position = p; body.rotation = rot; }
            }
            else
            {
                body.MovePosition(p);
                body.MoveRotation(rot);
            }
        }

        void FixedUpdate()
        {
            if (!Running || path == null) return;
            if (launchAt > 0f && Time.time < launchAt) return;
            float dt = Time.fixedDeltaTime;

            // 先の点の目安速度まで、無理なく減速できる速さ
            const float decel = 2.4f;
            float want = 40f;
            int i0 = IndexAt(traveled);
            for (int i = i0; i < Mathf.Min(path.Length, i0 + 36); i++)
            {
                float d = Mathf.Max(0f, dist[i] - traveled - 3f);
                want = Mathf.Min(want, Mathf.Sqrt(speeds[i] * speeds[i] + 2f * decel * d));
            }
            // 信号
            if (stopIndex != null)
            {
                for (int k = 0; k < stopIndex.Length; k++)
                {
                    float d = dist[stopIndex[k]] - traveled - 5f;
                    if (d < -0.5f || d > 70f || stopSignal[k] == null) continue;
                    if (stopSignal[k].CanGo(stopAxis[k], d)) continue;
                    want = Mathf.Min(want, d < 1f ? 0f : Mathf.Sqrt(2f * 3f * (d - 1f)));
                }
            }
            float cruise = want;
            // 事故・渋滞の区間は、一般車と同じく遅く走る
            if (TrafficCar.SpeedCap != null) { want = Mathf.Min(want, TrafficCar.SpeedCap(transform.position)); cruise = want; }
            // 前の車（一般車・プレイヤー）。車幅ぶんの箱を前へ飛ばして調べる
            RaycastHit hit;
            Vector3 eye = transform.position + Vector3.up * 1.3f + transform.forward * 5.6f;
            if (Physics.BoxCast(eye, new Vector3(1.1f, 0.8f, 0.3f), transform.forward, out hit, transform.rotation, 50f, ~0, QueryTriggerInteraction.Ignore)
                && hit.rigidbody != null && hit.rigidbody != body)
            {
                want = Mathf.Min(want, Mathf.Sqrt(2f * 3.5f * Mathf.Max(0f, hit.distance - 6f)));
            }
            // プレイヤーが道筋の少し先にいれば止まる（カーブの途中でも）
            if (Player != null)
            {
                for (float a = 6f; a <= 30f; a += 3f)
                {
                    Vector3 q = PointAt(traveled + a);
                    if (Mathf.Abs(offset) > 0.01f)
                    {
                        Vector3 f2 = PointAt(traveled + a + 3f) - PointAt(traveled + a - 3f);
                        if (f2.sqrMagnitude > 1e-4f) q += Vector3.Cross(Vector3.up, f2).normalized * offset;
                    }
                    Vector3 rel = Player.position - q;
                    rel.y = 0f;
                    if (rel.sqrMagnitude < 3.2f * 3.2f)
                    {
                        float gap = a - 10.5f;    // 自車の前端からプレイヤーの後端まで（どちらも全長約10m）
                        want = Mathf.Min(want, gap < 0.5f ? 0f : Mathf.Sqrt(2f * 4f * gap));
                        break;
                    }
                }
            }

            UpdatePassing(cruise, want, dt, i0);

            // 大型トラックらしく発進はゆっくり。速度が乗ってからの合流加速は力強く（ランプで本線の速さまで上げる）
            float rate = want < speed ? 6f : (speed < 10f ? 2.2f : 3.2f);
            speed = Mathf.MoveTowards(speed, want, rate * dt);
            traveled += speed * dt;
            Place(false);

            if (!Delivered && traveled >= dist[goalIndex] - 2f)
                Delivered = true;
            if (traveled >= dist[dist.Length - 1] - 0.5f)
            {
                // 商店街の先まで走り抜けたら消える
                Running = false;
                gameObject.SetActive(false);
            }
        }
    }
}
