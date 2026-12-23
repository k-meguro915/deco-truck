using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// PA の顔なじみとの会話・届け先での出会い・鮮魚の鮮度（企画資料 5・6 枚目）。
    /// </summary>
    public static class RoadsideTalk
    {
        public const string Regular = "顔なじみ「ハマさん」";
        public const string Cafeteria = "PA食堂「みっちゃん」";
        public const string Fan = "写真好きの兄ちゃん";

        static readonly string[] HamaLines =
        {
            "よう、また会ったな。その先の分岐は二つ手前で寄せとけよ。大型は急に入れねえからな",
            "雨の日は止まるのに倍かかる。車間はたっぷり、それだけ守りゃ荷物は無事だ",
            "合流でウインカーを早めに出すと、意外とみんな譲ってくれるもんだ。礼のハザードも忘れんなよ",
            "眠気が来たら迷わず休め。納期より命だ。…まあ、納期も大事だけどな",
            "銀河丸の奴、またスピード出してやがった。抜くなら焦らず、直線でな",
            "最近は荷台の絵を撮りに来る若いのが多いな。派手なのはいいが、底を擦らねえようにな",
        };

        static readonly string[] CafeLines =
        {
            "いらっしゃい！ 今日はカレーがおすすめよ。夜はまだ長いからね",
            "あら、また大きいのに乗ってきたわね。ちゃんと寝てる？",
            "コーヒー、いつもの濃いめにしといたわよ",
        };

        static readonly string[] FanLines =
        {
            "うわ、その荷台の大波すげえ！ 一枚撮らせてもらってもいいっすか？",
            "電飾、全部点けてるとこ見たいなあ……さすがっす！",
        };

        /// <summary>PA で停まったときの会話（話す人・せりふ）。looks が高いと写真好きが寄ってくる。</summary>
        public static void PaTalk(System.Action<string, string> say, int looks, out bool fan)
        {
            fan = false;
            if (Random.value < 0.6f) say(Regular, HamaLines[Random.Range(0, HamaLines.Length)]);
            else say(Cafeteria, CafeLines[Random.Range(0, CafeLines.Length)]);
            if (looks >= 30 && Random.value < 0.6f)
            {
                fan = true;
                say(Fan, FanLines[Random.Range(0, FanLines.Length)]);
            }
        }

        /// <summary>届け先での出会い（結果の 1 行）。届け先の名前と荷物の種類で選ぶ。</summary>
        public static string Encounter(string dest, CargoKind cargo, bool onTime, float cargoPct)
        {
            dest = dest ?? "";
            if (dest.Contains("漁港") || dest.Contains("港"))
                return onTime ? "港の競り人：「いい鮮度だ。明日の朝もあんたに頼むよ」" : "港の競り人：「セリは始まっちまったが……次は頼むぜ」";
            if (dest.Contains("市場"))
                return onTime ? "市場の仲卸：「助かったよ。あんたのトラック、遠くからでもすぐ分かるな」" : "市場の仲卸：「次は早めに頼むよ」";
            if ((dest.Contains("温泉") || dest.Contains("旅館")) && cargo == CargoKind.Fish)
                return onTime ? "旅館の女将：「まあ、活きのいいこと。板前も張り切ってるよ」" : "旅館の女将：「宴会には間に合わなかったけど、ありがとうね」";
            if (dest.Contains("温泉") || dest.Contains("旅館"))
                return cargoPct >= 90f ? "旅館の女将：「ひとつも割れてない。お茶でも飲んでいって」" : "旅館の女将：「ありがとうね。気をつけて帰って」";
            if (dest.Contains("物流センター"))
                return "センターの誘導員：「オーライ！ ……その電飾、休憩所で評判になってるぞ」";
            if (dest.Contains("商店街"))
                return "商店街のおばちゃん：「いつもありがとね。子どもたちがトラック見に来てるよ」";
            return "";
        }
    }
}
