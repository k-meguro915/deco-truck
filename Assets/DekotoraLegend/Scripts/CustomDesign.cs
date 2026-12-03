using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// プレイヤーが自分で作る絵柄。荷台の横・荷台の後ろ・行灯の3枚の板それぞれに、
    ///   ・手描きの層（ペンで描いた絵。透明な PNG で保存）
    ///   ・シール（フォルダの画像、内蔵のスタンプ、文字）
    /// を重ねる。下には今までの「荷台の絵」と屋号の文字があり、その上に乗る。
    /// 保存先：Application.persistentDataPath/Design/（design.json と paint_*.png）
    /// 画像のフォルダ：ピクチャ／デコトラ・レジェンド／柄（png・jpg を入れるとエディタに出る）
    /// </summary>
    [Serializable]
    public class CustomDesign
    {
        public enum Board { Side = 0, Rear = 1, Andon = 2 }
        public static readonly string[] BoardNames = { "荷台の横", "荷台の後ろ", "行灯" };
        /// <summary>手描きの層の大きさ（板の縦横比に合わせる）</summary>
        public static readonly Vector2Int[] PaintSize = { new Vector2Int(1024, 256), new Vector2Int(512, 512), new Vector2Int(1024, 256) };

        public static readonly string[] StampNames = { "botan", "sakura", "kiku", "nami", "honoo", "kumo", "hoshi", "inazuma", "kyokko", "fuchi" };
        public static readonly string[] StampLabels = { "牡丹", "桜", "菊", "波", "炎", "雲", "星", "稲妻", "旭光", "金の縁" };

        public static readonly string[] ColorNames = { "金", "白", "黒", "赤", "朱", "桃", "橙", "黄", "黄緑", "緑", "水色", "青", "紺", "紫", "銀", "茶" };
        public static readonly Color[] Colors =
        {
            new Color(1f, 0.8f, 0.25f), Color.white, new Color(0.05f, 0.05f, 0.06f), new Color(0.85f, 0.05f, 0.08f),
            new Color(0.95f, 0.3f, 0.1f), new Color(1f, 0.45f, 0.7f), new Color(1f, 0.55f, 0.05f), new Color(1f, 0.92f, 0.15f),
            new Color(0.6f, 0.9f, 0.2f), new Color(0.05f, 0.6f, 0.25f), new Color(0.35f, 0.8f, 1f), new Color(0.1f, 0.35f, 0.95f),
            new Color(0.08f, 0.1f, 0.4f), new Color(0.55f, 0.2f, 0.85f), new Color(0.78f, 0.8f, 0.84f), new Color(0.45f, 0.25f, 0.1f),
        };

        [Serializable]
        public class Sticker
        {
            public string kind = "stamp";   // "image"：フォルダの画像　"stamp"：内蔵のスタンプ　"text"：文字
            public string src = "";         // 画像のファイル名／スタンプの名前／文字
            public float x = 0.5f, y = 0.5f; // 板の中の位置（0〜1。左下が 0）
            public float size = 0.5f;       // 板の高さに対する大きさ
            public float rot;               // 回転（度）
            public bool flip;               // 左右反転
            public int color;               // 文字の色（Colors の番号）

            public Sticker Clone() { return (Sticker)MemberwiseClone(); }
        }

        [Serializable]
        public class BoardDesign
        {
            public List<Sticker> stickers = new List<Sticker>();
        }

        public BoardDesign side = new BoardDesign();
        public BoardDesign rear = new BoardDesign();
        public BoardDesign andon = new BoardDesign();

        [NonSerialized] public Texture2D[] paint = new Texture2D[3];

        public BoardDesign Get(Board b) { return b == Board.Side ? side : (b == Board.Rear ? rear : andon); }

        // =====================================================================
        // 保存と読み込み
        // =====================================================================
        static string Dir { get { return Path.Combine(Application.persistentDataPath, "Design"); } }

        public static string ImageFolder
        {
            get
            {
                string pics = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                if (string.IsNullOrEmpty(pics)) pics = Application.persistentDataPath;
                return Path.Combine(Path.Combine(pics, "デコトラ・レジェンド"), "柄");
            }
        }

        public static CustomDesign Load()
        {
            CustomDesign d = null;
            try
            {
                string f = Path.Combine(Dir, "design.json");
                if (File.Exists(f)) d = JsonUtility.FromJson<CustomDesign>(File.ReadAllText(f));
            }
            catch (Exception e) { Debug.LogWarning("絵柄を読み込めなかった: " + e.Message); }
            if (d == null) d = new CustomDesign();
            if (d.side == null) d.side = new BoardDesign();
            if (d.rear == null) d.rear = new BoardDesign();
            if (d.andon == null) d.andon = new BoardDesign();
            d.paint = new Texture2D[3];
            for (int i = 0; i < 3; i++)
            {
                d.paint[i] = NewPaint(i);
                try
                {
                    string f = Path.Combine(Dir, "paint_" + i + ".png");
                    if (File.Exists(f))
                    {
                        Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        if (t.LoadImage(File.ReadAllBytes(f)) && t.width == d.paint[i].width && t.height == d.paint[i].height)
                        {
                            d.paint[i].SetPixels32(t.GetPixels32());
                            d.paint[i].Apply();
                        }
                        UnityEngine.Object.Destroy(t);
                    }
                }
                catch (Exception e) { Debug.LogWarning("手描きの絵を読み込めなかった: " + e.Message); }
            }
            return d;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(Path.Combine(Dir, "design.json"), JsonUtility.ToJson(this));
                for (int i = 0; i < 3; i++)
                    if (paint[i] != null) File.WriteAllBytes(Path.Combine(Dir, "paint_" + i + ".png"), paint[i].EncodeToPNG());
            }
            catch (Exception e) { Debug.LogWarning("絵柄を保存できなかった: " + e.Message); }
        }

        public static Texture2D NewPaint(int board)
        {
            Vector2Int s = PaintSize[board];
            Texture2D t = new Texture2D(s.x, s.y, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            Color32[] px = new Color32[s.x * s.y];
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        public string StickersJson() { return JsonUtility.ToJson(this); }

        public void RestoreStickers(string json)
        {
            CustomDesign d = JsonUtility.FromJson<CustomDesign>(json);
            if (d == null) return;
            side = d.side ?? new BoardDesign();
            rear = d.rear ?? new BoardDesign();
            andon = d.andon ?? new BoardDesign();
        }

        // =====================================================================
        // 画像・スタンプの読み込み（同じものは使い回す）
        // =====================================================================
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        /// <summary>柄フォルダの画像の一覧（ファイル名）。フォルダがなければ作る。</summary>
        public static List<string> ListImages()
        {
            List<string> list = new List<string>();
            try
            {
                Directory.CreateDirectory(ImageFolder);
                foreach (string f in Directory.GetFiles(ImageFolder))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext == ".png" || ext == ".jpg" || ext == ".jpeg") list.Add(Path.GetFileName(f));
                }
                list.Sort();
            }
            catch (Exception e) { Debug.LogWarning("柄フォルダを読めなかった: " + e.Message); }
            return list;
        }

        public static Texture2D StickerTexture(Sticker s)
        {
            if (s.kind == "text") return null;
            string key = s.kind + ":" + s.src;
            Texture2D t;
            if (cache.TryGetValue(key, out t) && t != null) return t;
            if (s.kind == "stamp") t = Resources.Load<Texture2D>("Stamps/" + s.src);
            else t = LoadImageFile(Path.Combine(ImageFolder, s.src));
            if (t != null) cache[key] = t;
            return t;
        }

        /// <summary>画像ファイルを読み、大きすぎるときは長い辺 1024 に縮める。</summary>
        static Texture2D LoadImageFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                Texture2D src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!src.LoadImage(File.ReadAllBytes(path))) return null;
                int max = Mathf.Max(src.width, src.height);
                if (max <= 1024) { src.wrapMode = TextureWrapMode.Clamp; return src; }
                float k = 1024f / max;
                int w = Mathf.Max(1, Mathf.RoundToInt(src.width * k)), h = Mathf.Max(1, Mathf.RoundToInt(src.height * k));
                RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(src, rt);
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                Texture2D dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
                dst.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                dst.Apply();
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.Destroy(src);
                dst.wrapMode = TextureWrapMode.Clamp;
                return dst;
            }
            catch (Exception e)
            {
                Debug.LogWarning("画像を読めなかった: " + path + " " + e.Message);
                return null;
            }
        }
    }
}
