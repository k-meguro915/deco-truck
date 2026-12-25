using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DekotoraLegend
{
    /// <summary>撮影スタジオの画面の仕上げ：明るさ（試し撮りで自動 ＋ 手の差）・光のにじみ・ぼかし・車を照らす光。</summary>
    public class PhotoLook : MonoBehaviour
    {
        const float FlashPower = 1f;        // 「車を照らす光」が 1 のときの明るさ（雑誌の写真と同じ）

        Camera cam;
        TruckController truck;
        Light flash;
        Volume volume;
        Bloom bloom;
        ColorAdjustments color;
        DepthOfField dof;
        float auto = PhotoLens.DefaultExposure, exposure = PhotoLens.DefaultExposure;
        int meterRun;           // 試し撮りの番号（古い結果を捨てる）
        int waiting;            // 結果を待っている試し撮りの番号（無ければ 0）

        /// <summary>測った明るさに落ち着いたか。</summary>
        public bool Settled { get { return waiting == 0 && Mathf.Abs(exposure - auto) < 0.01f; } }

        public static PhotoLook Create(Transform parent, Camera cam, TruckController truck)
        {
            GameObject go = new GameObject("PhotoLook");
            go.transform.SetParent(parent, false);
            PhotoLook l = go.AddComponent<PhotoLook>();
            l.cam = cam;
            l.truck = truck;
            l.Make();
            return l;
        }

        void Make()
        {
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1.5f);
            bloom.dirtIntensity.Override(0f);
            profile.Add<ScreenSpaceLensFlare>().intensity.Override(0f);
            profile.Add<MotionBlur>().intensity.Override(0f);
            profile.Add<ChromaticAberration>().intensity.Override(0f);
            color = profile.Add<ColorAdjustments>();
            dof = profile.Add<DepthOfField>();
            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 200f;       // 環境プリセットと走行中の仕上げ（90）より後にかける
            volume.sharedProfile = profile;
            flash = PhotoLens.MakeFlash(transform);
        }

        /// <summary>毎フレーム、カメラを置いたあとに呼ぶ。focus はピントを合わせる所。</summary>
        public void Apply(float bright, float glow, float blur, float light, Vector3 focus)
        {
            exposure = Mathf.Lerp(exposure, auto, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
            color.postExposure.Override(exposure + bright);
            bloom.intensity.Override(glow);
            PhotoLens.AimFlash(flash, truck, cam.transform.position, FlashPower * light);

            dof.mode.Override(blur < 0.01f ? DepthOfFieldMode.Off : DepthOfFieldMode.Bokeh);
            if (blur < 0.01f) return;
            dof.focusDistance.Override(Mathf.Max(0.3f, Vector3.Distance(cam.transform.position, focus)));
            dof.focalLength.Override(Mathf.Clamp(36f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), 35f, 300f));
            dof.aperture.Override(Mathf.Lerp(11f, 1.4f, Mathf.Sqrt(blur)));
        }

        /// <summary>今の構図を小さく試し撮りして、明るさを決める。結果は数フレーム後に届く。</summary>
        public void Meter()
        {
            if (!SystemInfo.supportsAsyncGPUReadback) return;
            int run = waiting = ++meterRun;
            RenderTexture rt = RenderTexture.GetTemporary(160, 90, 24, RenderTextureFormat.ARGBFloat);
            Camera c = PhotoLens.ShotCamera(transform, cam, rt, false);
            c.aspect = cam.aspect;
            c.fieldOfView = cam.fieldOfView;
            c.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
            c.Render();
            c.targetTexture = null;
            Destroy(c.gameObject);
            AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBAFloat, r =>
            {
                RenderTexture.ReleaseTemporary(rt);
                if (this == null || run != meterRun) return;
                waiting = 0;
                if (!r.hasError) auto = PhotoLens.ExposureFor(r.GetData<Color>().ToArray());
            });
        }

        void OnDestroy()
        {
            if (volume != null) Destroy(volume.sharedProfile);
        }
    }
}
