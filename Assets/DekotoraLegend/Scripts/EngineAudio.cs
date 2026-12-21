using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// エンジン音（プログラムで作った仮の音）と BGM（カーステレオのカセット）。
    /// カセットは Resources/DekotoraBGM と Resources/Cassette の中の曲（mp3 / wav、名前順）。
    /// M キー（パッドは十字キー右）で「ランダム → 1曲目 → 2曲目 → … → 止める → ランダム」と切り替える。
    ///   ・ランダム：曲が終わるたびに、別の曲をランダムに流す
    ///   ・曲を選んだとき：その曲をくり返す
    /// 選んだものは PlayerPrefs に覚えておき、次の走行でも同じにする。曲名は NowPlaying で知らせる。
    /// </summary>
    public class EngineAudio : MonoBehaviour
    {
        public TruckController truck;

        AudioSource engine;
        AudioSource bgm;
        readonly System.Collections.Generic.List<AudioClip> tapes = new System.Collections.Generic.List<AudioClip>();

        const int Shuffle = -1;         // ランダム
        int mode = Shuffle;             // -1：ランダム、0〜：その曲をくり返す、tapes.Count：止める
        int lastTape = -1;              // ランダムで最後に流した曲（続けて同じ曲にしない）
        bool waitingNext;               // ランダムで、今の曲が終わるのを待っている
        const string PrefKey = "DekotoraLegend.Cassette";
        const float BgmVolume = 0.45f;  // 設定の音量を掛ける前の、BGM の大きさ

        /// <summary>カセットを替えたとき（曲名。止めたときは空）。</summary>
        public static System.Action<string> NowPlaying;

        // ---- 今かけているもの（デジタコの下のカセットの行 CassetteLine が見る）----
        /// <summary>曲の番号（1 から。止めているとき・曲が無いときは 0）。</summary>
        public static int NowNumber { get; private set; }
        /// <summary>曲名（止めているとき・曲が無いときは空）。</summary>
        public static string NowTitle { get; private set; }
        /// <summary>ランダムで流しているか（false なら、選んだ曲のくり返し）。</summary>
        public static bool NowShuffle { get; private set; }
        /// <summary>カセットの曲があるか。</summary>
        public static bool HasTapes { get; private set; }
        /// <summary>上のどれかが変わるたびに増える（見る側が変わったかを知るため）。</summary>
        public static int NowVersion { get; private set; }

        static void SetNow(int number, string title, bool shuffle)
        {
            NowNumber = number;
            NowTitle = title ?? "";
            NowShuffle = shuffle;
            NowVersion++;
        }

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
            if (song != null) tapes.Add(song);
            AudioClip[] more = Resources.LoadAll<AudioClip>("Cassette");
            System.Array.Sort(more, (a, b) => string.CompareOrdinal(a.name, b.name));
            tapes.AddRange(more);
            HasTapes = tapes.Count > 0;
            SetNow(0, "", false);
            if (tapes.Count == 0) return;

            bgm = gameObject.AddComponent<AudioSource>();
            GameSettings.UseBgmVolume(bgm, BgmVolume);   // 設定画面の BGM の音量を掛ける（効果音の音量は受けない）
            bgm.spatialBlend = 0f;
            mode = LoadMode();
            ApplyMode();
        }

        /// <summary>覚えておいた選び方（曲は名前で覚えるので、曲を足しても入れ替えても大丈夫）。</summary>
        int LoadMode()
        {
            string saved = PlayerPrefs.GetString(PrefKey, "random");
            if (saved == "off") return tapes.Count;
            for (int i = 0; i < tapes.Count; i++) if (tapes[i].name == saved) return i;
            return Shuffle;
        }

        void SaveMode()
        {
            PlayerPrefs.SetString(PrefKey, mode == Shuffle ? "random" : mode >= tapes.Count ? "off" : tapes[mode].name);
            PlayerPrefs.Save();
        }

        void NextTape()
        {
            mode++;
            if (mode > tapes.Count) mode = Shuffle;   // 止める → ランダムへ戻る
            SaveMode();
            ApplyMode();
        }

        void PrevTape()
        {
            mode--;
            if (mode < Shuffle) mode = tapes.Count;   // ランダム → 止める
            SaveMode();
            ApplyMode();
        }

        void ApplyMode()
        {
            waitingNext = false;
            if (mode >= tapes.Count)
            {
                bgm.Stop();
                SetNow(0, "", false);
                if (NowPlaying != null) NowPlaying("");
                return;
            }
            if (mode == Shuffle) { PlayRandom(); return; }
            bgm.clip = tapes[mode];
            bgm.loop = true;
            bgm.Play();
            SetNow(mode + 1, TapeName(tapes[mode]), false);
            if (NowPlaying != null) NowPlaying(TapeName(tapes[mode]) + "（くり返し）");
        }

        void PlayRandom()
        {
            int pick = 0;
            if (tapes.Count > 1)
            {
                pick = Random.Range(0, tapes.Count - 1);
                if (pick >= lastTape && lastTape >= 0) pick++;   // 直前の曲は飛ばす
            }
            lastTape = pick;
            bgm.clip = tapes[pick];
            bgm.loop = false;
            bgm.Play();
            waitingNext = true;
            SetNow(pick + 1, TapeName(tapes[pick]), true);
            if (NowPlaying != null) NowPlaying("ランダム ─ " + TapeName(tapes[pick]));
        }

        static string TapeName(AudioClip c)
        {
            if (c.name == "DekotoraBGM") return "デコトラ・レジェンド テーマ";
            string n = c.name;
            int u = n.IndexOf('_');
            return u >= 0 && u < 4 ? n.Substring(u + 1) : n;   // 「01_夜街道ブルース」→「夜街道ブルース」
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
            if (bgm != null) GameSettings.UseBgmVolume(bgm, BgmVolume);   // 設定画面で変えたらすぐ効くように
            if (GameInput.MusicPressed && bgm != null) NextTape();
            else if (GameInput.MusicPrevPressed && bgm != null) PrevTape();
            // ランダムのとき、曲が最後まで流れたら次の曲へ（一時停止中は位置が 0 に戻らないので進まない）
            if (waitingNext && bgm != null && !bgm.isPlaying && bgm.timeSamples == 0) PlayRandom();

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
