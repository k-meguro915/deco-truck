using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 一般車の生成役。車をあらかじめ作っておき（プール）、道ごとの台数を保つように出し入れする。
    ///
    /// ・出すのは、カメラから見えない所か、見えても十分に遠い所だけ（目の前に突然現れない）。
    ///   高速では、プレイヤーのかなり前方と、後ろ（追いついてくる車）に出す。
    /// ・片付けるのも見えない所だけ。道の終わりに着いた車は、見えなくなるまでそこで止まって待つ。
    /// ・車種・性格・色は、交通の顔ぶれ（TrafficProfile）の割合で選ぶ。性格は出すたびに選び直す。
    /// </summary>
    public class TrafficSpawner : MonoBehaviour
    {
        /// <summary>車を出す道ひとつぶん。</summary>
        public class Stream
        {
            public TrafficRoute route;
            /// <summary>出す車線（車線のない道は {0}）。</summary>
            public int[] lanes = { 0 };
            /// <summary>車線ごとの巡航の速さ（m/s。車種・性格の補正の前）。lanes と同じ並び。</summary>
            public float[] laneSpeed = { 20f };
            /// <summary>巡航の速さに足すばらつき（0〜この値 m/s）。</summary>
            public float speedJitter = 2f;
            /// <summary>保つ台数（交通の顔ぶれの交通量をかける前）。</summary>
            public int count = 6;
            /// <summary>プレイヤーの近く（前後）だけに置くか。false なら道のどこにでも置く（町の短い道）。</summary>
            public bool windowed = true;
            /// <summary>プレイヤーと逆向きに走る道か（対向車線）。前後の向きが逆になる。</summary>
            public bool opposite;
            /// <summary>前方センサーで、同じ道の車以外（プレイヤーなど）も見るか。対向車線の見た目だけの車は見ない。</summary>
            public bool sensor = true;
            /// <summary>信号の停止線（町の道）。</summary>
            public float[] stopDist;
            public TrafficSignal[] stopSignal;
            public int[] stopAxis;

            internal readonly List<TrafficCar> cars = new List<TrafficCar>();
            internal float playerD;
            internal bool playerOnRoute;
            internal int Target;
        }

        // 範囲が広いと同じ台数でも見える所の車がまばらになる（2.2km → 1.4km に狭めた）。前方の最小は visibleMinDistance より先に
        [Header("出す所（高速：プレイヤーからの道のりの距離 m）")]
        [Tooltip("前方に出す：この距離より先")]
        public float spawnAheadMin = 380f;
        [Tooltip("前方に出す：この距離まで")]
        public float spawnAheadMax = 900f;
        [Tooltip("後ろに出す：この距離より後ろ")]
        public float spawnBehindMin = 140f;
        [Tooltip("後ろに出す：この距離まで")]
        public float spawnBehindMax = 380f;
        [Tooltip("前方へこれより離れたら片付ける")]
        public float despawnAhead = 1000f;
        [Tooltip("後ろへこれより離れたら片付ける")]
        public float despawnBehind = 400f;

        [Header("見えるか")]
        [Tooltip("カメラに映らない所でも、これより近くには出さない（m）")]
        public float hiddenMinDistance = 60f;
        [Tooltip("カメラに映る所でも、これより遠ければ出してよい（m）。遠い車は描かれないので見えない")]
        public float visibleMinDistance = 340f;

        [Header("車どうし")]
        [Tooltip("出すとき、同じ車線の前後の車からこれ以上（m）離す")]
        public float spawnSpacing = 40f;

        /// <summary>高速の同じ向きの道に保つ台数の倍率（RealHighway・CourseBuilder が使う。対向車線と町には効かない）。</summary>
        public static float HighwayDensity = 1.5f;

        /// <summary>高速の同じ向きの道の台数（倍率をかけたもの）。</summary>
        public static int HighwayCount(int baseCount) { return Mathf.Max(0, Mathf.RoundToInt(baseCount * HighwayDensity)); }

        public TrafficProfile profile;

        readonly List<Stream> streams = new List<Stream>();
        readonly List<TrafficCar> pool = new List<TrafficCar>();
        readonly Dictionary<TrafficCar, Stream> owner = new Dictionary<TrafficCar, Stream>();
        readonly Plane[] frustum = new Plane[6];
        bool frustumValid;
        System.Random rng;
        bool active;
        float nextTick;

        public IReadOnlyList<TrafficCar> Pool { get { return pool; } }

        /// <summary>生成役を作り、コースに登録する。</summary>
        public static TrafficSpawner Create(Transform parent, CourseInfo info, TrafficProfile profile, int seed)
        {
            GameObject go = new GameObject("TrafficSpawner");
            go.transform.SetParent(parent, false);
            TrafficSpawner s = go.AddComponent<TrafficSpawner>();
            s.profile = profile != null ? profile : TrafficCatalog.Profile();
            s.rng = new System.Random(seed);
            info.spawners.Add(s);
            return s;
        }

        public Stream AddStream(Stream stream)
        {
            streams.Add(stream);
            return stream;
        }

        /// <summary>
        /// 車を作ってプールに入れ、コースの車の一覧にも足す（リプレイは一覧の並びで車を見分ける）。
        /// 台数は、道ごとの台数の合計に交通量をかけ、少し余裕を足したもの。
        /// </summary>
        public void BuildPool(Transform carParent, CourseInfo info, string namePrefix)
        {
            float density = profile != null ? profile.densityMul : 1f;
            int need = 0;
            foreach (Stream st in streams)
            {
                st.Target = Mathf.Max(0, Mathf.RoundToInt(st.count * density));
                need += st.Target;
            }
            int total = need + Mathf.CeilToInt(need * 0.25f) + 2;
            for (int i = 0; i < total; i++)
            {
                VehicleCategory cat = profile.PickCategory(rng);
                string model = TrafficProfile.PickModel(cat, rng);
                TrafficCar car = TrafficCarFactory.CreatePooled(carParent, namePrefix + i, profile.PickColor(cat, rng), model);
                car.Spawner = this;
                car.EndReached = OnEndReached;
                pool.Add(car);
                info.traffic.Add(car);
            }
        }

        // =====================================================================
        // 走り出す・止める
        // =====================================================================
        /// <summary>全部片付けてから、道ごとの台数まで並べて走らせる（走り出す瞬間なので、見えていてもよい）。</summary>
        public void Begin()
        {
            foreach (TrafficCar c in pool) if (c != null) c.Despawn();
            owner.Clear();
            foreach (Stream st in streams) st.cars.Clear();
            active = true;
            UpdatePlayer();
            foreach (Stream st in streams)
            {
                int guard = st.Target * 12;
                while (st.cars.Count < st.Target && guard-- > 0) TrySpawn(st, true);
            }
            nextTick = Time.time + 0.25f;
        }

        /// <summary>出し入れをやめ、車も止める（車はその場に残る）。</summary>
        public void Stop()
        {
            active = false;
            foreach (TrafficCar c in pool) if (c != null) c.running = false;
        }

        void Update()
        {
            if (!active || Time.time < nextTick) return;
            nextTick = Time.time + 0.25f;
            UpdatePlayer();
            UpdateFrustum();
            foreach (Stream st in streams)
            {
                Cull(st);
                // 1 回に 1 台ずつ足す（同じ所にまとめて出ないように）
                if (st.cars.Count < st.Target) TrySpawn(st, false);
            }
        }

        // =====================================================================
        // プレイヤーと見え方
        // =====================================================================
        void UpdatePlayer()
        {
            Rigidbody p = TrafficCar.Player;
            foreach (Stream st in streams)
            {
                if (!st.windowed) continue;
                if (p == null || !p.gameObject.activeInHierarchy) { st.playerOnRoute = false; continue; }
                float pd = 0f, plat;
                bool on = st.playerOnRoute && st.route.Project(p.position, st.playerD, out pd, out plat);
                if (!on) on = st.route.ProjectGlobal(p.position, out pd, out plat);
                st.playerOnRoute = on;
                if (on) st.playerD = pd;
            }
        }

        void UpdateFrustum()
        {
            Camera cam = Camera.main;
            frustumValid = cam != null;
            if (frustumValid) GeometryUtility.CalculateFrustumPlanes(cam, frustum);
        }

        Vector3 EyePosition()
        {
            Camera cam = Camera.main;
            if (cam != null) return cam.transform.position;
            return TrafficCar.Player != null ? TrafficCar.Player.position : Vector3.zero;
        }

        /// <summary>地点 p に車があっても、プレイヤーから見えないか（映らない所、または十分に遠い所）。</summary>
        bool Hidden(Vector3 p)
        {
            float r = Vector3.Distance(p, EyePosition());
            if (r >= visibleMinDistance) return true;
            if (r < hiddenMinDistance) return false;
            if (!frustumValid) return true;
            return !GeometryUtility.TestPlanesAABB(frustum, new Bounds(p + Vector3.up * 1.2f, new Vector3(5f, 3f, 6f)));
        }

        /// <summary>プレイヤーから見た、道の上の前後の距離（前がプラス）。</summary>
        static float RelToPlayer(Stream st, float d)
        {
            return (d - st.playerD) * (st.opposite ? -1f : 1f);
        }

        // =====================================================================
        // 出す
        // =====================================================================
        bool TrySpawn(Stream st, bool initial)
        {
            TrafficCar car = TakeFromPool();
            if (car == null) return false;

            for (int attempt = 0; attempt < 6; attempt++)
            {
                float at;
                if (!PickDistance(st, initial, out at)) continue;
                int li = rng.Next(st.lanes.Length);
                int lane = st.lanes[li];
                if (st.route.HasLanes && !st.route.LaneOpen(lane, at)) continue;
                float lat = st.route.LaneLateral(lane, at);
                if (!SpacingClear(st, at, lat)) continue;
                Vector3 pos, fwd;
                st.route.Sample(at, lat, out pos, out fwd);
                if (!initial && !Hidden(pos)) continue;
                if (initial && Vector3.Distance(pos, EyePosition()) < 30f) continue;

                float cruise = st.laneSpeed[Mathf.Min(li, st.laneSpeed.Length - 1)] + (float)rng.NextDouble() * st.speedJitter;
                DriverPersonality pers = profile.PickPersonality(rng);
                car.Spawn(st.route, lane, at, cruise, pers, st.sensor, -1f, st.stopDist, st.stopSignal, st.stopAxis);
                st.cars.Add(car);
                owner[car] = st;
                return true;
            }
            return false;
        }

        TrafficCar TakeFromPool()
        {
            // いろいろな車種が出るよう、空いている車から無作為に選ぶ
            int free = 0;
            foreach (TrafficCar c in pool) if (c != null && !owner.ContainsKey(c)) free++;
            if (free == 0) return null;
            int pick = rng.Next(free);
            foreach (TrafficCar c in pool)
            {
                if (c == null || owner.ContainsKey(c)) continue;
                if (pick-- == 0) return c;
            }
            return null;
        }

        /// <summary>車を出す、道の上の距離を選ぶ。</summary>
        bool PickDistance(Stream st, bool initial, out float at)
        {
            float len = st.route.Length;
            at = 0f;
            if (len < 60f) return false;
            if (!st.windowed || !st.playerOnRoute)
            {
                // 町の短い道、またはプレイヤーがこの道にいない：道のどこでも
                if (st.windowed && !initial) return false;   // 高速でプレイヤーがいない道には足さない
                at = 10f + (float)rng.NextDouble() * (len - 40f);
                return true;
            }
            float rel;
            if (initial)
            {
                // 走り出すとき：前後に散らす
                rel = Mathf.Lerp(-spawnBehindMax, spawnAheadMax, (float)rng.NextDouble());
            }
            else
            {
                float aheadLen = spawnAheadMax - spawnAheadMin, behindLen = spawnBehindMax - spawnBehindMin;
                bool ahead = rng.NextDouble() * (aheadLen + behindLen) < aheadLen;
                rel = ahead ? Mathf.Lerp(spawnAheadMin, spawnAheadMax, (float)rng.NextDouble())
                            : -Mathf.Lerp(spawnBehindMin, spawnBehindMax, (float)rng.NextDouble());
            }
            at = st.playerD + rel * (st.opposite ? -1f : 1f);
            return at > 10f && at < len - 50f;
        }

        /// <summary>同じ道・同じ車線の前後に、近すぎる車がいないか。</summary>
        bool SpacingClear(Stream st, float at, float lat)
        {
            foreach (TrafficCar o in st.route.cars)
            {
                if (o == null || !o.running) continue;
                if (Mathf.Abs(o.Lateral - lat) > 2.2f) continue;
                float gap = Mathf.Max(spawnSpacing, o.Speed * 1.6f);
                if (Mathf.Abs(o.Traveled - at) < gap) return false;
            }
            return true;
        }

        // =====================================================================
        // 片付ける
        // =====================================================================
        void Cull(Stream st)
        {
            for (int i = st.cars.Count - 1; i >= 0; i--)
            {
                TrafficCar c = st.cars[i];
                if (c == null) { st.cars.RemoveAt(i); continue; }
                bool remove = false;
                if (!c.gameObject.activeSelf) remove = true;
                else if (Blocking(st, c)) remove = true;   // 通せんぼになったまま動かない車は、見えていても片付ける
                else if (c.AtEnd) remove = Hidden(c.transform.position);   // 道の終わりで待っている車は、見えなくなったら
                else if (st.windowed)
                {
                    if (st.playerOnRoute)
                    {
                        float rel = RelToPlayer(st, c.Traveled);
                        remove = (rel > despawnAhead || rel < -despawnBehind) && Hidden(c.transform.position);
                    }
                    else remove = Vector3.Distance(c.transform.position, EyePosition()) > despawnAhead && Hidden(c.transform.position);
                }
                if (!remove) continue;
                st.cars.RemoveAt(i);
                owner.Remove(c);
                c.Despawn();
            }
        }

        /// <summary>
        /// 高速で、止まったまま動かない車がプレイヤーの行く手をふさいでいるか（進めなくなるのを防ぐ最後の手段）。
        /// プレイヤーを待って止まっている車（プレイヤーが前にいる）は数えない。
        /// </summary>
        bool Blocking(Stream st, TrafficCar c)
        {
            Rigidbody p = TrafficCar.Player;
            if (!st.windowed || st.opposite || !st.playerOnRoute || p == null) return false;
            if (c.StoppedFor < 6f || c.LeadIsPlayer || p.linearVelocity.magnitude > 4f) return false;
            float rel = RelToPlayer(st, c.Traveled);
            return rel > -5f && rel < 70f;
        }

        void OnEndReached(TrafficCar car)
        {
            // 見えなければすぐ片付ける。見えていれば、Cull が見えなくなってから片付ける
            Stream st;
            if (!owner.TryGetValue(car, out st)) { car.Despawn(); return; }
            UpdateFrustum();
            if (!Hidden(car.transform.position)) return;
            st.cars.Remove(car);
            owner.Remove(car);
            car.Despawn();
        }
    }
}
