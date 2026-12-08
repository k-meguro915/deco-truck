using System.Diagnostics;
using System.Text;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 組み立て処理の時間を区切りごとに測り、まとめてコンソールに出す（重さを調べる用）。
    ///   BuildTimer t = new BuildTimer("高速の組み立て"); … t.Mark("本線"); … t.Log(root);
    /// Log に組み立てた物の親を渡すと、オブジェクト・メッシュ・頂点の数も一緒に出す。
    /// </summary>
    public class BuildTimer
    {
        readonly string title;
        readonly Stopwatch sw = Stopwatch.StartNew();
        readonly StringBuilder sb = new StringBuilder();
        long last;

        public BuildTimer(string title) { this.title = title; }

        /// <summary>前の区切りからここまでの時間を、label の名前で記録する。</summary>
        public void Mark(string label)
        {
            long now = sw.ElapsedMilliseconds;
            sb.Append("\n　").Append(label).Append("：").Append(now - last).Append(" ms");
            last = now;
        }

        public long TotalMs { get { return sw.ElapsedMilliseconds; } }

        /// <summary>合計の時間と区切りごとの時間（root があれば中身の数も）をコンソールに出す。</summary>
        public void Log(Transform root, string extra = null)
        {
            StringBuilder head = new StringBuilder();
            head.Append("[BuildTimer] ").Append(title).Append("　合計 ").Append(sw.ElapsedMilliseconds).Append(" ms");
            if (root != null)
            {
                int objects = root.GetComponentsInChildren<Transform>(true).Length;
                MeshFilter[] mfs = root.GetComponentsInChildren<MeshFilter>(true);
                long verts = 0;
                foreach (MeshFilter mf in mfs) if (mf.sharedMesh != null) verts += mf.sharedMesh.vertexCount;
                int lights = root.GetComponentsInChildren<Light>(true).Length;
                head.Append("　／　オブジェクト ").Append(objects).Append("・メッシュ ").Append(mfs.Length)
                    .Append("・頂点 ").Append((verts / 1000).ToString("N0")).Append(" 千・ライト ").Append(lights);
            }
            head.Append("　／　使用メモリ ").Append(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024)).Append(" MB");
            if (!string.IsNullOrEmpty(extra)) head.Append("　／　").Append(extra);
            UnityEngine.Debug.Log(head.ToString() + sb.ToString());
        }
    }
}
