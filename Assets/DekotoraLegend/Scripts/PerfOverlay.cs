using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DekotoraLegend
{
    /// <summary>
    /// デバッグ用：CPU・GPU の負荷などを画面の右上（ナビの地図の下）に小さく出す。F3 で出す・消す。
    /// エディタと Development Build のときだけ動く（製品のビルドでは何も出さない）。
    ///   ・FPS とフレームの時間（ms）
    ///   ・CPU：メインスレッド・描画スレッドの時間、GPU の時間（FrameTimingManager。Player 設定の Frame Timing Stats が要る）
    ///   ・描画：Batches・SetPass・Draw Calls・三角形の数（ProfilerRecorder）
    ///   ・メモリ：使用量・GC
    ///   ・GPU オクルージョンカリングが入っているか（入れたとき・切ったときを比べる用）
    /// 値は 0.5 秒ごとの平均。
    /// </summary>
    public class PerfOverlay : MonoBehaviour
    {
        /// <summary>出しているか（F3 で切り替える）。</summary>
        public static bool Visible = true;

        const float Interval = 0.5f;

        static PerfOverlay instance;

        ProfilerRecorder batches, setPass, drawCalls, tris, sysMem, gcMem;
        readonly FrameTiming[] timings = new FrameTiming[1];

        // 0.5 秒ぶんの合計
        int frames;
        float elapsed;
        double sumCpu, sumMain, sumRender, sumGpu;
        int gpuFrames;
        long sumBatches, sumSetPass, sumDraw, sumTris;

        string text = "";
        GUIStyle style;
        Texture2D bg;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Debug.isDebugBuild || instance != null) return;
            GameObject go = new GameObject("PerfOverlay");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PerfOverlay>();
        }

        void OnEnable()
        {
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            sysMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            gcMem = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Reserved Memory");
        }

        void OnDisable()
        {
            batches.Dispose();
            setPass.Dispose();
            drawCalls.Dispose();
            tris.Dispose();
            sysMem.Dispose();
            gcMem.Dispose();
        }

        void Update()
        {
            if (F3Pressed()) Visible = !Visible;
            if (!Visible) return;

            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
            {
                sumMain += timings[0].cpuMainThreadFrameTime;
                sumRender += timings[0].cpuRenderThreadFrameTime;
                if (timings[0].gpuFrameTime > 0.0)
                {
                    sumGpu += timings[0].gpuFrameTime;
                    gpuFrames++;
                }
            }
            sumCpu += Time.unscaledDeltaTime * 1000.0;
            sumBatches += Last(batches);
            sumSetPass += Last(setPass);
            sumDraw += Last(drawCalls);
            sumTris += Last(tris);
            frames++;
            elapsed += Time.unscaledDeltaTime;
            if (elapsed < Interval) return;

            float fps = frames / elapsed;
            StringBuilder sb = new StringBuilder(256);
            sb.Append("FPS  ").Append(fps.ToString("F0")).Append("   (").Append((sumCpu / frames).ToString("F1")).Append(" ms)\n");
            sb.Append("CPU  メイン ").Append(Ms(sumMain / frames)).Append("  描画 ").Append(Ms(sumRender / frames)).Append('\n');
            sb.Append("GPU  ").Append(gpuFrames > 0 ? Ms(sumGpu / gpuFrames) : "-（計れない）").Append('\n');
            sb.Append("Batches ").Append(sumBatches / frames).Append("  SetPass ").Append(sumSetPass / frames).Append('\n');
            sb.Append("Draw ").Append(sumDraw / frames).Append("  三角形 ").Append(Count(sumTris / frames)).Append('\n');
            sb.Append("メモリ ").Append(Mb(Last(sysMem))).Append("  GC ").Append(Mb(Last(gcMem))).Append('\n');
            sb.Append("GPUオクルージョン ").Append(OcclusionOn() ? "入" : "切");
            text = sb.ToString();

            frames = 0;
            elapsed = 0f;
            sumCpu = sumMain = sumRender = sumGpu = 0.0;
            gpuFrames = 0;
            sumBatches = sumSetPass = sumDraw = sumTris = 0;
        }

        static long Last(ProfilerRecorder r) { return r.Valid ? r.LastValue : 0; }
        static string Ms(double ms) { return ms > 0.0 ? ms.ToString("F1") + " ms" : "-"; }
        static string Mb(long bytes) { return bytes > 0 ? (bytes / (1024f * 1024f)).ToString("F0") + " MB" : "-"; }
        static string Count(long n) { return n >= 1000000 ? (n / 1000000f).ToString("F2") + "M" : n >= 1000 ? (n / 1000f).ToString("F0") + "k" : n.ToString(); }

        static bool OcclusionOn()
        {
            UniversalRenderPipelineAsset a = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            return a != null && a.gpuResidentDrawerMode == GPUResidentDrawerMode.InstancedDrawing && a.gpuResidentDrawerEnableOcclusionCullingInCameras;
        }

        static bool F3Pressed()
        {
#if ENABLE_INPUT_SYSTEM
            UnityEngine.InputSystem.Keyboard k = UnityEngine.InputSystem.Keyboard.current;
            return k != null && k.f3Key.wasPressedThisFrame;
#else
            return Input.GetKeyDown(KeyCode.F3);
#endif
        }

        void OnGUI()
        {
            if (!Visible || string.IsNullOrEmpty(text) || Event.current.type != EventType.Repaint) return;
            if (style == null)
            {
                Font font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS Gothic", "Hiragino Sans", "Noto Sans CJK JP" }, 16);
                bg = new Texture2D(1, 1);
                bg.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.55f));
                bg.Apply();
                style = new GUIStyle(GUI.skin.label) { font = font, fontSize = 16, alignment = TextAnchor.UpperLeft, wordWrap = false, padding = new RectOffset(8, 8, 6, 6) };
                style.normal.textColor = new Color(0.75f, 1f, 0.8f);
                style.normal.background = bg;
            }
            // HUD と同じ大きさの合わせ方（1920×1080 基準、幅と高さの中間）。ナビの地図（右上 28px・398px 角）の下に置く
            float scale = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(Screen.width / 1920f, 2f), Mathf.Log(Screen.height / 1080f, 2f), 0.5f));
            Matrix4x4 keep = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = 300f;
            float h = style.CalcHeight(new GUIContent(text), w);
            float x = Mathf.Round(Screen.width / scale - 28f - w), y = 28f + 398f + 12f;
            GUI.Label(new Rect(x, y, w, h), text, style);
            GUI.matrix = keep;
        }
    }
}
