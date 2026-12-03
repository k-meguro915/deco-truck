using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 行灯と荷台の絵に、好きな文字（屋号）を書き込む。
    /// 画面に映らない地下に「看板の台」を3つ作り、それぞれを専用のカメラで写して
    /// RenderTexture に描く。文字は OS の毛筆・明朝体フォントを使う。
    /// 描き直しは見た目を変えたときだけ（カメラは1フレームだけ動かす）。
    /// </summary>
    public class SignPainter : MonoBehaviour
    {
        public const int SignLayer = 13;
        const float BaseY = -800f;

        public RenderTexture AndonRT { get; private set; }
        public RenderTexture SideRT { get; private set; }
        public RenderTexture RearRT { get; private set; }

        class Board
        {
            public Transform root;
            public Camera cam;
            public float w, h;
            public MeshRenderer bg;
            public Transform textRoot;
            public readonly List<TextMesh> mains = new List<TextMesh>();
            public readonly List<Transform> columns = new List<Transform>();
            public Transform customRoot;      // プレイヤーの絵柄（手描きの層とシール）
            public MeshRenderer paintQuad;
            public readonly List<Material> customMats = new List<Material>();
        }

        /// <summary>プレイヤーが作った絵柄（null なら描かない）。</summary>
        public CustomDesign Custom { get; set; }
        TruckLook lastLook;
        Shader spriteShader;

        Board andon, side, rear;
        Font font;
        int stage = -1;
        TruckLook pending;
        Material unlitTemplate;
        readonly Dictionary<int, Texture2D> andonGradients = new Dictionary<int, Texture2D>();

        public static SignPainter Create(Transform parent)
        {
            GameObject go = new GameObject("SignPainter");
            go.transform.SetParent(parent, false);
            SignPainter p = go.AddComponent<SignPainter>();
            p.Build();
            return p;
        }

        void Build()
        {
            font = Font.CreateDynamicFontFromOSFont(new[]
            {
                "HG正楷書体-PRO", "HGP行書体", "HG行書体", "HGS行書体", "游明朝 Demibold", "Yu Mincho Demibold", "游明朝", "Yu Mincho", "MS Mincho", "Meiryo"
            }, 96);
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) sh = Shader.Find("Unlit/Texture");
            unlitTemplate = new Material(sh);

            AndonRT = MakeRT(1024, 256, "AndonRT");
            SideRT = MakeRT(2048, 512, "MuralSideRT");
            RearRT = MakeRT(1024, 1024, "MuralRearRT");
            andon = MakeBoard("Andon", 0, AndonRT);
            side = MakeBoard("Side", 1, SideRT);
            rear = MakeBoard("Rear", 2, RearRT);
        }

        static RenderTexture MakeRT(int w, int h, string name)
        {
            RenderTexture rt = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.name = name;
            rt.antiAliasing = 4;
            rt.useMipMap = true;
            rt.autoGenerateMips = true;
            rt.wrapMode = TextureWrapMode.Clamp;
            rt.Create();
            return rt;
        }

        Board MakeBoard(string name, int index, RenderTexture rt)
        {
            Board b = new Board();
            b.h = 2f;
            b.w = 2f * rt.width / rt.height;
            b.root = new GameObject("Board_" + name).transform;
            b.root.SetParent(transform, false);
            b.root.position = new Vector3(index * 200f, BaseY, 0f);
            b.root.gameObject.layer = SignLayer;

            GameObject bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bg.name = "Background";
            Destroy(bg.GetComponent<Collider>());
            bg.layer = SignLayer;
            bg.transform.SetParent(b.root, false);
            bg.transform.localPosition = new Vector3(0f, 0f, 1f);
            bg.transform.localScale = new Vector3(b.w, b.h, 1f);
            b.bg = bg.GetComponent<MeshRenderer>();
            b.bg.sharedMaterial = new Material(unlitTemplate);

            b.customRoot = new GameObject("Custom").transform;
            b.customRoot.SetParent(b.root, false);
            b.customRoot.gameObject.layer = SignLayer;
            GameObject pq = GameObject.CreatePrimitive(PrimitiveType.Quad);
            pq.name = "Paint";
            Destroy(pq.GetComponent<Collider>());
            pq.layer = SignLayer;
            pq.transform.SetParent(b.root, false);
            pq.transform.localPosition = new Vector3(0f, 0f, 0.6f);
            pq.transform.localScale = new Vector3(b.w, b.h, 1f);
            b.paintQuad = pq.GetComponent<MeshRenderer>();
            b.paintQuad.enabled = false;

            b.textRoot = new GameObject("Text").transform;
            b.textRoot.SetParent(b.root, false);
            b.textRoot.gameObject.layer = SignLayer;

            GameObject cg = new GameObject("Camera");
            cg.transform.SetParent(b.root, false);
            cg.transform.localPosition = new Vector3(0f, 0f, -10f);
            b.cam = cg.AddComponent<Camera>();
            b.cam.orthographic = true;
            b.cam.orthographicSize = b.h * 0.5f;
            b.cam.cullingMask = 1 << SignLayer;
            b.cam.clearFlags = CameraClearFlags.SolidColor;
            b.cam.backgroundColor = Color.black;
            b.cam.nearClipPlane = 1f;
            b.cam.farClipPlane = 30f;
            b.cam.allowHDR = false;
            b.cam.targetTexture = rt;
            b.cam.enabled = false;
            return b;
        }

        /// <summary>見た目に合わせて描き直す（数フレームかけて行う）。</summary>
        public void Paint(TruckLook look)
        {
            pending = look.Clone();
            lastLook = pending;
            stage = 0;
        }

        /// <summary>絵柄を変えたあと、3枚とも描き直す。</summary>
        public void RefreshCustom()
        {
            if (lastLook != null) Paint(lastLook);
        }

        public RenderTexture BoardRT(CustomDesign.Board b)
        {
            return b == CustomDesign.Board.Side ? SideRT : (b == CustomDesign.Board.Rear ? RearRT : AndonRT);
        }

        Board BoardOf(CustomDesign.Board b) { return b == CustomDesign.Board.Side ? side : (b == CustomDesign.Board.Rear ? rear : andon); }

        /// <summary>板の横幅（高さを 1 としたとき）。</summary>
        public float BoardAspect(CustomDesign.Board b) { Board x = BoardOf(b); return x.w / x.h; }

        /// <summary>エディタで描いている最中：その板だけ、いますぐ描き直す。</summary>
        public void RenderLive(CustomDesign.Board b)
        {
            Board x = BoardOf(b);
            BuildCustom(x, (int)b);
            x.cam.Render();
        }

        void LateUpdate()
        {
            if (stage < 0) return;
            if (stage == 0)
            {
                SetupAndon(pending);
                SetupMural(side, pending.mural, false, pending.muralText, LookCatalog.TextColors[pending.muralTextColor]);
                SetupMural(rear, pending.mural, true, pending.rearText, LookCatalog.TextColors[pending.muralTextColor]);
                BuildCustom(side, (int)CustomDesign.Board.Side);
                BuildCustom(rear, (int)CustomDesign.Board.Rear);
                BuildCustom(andon, (int)CustomDesign.Board.Andon);
                stage = 1;
            }
            else if (stage == 1)
            {
                // 文字の大きさが決まった（1フレーム後）ので、枠に収まるよう縮め、カメラで写す
                Fit(andon, andon.w * 0.86f, andon.h * 0.72f);
                Fit(side, side.w * 0.42f, side.h * 0.8f);
                Fit(rear, rear.w * 0.82f, rear.h * 0.8f);
                andon.cam.enabled = side.cam.enabled = rear.cam.enabled = true;
                stage = 2;
            }
            else
            {
                andon.cam.enabled = side.cam.enabled = rear.cam.enabled = false;
                stage = -1;
            }
        }

        // =====================================================================
        // プレイヤーの絵柄：手描きの層とシール（画像・スタンプ・文字）
        // =====================================================================
        void BuildCustom(Board b, int index)
        {
            // Destroy は1フレーム遅れて消えるので、先に隠す（すぐ描き直すとき古いシールが写らないように）
            foreach (Transform c in b.customRoot) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
            b.customRoot.DetachChildren();
            foreach (Material m in b.customMats) if (m != null) Destroy(m);
            b.customMats.Clear();
            if (Custom == null) { b.paintQuad.enabled = false; return; }
            if (spriteShader == null) spriteShader = Shader.Find("Dekotora/BoardSprite");
            if (spriteShader == null) return;

            // 手描きの層
            Texture2D paint = Custom.paint != null && index < Custom.paint.Length ? Custom.paint[index] : null;
            b.paintQuad.enabled = paint != null;
            if (paint != null)
            {
                Material pm = b.paintQuad.sharedMaterial;
                if (pm == null || pm.shader != spriteShader) { pm = new Material(spriteShader); b.paintQuad.sharedMaterial = pm; }
                pm.SetTexture("_MainTex", paint);
            }

            // シール（並び順に、後のものほど手前）
            List<CustomDesign.Sticker> list = Custom.Get((CustomDesign.Board)index).stickers;
            for (int i = 0; i < list.Count; i++)
            {
                CustomDesign.Sticker st = list[i];
                Vector3 pos = new Vector3((st.x - 0.5f) * b.w, (st.y - 0.5f) * b.h, 0.5f - i * 0.004f);
                Quaternion rot = Quaternion.Euler(0f, 0f, st.rot);
                if (st.kind == "text")
                {
                    if (string.IsNullOrEmpty(st.src)) continue;
                    Transform g = new GameObject("StickerText").transform;
                    g.SetParent(b.customRoot, false);
                    g.gameObject.layer = SignLayer;
                    g.localPosition = pos;
                    g.localRotation = rot;
                    float cs = st.size * b.h / 9.6f;
                    g.localScale = new Vector3(st.flip ? -1f : 1f, 1f, 1f);
                    Color fill = CustomDesign.Colors[Mathf.Clamp(st.color, 0, CustomDesign.Colors.Length - 1)];
                    Color edge = (fill.r + fill.g + fill.b) < 0.6f ? new Color(0.95f, 0.92f, 0.85f) : new Color(0.07f, 0.03f, 0.03f);
                    for (int k = 0; k <= 12; k++)
                    {
                        bool main = k == 12;
                        TextMesh tm = MakeTextMesh(g, st.src, main ? fill : edge);
                        tm.characterSize = cs;
                        float a = k * Mathf.PI * 2f / 12f;
                        tm.transform.localPosition = main ? Vector3.zero : new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0.001f) * st.size * b.h * 0.035f;
                    }
                }
                else
                {
                    Texture2D tex = CustomDesign.StickerTexture(st);
                    if (tex == null) continue;
                    GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    q.name = "Sticker";
                    Destroy(q.GetComponent<Collider>());
                    q.layer = SignLayer;
                    q.transform.SetParent(b.customRoot, false);
                    q.transform.localPosition = pos;
                    q.transform.localRotation = rot;
                    float hgt = st.size * b.h;
                    q.transform.localScale = new Vector3(hgt * tex.width / (float)tex.height, hgt, 1f);
                    Material m = new Material(spriteShader);
                    m.SetTexture("_MainTex", tex);
                    m.SetFloat("_Flip", st.flip ? 1f : 0f);
                    q.GetComponent<MeshRenderer>().sharedMaterial = m;
                    b.customMats.Add(m);
                }
            }
        }

        // =====================================================================
        // 台の中身
        // =====================================================================
        void ClearText(Board b)
        {
            foreach (Transform c in b.textRoot) Destroy(c.gameObject);
            b.textRoot.DetachChildren();
            b.mains.Clear();
            b.columns.Clear();
            b.textRoot.localScale = Vector3.one;
            b.textRoot.localPosition = Vector3.zero;
        }

        void SetupAndon(TruckLook look)
        {
            Texture2D g;
            if (!andonGradients.TryGetValue(look.andonStyle, out g) || g == null)
            {
                g = AndonTexture(look.andonStyle);
                andonGradients[look.andonStyle] = g;
            }
            SetBackground(andon, g);
            ClearText(andon);
            Color txt = LookCatalog.AndonText[look.andonStyle];
            Color edge = look.andonStyle == 3 ? new Color(1f, 0.95f, 0.8f) : new Color(0.08f, 0.02f, 0.02f);
            Transform col = AddText(andon, Spaced(look.andonText), txt, edge, 0.035f);
            andon.columns.Add(col);
        }

        void SetupMural(Board b, int design, bool isRear, string text, Color color)
        {
            Texture2D bgTex = Resources.Load<Texture2D>("Custom/" + (isRear ? "MuralRear_" : "Mural_") + design);
            SetBackground(b, bgTex);
            ClearText(b);
            Color edge = (color.r + color.g + color.b) < 0.5f ? new Color(0.95f, 0.92f, 0.85f) : new Color(0.07f, 0.03f, 0.03f);
            if (string.IsNullOrEmpty(text)) return;
            if (!isRear)
            {
                Transform col = AddText(b, text, color, edge, 0.04f);
                b.columns.Add(col);
                b.textRoot.localPosition = new Vector3(b.w * 0.25f, 0f, 0f);
            }
            else
            {
                // 縦書き。4文字ずつの列を、右の列から並べる
                string t = text.Trim();
                int perCol = t.Length <= 4 ? t.Length : Mathf.CeilToInt(t.Length / 2f);
                perCol = Mathf.Clamp(perCol, 1, 4);
                int cols = Mathf.CeilToInt(t.Length / (float)perCol);
                for (int c = 0; c < cols; c++)
                {
                    string part = t.Substring(c * perCol, Mathf.Min(perCol, t.Length - c * perCol));
                    Transform col = AddText(b, Vertical(part), color, edge, 0.04f);
                    b.columns.Add(col);
                }
            }
        }

        static string Spaced(string s) { return s; }

        static string Vertical(string s)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(s[i]);
            }
            return sb.ToString();
        }

        void SetBackground(Board b, Texture tex)
        {
            Material m = b.bg.sharedMaterial;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            m.color = Color.white;
        }

        /// <summary>縁取り付きの文字（縁は同じ文字を周りに少しずつずらして重ねる）。</summary>
        Transform AddText(Board b, string text, Color fill, Color edge, float edgeWidth)
        {
            Transform group = new GameObject("TextGroup").transform;
            group.SetParent(b.textRoot, false);
            group.gameObject.layer = SignLayer;
            for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.PI * 2f / 16f;
                TextMesh o = MakeTextMesh(group, text, edge);
                o.transform.localPosition = new Vector3(Mathf.Cos(a) * edgeWidth, Mathf.Sin(a) * edgeWidth, 0.02f);
            }
            TextMesh main = MakeTextMesh(group, text, fill);
            main.transform.localPosition = Vector3.zero;
            b.mains.Add(main);
            return group;
        }

        TextMesh MakeTextMesh(Transform parent, string text, Color color)
        {
            GameObject go = new GameObject("Glyphs");
            go.layer = SignLayer;
            go.transform.SetParent(parent, false);
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.font = font;
            tm.fontSize = 96;
            tm.characterSize = 0.05f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.lineSpacing = 0.92f;
            tm.color = color;
            tm.text = text;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            return tm;
        }

        /// <summary>文字の群れを maxW × maxH に収まる大きさにする。列が複数なら右から並べる。</summary>
        void Fit(Board b, float maxW, float maxH)
        {
            if (b.mains.Count == 0) return;
            float colW = 0f, colH = 0f;
            foreach (TextMesh tm in b.mains)
            {
                Bounds bb = tm.GetComponent<Renderer>().bounds;
                colW = Mathf.Max(colW, bb.size.x);
                colH = Mathf.Max(colH, bb.size.y);
            }
            if (colW < 1e-4f || colH < 1e-4f) return;
            int n = b.columns.Count;
            float gap = colW * 0.18f;
            float totalW = n * colW + (n - 1) * gap;
            float s = Mathf.Min(maxW / totalW, maxH / colH);
            s = Mathf.Min(s, 3f);
            // 列を右から並べる（縦書きのとき）。横書きは1列なので中央
            for (int i = 0; i < n; i++)
            {
                float x = (totalW * 0.5f - colW * 0.5f) - i * (colW + gap);
                b.columns[i].localPosition = new Vector3(x, 0f, 0f);
            }
            b.textRoot.localScale = new Vector3(s, s, 1f);
        }

        static Texture2D AndonTexture(int style)
        {
            Color top = LookCatalog.AndonTop[style];
            Color bottom = top * 0.6f;
            bottom.a = 1f;
            const int w = 64, h = 64;
            Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color frame = style == 2 ? new Color(0.85f, 0.85f, 0.88f) : new Color(1f, 0.84f, 0.43f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    bool edge = x < 2 || y < 4 || x >= w - 2 || y >= h - 4;
                    Color c = edge ? frame : Color.Lerp(bottom, top, (float)y / (h - 1));
                    t.SetPixel(x, y, c);
                }
            t.Apply();
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            return t;
        }

        void OnDestroy()
        {
            if (AndonRT != null) AndonRT.Release();
            if (SideRT != null) SideRT.Release();
            if (RearRT != null) RearRT.Release();
        }
    }
}
