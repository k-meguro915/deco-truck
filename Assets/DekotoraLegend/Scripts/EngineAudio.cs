using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// エンジン音（プログラムで作った仮の音）と BGM。
    /// BGM は Resources/DekotoraBGM（mp3 / wav）があれば流す。M キーで切り替え。
    /// </summary>
    public class EngineAudio : MonoBehaviour
    {
        public TruckController truck;

        AudioSource engine;
        AudioSource bgm;

        public bool HasBgm { get { return bgm != null && bgm.clip != null; } }

        void Start()
        {
            engine = gameObject.AddComponent<AudioSource>();
            engine.clip = MakeEngineClip();
            engine.loop = true;
            engine.volume = 0f;
            engine.spatialBlend = 0f;
            engine.Play();

            AudioClip song = Resources.Load<AudioClip>("DekotoraBGM");
            if (song != null)
            {
                bgm = gameObject.AddComponent<AudioSource>();
                bgm.clip = song;
                bgm.loop = true;
                bgm.volume = 0.45f;
                bgm.spatialBlend = 0f;
                bgm.Play();
            }
        }

        static AudioClip MakeEngineClip()
        {
            const int rate = 44100;
            const int samples = rate; // 1秒ループ
            float[] data = new float[samples];
            System.Random rng = new System.Random(7);
            const float baseHz = 40f; // 1秒でちょうど整数周期になる周波数
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / rate;
                float phase = t * baseHz;
                float saw = 2f * (phase - Mathf.Floor(phase + 0.5f));
                float sub = Mathf.Sin(2f * Mathf.PI * baseHz * 0.5f * t);
                float third = Mathf.Sin(2f * Mathf.PI * baseHz * 3f * t) * 0.3f;
                float noise = ((float)rng.NextDouble() * 2f - 1f) * 0.08f;
                data[i] = (saw * 0.35f + sub * 0.45f + third + noise) * 0.5f;
            }
            AudioClip clip = AudioClip.Create("EngineLoop", samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        void Update()
        {
            if (GameInput.MusicPressed && bgm != null)
            {
                if (bgm.isPlaying) bgm.Pause(); else bgm.UnPause();
            }

            if (truck == null || engine == null) return;
            bool driving = truck.ControlEnabled || truck.ReplayDriven;
            float speed01 = Mathf.Clamp01(truck.SpeedKmh / 150f);
            float throttle = driving ? truck.ThrottleInput : 0f;
            float wantPitch = 0.7f + speed01 * 1.3f + throttle * 0.25f;
            float wantVolume = driving ? 0.16f + throttle * 0.12f : 0.05f;
            // エンジンのパーツ（チューンなど）で音の高さと大きさが変わる
            EnginePart ep = truck.State != null ? truck.State.Equipped<EnginePart>(PartCategory.Engine) : null;
            if (ep != null) { wantPitch *= ep.soundPitch; wantVolume *= ep.soundVolume; }
            engine.pitch = Mathf.Lerp(engine.pitch, wantPitch, 6f * Time.deltaTime);
            engine.volume = Mathf.Lerp(engine.volume, wantVolume, 4f * Time.deltaTime);
        }
    }
}
