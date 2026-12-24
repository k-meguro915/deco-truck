using System;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 左右のサイドミラー。車体の左右に後ろ向きのカメラを付け、
    /// その映像を画面の左下・右下に鏡像（左右反転）で表示する。
    /// V キーで表示の ON/OFF。
    /// </summary>
    public class SideMirrors : MonoBehaviour
    {
        // 実際のトラックのミラーと同じ縦長（5:9）。画面の枠（200×360）とキャブ横の鏡面（0.24×0.44）の両方に合う
        const int TexWidth = 400, TexHeight = 720;
        /// <summary>ミラーに写す距離（m）。もとは 320。</summary>
        const float MirrorFar = 200f;
        /// <summary>左右を交互に描くか（false で毎フレーム両方）。</summary>
        public static bool Alternate = true;
        const float MirrorFov = 54f;                 // 縦の画角（縦長なので、横はおよそ 33 度）
        const float MirrorPitch = 5f;                // 下を向ける角度（下の方に車体の横と路面が映る）
        const float OutwardYaw = 14f;                // 外側へ向ける角度（車体の側面が内側の端に少し映る）

        public RenderTexture LeftTexture { get; private set; }
        public RenderTexture RightTexture { get; private set; }

        /// <summary>GameManager が毎フレーム設定する。false の間はカメラを止めて負荷をなくす。</summary>
        public bool Visible;

        Camera leftCam, rightCam;

        // ---- キャブ横のミラー本体（運転席から窓越しに見える位置）----
        float MirrorX = 1.62f, MirrorY = 2.55f, MirrorZ = 4.80f;
        float MirrorW = 0.24f, MirrorH = 0.44f;
        Vector3 eyePoint = TruckController.CabEye;

        public static SideMirrors Create(Transform truck)
        {
            GameObject go = new GameObject("SideMirrors");
            go.transform.SetParent(truck, false);
            SideMirrors m = go.AddComponent<SideMirrors>();
            TruckController tc = truck.GetComponent<TruckController>();
            if (tc != null && tc.Is4t)
            {
                // 4t：モデルのミラー（make_truck4t.py）のすぐ後ろ
                m.MirrorX = 1.34f; m.MirrorY = 1.84f; m.MirrorZ = 3.575f; m.MirrorW = 0.17f; m.MirrorH = 0.38f;
                m.eyePoint = tc.EyePoint;
            }
            RenderTexture rt;
            m.leftCam = m.MakeCamera("MirrorCamL", -1, out rt);
            m.LeftTexture = rt;
            m.rightCam = m.MakeCamera("MirrorCamR", 1, out rt);
            m.RightTexture = rt;
            m.MakeMirrorUnit(-1, m.LeftTexture);
            m.MakeMirrorUnit(1, m.RightTexture);
            return m;
        }

        Camera MakeCamera(string name, int side, out RenderTexture rt)
        {
            rt = new RenderTexture(TexWidth, TexHeight, 24, RenderTextureFormat.ARGB32);
            rt.name = name;
            rt.antiAliasing = 4;
            rt.useMipMap = true;           // 小さく映すときのチラつきを抑える
            rt.autoGenerateMips = true;
            rt.filterMode = FilterMode.Trilinear;
            rt.anisoLevel = 4;
            rt.Create();

            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            // キャブ横のミラー（鏡面のすぐ後ろ）から後ろを映す
            go.transform.localPosition = new Vector3(side * MirrorX, MirrorY, MirrorZ - 0.06f);
            // 真後ろ (yaw 180) から外側へ少し振り、わずかに下を向ける
            go.transform.localRotation = Quaternion.Euler(MirrorPitch, 180f - side * OutwardYaw, 0f);

            Camera c = go.AddComponent<Camera>();
            c.targetTexture = rt;
            c.cullingMask = ~((1 << NightVisuals.WetLayer) | (1 << NaviMap.NaviLayer));   // 濡れた路面の重ね描きは本カメラ専用
            c.fieldOfView = MirrorFov;
            c.nearClipPlane = 0.3f;
            c.farClipPlane = MirrorFar;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color(0.035f, 0.04f, 0.085f);
            c.allowHDR = false;
            c.allowMSAA = true;
            c.depth = -10f;
            c.enabled = false;
            go.AddComponent<EnvironmentSkyCamera>();   // 背景（夜空・昼の空）を環境プリセットに合わせる

            // URP の場合は影とポストプロセスを切って軽くする（URP が無くても動くようリフレクションで行う）
            try
            {
                Type t = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
                if (t != null)
                {
                    Component data = go.GetComponent(t);
                    if (data == null) data = go.AddComponent(t);
                    System.Reflection.PropertyInfo p = t.GetProperty("renderShadows");
                    if (p != null) p.SetValue(data, false, null);
                    p = t.GetProperty("renderPostProcessing");
                    if (p != null) p.SetValue(data, false, null);
                }
            }
            catch (Exception)
            {
                // 見た目だけの設定なので、失敗しても続行する
            }
            return c;
        }

        /// <summary>
        /// ミラーの筐体と鏡面。鏡面は運転手の目の方を向け、カメラの映像を左右反転して貼る。
        /// </summary>
        void MakeMirrorUnit(int side, RenderTexture rt)
        {
            Vector3 pos = new Vector3(side * MirrorX, MirrorY, MirrorZ);
            Vector3 toEye = eyePoint - pos;
            toEye.y = 0f;
            Quaternion rot = Quaternion.LookRotation(-toEye.normalized, Vector3.up);

            Material housing = Prim.Mat(new Color(0.9f, 0.9f, 0.93f), 0f, 1f, 0.92f);
            Material dark = Prim.Mat(new Color(0.02f, 0.02f, 0.02f), 0f, 0.2f, 0.4f);
            Transform unit = new GameObject(side < 0 ? "MirrorUnitL" : "MirrorUnitR").transform;
            unit.SetParent(transform, false);
            unit.localPosition = pos;
            unit.localRotation = rot;
            Prim.Box("Housing", unit, new Vector3(0f, 0f, 0.045f), new Vector3(MirrorW + 0.04f, MirrorH + 0.04f, 0.08f), housing);
            Prim.Box("Frame", unit, new Vector3(0f, 0f, 0.004f), new Vector3(MirrorW + 0.02f, MirrorH + 0.02f, 0.006f), dark);
            // 取り付けの腕（キャブの方へ）
            Prim.Box("Arm", unit, new Vector3(-side * 0.16f, 0.12f, 0.05f), new Vector3(0.3f, 0.025f, 0.025f), housing);
            Prim.Box("Arm", unit, new Vector3(-side * 0.16f, -0.12f, 0.05f), new Vector3(0.3f, 0.025f, 0.025f), housing);

            Material glass = Prim.MatTex(rt, Color.white, 1f, 0f, 0.95f);
            glass.mainTextureScale = new Vector2(-1f, 1f);        // 鏡なので左右反転
            glass.mainTextureOffset = new Vector2(1f, 0f);
            Prim.Quad("MirrorGlass", unit, Vector3.zero, Quaternion.identity, MirrorW, MirrorH, glass);
        }

        void LateUpdate()
        {
            // 左右を 1 フレームおきに交互に描く（それぞれ 60fps なら 30fps。描画の負荷が半分になる）
            bool leftTurn = !Alternate || (Time.frameCount & 1) == 0;
            bool rightTurn = !Alternate || !leftTurn;
            if (leftCam != null && leftCam.enabled != (Visible && leftTurn)) leftCam.enabled = Visible && leftTurn;
            if (rightCam != null && rightCam.enabled != (Visible && rightTurn)) rightCam.enabled = Visible && rightTurn;
        }

        void OnDestroy()
        {
            if (LeftTexture != null) LeftTexture.Release();
            if (RightTexture != null) RightTexture.Release();
        }
    }
}
