using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DekotoraLegend
{
    /// <summary>
    /// 照明灯の光の点。灯具の位置に、カメラの方を向く光の玉（LampGlow シェーダー）を置く。
    /// 遠くの照明灯は灯具の箱が 1 ピクセルより小さくなって消えてしまうので、光の玉は遠くでも数ピクセルの大きさを保ち、
    /// 照明灯の列が奥まで続いて見えるようにする。
    ///   LampGlow.Builder g = new LampGlow.Builder(); g.Add(灯具の位置, 色); … g.Build(親);
    /// 1 つの親につき 1 つのメッシュにまとめるので、数千個置いても描くのは 1 回。
    /// 明るさは CityLights.SetLevel が SetLevel で渡す（昼は消える）。位置は親から見た位置（Prim.Box と同じ）。
    /// </summary>
    public static class LampGlow
    {
        static readonly int LevelId = Shader.PropertyToID("_LampGlowLevel");
        static readonly int TintId = Shader.PropertyToID("_LampGlowTint");
        static readonly int TintAmountId = Shader.PropertyToID("_LampGlowTintAmount");

        /// <summary>照明灯の光の玉の半径(m)。</summary>
        public const float DefaultRadius = 0.9f;

        static Material material;

        /// <summary>光の玉の材質（全部で 1 つ）。シェーダーが無いときは null。</summary>
        public static Material Material
        {
            get
            {
                if (material == null)
                {
                    Shader sh = Shader.Find("Dekotora/LampGlow");
                    if (sh == null) sh = Resources.Load<Shader>("Shaders/LampGlow");
                    if (sh == null) return null;
                    material = new Material(sh) { name = "LampGlow" };
                }
                return material;
            }
        }

        /// <summary>街の明かりの明るさ（CityLights の level）に合わせて、光の玉の明るさと色を変える。</summary>
        public static void SetLevel(float cityLevel)
        {
            // 昼（0.05 ほど）は消え、夕方から点き始めて夜（1）で全部の明るさ
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.6f, cityLevel));
            Shader.SetGlobalFloat(LevelId, k);
            Shader.SetGlobalColor(TintId, StreetLight.TintColor);
            Shader.SetGlobalFloat(TintAmountId, StreetLight.Amount);
        }

        /// <summary>光の玉を集めて、1 つのメッシュにする。</summary>
        public class Builder
        {
            readonly List<Vector3> pos = new List<Vector3>();
            readonly List<Color> col = new List<Color>();
            readonly List<Vector2> corner = new List<Vector2>();
            readonly List<Vector2> size = new List<Vector2>();
            readonly List<int> tris = new List<int>();

            public int Count { get { return pos.Count / 4; } }

            /// <summary>光の玉を 1 つ足す（p は親から見た位置）。</summary>
            public void Add(Vector3 p, Color c, float radius = DefaultRadius)
            {
                int b = pos.Count;
                Vector2 sz = new Vector2(radius, 0f);
                for (int i = 0; i < 4; i++)
                {
                    pos.Add(p);
                    col.Add(c);
                    size.Add(sz);
                }
                corner.Add(new Vector2(-1f, -1f));
                corner.Add(new Vector2(-1f, 1f));
                corner.Add(new Vector2(1f, 1f));
                corner.Add(new Vector2(1f, -1f));
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }

            /// <summary>集めた光の玉を parent の下に置く。何も無いとき・シェーダーが無いときは null。</summary>
            public GameObject Build(Transform parent, string name = "LampGlow")
            {
                Material m = Material;
                if (pos.Count == 0 || m == null) return null;
                Mesh mesh = new Mesh { name = name };
                if (pos.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(pos);
                mesh.SetColors(col);
                mesh.SetUVs(0, corner);
                mesh.SetUVs(1, size);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                Bounds bd = mesh.bounds;
                bd.Expand(12f);   // シェーダーで板を広げる分
                mesh.bounds = bd;

                GameObject go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                return go;
            }
        }
    }
}
