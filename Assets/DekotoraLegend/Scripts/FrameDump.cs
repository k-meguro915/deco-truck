using System.IO;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 調査用：プロジェクト直下の RoadData/frames_request.txt があると、続けて 30 フレームを画像に保存する。
    /// （チラつきや揺れを 1 コマずつ確かめるため。ふだんは何もしない）
    /// RoadData/times_request.txt があると、時間を止めて、朝・昼・夕方・夜を同じ場所で、晴れと雨の 1 枚ずつ RoadData/frames/t_0朝_晴れ.png などに保存する
    /// （環境光を時間帯どうしで比べるため。撮り終えたら元の時間帯に戻して、時間を動かす）。
    /// </summary>
    public class FrameDump : MonoBehaviour
    {
        string dir, req;
        int left = -1, n;
        float check;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!Application.isEditor) return;
            GameObject go = new GameObject("FrameDump");
            DontDestroyOnLoad(go);
            go.AddComponent<FrameDump>();
        }

        void Start()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "RoadData"));
            dir = Path.Combine(root, "frames");
            req = Path.Combine(root, "frames_request.txt");
        }

        void Update()
        {
            if (left > 0)
            {
                NaviMap nm = FindFirstObjectByType<NaviMap>();
                File.AppendAllText(Path.Combine(dir, "log.txt"), n + " t " + Time.time.ToString("F3") + " " + (nm != null ? nm.DebugState : "none") + " navis " + FindObjectsByType<NaviMap>(FindObjectsSortMode.None).Length + "\n");
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, "f_" + (n++).ToString("000") + ".png"));
                left--;
                return;
            }
            check -= Time.unscaledDeltaTime;
            if (check > 0f) return;
            check = 1f;
            string preq = Path.Combine(Path.GetDirectoryName(req), "probe_request.txt");
            if (File.Exists(preq))
            {
                File.Delete(preq);
                // 画面の上の方（フロントガラスの上部）を通る線に重なる、トラックの部品を書き出す
                Camera c = Camera.main;
                TruckController tc = FindFirstObjectByType<TruckController>();
                var sb = new System.Text.StringBuilder();
                if (c != null && tc != null)
                {
                    Transform t = tc.transform;
                    foreach (float sy in new[] { 0.7f, 0.8f, 0.9f })
                    {
                        Ray ray = c.ViewportPointToRay(new Vector3(0.5f, sy, 0f));
                        sb.AppendLine("ray " + sy);
                        foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                        {
                            float dist;
                            if (!r.enabled || !r.gameObject.activeInHierarchy || !r.bounds.IntersectRay(ray, out dist)) continue;
                            MeshFilter mf = r.GetComponent<MeshFilter>();
                            string path = r.name; for (Transform q = r.transform.parent; q != null && q != t; q = q.parent) path = q.name + "/" + path;
                            Vector3 lo = t.InverseTransformPoint(r.bounds.min), hi = t.InverseTransformPoint(r.bounds.max);
                            sb.AppendLine(string.Format("  {0} d={1:F2} mesh={2} readable={3} shadow={4} lo={5} hi={6}", path, dist, mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "-", mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable, r.shadowCastingMode, lo.ToString("F2"), hi.ToString("F2")));
                        }
                    }
                    sb.AppendLine("cam local " + t.InverseTransformPoint(c.transform.position).ToString("F2"));
                    // 画面の右下・左下（地面）に重なる、街の物（トラック以外）
                    foreach (Vector2 vp in new[] { new Vector2(0.25f, 0.45f), new Vector2(0.3f, 0.35f), new Vector2(0.85f, 0.35f) })
                    {
                        Ray ray = c.ViewportPointToRay(new Vector3(vp.x, vp.y, 0f));
                        sb.AppendLine("ground ray " + vp);
                        var hits = new System.Collections.Generic.List<string>();
                        foreach (MeshFilter mf in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                        {
                            Renderer r = mf.GetComponent<Renderer>();
                            float dist;
                            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r.transform.IsChildOf(t) || !r.bounds.IntersectRay(ray, out dist)) continue;
                            Mesh m = mf.sharedMesh; if (m == null || !m.isReadable) continue;
                            Vector3 o = mf.transform.InverseTransformPoint(ray.origin), d = mf.transform.InverseTransformDirection(ray.direction);
                            Vector3[] vs = m.vertices; int[] tr = m.triangles; float best = float.MaxValue;
                            for (int k = 0; k < tr.Length; k += 3)
                            {
                                Vector3 a = vs[tr[k]], e1 = vs[tr[k + 1]] - a, e2 = vs[tr[k + 2]] - a, pv = Vector3.Cross(d, e2);
                                float det = Vector3.Dot(e1, pv); if (Mathf.Abs(det) < 1e-9f) continue;
                                float inv = 1f / det; Vector3 tv = o - a; float u = Vector3.Dot(tv, pv) * inv; if (u < 0f || u > 1f) continue;
                                Vector3 qv = Vector3.Cross(tv, e1); float w = Vector3.Dot(d, qv) * inv; if (w < 0f || u + w > 1f) continue;
                                float tt = Vector3.Dot(e2, qv) * inv; if (tt > 0f && tt < best) best = tt;
                            }
                            if (best == float.MaxValue) continue;
                            Vector3 hp = mf.transform.TransformPoint(o + d * best);
                            float wd = Vector3.Distance(ray.origin, hp);
                            string path = r.name; for (Transform q = r.transform.parent; q != null && q.parent != null; q = q.parent) path = q.name + "/" + path;
                            Material sm = r.sharedMaterial; Texture mt = sm != null ? sm.mainTexture : null;
                            hits.Add(string.Format("  {0,8:F1} {1} hp={2} mat={3} tex={4}", wd, path, hp.ToString("F0"), sm != null ? sm.name + "#" + sm.GetInstanceID() : "-", mt != null ? mt.width + "x" + mt.height : "-"));
                        }
                        if (ray.direction.y < -0.01f)
                        {
                            Vector3 gp = ray.origin + ray.direction * ((2f - ray.origin.y) / ray.direction.y);
                            sb.AppendLine("  plane y2 at " + gp.ToString("F0") + " truck " + t.position.ToString("F0"));
                            foreach (MeshFilter mf in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                            {
                                if (mf.name != "Terrain" || mf.sharedMesh == null) continue;
                                Bounds b = mf.GetComponent<Renderer>().bounds;
                                Vector3[] vs = mf.sharedMesh.vertices; float bd = float.MaxValue; Vector3 bv = Vector3.zero;
                                foreach (Vector3 lv in vs) { Vector3 wv = mf.transform.TransformPoint(lv); float dd = (new Vector2(wv.x - gp.x, wv.z - gp.z)).magnitude; if (dd < bd) { bd = dd; bv = wv; } }
                                if (bd < 150f) sb.AppendLine("   terrain " + mf.transform.parent.name + " nearestV " + bv.ToString("F0") + " d=" + bd.ToString("F0") + " bounds " + b.min.ToString("F0") + "-" + b.max.ToString("F0") + " nv=" + vs.Length);
                            }
                        }
                        hits.Sort();
                        foreach (string h in hits) sb.AppendLine(h);
                    }
                }
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "probe.txt"), sb.ToString());
            }
            string treq = Path.Combine(Path.GetDirectoryName(req), "times_request.txt");
            if (File.Exists(treq) && !shootingTimes)
            {
                File.Delete(treq);
                StartCoroutine(ShootTimes());
                return;
            }
            if (!File.Exists(req)) return;
            File.Delete(req);
            Directory.CreateDirectory(dir);
            foreach (string f in Directory.GetFiles(dir)) File.Delete(f);
            left = 30; n = 0;
        }

        bool shootingTimes;

        System.Collections.IEnumerator ShootTimes()
        {
            SceneEnvironment env = SceneEnvironment.Active;
            if (env == null) { Debug.LogWarning("[FrameDump] 環境（SceneEnvironment）が無いので、時間帯ごとには撮れない"); yield break; }
            shootingTimes = true;
            Directory.CreateDirectory(dir);
            foreach (string f in Directory.GetFiles(dir, "t_*.png")) File.Delete(f);
            TimeOfDay.Mode keep = TimeOfDay.Current;
            RainFX rain = FindAnyObjectByType<RainFX>();
            WeatherLook keepLook = env.Weather;
            WeatherKind keepKind = rain != null ? rain.Kind : WeatherKind.Clear;
            float scale = Time.timeScale;
            Time.timeScale = 0f;
            WeatherKind[] kinds = { WeatherKind.Clear, WeatherKind.Rain };
            foreach (WeatherKind wk in kinds)
            {
                if (rain != null) rain.SetWeather(wk); else env.SetWeather(wk);
                for (int i = 0; i < TimeOfDay.Names.Length; i++)
                {
                    TimeOfDay.Current = (TimeOfDay.Mode)i;
                    env.Apply(TimeOfDay.Preset);
                    yield return new WaitForSecondsRealtime(1.2f);   // ギザギザ消し（TAA）が落ち着くまで待つ
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, "t_" + i + TimeOfDay.Names[i] + "_" + Weather.NameOf(wk) + ".png"));
                    yield return new WaitForSecondsRealtime(0.3f);
                }
            }
            if (rain != null) rain.SetWeather(keepKind); else env.Weather = keepLook;
            TimeOfDay.Current = keep;
            env.Apply(TimeOfDay.Preset);
            Time.timeScale = scale;
            shootingTimes = false;
            Debug.Log("[FrameDump] 時間帯ごとの画面を撮った（" + dir + "）");
        }
    }
}
