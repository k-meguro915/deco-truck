using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 街の明かり（窓・看板・街灯）の明るさを、環境プリセットの cityLights に合わせる。トラックの電飾はそのまま。
    /// 材質（アセットや、ほかのシーンと共有している材質）は書き換えず、光る材質だけこの場で複製して、複製の光り方を変える。
    /// 複製は街の根っこ（root）に付くこの部品が持ち、根っこが消えるときに一緒に消す。
    /// 街灯（StreetLight.IsLamp）は、光と光る頭に街灯の色（StreetLight）も混ぜる。街灯の頭は別に複製するので、同じ材質の看板の色は変わらない。
    /// </summary>
    [DisallowMultipleComponent]
    public class CityLights : MonoBehaviour
    {
        /// <summary>これより暗いときは街灯のライトを消す。</summary>
        public const float LampThreshold = 0.3f;

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        readonly Dictionary<Material, Material> clones = new Dictionary<Material, Material>();      // 元の材質 → 複製
        readonly Dictionary<Material, Material> lampClones = new Dictionary<Material, Material>();  // 元の材質 → 街灯の頭用の複製
        readonly HashSet<Material> lampMats = new HashSet<Material>();                             // 街灯の頭用の複製
        readonly Dictionary<Light, Color> baseColor = new Dictionary<Light, Color>();               // 街灯のライト → 元の色
        readonly Dictionary<Material, Color> baseEmission = new Dictionary<Material, Color>();      // 複製 → 元の光の色
        readonly Dictionary<Light, bool> baseLight = new Dictionary<Light, bool>();                 // ライト → 元の点灯
        readonly List<Material> active = new List<Material>();   // いま街で使っている複製（SetLevel で変える）
        readonly List<Light> lamps = new List<Light>();          // 街灯などのライト（SetLevel で点け消しする）

        /// <summary>今の明るさの倍率（夜 1、昼 0.05 など）。</summary>
        public float Level { get; private set; } = 1f;

        /// <summary>root の下の街の明かりを level 倍にする（keep の下は触らない）。root に付いた部品を返す。</summary>
        public static CityLights Apply(Transform root, float level, params Transform[] keep)
        {
            if (root == null) return null;
            CityLights c = root.GetComponent<CityLights>();
            if (c == null) c = root.gameObject.AddComponent<CityLights>();
            c.Set(level, keep);
            return c;
        }

        /// <summary>街の中を調べ直して（新しく置かれたものも含めて）、明るさを level 倍にする。</summary>
        public void Set(float level, params Transform[] keep)
        {
            active.Clear();
            lamps.Clear();
            HashSet<Material> seen = new HashSet<Material>();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                if (IsUnder(r.transform, keep)) continue;
                bool lamp = StreetLight.IsLamp(r.transform);
                Material[] mats = r.sharedMaterials;
                bool swapped = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = Runtime(mats[i], lamp);
                    if (m == null) continue;
                    if (m != mats[i]) { mats[i] = m; swapped = true; }
                    if (seen.Add(m)) active.Add(m);
                }
                if (swapped) r.sharedMaterials = mats;
            }
            foreach (Light l in GetComponentsInChildren<Light>(true))
            {
                if (l.type == LightType.Directional || IsUnder(l.transform, keep)) continue;
                if (!baseLight.ContainsKey(l)) baseLight[l] = l.enabled;
                if (!baseColor.ContainsKey(l)) baseColor[l] = l.color;
                lamps.Add(l);
            }
            SetLevel(level);
        }

        /// <summary>
        /// 前に調べた街の明かりの明るさだけを変える（調べ直さないので軽い。時間帯が移り変わる途中で毎フレーム呼べる）。
        /// </summary>
        public void SetLevel(float level)
        {
            Level = level;
            foreach (Material m in active)
            {
                if (m == null) continue;
                Color b = baseEmission[m];
                if (lampMats.Contains(m)) b = StreetLight.TintEmission(b);
                m.SetColor(EmissionId, b * level);
            }
            bool on = level > LampThreshold;
            foreach (Light l in lamps)
            {
                if (l == null) continue;
                l.enabled = baseLight[l] && on;
                if (StreetLight.IsLamp(l.transform)) l.color = StreetLight.TintLight(baseColor[l]);
            }
            HighwayStreamer.LampsOn = on;
            LampGlow.SetLevel(level);   // 照明灯の光の玉
        }

        /// <summary>光り方を変えてよい複製（光らない材質なら null）。</summary>
        Material Runtime(Material m, bool lamp)
        {
            if (m == null) return null;
            if (baseEmission.ContainsKey(m))
            {
                if (lampMats.Contains(m) == lamp) return m;   // もう複製したもの
                // 街灯とそれ以外で同じ複製を使っていたら、元の材質から複製し直す
                foreach (KeyValuePair<Material, Material> kv in lamp ? clones : lampClones)
                    if (kv.Value == m) { m = kv.Key; break; }
            }
            Dictionary<Material, Material> table = lamp ? lampClones : clones;
            Material copy;
            if (table.TryGetValue(m, out copy)) return copy;
            if (!m.HasProperty(EmissionId) || !m.IsKeywordEnabled("_EMISSION")) return null;
            copy = new Material(m);
            copy.name = m.name + (lamp ? " (街灯)" : " (街の明かり)");
            table[m] = copy;
            if (lamp) lampMats.Add(copy);
            baseEmission[copy] = m.GetColor(EmissionId);
            return copy;
        }

        static bool IsUnder(Transform t, Transform[] roots)
        {
            if (roots == null) return false;
            foreach (Transform r in roots)
                if (r != null && (t == r || t.IsChildOf(r))) return true;
            return false;
        }

        void OnDestroy()
        {
            foreach (Material m in clones.Values) if (m != null) Destroy(m);
            foreach (Material m in lampClones.Values) if (m != null) Destroy(m);
            clones.Clear();
            lampClones.Clear();
            lampMats.Clear();
            baseColor.Clear();
            baseEmission.Clear();
            baseLight.Clear();
            active.Clear();
            lamps.Clear();
            HighwayStreamer.LampsOn = true;
        }
    }
}
