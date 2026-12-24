using System.Collections.Generic;
using UnityEngine;

namespace DekotoraLegend
{
    public enum CameraMode { Orbit, Chase, Cabin, Garage }

    /// <summary>ガレージで見る向き</summary>
    public enum GarageView { Front, Side, Rear, Interior, Top }

    /// <summary>
    /// メニュー中は車の右側をゆっくり行き来し、走行中は追従または運転席視点。
    /// 速度に応じて画角を広げ、スピード感を出す。
    /// </summary>
    public class ChaseCamera : MonoBehaviour
    {
        public Transform target;

        void Awake()
        {
            // 追いかけ視点で、間に入った上の道路・看板を透かす
            if (GetComponent<OcclusionFader>() == null) gameObject.AddComponent<OcclusionFader>();
        }
        public Rigidbody targetBody;
        [Tooltip("リプレイの再生中は、この車の記録の速度で引き方・画角を決める（空なら targetBody）")]
        public TruckController targetTruck;

        Transform garageExtendOf;
        float garageExtend;
        public Camera cam;
        public bool LookingAround { get { return mode == CameraMode.Cabin && (Mathf.Abs(shownYaw) > 5f || Mathf.Abs(shownPitch) > 5f); } }
        public CameraMode mode = CameraMode.Orbit;
        public GarageView garageView = GarageView.Front;
        public float garageYaw;               // ガレージで右ドラッグして回した分
        [Tooltip("ガレージで車を画面の上へずらす角度（下に UI があるとき。0 で真ん中）")]
        public float garagePitch;
        [Tooltip("ガレージで見下ろす角度を足す（プラスで上から。ビュー操作で変える）")]
        public float garageTilt;
        [Tooltip("ガレージでの車までの距離の倍率（1 が標準。小さいほど寄る）")]
        public float garageZoom = 1f;
        [Tooltip("ガレージの画角を広げる量（度）。わきに一覧が出ているとき、トラックの全体を入れるため")]
        public float garageWide;
        [Tooltip("トラックを左右にずらす角度に足す分（度。大きいほど右へ）")]
        public float garageShift;
        [Tooltip("オンにすると、ガレージで車を画面のまん中に映す（UI を隠しているとき）")]
        public bool garageCentered;

        const float BaseFov = 58f;
        const float MaxFovBoost = 24f;
        // 追従視点：トラックを画面の少し上に映し、画面の下（計器盤の場所）にはトラックの後ろの路面が来るようにする。
        // 止まっているとき、トラックの後ろの下端は画面の下から約 25%、地平線は上から約 14% のところ（縦の画角 58 度）。
        // 前の値（高さ 9・後ろ 12.5・16m 先を見る）ではトラックが画面の下の端から映っていた
        static readonly Vector3 ChaseOffset = new Vector3(0f, 8f, -14f);   // 車の屋根越しに前方の路面が見える高さ（屋根で隠れるのは約 21m 先まで）
        const float ChaseLookAhead = 2f;        // 見る点：トラックの位置から前へこの距離、高さ 1.5m（小さいほど見下ろして、トラックが画面の上に寄る）
        const float ChaseLookAheadBoost = 7f;   // 速いときに見る点を前へ足す距離（速いほど遠くを見る）

        float orbitTime;
        float fov = BaseFov;

        // ---- 運転席での見回し ----
        const float CabPitch = 4.5f;         // 正面を向いているときの下向きの角度（小さいほど遠くまで見える）
        // 運転席の目の位置を少し上・前へ（ダッシュボードの上から前が見やすいように）
        static readonly Vector3 CabEyeShift = new Vector3(0f, 0.07f, 0.32f);
        float lookYaw, lookPitch;            // マウスで動かした分
        float shownYaw, shownPitch;          // 実際の向き（なめらかに追いかける）
        float idleTime;
        float zoom = 1f;
        bool cursorLocked;

        public void ToggleDriveView()
        {
            mode = (mode == CameraMode.Chase) ? CameraMode.Cabin : CameraMode.Chase;
            lookYaw = lookPitch = shownYaw = shownPitch = 0f;
            zoom = 1f;
        }

