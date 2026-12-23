using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DekotoraLegend
{
    /// <summary>
    /// 看板（板・門形の梁と柱・標識の柱）に、カメラの見通しを調べるための当たり判定を付ける目印。
    /// 道路生成のスクリプトは看板の当たり判定を外して作るので、走行中に名前で見つけて、後から付ける。
    /// 付ける当たり判定はトリガー（ぶつからない）。OcclusionFader が、カメラとトラックの間に入ったか調べるのに使う。
    /// renderers は、間に入ったときに一緒に透かす見た目（板なら板の裏・縁・文字まで）。
    /// </summary>
    public class CameraOccluder : MonoBehaviour
    {
        public Renderer[] renderers;

        /// <summary>まとまり（子の見た目をまとめて 1 つの当たり判定にする）の名前。</summary>
        static readonly HashSet<string> GroupNames = new HashSet<string> { "Board", "RouteMark" };
        /// <summary>1 つずつ当たり判定を付ける部品の名前。</summary>
        static readonly HashSet<string> PartNames = new HashSet<string>
        {
            "GantryBeam", "GantryPost", "SignPost", "SignBack", "Sign", "SignBracket", "DepotSign",
        };

        static readonly HashSet<int> scannedRoots = new HashSet<int>();
        static float nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) { scannedRoots.Clear(); nextScan = 0f; }

        /// <summary>
        /// まだ見ていないシーンの一番上のオブジェクトの中から看板を探して、当たり判定を付ける。
        /// 道路は走行の始めに作られるので、ときどき（Interval 秒ごと）新しく増えた一番上のオブジェクトだけを見る。
        /// </summary>
        public static void ScanNewRoots(float interval = 2f)
        {
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + interval;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene sc = SceneManager.GetSceneAt(i);
                if (!sc.isLoaded) continue;
                foreach (GameObject root in sc.GetRootGameObjects())
                {
                    if (!scannedRoots.Add(root.GetInstanceID())) continue;
                    Scan(root.transform);
                }
            }
        }

        /// <summary>
        /// 静的バッチング（まとめて描く処理）の前に呼ぶ：root の下の看板に、先に当たり判定を付けておく。
        /// まとめた後だと、メッシュの大きさがまとめた全体のものになり、看板1枚の大きさが分からない。
        /// </summary>
        public static void AddBeforeMerge(Transform root)
        {
            if (Application.isPlaying && root != null) Scan(root);
        }

        static void Scan(Transform t)
        {
            if (GroupNames.Contains(t.name)) { AddGroup(t); return; }
            if (PartNames.Contains(t.name)) AddPart(t);
            for (int i = 0; i < t.childCount; i++) Scan(t.GetChild(i));
        }

        static void AddPart(Transform t)
        {
            if (t.GetComponent<CameraOccluder>() != null) return;
            MeshFilter mf = t.GetComponent<MeshFilter>();
            Renderer r = t.GetComponent<Renderer>();
            if (mf == null || mf.sharedMesh == null || r == null) return;
            if (r.isPartOfStaticBatch) return;   // まとめた後では大きさが分からない（AddBeforeMerge で先に付ける）
            BoxCollider bc = t.gameObject.AddComponent<BoxCollider>();
            Bounds b = mf.sharedMesh.bounds;
            Vector3 size = b.size;
            size.z = Mathf.Max(size.z, 0.1f);   // 板（Quad）は厚みが無いので少し付ける
            bc.center = b.center;
            bc.size = size;
            bc.isTrigger = true;
            t.gameObject.AddComponent<CameraOccluder>().renderers = new[] { r };
        }

        static void AddGroup(Transform g)
        {
            if (g.GetComponent<CameraOccluder>() != null) return;
            Renderer[] rs = g.GetComponentsInChildren<Renderer>(true);
            bool any = false;
            Bounds local = new Bounds();
            foreach (Renderer r in rs)
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || r.isPartOfStaticBatch) continue;
                Bounds mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = g.InverseTransformPoint(r.transform.TransformPoint(c));
                    if (!any) { local = new Bounds(p, Vector3.zero); any = true; }
                    else local.Encapsulate(p);
                }
            }
            if (!any) return;
            BoxCollider bc = g.gameObject.AddComponent<BoxCollider>();
            Vector3 size = local.size;
            size.z = Mathf.Max(size.z, 0.1f);
            bc.center = local.center;
            bc.size = size;
            bc.isTrigger = true;
            g.gameObject.AddComponent<CameraOccluder>().renderers = rs;
        }
    }
}
