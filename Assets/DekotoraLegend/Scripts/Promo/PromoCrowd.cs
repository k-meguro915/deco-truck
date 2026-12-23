using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 宣伝走行の沿道の人と、「見てもらえた人」の数え方（決まりは PromoRules）。
    /// 人は簡単な形の人形で、場所ごとの多さは PromoTown で決める。気づいた人は明るくなって、こちらを向いて手を振る。
    /// 離れてしばらくすると元に戻り、また数えられる。周りの一般車も、同じように 1 台につき 1 人と数える。人形に当たり判定は無い。
    /// </summary>
    public class PromoCrowd : MonoBehaviour
    {
        class Person
        {
            public Transform root, armL, armR;
            public MeshRenderer body, left, right;
            public Material[] dimBody, litBody;
            public Material dimArm, litArm;
            public Vector3 pos;
            public float need, seen, noticedAt = -1f, phase;
            public Quaternion facing;
            public bool resting;
        }

        const float CarSameHeight = 4f;     // 上を通る高速の車は数えない
        const float WaveSeconds = 6f;       // 気づいてから手を振る長さ
        const float ShowDistance = 190f;    // これより遠い人は出さない（描画を軽くする）

        readonly List<Person> people = new List<Person>();
        readonly Dictionary<TrafficCar, float> carSeen = new Dictionary<TrafficCar, float>();
        readonly Dictionary<TrafficCar, float> carCounted = new Dictionary<TrafficCar, float>();   // 数えた時刻
        TruckController truck;
        CourseInfo course;
        float radius;

        /// <summary>見てもらえた人（沿道の人＋車）。</summary>
        public int Count { get { return PeopleCount + CarCount; } }
        public int PeopleCount { get; private set; }
        public int CarCount { get; private set; }
        public int Total { get { return people.Count; } }
        /// <summary>最後に 1 人増えた時刻（画面の数字を弾ませるのに使う）。</summary>
        public float LastGain { get; private set; } = -10f;
        /// <summary>1 人（1 台）数えたとき。頭の上の位置を渡す（演出 PromoEffects 用）。</summary>
        public System.Action<Vector3> Noticed;
        /// <summary>数えるか（走っているあいだだけ true）。</summary>
        public bool Running;

        public static PromoCrowd Create(Transform parent, CourseInfo course, TruckController truck)
        {
            GameObject go = new GameObject("PromoCrowd");
            go.transform.SetParent(parent, false);
            PromoCrowd c = go.AddComponent<PromoCrowd>();
            c.course = course;
            c.truck = truck;
            c.Build();
            return c;
        }

        public void BeginRun(int attentionLevel)
        {
            radius = PromoRules.NoticeRadius(attentionLevel);
            Running = true;
        }

        // =====================================================================
        // 並べる
        // =====================================================================
        void Build()
        {
            System.Random rng = new System.Random(1223);   // いつも同じ並び
            foreach (PromoTown.Spot spot in PromoTown.Spots)
            {
                Vector3 dir = (spot.b - spot.a).normalized;
                float length = Vector3.Distance(spot.a, spot.b);
                for (int side = -1; side <= 1; side += 2)
                    for (float s = spot.spacing * (side > 0 ? 0.75f : 0.25f); s < length; s += spot.spacing)
                    {
                        Vector3 p = spot.a + dir * s;
                        if (!TownBuilder.NearCrossing(p, 3f)) Place(p, dir, side, spot.spacing, rng);
                    }
            }
        }

        /// <summary>道路の中心 p の、side の側（-1 左・1 右）の歩道に 1 人立たせる。</summary>
        void Place(Vector3 p, Vector3 dir, int side, float spacing, System.Random rng)
        {
            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            float along = (float)(rng.NextDouble() - 0.5) * spacing * 0.8f;
            float walk = TownBuilder.RoadHalf + 1f + (float)rng.NextDouble() * 1.4f;
            Vector3 pos = p + dir * along + right * (side * walk);
            pos.y = 0.15f;   // 歩道の高さ
            Quaternion rot = Quaternion.LookRotation(-right * side, Vector3.up) * Quaternion.Euler(0f, (float)(rng.NextDouble() - 0.5) * 50f, 0f);
            people.Add(MakePerson(pos, rot, rng));
        }

        // =====================================================================
        // 人形
        // =====================================================================
        static readonly Color[] Clothes =
        {
            new Color(0.2f, 0.32f, 0.55f), new Color(0.6f, 0.2f, 0.2f), new Color(0.75f, 0.7f, 0.6f),
            new Color(0.22f, 0.42f, 0.32f), new Color(0.55f, 0.42f, 0.2f), new Color(0.42f, 0.3f, 0.52f),
        };
        static readonly Color Skin = new Color(0.86f, 0.66f, 0.52f), Trousers = new Color(0.16f, 0.17f, 0.22f);
        const float ShoulderY = 1.36f, ShoulderX = 0.25f;
        Mesh bodyMesh, armMesh;

        Person MakePerson(Vector3 pos, Quaternion rot, System.Random rng)
        {
            if (bodyMesh == null) BuildMeshes();
            Color c = Clothes[rng.Next(Clothes.Length)];
            Material dim = Prim.Mat(c), lit = Prim.Mat(Color.Lerp(c, Color.white, 0.3f), 0.8f);
            Person p = new Person
            {
                pos = pos,
                facing = rot,
                need = Mathf.Lerp(PromoRules.NeedMin, PromoRules.NeedMax, (float)rng.NextDouble()),
                phase = (float)rng.NextDouble() * 6f,
                litBody = new[] { lit, Prim.Mat(Skin, 0.6f), Prim.Mat(Trousers, 0.3f) },
                litArm = lit,
                dimBody = new[] { dim, Prim.Mat(Skin), Prim.Mat(Trousers) },
                dimArm = dim,
            };
            p.root = new GameObject("Person").transform;
            p.root.SetParent(transform, false);
            p.root.SetPositionAndRotation(pos, rot);
            p.root.localScale = Vector3.one * Mathf.Lerp(0.88f, 1.06f, (float)rng.NextDouble());
            p.body = Part(p.root, "Body", Vector3.zero, bodyMesh, dim, Prim.Mat(Skin), Prim.Mat(Trousers));
            p.left = Part(p.root, "ArmL", new Vector3(-ShoulderX, ShoulderY, 0f), armMesh, dim);
            p.right = Part(p.root, "ArmR", new Vector3(ShoulderX, ShoulderY, 0f), armMesh, dim);
            p.armL = p.left.transform;
            p.armR = p.right.transform;
            Rest(p);
            return p;
        }

        static MeshRenderer Part(Transform parent, string name, Vector3 at, Mesh mesh, params Material[] mats)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return mr;
        }

        void BuildMeshes()
        {
            Mesh cube = PrimitiveMesh(PrimitiveType.Cube), ball = PrimitiveMesh(PrimitiveType.Sphere);
            // 0：服　1：肌　2：ズボン・髪
            Mesh clothes = Join(true, At(cube, new Vector3(0f, 1.12f, 0f), new Vector3(0.4f, 0.58f, 0.22f)));
            Mesh skin = Join(true, At(ball, new Vector3(0f, 1.57f, 0f), new Vector3(0.23f, 0.27f, 0.24f)));
            Mesh dark = Join(true,
                At(cube, new Vector3(-0.1f, 0.42f, 0f), new Vector3(0.15f, 0.84f, 0.17f)),
                At(cube, new Vector3(0.1f, 0.42f, 0f), new Vector3(0.15f, 0.84f, 0.17f)),
                At(ball, new Vector3(0f, 1.62f, -0.03f), new Vector3(0.26f, 0.24f, 0.25f)));
            bodyMesh = Join(false, At(clothes, Vector3.zero, Vector3.one), At(skin, Vector3.zero, Vector3.one), At(dark, Vector3.zero, Vector3.one));
            bodyMesh.name = "PromoPersonBody";
            armMesh = Join(true, At(cube, new Vector3(0f, -0.27f, 0f), new Vector3(0.1f, 0.58f, 0.12f)));   // 肩から下へ
            armMesh.name = "PromoPersonArm";
            Destroy(clothes);
            Destroy(skin);
            Destroy(dark);
        }

        static CombineInstance At(Mesh m, Vector3 pos, Vector3 size)
        {
            return new CombineInstance { mesh = m, transform = Matrix4x4.TRS(pos, Quaternion.identity, size) };
        }

        static Mesh Join(bool oneMaterial, params CombineInstance[] parts)
        {
            Mesh m = new Mesh();
            m.CombineMeshes(parts, oneMaterial, true);
            m.RecalculateBounds();
            return m;
        }

        static Mesh PrimitiveMesh(PrimitiveType t)
        {
            GameObject tmp = GameObject.CreatePrimitive(t);
            Mesh m = tmp.GetComponent<MeshFilter>().sharedMesh;
            tmp.SetActive(false);
            Destroy(tmp);
            return m;
        }

        void OnDestroy()
        {
            if (bodyMesh != null) Destroy(bodyMesh);
            if (armMesh != null) Destroy(armMesh);
        }

        // =====================================================================
        // 気づく・手を振る
        // =====================================================================
        void Update()
        {
            if (truck == null) return;
            if (Running)
            {
                float gain = Time.deltaTime * PromoRules.SpeedFactor(truck.SpeedKmh);
                Vector3 at = truck.transform.position;
                foreach (Person p in people)
                {
                    if (p.noticedAt >= 0f)
                    {
                        if (Time.time - p.noticedAt > PromoRules.ForgetSeconds && !Within(p.pos, at, radius + PromoRules.ForgetDistance)) Forget(p);
                        continue;
                    }
                    if (!Within(p.pos, at, radius)) continue;
                    p.seen += gain;
                    if (p.seen >= p.need) Notice(p);
                }
                LookFromCars(at, gain);
            }
            foreach (Person p in people)
            {
                bool near = Within(p.pos, truck.transform.position, ShowDistance);
                if (p.root.gameObject.activeSelf != near) p.root.gameObject.SetActive(near);
                if (near && p.noticedAt >= 0f && !p.resting) Wave(p);
            }
        }

        static bool Within(Vector3 a, Vector3 b, float r)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return x * x + z * z <= r * r;
        }

        void LookFromCars(Vector3 at, float gain)
        {
            foreach (TrafficCar car in course.traffic)
            {
                if (car == null || !car.running || !car.gameObject.activeInHierarchy) continue;
                Vector3 c = car.transform.position;
                float counted;
                if (carCounted.TryGetValue(car, out counted))
                {
                    if (Time.time - counted > PromoRules.ForgetSeconds && !Within(c, at, radius + PromoRules.ForgetDistance))
                    {
                        carCounted.Remove(car);
                        carSeen.Remove(car);
                    }
                    continue;
                }
                if (Mathf.Abs(c.y - at.y) > CarSameHeight || !Within(c, at, radius)) continue;
                float seen;
                carSeen.TryGetValue(car, out seen);
                seen += gain;
                carSeen[car] = seen;
                if (seen < PromoRules.CarNeed) continue;
                carCounted[car] = Time.time;
                CarCount++;
                LastGain = Time.time;
                if (Noticed != null) Noticed(c + Vector3.up * 2.4f);
            }
        }

        void Notice(Person p)
        {
            p.noticedAt = Time.time;
            p.body.sharedMaterials = p.litBody;
            p.left.sharedMaterial = p.litArm;
            p.right.sharedMaterial = p.litArm;
            PeopleCount++;
            LastGain = Time.time;
            if (Noticed != null) Noticed(p.pos + Vector3.up * (1.95f * p.root.localScale.y));
        }

        /// <summary>元に戻す（また来たら数えられる）。</summary>
        void Forget(Person p)
        {
            p.noticedAt = -1f;
            p.seen = 0f;
            p.resting = false;
            p.body.sharedMaterials = p.dimBody;
            p.left.sharedMaterial = p.dimArm;
            p.right.sharedMaterial = p.dimArm;
            p.root.rotation = p.facing;
            Rest(p);
        }

        void Wave(Person p)
        {
            float t = Time.time - p.noticedAt;
            if (t > WaveSeconds) { Rest(p); p.resting = true; return; }
            // トラックの方を向き、両手を上げて振る。小さく跳ねる
            Vector3 to = truck.transform.position - p.pos;
            to.y = 0f;
            if (to.sqrMagnitude > 1f)
                p.root.rotation = Quaternion.RotateTowards(p.root.rotation, Quaternion.LookRotation(to, Vector3.up), 240f * Time.deltaTime);
            float up = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((WaveSeconds - t) / 0.4f);
            float swing = Mathf.Sin(Time.time * 11f + p.phase) * 22f;
            p.armR.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(6f, 150f + swing, up));
            p.armL.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Lerp(6f, 150f - swing, up));
            p.root.position = p.pos + Vector3.up * (Mathf.Abs(Mathf.Sin(Time.time * 7f + p.phase)) * 0.12f * up);
        }

        void Rest(Person p)
        {
            p.armR.localRotation = Quaternion.Euler(0f, 0f, 6f);
            p.armL.localRotation = Quaternion.Euler(0f, 0f, -6f);
            p.root.position = p.pos;
        }
    }
}
