using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DekotoraLegend
{
    /// <summary>
    /// 配送の結果画面。タブで 2 つの見方を切り替える：
    ///   ・運送伝票（Slip）：左に運賃の内訳と収益、右に運行の記録と特記事項。右下に「納品」「遅延」「失敗」のハンコ。
    ///   ・運転日報（Log）：その便であったことを 1 行ずつ（印・出来事・結果）。下に収益と信頼。
    /// 中身は JobSettlement の Fees・Notes などから入れる。最後に開いたタブを、次の結果でも開く。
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

        [Header("運転日報")]
        public Text logTitle;
        public Text logJob;
        public LogRow[] logRows;
        public Text logFormula;
        public Text logTotal;
        public Text logMoney;
        public Text logTrust;
        public Text logVehicle;

        const string Red = "#b0301f", Green = "#2f7d45";            // 伝票（紙）の上の色
        const string LRed = "#ff7a6b", LGreen = "#66ff99", LBlue = "#5ad8ff", LGold = "#ffe08a", LGray = "#c7ccd8", LPink = "#ff9ed8";

        static bool lastLog;   // 最後に開いたのが運転日報か

        public void ShowSlip() { SetTab(false); }
        public void ShowLog() { SetTab(true); }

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

            for (int i = 0; i < Len(noteTexts); i++)
            {
                string line = null;
                if (i < r.Notes.Count)
                {
                    JobSettlement.Note n = r.Notes[i];
                    line = "・" + n.text + (n.result.Length > 0 ? "（" + n.result + "）" : "");
                    if (n.tone == JobSettlement.Bad) line = Paint(line, Red);
                }
                else if (i == 0) line = "・特になし";
                Set(noteTexts[i], line ?? "");
                if (noteTexts[i] != null) noteTexts[i].gameObject.SetActive(line != null);
            }
            Set(slipVehicle, "車両　" + vehicle);
            Set(stampText, !r.delivered ? "失敗" : r.late ? "遅延" : "納品");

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

            Set(logFormula, Formula(r));
            Set(logTotal, Paint(total, r.income < 0 ? LRed : "#ffd75a"));
            Set(logMoney, money);
            Set(logTrust, trust);
            Set(logVehicle, vehicle);

            SetTab(lastLog);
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
