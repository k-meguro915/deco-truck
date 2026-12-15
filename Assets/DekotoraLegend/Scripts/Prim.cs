using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// プリミティブ（箱・円柱・球）とマテリアルを作るヘルパー。
    /// 仮の見た目はすべてここ経由で作る。
    /// </summary>
    public static class Prim
    {
        static Material template;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        static Material Template
        {
            get
            {
                if (template == null)
                {
                    // 使用中のレンダーパイプライン（URP / Built-in）の標準マテリアルを借りる
                    GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    template = tmp.GetComponent<MeshRenderer>().sharedMaterial;
                    tmp.SetActive(false);
                    Kill(tmp);
                }
                return template;
            }
        }

        public static void ClearCache()
        {
            cache.Clear();
            template = null;
        }

        public static Material Mat(Color color, float emission = 0f, float metallic = 0f, float smoothness = 0.3f)
        {
            string key = color.ToString("F3") + "|" + emission.ToString("F2") + "|" + metallic.ToString("F2") + "|" + smoothness.ToString("F2");
            Material m;
            if (cache.TryGetValue(key, out m) && m != null) return m;

            m = new Material(Template);
            m.color = color;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (emission > 0f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * emission);
            }
            cache[key] = m;
            return m;
        }

        /// <summary>車の塗装：下地（色・メタリック）の上に、透明なクリア層の強い艶を重ねる（URP の Complex Lit）。
        /// Complex Lit が無いときは普通の Lit で近い見た目にする。</summary>
        public static Material MatPaint(Color color, float metallic, float smoothness, float coatSmoothness)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Complex Lit");
            Material m = sh != null ? new Material(sh) : new Material(Template);
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", sh != null ? smoothness : coatSmoothness);
            if (sh != null && m.HasProperty("_ClearCoatMask"))
            {
                m.SetFloat("_ClearCoat", 1f);
                m.SetFloat("_ClearCoatMask", 1f);
                m.SetFloat("_ClearCoatSmoothness", coatSmoothness);
                m.EnableKeyword("_CLEARCOAT");
            }
            return m;
        }

        /// <summary>半透明のガラス。color の a が不透明度。URP の Lit を半透明モードにする。</summary>
        public static Material MatGlass(Color color, float smoothness = 0.95f)
        {
            Material m = new Material(Template);
            m.color = color;
            if (m.HasProperty("_Surface"))
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
                if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.DisableKeyword("_ALPHATEST_ON");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                m.SetShaderPassEnabled("DepthOnly", false);
                m.SetShaderPassEnabled("ShadowCaster", false);
            }
            else if (m.HasProperty("_Mode"))
            {
                // Built-in の Standard シェーダー
                m.SetFloat("_Mode", 3f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = 3000;
            }
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            return m;
        }

        /// <summary>テクスチャ付きマテリアル。emission > 0 なら自発光（emissionMap 省略時は同じ絵で光る）。</summary>
        public static Material MatTex(Texture tex, Color tint, float emission, float metallic, float smoothness, Texture emissionMap = null)
        {
            Material m = new Material(Template);
            m.color = tint;
            m.mainTexture = tex;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (emission > 0f && m.HasProperty("_EmissionColor"))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.white * emission);
                if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", emissionMap != null ? emissionMap : tex);
            }
            return m;
        }

        /// <summary>絵を貼る板。回転なしのとき、+Z 方向へ進む人から正しい向きで見える。</summary>
        public static GameObject Quad(string name, Transform parent, Vector3 localPos, Quaternion localRot, float width, float height, Material mat)
        {
            return Make(PrimitiveType.Quad, name, parent, localPos, localRot, new Vector3(width, height, 1f), mat, false);
        }

        /// <summary>ゲーム中は Destroy、エディター（シーンを組み立てるメニュー）では DestroyImmediate。</summary>
        static void Kill(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }

        static void StripCollider(GameObject go)
        {
            Collider c = go.GetComponent<Collider>();
            if (c != null)
            {
                c.enabled = false;
                Kill(c);
            }
        }

        static GameObject Make(PrimitiveType type, string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 scale, Material mat, bool collider)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            MeshRenderer r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            if (!collider) StripCollider(go);
            return go;
        }

        public static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat, bool collider = false)
        {
            return Make(PrimitiveType.Cube, name, parent, localPos, Quaternion.identity, size, mat, collider);
        }

        public static GameObject Box(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 size, Material mat, bool collider = false)
        {
            return Make(PrimitiveType.Cube, name, parent, localPos, localRot, size, mat, collider);
        }

        public static GameObject Sphere(string name, Transform parent, Vector3 localPos, float diameter, Material mat)
        {
            return Make(PrimitiveType.Sphere, name, parent, localPos, Quaternion.identity, Vector3.one * diameter, mat, false);
        }

        /// <summary>Y軸方向に立つ円柱（当たり判定なし）。</summary>
        public static GameObject Cylinder(string name, Transform parent, Vector3 localPos, float diameter, float height, Material mat)
        {
            return Make(PrimitiveType.Cylinder, name, parent, localPos, Quaternion.identity, new Vector3(diameter, height * 0.5f, diameter), mat, false);
        }

        /// <summary>
        /// 上面が a→b を通る板（道路・陸橋用）。長い板は chunk ごとに分割する。
        /// </summary>
        public static void Slab(string name, Transform parent, Vector3 a, Vector3 b, float width, float thickness, Material mat, bool collider, float extend = 0.15f, float chunk = 30f)
        {
            Vector3 dir = (b - a).normalized;
            a -= dir * extend;
            b += dir * extend;
            float len = Vector3.Distance(a, b);
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
            Vector3 up = rot * Vector3.up;
            int n = Mathf.Max(1, Mathf.CeilToInt(len / chunk));
            float seg = len / n;
            for (int i = 0; i < n; i++)
            {
                Vector3 mid = a + dir * (seg * (i + 0.5f));
                Vector3 center = mid - up * (thickness * 0.5f);
                // 継ぎ目のすき間を防ぐため、わずかに重ねる
                Box(name, parent, center, rot, new Vector3(width, thickness, seg + 0.05f), mat, collider);
            }
        }

        /// <summary>下端が a→b を通る壁（ガードレール・バリケード用）。Obstacle 付き。</summary>
        public static GameObject Rail(string name, Transform parent, Vector3 a, Vector3 b, Material mat, float height = 0.9f, float thickness = 0.4f)
        {
            Vector3 dir = (b - a).normalized;
            float len = Vector3.Distance(a, b);
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);
            Vector3 up = rot * Vector3.up;
            Vector3 center = (a + b) * 0.5f + up * (height * 0.5f);
            GameObject go = Box(name, parent, center, rot, new Vector3(thickness, height, len + thickness), mat, true);
            go.AddComponent<Obstacle>();
            return go;
        }
    }
}
