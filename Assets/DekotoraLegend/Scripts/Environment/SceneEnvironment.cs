using UnityEngine;
using UnityEngine.Rendering;

namespace DekotoraLegend
{
    /// <summary>
    /// シーンの環境の置き場（各シーンに1つ）。太陽のライト・月・カメラ・画面の仕上げ（Volume）を持ち、
    /// 環境プリセット（EnvironmentPreset）をかける。
    ///   ・Fixed：決まったプリセット（車庫の中など）
    ///   ・PlayerTime：プレイヤーが選んだ時間帯のプリセット（TimeOfDay.Current）
    /// 場所や時間帯を切り替える画面（ショップなど）は、Apply（すぐ）か TransitionTo（なめらかに移る）で別のプリセットをかける。
    /// 天気（Weather：霧・雨上がり・雪など）はプリセットの値に重ねるので、プリセットと天気をどの順番でかけてもよい。
    /// 見え方が変わるたびに Changed が呼ばれる（街の明かりなど、ほかの部品が合わせる）。
    /// エディタではインスペクターの「このプリセットをシーンにかける」で見え方を確かめられる。
    /// </summary>
    [DisallowMultipleComponent]
    public class SceneEnvironment : MonoBehaviour
    {
        public enum Source { Fixed, PlayerTime }

        [Tooltip("Fixed：下のプリセット　PlayerTime：プレイヤーが選んだ時間帯のプリセット")]
        public Source source = Source.Fixed;
        [Tooltip("Fixed のときに使うプリセット")]
        public EnvironmentPreset preset;

        [Header("シーンのもの")]
        [Tooltip("空気に合わせて向き・色・強さを変える平行光源（太陽・月明かり）。屋内なら空でよい")]
        public Light sun;
        [Tooltip("月のオブジェクト（夜だけ出す）。無ければ空でよい")]
        public GameObject moon;
        [Tooltip("映すカメラ（空ならメインカメラ）")]
        public Camera cam;
        [Tooltip("画面の仕上げを入れる Volume（空なら再生時に作る）")]
        public Volume post;

        [Header("移り変わり")]
        [Tooltip("TransitionTo で秒数を渡さないときに、移り変わるのにかける秒数")]
        public float transitionSeconds = 1.5f;

        /// <summary>今のシーンの SceneEnvironment（無ければ null）。</summary>
        public static SceneEnvironment Active { get; private set; }

        /// <summary>今かけている（移り変わりの途中なら、行き先の）プリセット。</summary>
        public EnvironmentPreset Current { get; private set; }

        /// <summary>移り変わりの途中か。</summary>
        public bool Transitioning { get { return from != null; } }

        /// <summary>見え方が変わったとき（移り変わりの途中は毎フレーム）に、そのときの値で呼ばれる。</summary>
        public event System.Action<EnvironmentPreset> Changed;

        /// <summary>天気の見え方（Weather.Look）。変えるとすぐ見え方に入る（降るもの・ワイパーなどは RainFX が受け持つ）。</summary>
        public WeatherLook Weather
        {
            get { return weather; }
            set
            {
                weather = value;
                if (Current != null && !Transitioning) Write(Current, true);   // 移り変わりの途中なら、次のフレームで入る
            }
        }

        /// <summary>天気の種類（見え方は Weather.Look の値）。</summary>
        public void SetWeather(WeatherKind k) { Weather = DekotoraLegend.Weather.Look(k); }

        WeatherLook weather;
        bool ready;

        // 移り変わり
        EnvironmentPreset from;
        float elapsed, duration;
        EnvironmentPreset blend;      // 途中の値（その場で作る）
        Material blendSky;            // 途中の空（同じシェーダーの空どうしなら混ぜる）
        Volume postBlend;             // 行き先の画面の仕上げ（重みを 0 → 1 にする）

        void Awake()
        {
            Active = this;
            EnsureReady();
            if (Application.isPlaying) EnvironmentDebugKeys.AttachTo(this);   // F6〜F8 で天気・時間帯・街灯の色を確かめる（エディタ・開発用ビルドだけ）
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
            if (blend != null) Destroy(blend);
            if (blendSky != null) Destroy(blendSky);
        }

        void Start()
        {
            // ほかの部品が先に別のプリセットをかけていれば、それを残す
            if (Current == null) Apply(StartPreset);
        }

        /// <summary>はじめにかけるプリセット。</summary>
        public EnvironmentPreset StartPreset
        {
            get
            {
                if (source == Source.PlayerTime) return EnvironmentCatalog.ForTime(TimeOfDay.Current);
                return preset != null ? preset : EnvironmentCatalog.ForTime(TimeOfDay.Mode.Night);
            }
        }

        /// <summary>
        /// シーンの SceneEnvironment を探す。無ければ「Environment」を作る（コードで組み立てるシーン用。source は PlayerTime）。
        /// 渡したカメラ・光・月は、空いている欄にだけ入れる。
        /// </summary>
        public static SceneEnvironment FindOrCreate(Camera cam, Light sun, GameObject moon)
        {
            SceneEnvironment env = Object.FindAnyObjectByType<SceneEnvironment>();
            if (env == null)
            {
                GameObject go = new GameObject("Environment");
                env = go.AddComponent<SceneEnvironment>();
                env.source = Source.PlayerTime;
            }
            env.Bind(cam, sun, moon);
            return env;
        }

