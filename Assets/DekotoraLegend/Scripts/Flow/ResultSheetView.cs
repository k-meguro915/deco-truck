using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 配送の結果画面。タブで 2 つの見方を切り替える：
    ///   ・運送伝票（Slip）：左に運賃の内訳と収益、右に運行の記録と特記事項。右下に「納品」「遅延」「失敗」のハンコ。
    ///   ・運転日報（Log）：その便であったことを 1 行ずつ（印・出来事・結果）。下に収益と信頼。
    /// 中身は JobSettlement の Fees・Notes などから入れる。最後に開いたタブを、次の結果でも開く。
    ///
    /// 演出（それぞれのタブを、その結果で初めて開いたときに 1 回）：
    ///   伝票：紙が下から滑り込む → 内訳が 1 行ずつ出て金額が回って止まる → 収益が回って金色に光る → 所持金が増える
    ///         → 運行の記録・信頼の棒が伸びて「+8」が跳ねる → 特記事項 → ハンコをドン（画面が揺れ、朱が飛ぶ）。
    ///         ハンコは結果で変わる：納品・優良（金・紙吹雪）・遅延（斜め・かすれ）・失敗（黒・紙が暗くなる）。
    ///   日報：「納品完了」が大きく出て縮む → 1 行ずつ印がポンと出て、文字が左から書かれ、結果が右から滑り込む → 収益と信頼がせり上がる。
    /// 演出の間は、画面のどこかを押す（決定ボタン）と最後まで飛ばす。効果音は入れたものだけ鳴らす。
    /// 組み立ては「シーンツール → 走行（町） → UI を作る」（DriveSceneBuilder.BuildResultSheet）。
    /// </summary>
    public class ResultSheetView : MonoBehaviour
    {
        [Serializable]
        public class PairRow
        {
            public GameObject root;
            public Text left, right;
        }
        [Serializable]
        public class LogRow
        {
            public GameObject root;
            public Image markBack;
            public Text mark, text, result;
        }

        [Header("タブ")]
        public GameObject slip;
        public GameObject log;
        public GameObject slipTabOn;
        public GameObject logTabOn;

        [Header("運送伝票")]
        public Text slipHead;
        public Text slipJob;
        public Text slipDest;
        public PairRow[] feeRows;
        public Text slipTotal;
        public Text slipMoney;
        public PairRow[] recordRows;
        public Text[] noteTexts;
        public Text slipVehicle;
        public GameObject stamp;
        public Text stampText;

        [Tooltip("信頼の棒（伝票の運行の記録の下）：下地・増えた分・前からの分")]
        public RectTransform trustBack, trustGain, trustFill;
        [Tooltip("収益が止まったときに光る帯")]
        public Image totalFlash;
        [Tooltip("ハンコの朱の輪・内側（紙の色）")]
        public Image stampRing, stampInner;
        [Tooltip("ハンコを押したときに飛ぶ朱の点")]
        public GameObject inkDots;
        [Tooltip("失敗のときに紙を暗くする")]
        public Image failShade;

        [Header("注目度（伝票の下の帯。無ければ特記事項の 1 行で出す）")]
        public GameObject attentionPanel;
        public Text attentionCaption;
        public Text attentionStars;
        public Text attentionName;
        public Text attentionGain;
        public Text attentionDetail;

        [Header("運転日報")]
        public Text logTitle;
        public Text logJob;
        public LogRow[] logRows;
        public Text logFormula;
        public Text logTotal;
        public Text logMoney;
        public Text logTrust;
        public Text logVehicle;
        [Tooltip("日報の行の文字を左から出すための枠（RectMask2D）。logRows と同じ順")]
        public RectMask2D[] logClips;
        [Tooltip("日報の下の、収益と信頼のまとまり")]
        public RectTransform logBottom;

        [Header("演出")]
        [Tooltip("演出の間だけ出る、画面全体の透明なボタン（押すと飛ばす）")]
        public Button skipButton;
        public Button backButton;
        [Tooltip("「車庫へ戻る」の左右のボタン（リプレイ・ダイジェスト・ショーケース）。演出の間は隠す")]
        public GameObject extraButtons;
        [Tooltip("演出の速さ（1 でふつう）")]
        public float speed = 1f;

        [Header("効果音（入れたものだけ鳴る）")]
        public AudioClip paperSe;
        public AudioClip lineSe;
        public AudioClip tickSe;
        public AudioClip cashSe;
        public AudioClip stampSe;
        public AudioClip goldSe;
        public AudioClip failSe;
        public AudioClip goodSe;
        public AudioClip badSe;

        const string Red = "#b0301f", Green = "#2f7d45";            // 伝票（紙）の上の色
        const string LRed = "#ff7a6b", LGreen = "#66ff99", LBlue = "#5ad8ff", LGold = "#ffe08a", LGray = "#c7ccd8", LPink = "#ff9ed8";

        static bool lastLog;   // 最後に開いたのが運転日報か

        // ---- 演出に使う、今の結果の数 ----
        enum StampKind { Delivered, Excellent, Late, Failed }
        StampKind stampKind;
        readonly List<int> feeYen = new List<int>();
        readonly List<bool> feeNone = new List<bool>();
        int income, moneyAfter, moneyBefore, trustAfter, trustDelta;
        string totalFinal, moneyFinal, trustRight;
        readonly List<JobSettlement.Note> logRowNotes = new List<JobSettlement.Note>();
        bool slipPlayed, logPlayed;
        Coroutine playing;
        bool skipping;
        AudioSource audioSource;
        Vector2 slipHome, logBottomHome;
        bool homesKnown;
        int lookBonus;
        bool attentionUp;
        RectTransform confettiFrom;   // 紙吹雪が飛び出す所
        readonly List<RectTransform> confetti = new List<RectTransform>();

        public bool Playing { get { return playing != null; } }

        public void ShowSlip() { SetTab(false); PlayCurrent(); }
        public void ShowLog() { SetTab(true); PlayCurrent(); }

        void SetTab(bool showLog)
        {
            lastLog = showLog;
            if (slip != null) slip.SetActive(!showLog);
            if (log != null) log.SetActive(showLog);
            if (slipTabOn != null) slipTabOn.SetActive(!showLog);
            if (logTabOn != null) logTabOn.SetActive(showLog);
        }

        public void Show(JobSettlement r, JobDef job, PlayerState s)
        {
            if (r == null || s == null) return;
            string area = AreaCatalog.Name(r.areaId);
            string jobName = job != null ? job.name : "";
            string vehicle = "損傷 " + s.damage.ToString("F0") + "%・燃料 " + s.fuel.ToString("F1") + "L・疲労 " + s.fatigue.ToString("F0") + "%";
            string total = (r.income >= 0 ? "+" : "-") + FlowUI.Yen(Mathf.Abs(r.income));
            string money = "所持金　" + FlowUI.Yen(s.money);
            string trust = area + "の信頼 " + Paint(FlowUI.Signed(r.trustTotal), r.trustTotal < 0 ? LRed : LBlue)
                + "　評判 " + Paint(FlowUI.Signed(r.fameTotal), LPink);

            // ---- 運送伝票 ----
            Set(slipHead, "運送伝票　No." + Mathf.Max(1, s.deliveries).ToString("0000") + "　" + area + "エリア");
            Set(slipJob, jobName);
            Set(slipDest, job != null ? "届け先：" + Destinations.Name(job) : "");
            for (int i = 0; i < Len(feeRows); i++)
            {
                JobSettlement.Fee f = i < r.Fees.Count ? r.Fees[i] : null;
                SetRow(feeRows[i], f == null ? null : f.label + (string.IsNullOrEmpty(f.note) ? "" : "<size=17>（" + f.note + "）</size>"),
                    f == null ? null : f.none ? "—" : f.yen < 0 ? Paint(FlowUI.Yen(f.yen), Red) : FlowUI.Yen(f.yen));
            }
            Set(slipTotal, r.income < 0 ? Paint(total, Red) : total);
            Set(slipMoney, money);
            feeYen.Clear();
            feeNone.Clear();
            foreach (JobSettlement.Fee f in r.Fees) { feeYen.Add(f.yen); feeNone.Add(f.none); }
            income = r.income;
            moneyAfter = s.money;
            moneyBefore = s.money - r.income;
            trustAfter = s.AreaTrust(r.areaId);
            trustDelta = r.trustTotal;
            totalFinal = slipTotal != null ? slipTotal.text : total;
            moneyFinal = money;

            List<string[]> rec = new List<string[]>();
            if (r.delivered)
            {
                rec.Add(new[] { "所要時間 " + FlowUI.Time(r.elapsed) + " ／ 納期 " + FlowUI.Time(r.timeLimit),
                    r.late ? Paint((r.elapsed - r.timeLimit).ToString("F0") + "秒遅れ", Red) : Paint("間に合った", Green) });
                rec.Add(new[] { "荷物の状態", r.cargo.ToString("F0") + "%" });
            }
            else rec.Add(new[] { Paint(r.reason, Red), "" });
            rec.Add(new[] { area + "の信頼 ／ 評判", FlowUI.Signed(r.trustTotal) + " ／ " + FlowUI.Signed(r.fameTotal) });
            for (int i = 0; i < Len(recordRows); i++)
                SetRow(recordRows[i], i < rec.Count ? rec[i][0] : null, i < rec.Count ? rec[i][1] : null);

            SetAttention(r);
            List<JobSettlement.Note> slipNotes = new List<JobSettlement.Note>();
            foreach (JobSettlement.Note n in r.Notes)
                if (attentionPanel == null || n.mark != JobSettlement.AttentionMark) slipNotes.Add(n);
            for (int i = 0; i < Len(noteTexts); i++)
            {
                string line = null;
                if (i < slipNotes.Count)
                {
                    JobSettlement.Note n = slipNotes[i];
                    line = "・" + n.text + (n.result.Length > 0 ? "（" + n.result + "）" : "");
                    if (n.tone == JobSettlement.Bad) line = Paint(line, Red);
                }
                else if (i == 0) line = "・特になし";
                Set(noteTexts[i], line ?? "");
                if (noteTexts[i] != null) noteTexts[i].gameObject.SetActive(line != null);
            }
            Set(slipVehicle, "車両　" + vehicle);
            trustRight = FlowUI.Signed(r.trustTotal) + " ／ " + FlowUI.Signed(r.fameTotal);
            bool anyBad = false;
            foreach (JobSettlement.Note n in r.Notes) if (n.tone == JobSettlement.Bad) anyBad = true;
            stampKind = !r.delivered ? StampKind.Failed : r.late ? StampKind.Late
                : (r.cargo >= ExcellentCargo && !anyBad) ? StampKind.Excellent : StampKind.Delivered;
            Set(stampText, StampWord(stampKind));
            SetTrustBar(1f);

            // ---- 運転日報 ----
            Set(logTitle, Paint(r.title, r.delivered ? LGreen : LRed));
            Set(logJob, jobName + "　／　" + area);
            List<JobSettlement.Note> rows = new List<JobSettlement.Note>();
            if (r.delivered)
            {
                rows.Add(Row("時", FlowUI.Time(r.elapsed) + " で着いた（納期 " + FlowUI.Time(r.timeLimit) + "）",
                    r.late ? (r.elapsed - r.timeLimit).ToString("F0") + "秒遅れ" : "間に合った", r.late ? JobSettlement.Bad : JobSettlement.Good));
                JobSettlement.Fee loss = r.FindFee("loss");
                rows.Add(Row("荷", "荷物の状態 " + r.cargo.ToString("F0") + "%", loss != null ? "損害 " + FlowUI.Yen(loss.yen) : "",
                    loss != null ? JobSettlement.Bad : JobSettlement.Good));
            }
            else
            {
                JobSettlement.Fee fine = r.FindFee("fine");
                rows.Add(Row("失", r.reason, fine != null ? "違約金 " + FlowUI.Yen(fine.yen) : "", JobSettlement.Bad));
            }
            rows.AddRange(r.Notes);
            foreach (JobSettlement.Fee f in r.Fees)
            {
                if (f.kind == "safety") rows.Add(Row("保", "保安コスト", FlowUI.Yen(f.yen), JobSettlement.Plain));
                else if (f.kind == "toll") rows.Add(Row("料", "高速料金（ETC・出口で精算済み）", FlowUI.Yen(f.yen), JobSettlement.Plain));
                else if (f.kind == "tow") rows.Add(Row("修", "レッカー・応急修理（" + f.note + "）", FlowUI.Yen(f.yen), JobSettlement.Bad));
            }
            for (int i = 0; i < Len(logRows); i++) SetLogRow(logRows[i], i < rows.Count ? rows[i] : null);
            logRowNotes.Clear();
            logRowNotes.AddRange(rows);

            Set(logFormula, Formula(r));
            Set(logTotal, Paint(total, r.income < 0 ? LRed : "#ffd75a"));
            Set(logMoney, money);
            Set(logTrust, trust);
            Set(logVehicle, vehicle);

            slipPlayed = logPlayed = false;
            SetTab(lastLog);
            PlayCurrent();
        }

        /// <summary>注目度の帯：段階と、見た目で得した分（評判の分とは分けて出す）。</summary>
        void SetAttention(JobSettlement r)
        {
            lookBonus = r.lookBonus;
            attentionUp = r.attentionUp;
            if (attentionPanel == null) return;
            Attention a = r.attention;
            attentionPanel.SetActive(a != null);
            if (a == null) return;
            Set(attentionCaption, a.level > 0 && r.attentionUp ? Paint("注目度アップ！", LGold) : "注目度");
            Set(attentionStars, Paint(a.Stars, a.color));
            Set(attentionName, Paint(a.name, a.color));
            Set(attentionGain, r.lookBonus > 0 ? GainText(r.lookBonus)
                : r.missedLookBonus > 0 && r.delivered ? "取り逃した分　" + Paint(FlowUI.Yen(r.missedLookBonus), LRed)
                : "見た目のボーナス　なし");
            List<string> parts = new List<string>();
            if (r.lookFame > 0) parts.Add("評判 +" + r.lookFame);
            if (r.fameBonus > 0) parts.Add("これまでの評判の分 +" + FlowUI.Yen(r.fameBonus));
            if (r.reactions > 0) parts.Add("周りの車 " + r.reactions + " 台が反応");
            if (a.level == 0) parts.Add("見た目パーツで注目とボーナスが増える");
            else if (r.missedLookBonus > 0 && r.delivered) parts.Add("納期を守り、荷物80%以上でもらえる");
            Set(attentionDetail, string.Join("　／　", parts.ToArray()));
        }

        static string GainText(int yen) { return "見た目で得した分　" + Paint("+" + FlowUI.Yen(yen), LGold); }

        IEnumerator PlayAttention()
        {
            if (attentionPanel == null || !attentionPanel.activeSelf) yield break;
            CanvasGroup g = Group(attentionPanel);
            Play(lineSe);
            yield return Tween(0.2f, t => g.alpha = t);
            if (attentionUp)
            {
                Play(goldSe);
                confettiFrom = attentionName != null ? attentionName.rectTransform : null;
                SpawnConfetti();
                StartCoroutine(Pop(attentionStars != null ? attentionStars.rectTransform : null, 1.4f, 0.5f));
                StartCoroutine(Pop(attentionName != null ? attentionName.rectTransform : null, 1.35f, 0.5f));
                yield return Tween(1.1f, AnimateConfetti);
                confettiFrom = null;
            }
            else yield return Pop(attentionName != null ? attentionName.rectTransform : null, 1.15f, 0.25f);
            if (lookBonus > 0)
            {
                yield return Count(0.6f, attentionGain, lookBonus, GainText);
                Play(cashSe);
            }
        }

        // =====================================================================
        // 演出
        // =====================================================================
        [Tooltip("「優良」のハンコになる荷物の状態（%）。ほかに、間に合ったこと・悪い出来事が無いこと")]
        public float ExcellentCargo = 95f;

        static string StampWord(StampKind k)
        {
            return k == StampKind.Failed ? "失敗" : k == StampKind.Late ? "遅延" : k == StampKind.Excellent ? "優良" : "納品";
        }

        /// <summary>演出を飛ばして、最後の形にする（画面を押したとき）。</summary>
        public void Skip()
        {
            if (playing != null) skipping = true;
        }

        void PlayCurrent()
        {
            if (!gameObject.activeInHierarchy) return;
            bool showLog = log != null && log.activeSelf;
            if (showLog ? logPlayed : slipPlayed) { EndPlay(); return; }
            if (playing != null) StopCoroutine(playing);
            if (showLog) logPlayed = true; else slipPlayed = true;
            skipping = false;
            playing = StartCoroutine(showLog ? PlayLog() : PlaySlip());
        }

        void BeginPlay()
        {
            RememberHomes();
            if (skipButton != null)
            {
                skipButton.gameObject.SetActive(true);
                skipButton.transform.SetAsLastSibling();
                Focus(skipButton);
            }
            if (backButton != null) Group(backButton.gameObject).alpha = 0f;
            if (extraButtons != null) Group(extraButtons).alpha = 0f;
        }

        void EndPlay()
        {
            playing = null;
            skipping = false;
            if (skipButton != null) skipButton.gameObject.SetActive(false);
            if (extraButtons != null) Group(extraButtons).alpha = 1f;
            if (backButton != null)
            {
                Group(backButton.gameObject).alpha = 1f;
                Focus(backButton);
            }
        }

        /// <summary>
        /// 演出用の透明な部品（画面全体の「飛ばす」ボタン・失敗の暗幕・収益の光）を、元の透明に戻す。
        /// 共通のデザイン（UiTheme・UiDesignBaker）に紺の板として塗られると、画面や伝票が隠れてしまうため、塗られない印も付ける。
        /// 直した数を返す。
        /// </summary>
        public int ClearOverlays()
        {
            int n = 0;
            if (skipButton != null)
            {
                UiButtonSkin skin = skipButton.GetComponent<UiButtonSkin>();
                if (skin != null) { skin.enabled = false; Remove(skin); }
                Transform frame = skipButton.transform.Find("SkinFrame");
                if (frame != null) { frame.gameObject.SetActive(false); Remove(frame.gameObject); }
                n += ClearOverlay(skipButton.GetComponent<Image>(), new Color(0f, 0f, 0f, 0f));
            }
            Image paper = slip != null ? slip.GetComponent<Image>() : null;
            if (failShade != null && paper != null) { failShade.sprite = paper.sprite; failShade.type = paper.type; }   // 紙と同じ形で暗くする
            n += ClearOverlay(failShade, new Color(0f, 0f, 0f, 0f));
            n += ClearOverlay(totalFlash, new Color(1f, 0.84f, 0.35f, 0f));
            return n;
        }

        static int ClearOverlay(Image img, Color c)
        {
            if (img == null) return 0;
            bool kept = img.GetComponent<UiKeep>() != null;
            if (kept && img.color == c) return 0;
            img.color = c;
            if (!kept) img.gameObject.AddComponent<UiKeep>();
            return 1;
        }

        static void Remove(UnityEngine.Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        void RememberHomes()
        {
            if (homesKnown) return;
            homesKnown = true;
            ClearOverlays();
            if (slip != null) slipHome = ((RectTransform)slip.transform).anchoredPosition;
            if (logBottom != null) logBottomHome = logBottom.anchoredPosition;
        }

        IEnumerator PlaySlip()
        {
            BeginPlay();
            RectTransform slipRt = slip != null ? (RectTransform)slip.transform : null;
            CanvasGroup stampGroup = stamp != null ? Group(stamp) : null;

            // ---- はじめの形：紙は画面の下、行はすべて隠す ----
            for (int i = 0; i < Len(feeRows); i++) if (feeRows[i] != null && feeRows[i].root != null) Group(feeRows[i].root).alpha = 0f;
            for (int i = 0; i < Len(recordRows); i++) if (recordRows[i] != null && recordRows[i].root != null) Group(recordRows[i].root).alpha = 0f;
            for (int i = 0; i < Len(noteTexts); i++) if (noteTexts[i] != null) Group(noteTexts[i].gameObject).alpha = 0f;
            SetAlpha(slipTotal, 0f);
            SetAlpha(slipMoney, 0f);
            SetAlpha(slipVehicle, 0f);
            SetTrustBar(0f);
            if (trustBack != null) Group(trustBack.gameObject).alpha = 0f;
            if (attentionPanel != null) Group(attentionPanel).alpha = 0f;
            confettiFrom = null;
            if (totalFlash != null) totalFlash.color = WithAlpha(totalFlash.color, 0f);
            if (stampGroup != null) stampGroup.alpha = 0f;
            if (inkDots != null) inkDots.SetActive(false);
            if (failShade != null) failShade.color = WithAlpha(failShade.color, 0f);
            ClearConfetti();
            StyleStamp();
            if (slipRt != null) slipRt.anchoredPosition = slipHome + new Vector2(0f, -1000f);

            // ① 紙が下から滑り込む
            Play(paperSe);
            yield return Tween(0.45f, t =>
            {
                if (slipRt == null) return;
                slipRt.anchoredPosition = slipHome + new Vector2(0f, -1000f * (1f - BackOut(t)));
                slipRt.localEulerAngles = new Vector3(0f, 0f, -5f * (1f - t));
            });

            // ② 内訳が 1 行ずつ出て、金額が回って止まる
            for (int i = 0; i < Len(feeRows) && i < feeYen.Count; i++)
            {
                PairRow row = feeRows[i];
                if (row == null || row.root == null) continue;
                int yen = feeYen[i];
                bool none = feeNone[i];
                if (!none && row.right != null) row.right.text = FlowUI.Yen(0);
                Play(lineSe);
                RectTransform rt = (RectTransform)row.root.transform;
                Vector2 home = rt.anchoredPosition;
                CanvasGroup g = Group(row.root);
                yield return Tween(0.18f, t => { g.alpha = t; rt.anchoredPosition = home + new Vector2(-24f * (1f - t), 0f); });
                if (!none) yield return Count(0.4f, row.right, yen, v => v < 0 ? Paint(FlowUI.Yen(v), Red) : FlowUI.Yen(v));
                yield return Wait(0.08f);
            }

            // ③ 収益：長めに回って、止まると金色に光る
            SetAlpha(slipTotal, 1f);
            yield return Count(1.0f, slipTotal, income, v =>
            {
                string s = (v >= 0 ? "+" : "-") + FlowUI.Yen(Mathf.Abs(v));
                return v < 0 ? Paint(s, Red) : s;
            });
            Set(slipTotal, totalFinal);
            Play(income >= 0 ? cashSe : badSe);
            if (totalFlash != null)
                StartCoroutine(Flash(totalFlash, 0.5f));
            yield return Pop(slipTotal != null ? slipTotal.rectTransform : null, 1.18f, 0.25f);

            // ④ 所持金が増える
            SetAlpha(slipMoney, 1f);
            yield return Count(0.6f, slipMoney, moneyAfter, v => "所持金　" + FlowUI.Yen(v), moneyBefore);
            Set(slipMoney, moneyFinal);

            // 注目度：段階が出て、見た目で得した分が回る
            yield return PlayAttention();

            // ⑤ 運行の記録・信頼の棒
            for (int i = 0; i < Len(recordRows); i++)
            {
                PairRow row = recordRows[i];
                if (row == null || row.root == null || !row.root.activeSelf) continue;
                CanvasGroup g = Group(row.root);
                yield return Tween(0.15f, t => g.alpha = t);
            }
            if (trustBack != null)
            {
                CanvasGroup g = Group(trustBack.gameObject);
                yield return Tween(0.12f, t => g.alpha = t);
                yield return Tween(0.6f, t => SetTrustBar(EaseOut(t)));
            }
            PairRow last = LastActive(recordRows);
            if (last != null && last.right != null)
            {
                Play(trustDelta >= 0 ? goodSe : badSe);
                yield return Pop(last.right.rectTransform, 1.4f, 0.3f);
            }

            // ⑥ 特記事項
            for (int i = 0; i < Len(noteTexts); i++)
            {
                Text t0 = noteTexts[i];
                if (t0 == null || !t0.gameObject.activeSelf) continue;
                CanvasGroup g = Group(t0.gameObject);
                RectTransform rt = t0.rectTransform;
                Vector2 home = rt.anchoredPosition;
                yield return Tween(0.15f, t => { g.alpha = t; rt.anchoredPosition = home + new Vector2(24f * (1f - t), 0f); });
            }
            SetAlpha(slipVehicle, 1f);
            yield return Wait(0.25f);

            // ⑦ ハンコをドン
            yield return Stamp(stampGroup, slipRt);
            yield return Wait(0.2f);
            EndPlay();
        }

        IEnumerator Stamp(CanvasGroup g, RectTransform shakeTarget)
        {
            if (stamp == null) yield break;
            RectTransform rt = (RectTransform)stamp.transform;
            float rot = stampKind == StampKind.Late ? 28f : stampKind == StampKind.Failed ? 6f : stampKind == StampKind.Excellent ? 8f : 14f;
            float scale = stampKind == StampKind.Failed ? 1.2f : stampKind == StampKind.Excellent ? 1.15f : stampKind == StampKind.Late ? 0.9f : 1f;
            float alpha = stampKind == StampKind.Late ? 0.6f : 0.92f;
            yield return Tween(0.16f, t =>
            {
                g.alpha = alpha * t;
                rt.localScale = Vector3.one * Mathf.Lerp(3f, scale * 0.88f, t);
                rt.localEulerAngles = new Vector3(0f, 0f, rot + 20f * (1f - t));
            });
            Play(stampKind == StampKind.Failed ? failSe : stampSe);
            if (inkDots != null) inkDots.SetActive(stampKind != StampKind.Late);
            if (stampKind == StampKind.Excellent) { Play(goldSe); SpawnConfetti(); }
            StartCoroutine(Shake(shakeTarget, stampKind == StampKind.Late ? 2f : stampKind == StampKind.Delivered ? 7f : 10f, 0.25f));
            if (stampKind == StampKind.Failed && failShade != null)
                StartCoroutine(Tween(0.3f, t => failShade.color = WithAlpha(failShade.color, 0.35f * t)));
            yield return Tween(0.1f, t => rt.localScale = Vector3.one * Mathf.Lerp(scale * 0.88f, scale, t));
            if (confetti.Count > 0) yield return Tween(1.1f, AnimateConfetti);
        }

        void StyleStamp()
        {
            Color c = stampKind == StampKind.Failed ? new Color(0.16f, 0.14f, 0.12f, 1f)
                : stampKind == StampKind.Excellent ? new Color(0.79f, 0.59f, 0.11f, 1f)
                : stampKind == StampKind.Late ? new Color(0.54f, 0.16f, 0.13f, 1f)
                : new Color(0.78f, 0.2f, 0.12f, 1f);
            if (stampRing != null) stampRing.color = c;
            if (stampText != null) stampText.color = c;
            if (inkDots != null) foreach (Image i in inkDots.GetComponentsInChildren<Image>(true)) i.color = WithAlpha(c, 0.7f);
        }

        IEnumerator PlayLog()
        {
            BeginPlay();
            for (int i = 0; i < Len(logRows); i++)
            {
                LogRow row = logRows[i];
                if (row == null) continue;
                if (row.markBack != null) row.markBack.rectTransform.localScale = Vector3.zero;
                if (row.mark != null) row.mark.rectTransform.localScale = Vector3.zero;
                SetAlpha(row.result, 0f);
                SetClip(i, 0f);
            }
            if (logBottom != null) { Group(logBottom.gameObject).alpha = 0f; logBottom.anchoredPosition = logBottomHome + new Vector2(0f, -40f); }
            RectTransform title = logTitle != null ? logTitle.rectTransform : null;

            // ①「納品完了」が大きく出て縮む
            Play(paperSe);
            SetAlpha(logTitle, 0f);
            yield return Tween(0.3f, t =>
            {
                SetAlpha(logTitle, t);
                if (title != null) title.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, EaseOut(t));
            });

            // ② 1 行ずつ：印がポンと出て、文字が左から書かれ、結果が右から滑り込む
            for (int i = 0; i < Len(logRows) && i < logRowNotes.Count; i++)
            {
                LogRow row = logRows[i];
                if (row == null) continue;
                int index = i;
                Play(logRowNotes[i].tone == JobSettlement.Bad ? badSe : logRowNotes[i].tone == JobSettlement.Good ? goodSe : lineSe);
                yield return Tween(0.16f, t =>
                {
                    float s = t < 0.6f ? Mathf.Lerp(0f, 1.35f, t / 0.6f) : Mathf.Lerp(1.35f, 1f, (t - 0.6f) / 0.4f);
                    if (row.markBack != null) row.markBack.rectTransform.localScale = Vector3.one * s;
                    if (row.mark != null) row.mark.rectTransform.localScale = Vector3.one * s;
                });
                yield return Tween(0.3f, t => SetClip(index, t));
                if (row.result != null)
                {
                    RectTransform rt = row.result.rectTransform;
                    Vector2 home = rt.anchoredPosition;
                    yield return Tween(0.15f, t => { SetAlpha(row.result, t); rt.anchoredPosition = home + new Vector2(30f * (1f - t), 0f); });
                }
                yield return Wait(0.06f);
            }

            // ③ 収益と信頼がせり上がる
            if (logBottom != null)
            {
                CanvasGroup g = Group(logBottom.gameObject);
                yield return Tween(0.3f, t => { g.alpha = t; logBottom.anchoredPosition = logBottomHome + new Vector2(0f, -40f * (1f - EaseOut(t))); });
            }
            string final = logTotal != null ? logTotal.text : "";
            yield return Count(0.8f, logTotal, income, v => Paint((v >= 0 ? "+" : "-") + FlowUI.Yen(Mathf.Abs(v)), v < 0 ? LRed : "#ffd75a"));
            Set(logTotal, final);
            Play(income >= 0 ? cashSe : badSe);
            yield return Pop(logTotal != null ? logTotal.rectTransform : null, 1.15f, 0.25f);
            EndPlay();
        }

        // ---- 演出の部品 ----
        IEnumerator Tween(float seconds, Action<float> step)
        {
            float dur = seconds / Mathf.Max(0.1f, speed);
            float t = 0f;
            while (t < dur && !skipping)
            {
                step(t / dur);
                yield return null;
                t += Time.unscaledDeltaTime;
            }
            step(1f);
        }

        IEnumerator Wait(float seconds)
        {
            return Tween(seconds, t => { });
        }

        /// <summary>数を from から to まで回して止める（止まるときに少しずつ遅くなる）。</summary>
        IEnumerator Count(float seconds, Text text, int to, Func<int, string> format, int from = 0)
        {
            if (text == null) yield break;
            int lastShown = int.MinValue;
            float nextTick = 0f;
            yield return Tween(seconds, t =>
            {
                int v = Mathf.RoundToInt(Mathf.Lerp(from, to, EaseOut(t)));
                if (v == lastShown) return;
                lastShown = v;
                text.text = format(v);
                if (t >= nextTick && t < 1f) { Play(tickSe, 0.5f); nextTick = t + 0.08f; }
            });
        }

        IEnumerator Pop(RectTransform rt, float peak, float seconds)
        {
            if (rt == null) yield break;
            yield return Tween(seconds, t => rt.localScale = Vector3.one * (1f + (peak - 1f) * Mathf.Sin(t * Mathf.PI)));
        }

        IEnumerator Flash(Image img, float seconds)
        {
            Color c = img.color;
            yield return Tween(seconds, t => img.color = WithAlpha(c, 0.55f * Mathf.Sin(Mathf.Min(1f, t * 1.3f) * Mathf.PI)));
            img.color = WithAlpha(c, 0f);
        }

        IEnumerator Shake(RectTransform rt, float px, float seconds)
        {
            if (rt == null) yield break;
            Vector2 home = slipHome;
            yield return Tween(seconds, t =>
            {
                float k = px * (1f - t);
                rt.anchoredPosition = home + new Vector2(UnityEngine.Random.Range(-k, k), UnityEngine.Random.Range(-k, k));
            });
            rt.anchoredPosition = home;
        }

        void SpawnConfetti()
        {
            ClearConfetti();
            if (stamp == null) return;
            Color[] colors = { new Color(1f, 0.84f, 0.35f), new Color(1f, 0.42f, 0.55f), new Color(0.35f, 0.85f, 1f), new Color(0.62f, 0.94f, 0.72f) };
            Transform parent = stamp.transform.parent;
            Vector2 center = ConfettiCenter();
            for (int i = 0; i < 18; i++)
            {
                GameObject go = new GameObject("Confetti", typeof(RectTransform), typeof(Image));
                RectTransform rt = (RectTransform)go.transform;
                rt.SetParent(parent, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.sizeDelta = new Vector2(14f, 8f);
                rt.anchoredPosition = center;
                Image img = go.GetComponent<Image>();
                img.color = colors[i % colors.Length];
                img.raycastTarget = false;
                confetti.Add(rt);
            }
        }

        void AnimateConfetti(float t)
        {
            for (int i = 0; i < confetti.Count; i++)
            {
                RectTransform rt = confetti[i];
                if (rt == null) continue;
                float a = i * 2.39996f;   // 黄金角で散らす
                float r = 60f + (i % 5) * 28f;
                Vector2 center = ConfettiCenter();
                rt.anchoredPosition = center + new Vector2(Mathf.Cos(a) * r * EaseOut(t), Mathf.Sin(a) * r * EaseOut(t) - 140f * t * t);
                rt.localEulerAngles = new Vector3(0f, 0f, 400f * t + i * 30f);
                Image img = rt.GetComponent<Image>();
                img.color = WithAlpha(img.color, 1f - t);
            }
            if (t >= 1f) ClearConfetti();
        }

        /// <summary>紙吹雪の真ん中：ふだんはハンコ（軸は真ん中）、注目度が上がったときは段階の名前。</summary>
        Vector2 ConfettiCenter()
        {
            if (confettiFrom == null || attentionPanel == null) return ((RectTransform)stamp.transform).anchoredPosition;
            return ((RectTransform)attentionPanel.transform).anchoredPosition + confettiFrom.anchoredPosition + new Vector2(confettiFrom.rect.width * 0.3f, 0f);
        }

        void ClearConfetti()
        {
            foreach (RectTransform rt in confetti) if (rt != null) Destroy(rt.gameObject);
            confetti.Clear();
        }

        void SetTrustBar(float t)
        {
            if (trustBack == null) return;
            float width = trustBack.rect.width;
            float max = Mathf.Max(100f, Mathf.Ceil((trustAfter + 1f) / 50f) * 50f);
            float before = Mathf.Clamp(trustAfter - trustDelta, 0f, max);
            float now = Mathf.Lerp(before, trustAfter, t);
            if (trustFill != null) trustFill.sizeDelta = new Vector2(width * Mathf.Min(before, now) / max, trustFill.sizeDelta.y);
            if (trustGain != null)
            {
                trustGain.sizeDelta = new Vector2(width * Mathf.Max(before, now) / max, trustGain.sizeDelta.y);
                Image g = trustGain.GetComponent<Image>();
                if (g != null) g.color = trustDelta >= 0 ? new Color(0.42f, 0.76f, 1f) : new Color(0.85f, 0.35f, 0.28f);
            }
        }

        void SetClip(int i, float t)
        {
            if (logClips == null || i >= logClips.Length || logClips[i] == null) return;
            float w = ((RectTransform)logClips[i].transform).rect.width;
            logClips[i].padding = new Vector4(0f, 0f, w * (1f - t), 0f);
        }

        static PairRow LastActive(PairRow[] rows)
        {
            for (int i = Len(rows) - 1; i >= 0; i--)
                if (rows[i] != null && rows[i].root != null && rows[i].root.activeSelf) return rows[i];
            return null;
        }

        void Play(AudioClip clip, float volume = 1f)
        {
            if (clip == null || skipping) return;
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.ignoreListenerPause = true;
            }
            audioSource.PlayOneShot(clip, volume);
        }

        static CanvasGroup Group(GameObject g)
        {
            CanvasGroup c = g.GetComponent<CanvasGroup>();
            if (c == null) { c = g.AddComponent<CanvasGroup>(); c.blocksRaycasts = true; c.interactable = true; }
            return c;
        }

        static void Focus(Button b)
        {
            if (b != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(b.gameObject);
        }

        static void SetAlpha(Graphic g, float a) { if (g != null) g.canvasRenderer.SetAlpha(a); }
        static Color WithAlpha(Color c, float a) { c.a = a; return c; }
        static float EaseOut(float t) { return 1f - (1f - t) * (1f - t) * (1f - t); }
        static float BackOut(float t) { const float s = 1.4f; t -= 1f; return t * t * ((s + 1f) * t + s) + 1f; }

        void OnDisable()
        {
            if (playing != null) { StopCoroutine(playing); playing = null; }
            skipping = false;
            ClearConfetti();
        }

        /// <summary>「報酬 ¥48,000 ＋ 看板車両ボーナス ¥4,800 − 引かれた分 ¥5,160」</summary>
        static string Formula(JobSettlement r)
        {
            string s = "";
            int minus = 0;
            foreach (JobSettlement.Fee f in r.Fees)
            {
                if (f.none) continue;
                if (f.yen >= 0) s += (s.Length > 0 ? " ＋ " : "") + f.label + " " + FlowUI.Yen(f.yen);
                else minus += -f.yen;
            }
            if (minus > 0) s += (s.Length > 0 ? " − " : "−") + "引かれた分 " + FlowUI.Yen(minus);
            return s;
        }

        static JobSettlement.Note Row(string mark, string text, string result, int tone)
        {
            return new JobSettlement.Note { mark = mark, text = text, result = result ?? "", tone = tone };
        }

        static void SetLogRow(LogRow row, JobSettlement.Note n)
        {
            if (row == null) return;
            if (row.root != null) row.root.SetActive(n != null);
            if (n == null) return;
            string fg = n.tone == JobSettlement.Good ? LGreen : n.tone == JobSettlement.Bad ? LRed : n.tone == JobSettlement.Info ? LGold : LGray;
            string back = n.tone == JobSettlement.Good ? "#1f3a2a" : n.tone == JobSettlement.Bad ? "#3a1f1f" : n.tone == JobSettlement.Info ? "#3a331f" : "#2a2d36";
            string res = n.tone == JobSettlement.Good ? LBlue : fg;
            Color c;
            if (row.markBack != null && ColorUtility.TryParseHtmlString(back, out c)) row.markBack.color = c;
            Set(row.mark, Paint(n.mark, fg));
            Set(row.text, n.text);
            Set(row.result, n.result.Length > 0 ? Paint(n.result, res) : "");
        }

        static void SetRow(PairRow row, string left, string right)
        {
            if (row == null) return;
            if (row.root != null) row.root.SetActive(left != null);
            if (left == null) return;
            Set(row.left, left);
            Set(row.right, right ?? "");
        }

        static string Paint(string s, string color) { return "<color=" + color + ">" + s + "</color>"; }
        static int Len(Array a) { return a != null ? a.Length : 0; }
        static void Set(Text t, string s) { if (t != null) t.text = s; }
    }
}
