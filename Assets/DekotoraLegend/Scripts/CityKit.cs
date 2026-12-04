using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// Blender で作った道路・街の部品（Resources/CityKit.fbx）を置く。
    /// 部品：KitPierColumn / KitPierCap / KitPier / KitLampDouble / KitStreetLamp / KitDenchu / KitTree
    /// FBX が無いときは Ready が false になり、呼ぶ側は今までの箱で代わりに作る。
    /// </summary>
    public static class CityKit
    {
        static GameObject kit;
        static bool tried;
        static readonly Dictionary<string, Transform> parts = new Dictionary<string, Transform>();
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        public static bool Ready
        {
            get
            {
                if (!tried)
                {
                    tried = true;
                    kit = Resources.Load<GameObject>("CityKit");
                    if (kit != null)
                        foreach (Transform t in kit.GetComponentsInChildren<Transform>(true))
                            if (t.GetComponent<MeshFilter>() != null) parts[t.name] = t;
                }
                return kit != null;
            }
        }

        /// <summary>部品の材質を、ゲーム側の材質に差し替える（concrete などを渡す）。</summary>
        public static void SetMaterial(string kitName, Material m)
        {
            if (m != null) mats[kitName] = m;
        }

        static Material Mat(string name)
        {
            Material m;
            string key = name;
            int sp = key.IndexOf(' ');
            if (sp > 0) key = key.Substring(0, sp);
            if (mats.TryGetValue(key, out m) && m != null) return m;
            switch (key)
            {
                case "Kit_Concrete": m = Prim.Mat(new Color(0.5f, 0.5f, 0.49f), 0f, 0f, 0.2f); break;
                case "Kit_ConcreteDark": m = Prim.Mat(new Color(0.3f, 0.3f, 0.31f), 0f, 0f, 0.2f); break;
                case "Kit_Steel": m = Prim.Mat(new Color(0.42f, 0.44f, 0.46f), 0f, 0.7f, 0.5f); break;
                case "Kit_Galv":
                    m = new Material(Prim.Mat(new Color(0.6f, 0.61f, 0.6f), 0f, 0.85f, 0.55f));
                    InteriorSurfaces.Apply(m, InteriorSurfaces.Kind.Plastic, 0.15f);
                    InteriorSurfaces.ApplyGrime(m, 0.4f);
                    break;
                case "Kit_Lamp": m = Prim.Mat(new Color(1f, 0.92f, 0.75f), 5f); break;
                case "Kit_Bark":
                    m = new Material(Prim.Mat(new Color(0.2f, 0.16f, 0.12f), 0f, 0f, 0.1f));
                    InteriorSurfaces.Apply(m, InteriorSurfaces.Kind.Leather, 1f);
                    m.mainTextureScale = new Vector2(3f, 3f);
                    break;
                case "Kit_Leaf":
                    m = new Material(Prim.Mat(new Color(0.15f, 0.27f, 0.09f), 0f, 0f, 0.25f));
                    InteriorSurfaces.Apply(m, InteriorSurfaces.Kind.Velour, 1.6f);
                    m.mainTextureScale = new Vector2(1.5f, 1.5f);
                    InteriorSurfaces.ApplyGrime(m, 0.6f);
                    break;
                case "Kit_Black": m = Prim.Mat(new Color(0.04f, 0.04f, 0.045f), 0f, 0.1f, 0.4f); break;
                case "Kit_Insulator": m = Prim.Mat(new Color(0.75f, 0.72f, 0.66f), 0f, 0f, 0.75f); break;
                case "Kit_Sign": m = Prim.Mat(new Color(0.9f, 0.8f, 0.15f), 0f, 0f, 0.4f); break;
                case "Kit_SignBlue": m = Prim.Mat(new Color(0.08f, 0.25f, 0.62f), 0f, 0f, 0.4f); break;
                default: m = Prim.Mat(new Color(0.5f, 0.5f, 0.5f), 0f, 0f, 0.3f); break;
            }
            m.enableInstancing = true;
            mats[key] = m;
            return m;
        }

        /// <summary>部品を置く。pos は足元（ワールド）、scale は部品の向きでの伸ばし方。</summary>
        public static GameObject Place(string part, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            if (!Ready) return null;
            Transform src;
            if (!parts.TryGetValue(part, out src)) return null;
            GameObject go = new GameObject(part);
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            go.transform.rotation = rot * src.localRotation;
            Mesh mesh = src.GetComponent<MeshFilter>().sharedMesh;
            if ((scale - Vector3.one).sqrMagnitude > 1e-4f)
            {
                // 伸ばした部品は、形そのものを伸ばして UV を付け直す（模様が縦に流れないように）
                Vector3 q = new Vector3(Mathf.Round(scale.x * 4f) / 4f, Mathf.Round(scale.y * 4f) / 4f, Mathf.Round(scale.z * 4f) / 4f);
                mesh = Scaled(part, mesh, Vector3.Scale(q, src.localScale), src.localRotation);
                go.transform.rotation = rot;
                go.transform.localScale = Vector3.one;
            }
            else go.transform.localScale = src.localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            Material[] sm = src.GetComponent<MeshRenderer>().sharedMaterials;
            Material[] mm = new Material[sm.Length];
            for (int i = 0; i < sm.Length; i++) mm[i] = Mat(sm[i] != null ? sm[i].name : "");
            r.sharedMaterials = mm;
            return go;
        }

        static readonly Dictionary<string, Mesh> scaled = new Dictionary<string, Mesh>();

        static Mesh Scaled(string part, Mesh src, Vector3 sc, Quaternion srcRot)
        {
            string key = part + sc.ToString("F2");
            Mesh m;
            if (scaled.TryGetValue(key, out m) && m != null) return m;
            Vector3[] v = src.vertices, n = src.normals;
            Vector2[] uv = new Vector2[v.Length];
            Vector3 inv = new Vector3(1f / Mathf.Max(1e-4f, sc.x), 1f / Mathf.Max(1e-4f, sc.y), 1f / Mathf.Max(1e-4f, sc.z));
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = srcRot * Vector3.Scale(v[i], sc);
                Vector3 nn = (srcRot * Vector3.Scale(n[i], inv)).normalized;
                v[i] = p;
                n[i] = nn;
                float ax = Mathf.Abs(nn.x), ay = Mathf.Abs(nn.y), az = Mathf.Abs(nn.z);
                uv[i] = ax >= ay && ax >= az ? new Vector2(p.z, p.y) : (ay >= az ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y));
            }
            m = new Mesh();
            m.name = key;
            if (v.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = v;
            m.normals = n;
            m.uv = uv;
            m.subMeshCount = src.subMeshCount;
            for (int i = 0; i < src.subMeshCount; i++) m.SetTriangles(src.GetTriangles(i), i);
            m.RecalculateTangents();
            m.RecalculateBounds();
            scaled[key] = m;
            return m;
        }

        /// <summary>電線：2点の間にたるんだ細い線を張る（4本）。</summary>
        public static void Wires(Transform parent, Vector3 a, Vector3 b, Vector3 right, Material m, List<Vector3> v, List<int> t)
        {
            float len = Vector3.Distance(a, b);
            if (len < 1f) return;
            float[] offs = { -0.78f, -0.25f, 0.25f, 0.78f };
            float[] ys = { 11.35f, 11.35f, 11.35f, 10.35f };
            for (int w = 0; w < 4; w++)
            {
                Vector3 p0 = a + right * offs[w] + Vector3.up * ys[w], p1 = b + right * offs[w] + Vector3.up * ys[w];
                int segs = 10;
                for (int i = 0; i < segs; i++)
                {
                    float t0 = (float)i / segs, t1 = (float)(i + 1) / segs;
                    Vector3 q0 = Vector3.Lerp(p0, p1, t0) + Vector3.down * (len * 0.025f * 4f * t0 * (1f - t0));
                    Vector3 q1 = Vector3.Lerp(p0, p1, t1) + Vector3.down * (len * 0.025f * 4f * t1 * (1f - t1));
                    Vector3 d = (q1 - q0).normalized;
                    Vector3 s1 = Vector3.Cross(d, Vector3.up).normalized * 0.012f, s2 = Vector3.up * 0.012f;
                    int k = v.Count;
                    v.Add(q0 - s1); v.Add(q0 + s1); v.Add(q1 + s1); v.Add(q1 - s1);
                    v.Add(q0 - s2); v.Add(q0 + s2); v.Add(q1 + s2); v.Add(q1 - s2);
                    t.Add(k); t.Add(k + 1); t.Add(k + 2); t.Add(k); t.Add(k + 2); t.Add(k + 3);
                    t.Add(k + 4); t.Add(k + 5); t.Add(k + 6); t.Add(k + 4); t.Add(k + 6); t.Add(k + 7);
                    t.Add(k); t.Add(k + 2); t.Add(k + 1); t.Add(k); t.Add(k + 3); t.Add(k + 2);          // 裏からも見えるように
                    t.Add(k + 4); t.Add(k + 6); t.Add(k + 5); t.Add(k + 4); t.Add(k + 7); t.Add(k + 6);
                }
            }
        }
    }
}
