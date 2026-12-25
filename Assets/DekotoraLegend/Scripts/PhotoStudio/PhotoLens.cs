using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DekotoraLegend
{
    /// <summary>写真の構図と露出の計算（撮影スタジオと、雑誌の自動撮影 PetalPhotos が使う）。</summary>
    public static class PhotoLens
    {
        // ---- 調整 ----
        const float MeanTarget = 0.13f;         // 写真全体の平均の明るさの目安。下げると、写真が暗くなる
        const float BrightTarget = 0.9f;        // 明るい所（上から 5%）の上限の目安。下げると、白飛びが減る
        const float MinExposure = -3f, MaxExposure = 0.3f;   // 露出を直す幅（1 で 2 倍の明るさ）
        public const float DefaultExposure = -0.5f;          // 測るのが間に合わなかったとき

        /// <summary>トラックを囲む箱の角。</summary>
        public static List<Vector3> TruckPoints(TruckController truck)
        {
            List<Vector3> p = new List<Vector3>();
            foreach (float x in new[] { -1.4f, 1.4f })
                foreach (float y in new[] { 0f, 4f })
                    foreach (float z in new[] { -5f - truck.ExtendM, 5.2f })
                        p.Add(truck.transform.TransformPoint(new Vector3(x, y, z)));
            return p;
        }

        /// <summary>点がすべて入るように、カメラの向きと画角を決める。</summary>
        public static void Frame(Camera c, Vector3 eye, List<Vector3> points, float margin)
        {
            Vector3 center = Vector3.zero;
            foreach (Vector3 p in points) center += p / points.Count;
            Quaternion rot = Quaternion.LookRotation(center - eye);
            float half = 0.4f;
            for (int k = 0; k < 4; k++)
            {
                Vector2 min = Vector2.one * 99f, max = Vector2.one * -99f;
                Quaternion inv = Quaternion.Inverse(rot);
                foreach (Vector3 p in points)
                {
                    Vector3 v = inv * (p - eye);
                    Vector2 q = new Vector2(v.x, v.y) / Mathf.Max(0.5f, v.z);
                    min = Vector2.Min(min, q);
                    max = Vector2.Max(max, q);
                }
                half = Mathf.Max((max.y - min.y) * 0.5f, (max.x - min.x) * 0.5f / c.aspect);
                Vector2 mid = (min + max) * 0.5f;
                rot = Quaternion.LookRotation(rot * new Vector3(mid.x, mid.y, 1f));   // 傾かないように、上は常に真上
            }
            c.transform.SetPositionAndRotation(eye, rot);
            c.fieldOfView = Mathf.Clamp(Mathf.Atan(half * margin) * 2f * Mathf.Rad2Deg, 14f, 75f);
        }

        /// <summary>写真を撮るためのカメラを作る（撮り終えたら捨てる）。finish なら画面の仕上げもかける。</summary>
        public static Camera ShotCamera(Transform parent, Camera main, RenderTexture target, bool finish)
        {
            GameObject go = new GameObject("ShotCamera");
            go.transform.SetParent(parent, false);
            Camera c = go.AddComponent<Camera>();
            c.enabled = false;
            c.targetTexture = target;
            c.aspect = (float)target.width / target.height;
            c.cullingMask = ~((1 << NightVisuals.WetLayer) | (1 << NaviMap.NaviLayer));
            c.nearClipPlane = 1f;       // 手前の物や、レンズの前の花びらは写さない
            c.farClipPlane = main.farClipPlane;
            c.allowHDR = true;
            UniversalAdditionalCameraData data = c.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = finish;
            data.antialiasing = finish ? AntialiasingMode.SubpixelMorphologicalAntiAliasing : AntialiasingMode.None;
            c.SetVolumeFrameworkUpdateMode(VolumeFrameworkUpdateMode.EveryFrame);
            SceneEnvironment env = Object.FindAnyObjectByType<SceneEnvironment>();
            if (env != null && env.Current != null) EnvironmentApplier.ApplyBackground(env.Current, c);
            return c;
        }

        /// <summary>仕上げ前の明るさから、露出を決める。平均と、明るい所の両方が目安を超えないようにする。</summary>
        public static float ExposureFor(Color[] px)
        {
            float[] light = new float[px.Length];
            float sum = 0f;
            for (int i = 0; i < px.Length; i++)
            {
                float v = 0.2126f * px[i].r + 0.7152f * px[i].g + 0.0722f * px[i].b;
                light[i] = float.IsNaN(v) ? 0f : Mathf.Clamp(v, 0f, 100f);
                sum += Mathf.Min(light[i], 4f);     // ライトの芯だけで、全体が暗くなりすぎないように
            }
            System.Array.Sort(light);
            float mean = Mathf.Max(0.001f, sum / px.Length), bright = Mathf.Max(0.001f, light[(int)(px.Length * 0.95f)]);
            return Mathf.Clamp(Mathf.Min(Mathf.Log(MeanTarget / mean, 2f), Mathf.Log(BrightTarget / bright, 2f)), MinExposure, MaxExposure);
        }

        /// <summary>車を照らす光の置き場所：車から見てカメラ側の斜め上（カメラの横に置くと、手前の道だけが白く飛ぶ）。power は車に当たる強さ。</summary>
        public static void AimFlash(Light flash, TruckController truck, Vector3 eye, float power)
        {
            Vector3 aim = truck.transform.position + Vector3.up * 1.8f, toEye = eye - aim;
            toEye.y = 0f;
            if (toEye.sqrMagnitude < 0.01f) toEye = truck.transform.forward;
            Vector3 lamp = aim + toEye.normalized * 9f + Vector3.up * 5f;
            float d = Vector3.Distance(lamp, aim);
            flash.transform.SetPositionAndRotation(lamp, Quaternion.LookRotation(aim - lamp));
            flash.range = d + 12f;
            flash.intensity = power * d * d;
        }

        public static Light MakeFlash(Transform parent)
        {
            GameObject go = new GameObject("Flash");
            go.transform.SetParent(parent, false);
            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 80f;
            l.innerSpotAngle = 45f;
            l.color = new Color(1f, 0.95f, 0.9f);
            l.shadows = LightShadows.None;
            return l;
        }
    }
}
