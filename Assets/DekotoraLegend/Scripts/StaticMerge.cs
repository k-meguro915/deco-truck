using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 組み立て終わったコースの「動かない物」（建物・道・看板・柵など）を、まとめて描けるようにする（描画の回数を減らす）。
    /// Unity の静的バッチング（StaticBatchingUtility.Combine）を、走り出すときに作った物へ使う。
    ///   ・同じマテリアルの物は、続けて 1 回の描画で描けるようになる
    ///   ・物ひとつひとつは残る（見えない物は今まで通り省かれる。マテリアルの差し替え・出し入れもできる）
    ///   ・まとめた物は、もう動かせない（動かしても見た目は元の場所に残る）
    /// なので、動く物はまとめない：一般車・ライバル・町なかの車・料金所のバー・物理で動く物（Rigidbody）。
    /// あとで動かしたい物を作るときは、その物か親に <see cref="KeepDynamic"/> を付けておく。
    /// </summary>
    public static class StaticMerge
    {
        /// <summary>root の下の動かない物をまとめる。まとめた物の数を返す。</summary>
        public static int Combine(Transform root)
        {
            if (root == null) return 0;
            CameraOccluder.AddBeforeMerge(root);
            List<GameObject> list = new List<GameObject>();
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = mf.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;          // 読めないメッシュ（読み込んだモデルなど）はまとめられない
                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || mr.sharedMaterial == null) continue;
                if (IsDynamic(mf.transform, root)) continue;
                list.Add(mf.gameObject);
            }
            if (list.Count > 0) StaticBatchingUtility.Combine(list.ToArray(), root.gameObject);
            return list.Count;
        }

        /// <summary>t か、その親（root まで）に、動く物の印があるか。</summary>
        static bool IsDynamic(Transform t, Transform root)
        {
            for (Transform p = t; p != null; p = p.parent)
            {
                if (p.GetComponent<Rigidbody>() != null
                    || p.GetComponent<KeepDynamic>() != null
                    || p.GetComponent<TrafficCar>() != null
                    || p.GetComponent<RivalTruck>() != null
                    || p.GetComponent<StreetTraffic>() != null
                    || p.GetComponent<TollBar>() != null
                    || p.GetComponent<TruckController>() != null)
                    return true;
                if (p == root) break;
            }
            return false;
        }
    }

    /// <summary>この物と子は、あとで動かすので <see cref="StaticMerge"/> でまとめない、という印。</summary>
    public class KeepDynamic : MonoBehaviour
    {
    }
}
