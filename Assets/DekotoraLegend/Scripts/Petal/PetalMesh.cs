using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 花吹雪走行の並木・提灯・花びらの形を作るヘルパー。たくさんの小さな形を 1 つのメッシュにまとめて、描画を軽くする。
    /// </summary>
    public class PetalMesh
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<int> tris = new List<int>();

        public bool Empty { get { return tris.Count == 0; } }

        void Tri(int a, int b, int c) { tris.Add(a); tris.Add(b); tris.Add(c); }

        /// <summary>花びら 1 枚（先の割れた細長い形。長さ size）。rot の Z が長さの向き、Y が面の向き。</summary>
        public void Petal(Vector3 at, Quaternion rot, float size)
        {
            int k = verts.Count;
            float l = size * 0.5f, w = size * 0.36f;
            verts.Add(at + rot * new Vector3(0f, 0f, -l));
            verts.Add(at + rot * new Vector3(-w, size * 0.1f, l * 0.25f));
            verts.Add(at + rot * new Vector3(-w * 0.55f, size * 0.12f, l));
            verts.Add(at + rot * new Vector3(0f, 0f, l * 0.7f));
            verts.Add(at + rot * new Vector3(w * 0.55f, size * 0.12f, l));
            verts.Add(at + rot * new Vector3(w, size * 0.1f, l * 0.25f));
            for (int i = 1; i < 5; i++) Tri(k, k + i, k + i + 1);
        }

        /// <summary>でこぼこした玉（桜の花のかたまり・花びらの山）。bump は凹凸の割合。</summary>
        public void Blob(Vector3 c, Vector3 radius, int around, int rings, float bump, System.Random rng)
        {
            int k = verts.Count;
            for (int r = 0; r <= rings; r++)
            {
                float v = Mathf.PI * r / rings;
                for (int a = 0; a < around; a++)
                {
                    float u = Mathf.PI * 2f * (a + (r % 2) * 0.5f) / around;
                    float m = r == 0 || r == rings ? 1f : 1f + ((float)rng.NextDouble() * 2f - 1f) * bump;
                    verts.Add(c + Vector3.Scale(new Vector3(Mathf.Sin(v) * Mathf.Cos(u), Mathf.Cos(v), Mathf.Sin(v) * Mathf.Sin(u)) * m, radius));
                }
            }
            for (int r = 0; r < rings; r++)
                for (int a = 0; a < around; a++)
                {
                    int p = k + r * around + a, q = k + r * around + (a + 1) % around;
                    Tri(p, q, p + around);
                    Tri(q, q + around, p + around);
                }
        }

        /// <summary>a から b への、先の細い柱（幹・枝・柱・針金）。</summary>
        public void Tube(Vector3 a, Vector3 b, float ra, float rb, int sides)
        {
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, b - a);
            int k = verts.Count;
            for (int i = 0; i < sides; i++)
            {
                float u = Mathf.PI * 2f * i / sides;
                Vector3 d = rot * new Vector3(Mathf.Cos(u), 0f, Mathf.Sin(u));
                verts.Add(a + d * ra);
                verts.Add(b + d * rb);
            }
            for (int i = 0; i < sides; i++)
            {
                int p = k + i * 2, q = k + (i + 1) % sides * 2;
                Tri(p, p + 1, q);
                Tri(q, p + 1, q + 1);
            }
        }

        public GameObject Build(string name, Transform parent, Material mat, bool shadows = false)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = ToMesh(name);
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        public Mesh ToMesh(string name)
        {
            Mesh m = new Mesh { name = name };
            if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>両面が見える材質（花びら用）。</summary>
        public static Material DoubleSided(Color c, float emission)
        {
            Material m = new Material(Prim.Mat(c, emission, 0f, 0.15f));
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            return m;
        }
    }
}
