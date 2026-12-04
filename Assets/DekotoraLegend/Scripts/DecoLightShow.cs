using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 電飾の点灯パターン（流れる・点滅・交互など）と、損傷で球が切れたりちらついたりする表現。
    /// 球の材質は TruckStyler が DecoBulb シェーダーで作り、ここで毎フレーム値を渡す。
    /// 周りを照らす光（大型ライト・電飾の Light）も、パターンと損傷に合わせて明るさを変える。
    /// </summary>
    public class DecoLightShow : MonoBehaviour
    {
        public static readonly string[] PatternNames = { "常時点灯", "流れる", "点滅", "交互", "ゆらめき", "きらめき" };

        TruckController truck;
        TruckStyler styler;
        Light[] lights;
        float[] baseIntensity;

        /// <summary>今の点灯パターン（見た目の設定 TruckLook.lightPattern。ガレージと L キーで変わる）</summary>
        public int Pattern { get { return styler != null && styler.Current != null ? styler.Current.lightPattern : 0; } }

        static Shader shader;

        /// <summary>電飾の球の材質（DecoBulb シェーダー）を作る。シェーダーが無いときは普通の光る材質。</summary>
        public static Material NewBulbMaterial(Color color, float strength)
        {
            if (shader == null)
            {
                shader = Shader.Find("Dekotora/DecoBulb");
                if (shader == null) shader = Resources.Load<Shader>("Shaders/DecoBulb");
            }
            if (shader == null || !shader.isSupported) return new Material(Prim.Mat(color, strength));
            Material m = new Material(shader);
            m.SetColor("_BaseColor", color);
            m.SetColor("_EmissionColor", color * strength);
            return m;
        }

        /// <summary>電球ごとの値（DecoBulb シェーダー用の2つ目のUV）。Blender 側の BulbData と同じ決め方。</summary>
        public static Vector2 BulbData(Vector3 c, int parity)
        {
            float flow = (5.3f - c.z) + Mathf.Abs(c.x) * 0.8f;
            float rnd = Mathf.Repeat(Mathf.Sin(c.x * 12.9898f + c.y * 78.233f + c.z * 37.719f) * 43758.5453f, 1f);
            return new Vector2(flow, rnd + 2f * (parity & 1));
        }

        public static DecoLightShow Attach(TruckController truck, TruckStyler styler)
        {
            DecoLightShow s = truck.gameObject.AddComponent<DecoLightShow>();
            s.truck = truck;
            s.styler = styler;
            return s;
        }

        void CacheLights()
        {
            GameObject d = truck.DecoLights;
            if (d == null) { lights = new Light[0]; baseIntensity = new float[0]; return; }
            lights = d.GetComponentsInChildren<Light>(true);
            baseIntensity = new float[lights.Length];
            for (int i = 0; i < lights.Length; i++) baseIntensity[i] = lights[i].intensity;
        }

        void Update()
        {
            float t = Time.unscaledTime;
            Shader.SetGlobalFloat("_DekoTime", t);
            float damage = truck != null && truck.State != null ? Mathf.Clamp01(truck.State.damage / 100f) : 0f;

            Material[] mats = styler != null ? styler.BulbMaterials : null;
            if (mats != null)
            {
                foreach (Material m in mats)
                {
                    if (m == null) continue;
                    m.SetFloat("_DekoPattern", Pattern);
                    m.SetFloat("_DekoDamage", damage);
                }
            }

            // 周りを照らす光：パターン全体の明るさの平均に合わせる。壊れてくると、ときどき落ちる
            if (lights == null) CacheLights();
            float level = 1f;
            switch (Pattern)
            {
                case 1: level = 0.55f; break;
                case 2: level = Mathf.Repeat(t * 1.25f, 1f) < 0.55f ? 1f : 0.06f; break;
                case 3: level = 0.55f; break;
                case 4: level = 0.4f + 0.3f * Mathf.Sin(t * 2.6f); break;
                case 5: level = 0.6f; break;
            }
            level *= 1f - damage * 0.5f;
            float partGlow = truck != null ? truck.DecoGlowLight : 1f;   // ライト・電飾のパーツの設定
            if (damage > 0.5f && Mathf.PerlinNoise(t * 9f, 3.1f) < (damage - 0.5f) * 0.9f) level *= 0.1f;
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null) continue;
                // 3番目は車体下のネオンの光。電球のパターンには合わせず、故障の影響だけ受ける
                float lv = i == 2 ? 1f - damage * 0.5f : level;
                lights[i].intensity = baseIntensity[i] * lv * (i == 2 ? 1f : partGlow);
            }
        }
    }
}
