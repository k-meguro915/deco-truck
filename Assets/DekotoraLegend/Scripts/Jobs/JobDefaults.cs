using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 標準の依頼（町の7件）。エディタでは Resources/Jobs にアセットとして書き出し（JobAssetGenerator）、
    /// 以後はアセットをインスペクターで直す。アセットが無いときだけ、ゲーム中にもここから作る。
    /// </summary>
    public static class JobDefaults
    {
        public static List<JobData> Create()
        {
            List<JobData> l = new List<JobData>();
            Make(l, "Town_Regular", 0, "町の定期便", "日用品", Destination.Shotengai,
                "夜街道を走って、商店街のまるかわ商店へ日用品を届けるいつもの便。納期に余裕があり、荷物も丈夫。",
                30000, 10000, 2000f, 0.6f, 320f, 0);
            Make(l, "Port_FreshFish", 1, "朝市の鮮魚便", "鮮魚", Destination.Port,
                "漁港の朝市のセリに間に合わせる鮮魚の便。重く、納期が厳しい。",
                55000, 30000, 3500f, 1.0f, 255f, 0);
            Make(l, "Onsen_Sake", 2, "旅館の地酒便", "地酒の一升瓶", Destination.Onsen,
                "温泉街の老舗旅館へ、宴会に出す地酒を届ける。瓶が割れやすいので丁寧に。",
                65000, 40000, 1800f, 1.6f, 330f, 10);
            Make(l, "Port_FrozenTuna", 3, "冷凍マグロの特急便", "冷凍マグロ", Destination.Port,
                "初セリに出す大物。とても重いので、坂と合流は余裕をもって。",
                85000, 50000, 6000f, 0.8f, 270f, 25);
            Make(l, "Onsen_Festival", 4, "祭りの提灯とガラス細工", "提灯・ガラス細工", Destination.Onsen,
                "温泉街の湯けむり祭りの実行委員会からの指名。看板になる車にだけ声がかかる。荷物はとても壊れやすい。",
                90000, 60000, 1500f, 2.2f, 345f, 40);
            // ---- 信頼で開く難しい依頼 ----
            JobData clinic = Make(l, "Town_Precision", 5, "診療所の検査機器便", "精密機器", Destination.Shotengai,
                "商店街の診療所へ、新しい検査機器を届ける。腕を見込んでの頼み。早めのブレーキで、なめらかに。",
                70000, 60000, 1200f, 2.4f, 340f, 0);
            clinic.requiredTrust = 20; clinic.delicate = true;
            JobData live = Make(l, "Onsen_LiveSeafood", 6, "旅館の活け造り便", "活きのいい海鮮", Destination.Onsen,
                "温泉街の旅館へ、今夜の宴会に出す海鮮を届ける。時間との勝負。",
                95000, 50000, 2600f, 1.0f, 320f, 0);
            live.requiredTrust = 35; live.freshRate = 2f;
            return l;
        }

        static JobData Make(List<JobData> l, string id, int order, string name, string cargo, Destination dest, string desc,
            int reward, int penalty, float kg, float fragility, float timeSec, int popularity)
        {
            JobData j = ScriptableObject.CreateInstance<JobData>();
            j.name = id;
            j.sortOrder = order;
            j.displayName = name;
            j.cargoName = cargo;
            j.destinationId = DestinationDefaults.IdOf(dest);
            j.description = desc;
            j.reward = reward;
            j.penalty = penalty;
            j.cargoKg = kg;
            j.fragility = fragility;
            j.timeLimitSec = timeSec;
            j.requiredPopularity = popularity;
            l.Add(j);
            return j;
        }
    }
}
