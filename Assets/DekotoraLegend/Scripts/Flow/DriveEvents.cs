using System;
using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 走行イベント（企画資料「走行イベント案②　滑らかな運転とルート知識」。ゲーム内の初期仕様案）。
    ///   ・ラーメンが逃げる！：仲間の晩飯（出前のラーメン）を、次の SA・PA（無ければ届け先）まで、こぼさずに運ぶ。
    ///     急加速・急ブレーキ・急ハンドル・ぶつけると「揺れゲージ」がたまり、満タンでこぼれる（晩飯台無し）。
    ///   ・新人、そっちは逆だ！：後ろを走る迷子の新人から、無線で JCT の道を聞かれる。標識を見て「分かれる方／まっすぐ」で答える。
    ///     分岐の直前は返事を保留できる（JCT を過ぎてから答えてもよい）。正しく案内すると新人との関係が深まり、
    ///     次の便からは走り出しに、この先の JCT の道を教えてくれる。
    /// 1 便にそれぞれ 1 回まで。結果の精算に 1 行ずつ足す（AddResultLines）。
    /// </summary>
    public class DriveEvents : MonoBehaviour
    {
        public const string Rookie = "新人・ハジメ";
        const string BondFlag = "rookie_bond_";   // 新人との関係（ストーリーのフラグ rookie_bond_1, _2, … の数）

        public TruckController truck;
        public RadioChatter radio;
        /// <summary>走っている（一時停止・撮影・結果・リプレイではない）。</summary>
        public Func<bool> Running;
        /// <summary>高速を走っている間の区間（町を走っているときは null）。</summary>
        public Func<RealHighwayBuilder.Result> Highway;
        /// <summary>届け先までの残り（m）。</summary>
        public Func<float> Remaining;
        /// <summary>SA・PA・給油所の中にいる。</summary>
        public Func<bool> InService;
        public Action<string> Toast;
        public Action<string, string> Moment;
        /// <summary>true の間は画面に出さない（撮影モードなど）。</summary>
        public Func<bool> Hidden;
        /// <summary>
        /// 揺れゲージを OnGUI で描くか。デジタコの下の液晶（RamenLine）があるときは false にして、そちらに出す。
        /// </summary>
        public bool drawGui = true;

        // ---- 出前ラーメンの表示（RamenLine が見る）----
        public enum RamenView { None, Carrying, Done, Spilled }
        /// <summary>今出すもの。運び終えた・こぼしたあとは、しばらく（RamenResultSeconds）その結果を出す。</summary>
        public RamenView RamenShown
        {
            get
            {
                if (Running == null || !Running() || (Hidden != null && Hidden())) return RamenView.None;
                if (ramen == Ramen.Carrying) return RamenView.Carrying;
                if ((ramen == Ramen.Done || ramen == Ramen.Spilled) && Time.time - ramenEndedAt < RamenResultSeconds)
                    return ramen == Ramen.Done ? RamenView.Done : RamenView.Spilled;
                return RamenView.None;
            }
        }
        public const float RamenResultSeconds = 4f;
        /// <summary>こぼさずに運ぶ先（「海老名SA」「届け先」）。</summary>
        public string RamenStop { get { return stopName ?? ""; } }
        /// <summary>運ぶ先までの残り（km）。</summary>
        public float RamenKm { get { return StopDistance() / 1000f; } }
        /// <summary>揺れゲージ（0〜1。1 でこぼれる）。</summary>
        public float RamenShake { get { return shake / 100f; } }
        float ramenEndedAt = -100f;

        PlayerState state;
        JobDef job;
        float runTime;

        // ---- ラーメンが逃げる！ ----
        enum Ramen { None, Carrying, Done, Spilled }
        Ramen ramen;
        float ramenAt;                 // 走り出してから何秒で始めるか
        float shake;                   // 揺れゲージ（0〜100）
        string stopName;               // こぼさずに運ぶ先（「海老名SA」「届け先」）
        float stopS = float.NaN;       // 運ぶ先の SA・PA の分かれ目（高速の距離。届け先なら NaN）
        float lastSpeed, longAcc, latAcc;
        bool haveLast;
        float bumpUntil;

        // ---- 新人、そっちは逆だ！ ----
        enum Guide { None, Asked, Right, Wrong, NoAnswer }
        Guide guide;
        RealHighwayBuilder.JctInfo guideJct, tipJct;
        bool wantsBranch;
        string target;
        bool tipGiven;
        int bondAtStart;              // 走り出したときの新人との関係（道路情報は、前の便までに案内できていたら）
        float wrongReportAt = -1f;

        GUIStyle sTitle, sSmall;
        Texture2D panelTex;

        /// <summary>新人との関係（正しく案内した回数）。</summary>
        public static int Bond(PlayerState s)
        {
            if (s == null) return 0;
            int n = 0;
            while (n < 99 && s.story.Has(BondFlag + (n + 1))) n++;
            return n;
        }

        public void BeginRun(PlayerState s, JobDef j)
        {
            RealHighwayBuilder.Result hw0 = Highway != null ? Highway() : null;
            Debug.Log("[走行イベント] 走り出し：JCT の分かれ道 " + (hw0 != null ? hw0.jcts.Count : 0) + " か所・新人との関係 " + Bond(s));
            state = s;
            job = j;
            runTime = 0f;
            ramen = Ramen.None;
            ramenAt = UnityEngine.Random.Range(16f, 28f);
            shake = 0f;
            stopName = "";
            stopS = float.NaN;
            haveLast = false;
            guide = Guide.None;
            guideJct = tipJct = null;
            tipGiven = false;
            bondAtStart = Bond(s);
            wrongReportAt = -1f;
            if (truck != null) { truck.Incident -= OnIncident; truck.Incident += OnIncident; }
        }

        void OnDestroy()
        {
            if (truck != null) truck.Incident -= OnIncident;
        }

        float PlayerS
        {
            get
            {
                RealHighwayBuilder.Result hw = Highway != null ? Highway() : null;
                return hw != null && hw.streamer != null ? hw.streamer.PlayerS : float.NaN;
            }
        }

        void Update()
        {
            if (state == null || truck == null || Running == null || !Running()) return;
            runTime += Time.deltaTime;
            UpdateRamen();
            UpdateGuide();
        }

        // =====================================================================
        // ラーメンが逃げる！
        // =====================================================================
        void UpdateRamen()
        {
            if (ramen == Ramen.None)
            {
                if (runTime < ramenAt || truck.SpeedKmh < 45f || (radio != null && radio.Busy)) return;   // 本線を走りだしてから
                if (Remaining != null && Remaining() < 2200f) { ramenAt = float.MaxValue; return; }   // 届け先が近すぎる
                PickStop();
                ramen = Ramen.Carrying;
                shake = 0f;
                Debug.Log("[走行イベント] 出前ラーメン開始（" + stopName + " まで " + (StopDistance() / 1000f).ToString("F1") + "km）");
                haveLast = false;
                if (radio != null)
                    radio.Say(RadioChatter.Buddy, "おう、わいの晩飯のラーメン、助手席に積ませてもろたで！ " + stopName + "まで、こぼさんと運んでや。急ブレーキ・急ハンドルはあかんで！");
                if (Toast != null) Toast("出前ラーメンを " + stopName + " まで運ぶ（急加速・急ブレーキ・急ハンドルで揺れる）");
                return;
            }
            if (ramen != Ramen.Carrying) return;

            // 運ぶ先の SA・PA を通り過ぎたら、次の SA・PA（無ければ届け先）へ
            float ps = PlayerS;
            if (!float.IsNaN(stopS) && !float.IsNaN(ps) && ps > stopS + 700f)
            {
                PickStop();
                if (radio != null) radio.Say(RadioChatter.Buddy, "あっ、寄らへんのかい！ ほな " + stopName + " まで頼むで…");
            }
            // SA・PA・給油所に停まったら（届け先に着いたときは精算で）運びきり
            if (InService != null && InService() && truck.SpeedKmh < 2f)
            {
                ramen = Ramen.Done;
                ramenEndedAt = Time.time;
                if (radio != null) radio.Say(RadioChatter.Buddy, "よっしゃ、汁一滴こぼれてへん！ ええ運転するなあ。いただきます！");
                if (Toast != null) Toast("出前ラーメンを、こぼさず運びきった！");
                if (Moment != null) Moment("出前", "ラーメンを運びきった");
            }
        }

        void FixedUpdate()
        {
            if (ramen != Ramen.Carrying || truck == null || Running == null || !Running()) { haveLast = false; return; }
            float dt = Time.fixedDeltaTime;
            Vector3 v = truck.Velocity;
            float speed = Vector3.Dot(v, truck.transform.forward);
            float yaw = truck.Body != null ? truck.Body.angularVelocity.y : 0f;
            if (!haveLast) { lastSpeed = speed; longAcc = latAcc = 0f; haveLast = true; return; }
            float k = 1f - Mathf.Exp(-dt * 5f);
            longAcc = Mathf.Lerp(longAcc, (speed - lastSpeed) / dt, k);   // 前後の加速度（m/s²）
            latAcc = Mathf.Lerp(latAcc, Mathf.Abs(speed * yaw), k);        // 横の加速度（m/s²）
            lastSpeed = speed;
            // ふつうの加減速・カーブでは揺れない。急な所だけたまる。落ち着いていれば少しずつ戻る
            // （このトラックはアクセル全開で 4 m/s² ほど出る。全開のまま 10 秒ほど、強いブレーキなら 5 秒ほどで満タン）
            float add = Mathf.Max(0f, Mathf.Abs(longAcc) - 2.6f) * 7f + Mathf.Max(0f, latAcc - 2.2f) * 9f;
            if (Time.time < bumpUntil) add += 30f;
            shake = add > 0.01f ? Mathf.Min(100f, shake + add * dt) : Mathf.Max(0f, shake - 5f * dt);
            if (shake >= 100f) Spill();
        }

        void OnIncident(string message)
        {
            if (ramen != Ramen.Carrying) return;
            shake = Mathf.Min(100f, shake + 30f);   // ぶつけた・擦った
            bumpUntil = Time.time + 0.3f;
            if (shake >= 100f) Spill();
        }

        void Spill()
        {
            if (ramen != Ramen.Carrying) return;
            ramen = Ramen.Spilled;
            ramenEndedAt = Time.time;
            shake = 100f;
            Debug.Log("[走行イベント] 出前ラーメンがこぼれた（前後 " + longAcc.ToString("F1") + "・横 " + latAcc.ToString("F1") + " m/s²）");
            if (state != null) state.fatigue = Mathf.Min(100f, state.fatigue + 8f);   // 晩飯抜きでくたびれる
            if (radio != null) radio.Say(RadioChatter.Buddy, "あああ！ わいのラーメンがーっ！ …今夜の晩飯、台無しや…");
            if (Toast != null) Toast("出前ラーメンがこぼれた…（晩飯台無し：疲労 +8%）");
        }

        /// <summary>こぼさずに運ぶ先：この先 250m より先の SA・PA（無ければ届け先）。</summary>
        void PickStop()
        {
            stopName = "届け先";
            stopS = float.NaN;
            RealHighwayBuilder.Result hw = Highway != null ? Highway() : null;
            float ps = PlayerS;
            if (hw == null || float.IsNaN(ps)) return;
            foreach (RealHighwayBuilder.RestStop r in hw.rests)
            {
                if (r.sDiverge < ps + 250f) continue;
                if (float.IsNaN(stopS) || r.sDiverge < stopS) { stopS = r.sDiverge; stopName = r.label; }
            }
        }

        float StopDistance()
        {
            float ps = PlayerS;
            if (!float.IsNaN(stopS) && !float.IsNaN(ps)) return Mathf.Max(0f, stopS - ps);
            return Remaining != null ? Remaining() : 0f;
        }

        // =====================================================================
        // 新人、そっちは逆だ！
        // =====================================================================
        void UpdateGuide()
        {
            RealHighwayBuilder.Result hw = Highway != null ? Highway() : null;
            float ps = PlayerS;
            if (hw == null || float.IsNaN(ps) || hw.jcts.Count == 0 || radio == null) return;

            // 前の便で正しく案内してもらった新人が、走り出しにこの先の JCT を教えてくれる
            if (!tipGiven && bondAtStart > 0 && runTime > 7f && !radio.Busy)
            {
                tipGiven = true;
                foreach (RealHighwayBuilder.JctInfo j in hw.jcts)
                {
                    if (j.s < ps + 600f) continue;
                    tipJct = j;
                    radio.Say(Rookie, "先輩、この前はありがとうございました！ お礼に道路情報っす。この先の" + j.name + "は、「" + j.mainText + "」がまっすぐ、「" +
                        j.wrongText + "」は" + SideWord(j.side) + "へ分かれるっす！");
                    break;
                }
            }

            // 間違えた道を教えてしまったとき：しばらくして新人から悲鳴
            if (wrongReportAt > 0f && runTime > wrongReportAt && !radio.Busy)
            {
                wrongReportAt = -1f;
                radio.Say(Rookie, "先輩…「" + target + "」の看板が、どこにもないっす！ 逆に来ちゃいました〜！");
            }

            if (guide != Guide.None || radio.Busy || runTime < 12f) return;
            // JCT の 650〜1050m 手前で聞かれる（新人は後ろを走っている。標識は 300m・100m 手前に立っている）
            foreach (RealHighwayBuilder.JctInfo j in hw.jcts)
            {
                float ahead = j.s - ps;
                if (ahead < 650f || ahead > 1050f || j == tipJct) continue;
                if (ramen == Ramen.Carrying && shake > 70f) return;   // ラーメンで手一杯のときは聞かない
                Ask(j, ps);
                return;
            }
        }

        void Ask(RealHighwayBuilder.JctInfo j, float ps)
        {
            Debug.Log("[走行イベント] 新人の道案内：" + j.name + "（" + (j.s - ps).ToString("F0") + "m 手前）");
            guide = Guide.Asked;
            guideJct = j;
            wantsBranch = UnityEngine.Random.value < 0.5f;
            target = wantsBranch ? j.wrongText : j.mainText;
            string side = SideWord(j.side);
            float js = j.s;
            radio.Choose(Rookie,
                "先輩！ 新人のハジメっす。いま" + j.name + "の手前で迷子で…「" + target + "」に行きたいんすけど、" + side + "っすか？ まっすぐっすか？",
                side + "へ分かれる", "まっすぐ",
                () => Answer(true), () => Answer(false), NoAnswer,
                () => PlayerS > js + 450f,                                     // 新人が JCT に着くまで
                () => { float d = js - PlayerS; return d < 380f && d > -60f; },  // 分岐の直前は保留できる
                "分岐の直前：運転に集中。返事はあとでいい（保留中）");
            if (Toast != null) Toast("新人から無線：" + j.name + " の道を聞かれた（標識を見て答えよう）");
        }

        void Answer(bool saidBranch)
        {
            if (guide != Guide.Asked) return;
            if (saidBranch == wantsBranch)
            {
                guide = Guide.Right;
                state.story.Set(BondFlag + (Bond(state) + 1));
                radio.Say(Rookie, "了解っす！ …あっ、ほんとだ、看板に書いてありました！ 助かりました、先輩！");
                if (Toast != null) Toast("新人を正しい道へ案内した（新人との関係 " + Bond(state) + "・次の便から道路情報をくれる）");
                if (Moment != null) Moment("無線", "新人の道案内");
            }
            else
            {
                guide = Guide.Wrong;
                radio.Say(Rookie, "了解っす！ 行ってみます！");
                wrongReportAt = runTime + 10f;
            }
        }

        void NoAnswer()
        {
            if (guide != Guide.Asked) return;
            guide = Guide.NoAnswer;
            radio.Say(Rookie, "…あ、了解っす、自分で標識見てみます！");
        }

        static string SideWord(int side) { return side > 0 ? "右" : "左"; }

        // =====================================================================
        // 精算
        // =====================================================================
        /// <summary>結果の精算に、この便の走行イベントの行を足す（信頼などもここで足す）。</summary>
        public void AddResultLines(JobSettlement r)
        {
            if (r == null || state == null) return;
            List<string> add = new List<string>();
            if (ramen == Ramen.Carrying && r.delivered) ramen = Ramen.Done;   // 届け先までこぼさず運んだ
            if (ramen == Ramen.Done)
            {
                int t = job != null ? state.AddTrust(job.areaId, 1) : 0;
                add.Add("出前ラーメン　汁一滴こぼさず運んだ（滑らかな運転：信頼 " + FlowUI.Signed(t) + "）");
                r.trustTotal += t;
                r.AddNote("麺", "出前ラーメンを、汁一滴こぼさず運んだ", "信頼 " + FlowUI.Signed(t), JobSettlement.Good);
            }
            else if (ramen == Ramen.Spilled)
            {
                add.Add("<color=#ff8877>出前ラーメン　こぼしてしまった（晩飯台無し：疲労 +8%）</color>");
                r.AddNote("麺", "出前ラーメンを、こぼしてしまった", "疲労 +8%", JobSettlement.Bad);
            }
            if (guide == Guide.Right)
            {
                add.Add("新人の道案内　正しい道へ導いた（新人との関係 " + Bond(state) + "）");
                r.AddNote("案", "新人の道案内で、正しい道へ導いた", "関係 " + Bond(state), JobSettlement.Good);
            }
            else if (guide == Guide.Wrong)
            {
                add.Add("<color=#ff8877>新人の道案内　逆の道を教えてしまった</color>");
                r.AddNote("案", "新人の道案内で、逆の道を教えてしまった", "", JobSettlement.Bad);
            }
            else if (guide == Guide.NoAnswer)
            {
                add.Add("新人の道案内　返事をしなかった");
                r.AddNote("案", "新人の道案内に、返事をしなかった", "", JobSettlement.Plain);
            }
            if (add.Count == 0) return;
            r.Lines.InsertRange(Mathf.Max(0, r.Lines.Count - 1), add);
        }

        // =====================================================================
        // 揺れゲージ（ラーメンを運んでいる間だけ、左上に出す）
        // =====================================================================
        void EnsureStyles()
        {
            if (sTitle != null) return;
            Font font = Font.CreateDynamicFontFromOSFont(
                new[] { "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS Gothic", "Hiragino Sans", "Noto Sans CJK JP" }, 24);
            sTitle = new GUIStyle(GUI.skin.label) { font = font, fontSize = 24, fontStyle = FontStyle.Bold, richText = true, wordWrap = false };
            sTitle.normal.textColor = Color.white;
            sSmall = new GUIStyle(sTitle) { fontSize = 19, fontStyle = FontStyle.Normal };
            panelTex = new Texture2D(1, 1);
            panelTex.SetPixel(0, 0, new Color(0.02f, 0.03f, 0.05f, 0.82f));
            panelTex.Apply();
        }

        void OnGUI()
        {
            if (!drawGui || ramen != Ramen.Carrying || Running == null || !Running() || (Hidden != null && Hidden())) return;
            EnsureStyles();
            float scale = Mathf.Min(Screen.height / 1080f, Screen.width / 1760f);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            Rect r = new Rect(30f, 300f, 380f, 104f);   // 左上のデジタコ（その下のカセットの行は y≈282 まで）の下
            GUI.DrawTexture(r, panelTex);
            GUI.color = new Color(0.95f, 0.25f, 0.2f);
            GUI.DrawTexture(new Rect(r.x, r.y, 8f, r.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            float km = StopDistance() / 1000f;
            GUI.Label(new Rect(r.x + 20f, r.y + 6f, r.width - 30f, 32f), "出前ラーメン　<color=#ffe08a>" + stopName + "</color> まで", sTitle);
            GUI.Label(new Rect(r.x + 20f, r.y + 36f, r.width - 30f, 28f), "揺れゲージ　<color=#9aa4b0>あと " + km.ToString("F1") + "km</color>", sSmall);
            // ゲージ（緑 → 黄 → 赤。7 割を超えたら点滅）
            Rect bar = new Rect(r.x + 20f, r.y + 70f, r.width - 40f, 18f);
            GUI.color = new Color(1f, 1f, 1f, 0.15f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            float f = shake / 100f;
            Color c = f < 0.5f ? Color.Lerp(new Color(0.3f, 0.9f, 0.4f), new Color(1f, 0.85f, 0.2f), f * 2f)
                               : Color.Lerp(new Color(1f, 0.85f, 0.2f), new Color(1f, 0.2f, 0.15f), (f - 0.5f) * 2f);
            if (f > 0.7f && Mathf.Repeat(Time.unscaledTime * 4f, 1f) < 0.35f) c = Color.white;
            GUI.color = c;
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * f, bar.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
    }
}