        /// <summary>
        /// 運転席の視点。マウスで首を振り、手を離して少しすると正面へ戻る。
        /// Q / E を押している間は左右をちらっと見る。真横を向くと頭が窓の方へ寄る。ホイールでズーム。
        /// </summary>
        void UpdateCabinLook(float speed01, ref float wantFov)
        {
            float dt = Time.deltaTime;
            Vector2 d = GameInput.LookDelta;
            if (d.sqrMagnitude > 0.0001f)
            {
                lookYaw = Mathf.Clamp(lookYaw + d.x, -150f, 150f);
                lookPitch = Mathf.Clamp(lookPitch - d.y, -45f, 50f);
                idleTime = 0f;
            }
            else
            {
                idleTime += dt;
                if (idleTime > 1.2f)
                {
                    // しばらく触らなければ、ゆっくり正面へ戻る
                    float k = 1f - Mathf.Exp(-2.2f * dt);
                    lookYaw = Mathf.Lerp(lookYaw, 0f, k);
                    lookPitch = Mathf.Lerp(lookPitch, 0f, k);
                }
            }

            float targetYaw = lookYaw, targetPitch = lookPitch;
            if (GameInput.LookLeft) { targetYaw = -80f; targetPitch = -5f; }
            else if (GameInput.LookRight) { targetYaw = 80f; targetPitch = -5f; }
            float follow = (GameInput.LookLeft || GameInput.LookRight) ? 12f : 18f;
            shownYaw = Mathf.Lerp(shownYaw, targetYaw, 1f - Mathf.Exp(-follow * dt));
            shownPitch = Mathf.Lerp(shownPitch, targetPitch, 1f - Mathf.Exp(-follow * dt));

            // ホイールでズーム（1 = 通常、0.45 = 最大）
            float scroll = GameInput.Scroll;
            if (Mathf.Abs(scroll) > 0.01f) zoom = Mathf.Clamp(zoom - scroll * 0.08f, 0.45f, 1f);

            // 横を向くほど頭が窓の方へ寄り、前へ乗り出す。下を見るときも少し前へ
            float side = Mathf.Sin(shownYaw * Mathf.Deg2Rad);
            float lean = Mathf.Abs(side);
            float down = Mathf.Clamp01(shownPitch / 50f);
            Vector3 eye = EyeOf(target) + CabEyeShift + new Vector3(side * 0.14f, -0.02f * lean - 0.04f * down, 0.1f * lean + 0.08f * down);
            transform.position = target.TransformPoint(eye);
            transform.rotation = target.rotation * Quaternion.Euler(CabPitch + shownPitch, shownYaw, 0f);
            wantFov = (72f + 6f * speed01 * speed01) * zoom;
        }

