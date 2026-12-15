using System.Collections.Generic;
using System.IO;
using DekotoraLegend;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 関東の地図の画像（都県を塗り、境目を線で描いた絵）から、都県ごとの形を写し取って、エリアのアセット（AreaData）の
/// outline（形）と labelPosition（名前の位置）に書き込む。画像そのものはゲームでは使わない（形だけ）。
/// 手順：
///   1. 塗りの色の画素を、都県ごとの「種」の点から塗りつぶして、都県の領域を決める。
///   2. 境目の線の画素を、いちばん近い都県に分ける（となり合う形の間にすき間ができないように）。
///   3. 領域のふちをたどって多角形にし、点を間引く（ダグラス・ポイカー法）。湖などの穴は省く。
///   4. 名前の位置は、領域の中でふちからいちばん遠い点。
/// 座標は画像の画素（左上が 0、下向きが +）。今の地図（AreaMapView）は全エリアの形が入る大きさに縮めて描くので、そのまま使える。
/// </summary>
public static class AreaMapTracer
{
    const string ImagePath = "Assets/DekotoraLegend/Resources/UI/kanto.png";
    const string AreaFolder = "Assets/DekotoraLegend/Data/Resources/Areas";

    // 都県の中の点（画像の画素。左上が 0）
    static readonly Dictionary<string, Vector2Int> Seeds = new Dictionary<string, Vector2Int>
    {
        { "gunma", new Vector2Int(150, 200) },
        { "tochigi", new Vector2Int(330, 130) },
        { "ibaraki", new Vector2Int(450, 230) },
        { "saitama", new Vector2Int(240, 290) },
        { "tokyo", new Vector2Int(250, 380) },
        { "kanagawa", new Vector2Int(220, 450) },
        { "chiba", new Vector2Int(420, 430) },
    };

    // 点を間引く強さ（画素）。大きいほど点が少なく、形が大まかになる
    const float Simplify = 1.4f;
    // 境目の線を、どれだけの太さまで都県に分けるか（画素）
    const int BorderReach = 8;

    [DekoTool(DekoToolKind.Data, "地図", "地図の形を画像から写す", 40, "kanto.png から都県の形と名前の位置を写し、エリアに書き込む")]
    public static void TraceFromMenu()
    {
        if (!File.Exists(ImagePath))
        {
            EditorUtility.DisplayDialog("地図の形を画像から写す", "画像がありません：\n" + ImagePath, "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("地図の形を画像から写す",
            ImagePath + " から、関東の7都県の形と名前の位置を写し取り、エリアのアセットに書き込みます。\n今の形（outline・labelPosition）は上書きされます。",
            "写す", "やめる")) return;
        Trace();
    }

    public static void Trace()
    {
        Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!tex.LoadImage(File.ReadAllBytes(ImagePath)))
        {
            Debug.LogError("[AreaMapTracer] 画像を読めませんでした: " + ImagePath);
            return;
        }
        int w = tex.width, h = tex.height;
        Color32[] raw = tex.GetPixels32();
        Object.DestroyImmediate(tex);

        // 画素の種類：0 = 外（透明）、1 = 塗り、2 = 境目の線
        byte[] kind = new byte[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color32 c = raw[(h - 1 - y) * w + x];   // 画像の下の行から入っているので、上下を返す
                byte k = 0;
                if (c.a > 40) k = c.a > 200 && c.g > 175 && c.r > 120 ? (byte)1 : (byte)2;
                kind[y * w + x] = k;
            }

        // 1. 種から塗りの画素を塗りつぶす
        List<string> ids = new List<string>(Seeds.Keys);
        int[] label = new int[w * h];   // 0 = どこでもない、1〜 = ids の番号 + 1
        Queue<int> q = new Queue<int>();
        for (int i = 0; i < ids.Count; i++)
        {
            Vector2Int s = Seeds[ids[i]];
            int start = s.y * w + s.x;
            if (kind[start] != 1)
            {
                Debug.LogError("[AreaMapTracer] " + ids[i] + " の種 " + s + " が塗りの色の上にありません。");
                return;
            }
            if (label[start] != 0)
            {
                Debug.LogError("[AreaMapTracer] " + ids[i] + " の種が、" + ids[label[start] - 1] + " と同じ領域にあります。");
                return;
            }
            label[start] = i + 1;
            q.Enqueue(start);
            while (q.Count > 0)
            {
                int p = q.Dequeue();
                int px = p % w, py = p / w;
                for (int d = 0; d < 4; d++)
                {
                    int nx = px + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = py + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int n = ny * w + nx;
                    if (kind[n] != 1 || label[n] != 0) continue;
                    label[n] = i + 1;
                    q.Enqueue(n);
                }
            }
        }

