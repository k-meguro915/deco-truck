using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// デコトラの外装（メッキ・塗装・荷台・アルミ・タイヤなど）は、Blender のスクリプトで UV を付けていない面が多く、
    /// テクスチャを貼っても 1 色にしか見えない。起動時に、UV が全部 (0,0) の材質の面だけ、
    /// 面の向きに合わせた箱型の投影（1 = 1m）で UV を付ける。絵を貼る面（荷台の絵・アンドンなど）の UV はそのまま。
    /// </summary>
    public static class TruckSurfaceUV
    {
        static readonly HashSet<Mesh> done = new HashSet<Mesh>();

        public static void EnsureBoxUVs(GameObject model)
        {
            if (model == null) return;
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
                Fix(mf.sharedMesh);
            foreach (SkinnedMeshRenderer sr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                Fix(sr.sharedMesh);
        }

        static void Fix(Mesh mesh)
        {
            if (mesh == null || done.Contains(mesh)) return;
            done.Add(mesh);
            if (!mesh.isReadable) return;
            Vector3[] v = mesh.vertices;
            Vector3[] n = mesh.normals;
            if (v.Length == 0 || n.Length != v.Length) return;
            List<Vector2> uv = new List<Vector2>();
            mesh.GetUVs(0, uv);
            if (uv.Count != v.Length) { uv.Clear(); for (int i = 0; i < v.Length; i++) uv.Add(Vector2.zero); }
            bool changed = false;
            for (int sm = 0; sm < mesh.subMeshCount; sm++)
            {
                int[] tri = mesh.GetTriangles(sm);
                if (tri.Length == 0) continue;
                // この材質の面の UV が全部 (0,0) なら、UV が付いていない
                bool empty = true;
                foreach (int i in tri) if (uv[i].sqrMagnitude > 1e-8f) { empty = false; break; }
                if (!empty) continue;
                foreach (int i in tri)
                {
                    Vector3 p = v[i], a = n[i];
                    float ax = Mathf.Abs(a.x), ay = Mathf.Abs(a.y), az = Mathf.Abs(a.z);
                    Vector2 q;
                    if (ax >= ay && ax >= az) q = new Vector2(a.x > 0f ? -p.z : p.z, p.y);
                    else if (ay >= az) q = new Vector2(p.x, a.y > 0f ? p.z : -p.z);
                    else q = new Vector2(a.z > 0f ? p.x : -p.x, p.y);
                    uv[i] = q;
                }
                changed = true;
            }
            if (!changed) return;
            mesh.SetUVs(0, uv);
            if (mesh.GetIndexCount(0) > 0) mesh.RecalculateTangents();
        }
    }
}
