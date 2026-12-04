using UnityEngine;
using UnityEngine.Rendering;

namespace DekotoraLegend
{
    /// <summary>
    /// 環境プリセット（アセット）。1つの見え方（夜の街・昼の屋外・車庫の中など）に要る設定をまとめて持つ。
    /// 空・太陽（夜は月明かり）・まわりの明るさ・霧・映り込み・街の明かり・画面の仕上げ（URP の VolumeProfile）。
    /// Resources/Environments に置き、アセットのファイル名が ID になる（EnvironmentCatalog）。
    /// シーンでは SceneEnvironment がこれを受け取って、EnvironmentApplier でかける。
    /// 新しいプリセットは、Project ウィンドウの右クリック「作成 → デコトラ・レジェンド → 環境プリセット」で作れる。
    /// </summary>
    [CreateAssetMenu(menuName = "デコトラ・レジェンド/環境プリセット", fileName = "NewEnvironment")]
    public class EnvironmentPreset : ScriptableObject
    {
        public enum Reflection
        {
            None,       // 映り込みなし（トラックに付いた反射プローブだけ）
            Sky,        // 空（skybox）を写した映り込み（再生時に作る）
            NightCity,  // 夜の街明かりの映り込み（再生時に作る）
            Cubemap,    // 指定した Cubemap
        }

        [Tooltip("インスペクターやボタンに出す名前")]
        public string displayName = "環境";

        [Header("空")]
        [Tooltip("空の材質（Dekotora/Sky。夜空の星や街明かりの照り返しも出せる）。空なら background の色で塗りつぶす")]
        public Material skybox;
        [Tooltip("空の材質が無いときの背景の色（夜空・屋内の暗がり）")]
        public Color background = new Color(0.035f, 0.04f, 0.085f);

        [Header("太陽・月明かり（シーンの平行光源）")]
        public bool sunEnabled = true;
        [Tooltip("高さの角度（度）。上ほど大きい")]
        public float sunElevation = 48f;
        [Tooltip("向き（度）")]
        public float sunAzimuth = -35f;
        public Color sunColor = new Color(0.6f, 0.7f, 1f);
        public float sunIntensity = 0.35f;
        public LightShadows sunShadows = LightShadows.Soft;
        [Tooltip("月（シーンに置いた月のオブジェクト）を出すか")]
        public bool showMoon;

        [Header("まわりの明るさ")]
        [Tooltip("Flat：1色　Trilight：空・地平・地面の3色")]
        public AmbientMode ambientMode = AmbientMode.Flat;
        [Tooltip("Flat のときはこの色だけを使う")]
        public Color ambientSky = new Color(0.16f, 0.18f, 0.27f);
        public Color ambientEquator = new Color(0.16f, 0.18f, 0.27f);
        public Color ambientGround = new Color(0.08f, 0.08f, 0.1f);

        [Header("霧")]
        public bool fog = true;
        public Color fogColor = new Color(0.035f, 0.04f, 0.085f);
        public float fogStart = 120f;
        public float fogEnd = 900f;
        [Tooltip("遠くまで描くカメラ（高速道路など、描く距離 2000 m 超）のときの霧の始まり。0 なら fogStart のまま")]
        public float fogStartFar;
        [Tooltip("遠くまで描くカメラのときの霧の終わり。0 なら fogEnd のまま")]
        public float fogEndFar;

        [Header("映り込み（メッキ・ガラス）")]
        public Reflection reflection = Reflection.NightCity;
        [Tooltip("reflection が Cubemap のときに使う")]
        public Cubemap cubemap;
        [Range(0f, 2f)] public float reflectionIntensity = 1f;

        [Header("昼の明るさ")]
        [Tooltip("0 夜〜1 昼（朝・夕方 0.6）。濡れた路面の照り返しや、トラックの映り込みの背景、走行の景色の作り分けに使う")]
        [Range(0f, 1f)] public float daylight;

        [Header("街の明かり")]
        [Tooltip("窓・看板・街灯の明るさの倍率（夜 1、夕方 0.6、朝 0.18、昼 0.05）。0.3 以下で街灯のライトを消す")]
        [Range(0f, 1f)] public float cityLights = 1f;
        [Tooltip("街灯の色（ナトリウム灯のオレンジ、LED の白など）。看板・窓の色は変えない")]
        public Color streetLightColor = new Color(1f, 0.52f, 0.16f);
        [Tooltip("街灯の色を混ぜる量（0：作ったときの色のまま、1：上の色にする）")]
        [Range(0f, 1f)] public float streetLightTint;

        [Header("画面の仕上げ")]
        [Tooltip("光のにじみ・色合いなど（URP の VolumeProfile）。空なら仕上げなし")]
        public VolumeProfile post;

        /// <summary>標準のプリセットの値の版。古いアセットは EnvironmentAssetGenerator が足りない値を足す。</summary>
        public const int CurrentDataVersion = 2;   // 1：昼の明るさ・遠くの霧　2：Dekotora/Sky の空・街灯の色
        [HideInInspector] public int dataVersion;   // 前の版のアセットには無い値なので、読み込むと 0 になる