        void SetCursorLock(bool locked)
        {
            if (locked == cursorLocked) return;
            cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void OnDisable()
        {
            SetCursorLock(false);
            RestoreCabCut();
            cutOn = false;
        }

        public void Snap()
        {
            if (target == null) return;
            if (mode == CameraMode.Chase)
            {
                transform.position = target.TransformPoint(ChaseOffset);
                transform.LookAt(target.position + Vector3.up * 1.5f + target.forward * ChaseLookAhead);
            }
        }

        bool exteriorHidden;
        float hideCheck;

        /// <summary>
        /// 運転席視点のときは、フロントガラスの外にある屋根の飾り（バイザー・電球・ホーン）を見えなくする。
        /// 影は残す（外から見る視点に戻すと元通り）。
        /// </summary>
        void UpdateExteriorParts()
        {
            bool hide = mode == CameraMode.Cabin;
            hideCheck -= Time.deltaTime;
            if (hide == exteriorHidden && hideCheck > 0f) return;
            hideCheck = 1f;     // 見た目を作り直したときにも効くよう、ときどき掛け直す
            HideExterior(hide);
        }

        /// <summary>外から写真を撮る直前に呼ぶ：運転席視点で隠している物を、いったん全部出す（同じフレームの LateUpdate がまた隠す）。</summary>
        public void ShowExterior()
        {
            if (target == null || mode != CameraMode.Cabin) return;
            HideExterior(false);
            RestoreCabCut();
            cutOn = false;
        }

        void HideExterior(bool hide)
        {
            exteriorHidden = hide;
            foreach (Renderer r in target.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name;
                if (!(n.StartsWith("Visor") || n.StartsWith("Horn") || n.StartsWith("RoofVisor"))) continue;
                r.shadowCastingMode = hide ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
            }
            UpdateCabGlass(hide);
        }

        // ---- 運転席の視点では、キャブのガラス（フロントガラスなど）を描かない ----
        // 透明なガラスでも、街の明かり・ネオン・対向車のライトの映り込みと照り返しは残るので、夜は前が見えにくくなる。
        // 外から見る視点に戻すと、元のガラス（映り込みのある艶）に戻す。雨の日のガラスの雨粒とワイパーは別の板なので残る。
        static Material noGlass;
        readonly Dictionary<long, Material> glassOrig = new Dictionary<long, Material>();

        static Material NoGlass()
        {
            if (noGlass != null) return noGlass;
            noGlass = Prim.MatGlass(new Color(0f, 0f, 0f, 0f), 0f);
            noGlass.name = "CabGlassHidden";
            foreach (string pass in new[] { "UniversalForward", "UniversalForwardOnly", "UniversalGBuffer", "DepthNormals", "DepthOnly", "ShadowCaster" })
                noGlass.SetShaderPassEnabled(pass, false);
            return noGlass;
        }

        Transform eyeOf;
        Vector3 eyePoint = TruckController.CabEye;

        /// <summary>運転席の目の位置（車種ごと）。</summary>
        Vector3 EyeOf(Transform t)
        {
            if (eyeOf != t)
            {
                eyeOf = t;
                TruckController tc = t != null ? t.GetComponent<TruckController>() : null;
                eyePoint = tc != null ? tc.EyePoint : TruckController.CabEye;
            }
            return eyePoint;
        }

        void UpdateCabGlass(bool cabin)
        {
            TruckController tc = target != null ? target.GetComponent<TruckController>() : null;
            if (tc == null) return;
            foreach (TruckController.MatSlot sl in tc.Slots)
            {
                if (sl.renderer == null || sl.name == null || !sl.name.StartsWith("DT_GlassCab")) continue;
                Material[] mats = sl.renderer.sharedMaterials;
                if (sl.index < 0 || sl.index >= mats.Length) continue;
                long key = ((long)sl.renderer.GetInstanceID() << 8) + sl.index;
                if (cabin)
                {
                    if (mats[sl.index] == NoGlass()) continue;
                    glassOrig[key] = mats[sl.index];
                    mats[sl.index] = NoGlass();
                }
                else
                {
                    Material orig;
                    if (mats[sl.index] != NoGlass() || !glassOrig.TryGetValue(key, out orig)) continue;
                    mats[sl.index] = orig;
                }
                sl.renderer.sharedMaterials = mats;
            }
        }

        // ---- 運転席視点では、フロントガラスより前で目の高さより上にある形（行灯・バイザー・電飾など）を消す ----
        // 形（Mesh）は箱などで使い回されているので、部品（MeshFilter）ごとに調べて、部品ごとに切り抜いた形を持つ
        class CutEntry { public MeshFilter mf; public MeshRenderer mr; public Mesh orig, cut; public UnityEngine.Rendering.ShadowCastingMode origShadow; public bool hidden; }
        readonly Dictionary<MeshFilter, CutEntry> cut = new Dictionary<MeshFilter, CutEntry>();
        readonly HashSet<MeshFilter> cutChecked = new HashSet<MeshFilter>();
        bool cutOn;
        float cutRecheck;
        float glassFront = -1f;

        static bool IsCabInside(Transform t, Transform root)
        {
            for (Transform c = t; c != null && c != root; c = c.parent)
            {
                string n = c.name;
                if (n == "CabNavi" || n == "SideMirrors" || n.StartsWith("RainGlass") || n.StartsWith("Interior") || n == "DashBody" || n == "Seats" || n == "CabDetails"
                    || n == "SteeringWheel" || n == "Chandelier" || n.StartsWith("Needle")) return true;
            }
            return false;
        }

        void RestoreCabCut()
        {
            foreach (CutEntry e in cut.Values)
            {
                if (e.mf != null && e.cut != null && e.mf.sharedMesh == e.cut) e.mf.sharedMesh = e.orig;
                if (e.mr != null && e.hidden) e.mr.shadowCastingMode = e.origShadow;
            }
            cut.Clear();
            cutChecked.Clear();
        }

        float FindGlassFront()
        {
            bool small = target.GetComponent<TruckController>() != null && target.GetComponent<TruckController>().Is4t;
            float front = small ? 3.6f : 4.95f, yMin = small ? 1.5f : 2.1f, yMax = small ? 2.25f : 3.1f, zMax = small ? 4.1f : 5.6f;
            HashSet<long> glassSlots = new HashSet<long>();
            TruckController tc = target.GetComponent<TruckController>();
            if (tc != null && tc.Slots != null)
                foreach (TruckController.MatSlot sl in tc.Slots)
                    if (sl.renderer != null && sl.name != null && sl.name.StartsWith("DT_GlassCab")) glassSlots.Add(((long)sl.renderer.GetInstanceID() << 8) + sl.index);
            foreach (MeshFilter mf in target.GetComponentsInChildren<MeshFilter>(true))
            {
                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                Mesh m = mf.sharedMesh;
                if (mr == null || m == null || !m.isReadable) continue;
                Vector3[] v = null;
                Matrix4x4 toT = target.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int sm = 0; sm < m.subMeshCount; sm++)
                {
                    if (!glassSlots.Contains(((long)mr.GetInstanceID() << 8) + sm)) continue;
                    if (v == null) v = m.vertices;
                    foreach (int i in m.GetTriangles(sm))
                    {
                        Vector3 p = toT.MultiplyPoint3x4(v[i]);
                        // 運転席の正面のガラスだけ（行灯のガラスなどは見ない）
                        if (Mathf.Abs(p.x) < 0.6f && p.y > yMin && p.y < yMax && p.z < zMax) front = Mathf.Max(front, p.z);
                    }
                }
            }
            return Mathf.Min(front, 5.3f);
        }

