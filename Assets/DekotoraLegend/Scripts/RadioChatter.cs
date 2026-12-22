using System;
using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 無線。走っている途中で配車係・仲間のトラック・銀河丸・届け先から声がかかる。
    /// 声が入ると「ザッ」という音と、車内の無線機のランプが点滅する。画面の下に話した内容を出す。
    /// 配車係の追加便のように、Y（受ける）／N（断る）で答えるものもある。
    /// </summary>
    public class RadioChatter : MonoBehaviour
    {
        public const string Dispatcher = "配車係・松田";
        public const string Buddy = "仲間「浪花丸」";

        class Message
        {
            public string speaker, text;
            public Color color;
            public Action onYes, onNo;
            public bool Ask { get { return onYes != null; } }
            // 選んで答える無線（Choose）：答えの名前・締め切り・保留できる間
            public string yesLabel, noLabel, holdNote;
            public Func<bool> expired, holding;
            public Action onTimeout;
            public bool Holding { get { return holding != null && holding(); } }
        }

        readonly Queue<Message> queue = new Queue<Message>();
        Message current;
        float shownUntil, nextAt;
        AudioSource src;
        AudioClip squelch;
        Renderer lamp;
        Material lampOn, lampOff;
        GUIStyle sText, sSpeaker, sKey;
        Texture2D panelTex;

        /// <summary>true の間は画面に出さない（撮影モードなど）。</summary>
        public Func<bool> Hidden;

        public bool Busy { get { return current != null || queue.Count > 0; } }

        /// <summary>OnGUI で描くか。走行画面に無線機（RadioPanel）があるときは false にして、そちらに出す。</summary>
        public bool drawGui = true;

        // ---- 今の無線（RadioPanel が見る）----
        /// <summary>画面に出すものがあるか（流れていて、隠していない）。</summary>
        public bool Showing { get { return current != null && (Hidden == null || !Hidden()); } }
        public string NowSpeaker { get { return current != null ? current.speaker : ""; } }
        public string NowText { get { return current != null ? current.text : ""; } }
        public Color NowColor { get { return current != null ? current.color : Color.white; } }
        /// <summary>答える無線か。</summary>
        public bool NowAsk { get { return current != null && current.Ask; } }
        public string NowYesLabel { get { return current != null && current.yesLabel != null ? current.yesLabel : "受ける"; } }
        public string NowNoLabel { get { return current != null && current.noLabel != null ? current.noLabel : "断る"; } }
        /// <summary>保留中（分岐の直前など）なら、その注意。そうでなければ空。</summary>
        public string NowHoldNote { get { return current != null && current.Ask && current.Holding && current.holdNote != null ? current.holdNote : ""; } }
        /// <summary>答えの締め切りまでの残り（1→0）。締め切りが時間で決まらない無線（Choose）は -1。</summary>
        public float NowTimeLeft
        {
            get
            {
                if (current == null || !current.Ask || current.expired != null) return -1f;
                return Mathf.Clamp01((shownUntil - Time.unscaledTime) / 12f);
            }
        }
        /// <summary>新しい無線が出るたびに増える（RadioPanel が出し直す合図）。</summary>
        public int NowVersion { get; private set; }

        public static RadioChatter Attach(GameObject host, TruckController truck)
        {
            RadioChatter r = host.AddComponent<RadioChatter>();
            r.src = host.AddComponent<AudioSource>();
            r.src.playOnAwake = false;
            r.src.spatialBlend = 0f;
            r.src.volume = 0.5f;
            r.squelch = MakeSquelch();
            // 車内の無線機（助手席側のダッシュ）の表示ランプ。声が入ると赤く点滅する
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "RadioLamp";
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(truck.transform, false);
            g.transform.localPosition = new Vector3(-0.705f, 1.638f, 4.371f);
            g.transform.localScale = new Vector3(0.016f, 0.01f, 0.004f);
            g.layer = truck.gameObject.layer;
            r.lamp = g.GetComponent<Renderer>();
            r.lampOn = Prim.Mat(new Color(1f, 0.15f, 0.08f), 8f);
            r.lampOff = Prim.Mat(new Color(0.15f, 0.9f, 0.3f), 2f);
            r.lamp.sharedMaterial = r.lampOff;
            return r;
        }

        public void Clear()
        {
            queue.Clear();
            current = null;
        }

        public void Say(string speaker, string text, Color color)
        {
            queue.Enqueue(new Message { speaker = speaker, text = text, color = color });
        }

        public void Say(string speaker, string text) { Say(speaker, text, SpeakerColor(speaker)); }

        /// <summary>Y／N で答える無線。答えないまま 12 秒たつと断ったことになる。</summary>
        public void Ask(string speaker, string text, Action yes, Action no)
        {
            queue.Enqueue(new Message { speaker = speaker, text = text, color = SpeakerColor(speaker), onYes = yes, onNo = no ?? (() => { }) });
        }

        /// <summary>
        /// 2 つから選んで答える無線（Y／N、パッドは A／B）。expired が true になるまで待つ（答えなければ timeout）。
        /// holding が true の間（分岐の直前など）は「保留中」と出して締め切りを延ばす。答えるのはいつでもよい。
        /// </summary>
        public void Choose(string speaker, string text, string yesLabel, string noLabel, Action yes, Action no, Action timeout,
            Func<bool> expired, Func<bool> holding, string holdNote)
        {
            queue.Enqueue(new Message
            {
                speaker = speaker, text = text, color = SpeakerColor(speaker), onYes = yes, onNo = no ?? (() => { }),
                yesLabel = yesLabel, noLabel = noLabel, expired = expired, holding = holding, holdNote = holdNote,
                onTimeout = timeout ?? (() => { }),
            });
        }

        static Color SpeakerColor(string speaker)
        {
            if (speaker == RivalTruck.RivalName) return new Color(0.45f, 0.7f, 1f);
            if (speaker == Dispatcher) return new Color(1f, 0.82f, 0.35f);
            if (speaker == Buddy) return new Color(0.5f, 1f, 0.6f);
            return new Color(1f, 0.6f, 0.75f);
        }

        void Update()
        {
            float t = Time.unscaledTime;
            if (current == null && queue.Count > 0 && t >= nextAt)
            {
                current = queue.Dequeue();
                NowVersion++;
                shownUntil = t + (current.Ask ? 12f : Mathf.Clamp(2.5f + current.text.Length * 0.09f, 4f, 8f));
                if (src != null && squelch != null) src.PlayOneShot(squelch, 0.55f);
            }
            if (current != null)
            {
                if (current.Ask && current.expired != null)
                {
                    if (GameInput.YesPressed) { Action a = current.onYes; Finish(); a(); }
                    else if (GameInput.NoPressed) { Action a = current.onNo; Finish(); a(); }
                    else if (!current.Holding && current.expired()) { Action a = current.onTimeout; Finish(); a(); }
                }
                else if (current.Ask)
                {
                    if (GameInput.YesPressed) { Action a = current.onYes; Finish(); a(); }
                    else if (GameInput.NoPressed || t > shownUntil) { Action a = current.onNo; Finish(); a(); }
                }
                else if (t > shownUntil) Finish();
            }
            if (lamp != null)
                lamp.sharedMaterial = current != null && Mathf.Repeat(t * 3f, 1f) < 0.6f ? lampOn : lampOff;
        }

        void Finish()
        {
            current = null;
            nextAt = Time.unscaledTime + 0.6f;
        }

        void EnsureStyles()
        {
            if (sText != null) return;
            Font font = Font.CreateDynamicFontFromOSFont(
                new[] { "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS Gothic", "Hiragino Sans", "Noto Sans CJK JP" }, 26);
            sText = new GUIStyle(GUI.skin.label) { font = font, fontSize = 27, richText = true, wordWrap = true };
            sText.normal.textColor = Color.white;
            sSpeaker = new GUIStyle(sText) { fontSize = 22, fontStyle = FontStyle.Bold, wordWrap = false };
            sKey = new GUIStyle(sText) { fontSize = 22, alignment = TextAnchor.MiddleRight, wordWrap = false };
            panelTex = new Texture2D(1, 1);
            panelTex.SetPixel(0, 0, new Color(0.02f, 0.03f, 0.05f, 0.82f));
            panelTex.Apply();
        }

        void OnGUI()
        {
            if (!drawGui || current == null || (Hidden != null && Hidden())) return;
            EnsureStyles();
            float scale = Mathf.Min(Screen.height / 1080f, Screen.width / 1760f);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            bool hold = current.Ask && current.Holding;
            Rect r = new Rect(w * 0.5f - 520f, h - 400f - (hold ? 36f : 0f), 1040f, (current.Ask ? 150f : 118f) + (hold ? 36f : 0f));
            GUI.DrawTexture(r, panelTex);
            GUI.color = current.color;
            GUI.DrawTexture(new Rect(r.x, r.y, 8f, r.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            string hex = ColorUtility.ToHtmlStringRGB(current.color);
            GUI.Label(new Rect(r.x + 24f, r.y + 8f, 700f, 32f), "<color=#9aa4b0>［無線］</color>　<color=#" + hex + ">" + current.speaker + "</color>", sSpeaker);
            GUI.Label(new Rect(r.x + 24f, r.y + 42f, r.width - 48f, 80f), current.text, sText);
            if (current.Ask && current.yesLabel != null)
            {
                string ka = InputBindings.Describe(BindAction.RadioYes, GameInput.PadConnected), kb = InputBindings.Describe(BindAction.RadioNo, GameInput.PadConnected);
                GUI.Label(new Rect(r.x + 24f, r.y + r.height - 40f, r.width - 48f, 32f),
                    "<color=#9fe8ff>" + ka + "：" + current.yesLabel + "</color>　　<color=#9fe8ff>" + kb + "：" + current.noLabel + "</color>", sKey);
                if (hold && !string.IsNullOrEmpty(current.holdNote))
                    GUI.Label(new Rect(r.x + 24f, r.y + r.height - 76f, r.width - 48f, 32f), "<color=#ffe08a>" + current.holdNote + "</color>", sKey);
            }
            else if (current.Ask)
                GUI.Label(new Rect(r.x + 24f, r.y + r.height - 40f, r.width - 48f, 32f),
                    "<color=#66ff99>" + InputBindings.Describe(BindAction.RadioYes, GameInput.PadConnected) + "：受ける</color>　　<color=#ff8877>"
                        + InputBindings.Describe(BindAction.RadioNo, GameInput.PadConnected) + "：断る</color>", sKey);
        }

        /// <summary>無線の「ザッ」という音と、短い2回のピッ。</summary>
        static AudioClip MakeSquelch()
        {
            const int rate = 44100;
            int n = (int)(rate * 0.42f);
            float[] d = new float[n];
            System.Random rnd = new System.Random(5);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.35f;
                float hiss = (noise - lp) * (t < 0.22f ? 0.55f * (1f - t / 0.22f) + 0.15f : 0f);
                float beep = 0f;
                if ((t > 0.24f && t < 0.3f) || (t > 0.34f && t < 0.4f))
                    beep = Mathf.Sin(2f * Mathf.PI * 1850f * t) * 0.25f;
                d[i] = Mathf.Clamp(hiss + beep, -1f, 1f);
            }
            AudioClip c = AudioClip.Create("Squelch", n, 1, rate, false);
            c.SetData(d, 0);
            return c;
        }
    }
}
