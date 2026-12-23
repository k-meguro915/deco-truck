using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// ガレージで決める見た目（走りには関わらない。追加パーツは Coolness で「かっこよさ」に入る）。PlayerPrefs に保存して、次に遊ぶときも残す。
    /// 数字は LookCatalog の選択肢の番号。
    /// </summary>
    [System.Serializable]
    public class TruckLook
    {
        // ---- 外装の色 ----
        public int cabColor = 0;
        public int sideColor = 0;
        public int chrome = 0;
        public int bulbs = 0;
        public int neon = 0;
        public int lightPattern = 0;   // 電飾の点灯パターン（DecoLightShow.PatternNames）
        // ---- 荷台の絵と行灯 ----
        public int mural = 6;          // 大波（浮世絵）：企画資料の赤×メッキ×白い大波の車
        public int muralTextColor = 0;
        public int andonStyle = 0;
        public string andonText = "夜街道";
        public string muralText = "夜街道";
        public string rearText = "一夢一路";
        // ---- 内装 ----
        // 標準は、赤い金華山で統一した内装（壁・天井・ダッシュ上面・座面・パネル）、赤いカーペット、木目のハンドル
        public int wall = 1;
        public int ceiling = 0;
        public int dashTop = 1;
        public int seat = 4;
        public int panel = 2;
        public int floor = 2;
        public int knob = 0;
        public int wheel = 4;
        public int interiorVersion = 2;   // 内装の標準を変えたときに、保存済みの見た目を一度だけ新しい標準へ移す
        public int domeLight = 0;
        public bool chandelier = true;
        public bool corsage = true;
        // ---- ガレージで選んだパーツ（ヤンキーホーン・バイザーなど）。CustomPart の ID ----
        public List<string> parts = new List<string>();
        // 古い保存データ（パーツが番号だったころ）の読み込み用。読んだら parts に移す
        public int horns = 0, visor = 0, markerRows = 0, spots = 0, mudflap = 0;

        const string Key = "DekotoraLegend.TruckLook";

        public static TruckLook Load()
        {
            return FromJson(PlayerPrefs.GetString(Key, ""));
        }

        /// <summary>保存した JSON から戻す（古い版の形も直す。空・壊れていたら標準）。セーブ（SaveData.lookJson）からも使う。</summary>
        public static TruckLook FromJson(string json)
        {
            try
            {
                if (!string.IsNullOrEmpty(json))
                {
                    TruckLook l = JsonUtility.FromJson<TruckLook>(json);
                    if (l != null)
                    {
                        if (!json.Contains("interiorVersion"))
                        {
                            // 内装を作り直す前に保存された見た目：内装だけ新しい標準にする（外装・荷台の絵などはそのまま）
                            TruckLook d = new TruckLook();
                            l.wall = d.wall; l.ceiling = d.ceiling; l.dashTop = d.dashTop; l.seat = d.seat;
                            l.panel = d.panel; l.floor = d.floor; l.wheel = d.wheel;
                            l.interiorVersion = d.interiorVersion;
                        }
                        if (!json.Contains("\"parts\"")) l.MigrateOldParts();
                        l.Clamp();
                        return l;
                    }
                }
            }
            catch (System.Exception)
            {
                // 壊れていたら標準に戻す
            }
            return new TruckLook();
        }

        public void Save()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        /// <summary>
        /// 内装の小物の「かっこよさ」（シャンデリア 2、コサージュ 1）。ガレージのパーツの分は各パーツのステータスに入っている。
        /// 色や絵柄は好みなので点にしない。
        /// </summary>
        public int Coolness()
        {
            int c = 0;
            if (chandelier) c += 2;
            if (corsage) c += 1;
            return c;
        }

        /// <summary>選んでいるパーツの ID（そのカテゴリに無ければ null）。</summary>
        public string PartIn(PartCategory c)
        {
            foreach (string id in parts)
            {
                CustomPart p = PartCatalog.Get(id);
                if (p != null && p.category == c) return id;
            }
            return null;
        }

        /// <summary>そのカテゴリのパーツを選ぶ（null で外す）。</summary>
        public void SetPart(PartCategory c, CustomPart p)
        {
            parts.RemoveAll(id => { CustomPart q = PartCatalog.Get(id); return q == null || q.category == c; });
            if (p != null) parts.Add(p.Id);
        }

        /// <summary>パーツが番号で保存されていたころのデータを、パーツの ID に直す。</summary>
        void MigrateOldParts()
        {
            parts = new List<string>();
            string[] hornIds = { null, "Horn_2", "Horn_4", "Horn_6" };
            string[] visorIds = { null, "Visor_Chrome", "Visor_Body", "Visor_Long" };
            string[] markerIds = { null, "Marker_1", "Marker_2" };
            string[] spotIds = { null, "Spot_2", "Spot_4" };
            string[] flapIds = { null, "Mudflap_Red", "Mudflap_White", "Mudflap_Kinkazan" };
            void Add(string[] ids, int i) { if (i > 0 && i < ids.Length && PartCatalog.Get(ids[i]) != null) parts.Add(ids[i]); }
            Add(hornIds, horns); Add(visorIds, visor); Add(markerIds, markerRows); Add(spotIds, spots); Add(flapIds, mudflap);
            horns = visor = markerRows = spots = mudflap = 0;
        }

        public TruckLook Clone() { return JsonUtility.FromJson<TruckLook>(JsonUtility.ToJson(this)); }

        public bool SameAs(TruckLook o) { return o != null && JsonUtility.ToJson(this) == JsonUtility.ToJson(o); }

        public void Clamp()
        {
            cabColor = C(cabColor, LookCatalog.PaintNames.Length);
            sideColor = C(sideColor, LookCatalog.PaintNames.Length);
            chrome = C(chrome, LookCatalog.ChromeNames.Length);
            bulbs = C(bulbs, LookCatalog.BulbNames.Length);
            neon = C(neon, LookCatalog.NeonNames.Length);
            lightPattern = C(lightPattern, DecoLightShow.PatternNames.Length);
            mural = C(mural, LookCatalog.MuralNames.Length);
            muralTextColor = C(muralTextColor, LookCatalog.TextColorNames.Length);
            andonStyle = C(andonStyle, LookCatalog.AndonNames.Length);
            wall = C(wall, LookCatalog.WallNames.Length);
            ceiling = C(ceiling, LookCatalog.CeilingNames.Length);
            dashTop = C(dashTop, LookCatalog.DashTopNames.Length);
            seat = C(seat, LookCatalog.SeatNames.Length);
            panel = C(panel, LookCatalog.PanelNames.Length);
            floor = C(floor, LookCatalog.FloorNames.Length);
            knob = C(knob, LookCatalog.KnobNames.Length);
            wheel = C(wheel, LookCatalog.WheelNames.Length);
            domeLight = C(domeLight, LookCatalog.DomeNames.Length);
            if (parts == null) parts = new List<string>();
            if (andonText == null) andonText = "";
            if (muralText == null) muralText = "";
            if (rearText == null) rearText = "";
        }

        static int C(int v, int n) { return Mathf.Clamp(v, 0, n - 1); }
    }

    /// <summary>ガレージの選択肢（名前と色）。</summary>
    public static class LookCatalog
    {
        // ---- 塗装 ----
        public static readonly string[] PaintNames = { "赤", "黒", "白", "紺", "紫", "金", "緑", "ピンク", "銀" };
        public static readonly Color[] PaintColors =
        {
            new Color(0.5f, 0.02f, 0.04f), new Color(0.02f, 0.02f, 0.025f), new Color(0.85f, 0.85f, 0.83f),
            new Color(0.03f, 0.08f, 0.35f), new Color(0.28f, 0.04f, 0.4f), new Color(0.75f, 0.55f, 0.15f),
            new Color(0.03f, 0.3f, 0.12f), new Color(0.85f, 0.3f, 0.55f), new Color(0.55f, 0.57f, 0.6f)
        };

        public static readonly string[] ChromeNames = { "シルバー", "ゴールド", "ブラック" };
        public static readonly Color[] ChromeColors = { new Color(0.92f, 0.93f, 0.96f), new Color(1f, 0.78f, 0.36f), new Color(0.32f, 0.32f, 0.35f) };

        // 電飾：アンバー・赤・青の3色の球を、それぞれ何色で光らせるか
        public static readonly string[] BulbNames = { "標準", "アンバー", "赤", "青", "緑", "ピンク", "白", "虹色" };
        public static readonly Color Amber = new Color(1f, 0.55f, 0.08f), Red = new Color(1f, 0.08f, 0.06f), Blue = new Color(0.2f, 0.45f, 1f);
        public static readonly Color[] BulbSolid =
        {
            Color.clear, Amber, Red, Blue, new Color(0.15f, 1f, 0.3f), new Color(1f, 0.3f, 0.7f), new Color(1f, 0.95f, 0.85f), Color.clear
        };
        public const int BulbRainbow = 7;

        public static readonly string[] NeonNames = { "紫", "青", "赤", "緑", "ピンク", "白", "消す" };
        public static readonly Color[] NeonColors =
        {
            new Color(0.45f, 0.25f, 1f), new Color(0.15f, 0.4f, 1f), new Color(1f, 0.1f, 0.08f), new Color(0.15f, 1f, 0.35f),
            new Color(1f, 0.3f, 0.75f), new Color(0.9f, 0.92f, 1f), Color.black
        };

        // ---- 荷台の絵と行灯 ----
        public static readonly string[] MuralNames = { "旭日と波", "銀河と月", "富士と桜", "炎", "鯉と波", "雷雲と稲妻", "大波（浮世絵）" };
        public static readonly string[] TextColorNames = { "金", "白", "赤", "銀", "黒" };
        public static readonly Color[] TextColors =
        {
            new Color(0.96f, 0.8f, 0.31f), new Color(0.98f, 0.97f, 0.93f), new Color(0.9f, 0.1f, 0.08f),
            new Color(0.8f, 0.85f, 0.92f), new Color(0.05f, 0.05f, 0.06f)
        };
        public static readonly string[] AndonNames = { "赤", "青", "黒", "金", "紫", "緑" };
        public static readonly Color[] AndonTop =
        {
            new Color(0.59f, 0.04f, 0.06f), new Color(0.08f, 0.24f, 0.63f), new Color(0.08f, 0.08f, 0.09f),
            new Color(0.85f, 0.62f, 0.18f), new Color(0.38f, 0.06f, 0.5f), new Color(0.05f, 0.4f, 0.16f)
        };
        public static readonly Color[] AndonText =
        {
            new Color(1f, 0.88f, 0.47f), new Color(0.92f, 0.96f, 1f), new Color(1f, 0.82f, 0.35f),
            new Color(0.35f, 0.05f, 0.05f), new Color(1f, 0.88f, 0.5f), new Color(1f, 0.95f, 0.75f)
        };

        // ---- 内装（生地の種類） ----
        public enum Fab { Botan, KinRed, KinBlack, KinBlue, KinPurple, KinGreen, Leopard, Sakura, Suede, LeatherBlack, LeatherRed, LeatherWhite, MatFlower, CarpetBlack, CarpetRed }

        public static readonly string[] WallNames = { "紫の牡丹", "金華山（赤）", "金華山（黒）", "金華山（青）", "豹柄", "桜ちりめん" };
        public static readonly Fab[] WallFabs = { Fab.Botan, Fab.KinRed, Fab.KinBlack, Fab.KinBlue, Fab.Leopard, Fab.Sakura };
        public static readonly string[] CeilingNames = { "金華山（赤）", "金華山（黒）", "金華山（青）", "金華山（紫）", "金華山（緑）", "紫の牡丹" };
        public static readonly Fab[] CeilingFabs = { Fab.KinRed, Fab.KinBlack, Fab.KinBlue, Fab.KinPurple, Fab.KinGreen, Fab.Botan };
        public static readonly string[] DashTopNames = { "豹柄", "金華山（赤）", "桜ちりめん", "黒革" };
        public static readonly Fab[] DashTopFabs = { Fab.Leopard, Fab.KinRed, Fab.Sakura, Fab.LeatherBlack };
        public static readonly string[] SeatNames = { "グレーのスエード", "黒革", "赤革", "白革", "金華山（赤）", "豹柄" };
        public static readonly Fab[] SeatFabs = { Fab.Suede, Fab.LeatherBlack, Fab.LeatherRed, Fab.LeatherWhite, Fab.KinRed, Fab.Leopard };
        public static readonly string[] PanelNames = { "桜ちりめん", "黒革", "金華山（赤）", "豹柄" };
        public static readonly Fab[] PanelFabs = { Fab.Sakura, Fab.LeatherBlack, Fab.KinRed, Fab.Leopard };
        public static readonly string[] FloorNames = { "花柄のマット", "黒のカーペット", "赤のカーペット" };
        public static readonly Fab[] FloorFabs = { Fab.MatFlower, Fab.CarpetBlack, Fab.CarpetRed };

        public static readonly string[] KnobNames = { "透明クリスタル", "ピンククリスタル", "ブルークリスタル", "アンバー", "金" };
        public static readonly Color[] KnobColors =
        {
            new Color(0.86f, 0.93f, 1f, 0.55f), new Color(1f, 0.45f, 0.75f, 0.6f), new Color(0.35f, 0.6f, 1f, 0.6f),
            new Color(1f, 0.6f, 0.15f, 0.6f), new Color(1f, 0.78f, 0.36f, 1f)
        };
        public static readonly string[] WheelNames = { "メッキ", "金メッキ", "黒革", "赤革", "木目" };
        public static readonly string[] DomeNames = { "電球色", "白", "ピンク", "水色", "紫" };
        public static readonly Color[] DomeColors =
        {
            new Color(1f, 0.8f, 0.64f), new Color(0.95f, 0.97f, 1f), new Color(1f, 0.55f, 0.75f),
            new Color(0.55f, 0.85f, 1f), new Color(0.7f, 0.45f, 1f)
        };
    }
}