        void ApplyCabCut()
        {
            if (target == null) return;
            if (glassFront < 0f) glassFront = FindGlassFront();
            Vector3 eye = EyeOf(target) + CabEyeShift;
            float zCut = glassFront - 0.15f, yCut = eye.y;
            TruckController truck = target.GetComponent<TruckController>();
            bool small = truck != null && truck.Is4t;
            Matrix4x4 w2t = target.worldToLocalMatrix;
            foreach (MeshFilter mf in target.GetComponentsInChildren<MeshFilter>(true))
            {
                CutEntry old;
                if (cut.TryGetValue(mf, out old) && (mf.sharedMesh == old.cut || (old.cut == null && mf.sharedMesh == old.orig))) continue;
                if (old == null && cutChecked.Contains(mf)) continue;
                // まだ付いていない部品（エアロなどの買う部品）は、付いたときに調べる（0.5 秒ごとに見直す）
                if (!mf.gameObject.activeInHierarchy) continue;
                cutChecked.Add(mf);
                Mesh m = mf.sharedMesh;
                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (m == null || mr == null || IsCabInside(mf.transform, target)) continue;
                if (!m.isReadable)
                {
                    // 形を読めない部品は、箱の範囲がまるごと前上にあれば隠す
                    Bounds wb = mr.bounds;
                    Vector3 lo = w2t.MultiplyPoint3x4(wb.min), hi = w2t.MultiplyPoint3x4(wb.max);
                    if (Mathf.Min(lo.y, hi.y) > yCut && (Mathf.Min(lo.z, hi.z) > zCut || Mathf.Max(lo.z, hi.z) > glassFront + 0.05f))
                    {
                        cut[mf] = new CutEntry { mf = mf, mr = mr, orig = m, origShadow = mr.shadowCastingMode, hidden = true };
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                    }
                    continue;
                }
                // 4t のひさしは、両端がガラスの丸みに沿って後ろへ回り込むので、少し後ろまで消す
                float zPart = small && mf.name.StartsWith("Part_Aero") ? glassFront - 0.45f : zCut;
                // まず箱の範囲で、かかっていそうかを手早く調べる
                Bounds b = mr.bounds;
                Vector3 bmax = w2t.MultiplyPoint3x4(b.center) + new Vector3(b.extents.magnitude, b.extents.magnitude, b.extents.magnitude);
                if (bmax.z < zPart || bmax.y < yCut) continue;
                Matrix4x4 toT = w2t * mf.transform.localToWorldMatrix;
                Vector3[] v = m.vertices;
                bool[] occ = new bool[v.Length];      // 前上の範囲の中
                bool[] high = new bool[v.Length];     // 目の高さより上
                bool[] ahead = new bool[v.Length];    // ガラスよりはっきり前（車の外）
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 p = toT.MultiplyPoint3x4(v[i]);
                    occ[i] = p.z > zPart && p.y > yCut && Mathf.Abs(p.x) < 1.45f;
                    high[i] = p.y > yCut;
                    ahead[i] = p.z > glassFront + 0.05f && Mathf.Abs(p.x) < 1.45f;
                }
                int removed = 0, total = 0;
                List<int[]> subs = new List<int[]>();
                for (int sm = 0; sm < m.subMeshCount; sm++)
                {
                    int[] tri = m.GetTriangles(sm);
                    List<int> keep = new List<int>(tri.Length);
                    for (int t = 0; t + 2 < tri.Length; t += 3)
                    {
                        total++;
                        int a0 = tri[t], a1 = tri[t + 1], a2 = tri[t + 2];
                        // 前上にまるごと入る面と、屋根からガラスの前へ張り出す大きな面（エアロのひさしなど）を消す
                        bool inside = occ[a0] && occ[a1] && occ[a2];
                        bool overhang = high[a0] && high[a1] && high[a2] && (ahead[a0] || ahead[a1] || ahead[a2]);
                        if (inside || overhang) { removed++; continue; }
                        keep.Add(tri[t]); keep.Add(tri[t + 1]); keep.Add(tri[t + 2]);
                    }
                    subs.Add(keep.ToArray());
                }
                if (removed == 0) continue;
                CutEntry e = new CutEntry { mf = mf, mr = mr, orig = m, origShadow = mr.shadowCastingMode };
                if (removed == total)
                {
                    // 部品がまるごと前上にある：影だけ残して見えなくする
                    e.hidden = true;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                }
                else
                {
                    Mesh c = Instantiate(m);
                    c.name = m.name + "_cab";
                    for (int sm = 0; sm < subs.Count; sm++) c.SetTriangles(subs[sm], sm, false);
                    e.cut = c;
                    mf.sharedMesh = c;
                }
                cut[mf] = e;
            }
        }

