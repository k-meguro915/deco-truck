using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// ショップでトラックを見せる場所の1つ（ショールーム・駐車場・商店街・港など）。場所のオブジェクトの一番上に付ける。
    /// 場所どうしはシーンの中で遠く離して置き、選んだ場所だけを表示する（ShopEnvironment）。
    /// 空・光・霧などは環境プリセット（EnvironmentPreset）でかける。屋内はこの場所のプリセット、
    /// 屋外は時間帯のプリセット（朝・昼・夕方・夜）で、この場所だけ別のものにしたい時間帯は timeOverrides に入れる。
    /// 明かり（街灯などのライトと、光る材質）はプリセットの「街の明かり」に合わせて強さを変える。材質は書き換えず、描画ごとの値で変える。
    /// </summary>
    public class ShopSpot : MonoBehaviour
    {
        [Tooltip("ボタンなどに出す名前")]
        public string displayName = "撮影場所";
        [Tooltip("トラックを止める位置と向き")]
        public Transform truckSpot;
        [Tooltip("屋内（時間帯を変えられない。空・太陽を使わない）")]
        public bool indoor;
        [Tooltip("はじめて選んだときの時間帯")]
        public TimeOfDay.Mode defaultTime = TimeOfDay.Mode.Night;
        [Tooltip("カメラが映す一番遠い距離（ほかの場所が映らない長さにする）")]
        public float farClip = 1200f;

        [Header("環境プリセット")]
        [Tooltip("屋内のときのプリセット")]
        public EnvironmentPreset indoorPreset;
        [Tooltip("屋外：この場所だけ別にしたい時間帯のプリセット（朝・昼・夕方・夜 の順。空ならふつうの時間帯のプリセット）")]
        public EnvironmentPreset[] timeOverrides = new EnvironmentPreset[4];

        readonly List<Light> lamps = new List<Light>();
        readonly List<Renderer> glow = new List<Renderer>();
        readonly Dictionary<Renderer, Color[]> glowBase = new Dictionary<Renderer, Color[]>();
        readonly Dictionary<Light, Color> lampColor = new Dictionary<Light, Color>();   // 街灯のライト → 作ったときの色
        readonly HashSet<Renderer> lampGlow = new HashSet<Renderer>();                  // 街灯の光る頭
        MaterialPropertyBlock block;
        bool collected;

        /// <summary>この場所と時間帯で使うプリセット。</summary>
        public EnvironmentPreset PresetFor(TimeOfDay.Mode m)
        {
            if (indoor) return indoorPreset != null ? indoorPreset : EnvironmentCatalog.Get(EnvironmentCatalog.IndoorShowroom);
            int i = (int)m;
            if (timeOverrides != null && i < timeOverrides.Length && timeOverrides[i] != null) return timeOverrides[i];
            return EnvironmentCatalog.ForTime(m);
        }

        /// <summary>トラックを止める位置（無ければこの場所の原点）。</summary>
        public Transform Spot { get { return truckSpot != null ? truckSpot : transform; } }

        /// <summary>
        /// 明かりの強さ（1：夜。0.3 以下で街灯などのライトを消す）。光る材質は強さに合わせて暗くする。
        /// 街灯（StreetLight.IsLamp）は、今の環境の街灯の色（StreetLight）も混ぜる。
        /// </summary>
        public void SetLights(float level)
        {
            Collect();
            foreach (Light l in lamps)
            {
                if (l == null) continue;
                l.enabled = level > 0.3f;
                Color c;
                if (lampColor.TryGetValue(l, out c)) l.color = StreetLight.TintLight(c);
            }
            if (block == null) block = new MaterialPropertyBlock();
            foreach (Renderer r in glow)
            {
                if (r == null) continue;
                Color[] b = glowBase[r];
                for (int i = 0; i < b.Length; i++)
                {
                    if (b[i].maxColorComponent <= 0f) continue;
                    r.GetPropertyBlock(block, i);
                    block.SetColor("_EmissionColor", (lampGlow.Contains(r) ? StreetLight.TintEmission(b[i]) : b[i]) * level);
                    r.SetPropertyBlock(block, i);
                }
            }
        }

        /// <summary>この場所のライト（太陽のような平行光は除く）と、光る材質を使っている物を集める。</summary>
        void Collect()
        {
            if (collected) return;
            collected = true;
            foreach (Light l in GetComponentsInChildren<Light>(true))
            {
                if (l.type == LightType.Directional) continue;
                lamps.Add(l);
                if (StreetLight.IsLamp(l.transform)) lampColor[l] = l.color;
            }
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                Color[] b = new Color[mats.Length];
                bool any = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material m = mats[i];
                    if (m == null || !m.HasProperty("_EmissionColor") || !m.IsKeywordEnabled("_EMISSION")) continue;
                    b[i] = m.GetColor("_EmissionColor");
                    any = true;
                }
                if (!any) continue;
                glow.Add(r);
                if (StreetLight.IsLamp(r.transform)) lampGlow.Add(r);
                glowBase[r] = b;
            }
        }
    }
}
