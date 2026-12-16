using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 決められた経路を走る一般車（仮のAI交通）。
    /// 前方に車がいると減速して止まる。合図や車間を読む挙動は次の段階で入れる。
    /// </summary>
    public class TrafficCar : MonoBehaviour
    {
        public Vector3[] path;
        public float cruiseSpeed = 20f;
        public bool loop = true;
        public bool running;
        public bool sensor = true;
        public float startDistance;
        /// <summary>場所ごとの速さの上限（m/s）。高速の事故・渋滞の区間で使う。null なら制限なし。</summary>
        public static System.Func<Vector3, float> SpeedCap;
        /// <summary>道筋の始まりから走った距離。</summary>
        public float Traveled { get { return traveled; } }
        /// <summary>いまの速さ（m/s）。</summary>
        public float Speed { get { return speed; } }
        /// <summary>譲る（LaneEtiquette）：この時刻まで、速さを yieldSpeed 以下に落として車間を空ける。</summary>
        [System.NonSerialized] public float yieldUntil = -1f;
        [System.NonSerialized] public float yieldSpeed;

        Rigidbody body;
        int nextIndex = 1;
        float speed;
        float traveled;                 // 経路の起点から走った距離

        // 信号の停止線（経路の起点からの距離）。下道の車だけが持つ
        float[] stopDist;
        TrafficSignal[] stopSignal;
        int[] stopAxis;

        public void SetStops(float[] dist, TrafficSignal[] signals, int[] axes)
        {
            stopDist = dist;
            stopSignal = signals;
            stopAxis = axes;
        }
        float halfLength = 2.1f;
        Material tailMat;
        bool braking;

        /// <summary>ブレーキランプが点いているか（リプレイの記録に使う）。</summary>
        public bool Braking { get { return braking; } }

        // ---- リプレイの再生：走らせずに、記録の位置に置く ----
        public void BeginReplay()
        {
            running = false;
            if (body != null) body.interpolation = RigidbodyInterpolation.None;
        }

        public void EndReplay()
        {
            if (body != null) body.interpolation = RigidbodyInterpolation.Interpolate;
            running = false;   // 走り終えた後なので、走らせ直さない
        }

        public void ApplyReplay(Vector3 pos, Quaternion rot, bool active, bool brake)
        {
            if (gameObject.activeSelf != active) gameObject.SetActive(active);
            if (!active) return;
            transform.SetPositionAndRotation(pos, rot);
            if (body != null) { body.position = pos; body.rotation = rot; }
            SetBrakeLamp(brake);
        }

        void SetBrakeLamp(bool on)
        {
            if (tailMat == null || on == braking || !tailMat.HasProperty("_EmissionColor")) return;
            braking = on;
            tailMat.SetColor("_EmissionColor", new Color(1f, 0.05f, 0.03f) * (braking ? 9f : 2.5f));
        }

        static GameObject carsPrefab;
        static bool triedLoad;

        /// <summary>Blender で作った車のモデル（Resources/TrafficCars）から、名前の合う車種を探す。</summary>
        static Transform FindModel(string model)
        {
            if (!triedLoad)
            {
                carsPrefab = Resources.Load<GameObject>("TrafficCars");
                triedLoad = true;
            }
            if (carsPrefab == null || string.IsNullOrEmpty(model)) return null;
            foreach (Transform t in carsPrefab.GetComponentsInChildren<Transform>(true))
                if (t.name == model) return t;
            return null;
        }

        /// <summary>
        /// model は Car_Sedan / Car_Minivan / Car_Kei / Car_Taxi / Car_BoxTruck / Car_Bus。
        /// モデルが無いときは箱で作る。
        /// </summary>
        public static TrafficCar Create(Transform parent, string name, Vector3[] path, float cruiseSpeed, bool loop, Color color, string model)
        {
            Transform proto = FindModel(model);
            if (proto == null) return CreateBoxes(parent, name, path, cruiseSpeed, loop, color, model == "Car_Minivan" || model == "Car_BoxTruck" || model == "Car_Bus");

            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            GameObject m = Instantiate(proto.gameObject, go.transform, false);
            m.name = "Model";
            m.transform.localPosition = proto.localPosition;
            m.transform.localRotation = proto.localRotation;
            m.transform.localScale = proto.localScale;
            // 遠くで使う軽い版があれば一緒に置き、距離で自動的に切り替える
            Transform protoLod = FindModel(model + "_Far");
            GameObject m1 = null;
            if (protoLod != null)
            {
                m1 = Instantiate(protoLod.gameObject, go.transform, false);
                m1.name = "ModelLOD1";
                m1.transform.localPosition = protoLod.localPosition;
                m1.transform.localRotation = protoLod.localRotation;
                m1.transform.localScale = protoLod.localScale;
            }
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
            {
                c.enabled = false;
                Destroy(c);
            }

            // マテリアルを付け直す。テールランプはブレーキで明るくするため車ごとに作る
            Material tail = new Material(Prim.Mat(new Color(1f, 0.05f, 0.03f), 2.5f));
            Bounds bounds = new Bounds(go.transform.position, Vector3.zero);
            bool first = true;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string n = mats[i] != null ? mats[i].name : "";
                    Material x = null;
                    if (n.StartsWith("TC_Paint")) x = Prim.Mat(color, 0f, 0.6f, 0.86f);
                    else if (n.StartsWith("TC_LampHousing")) x = Prim.Mat(new Color(0.3f, 0.31f, 0.33f), 0f, 1f, 0.92f);
                    else if (n.StartsWith("TC_RedLens")) x = Prim.Mat(new Color(0.4f, 0.02f, 0.02f), 0.15f, 0f, 0.95f);
                    else if (n.StartsWith("TC_Plastic")) x = Prim.Mat(new Color(0.05f, 0.05f, 0.055f), 0f, 0f, 0.3f);
                    else if (n.StartsWith("TC_Glass")) x = Prim.Mat(new Color(0.02f, 0.03f, 0.05f), 0f, 0.4f, 0.95f);
                    else if (n.StartsWith("TC_Black")) x = Prim.Mat(new Color(0.02f, 0.02f, 0.02f), 0f, 0.1f, 0.4f);
                    else if (n.StartsWith("TC_Trim")) x = Prim.Mat(new Color(0.8f, 0.82f, 0.85f), 0f, 1f, 0.9f);
                    else if (n.StartsWith("TC_Head")) x = Prim.Mat(new Color(1f, 0.96f, 0.85f), 6f);
                    else if (n.StartsWith("TC_Tail")) x = tail;
                    else if (n.StartsWith("TC_Amber")) x = Prim.Mat(new Color(1f, 0.55f, 0.05f), 3f);
                    else if (n.StartsWith("TC_PlateKei")) x = Prim.Mat(new Color(0.95f, 0.8f, 0.1f), 0.4f);
                    else if (n.StartsWith("TC_Plate")) x = Prim.Mat(new Color(0.92f, 0.92f, 0.88f), 0.4f);
                    else if (n.StartsWith("TC_Tire")) x = Prim.Mat(new Color(0.02f, 0.02f, 0.02f), 0f, 0f, 0.2f);
                    else if (n.StartsWith("TC_Rim")) x = Prim.Mat(new Color(0.55f, 0.57f, 0.6f), 0f, 0.9f, 0.7f);
                    else if (n.StartsWith("TC_TaxiSign")) x = Prim.Mat(new Color(1f, 0.85f, 0.4f), 4f);
                    else if (n.StartsWith("TC_CargoBox")) x = Prim.Mat(new Color(0.85f, 0.86f, 0.88f), 0f, 0.5f, 0.6f);
                    if (x != null) mats[i] = x;
                }
                r.sharedMaterials = mats;
                if (m1 != null && r.transform.IsChildOf(m1.transform)) continue;
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
            }
            if (m1 != null)
            {
                LODGroup group = go.AddComponent<LODGroup>();
                LOD[] lods = new LOD[2];
                lods[0] = new LOD(0.12f, m.GetComponentsInChildren<Renderer>(true));
                lods[1] = new LOD(0.012f, m1.GetComponentsInChildren<Renderer>(true));
                group.SetLODs(lods);
                group.RecalculateBounds();
            }

            // 当たり判定はモデルの大きさに合わせる
            Vector3 localCenter = go.transform.InverseTransformPoint(bounds.center);
            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = localCenter;
            col.size = bounds.size;

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            TrafficCar car = go.AddComponent<TrafficCar>();
            car.body = rb;
            car.path = path;
            car.cruiseSpeed = cruiseSpeed;
            car.loop = loop;
            car.halfLength = bounds.size.z * 0.5f;
            car.tailMat = tail;
            car.ResetCar();
            return car;
        }

        static TrafficCar CreateBoxes(Transform parent, string name, Vector3[] path, float cruiseSpeed, bool loop, Color color, bool van)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);

            Material paint = Prim.Mat(color, 0f, 0.5f, 0.75f);
            Material glass = Prim.Mat(new Color(0.03f, 0.04f, 0.06f), 0f, 0.3f, 0.9f);
            Material dark = Prim.Mat(new Color(0.03f, 0.03f, 0.03f), 0f, 0f, 0.3f);
            Material head = Prim.Mat(new Color(1f, 0.96f, 0.85f), 5f);
            Material tail = Prim.Mat(new Color(1f, 0.06f, 0.03f), 4f);

            float len = van ? 5.2f : 4.3f;
            float bodyH = van ? 1.5f : 0.62f;
            float half = len * 0.5f;
            Transform t = go.transform;
            Prim.Box("Body", t, new Vector3(0f, 0.3f + bodyH * 0.5f, 0f), new Vector3(1.75f, bodyH, len), paint);
            if (van)
            {
                Prim.Box("Glass", t, new Vector3(0f, 1.45f, half - 0.02f), new Vector3(1.5f, 0.5f, 0.06f), glass);
                Prim.Box("Roof", t, new Vector3(0f, 1.85f, -0.2f), new Vector3(1.7f, 0.12f, len - 0.6f), paint);
            }
            else
            {
                Prim.Box("Cabin", t, new Vector3(0f, 1.17f, -0.25f), new Vector3(1.5f, 0.5f, 2.1f), glass);
                Prim.Box("Roof", t, new Vector3(0f, 1.44f, -0.25f), new Vector3(1.46f, 0.06f, 1.7f), paint);
            }
            float[] wz = { half - 0.85f, -half + 0.85f };
            for (int i = 0; i < 2; i++)
            {
                Prim.Box("Wheels", t, new Vector3(0f, 0.32f, wz[i]), new Vector3(1.8f, 0.64f, 0.64f), dark);
            }
            Prim.Box("HeadL", t, new Vector3(-0.62f, 0.68f, half), new Vector3(0.34f, 0.14f, 0.05f), head);
            Prim.Box("HeadR", t, new Vector3(0.62f, 0.68f, half), new Vector3(0.34f, 0.14f, 0.05f), head);
            Prim.Box("TailL", t, new Vector3(-0.62f, 0.72f, -half), new Vector3(0.36f, 0.14f, 0.05f), tail);
            Prim.Box("TailR", t, new Vector3(0.62f, 0.72f, -half), new Vector3(0.36f, 0.14f, 0.05f), tail);

            BoxCollider col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.3f + (bodyH + 0.5f) * 0.5f, 0f);
            col.size = new Vector3(1.75f, bodyH + 0.5f, len);

            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            TrafficCar car = go.AddComponent<TrafficCar>();
            car.body = rb;
            car.path = path;
            car.cruiseSpeed = cruiseSpeed;
            car.loop = loop;
            car.halfLength = half;
            car.ResetCar();
            return car;
        }

        /// <summary>startDistance の位置から走り直す。</summary>
        public void ResetCar()
        {
            PlaceAt(startDistance);
        }

        void PlaceAt(float distance)
        {
            gameObject.SetActive(true);
            speed = cruiseSpeed;
            nextIndex = 1;
            traveled = distance;
            Vector3 pos = path[0];
            float remaining = distance;
            while (nextIndex < path.Length - 1)
            {
                float d = Vector3.Distance(path[nextIndex - 1], path[nextIndex]);
                if (d > remaining)
                {
                    pos = Vector3.Lerp(path[nextIndex - 1], path[nextIndex], d > 1e-4f ? remaining / d : 0f);
                    break;
                }
                remaining -= d;
                pos = path[nextIndex];
                nextIndex++;
            }
            Vector3 dir = (path[nextIndex] - path[nextIndex - 1]).normalized;
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
            transform.SetPositionAndRotation(pos, rot);
            if (body != null)
            {
                body.position = pos;
                body.rotation = rot;
            }
        }

        void FixedUpdate()
        {
            if (!running || path == null || path.Length < 2) return;

            // 前方センサー：車（Rigidbody を持つ物）が近ければ減速する
            float target = cruiseSpeed;
            if (sensor)
            {
                Vector3 origin = body.position + transform.up * 0.8f + transform.forward * (halfLength + 0.3f);
                RaycastHit hit;
                if (Physics.Raycast(origin, transform.forward, out hit, 30f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.rigidbody != null && hit.rigidbody != body)
                    {
                        // 近いほど強く減速し、6m 以内で止まる
                        target = cruiseSpeed * Mathf.Clamp01((hit.distance - 6f) / 24f);
                    }
                }
            }
            // 信号：赤（黄で止まれる距離なら黄も）なら停止線の手前で止まる
            if (stopDist != null)
            {
                float front = traveled + halfLength;
                for (int i = 0; i < stopDist.Length; i++)
                {
                    float d = stopDist[i] - front;
                    if (d < -0.5f || d > 45f) continue;
                    if (stopSignal[i] == null || stopSignal[i].CanGo(stopAxis[i], d)) continue;
                    float stopSpeed = d < 1.2f ? 0f : Mathf.Min(cruiseSpeed, Mathf.Sqrt(2f * 4.5f * (d - 1.2f)));
                    target = Mathf.Min(target, stopSpeed);
                }
            }
            if (SpeedCap != null) target = Mathf.Min(target, SpeedCap(body.position));
            if (Time.time < yieldUntil) target = Mathf.Min(target, yieldSpeed);
            float rate = target < speed ? 9f : 3f;
            bool nowBraking = target < speed - 0.5f || (speed < 0.5f && target < 1f);
            speed = Mathf.MoveTowards(speed, target, rate * Time.fixedDeltaTime);
            SetBrakeLamp(nowBraking);

            float remaining = speed * Time.fixedDeltaTime;
            Vector3 pos = body.position;
            while (remaining > 0f)
            {
                Vector3 to = path[nextIndex] - pos;
                float d = to.magnitude;
                if (d > remaining)
                {
                    pos += to / d * remaining;
                    traveled += remaining;
                    remaining = 0f;
                }
                else
                {
                    pos = path[nextIndex];
                    remaining -= d;
                    traveled += d;
                    nextIndex++;
                    if (nextIndex >= path.Length)
                    {
                        if (loop)
                        {
                            PlaceAt(0f);
                        }
                        else
                        {
                            running = false;
                            gameObject.SetActive(false);
                        }
                        return;
                    }
                }
            }

            Vector3 segDir = (path[nextIndex] - path[nextIndex - 1]).normalized;
            Quaternion want = Quaternion.LookRotation(segDir, Vector3.up);
            body.MovePosition(pos);
            body.MoveRotation(Quaternion.Slerp(body.rotation, want, 8f * Time.fixedDeltaTime));
        }
    }
}