        // 2. 境目の線を、いちばん近い都県に分ける（全部の都県から同時に広げる）
        int[] dist = new int[w * h];
        for (int p = 0; p < label.Length; p++)
            if (label[p] != 0) q.Enqueue(p);
        while (q.Count > 0)
        {
            int p = q.Dequeue();
            if (dist[p] >= BorderReach) continue;
            int px = p % w, py = p / w;
            for (int d = 0; d < 4; d++)
            {
                int nx = px + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = py + (d == 2 ? 1 : d == 3 ? -1 : 0);
                if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                int n = ny * w + nx;
                if (kind[n] != 2 || label[n] != 0) continue;
                label[n] = label[p];
                dist[n] = dist[p] + 1;
                q.Enqueue(n);
            }
        }

        // 3・4. 都県ごとに、ふちをたどって多角形にし、名前の位置を決める
        Dictionary<string, AreaData> areas = new Dictionary<string, AreaData>();
        foreach (string guid in AssetDatabase.FindAssets("t:AreaData", new[] { AreaFolder }))
        {
            AreaData a = AssetDatabase.LoadAssetAtPath<AreaData>(AssetDatabase.GUIDToAssetPath(guid));
            if (a != null) areas[a.Id] = a;
        }
        int written = 0;
        for (int i = 0; i < ids.Count; i++)
        {
            AreaData a;
            if (!areas.TryGetValue(ids[i], out a))
            {
                Debug.LogWarning("[AreaMapTracer] エリアのアセット " + ids[i] + " がありません（" + AreaFolder + "）。");
                continue;
            }
            bool[] mask = new bool[w * h];
            int count = 0;
            for (int p = 0; p < mask.Length; p++)
                if (label[p] == i + 1) { mask[p] = true; count++; }
            List<Vector2> ring = TraceOuter(mask, w, h);
            if (ring == null || ring.Count < 3)
            {
                Debug.LogWarning("[AreaMapTracer] " + ids[i] + " のふちをたどれませんでした。");
                continue;
            }
            List<Vector2> simple = SimplifyClosed(ring, Simplify);
            Undo.RecordObject(a, "地図の形を画像から写す");
            a.outline = simple.ToArray();
            a.labelPosition = DeepestPoint(mask, w, h);
            EditorUtility.SetDirty(a);
            written++;
            Debug.Log("[AreaMapTracer] " + a.displayName + "：画素 " + count + "、ふち " + ring.Count + " 点 → " + simple.Count + " 点、名前の位置 " + a.labelPosition);
        }
        AssetDatabase.SaveAssets();
        AreaCatalog.Reload();
        Debug.Log("[AreaMapTracer] " + written + " 都県の形を " + ImagePath + " から写しました。");
    }

    /// <summary>
    /// 領域（いちばん大きいかたまり）の外側のふちを、画素の角の点でたどる（穴は無視）。
    /// 画素の角をつなぐ線なので、となりの都県の形とぴったり接する。
    /// </summary>
    static List<Vector2> TraceOuter(bool[] mask, int w, int h)
    {
        // いちばん大きいかたまりだけ残す（小さい飛び地・ちりは捨てる）
        int[] comp = new int[w * h];
        int best = 0, bestSize = 0, next = 0;
        Queue<int> q = new Queue<int>();
        for (int p = 0; p < mask.Length; p++)
        {
            if (!mask[p] || comp[p] != 0) continue;
            next++;
            int size = 0;
            comp[p] = next;
            q.Enqueue(p);
            while (q.Count > 0)
            {
                int c = q.Dequeue();
                size++;
                int cx = c % w, cy = c / w;
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = cy + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    int n = ny * w + nx;
                    if (!mask[n] || comp[n] != 0) continue;
                    comp[n] = next;
                    q.Enqueue(n);
                }
            }
            if (size > bestSize) { bestSize = size; best = next; }
        }
        if (best == 0) return null;
        System.Func<int, int, bool> In = (x, y) => x >= 0 && y >= 0 && x < w && y < h && comp[y * w + x] == best;

        // 始まり：いちばん上の行の、いちばん左の画素の左上の角。右向きに、領域を右手に見ながら進む
        int sx = -1, sy = -1;
        for (int y = 0; y < h && sx < 0; y++)
            for (int x = 0; x < w; x++)
                if (In(x, y)) { sx = x; sy = y; break; }
        // 角の点 (x, y) は、画素 (x-1, y-1) (x, y-1) (x-1, y) (x, y) の真ん中
        List<Vector2> pts = new List<Vector2>();
        int vx = sx, vy = sy, dir = 0;   // 0 右・1 下・2 左・3 上（画像の座標。下が +）
        int[] dx = { 1, 0, -1, 0 }, dy = { 0, 1, 0, -1 };
        int guard = w * h * 4;
        do
        {
            pts.Add(new Vector2(vx, vy));
            // 進む向きの、左手と右手の画素
            int lx, ly, rx, ry;
            AheadPixels(vx, vy, dir, out lx, out ly, out rx, out ry);
            bool left = In(lx, ly), right = In(rx, ry);
            if (left) dir = (dir + 3) % 4;          // 左に曲がる（外側の角）
            else if (!right) dir = (dir + 1) % 4;   // 右に曲がる
            else { vx += dx[dir]; vy += dy[dir]; continue; }
            // 曲がったら、新しい向きにまず 1 歩
            vx += dx[dir];
            vy += dy[dir];
        } while ((vx != sx || vy != sy) && --guard > 0);
        if (guard <= 0) return null;

        // 一直線上の点を落とす
        List<Vector2> outPts = new List<Vector2>();
        for (int i = 0; i < pts.Count; i++)
        {
            Vector2 a = pts[(i + pts.Count - 1) % pts.Count], b = pts[i], c = pts[(i + 1) % pts.Count];
            if (Mathf.Abs((b.x - a.x) * (c.y - b.y) - (b.y - a.y) * (c.x - b.x)) > 0.001f) outPts.Add(b);
        }
        return outPts;
    }

    /// <summary>角の点 (vx, vy) から dir に進むとき、進む先の左手と右手の画素（領域を右手に見る）。</summary>
    static void AheadPixels(int vx, int vy, int dir, out int lx, out int ly, out int rx, out int ry)
    {
        switch (dir)
        {
            case 0: lx = vx; ly = vy - 1; rx = vx; ry = vy; break;               // 右へ：上が左手、下が右手
            case 1: lx = vx; ly = vy; rx = vx - 1; ry = vy; break;               // 下へ：右が左手、左が右手
            case 2: lx = vx - 1; ly = vy; rx = vx - 1; ry = vy - 1; break;       // 左へ：下が左手、上が右手
            default: lx = vx - 1; ly = vy - 1; rx = vx; ry = vy - 1; break;      // 上へ：左が左手、右が右手
        }
    }

    /// <summary>閉じた多角形の点を間引く（いちばん離れた 2 点で 2 つに分け、それぞれダグラス・ポイカー法）。</summary>
    static List<Vector2> SimplifyClosed(List<Vector2> pts, float eps)
    {
        int n = pts.Count;
        int far = 0;
        float farD = -1f;
        for (int i = 1; i < n; i++)
        {
            float d = (pts[i] - pts[0]).sqrMagnitude;
            if (d > farD) { farD = d; far = i; }
        }
        bool[] keep = new bool[n];
        keep[0] = keep[far] = true;
        Dp(pts, 0, far, eps, keep);
        List<Vector2> second = new List<Vector2>();
        for (int i = far; i < n; i++) second.Add(pts[i]);
        second.Add(pts[0]);
        bool[] keep2 = new bool[second.Count];
        keep2[0] = keep2[second.Count - 1] = true;
        Dp(second, 0, second.Count - 1, eps, keep2);
        List<Vector2> result = new List<Vector2>();
        for (int i = 0; i < far; i++) if (keep[i]) result.Add(pts[i]);
        for (int i = 0; i < second.Count - 1; i++) if (keep2[i]) result.Add(second[i]);
        return result;
    }

    static void Dp(List<Vector2> pts, int a, int b, float eps, bool[] keep)
    {
        if (b <= a + 1) return;
        Vector2 pa = pts[a], pb = pts[b];
        float best = -1f;
        int idx = -1;
        for (int i = a + 1; i < b; i++)
        {
            float d = DistToSegment(pts[i], pa, pb);
            if (d > best) { best = d; idx = i; }
        }
        if (best <= eps) return;
        keep[idx] = true;
        Dp(pts, a, idx, eps, keep);
        Dp(pts, idx, b, eps, keep);
    }

    static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float len = ab.sqrMagnitude;
        float t = len > 0f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len) : 0f;
        return Vector2.Distance(p, a + ab * t);
    }

    /// <summary>領域の中で、ふち（領域の外）からいちばん遠い画素の真ん中（名前を置く場所）。</summary>
    static Vector2 DeepestPoint(bool[] mask, int w, int h)
    {
        int[] d = new int[w * h];
        Queue<int> q = new Queue<int>();
        for (int p = 0; p < mask.Length; p++)
        {
            if (!mask[p]) continue;
            int x = p % w, y = p / w;
            bool edge = x == 0 || y == 0 || x == w - 1 || y == h - 1
                || !mask[p - 1] || !mask[p + 1] || !mask[p - w] || !mask[p + w];
            if (edge) { d[p] = 1; q.Enqueue(p); }
        }
        int best = -1, bestD = 0;
        while (q.Count > 0)
        {
            int p = q.Dequeue();
            if (d[p] > bestD) { bestD = d[p]; best = p; }
            int x = p % w, y = p / w;
            for (int k = 0; k < 4; k++)
            {
                int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                int n = ny * w + nx;
                if (!mask[n] || d[n] != 0) continue;
                d[n] = d[p] + 1;
                q.Enqueue(n);
            }
        }
        return best < 0 ? Vector2.zero : new Vector2(best % w + 0.5f, best / w + 0.5f);
    }
}
