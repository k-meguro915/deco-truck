using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DekotoraLegend
{
    /// <summary>
    /// 走るシーンを実写っぽく見せる仕上げ。
    ///  1. 画面の仕上げ：色・光のにじみなどは環境プリセット（SceneEnvironment）が受け持つ。ここは走る画面だけの「動きのブレ」を足す
    ///  2. 輪郭のギザギザを抑える（TAA）
    ///  3. トラックの周りの景色を写し取る反射プローブ（メッキや塗装に本物の街明かりが映る）
    ///  4. 濡れた路面：路面を鏡にした映像を別カメラで作り、水たまりの模様と縦の光の筋を付けて重ねる
    /// </summary>
    public static class NightVisuals
    {
        public const int TruckLayer = 9;     // トラック（反射プローブには写さない）
        public const int RoadLayer = 10;     // 路面（路面の反射には写さない）
        public const uint RoadLightMask = 1u << 1;   // 路面だけを照らす光（RoadBeam）の対象にする印
        public const uint PaleRoadLightMask = 1u << 2;   // 花びらなど白っぽい路面の印（RoadBeam が弱めた光を当てる）
        public const int WetLayer = 11;      // 濡れた路面の重ね描き（ミラーや反射用カメラには写さない）

        static readonly Color Night = new Color(0.035f, 0.04f, 0.085f);

        // ---- 描画の負荷の調整（見た目が物足りなければここを戻す） ----
        /// <summary>トラックの反射プローブ（メッキ・ガラスの映り込み）が写す距離（m）。もとは 500。</summary>
        public static float ProbeFar = 150f;
        /// <summary>反射プローブを描き直す間隔（秒）。もとは 2 フレームごと（60fps で約 0.033 秒）。</summary>
        public static float ProbeInterval = 0.2f;
        /// <summary>濡れた路面の映り込みが写す距離（m）。もとは 700。</summary>
        public static float ReflFar = 300f;
        /// <summary>この明るさ（0 夜〜1 昼）以上で、路面が乾いているときは、路面の映り込みを描かない（照り返しがごく弱いので）。1 より大きくすると、いつも描く。</summary>
        public static float ReflSkipDaylight = 0.7f;

        static Material wetMaterial;
        static ReflectionProbe sProbe;

        static float wetDay = 0.18f;     // 晴れのときの路面の照り返し（昼は控えめ）
        static float daylight;           // 0 夜〜1 昼（光芒の強さに使う）
        static ScreenSpaceLensFlare sFlare;
        static float wetness;            // 0：ふだん、1：雨

        /// <summary>
        /// 環境プリセットに合わせる（EnvironmentApplier から呼ぶ。day：0 夜〜1 昼）。
        /// トラックの反射プローブの背景（空を使うか、塗りつぶしの色）と、濡れた路面の照り返しの強さ。
        /// </summary>
        public static void SetDaylight(float day, bool useSky, Color background)
        {
            if (sProbe != null)
            {
                sProbe.clearFlags = useSky ? ReflectionProbeClearFlags.Skybox : ReflectionProbeClearFlags.SolidColor;
                sProbe.backgroundColor = background;
            }
            wetDay = Mathf.Lerp(0.18f, 0.08f, day);
            UpdateWet();
            daylight = day;
            UpdateFlare();
        }

        /// <summary>光芒は夜に強く、昼は日の照り返しで画面じゅうに出ないよう弱める。</summary>
        static void UpdateFlare()
        {
            if (sFlare == null) return;
            sFlare.intensity.Override(Mathf.Lerp(1.6f, 0.4f, daylight));
            sFlare.streaksThreshold.Override(Mathf.Lerp(0.12f, 0.5f, daylight));
        }

        /// <summary>雨の夜は路面の照り返しを強くする（0：ふだん、1：雨）。</summary>
        /// <summary>今の路面の濡れ（0：ふだん、1：雨）。</summary>
        public static float Wetness { get { return wetness; } }
        /// <summary>今の明るさ（0 夜〜1 昼）。</summary>
        public static float Daylight { get { return daylight; } }
        /// <summary>今の街の明かりの強さ（昼 0.05〜夜 1。環境プリセットの cityLights）。夕方と朝を見分けるのに使う。</summary>
        public static float CityLevel { get; private set; } = 1f;
        public static void SetCityLevel(float level) { CityLevel = level; }

        /// <summary>
        /// あとから作った道（実在の高速など）の路面にも、濡れた照り返しを重ねる。
        /// 照り返しは、走行シーンの準備（Setup）で用意されているときだけ重ねる。
        /// トラックの光（RoadBeam）を当てる印は、Setup より先に呼ばれても必ず付ける。
        /// </summary>
        public static void AddWetRoads(Transform root, params Material[] roadMaterials)
        {
            if (root == null) return;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool isRoad = false;
                foreach (Material m in roadMaterials)
                    if (m != null && r.sharedMaterial == m) isRoad = true;
                if (!isRoad) continue;
                r.renderingLayerMask |= RoadLightMask;
                if (wetMaterial == null) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                r.gameObject.layer = RoadLayer;
                GameObject o = new GameObject("Wet");
                o.transform.SetParent(r.transform, false);
                o.layer = WetLayer;
                o.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                MeshRenderer mr = o.AddComponent<MeshRenderer>();
                mr.sharedMaterial = wetMaterial;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        public static void SetWetness(float k)
        {
            wetness = k;
            UpdateWet();
        }

        static void UpdateWet()
        {
            if (wetMaterial == null) return;
            wetMaterial.SetFloat("_Strength", Mathf.Lerp(wetDay, 0.42f, wetness));
            wetMaterial.SetFloat("_Streak", Mathf.Lerp(0.010f, 0.016f, wetness));
        }

        public static void Setup(Camera main, Transform truck, Transform courseRoot, Material[] roadMaterials)
        {
            SetupPost(main);
            SetupProbe(truck);
            SetupWetRoad(main, courseRoot, roadMaterials);
        }

        /// <summary>
        /// 止めたトラックを見せる画面（ショップなど）用：トラックに付いて動く反射プローブだけを付ける（メッキに周りが映る）。
        /// 画面の仕上げは SceneEnvironment（環境プリセット）が受け持つ。
        /// </summary>
        public static void AttachTruckProbe(Transform truck)
        {
            if (truck != null) SetupProbe(truck);
        }

        /// <summary>カメラの画面の仕上げを有効にし、HDR と時間方向のアンチエイリアス（TAA）にする（走行シーンと同じ）。</summary>
        public static void PrepareCamera(Camera main)
        {
            if (main == null) return;
            UniversalAdditionalCameraData data = main.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            // 細かい窓や白線が動くときのチラつきを抑えるため、時間方向のアンチエイリアス（TAA）にする
            data.antialiasing = AntialiasingMode.TemporalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.taaSettings.quality = TemporalAAQuality.High;
            data.taaSettings.baseBlendFactor = 0.88f;
            data.taaSettings.contrastAdaptiveSharpening = 0.35f;
            main.allowHDR = true;
        }

        // =====================================================================
        // 1・2. 画面の仕上げ
        // =====================================================================
        static void SetupPost(Camera main)
        {
            PrepareCamera(main);

            // シーンに元からある Volume は止める。ただし環境プリセットの画面の仕上げ（SceneEnvironment の下）は残す
            foreach (Volume v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
                if (v.GetComponentInParent<SceneEnvironment>(true) == null) v.enabled = false;

            // 走る画面だけに足すもの（プリセットの仕上げに重ねる。ほかの効果はプリセットの VolumeProfile にある）
            VolumeProfile p = ScriptableObject.CreateInstance<VolumeProfile>();

            ChromaticAberration chr = p.Add<ChromaticAberration>(true);
            chr.intensity.Override(0f);      // 色ずれは建物の縁で虹色にチラつくので使わない

            // 光芒：ヘッドライト・街灯・電飾の強い光から横に伸びる光の筋（映画のアナモルフィックレンズ風）と、ごく薄いゴースト
            ScreenSpaceLensFlare fl = p.Add<ScreenSpaceLensFlare>(true);
            fl.tintColor.Override(new Color(0.78f, 0.88f, 1f));
            fl.bloomMip.Override(1);
            fl.firstFlareIntensity.Override(0.12f);
            fl.secondaryFlareIntensity.Override(0.08f);
            fl.warpedFlareIntensity.Override(0f);
            fl.streaksIntensity.Override(1.2f);
            fl.streaksLength.Override(0.3f);
            fl.streaksOrientation.Override(0f);
            fl.chromaticAbberationIntensity.Override(0.25f);
            fl.resolution.Override(ScreenSpaceLensFlareResolution.Half);
            sFlare = fl;
            UpdateFlare();

            MotionBlur mb = p.Add<MotionBlur>(true);
            mb.mode.Override(MotionBlurMode.CameraAndObjects);   // 車内やトラック自体はぶれず、流れる景色だけぶれる
            mb.quality.Override(MotionBlurQuality.Medium);
            mb.intensity.Override(0.22f);
            mb.clamp.Override(0.04f);

            GameObject go = new GameObject("DrivePostProcess");
            go.transform.SetParent(main.transform.parent, false);
            Volume vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 90f;
            vol.sharedProfile = p;
        }

        /// <summary>レンズの汚れの絵を作る（明るい光のまわりだけ、うっすら丸い汚れが浮かぶ）（環境プリセットの画面の仕上げのアセットを作るときにも使う）。</summary>
        public static Texture2D MakeLensDirt() { return LensDirt(); }

        static Texture2D LensDirt()
        {
            const int w = 512, h = 288;
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, true);
            Color[] px = new Color[w * h];
            System.Random r = new System.Random(5);
            for (int i = 0; i < px.Length; i++) px[i] = Color.black;
            for (int n = 0; n < 90; n++)
            {
                float cx = (float)r.NextDouble() * w, cy = (float)r.NextDouble() * h;
                float rad = 4f + (float)r.NextDouble() * (n < 12 ? 40f : 14f);
                float a = 0.08f + (float)r.NextDouble() * 0.25f;
                int x0 = Mathf.Max(0, (int)(cx - rad)), x1 = Mathf.Min(w - 1, (int)(cx + rad));
                int y0 = Mathf.Max(0, (int)(cy - rad)), y1 = Mathf.Min(h - 1, (int)(cy + rad));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / rad;
                        if (d >= 1f) continue;
                        float v = a * (1f - d * d) * (0.7f + 0.3f * Mathf.SmoothStep(0.6f, 1f, d));   // 縁が少し濃い
                        px[y * w + x] += new Color(v, v * 0.97f, v * 0.92f, 0f);
                    }
            }
            // 全体にうすい曇り
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fog = 0.035f * Mathf.PerlinNoise(x * 0.012f, y * 0.012f);
                    px[y * w + x] += new Color(fog, fog, fog, 1f);
                }
            t.SetPixels(px);
            t.Apply(true);
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        // =====================================================================
        // 3. 反射プローブ（トラックに付いて動く）
        // =====================================================================
        static void SetupProbe(Transform truck)
        {
            SetLayer(truck, TruckLayer);
            GameObject go = new GameObject("TruckReflectionProbe");
            go.transform.SetParent(truck, false);
            go.transform.localPosition = new Vector3(0f, 2.6f, 1.0f);
            ReflectionProbe rp = go.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Realtime;
            rp.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            rp.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;   // 面ごとに時間がずれると、メッキやガラスの映り込みがチラつく
            rp.resolution = 128;
            rp.hdr = true;
            rp.size = new Vector3(44f, 24f, 44f);
            rp.boxProjection = false;
            rp.importance = 10;
            rp.nearClipPlane = 0.5f;
            rp.farClipPlane = ProbeFar;
            rp.clearFlags = ReflectionProbeClearFlags.SolidColor;
            rp.backgroundColor = Night;
            rp.cullingMask = ~((1 << TruckLayer) | (1 << WetLayer) | (1 << NaviMap.NaviLayer));
            rp.intensity = 1.1f;
            sProbe = rp;
            go.AddComponent<ProbeUpdater>().probe = rp;
        }

        public static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform c in t) SetLayer(c, layer);
        }

        // =====================================================================
        // 4. 濡れた路面
        // =====================================================================
        static void SetupWetRoad(Camera main, Transform courseRoot, Material[] roadMaterials)
        {
            Shader sh = Shader.Find("Dekotora/WetReflection");
            if (sh == null)
            {
                Debug.LogWarning("Dekotora/WetReflection シェーダーが見つからないため、濡れた路面の反射は使いません。");
                return;
            }
            Material wet = new Material(sh);
            wet.SetTexture("_WetTex", WetMask());
            wet.SetFloat("_Strength", 0.18f);   // 加算で重ねる反射の強さ（1.0・0.5 では路面が光りすぎた）
            wetMaterial = wet;
            wet.SetFloat("_WetScale", 0.03f);
            wet.SetFloat("_Streak", 0.010f);
            UpdateWet();

            int count = 0;
            foreach (MeshRenderer r in courseRoot.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool isRoad = false;
                foreach (Material m in roadMaterials)
                    if (m != null && r.sharedMaterial == m) isRoad = true;
                if (!isRoad) continue;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                r.gameObject.layer = RoadLayer;
                r.renderingLayerMask |= RoadLightMask;
                GameObject o = new GameObject("Wet");
                o.transform.SetParent(r.transform, false);
                o.layer = WetLayer;
                o.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                MeshRenderer mr = o.AddComponent<MeshRenderer>();
                mr.sharedMaterial = wet;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                count++;
            }
            if (count == 0) return;

            WetReflection wr = main.gameObject.AddComponent<WetReflection>();
            wr.main = main;
        }

        /// <summary>
        /// R：水たまりの濃さ（0〜1）、G・B：細かいざらつき（反射を少し揺らす）。端がつながる模様。
        /// </summary>
        static Texture2D WetMask()
        {
            const int n = 256;
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, true);
            Color[] px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (float)x / n, v = (float)y / n;
                    float f = Fbm(u, v, 4, 5, 3) ;
                    float puddle = Mathf.SmoothStep(0.42f, 0.62f, f);
                    float gx = Fbm(u + 0.37f, v, 32, 3, 9) * 2f - 1f;
                    float gy = Fbm(u, v + 0.61f, 32, 3, 13) * 2f - 1f;
                    px[y * n + x] = new Color(puddle, gx * 0.5f + 0.5f, gy * 0.5f + 0.5f, 1f);
                }
            t.SetPixels(px);
            t.Apply(true);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = FilterMode.Trilinear;
            return t;
        }

        // 端がつながる値ノイズ（周期 period）を重ねたもの。0〜1
        static float Fbm(float u, float v, int period, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int p = period;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * ValueNoise(u * p, v * p, p, seed + o * 17);
                norm += amp;
                amp *= 0.5f;
                p *= 2;
            }
            return sum / norm;
        }

        static float ValueNoise(float x, float y, int period, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            float sx = fx * fx * (3f - 2f * fx), sy = fy * fy * (3f - 2f * fy);
            float a = Hash(xi, yi, period, seed), b = Hash(xi + 1, yi, period, seed);
            float c = Hash(xi, yi + 1, period, seed), d = Hash(xi + 1, yi + 1, period, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, sx), Mathf.Lerp(c, d, sx), sy);
        }

        static float Hash(int x, int y, int period, int seed)
        {
            x = ((x % period) + period) % period;
            y = ((y % period) + period) % period;
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }

    /// <summary>反射プローブを少しずつ描き直す（6面を何フレームかに分けて描くので軽い）</summary>
    public class ProbeUpdater : MonoBehaviour
    {
        public ReflectionProbe probe;
        int renderId = -1;
        float nextAt;

        void Update()
        {
            if (probe == null) return;
            // 6 面を同じフレームで描く（面ごとに時間をずらすとチラつく）。毎回は重いので、決めた間隔ごとに
            if (Time.unscaledTime < nextAt) return;
            if (renderId != -1 && !probe.IsFinishedRendering(renderId)) return;
            nextAt = Time.unscaledTime + NightVisuals.ProbeInterval;
            if (probe.farClipPlane != NightVisuals.ProbeFar) probe.farClipPlane = NightVisuals.ProbeFar;
            renderId = probe.RenderProbe();
        }
    }

    /// <summary>
    /// 路面を鏡にした映像を作るカメラ。路面の高さ（真下の路面）で上下反転して描き、
    /// 濡れた路面のシェーダーが画面の位置でこの映像を読む。
    /// </summary>
    public class WetReflection : MonoBehaviour
    {
        public Camera main;
        Camera refl;
        RenderTexture rt;
        Vector3 planePos = Vector3.zero;
        Vector3 planeNormal = Vector3.up;
        static readonly int ReflTexId = Shader.PropertyToID("_DekoReflTex");

        void Start()
        {
            GameObject go = new GameObject("WetRoadReflectionCamera");
            go.transform.SetParent(transform.parent, false);
            refl = go.AddComponent<Camera>();
            refl.enabled = true;
            refl.depth = main.depth - 20f;
            refl.clearFlags = CameraClearFlags.SolidColor;
            refl.backgroundColor = new Color(0.02f, 0.025f, 0.05f, 0f);
            refl.cullingMask = ~((1 << NightVisuals.RoadLayer) | (1 << NightVisuals.WetLayer) | (1 << NaviMap.NaviLayer));
            refl.allowHDR = true;
            refl.allowMSAA = false;
            refl.useOcclusionCulling = false;
            UniversalAdditionalCameraData d = refl.GetUniversalAdditionalCameraData();
            d.renderShadows = false;
            d.renderPostProcessing = false;
            d.requiresColorOption = CameraOverrideOption.Off;
            d.requiresDepthOption = CameraOverrideOption.Off;
            d.antialiasing = AntialiasingMode.None;
            EnsureTarget();
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBegin;
            RenderPipelineManager.endCameraRendering += OnEnd;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBegin;
            RenderPipelineManager.endCameraRendering -= OnEnd;
            GL.invertCulling = false;
        }

        void OnDestroy()
        {
            if (rt != null) rt.Release();
        }

        void EnsureTarget()
        {
            int w = Mathf.Max(64, Screen.width / 2), h = Mathf.Max(64, Screen.height / 2);
            if (rt != null && rt.width == w && rt.height == h) return;
            if (rt != null) rt.Release();
            rt = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR);
            rt.name = "WetRoadReflection";
            rt.useMipMap = true;
            rt.autoGenerateMips = true;
            rt.wrapMode = TextureWrapMode.Clamp;
            rt.Create();
            refl.targetTexture = rt;
            Shader.SetGlobalTexture(ReflTexId, refl.enabled ? (Texture)rt : Texture2D.blackTexture);
        }

        void LateUpdate()
        {
            if (refl == null) return;
            EnsureTarget();
            // 真下の路面の高さと傾きを調べる（坂でも合うように）
            RaycastHit hit;
            if (Physics.Raycast(main.transform.position + Vector3.up * 2f, Vector3.down, out hit, 120f, 1 << NightVisuals.RoadLayer, QueryTriggerInteraction.Ignore))
            {
                planePos = hit.point;
                planeNormal = Vector3.Slerp(planeNormal, hit.normal, 0.3f).normalized;
                lastRoad = Time.unscaledTime;
            }
            // カメラが前の路面より下にある（別の道へ切り替わったなど）と、映り込みの計算が成り立たないので、平らに戻す
            if (Vector3.Dot(planeNormal, main.transform.position - planePos) < 0.4f)
            {
                planeNormal = Vector3.up;
                planePos = main.transform.position + Vector3.down * 4f;
            }
            // 晴れの昼は照り返しがごく弱いので、映り込みを描かない（真っ黒を渡す＝加算する反射なし）。
            // 濡れた路面が無い所（本物の地図の下道など）でも描かない
            bool need = !(NightVisuals.Wetness < 0.05f && NightVisuals.Daylight >= NightVisuals.ReflSkipDaylight) && Time.unscaledTime - lastRoad < 1.5f;
            if (refl.enabled != need)
            {
                refl.enabled = need;
                Shader.SetGlobalTexture(ReflTexId, need ? (Texture)rt : Texture2D.blackTexture);
            }
        }

        float lastRoad;

        void OnBegin(ScriptableRenderContext ctx, Camera c)
        {
            if (c != refl || main == null) return;
            refl.fieldOfView = main.fieldOfView;
            refl.aspect = main.aspect;
            refl.nearClipPlane = main.nearClipPlane;
            refl.farClipPlane = Mathf.Min(main.farClipPlane, NightVisuals.ReflFar);

            Vector3 n = planeNormal;
            float d = -Vector3.Dot(n, planePos);
            Matrix4x4 r = Reflection(new Vector4(n.x, n.y, n.z, d));

            Vector3 camPos = main.transform.position;
            Vector3 rPos = r.MultiplyPoint(camPos);
            refl.transform.position = rPos;
            Vector3 fwd = Vector3.Reflect(main.transform.forward, n);
            Vector3 up = Vector3.Reflect(main.transform.up, n);
            refl.transform.rotation = Quaternion.LookRotation(fwd, up);

            refl.worldToCameraMatrix = main.worldToCameraMatrix * r;
            Vector4 clip = CameraSpacePlane(refl.worldToCameraMatrix, planePos, n, 0.05f);
            refl.projectionMatrix = main.CalculateObliqueMatrix(clip);
            GL.invertCulling = true;
        }

        void OnEnd(ScriptableRenderContext ctx, Camera c)
        {
            if (c == refl) GL.invertCulling = false;
        }

        static Vector4 CameraSpacePlane(Matrix4x4 view, Vector3 pos, Vector3 normal, float offset)
        {
            Vector3 p = pos + normal * offset;
            Vector3 cp = view.MultiplyPoint(p);
            Vector3 cn = view.MultiplyVector(normal).normalized;
            return new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn));
        }

        static Matrix4x4 Reflection(Vector4 p)
        {
            Matrix4x4 m = Matrix4x4.identity;
            m.m00 = 1f - 2f * p.x * p.x; m.m01 = -2f * p.x * p.y; m.m02 = -2f * p.x * p.z; m.m03 = -2f * p.w * p.x;
            m.m10 = -2f * p.y * p.x; m.m11 = 1f - 2f * p.y * p.y; m.m12 = -2f * p.y * p.z; m.m13 = -2f * p.w * p.y;
            m.m20 = -2f * p.z * p.x; m.m21 = -2f * p.z * p.y; m.m22 = 1f - 2f * p.z * p.z; m.m23 = -2f * p.w * p.z;
            m.m30 = 0f; m.m31 = 0f; m.m32 = 0f; m.m33 = 1f;
            return m;
        }
    }
}
