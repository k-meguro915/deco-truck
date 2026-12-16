using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DekotoraLegend
{
    /// <summary>
    /// 一台分の車庫で、カメラが壁・屋根の外にあるとき、そのまとまり（横の壁・奥の壁・屋根）を見えなくする（影は残す）。
    /// カスタマイズの横・後ろ・上の視点は車庫の外から写すので、間の壁を抜いて中のトラックを見せる。
    /// まとまりごとに、壁の面の 1 点と外向きの向きを持ち、カメラがその面より外なら隠す。描く直前（カメラごと）に決める。
    /// 置くのはエディターのメニュー（GarageInterior）。
    /// </summary>
    public class GarageWallHider : MonoBehaviour
    {
        public Transform[] groups = new Transform[0];
        public Vector3[] planePoints = new Vector3[0];
        public Vector3[] planeNormals = new Vector3[0];
        [Tooltip("面からこれだけ外に出たら隠す（m）")]
        public float margin = 0.05f;

        Renderer[][] renderers;
        ShadowCastingMode[][] modes;
        bool[] hidden;

        void Awake()
        {
            renderers = new Renderer[groups.Length][];
            modes = new ShadowCastingMode[groups.Length][];
            hidden = new bool[groups.Length];
            for (int i = 0; i < groups.Length; i++)
            {
                renderers[i] = groups[i] != null ? groups[i].GetComponentsInChildren<Renderer>(true) : new Renderer[0];
                modes[i] = new ShadowCastingMode[renderers[i].Length];
                for (int k = 0; k < renderers[i].Length; k++) modes[i][k] = renderers[i][k].shadowCastingMode;
            }
        }

        void OnEnable() { RenderPipelineManager.beginCameraRendering += BeforeCamera; }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            for (int i = 0; i < hidden.Length; i++) Set(i, false);
        }

        void BeforeCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam.cameraType != CameraType.Game) return;   // 反射プローブ・シーンビューはそのまま
            Vector3 p = transform.InverseTransformPoint(cam.transform.position);
            for (int i = 0; i < groups.Length && i < planePoints.Length && i < planeNormals.Length; i++)
                Set(i, Vector3.Dot(p - planePoints[i], planeNormals[i]) > margin);
        }

        void Set(int i, bool hide)
        {
            if (hidden == null || i >= hidden.Length || hidden[i] == hide) return;
            hidden[i] = hide;
            Renderer[] rs = renderers[i];
            for (int k = 0; k < rs.Length; k++)
                if (rs[k] != null) rs[k].shadowCastingMode = hide ? ShadowCastingMode.ShadowsOnly : modes[i][k];
        }
    }
}
