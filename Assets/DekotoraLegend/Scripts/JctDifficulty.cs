using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 難所 JCT と難度★（企画資料 9・10 枚目）。
    /// JCT ごとに基準の難度を決め、区間でいちばん難しい JCT に、またぐ車線の数を足して表示の難度にする。
    ///   またぐ車線 0〜1：基準のまま、2：+1、3 以上：+2。上限 ★5。
    /// 箱崎・江戸橋・阿波座はまだ路線データが無い（データを足せば、名前で自動的に効く）。難度はゲーム内の初期バランス案。
    /// </summary>
    public static class JctDifficulty
    {
        struct Info { public int stars; public string note; public Info(int s, string n) { stars = s; note = n; } }

        static readonly Dictionary<string, Info> Table = new Dictionary<string, Info>
        {
            { "箱崎", new Info(4, "短い間隔で進路を読む") },
            { "江戸橋", new Info(4, "分岐の先読みが鍵") },
            { "大橋", new Info(5, "高低差と進路判断に挑む") },
            { "阿波座", new Info(4, "都市高速の車線選択を試す") },
            { "谷町", new Info(4, "右・左の分岐が続く") },
            { "浜崎橋", new Info(4, "合流と分岐が重なる") },
            { "海老名", new Info(3, "圏央道との合流・分岐が多い") },
            { "豊田", new Info(3, "伊勢湾岸道への分岐") },
            { "小牧", new Info(3, "名神・中央道が交わる") },
            { "一宮", new Info(3, "東海北陸道への分岐") },
            { "草津", new Info(3, "新名神と合わさる") },
            { "大山崎", new Info(3, "京滋バイパスの合流") },
            { "吹田", new Info(3, "中国道・近畿道が交わる大きな JCT") },
            { "西宮", new Info(3, "阪神高速との接続") },
        };

        public struct Result
        {
            public int stars;          // 表示の難度（1〜5）
            public string hardest;     // いちばん難しい JCT の表示名（無ければ空）
            public int hardestStars;
            public int lanes;          // またぐ車線の数
        }

        /// <summary>JCT の名前（「大橋JCT」「一宮稲沢北/一宮JCT」など）の基準難度。表に無い JCT は ★2、JCT でなければ 0。</summary>
        public static int BaseOf(string label)
        {
            if (string.IsNullOrEmpty(label)) return 0;
            foreach (KeyValuePair<string, Info> kv in Table)
                if (label.Contains(kv.Key) && label.Contains("JCT")) return kv.Value.stars;
            return label.Contains("JCT") ? 2 : 0;
        }

        public static string NoteOf(string label)
        {
            if (string.IsNullOrEmpty(label)) return "";
            foreach (KeyValuePair<string, Info> kv in Table)
                if (label.Contains(kv.Key) && label.Contains("JCT")) return kv.Value.note;
            return "合流と分岐に注意";
        }

        public static string Stars(int n)
        {
            n = Mathf.Clamp(n, 0, 5);
            return new string('★', n) + new string('☆', 5 - n);
        }

        public static Result Evaluate(HighwayRoute r, int fromJ, int toJ)
        {
            Result res = new Result { stars = 1, hardest = "", hardestStars = 0, lanes = 0 };
            if (r == null || fromJ < 0 || toJ < 0 || fromJ >= r.Joints.Count || toJ >= r.Joints.Count) return res;
            HighwayRoute.Joint a = r.Joints[fromJ], b = r.Joints[toJ];
            float dir = b.s >= a.s ? 1f : -1f;
            float lo = Mathf.Min(a.s, b.s), hi = Mathf.Max(a.s, b.s);
            foreach (HighwayRoute.Joint j in r.Joints)
            {
                if (j == a || j == b || j.s <= lo || j.s >= hi) continue;
                int s = BaseOf(j.Label);
                if (s > res.hardestStars) { res.hardestStars = s; res.hardest = j.Label; }
            }
            // またぐ車線：入口と出口が反対の側なら、出口のあたりの車線を横切る
            int sideA = a.InSide(dir) == 0 ? -1 : a.InSide(dir);
            int sideB = b.OutSide(dir) == 0 ? -1 : b.OutSide(dir);
            int lanes = Mathf.RoundToInt(r.LanesAt(b.OutS(dir)));
            res.lanes = sideA != sideB ? Mathf.Max(1, lanes - 1) : 0;
            int baseStars = Mathf.Max(1, res.hardestStars);
            int add = res.lanes >= 3 ? 2 : (res.lanes == 2 ? 1 : 0);
            res.stars = Mathf.Clamp(baseStars + add, 1, 5);
            return res;
        }

        /// <summary>案件・区間選びに出す 1 行（「難度 ★★★☆☆（大橋JCT ★5・またぐ車線 1）」）。</summary>
        public static string Describe(Result d)
        {
            string s = "難度 <color=#ffd24a>" + Stars(d.stars) + "</color>";
            List<string> parts = new List<string>();
            if (d.hardestStars > 0) parts.Add(d.hardest + " ★" + d.hardestStars);
            parts.Add("またぐ車線 " + d.lanes);
            return s + "（" + string.Join("・", parts.ToArray()) + "）";
        }
    }
}
