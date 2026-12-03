using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DekotoraLegend
{
    /// <summary>
    /// 絵柄エディタ（ガレージから開く）。荷台の横・荷台の後ろ・行灯の板に、
    /// ペン・消しゴム・塗りつぶしで描き、画像・スタンプ・文字のシールを貼る。左右対称にも描ける。
    /// 画面の真ん中の大きな絵は、トラックに貼られる絵そのもの（SignPainter の RenderTexture）。
    /// マウスでも、ゲームパッド（プロコン）でも操作できる。
    /// </summary>
    public class DesignEditor : MonoBehaviour
    {
        enum Tool { Pen, Eraser, Fill, Sticker }
        static readonly string[] ToolNames = { "ペン", "消しゴム", "塗りつぶし", "シール（選ぶ・動かす）" };
        static readonly string[] SizeNames = { "細", "中", "太", "特太" };
        static readonly float[] SizePx = { 3f, 7f, 15f, 30f };      // 板の高さ 256px のときの半径
        enum Sub { None, Images, Stamps, Text }

        SignPainter painter;
        CustomDesign design;
        Action onClose;
        public bool IsOpen { get; private set; }

        CustomDesign.Board board = CustomDesign.Board.Side;
        Tool tool = Tool.Pen;
        int sizeIndex = 1, colorIndex;
        bool mirror;
        Sub sub;
        int selected = -1;
        string newText = "一番星";
        List<string> images = new List<string>();
        Vector2 imageScroll, panelScroll;

        // 手描きの層
        Color32[] px;
        int pw, ph;
        bool stroking;
        Vector2 lastPt;
        Vector2 dragOffset;
        bool dirtyTex;

        // 取り消し
        class Snap { public int board; public Color32[] px; public string json; }
        readonly List<Snap> undo = new List<Snap>();
        string openJson;
        Color32[][] openPaint;

        // パッド
        Vector2 cursor = new Vector2(0.5f, 0.5f);
        bool padDown;

        Rect canvasRect;
        GUIStyle sTitle, sText, sSmall, sBtn, sOn;
        Texture2D panelTex, white;
        Font font;

        public static DesignEditor Attach(GameObject host) { return host.AddComponent<DesignEditor>(); }

        public void Open(SignPainter painter, CustomDesign design, Action onClose)
        {
            this.painter = painter;
            this.design = design;
            this.onClose = onClose;
            IsOpen = true;
            openJson = design.StickersJson();
            openPaint = new Color32[3][];
            for (int i = 0; i < 3; i++) openPaint[i] = design.paint[i].GetPixels32();
            undo.Clear();
            selected = -1;
            sub = Sub.None;
            LoadBoard(CustomDesign.Board.Side);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Close(bool save)
        {
            if (save) design.Save();
            else
            {
                design.RestoreStickers(openJson);
                for (int i = 0; i < 3; i++) { design.paint[i].SetPixels32(openPaint[i]); design.paint[i].Apply(); }
            }
            painter.RefreshCustom();
            IsOpen = false;
            Action a = onClose;
            onClose = null;
            if (a != null) a();
        }

        void LoadBoard(CustomDesign.Board b)
        {
            board = b;
            Texture2D t = design.paint[(int)b];
            px = t.GetPixels32();
            pw = t.width;
            ph = t.height;
            selected = -1;
            painter.RenderLive(board);
        }

        List<CustomDesign.Sticker> Stickers { get { return design.Get(board).stickers; } }

        void PushUndo()
        {
            undo.Add(new Snap { board = (int)board, px = (Color32[])px.Clone(), json = design.StickersJson() });
            if (undo.Count > 25) undo.RemoveAt(0);
        }

        void Undo()
        {
            if (undo.Count == 0) return;
            Snap s = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            design.RestoreStickers(s.json);
            if (s.board != (int)board) LoadBoard((CustomDesign.Board)s.board);
            px = s.px;
            design.paint[s.board].SetPixels32(px);
            design.paint[s.board].Apply();
            selected = -1;
            painter.RenderLive(board);
        }

        // =====================================================================
        // 手描き
        // =====================================================================
        float BrushR { get { return SizePx[sizeIndex] * ph / 256f; } }

        void Dab(float cx, float cy, bool erase)
        {
            DabOne(cx, cy, erase);
            if (mirror) DabOne(pw - 1 - cx, cy, erase);
        }

        void DabOne(float cx, float cy, bool erase)
        {
            float r = BrushR;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1)), x1 = Mathf.Min(pw - 1, Mathf.CeilToInt(cx + r + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - 1)), y1 = Mathf.Min(ph - 1, Mathf.CeilToInt(cy + r + 1));
            Color c = CustomDesign.Colors[colorIndex];
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    float a = Mathf.Clamp01(r + 0.5f - d);
                    if (a <= 0f) continue;
                    int i = y * pw + x;
                    Color32 dst = px[i];
                    if (erase)
                    {
                        dst.a = (byte)(dst.a * (1f - a));
                        px[i] = dst;
                    }
                    else
                    {
                        float da = dst.a / 255f;
                        float oa = a + da * (1f - a);
                        if (oa <= 0f) continue;
                        float rr = (c.r * a + dst.r / 255f * da * (1f - a)) / oa;
                        float gg = (c.g * a + dst.g / 255f * da * (1f - a)) / oa;
                        float bb = (c.b * a + dst.b / 255f * da * (1f - a)) / oa;
                        px[i] = new Color32((byte)(rr * 255f), (byte)(gg * 255f), (byte)(bb * 255f), (byte)(oa * 255f));
                    }
                }
            dirtyTex = true;
        }

        void StrokeTo(Vector2 p, bool erase)
        {
            float step = Mathf.Max(1f, BrushR * 0.35f);
            float len = Vector2.Distance(lastPt, p);
            int n = Mathf.Max(1, Mathf.CeilToInt(len / step));
            for (int k = 1; k <= n; k++)
            {
                Vector2 q = Vector2.Lerp(lastPt, p, k / (float)n);
                Dab(q.x, q.y, erase);
            }
            lastPt = p;
        }

        void FloodFill(int sx, int sy)
        {
            FloodOne(sx, sy);
            if (mirror) FloodOne(pw - 1 - sx, sy);
            dirtyTex = true;
        }

        void FloodOne(int sx, int sy)
        {
            if (sx < 0 || sy < 0 || sx >= pw || sy >= ph) return;
            Color32 target = px[sy * pw + sx];
            Color cf = CustomDesign.Colors[colorIndex];
            Color32 fill = new Color32((byte)(cf.r * 255f), (byte)(cf.g * 255f), (byte)(cf.b * 255f), 255);
            if (Near(target, fill)) return;
            bool[] seen = new bool[pw * ph];
            Stack<int> st = new Stack<int>();
            st.Push(sy * pw + sx);
            while (st.Count > 0)
            {
                int i = st.Pop();
                if (seen[i]) continue;
                seen[i] = true;
                if (!Near(px[i], target)) continue;
                px[i] = fill;
                int x = i % pw, y = i / pw;
                if (x > 0) st.Push(i - 1);
                if (x < pw - 1) st.Push(i + 1);
                if (y > 0) st.Push(i - pw);
                if (y < ph - 1) st.Push(i + pw);
            }
        }

        static bool Near(Color32 a, Color32 b)
        {
            if (a.a < 40 && b.a < 40) return true;
            return Mathf.Abs(a.a - b.a) < 60 && Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 70;
        }

        void ClearPaint()
        {
            PushUndo();
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 0);
            dirtyTex = true;
        }

        void FlushTex()
        {
            if (!dirtyTex) return;
            dirtyTex = false;
            Texture2D t = design.paint[(int)board];
            t.SetPixels32(px);
            t.Apply();
            painter.RenderLive(board);
        }

        // =====================================================================
        // シール
        // =====================================================================
        void AddSticker(CustomDesign.Sticker s)
        {
            PushUndo();
            Stickers.Add(s);
            selected = Stickers.Count - 1;
            tool = Tool.Sticker;
            painter.RenderLive(board);
        }

        /// <summary>シールの半分の大きさ（板の高さを 1 とした単位）。</summary>
        Vector2 HalfSize(CustomDesign.Sticker s)
        {
            if (s.kind == "text")
            {
                string[] lines = s.src.Split('\n');
                int longest = 1;
                foreach (string l in lines) longest = Mathf.Max(longest, l.Length);
                return new Vector2(s.size * 0.5f * longest * 0.95f, s.size * 0.5f * lines.Length * 0.92f);
            }
            Texture2D t = CustomDesign.StickerTexture(s);
            float asp = t != null ? t.width / (float)t.height : 1f;
            return new Vector2(s.size * 0.5f * asp, s.size * 0.5f);
        }

        int PickSticker(Vector2 uv)
        {
            float asp = painter.BoardAspect(board);
            Vector2 p = new Vector2((uv.x - 0.5f) * asp, uv.y - 0.5f);
            for (int i = Stickers.Count - 1; i >= 0; i--)
            {
                CustomDesign.Sticker s = Stickers[i];
                Vector2 c = new Vector2((s.x - 0.5f) * asp, s.y - 0.5f);
                Vector2 d = Quaternion.Euler(0f, 0f, -s.rot) * (Vector3)(p - c);
                Vector2 h = HalfSize(s);
                if (Mathf.Abs(d.x) <= h.x && Mathf.Abs(d.y) <= h.y) return i;
            }
            return -1;
        }

        void ChangeSelected(Action<CustomDesign.Sticker> f)
        {
            if (selected < 0 || selected >= Stickers.Count) return;
            PushUndo();
            f(Stickers[selected]);
            painter.RenderLive(board);
        }

        // =====================================================================
        // 入力（キャンバスの上のマウス・パッド）
        // =====================================================================
        Vector2 ToPixel(Vector2 uv) { return new Vector2(uv.x * pw, uv.y * ph); }

        void PointerDown(Vector2 uv)
        {
            if (tool == Tool.Pen || tool == Tool.Eraser)
            {
                PushUndo();
                stroking = true;
                lastPt = ToPixel(uv);
                Dab(lastPt.x, lastPt.y, tool == Tool.Eraser);
            }
            else if (tool == Tool.Fill)
            {
                PushUndo();
                Vector2 p = ToPixel(uv);
                FloodFill(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
            }
            else
            {
                selected = PickSticker(uv);
                if (selected >= 0)
                {
                    PushUndo();
                    stroking = true;
                    dragOffset = new Vector2(Stickers[selected].x, Stickers[selected].y) - uv;
                }
            }
        }

        void PointerDrag(Vector2 uv)
        {
            if (!stroking) return;
            if (tool == Tool.Pen || tool == Tool.Eraser) StrokeTo(ToPixel(uv), tool == Tool.Eraser);
            else if (tool == Tool.Sticker && selected >= 0 && selected < Stickers.Count)
            {
                Vector2 p = uv + dragOffset;
                Stickers[selected].x = Mathf.Clamp(p.x, -0.2f, 1.2f);
                Stickers[selected].y = Mathf.Clamp(p.y, -0.2f, 1.2f);
                painter.RenderLive(board);
            }
        }

        void PointerUp() { stroking = false; }

        void Update()
        {
            if (!IsOpen) return;
#if ENABLE_INPUT_SYSTEM
            Gamepad g = Gamepad.current;
            if (g != null)
            {
                float dt = Time.unscaledDeltaTime;
                float asp = painter.BoardAspect(board);
                Vector2 st = g.leftStick.ReadValue();
                if (st.sqrMagnitude > 0.02f) cursor += new Vector2(st.x / asp, st.y) * 0.55f * dt * (g.leftStickButton.isPressed ? 2.5f : 1f);
                cursor.x = Mathf.Clamp01(cursor.x);
                cursor.y = Mathf.Clamp01(cursor.y);
                if (g.buttonEast.wasPressedThisFrame) { PointerDown(cursor); padDown = true; }
                else if (padDown && g.buttonEast.isPressed) PointerDrag(cursor);
                if (padDown && !g.buttonEast.isPressed) { padDown = false; PointerUp(); }
                if (g.dpad.right.wasPressedThisFrame) tool = (Tool)(((int)tool + 1) % 4);
                if (g.dpad.left.wasPressedThisFrame) tool = (Tool)(((int)tool + 3) % 4);
                if (g.dpad.up.wasPressedThisFrame) colorIndex = (colorIndex + CustomDesign.Colors.Length - 1) % CustomDesign.Colors.Length;
                if (g.dpad.down.wasPressedThisFrame) colorIndex = (colorIndex + 1) % CustomDesign.Colors.Length;
                if (g.buttonNorth.wasPressedThisFrame) sizeIndex = (sizeIndex + 1) % SizeNames.Length;
                if (g.buttonWest.wasPressedThisFrame) Undo();
                if (selected >= 0 && selected < Stickers.Count)
                {
                    float zr = g.rightTrigger.ReadValue() - g.leftTrigger.ReadValue();
                    if (Mathf.Abs(zr) > 0.1f) { Stickers[selected].size = Mathf.Clamp(Stickers[selected].size * (1f + zr * dt * 1.2f), 0.05f, 3f); painter.RenderLive(board); }
                    if (g.leftShoulder.isPressed) { Stickers[selected].rot += 90f * dt; painter.RenderLive(board); }
                    if (g.rightShoulder.isPressed) { Stickers[selected].rot -= 90f * dt; painter.RenderLive(board); }
                }
                if (g.startButton.wasPressedThisFrame) { Close(true); return; }
                if (g.selectButton.wasPressedThisFrame) { Close(false); return; }
                if (g.rightStickButton.wasPressedThisFrame) LoadBoard((CustomDesign.Board)(((int)board + 1) % 3));
            }
#endif
            FlushTex();
        }

        // =====================================================================
        // 画面
        // =====================================================================
        void EnsureStyles()
        {
            if (sText != null) return;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS Gothic", "Hiragino Sans", "Noto Sans CJK JP" }, 24);
            sTitle = new GUIStyle(GUI.skin.label) { font = font, fontSize = 38, fontStyle = FontStyle.Bold, richText = true };
            sTitle.normal.textColor = new Color(1f, 0.85f, 0.35f);
            sText = new GUIStyle(GUI.skin.label) { font = font, fontSize = 24, richText = true, wordWrap = true };
            sText.normal.textColor = Color.white;
            sSmall = new GUIStyle(sText) { fontSize = 19 };
            sSmall.normal.textColor = new Color(0.8f, 0.83f, 0.88f);
            sBtn = new GUIStyle(GUI.skin.button) { font = font, fontSize = 22, richText = true, wordWrap = false };
            sOn = new GUIStyle(sBtn);
            sOn.normal.textColor = sOn.hover.textColor = new Color(1f, 0.85f, 0.3f);
            sOn.fontStyle = FontStyle.Bold;
            panelTex = new Texture2D(1, 1);
            panelTex.SetPixel(0, 0, new Color(0.03f, 0.03f, 0.05f, 0.93f));
            panelTex.Apply();
            white = Texture2D.whiteTexture;
        }

        bool B(string label, bool on = false, float h = 44f)
        {
            return GUILayout.Button(label, on ? sOn : sBtn, GUILayout.Height(h));
        }

        void OnGUI()
        {
            if (!IsOpen) return;
            EnsureStyles();
            GUI.depth = -10;
            float scale = Mathf.Min(Screen.height / 1080f, Screen.width / 1760f);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            GUI.DrawTexture(new Rect(0f, 0f, w, h), panelTex);

            // ---- 見出しと板の切り替え ----
            GUI.Label(new Rect(36f, 16f, 600f, 56f), "絵柄エディタ", sTitle);
            GUILayout.BeginArea(new Rect(330f, 20f, w - 820f, 56f));
            GUILayout.BeginHorizontal();
            for (int i = 0; i < 3; i++)
                if (B(CustomDesign.BoardNames[i], (int)board == i, 50f) && (int)board != i) LoadBoard((CustomDesign.Board)i);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();

            // ---- キャンバス ----
            float areaW = w - 520f, areaH = h - 360f;
            float asp = painter.BoardAspect(board);
            float cw = areaW, ch = cw / asp;
            if (ch > areaH) { ch = areaH; cw = ch * asp; }
            canvasRect = new Rect(36f + (areaW - cw) * 0.5f, 96f + (areaH - ch) * 0.5f, cw, ch);
            GUI.color = new Color(1f, 0.82f, 0.3f);
            GUI.DrawTexture(new Rect(canvasRect.x - 4f, canvasRect.y - 4f, canvasRect.width + 8f, canvasRect.height + 8f), white);
            GUI.color = Color.white;
            RenderTexture rt = painter.BoardRT(board);
            if (rt != null) GUI.DrawTexture(canvasRect, rt, ScaleMode.StretchToFill, false);
            DrawSelection(asp);
            HandleCanvasMouse();
            if (GameInput.PadConnected)
            {
                Vector2 c = new Vector2(canvasRect.x + cursor.x * canvasRect.width, canvasRect.y + (1f - cursor.y) * canvasRect.height);
                float r = tool == Tool.Sticker ? 10f : Mathf.Max(6f, BrushR / ph * canvasRect.height);
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(c.x - r - 1f, c.y - 1.5f, r * 2f + 2f, 3f), white);
                GUI.DrawTexture(new Rect(c.x - 1.5f, c.y - r - 1f, 3f, r * 2f + 2f), white);
                GUI.color = CustomDesign.Colors[colorIndex];
                GUI.DrawTexture(new Rect(c.x - r, c.y - 1f, r * 2f, 2f), white);
                GUI.DrawTexture(new Rect(c.x - 1f, c.y - r, 2f, r * 2f), white);
                GUI.color = Color.white;
            }

            // ---- 下：選んだシールの操作と説明 ----
            GUILayout.BeginArea(new Rect(36f, h - 250f, w - 520f, 236f));
            DrawStickerControls();
            GUILayout.FlexibleSpace();
            GUILayout.Label(GameInput.PadConnected
                ? "パッド：左スティックでカーソル、A で描く／つかむ　十字←→ 道具　十字↑↓ 色　X 太さ　Y 取り消し　ZL/ZR 大きさ　L/R 回転　右スティック押し込み 板の切り替え　＋ 保存して戻る　− やめる"
                : "マウス：キャンバスの上でドラッグして描く。シールの道具では、クリックで選んでドラッグで動かし、ホイールで大きさを変える。", sSmall);
            GUILayout.EndArea();

            // ---- 右：道具 ----
            GUILayout.BeginArea(new Rect(w - 460f, 90f, 430f, h - 110f));
            panelScroll = GUILayout.BeginScrollView(panelScroll);
            DrawTools();
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void HandleCanvasMouse()
        {
            Event e = Event.current;
            if (e == null) return;
            Vector2 m = e.mousePosition;
            bool inside = canvasRect.Contains(m);
            Vector2 uv = new Vector2((m.x - canvasRect.x) / canvasRect.width, 1f - (m.y - canvasRect.y) / canvasRect.height);
            if (e.type == EventType.MouseDown && e.button == 0 && inside) { PointerDown(uv); e.Use(); }
            else if (e.type == EventType.MouseDrag && e.button == 0 && stroking) { PointerDrag(uv); e.Use(); }
            else if (e.type == EventType.MouseUp && e.button == 0 && stroking) { PointerUp(); e.Use(); }
            else if (e.type == EventType.ScrollWheel && inside && selected >= 0 && selected < Stickers.Count)
            {
                float k = e.delta.y > 0f ? 0.92f : 1.08f;
                Stickers[selected].size = Mathf.Clamp(Stickers[selected].size * k, 0.05f, 3f);
                painter.RenderLive(board);
                e.Use();
            }
        }

        void DrawSelection(float asp)
        {
            if (selected < 0 || selected >= Stickers.Count || Event.current.type != EventType.Repaint) return;
            CustomDesign.Sticker s = Stickers[selected];
            Vector2 hs = HalfSize(s);
            Vector2 c = new Vector2((s.x - 0.5f) * asp, s.y - 0.5f);
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            for (int k = 0; k < 4; k++)
            {
                Vector2 corner = new Vector2((k & 1) == 0 ? -hs.x : hs.x, (k & 2) == 0 ? -hs.y : hs.y);
                Vector2 p = c + (Vector2)(Quaternion.Euler(0f, 0f, s.rot) * corner);
                float sx = canvasRect.x + (p.x / asp + 0.5f) * canvasRect.width;
                float sy = canvasRect.y + (0.5f - p.y) * canvasRect.height;
                minX = Mathf.Min(minX, sx); maxX = Mathf.Max(maxX, sx);
                minY = Mathf.Min(minY, sy); maxY = Mathf.Max(maxY, sy);
            }
            GUI.color = new Color(0.3f, 1f, 0.6f, 0.95f);
            const float t = 3f;
            GUI.DrawTexture(new Rect(minX, minY, maxX - minX, t), white);
            GUI.DrawTexture(new Rect(minX, maxY - t, maxX - minX, t), white);
            GUI.DrawTexture(new Rect(minX, minY, t, maxY - minY), white);
            GUI.DrawTexture(new Rect(maxX - t, minY, t, maxY - minY), white);
            GUI.color = Color.white;
        }

        void DrawStickerControls()
        {
            if (selected < 0 || selected >= Stickers.Count)
            {
                GUILayout.Label("シールを選ぶと、ここで大きさ・向き・重なりを変えられる。", sSmall);
                return;
            }
            CustomDesign.Sticker s = Stickers[selected];
            string name = s.kind == "text" ? "文字「" + s.src + "」" : (s.kind == "stamp" ? "スタンプ" : "画像「" + s.src + "」");
            GUILayout.Label("選んでいるシール：" + name, sText);
            GUILayout.BeginHorizontal();
            if (B("大きく")) ChangeSelected(x => x.size = Mathf.Min(3f, x.size * 1.15f));
            if (B("小さく")) ChangeSelected(x => x.size = Mathf.Max(0.05f, x.size / 1.15f));
            if (B("左に回す")) ChangeSelected(x => x.rot += 15f);
            if (B("右に回す")) ChangeSelected(x => x.rot -= 15f);
            if (B("左右反転")) ChangeSelected(x => x.flip = !x.flip);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (s.kind == "text" && B("今の色にする")) ChangeSelected(x => x.color = colorIndex);
            if (B("手前へ") && selected < Stickers.Count - 1)
            {
                PushUndo();
                CustomDesign.Sticker t = Stickers[selected];
                Stickers.RemoveAt(selected);
                Stickers.Insert(selected + 1, t);
                selected++;
                painter.RenderLive(board);
            }
            if (B("奥へ") && selected > 0)
            {
                PushUndo();
                CustomDesign.Sticker t = Stickers[selected];
                Stickers.RemoveAt(selected);
                Stickers.Insert(selected - 1, t);
                selected--;
                painter.RenderLive(board);
            }
            if (B("複製"))
            {
                CustomDesign.Sticker c = s.Clone();
                c.x = Mathf.Clamp01(c.x + 0.05f);
                c.y = Mathf.Clamp01(c.y - 0.05f);
                AddSticker(c);
            }
            if (B("左右にもう1枚（対称）"))
            {
                CustomDesign.Sticker c = s.Clone();
                c.x = 1f - c.x;
                c.flip = !c.flip;
                c.rot = -c.rot;
                AddSticker(c);
            }
            if (B("<color=#ff8877>削除</color>"))
            {
                PushUndo();
                Stickers.RemoveAt(selected);
                selected = -1;
                painter.RenderLive(board);
            }
            GUILayout.EndHorizontal();
        }

        void DrawTools()
        {
            GUILayout.Label("道具", sText);
            int t = GUILayout.SelectionGrid((int)tool, ToolNames, 2, sBtn, GUILayout.Height(96f));
            if (t != (int)tool) tool = (Tool)t;
            GUILayout.Label("太さ", sText);
            sizeIndex = GUILayout.Toolbar(sizeIndex, SizeNames, sBtn, GUILayout.Height(44f));
            GUILayout.Label("色：<color=#ffd24a>" + CustomDesign.ColorNames[colorIndex] + "</color>", sText);
            for (int row = 0; row < 4; row++)
            {
                GUILayout.BeginHorizontal();
                for (int c = 0; c < 4; c++)
                {
                    int i = row * 4 + c;
                    Rect r = GUILayoutUtility.GetRect(96f, 40f, GUILayout.Width(96f), GUILayout.Height(40f));
                    if (i == colorIndex) { GUI.color = new Color(1f, 0.85f, 0.3f); GUI.DrawTexture(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), white); }
                    GUI.color = CustomDesign.Colors[i];
                    GUI.DrawTexture(r, white);
                    GUI.color = Color.white;
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none)) colorIndex = i;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(6f);
            if (B("左右対称に描く：" + (mirror ? "<color=#66ff99>ON</color>" : "OFF"), mirror)) mirror = !mirror;
            GUILayout.BeginHorizontal();
            if (B("取り消し")) Undo();
            if (B("手描きを全部消す")) ClearPaint();
            GUILayout.EndHorizontal();

            GUILayout.Space(10f);
            GUILayout.Label("シールを貼る", sText);
            GUILayout.BeginHorizontal();
            if (B("画像", sub == Sub.Images)) { sub = sub == Sub.Images ? Sub.None : Sub.Images; images = CustomDesign.ListImages(); }
            if (B("スタンプ", sub == Sub.Stamps)) sub = sub == Sub.Stamps ? Sub.None : Sub.Stamps;
            if (B("文字", sub == Sub.Text)) sub = sub == Sub.Text ? Sub.None : Sub.Text;
            GUILayout.EndHorizontal();
            if (sub == Sub.Images) DrawImages();
            else if (sub == Sub.Stamps) DrawStamps();
            else if (sub == Sub.Text) DrawTextInput();

            GUILayout.Space(14f);
            if (B("<b>保存して戻る</b>", false, 58f)) { Close(true); GUIUtility.ExitGUI(); }
            if (B("やめる（今回の変更を捨てる）", false, 46f)) { Close(false); GUIUtility.ExitGUI(); }
        }

        void DrawImages()
        {
            GUILayout.Label("「" + CustomDesign.ImageFolder + "」に png・jpg を入れると、ここに出る。", sSmall);
            GUILayout.BeginHorizontal();
            if (B("フォルダを開く")) Application.OpenURL("file:///" + CustomDesign.ImageFolder.Replace('\\', '/'));
            if (B("一覧を更新")) images = CustomDesign.ListImages();
            GUILayout.EndHorizontal();
            if (images.Count == 0) { GUILayout.Label("<color=#ffb347>まだ画像がない</color>", sSmall); return; }
            imageScroll = GUILayout.BeginScrollView(imageScroll, GUILayout.Height(220f));
            foreach (string f in images)
                if (B(f, false, 40f))
                    AddSticker(new CustomDesign.Sticker { kind = "image", src = f, x = 0.5f, y = 0.5f, size = 0.8f });
            GUILayout.EndScrollView();
        }

        void DrawStamps()
        {
            for (int row = 0; row < Mathf.CeilToInt(CustomDesign.StampNames.Length / 3f); row++)
            {
                GUILayout.BeginHorizontal();
                for (int c = 0; c < 3; c++)
                {
                    int i = row * 3 + c;
                    if (i >= CustomDesign.StampNames.Length) break;
                    Texture2D tex = Resources.Load<Texture2D>("Stamps/" + CustomDesign.StampNames[i]);
                    GUIContent gc = new GUIContent(CustomDesign.StampLabels[i], tex);
                    GUIStyle st = new GUIStyle(sBtn) { imagePosition = ImagePosition.ImageAbove, fontSize = 18 };
                    if (GUILayout.Button(gc, st, GUILayout.Width(132f), GUILayout.Height(108f)))
                    {
                        bool frame = CustomDesign.StampNames[i] == "fuchi";
                        AddSticker(new CustomDesign.Sticker { kind = "stamp", src = CustomDesign.StampNames[i], x = 0.5f, y = 0.5f, size = frame ? 1f : 0.6f });
                    }
                }
                GUILayout.EndHorizontal();
            }
        }

        void DrawTextInput()
        {
            GUILayout.Label("入れる文字（12文字まで）。色は上で選んだ色。", sSmall);
            GUIStyle f = new GUIStyle(GUI.skin.textField) { font = font, fontSize = 28 };
            newText = GUILayout.TextField(newText ?? "", 12, f, GUILayout.Height(52f));
            GUILayout.BeginHorizontal();
            if (B("横書きで貼る") && !string.IsNullOrEmpty(newText))
                AddSticker(new CustomDesign.Sticker { kind = "text", src = newText, x = 0.5f, y = 0.5f, size = 0.4f, color = colorIndex });
            if (B("縦書きで貼る") && !string.IsNullOrEmpty(newText))
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                for (int i = 0; i < newText.Length; i++) { if (i > 0) sb.Append('\n'); sb.Append(newText[i]); }
                AddSticker(new CustomDesign.Sticker { kind = "text", src = sb.ToString(), x = 0.5f, y = 0.5f, size = 0.22f, color = colorIndex });
            }
            GUILayout.EndHorizontal();
        }
    }
}
