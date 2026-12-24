using UnityEngine;

namespace DekotoraLegend
{
    public enum Blinker { Off, Left, Right, Hazard }

    /// <summary>
    /// クラクション（ホーン）とウインカー。
    /// ・H 長押しでホーン。音は付けているヤンキーホーンのパーツ（HornPart）で決まる（なし＝普通のエアホーン）。
    /// ・Z 左ウインカー、X 右ウインカー、B ハザード。同じキーでもう一度押すと消える。
    /// ・曲がり終えてハンドルが戻ると自動で消える（車線変更くらいでは消えないので、自分で消す）。
    /// 音はプログラムで作っている。
    /// </summary>
    public class TruckSignals : MonoBehaviour
    {
        public TruckController truck;

        public Blinker Mode { get; private set; }
        /// <summary>いま点灯している瞬間か（画面のランプ表示用）。</summary>
        public bool LampOn { get; private set; }
        public bool HornHeld { get; private set; }

        AudioSource hornSrc, tickSrc;
        AudioClip[] hornClips = new AudioClip[4];
        AudioClip tick, tock;
        int hornIndex;
        float hornVol, testHornUntil;
        float hornVolume = 0.55f;

        Renderer[] leftLamps, rightLamps;
        Light lightL, lightR;
        Material lampOff, lampOnMat;
        float blinkTimer, turnedDeg, lastYaw;
        bool autoSet;

        const float Period = 0.72f;   // 1分に約83回

        // ---- リプレイの再生：記録したウインカー・ホーンを見せる ----
        bool replay, replayHorn;

        public void BeginReplay()
        {
            ResetAll();
            replay = true;
        }

        public void EndReplay()
        {
            replay = false;
            ResetAll();
        }

        /// <summary>記録のコマのウインカーとホーン。sound が false なら、カチカチの音は出さない（早送り・飛ばしたとき）。</summary>
        public void ApplyReplay(Blinker mode, bool lampOn, bool horn, bool sound)
        {
            replayHorn = horn;
            if (mode != Mode) { Mode = mode; autoSet = false; }
            if (lampOn == LampOn) return;
            LampOn = lampOn;
            if (sound && tickSrc != null && (mode != Blinker.Off || !lampOn)) tickSrc.PlayOneShot(lampOn ? tick : tock);
            SetLamps(lampOn && (mode == Blinker.Left || mode == Blinker.Hazard), lampOn && (mode == Blinker.Right || mode == Blinker.Hazard));
        }

        public static TruckSignals Attach(TruckController truck)
        {
            TruckSignals s = truck.gameObject.AddComponent<TruckSignals>();
            s.truck = truck;
            s.Build();
            return s;
        }

        void Build()
        {
            hornSrc = gameObject.AddComponent<AudioSource>();
            hornSrc.loop = true;
            hornSrc.volume = 0f;
            hornSrc.spatialBlend = 0f;
            hornSrc.playOnAwake = false;
            tickSrc = gameObject.AddComponent<AudioSource>();
            tickSrc.spatialBlend = 0f;
            tickSrc.playOnAwake = false;
            tickSrc.volume = 0.5f;
            tick = MakeClick(2600f, 0.012f, "Tick");
            tock = MakeClick(1900f, 0.015f, "Tock");
            SetHorn(null);

            lampOff = Prim.Mat(new Color(0.35f, 0.18f, 0.02f), 0.05f, 0f, 0.7f);
            lampOnMat = Prim.Mat(new Color(1f, 0.45f, 0.02f), 14f, 0f, 0.7f);

            // 前（ヘッドライトの外側）・横（キャブの下）・後ろ（テールの間）
            leftLamps = new Renderer[3];
            rightLamps = new Renderer[3];
            for (int s = 0; s < 2; s++)
            {
                float sx = s == 0 ? -1f : 1f;
                Renderer[] arr = s == 0 ? leftLamps : rightLamps;
                arr[0] = Lamp("BlinkFront", new Vector3(sx * 1.14f, 1.04f, 5.135f), new Vector3(0.12f, 0.16f, 0.03f));
                arr[1] = Lamp("BlinkSide", new Vector3(sx * 1.262f, 1.32f, 3.55f), new Vector3(0.02f, 0.07f, 0.2f));
                arr[2] = Lamp("BlinkRear", new Vector3(sx * 0.82f, 0.92f, truck != null ? truck.MapZ(-5.072f) : -5.072f), new Vector3(0.17f, 0.15f, 0.02f));
                if (truck != null && truck.Is4t)
                {
                    // 4t：顔の角ウインカー・ドアの前・後ろの丸い灯の上に重ねる
                    PlaceLamp(arr[0], new Vector3(sx * 0.9f, 1.415f, 3.938f), new Vector3(0.2f, 0.046f, 0.02f), sx * 22f);
                    PlaceLamp(arr[1], new Vector3(sx * 1.075f, 1.28f, 3.55f), new Vector3(0.02f, 0.05f, 0.14f), 0f);
                    PlaceLamp(arr[2], new Vector3(sx * 0.96f, 0.86f, -4.052f), new Vector3(0.085f, 0.085f, 0.014f), 0f);
                }
            }
            lightL = BlinkLight(-1f);
            lightR = BlinkLight(1f);
            SetLamps(false, false);
            lastYaw = transform.eulerAngles.y;
        }

