using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DekotoraLegend
{
    /// <summary>
    /// 電飾が路面を照らす光。トラックの真下の路面に板を置き、電飾の光の色を加算で重ねる（Dekotora/GroundGlow）。
    /// 暗い路面は本物の光（点光源）をあまり返さないので、光の「たまり」を描き足して、色が路面に落ちて見えるようにする。
    ///   ・車体下のネオン：車体のまわりに、ネオンの色がにじみ出る
    ///   ・左右の電飾：車体の横の路面に、電球の色（アンバー・虹色など）
    ///   ・後ろの電飾：後ろの路面に、赤
    /// 色と強さは、電飾の点光源（TruckController の DecoLights）から毎フレーム読む。
    /// なので、点灯パターン・虹色・故障・パーツの明るさ・ネオンの色の変更に、そのまま合う。
    /// 昼は路面が明るいので弱め、雨の路面では少し強める。
    /// </summary>
    public class GroundGlow : MonoBehaviour
    {
        /// <summary>全体の強さ（見た目の調整用）。</summary>
        public static float Strength = 1f;
        /// <summary>昼（明るさ 1）のときの強さの割合。</summary>
        public static float DayFactor = 0.15f;
        /// <summary>路面が濡れているとき（Wetness 1）に足す割合。</summary>
        public static float WetBoost = 0.6f;

        /// <summary>光のたまり 1 つ：もとの点光源と、トラックから見た位置・大きさ（m）・強さ。</summary>
        struct Pool
        {
            public Light light;
            public float baseIntensity;
            public Vector2 center, size;
            public float strength;
        }

        // DecoLights の子の順番（TruckController.AddGlow の順）：0 左・1 右・2 車体の下（ネオン）・3 後ろ
        static readonly Vector2[] Centers = { new Vector2(-1.9f, -1.0f), new Vector2(1.9f, -1.0f), new Vector2(0f, -1.0f), new Vector2(0f, -7.2f) };
        static readonly Vector2[] Sizes = { new Vector2(3.2f, 10.5f), new Vector2(3.2f, 10.5f), new Vector2(5.0f, 12.5f), new Vector2(4.0f, 3.2f) };
        static readonly float[] Strengths = { 0.3f, 0.3f, 0.6f, 0.35f };

        TruckController truck;
        GameObject decoLights;
        Pool[] pools;
        Mesh mesh;
        Renderer rend;
        readonly List<Color> colors = new List<Color>();
        readonly RaycastHit[] hits = new RaycastHit[8];
        static Shader shader;

        /// <summary>トラックに付ける。decoLights は電飾の点光源の親（子の順番は TruckController.AddGlow の順）。</summary>
        public static GroundGlow Attach(TruckController truck, GameObject decoLights)
        {
            if (truck == null || decoLights == null) return null;
            if (shader == null)
            {
                shader = Shader.Find("Dekotora/GroundGlow");
                if (shader == null) shader = Resources.Load<Shader>("Shaders/GroundGlow");
            }
            if (shader == null || !shader.isSupported) return null;

            GameObject go = new GameObject("GroundGlow");
            go.transform.SetParent(truck.transform, false);
            go.layer = NightVisuals.TruckLayer;   // トラックの反射プローブには写さない（ミラーには写る）
            GroundGlow g = go.AddComponent<GroundGlow>();
            g.truck = truck;
            g.decoLights = decoLights;
            g.Build();
            return g;
        }

        void Build()
        {
            int n = Mathf.Min(decoLights.transform.childCount, Centers.Length);
            pools = new Pool[n];
            List<Vector3> v = new List<Vector3>();
            List<Vector2> uv = new List<Vector2>();
            List<int> tri = new List<int>();
            for (int i = 0; i < n; i++)
            {
                Light l = decoLights.transform.GetChild(i).GetComponent<Light>();
                pools[i] = new Pool { light = l, baseIntensity = l != null ? Mathf.Max(0.01f, l.intensity) : 1f, center = Centers[i], size = Sizes[i], strength = Strengths[i] };
                Vector2 c = Centers[i], h = Sizes[i] * 0.5f;
                int b = v.Count;
                v.Add(new Vector3(c.x - h.x, 0f, c.y - h.y)); uv.Add(new Vector2(0f, 0f));
                v.Add(new Vector3(c.x + h.x, 0f, c.y - h.y)); uv.Add(new Vector2(1f, 0f));
                v.Add(new Vector3(c.x + h.x, 0f, c.y + h.y)); uv.Add(new Vector2(1f, 1f));
                v.Add(new Vector3(c.x - h.x, 0f, c.y + h.y)); uv.Add(new Vector2(0f, 1f));
                tri.Add(b); tri.Add(b + 2); tri.Add(b + 1);
                tri.Add(b); tri.Add(b + 3); tri.Add(b + 2);
                for (int k = 0; k < 4; k++) colors.Add(Color.clear);
            }
            mesh = new Mesh { name = "GroundGlow" };
            mesh.MarkDynamic();
            mesh.SetVertices(v);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(tri, 0);
            mesh.bounds = new Bounds(new Vector3(0f, 0f, -2f), new Vector3(10f, 2f, 18f));

            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(shader) { name = "GroundGlow" };
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            rend = mr;
        }

        void LateUpdate()
        {
            if (truck == null || pools == null) return;
            bool on = decoLights != null && decoLights.activeInHierarchy;
            Vector3 point, normal;
            if (!on || !FindGround(out point, out normal))
            {
                if (rend.enabled) rend.enabled = false;
                return;
            }
            if (!rend.enabled) rend.enabled = true;

            // 路面のすぐ上に、路面の傾きに合わせて置く（トラックが傾いても光は路面に沿う）
            Vector3 fwd = Vector3.ProjectOnPlane(truck.transform.forward, normal);
            if (fwd.sqrMagnitude < 1e-4f) fwd = truck.transform.forward;
            Vector3 center = truck.transform.position;
            center -= normal * Vector3.Dot(center - point, normal);   // トラックの真下の路面の高さへ
            transform.SetPositionAndRotation(center + normal * 0.03f, Quaternion.LookRotation(fwd, normal));

            float k = Strength * Mathf.Lerp(1f, DayFactor, NightVisuals.Daylight) * (1f + WetBoost * NightVisuals.Wetness);
            for (int i = 0; i < pools.Length; i++)
            {
                Light l = pools[i].light;
                Color c = Color.clear;
                if (l != null && l.enabled && l.gameObject.activeInHierarchy)
                {
                    float level = Mathf.Clamp(l.intensity / pools[i].baseIntensity, 0f, 2f);
                    c = l.color;
                    c.a = pools[i].strength * level * k;
                }
                for (int v = 0; v < 4; v++) colors[i * 4 + v] = c;
            }
            mesh.SetColors(colors);
        }

        /// <summary>トラックの真下の路面（自分の当たり判定は飛ばす）。</summary>
        bool FindGround(out Vector3 point, out Vector3 normal)
        {
            point = Vector3.zero;
            normal = Vector3.up;
            Vector3 from = truck.transform.position + Vector3.up * 2f;
            int count = Physics.RaycastNonAlloc(from, Vector3.down, hits, 6f, ~(1 << NightVisuals.TruckLayer), QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                if (truck.Body != null && hits[i].rigidbody == truck.Body) continue;
                if (hits[i].distance < best)
                {
                    best = hits[i].distance;
                    point = hits[i].point;
                    normal = hits[i].normal;
                    found = true;
                }
            }
            return found;
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (rend != null && rend.sharedMaterial != null) Destroy(rend.sharedMaterial);
        }
    }
}
