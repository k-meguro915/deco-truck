using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DekotoraLegend
{
    /// <summary>
    /// 夜に、トラックの前の路面だけを照らす光（前照灯の補助）。
    /// 前照灯そのものを強くすると、近い車の後ろが白く飛ぶ。そこで路面にだけ当たる光を、前の道の上から落とす。
    /// 路面の印は NightVisuals が付ける（RoadLightMask）。昼は消し、夕方は街灯が点くのに合わせて点ける。
    /// </summary>
    public class RoadBeam : MonoBehaviour
    {
        /// <summary>全体の強さ（調整用）。</summary>
        public static float Strength = 1f;

        /// <summary>夕方の強さ（夜を 1 として。まだ空が明るいので、夜より弱くてよい）。</summary>
        public static float DuskStrength = 0.4f;
        /// <summary>花びらの積もった路面に当てる強さ（夜の路面を 1 として。アスファルトよりずっと白いので、同じ強さだと白く飛ぶ）。</summary>
        public static float PaleStrength = 0.15f;

        const float NearIntensity = 340f, FarIntensity = 1000f;

        Light near, far;
        Light paleNear, paleFar;   // 白っぽい路面用（LightPaleRoad を呼んだときだけ）
        float frontZ, power = 1f;

        public static RoadBeam Attach(Transform truck, float frontZ)
        {
            GameObject go = new GameObject("RoadBeam");
            go.transform.SetParent(truck, false);
            RoadBeam b = go.AddComponent<RoadBeam>();
            b.frontZ = frontZ;
            b.near = b.Make("Near", 6f, 62f, 100f, 18f);
            b.far = b.Make("Far", 10f, 58f, 100f, 34f);
            b.Set(90f, 110f);
            return b;
        }

        /// <summary>白っぽい路面（花びらなど。印は PaleRoadLightMask）にも、弱めた光を当てる。</summary>
        public void LightPaleRoad()
        {
            if (paleNear != null) return;
            paleNear = MakePale(near);
            paleFar = MakePale(far);
        }

        Light MakePale(Light src)
        {
            Light l = Make(src.name + "Pale", src.transform.localPosition.y, src.transform.localEulerAngles.x, src.spotAngle, src.range);
            l.transform.localPosition = src.transform.localPosition;
            l.GetUniversalAdditionalLightData().renderingLayers = NightVisuals.PaleRoadLightMask;
            return l;
        }

        Light Make(string name, float height, float pitch, float angle, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, height, frontZ);
            go.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = angle;
            l.innerSpotAngle = 15f;
            l.range = range;
            l.color = new Color(1f, 0.95f, 0.85f);
            l.shadows = LightShadows.None;
            l.GetUniversalAdditionalLightData().renderingLayers = NightVisuals.RoadLightMask;
            return l;
        }

        /// <summary>付けているライトの部品に合わせる（intensity：明るさ、range：届く距離。大型電飾が 90・110）。</summary>
        public void Set(float intensity, float range)
        {
            power = intensity / 90f;
            float reach = Mathf.Clamp(range / 110f, 0.75f, 1.5f);
            near.transform.localPosition = new Vector3(0f, 6f, frontZ + 5f);
            far.transform.localPosition = new Vector3(0f, 10f, frontZ + 20f * reach);
            if (paleNear == null) return;
            paleNear.transform.localPosition = near.transform.localPosition;
            paleFar.transform.localPosition = far.transform.localPosition;
        }

        void LateUpdate()
        {
            // 夕方と朝は空の明るさが同じなので、空だけで決めると夕方もほとんど点かない。街灯が点く夕方だけ強くする
            float dark = Mathf.Clamp01(1f - NightVisuals.Daylight * 1.5f);
            float dusk = DuskStrength * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.6f, NightVisuals.CityLevel));
            float k = Strength * power * Mathf.Max(dark, dusk);
            bool on = k > 0.01f;
            near.enabled = on;
            far.enabled = on;
            near.intensity = NearIntensity * k;
            far.intensity = FarIntensity * k;
            if (paleNear == null) return;
            paleNear.enabled = on;
            paleFar.enabled = on;
            paleNear.intensity = near.intensity * PaleStrength;
            paleFar.intensity = far.intensity * PaleStrength;
        }
    }
}
