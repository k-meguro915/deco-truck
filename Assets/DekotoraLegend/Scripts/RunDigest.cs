using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 走行ダイジェストとショーケース（企画資料 14・15 枚目。ネットでの共有はまだ無し）。
    ///
    /// 走っている間、トラックの位置と向きを 0.1 秒ごとに記録し、見せ場（追い抜き・譲ってもらった合流・
    /// サンキューハザード・JCT など）に印を付ける。納品の後に 3 カットで再生する：
    ///   カット1 車内（電飾と夜道）／カット2 追い抜き・合流（追従カメラ）／カット3 JCT（上から）
    /// 再生のあいだ一般車とライバルは隠し、トラックは記録どおりに動かす（物理は止めたまま）。
    ///
    /// ショーケース：止めたトラックの周りをカメラがゆっくり回り、前・後ろ・左・右を選べる。
    /// 撮影（写真フォルダに保存）、走行で残った傷（ぶつけた・擦った）の一覧。
    /// </summary>
    public class RunDigest : MonoBehaviour
    {
        public TruckController truck;
        public ChaseCamera chase;
        public System.Func<List<TrafficCar>> Traffic;
        public System.Func<GameObject> Rival;

        struct Sample { public float t; public Vector3 p; public Quaternion r; public float v; }
        struct Moment { public float t; public string kind, label; }

        readonly List<Sample> samples = new List<Sample>();
        readonly List<Moment> moments = new List<Moment>();
        readonly List<string> scars = new List<string>();
        bool recording;
        float t0, nextSample;

        enum Mode { None, Playing, Showcase }
        Mode mode = Mode.None;
        public bool Busy { get { return mode != Mode.None; } }
        public bool CanPlay { get { return samples.Count > 40; } }
        public IList<string> Scars { get { return scars; } }

        // 再生
        struct Cut { public float from, to; public int cam; public string title; }
        readonly List<Cut> cuts = new List<Cut>();
        int cutIndex;
        float playT;
        Vector3 parkPos;
        Quaternion parkRot;
        readonly List<GameObject> hidden = new List<GameObject>();
        CameraMode prevMode;
        bool chaseWasEnabled;

        // ショーケース
        float scYaw, scTargetYaw, scPitch = 12f, scDist = 15f;
        Vector3 scCenter;
        bool scAuto = true;
        string scMessage = "";
        float scMessageUntil;
        GameObject ring;

        // ---- 記録 ----
        public void BeginRun()
        {
            samples.Clear();
            moments.Clear();
            scars.Clear();
            recording = true;
            t0 = Time.time;
            nextSample = 0f;
        }

        public void EndRun() { recording = false; }

        /// <summary>見せ場の印（kind：追い抜き・合流・サンキュー・JCT）。</summary>
        public void Mark(string kind, string label)
        {
            if (!recording) return;
            moments.Add(new Moment { t = Time.time - t0, kind = kind, label = label });
        }

        /// <summary>トラックの出来事（TruckController.Incident）。ぶつけた・擦った傷を覚えておく。</summary>
        public void OnIncident(string message)
        {
            if (!recording || string.IsNullOrEmpty(message)) return;
            if (message.Contains("損傷") || message.Contains("擦った") || message.Contains("接触"))
                if (scars.Count < 20) scars.Add(message);
        }

        void OnEnable() { MenuBackAssist.Override += BackOverride; }
        void OnDisable() { MenuBackAssist.Override -= BackOverride; }

        /// <summary>振り返りの再生中・ショーケース中の B は、戻るボタンを選ぶのではなく、再生を止める。</summary>
        bool BackOverride(GameObject sel)
        {
            if (mode == Mode.Playing) { StopPlay(); return true; }
            if (mode == Mode.Showcase) { StopShowcase(); return true; }
            return false;
        }

        void LateUpdate()
        {
            if (recording && truck != null && Time.time - t0 >= nextSample)
            {
                nextSample = Time.time - t0 + 0.1f;
                Transform t = truck.transform;
                samples.Add(new Sample { t = Time.time - t0, p = t.position, r = t.rotation, v = truck.ForwardSpeed });
            }
            if (mode == Mode.Playing) UpdatePlay();
            else if (mode == Mode.Showcase) UpdateShowcase();
        }

        // ---- 再生 ----
        public void Play()
        {
            if (!CanPlay || Busy) return;
            BuildCuts();
            if (cuts.Count == 0) return;
            BeginOverride();
            HideOthers(true);
            mode = Mode.Playing;
            cutIndex = 0;
            StartCut();
        }

        void BuildCuts()
        {
            cuts.Clear();
            float end = samples[samples.Count - 1].t;
            // カット1：車内。速く走っている所
            float fast = FastestTime(0.15f, 0.85f);
            cuts.Add(new Cut { from = Mathf.Max(0f, fast - 3f), to = Mathf.Min(end, fast + 3f), cam = 0, title = "カット1：車内　夜道・無線・電飾" });
            // カット2：追い抜き・合流
            float t2 = MomentTime(new[] { "追い抜き", "合流", "サンキュー" }, -1f);
            if (t2 < 0f) t2 = FastestTime(0.45f, 0.95f);
            string what = MomentLabel(t2, "走りっぷり");
            cuts.Add(new Cut { from = Mathf.Max(0f, t2 - 4f), to = Mathf.Min(end, t2 + 3f), cam = 1, title = "カット2：" + what + "　車体・電飾・光跡" });
            // カット3：JCT（無ければ出口）
            float t3 = MomentTime(new[] { "JCT" }, -1f);
            if (t3 < 0f) t3 = end * 0.85f;
            cuts.Add(new Cut { from = Mathf.Max(0f, t3 - 4f), to = Mathf.Min(end, t3 + 3f), cam = 2, title = "カット3：" + MomentLabel(t3, "出口へ") + "　車線と進路" });
        }

        float FastestTime(float a, float b)
        {
            int i0 = Mathf.FloorToInt(samples.Count * a), i1 = Mathf.Clamp(Mathf.CeilToInt(samples.Count * b), i0 + 1, samples.Count);
            float best = -1f, bt = samples[i0].t;
            for (int i = i0; i < i1; i++) if (samples[i].v > best) { best = samples[i].v; bt = samples[i].t; }
            return bt;
        }

        float MomentTime(string[] kinds, float fallback)
        {
            foreach (string k in kinds)
                foreach (Moment m in moments) if (m.kind == k) return m.t;
            return fallback;
        }

        string MomentLabel(float t, string fallback)
        {
            foreach (Moment m in moments) if (Mathf.Abs(m.t - t) < 0.01f) return m.label;
            return fallback;
        }

        void StartCut()
        {
            Cut c = cuts[cutIndex];
            playT = c.from;
            if (c.cam == 0) { chase.enabled = true; chase.mode = CameraMode.Cabin; }
            else if (c.cam == 1) { chase.enabled = true; chase.mode = CameraMode.Chase; }
            else chase.enabled = false;
            Pose(playT);
            if (chase.enabled) chase.Snap();
        }

        void UpdatePlay()
        {
            if (GameInput.MenuBackPressed || GameInput.PausePressed) { StopPlay(); return; }
            Cut c = cuts[cutIndex];
            playT += Time.deltaTime;
            if (playT > c.to)
            {
                cutIndex++;
                if (cutIndex >= cuts.Count) { StopPlay(); return; }
                StartCut();
                return;
            }
            Pose(playT);
            if (c.cam == 2)
            {
                // 上から斜めに見下ろす（JCT の広がりが見えるように）
                Transform t = truck.transform;
                float k = (playT - c.from) / Mathf.Max(0.1f, c.to - c.from);
                Vector3 back = -t.forward;
                Vector3 side = t.right;
                Vector3 camPos = t.position + Vector3.up * Mathf.Lerp(55f, 35f, k) + back * Mathf.Lerp(45f, 20f, k) + side * 18f;
                chase.cam.transform.position = camPos;
                chase.cam.transform.rotation = Quaternion.LookRotation(t.position + t.forward * 25f - camPos, Vector3.up);
            }
        }

        void Pose(float t)
        {
            int lo = 0, hi = samples.Count - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (samples[mid].t <= t) lo = mid; else hi = mid;
            }
            Sample a = samples[lo], b = samples[hi];
            float k = b.t > a.t ? Mathf.Clamp01((t - a.t) / (b.t - a.t)) : 0f;
            Vector3 p = Vector3.Lerp(a.p, b.p, k);
            Quaternion r = Quaternion.Slerp(a.r, b.r, k);
            truck.transform.SetPositionAndRotation(p, r);
            if (truck.Body != null) { truck.Body.position = p; truck.Body.rotation = r; }
        }

        public void StopPlay()
        {
            if (mode != Mode.Playing) return;
            mode = Mode.None;
            HideOthers(false);
            EndOverride();
        }

        // ---- ショーケース ----
        public void Showcase()
        {
            if (Busy) return;
            BeginOverride();
            HideOthers(true);
            mode = Mode.Showcase;
            chase.enabled = false;
            scYaw = scTargetYaw = 35f;
            scAuto = true;
            // 車体の真ん中（トラックの原点はキャブ寄り）を回転台の中心にする
            Bounds b = new Bounds(truck.transform.position, Vector3.zero);
            bool first = true;
            foreach (MeshRenderer r in truck.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled) continue;
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            scCenter = new Vector3(b.center.x, truck.transform.position.y, b.center.z);
            MakeRing();
        }

        public void StopShowcase()
        {
            if (mode != Mode.Showcase) return;
            mode = Mode.None;
            if (ring != null) Destroy(ring);
            HideOthers(false);
            EndOverride();
        }

        void UpdateShowcase()
        {
            if (GameInput.MenuBackPressed || GameInput.PausePressed) { StopShowcase(); return; }
            if (scAuto) scTargetYaw += 12f * Time.deltaTime;
            if (GameInput.RightMouseHeld)
            {
                scAuto = false;
                Vector2 d = GameInput.PointerDelta;
                scTargetYaw += d.x * 2.5f;
                scPitch = Mathf.Clamp(scPitch - d.y * 1.2f, 2f, 60f);
            }
            scDist = Mathf.Clamp(scDist - GameInput.Scroll * 1.2f, 7f, 30f);
            scYaw = Mathf.LerpAngle(scYaw, scTargetYaw, 1f - Mathf.Exp(-4f * Time.deltaTime));
            Transform t = truck.transform;
            Vector3 center = scCenter + Vector3.up * 1.9f;
            Quaternion q = Quaternion.Euler(scPitch, t.eulerAngles.y + scYaw, 0f);
            chase.cam.transform.position = center - q * Vector3.forward * scDist;
            chase.cam.transform.rotation = Quaternion.LookRotation(center - chase.cam.transform.position, Vector3.up);
        }

        void MakeRing()
        {
            // 足もとの回転台（赤く光る輪）
            ring = new GameObject("ShowcaseRing");
            Transform t = truck.transform;
            ring.transform.SetPositionAndRotation(new Vector3(scCenter.x, t.position.y + 0.03f, scCenter.z), t.rotation);
            Material glow = Prim.Mat(new Color(1f, 0.08f, 0.05f), 3f);
            Material floor = Prim.Mat(new Color(0.02f, 0.02f, 0.025f), 0f, 0.6f, 0.92f);
            const int n = 72;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 7.2f;
                GameObject seg = Prim.Box("Ring", ring.transform, p, new Vector3(0.75f, 0.04f, 0.14f), glow);
                seg.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f);
            }
            GameObject disc = Prim.Box("Floor", ring.transform, Vector3.down * 0.02f, new Vector3(13.8f, 0.02f, 13.8f), floor);
            foreach (Collider c in ring.GetComponentsInChildren<Collider>()) Destroy(c);
        }

        void TakePhoto()
        {
            string dir = PhotoMode.PhotoFolder;
            try
            {
                Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, "ショーケース_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
                ScreenCapture.CaptureScreenshot(path);
                scMessage = "撮影した：" + path;
            }
            catch (System.Exception e) { scMessage = "撮影できなかった：" + e.Message; }
            scMessageUntil = Time.time + 4f;
        }

        // ---- 共通 ----
        void BeginOverride()
        {
            parkPos = truck.transform.position;
            parkRot = truck.transform.rotation;
            prevMode = chase.mode;
            chaseWasEnabled = chase.enabled;
        }

        void EndOverride()
        {
            truck.transform.SetPositionAndRotation(parkPos, parkRot);
            if (truck.Body != null) { truck.Body.position = parkPos; truck.Body.rotation = parkRot; }
            chase.enabled = chaseWasEnabled;
            chase.mode = prevMode;
            chase.Snap();
        }

        readonly List<Renderer> hiddenRenderers = new List<Renderer>();

        void HideOthers(bool hide)
        {
            if (hide)
            {
                hidden.Clear();
                if (Traffic != null)
                    foreach (TrafficCar c in Traffic())
                        if (c != null && c.gameObject.activeSelf) { c.gameObject.SetActive(false); hidden.Add(c.gameObject); }
                GameObject r = Rival != null ? Rival() : null;
                if (r != null && r.activeSelf) { r.SetActive(false); hidden.Add(r); }
                // 納品場所の緑の目印は、車を見せるときは邪魔なので見た目だけ消す（当たり判定は残す）
                hiddenRenderers.Clear();
                foreach (DeliveryZone z in FindObjectsByType<DeliveryZone>(FindObjectsSortMode.None))
                    foreach (Renderer rd in z.GetComponentsInChildren<Renderer>())
                        if (rd.enabled) { rd.enabled = false; hiddenRenderers.Add(rd); }
            }
            else
            {
                foreach (GameObject g in hidden) if (g != null) g.SetActive(true);
                hidden.Clear();
                foreach (Renderer rd in hiddenRenderers) if (rd != null) rd.enabled = true;
                hiddenRenderers.Clear();
            }
        }

        // ---- 画面 ----
        GUIStyle sTitle, sText, sBtn;

        void Styles()
        {
            if (sTitle != null) return;
            sTitle = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true };
            sTitle.normal.textColor = Color.white;
            sText = new GUIStyle(GUI.skin.label) { fontSize = 22, richText = true, wordWrap = true };
            sText.normal.textColor = new Color(0.92f, 0.92f, 0.95f);
            sBtn = new GUIStyle(GUI.skin.button) { fontSize = 24 };
        }

        void OnGUI()
        {
            if (mode == Mode.None) return;
            Styles();
            float scale = Mathf.Min(Screen.height / 1080f, Screen.width / 1760f);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale, h = Screen.height / scale;
            if (mode == Mode.Playing)
            {
                // 映画の帯と、カットの見出し
                GUI.color = new Color(0f, 0f, 0f, 0.85f);
                GUI.DrawTexture(new Rect(0f, 0f, w, 90f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0f, h - 120f, w, 120f), Texture2D.whiteTexture);
                GUI.color = Color.white;
                Cut c = cuts[Mathf.Clamp(cutIndex, 0, cuts.Count - 1)];
                GUI.Label(new Rect(0f, h - 110f, w, 60f), "<color=#ff4433>▼</color> " + c.title, sTitle);
                GUI.Label(new Rect(40f, h - 50f, w - 80f, 40f), "走行ダイジェスト　" + (cutIndex + 1) + " / " + cuts.Count + "　　（Esc で終わる）", sText);
                return;
            }
            // ショーケース
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(new Rect(30f, 120f, 360f, 560f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUILayout.BeginArea(new Rect(45f, 130f, 330f, 540f));
            GUILayout.Label("<b>ショーケース</b>", sTitle);
            GUILayout.Label("右ドラッグで回す・ホイールで寄り引き", sText);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("前面", sBtn, GUILayout.Height(48f))) { scAuto = false; scTargetYaw = 180f; }
            if (GUILayout.Button("後面", sBtn, GUILayout.Height(48f))) { scAuto = false; scTargetYaw = 0f; }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("左側面", sBtn, GUILayout.Height(48f))) { scAuto = false; scTargetYaw = 90f; }
            if (GUILayout.Button("右側面", sBtn, GUILayout.Height(48f))) { scAuto = false; scTargetYaw = -90f; }
            GUILayout.EndHorizontal();
            if (GUILayout.Button(scAuto ? "回転を止める" : "ゆっくり回す", sBtn, GUILayout.Height(48f))) scAuto = !scAuto;
            if (GUILayout.Button("撮影（写真フォルダに保存）", sBtn, GUILayout.Height(48f))) TakePhoto();
            GUILayout.Space(10f);
            GUILayout.Label("<b>走行で残った傷</b>", sText);
            if (scars.Count == 0) GUILayout.Label("なし（きれいな走り）", sText);
            for (int i = 0; i < Mathf.Min(5, scars.Count); i++) GUILayout.Label("・" + scars[i], sText);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("戻る", sBtn, GUILayout.Height(56f))) StopShowcase();
            GUILayout.EndArea();
            if (Time.time < scMessageUntil) GUI.Label(new Rect(0f, h - 90f, w, 60f), scMessage, sText);
        }
    }
}
