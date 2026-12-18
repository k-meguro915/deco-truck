using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 一般車の生成：車の見た目（モデルか箱）・当たり判定・Rigidbody を組み立てて、TrafficCar を付ける。
    /// 走り方（経路・速さ・センサー）は TrafficCar が持つ。どこに何台置くかは各コースの組み立て側が決める。
    /// 車種カテゴリ・運転手の性格（データアセット）もここで付ける。
    /// </summary>
    public static class TrafficCarFactory
    {
        /// <summary>車の見た目を組み立てた結果。</summary>
        public struct Body
        {
            public GameObject go;
            /// <summary>車の長さの半分（m）。前方センサーと信号の停止位置に使う。</summary>
            public float halfLength;
            /// <summary>ブレーキで明るくするテールランプ。箱の車では null。</summary>
            public Material tailLamp;
        }

        /// <summary>
        /// 点の列をたどるだけの一般車を作る（車線変更なし）。
        /// model は Car_Sedan / Car_Minivan / Car_Kei / Car_Taxi / Car_BoxTruck / Car_Bus。
        /// モデルが無いときは箱で作る。
        /// </summary>
        public static TrafficCar Create(Transform parent, string name, Vector3[] path, float cruiseSpeed, bool loop, Color color, string model)
        {
            return Create(parent, name, new PolylineRoute(path), 0, cruiseSpeed, loop, color, model);
        }

        /// <summary>
        /// 道 route の車線 lane を走る一般車を作る。同じ道を走る車どうしは、前の車・隣の車線の車を見合う。
        /// 車種カテゴリはモデル名から決まる。性格を渡さなければ、車の名前から重みに従って選ぶ（同じ名前なら毎回同じ性格）。
        /// </summary>
        public static TrafficCar Create(Transform parent, string name, TrafficRoute route, int lane, float cruiseSpeed, bool loop, Color color, string model,
            DriverPersonality personality = null)
        {
            Body b = BuildBody(parent, name, color, model, true);

            Rigidbody rb = b.go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            VehicleCategory category = TrafficCatalog.CategoryFor(model);
            if (personality == null) personality = TrafficCatalog.PickPersonality(TrafficCatalog.StableHash(name));

            TrafficCar car = b.go.AddComponent<TrafficCar>();
            car.Setup(rb, route, lane, cruiseSpeed, loop, b.halfLength, b.tailLamp, category, personality);
            car.ResetCar();
            return car;
        }

        /// <summary>
        /// 車の見た目だけを作る（TrafficCar・Rigidbody は付けない）。
        /// withCollider が false なら当たり判定も付けない（街並みの飾りの車など）。
        /// </summary>
        public static Body BuildBody(Transform parent, string name, Color color, string model, bool withCollider)
        {
            Transform proto = FindModel(model);
            if (proto == null)
                return BuildBoxes(parent, name, color, model == "Car_Minivan" || model == "Car_BoxTruck" || model == "Car_Bus", withCollider);
            return BuildFromModel(parent, name, color, model, proto, withCollider);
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

        static Body BuildFromModel(Transform parent, string name, Color color, string model, Transform proto, bool withCollider)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            GameObject m = Object.Instantiate(proto.gameObject, go.transform, false);
            m.name = "Model";
            m.transform.localPosition = proto.localPosition;
            m.transform.localRotation = proto.localRotation;
            m.transform.localScale = proto.localScale;
            // 遠くで使う軽い版があれば一緒に置き、距離で自動的に切り替える
            Transform protoLod = FindModel(model + "_Far");
            GameObject m1 = null;
            if (protoLod != null)
            {
                m1 = Object.Instantiate(protoLod.gameObject, go.transform, false);
                m1.name = "ModelLOD1";
                m1.transform.localPosition = protoLod.localPosition;
                m1.transform.localRotation = protoLod.localRotation;
                m1.transform.localScale = protoLod.localScale;
            }
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
            {
                c.enabled = false;
                Object.Destroy(c);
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
            if (withCollider)
            {
                BoxCollider col = go.AddComponent<BoxCollider>();
                col.center = go.transform.InverseTransformPoint(bounds.center);
                col.size = bounds.size;
            }

            return new Body { go = go, halfLength = bounds.size.z * 0.5f, tailLamp = tail };
        }

        static Body BuildBoxes(Transform parent, string name, Color color, bool van, bool withCollider)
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

            if (withCollider)
            {
                BoxCollider col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.3f + (bodyH + 0.5f) * 0.5f, 0f);
                col.size = new Vector3(1.75f, bodyH + 0.5f, len);
            }

            // 箱の車はテールランプを共有しないので、ブレーキで明るくはしない（tailLamp = null）
            return new Body { go = go, halfLength = half, tailLamp = null };
        }
    }
}
