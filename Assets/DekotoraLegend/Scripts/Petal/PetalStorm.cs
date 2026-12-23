using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 舞い上がる花びらの絵（得点には関わらない）。
    ///   ・Wake：走った風で、トラックの両わきと後ろに舞い上がる。速いほど濃く、高くなる
    ///   ・Finale：ゴールの大鳥居で、道いっぱいに噴き上がる
    ///   ・木からひらひら落ちる花びら（カメラのまわりだけ）
    /// </summary>
    public class PetalStorm : MonoBehaviour
    {
        // ---- 調整 ----
        const float WakePerSecond = 1000f;    // 80km/h のとき、画面に出す花びら
        const float FinalePerSecond = 1700f;
        const float FallPerSecond = 45f;

        TruckController truck;
        Transform cam;
        ParticleSystem[] fly;
        ParticleSystem fall;
        float wakeDebt;
        int turn;

        public static PetalStorm Create(Transform parent, TruckController truck, Camera cam)
        {
            GameObject go = new GameObject("PetalStorm");
            go.transform.SetParent(parent, false);
            PetalStorm s = go.AddComponent<PetalStorm>();
            s.truck = truck;
            s.cam = cam.transform;
            PetalMesh shape = new PetalMesh();
            shape.Petal(Vector3.zero, Quaternion.identity, 1f);
            Mesh petal = shape.ToMesh("Petal");
            Material pink = PetalMesh.DoubleSided(new Color(1f, 0.5f, 0.68f), 0.75f), pale = PetalMesh.DoubleSided(new Color(1f, 0.8f, 0.88f), 0.7f);
            s.fly = new[] { s.Make("FlyPink", petal, pink, 3500), s.Make("FlyPale", petal, pale, 3500) };
            s.fall = s.Make("Fall", petal, pale, 500);
            s.SetupFall();
            return s;
        }

        ParticleSystem Make(string name, Mesh mesh, Material mat, int max)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.13f;
            main.startSpeed = 0f;
            main.startRotation3D = true;
            var em = ps.emission;
            em.enabled = false;
            var sh = ps.shape;
            sh.enabled = false;
            var drag = ps.limitVelocityOverLifetime;   // 勢いよく出て、しばらくトラックと一緒に流れてから、ふわりと漂う
            drag.enabled = true;
            drag.limit = 1.3f;
            drag.dampen = 0.025f;
            var noise = ps.noise;                      // 風の渦
            noise.enabled = true;
            noise.strength = 1.1f;
            noise.frequency = 0.22f;
            noise.scrollSpeed = 0.5f;
            noise.quality = ParticleSystemNoiseQuality.Medium;
            var spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-4f, 4f);
            spin.y = new ParticleSystem.MinMaxCurve(-3f, 3f);
            spin.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.1f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = mesh;
            r.alignment = ParticleSystemRenderSpace.World;
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        void SetupFall()
        {
            var main = fall.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.15f);
            main.gravityModifier = 0.05f;
            float turnAll = Mathf.PI * 2f;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, turnAll);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, turnAll);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, turnAll);
            var em = fall.emission;
            em.enabled = true;
            em.rateOverTime = FallPerSecond;
            var sh = fall.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(34f, 5f, 50f);
        }

        void LateUpdate()
        {
            Vector3 ahead = cam.forward;
            ahead.y = 0f;
            fall.transform.SetPositionAndRotation(cam.position + ahead.normalized * 24f + Vector3.up * 2f, Quaternion.Euler(0f, cam.eulerAngles.y, 0f));
        }

        /// <summary>走った風で舞う花びら。power は PetalRules.Power。</summary>
        public void Wake(float power, float dt)
        {
            wakeDebt = Mathf.Min(60f, wakeDebt + WakePerSecond * power * dt);
            Transform t = truck.transform;
            for (; wakeDebt >= 1f; wakeDebt -= 1f)
            {
                float dir = Random.value < 0.5f ? 1f : -1f;
                Vector3 p = t.TransformPoint(new Vector3(dir * Random.Range(1f, 1.9f), Random.Range(0.1f, 0.9f), Random.Range(-5.5f, 5f)));
                Vector3 v = t.right * (dir * Random.Range(0.5f, 4f) * Mathf.Max(0.5f, power)) + Vector3.up * Random.Range(1f, 5.5f) * power + truck.Body.linearVelocity * Random.Range(0.5f, 1.1f);
                Emit(p, v, Random.Range(1.8f, 3.4f));
            }
        }

        /// <summary>ゴール：大鳥居の両わきから、道いっぱいに噴き上がる。seconds のあいだ続く。</summary>
        public void Finale(Vector3 at, Vector3 right, float seconds)
        {
            finaleAt = at;
            finaleRight = right;
            finaleUntil = Time.time + seconds;
        }

        Vector3 finaleAt, finaleRight;
        float finaleUntil;

        void Update()
        {
            if (Time.time >= finaleUntil) return;
            int n = Mathf.Min(60, Mathf.CeilToInt(FinalePerSecond * Time.deltaTime));
            Vector3 ahead = Vector3.Cross(finaleRight, Vector3.up);
            for (int i = 0; i < n; i++)
            {
                float side = Random.value < 0.5f ? -1f : 1f;
                Emit(finaleAt + finaleRight * (side * Random.Range(4.5f, 7f)) + ahead * Random.Range(-2f, 45f) + Vector3.up * 0.3f,
                    finaleRight * (-side * Random.Range(1f, 5f)) + Vector3.up * Random.Range(6f, 15f) + ahead * Random.Range(0f, 9f), Random.Range(3f, 5f));
            }
        }

        void Emit(Vector3 p, Vector3 v, float life)
        {
            ParticleSystem.EmitParams e = new ParticleSystem.EmitParams
            {
                position = p,
                velocity = v,
                startLifetime = life,
                startSize = Random.Range(0.13f, 0.27f),
                rotation3D = new Vector3(Random.value, Random.value, Random.value) * 360f,
            };
            fly[turn++ % 2].Emit(e, 1);
        }
    }
}