        static void PlaceLamp(Renderer r, Vector3 pos, Vector3 size, float yaw)
        {
            r.transform.localPosition = pos;
            r.transform.localScale = size;
            r.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        Renderer Lamp(string name, Vector3 pos, Vector3 size)
        {
            GameObject g = Prim.Box(name, transform, pos, size, lampOff);
            Collider c = g.GetComponent<Collider>();
            if (c != null) Destroy(c);
            Renderer r = g.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        Light BlinkLight(float sx)
        {
            GameObject g = new GameObject(sx < 0 ? "BlinkLightL" : "BlinkLightR");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = truck != null ? truck.MapPoint(new Vector3(sx * 1.25f, 1.1f, 4.6f)) : new Vector3(sx * 1.25f, 1.1f, 4.6f);
            Light l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.5f, 0.05f);
            l.range = 5f;
            l.intensity = 3f;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        // =====================================================================
        // 操作
        // =====================================================================
        /// <summary>
        /// 付けているヤンキーホーンのパーツ（null なら普通のエアホーン）。
        /// パーツに音（AudioClip）があればそれを、無ければラッパの数に合わせた和音をプログラムで作って鳴らす。
        /// </summary>
        public void SetHorn(HornPart part)
        {
            int count = part != null ? part.trumpetCount : 0;
            int i = count <= 0 ? 0 : count <= 2 ? 1 : count <= 4 ? 2 : 3;
            hornIndex = i;
            hornVolume = part != null ? part.volume : 0.55f;
            hornSrc.pitch = part != null ? part.pitch : 1f;
            AudioClip clip = part != null && part.sound != null ? part.sound : null;
            if (clip == null)
            {
                if (hornClips[i] == null) hornClips[i] = MakeHorn(i);
                clip = hornClips[i];
            }
            if (hornSrc.clip != clip)
            {
                bool playing = hornSrc.isPlaying;
                hornSrc.clip = clip;
                if (playing) hornSrc.Play();
            }
        }

        /// <summary>ガレージの「鳴らしてみる」用。</summary>
        public void TestHorn(float seconds)
        {
            testHornUntil = Time.unscaledTime + seconds;
        }

        public void Toggle(Blinker b)
        {
            Set(Mode == b ? Blinker.Off : b);
            autoSet = false;
        }

        /// <summary>自動運転からの指示。手で付けたものは邪魔しない。</summary>
        public void AutoRequest(Blinker b)
        {
            if (Mode == Blinker.Hazard) return;
            if (b == Blinker.Off) { if (autoSet) Set(Blinker.Off); autoSet = false; return; }
            if (Mode != b) { Set(b); autoSet = true; }
        }

        public void Set(Blinker b)
        {
            if (b == Mode) return;
            Mode = b;
            turnedDeg = 0f;
            lastYaw = transform.eulerAngles.y;
            if (b == Blinker.Off)
            {
                blinkTimer = 0f;
                if (LampOn) tickSrc.PlayOneShot(tock);
                LampOn = false;
                SetLamps(false, false);
            }
            else
            {
                blinkTimer = 0f;   // 押した瞬間に点く
                LampOn = false;
            }
        }

        public void ResetAll()
        {
            Set(Blinker.Off);
            autoSet = false;
            HornHeld = false;
            hornVol = 0f;
            if (hornSrc != null) { hornSrc.volume = 0f; hornSrc.Stop(); }
        }

        void Update()
        {
            bool driving = truck != null && truck.ControlEnabled && !replay;
            if (driving)
            {
                if (GameInput.LeftBlinkerPressed) Toggle(Blinker.Left);
                if (GameInput.RightBlinkerPressed) Toggle(Blinker.Right);
                if (GameInput.HazardPressed) Toggle(Blinker.Hazard);
            }

            // ---- ホーン：押している間だけ鳴る（立ち上がりと余韻を少し付ける）----
            HornHeld = replay ? replayHorn : (driving && GameInput.HornHeld) || Time.unscaledTime < testHornUntil;
            float want = HornHeld ? hornVolume : 0f;
            hornVol = Mathf.MoveTowards(hornVol, want, Time.unscaledDeltaTime * (HornHeld ? 9f : 5f));
            if (hornVol > 0.001f)
            {
                if (!hornSrc.isPlaying) hornSrc.Play();
                hornSrc.volume = hornVol;
            }
            else if (hornSrc.isPlaying) hornSrc.Stop();

            // ---- ウインカー（リプレイの再生中は ApplyReplay が点ける）----
            if (Mode == Blinker.Off || replay) return;

            // 曲がり終えたら自動で消す（45度以上曲がってから、ハンドルがほぼまっすぐに戻ったら）
            float yaw = transform.eulerAngles.y;
            float dy = Mathf.DeltaAngle(lastYaw, yaw);
            lastYaw = yaw;
            if (Mode == Blinker.Left && dy < 0f) turnedDeg += -dy;
            if (Mode == Blinker.Right && dy > 0f) turnedDeg += dy;
            if ((Mode == Blinker.Left || Mode == Blinker.Right) && turnedDeg > 45f && Mathf.Abs(truck.SteerAmount) < 0.12f)
            {
                Set(Blinker.Off);
                autoSet = false;
                return;
            }

            blinkTimer -= Time.deltaTime;
            if (blinkTimer <= 0f)
            {
                blinkTimer += Period * 0.5f;
                if (blinkTimer < 0f) blinkTimer = Period * 0.5f;
                LampOn = !LampOn;
                tickSrc.PlayOneShot(LampOn ? tick : tock);
                bool l = LampOn && (Mode == Blinker.Left || Mode == Blinker.Hazard);
                bool r = LampOn && (Mode == Blinker.Right || Mode == Blinker.Hazard);
                SetLamps(l, r);
            }
        }

        void SetLamps(bool l, bool r)
        {
            foreach (Renderer x in leftLamps) x.sharedMaterial = l ? lampOnMat : lampOff;
            foreach (Renderer x in rightLamps) x.sharedMaterial = r ? lampOnMat : lampOff;
            lightL.enabled = l;
            lightR.enabled = r;
        }

        // =====================================================================
        // 音を作る
        // =====================================================================
        /// <summary>
        /// 0：普通のトラックのエアホーン（低めの2音）
        /// 1：2連（明るい2音）  2：4連（長和音）  3：6連（厚い和音）
        /// 1秒でちょうど周期が合う整数の周波数にして、つなぎ目で音が切れないようにする。
        /// </summary>
        static AudioClip MakeHorn(int kind)
        {
            int[][] chords =
            {
                new[] { 277, 349 },
                new[] { 392, 494 },
                new[] { 330, 415, 494, 659 },
                new[] { 262, 330, 392, 523, 659, 784 },
            };
            int[] notes = chords[kind];
            const int rate = 44100;
            const int samples = rate;
            float[] data = new float[samples];
            float drive = kind == 0 ? 2.2f : 1.6f;    // 歪ませて金管っぽく
            for (int i = 0; i < samples; i++)
            {
                float t = (float)i / rate;
                float s = 0f;
                foreach (int f in notes)
                {
                    // 倍音を重ねたラッパの音（奇数・偶数の倍音を少しずつ）
                    float ph = 2f * Mathf.PI * f * t;
                    s += Mathf.Sin(ph) + 0.6f * Mathf.Sin(2f * ph) + 0.45f * Mathf.Sin(3f * ph)
                       + 0.3f * Mathf.Sin(4f * ph) + 0.2f * Mathf.Sin(5f * ph) + 0.12f * Mathf.Sin(6f * ph);
                }
                s /= notes.Length * 1.6f;
                // 4Hz のゆるいうなり（エアホーンらしい揺れ）
                s *= 0.9f + 0.1f * Mathf.Sin(2f * Mathf.PI * 4f * t);
                data[i] = (float)System.Math.Tanh(s * drive) * 0.8f;
            }
            AudioClip clip = AudioClip.Create("Horn" + kind, samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>ウインカーの「カチ」「コチ」。</summary>
        static AudioClip MakeClick(float hz, float len, string name)
        {
            const int rate = 44100;
            int n = Mathf.CeilToInt(rate * len * 4f);
            float[] d = new float[n];
            System.Random rng = new System.Random(3);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                float env = Mathf.Exp(-t / len);
                float noise = (float)rng.NextDouble() * 2f - 1f;
                d[i] = (Mathf.Sin(2f * Mathf.PI * hz * t) * 0.6f + noise * 0.4f) * env * 0.7f;
            }
            AudioClip c = AudioClip.Create(name, n, 1, rate, false);
            c.SetData(d, 0);
            return c;
        }
    }
}