        void LateUpdate()
        {
            if (target == null) return;
            UpdateExteriorParts();
            bool wantCut = mode == CameraMode.Cabin;
            if (wantCut != cutOn)
            {
                cutOn = wantCut;
                RestoreCabCut();
                if (wantCut) { glassFront = -1f; ApplyCabCut(); cutRecheck = 0.5f; }
            }
            else if (wantCut)
            {
                // 飾りを作り直したときや、後から付いた部品にも効くよう、ときどき見直す
                cutRecheck -= Time.deltaTime;
                if (cutRecheck <= 0f) { cutRecheck = 0.5f; ApplyCabCut(); }
            }

            float speed = (targetTruck != null && targetTruck.ReplayDriven) ? targetTruck.Velocity.magnitude
                : (targetBody != null && !targetBody.isKinematic) ? targetBody.linearVelocity.magnitude : 0f;
            float speed01 = Mathf.Clamp01(speed / TruckController.MaxSpeed);
            float wantFov = BaseFov;

            if (mode == CameraMode.Garage)
            {
                // 荷台の長さ違い（車種）に合わせて、横・後ろから見る位置をずらす
                if (garageExtendOf != target)
                {
                    garageExtendOf = target;
                    TruckController tcx = target != null ? target.GetComponent<TruckController>() : null;
                    garageExtend = tcx != null ? tcx.ShowroomExtend : 0f;
                }
                // 左に設定画面があるので、車は画面の右寄りに見せる（注視点を左へずらす）
                Vector3 pos, look;
                float fovG = 45f;
                switch (garageView)
                {
                    case GarageView.Side: pos = new Vector3(19.5f + Mathf.Max(0f, garageExtend) * 1.5f, 3.6f, -0.6f - garageExtend * 0.5f); look = new Vector3(0f, 2.2f, -0.6f - garageExtend * 0.5f); break;
                    case GarageView.Rear: pos = new Vector3(-4.5f, 3.4f, -15.5f - garageExtend); look = new Vector3(0f, 2.3f, -4.5f - garageExtend); break;
                    case GarageView.Interior:
                        bool in4t = EyeOf(target) != TruckController.CabEye;
                        pos = in4t ? new Vector3(-0.12f, 2.1f, 2.5f) : new Vector3(-0.1f, 2.72f, 3.45f); look = in4t ? new Vector3(0.25f, 1.5f, 3.6f) : new Vector3(0.25f, 1.95f, 4.7f); fovG = 82f; break;
                    case GarageView.Top: pos = new Vector3(7.5f, 7.0f, 11.5f); look = new Vector3(0f, 2.8f, 3.0f); break;
                    // 正面：車庫の外の前庭の低い所（膝くらい）から、トラックの顔を斜めに見上げる。上と右に夜空と外の天気が入る
                    default: pos = new Vector3(3.4f, 0.7f, 12.6f); look = new Vector3(0.2f, 2.7f, 3.0f); fovG = 50f; break;
                }
                if (garageView != GarageView.Interior)
                {
                    Quaternion spin = Quaternion.Euler(0f, garageYaw, 0f);
                    pos = spin * pos;
                    // 見下ろす角度と距離（注視点を中心に、高さの角度を足して、距離を倍にする）
                    if (Mathf.Abs(garageTilt) > 0.01f || Mathf.Abs(garageZoom - 1f) > 0.001f)
                    {
                        Vector3 off = pos - look;
                        Vector3 flat = new Vector3(off.x, 0f, off.z);
                        float elev = Mathf.Atan2(off.y, flat.magnitude) * Mathf.Rad2Deg + garageTilt;
                        elev = Mathf.Clamp(elev, -4f, 80f) * Mathf.Deg2Rad;
                        float dist = off.magnitude * Mathf.Max(0.2f, garageZoom);
                        Vector3 dir = flat.sqrMagnitude > 1e-4f ? flat.normalized : Vector3.forward;
                        pos = look + (dir * Mathf.Cos(elev) + Vector3.up * Mathf.Sin(elev)) * dist;
                        if (pos.y < 0.4f) pos.y = 0.4f;   // 床にもぐらない
                    }
                }
                Vector3 wantPos = target.TransformPoint(pos);
                Vector3 lookW = target.TransformPoint(look);
                float k = 1f - Mathf.Exp(-5f * Time.deltaTime);
                transform.position = Vector3.Lerp(transform.position, wantPos, k);
                Quaternion rotG = Quaternion.LookRotation(lookW - transform.position, Vector3.up);
                if (garageView != GarageView.Interior && !garageCentered)
                {
                    // 画角を広げても、画面の同じ所に映るように、ずらす角度も合わせて広げる
                    float grow = Mathf.Tan((fovG + garageWide) * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(fovG * 0.5f * Mathf.Deg2Rad);
                    rotG = rotG * Quaternion.Euler(garagePitch * grow, ((garageView == GarageView.Side ? -14f : -11f) - garageShift) * grow, 0f);
                    fovG += garageWide;
                }
                transform.rotation = Quaternion.Slerp(transform.rotation, rotG, k);
                wantFov = fovG;
            }
            else if (mode == CameraMode.Orbit)
            {
                // 車の右側を、前寄り〜後ろ寄りにゆっくり往復する（左側は車庫の建物）
                orbitTime += Time.deltaTime;
                float angle = -90f + 62f * Mathf.Sin(orbitTime * 0.22f);
                Vector3 offset = target.rotation * (Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 2.6f, -12.5f));
                transform.position = target.position + offset;
                transform.LookAt(target.position + Vector3.up * 1.9f);
                wantFov = 50f;
            }
            else if (mode == CameraMode.Chase)
            {
                // 速いほど少し引いて低く構える
                Vector3 local = ChaseOffset + new Vector3(0f, 1.0f * speed01, -2.5f * speed01);
                Vector3 want = target.TransformPoint(local);
                transform.position = Vector3.Lerp(transform.position, want, 1f - Mathf.Exp(-6f * Time.deltaTime));
                Vector3 look = target.position + Vector3.up * 1.5f + target.forward * (ChaseLookAhead + ChaseLookAheadBoost * speed01);
                Quaternion rot = Quaternion.LookRotation(look - transform.position, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, rot, 1f - Mathf.Exp(-9f * Time.deltaTime));
                wantFov = BaseFov + MaxFovBoost * speed01 * speed01;
                // 高速域の細かい揺れ
                if (speed01 > 0.5f)
                {
                    float k = (speed01 - 0.5f) * 0.05f;
                    transform.position += new Vector3(
                        (Mathf.PerlinNoise(Time.time * 9f, 0f) - 0.5f) * k,
                        (Mathf.PerlinNoise(0f, Time.time * 11f) - 0.5f) * k, 0f);
                }
            }
            else
            {
                UpdateCabinLook(speed01, ref wantFov);
            }

            SetCursorLock(mode == CameraMode.Cabin);
            fov = Mathf.Lerp(fov, wantFov, 1f - Mathf.Exp(-3f * Time.deltaTime));
            if (cam != null)
            {
                cam.fieldOfView = fov;
                // 運転席では、目の前のハンドルが欠けないよう手前の描画範囲を広げる
                cam.nearClipPlane = (mode == CameraMode.Cabin || (mode == CameraMode.Garage && garageView == GarageView.Interior)) ? 0.03f : 0.2f;
            }
        }
    }
}