        /// <summary>カメラ・光・月のうち、空いている欄を埋める。</summary>
        public void Bind(Camera camera, Light light, GameObject moonObject)
        {
            if (cam == null && camera != null)
            {
                cam = camera;
                if (Application.isPlaying) NightVisuals.PrepareCamera(cam);
            }
            if (sun == null) sun = light;
            if (moon == null) moon = moonObject;
        }

        /// <summary>はじめのプリセット（PlayerTime なら今の時間帯）をかけ直す。</summary>
        public void ApplyStart() { Apply(StartPreset); }

        /// <summary>プリセットをすぐにかける（移り変わりの途中なら打ち切る）。</summary>
        public void Apply(EnvironmentPreset p)
        {
            if (p == null) return;
            EnsureReady();
            EndTransition();
            Current = p;
            Write(p, false);
        }

        /// <summary>今の見え方から、プリセット p へなめらかに移る（seconds を省くと transitionSeconds）。</summary>
        public void TransitionTo(EnvironmentPreset p, float seconds = -1f)
        {
            if (p == null) return;
            if (seconds < 0f) seconds = transitionSeconds;
            if (Current == null || seconds <= 0f || !Application.isPlaying || p == Current) { Apply(p); return; }
            EnsureReady();
            // 途中で行き先が変わったら、今の途中の見え方から移り直す
            EnvironmentPreset start = Current;
            if (Transitioning)
            {
                start = ScriptableObject.CreateInstance<EnvironmentPreset>();
                start.hideFlags = HideFlags.DontSave;
                EnvironmentPreset.Lerp(blend, blend, 0f, start);
                start.skybox = blend.skybox == blendSky ? from.skybox : blend.skybox;   // その場の空は消すので元の材質にする
                start.post = from.post;
                EndTransition();
            }
            from = start;
            Current = p;
            elapsed = 0f;
            duration = seconds;
            Step(0f);
        }

        void Update()
        {
            if (!Transitioning) return;
            elapsed += Time.unscaledDeltaTime;
            if (elapsed >= duration)
            {
                EnvironmentPreset to = Current;
                Apply(to);   // 最後は行き先そのものをかける（映り込みもここで作る）
                return;
            }
            Step(Mathf.SmoothStep(0f, 1f, elapsed / duration));
        }

        /// <summary>移り変わりの途中（t：0〜1）の見え方を書く。</summary>
        void Step(float t)
        {
            if (blend == null)
            {
                blend = ScriptableObject.CreateInstance<EnvironmentPreset>();
                blend.name = "Blend";
                blend.hideFlags = HideFlags.DontSave;
            }
            EnvironmentPreset.Lerp(from, Current, t, blend);

            // 空：同じシェーダーの空どうしなら材質ごと混ぜる（そうでなければ半分で切り替わる）
            if (from.skybox != null && Current.skybox != null && from.skybox.shader == Current.skybox.shader && from.skybox != Current.skybox)
            {
                if (blendSky == null || blendSky.shader != from.skybox.shader)
                {
                    if (blendSky != null) Destroy(blendSky);
                    blendSky = new Material(from.skybox) { name = "BlendSky", hideFlags = HideFlags.DontSave };
                }
                blendSky.Lerp(from.skybox, Current.skybox, t);
                blend.skybox = blendSky;
            }

            // 画面の仕上げ：元の Volume に元の仕上げ、上に重ねた Volume に行き先の仕上げを、重みを変えて重ねる
            blend.post = null;   // Volume はここで扱う
            EnvironmentApplier.Apply(blend, cam, sun, moon, null, false, weather, true);
            CrossFadePost(from.post, Current.post, t);
            if (Changed != null) Changed(blend);
        }

        void CrossFadePost(VolumeProfile a, VolumeProfile b, float t)
        {
            if (post == null) return;
            if (postBlend == null)
            {
                GameObject go = new GameObject("EnvironmentPostBlend");
                go.transform.SetParent(post.transform.parent != null ? post.transform.parent : transform, false);
                postBlend = go.AddComponent<Volume>();
                postBlend.isGlobal = true;
            }
            postBlend.priority = post.priority + 1f;
            post.sharedProfile = a;
            post.enabled = a != null;
            post.weight = b != null ? 1f : 1f - t;      // 行き先に仕上げが無ければ、元の仕上げを薄くしていく
            postBlend.sharedProfile = b;
            postBlend.enabled = b != null && a != b;
            postBlend.weight = t;
        }

        void EndTransition()
        {
            if (from != null && from.hideFlags == HideFlags.DontSave && from != blend) Destroy(from);
            from = null;
            if (postBlend != null) postBlend.enabled = false;
            if (post != null) post.weight = 1f;
        }

        /// <summary>プリセットそのものを書く（天気だけ変えるときは映り込みを作り直さない）。</summary>
        void Write(EnvironmentPreset p, bool weatherOnly)
        {
            EnvironmentApplier.Apply(p, cam, sun, moon, post, !Application.isPlaying, weather, weatherOnly);
            if (Changed != null) Changed(p);
        }

        /// <summary>カメラと Volume を用意する（何度呼んでもよい）。</summary>
        void EnsureReady()
        {
            if (ready) return;
            ready = true;
            if (cam == null) cam = Camera.main;
            if (!Application.isPlaying) return;
            if (cam != null) NightVisuals.PrepareCamera(cam);   // 画面の仕上げを有効にし、HDR・アンチエイリアスを走行シーンと揃える
            if (post == null)
            {
                GameObject go = new GameObject("EnvironmentPost");
                go.transform.SetParent(transform, false);
                post = go.AddComponent<Volume>();
                post.isGlobal = true;
                post.priority = 100f;
            }
        }
    }
}