        /// <summary>描く距離に合った霧の始まり・終わり。</summary>
        public float FogStartFor(Camera cam) { return IsFar(cam) && fogStartFar > 0f ? fogStartFar : fogStart; }
        public float FogEndFor(Camera cam) { return IsFar(cam) && fogEndFar > 0f ? fogEndFar : fogEnd; }
        static bool IsFar(Camera cam) { return cam != null && cam.farClipPlane > 2000f; }

        /// <summary>
        /// a と b のあいだ（t：0 で a、1 で b）の値を into に書く（移り変わりの途中の見え方。SceneEnvironment が使う）。
        /// 空の材質・映り込み・画面の仕上げは混ぜられないので、ここでは t が半分を越えたら b にする（SceneEnvironment が別に混ぜる。
        /// 朝・昼・夕方・夜の空は同じシェーダー（Dekotora/Sky）なので、材質ごと混ざる）。
        /// 片方で太陽が消えているときは、もう片方の向き・色のまま強さだけを 0 から変える。霧が片方だけのときは、霧の無い側をごく遠くとみなす。
        /// </summary>
        public static void Lerp(EnvironmentPreset a, EnvironmentPreset b, float t, EnvironmentPreset into)
        {
            bool late = t >= 0.5f;
            EnvironmentPreset near = late ? b : a;
            into.displayName = near.displayName;
            into.skybox = near.skybox;
            into.background = Color.Lerp(a.background, b.background, t);

            // 太陽・月明かり
            EnvironmentPreset sa = a.sunEnabled ? a : b, sb = b.sunEnabled ? b : a;
            into.sunEnabled = a.sunEnabled || b.sunEnabled;
            into.sunElevation = Mathf.LerpAngle(sa.sunElevation, sb.sunElevation, t);
            into.sunAzimuth = Mathf.LerpAngle(sa.sunAzimuth, sb.sunAzimuth, t);
            into.sunColor = Color.Lerp(sa.sunColor, sb.sunColor, t);
            into.sunIntensity = Mathf.Lerp(a.sunEnabled ? a.sunIntensity : 0f, b.sunEnabled ? b.sunIntensity : 0f, t);
            into.sunShadows = (late ? sb : sa).sunShadows;
            into.showMoon = near.showMoon;

            // まわりの明るさ（どちらかが3色なら3色で混ぜる。1色のプリセットは地平も同じ色を持っている）
            into.ambientMode = a.ambientMode == AmbientMode.Trilight || b.ambientMode == AmbientMode.Trilight ? AmbientMode.Trilight : a.ambientMode;
            into.ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t);
            into.ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, t);
            into.ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, t);

            // 霧
            const float NoFog = 100000f;
            into.fog = a.fog || b.fog;
            into.fogColor = Color.Lerp(a.fog ? a.fogColor : b.fogColor, b.fog ? b.fogColor : a.fogColor, t);
            into.fogStart = Mathf.Lerp(a.fog ? a.fogStart : NoFog, b.fog ? b.fogStart : NoFog, t);
            into.fogEnd = Mathf.Lerp(a.fog ? a.fogEnd : NoFog, b.fog ? b.fogEnd : NoFog, t);
            into.fogStartFar = Mathf.Lerp(a.fog ? Far(a.fogStartFar, a.fogStart) : NoFog, b.fog ? Far(b.fogStartFar, b.fogStart) : NoFog, t);
            into.fogEndFar = Mathf.Lerp(a.fog ? Far(a.fogEndFar, a.fogEnd) : NoFog, b.fog ? Far(b.fogEndFar, b.fogEnd) : NoFog, t);

            into.reflection = near.reflection;
            into.cubemap = near.cubemap;
            into.reflectionIntensity = Mathf.Lerp(a.reflectionIntensity, b.reflectionIntensity, t);
            into.daylight = Mathf.Lerp(a.daylight, b.daylight, t);
            into.cityLights = Mathf.Lerp(a.cityLights, b.cityLights, t);
            // 街灯の色：混ぜる量が 0 の側は、もう片方の色のまま量だけ変える
            into.streetLightColor = Color.Lerp(a.streetLightTint > 0f ? a.streetLightColor : b.streetLightColor,
                b.streetLightTint > 0f ? b.streetLightColor : a.streetLightColor, t);
            into.streetLightTint = Mathf.Lerp(a.streetLightTint, b.streetLightTint, t);
            into.post = near.post;
            into.dataVersion = CurrentDataVersion;
        }

        static float Far(float far, float normal) { return far > 0f ? far : normal; }

        /// <summary>プリセットの ID（アセットのファイル名）。</summary>
        public string Id { get { return name; } }

        /// <summary>空の材質を使うか。</summary>
        public bool HasSky { get { return skybox != null; } }
    }
}
