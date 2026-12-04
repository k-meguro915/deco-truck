using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 目印：このカメラの背景（空か塗りつぶしの色）も、環境プリセットに合わせる（ミラーなど、シーンのカメラ以外のカメラに付ける）。
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class EnvironmentSkyCamera : MonoBehaviour
    {
        /// <summary>今かかっているプリセットに合わせる（作ったあとに呼ぶ。プリセットがまだ無ければ何もしない）。</summary>
        void Start()
        {
            SceneEnvironment env = Object.FindAnyObjectByType<SceneEnvironment>();
            if (env != null && env.Current != null) EnvironmentApplier.ApplyBackground(env.Current, GetComponent<Camera>());
        }
    }
}
