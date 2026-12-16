using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DekotoraLegend
{
    /// <summary>
    /// リプレイのカメラ。追走・運転席は ChaseCamera のまま、ほかの視点はここで動かす（そのあいだ ChaseCamera は止める）。
    ///   ・周回：トラックの周りを回る（ドラッグ・右スティックで回す。触らないとゆっくり回る）
    ///   ・定点：道の脇に置いたカメラで追う（テレビ中継風。遠いほど望遠）。記録の先を見て、トラックが来る所に置く
    ///   ・空撮：上から斜めに追う
    ///   ・並走：横に並んで低い位置から追う
    ///   ・自由：WASD で動かす（時間は止めない。トラックの動きに付いていく）
    ///   ・おまかせ：上の視点を自動で切り替える（録画向け）
    /// どの視点でも：ホイールで画角、Z/X で傾き、B でぼかし（被写界深度）、R で元に戻す。
    /// 撮影モードの間は何もしない（撮影モードがカメラを動かす）。
    /// </summary>
    [DefaultExecutionOrder(100)]   // ChaseCamera の後に、画角とぼかしを重ねる
    public class ReplayCamera : MonoBehaviour
    {
        public enum Shot { None, Orbit, Fixed, Aerial, Pace, Free, Director }

        Camera cam;
        ChaseCamera chase;
        TruckController truck;
        PhotoMode photo;
        ReplayData data;
        ReplayPlayer player;

        public bool Active { get; private set; }
        public Shot Current { get; private set; }
        /// <summary>画角の倍率（小さいほど寄る）。</summary>
        public float Zoom { get; private set; }
        public float Roll { get; private set; }
        /// <summary>ぼかし：0 なし、1 弱、2 強。</summary>
        public int DofLevel { get; private set; }

        public static readonly string[] DofNames = { "なし", "弱", "強" };

        bool snap;
        float lastT;

        // 周回
        float orbitYaw = 150f, orbitPitch = 14f, orbitDist = 13f, orbitIdle;
        // 定点
        Vector3 fixedPos;
        bool fixedValid;
        float fixedSince, blockedFor;
        int fixedSide = 1;
        // 空撮
        Vector3 aerialVel;
        float aerialClock;
        // 並走
        int paceSide = 1;
        Vector3 paceVel;
        // 自由
        float freeYaw, freePitch;
        Vector3 lastTruckPos;
        // おまかせ
        Shot directorShot = Shot.Fixed;
        float directorUntil;
        System.Random rng = new System.Random(7);
        // マウスのドラッグ（UI の上で押したときは回さない）
        bool dragging;

        Volume dofVolume;
        DepthOfField dof;

        public static ReplayCamera Attach(Camera cam, ChaseCamera chase, TruckController truck, PhotoMode photo)
        {
            ReplayCamera r = cam.gameObject.AddComponent<ReplayCamera>();
            r.cam = cam;
            r.chase = chase;
            r.truck = truck;
            r.photo = photo;
            r.Zoom = 1f;
            return r;
        }

        public void Begin(ReplayData data, ReplayPlayer player)
        {
            this.data = data;
            this.player = player;
            Active = true;
            ResetLook();
            DofLevel = 0;
            Current = Shot.None;
        }

        public void End()
        {
            Active = false;
            Current = Shot.None;
            ResetLook();
            DofLevel = 0;
            if (dofVolume != null) dofVolume.weight = 0f;
            if (chase != null) chase.enabled = true;
        }

        /// <summary>ここで動かす視点に切り替える（None なら ChaseCamera に任せる）。</summary>
        public void SetShot(Shot s)
        {
            Current = s;
            snap = true;
            fixedValid = false;
            if (s == Shot.Free)
            {
                Vector3 e = cam.transform.rotation.eulerAngles;
                freeYaw = e.y;
                freePitch = e.x > 180f ? e.x - 360f : e.x;
                lastTruckPos = truck.transform.position;
            }
            if (s == Shot.Director) directorUntil = 0f;
            if (s != Shot.None && Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;   // 運転席の視点から来たとき
        }

        void ResetLook()
        {
            Zoom = 1f;
            Roll = 0f;
        }

        /// <summary>視点の名前（おまかせのときは、今の画も添える）。</summary>
        public string ShotName(Shot s)
        {
            switch (s)
            {
                case Shot.Orbit: return "周回";
                case Shot.Fixed: return "定点";
                case Shot.Aerial: return "空撮";
                case Shot.Pace: return "並走";
                case Shot.Free: return "自由";
                case Shot.Director: return "おまかせ（" + ShotName(directorShot) + "）";
                default: return "";
            }
        }

        /// <summary>画角・傾き・ぼかしの今の値（画面に出す）。</summary>
        public string AdjustText
        {
            get
            {
                string s = "画角 ×" + Zoom.ToString("0.0");
                if (Mathf.Abs(Roll) >= 0.5f) s += "　傾き " + Roll.ToString("0") + "°";
                return s + "　ぼかし " + DofNames[DofLevel];
            }
        }

        // =====================================================================
        void LateUpdate()
        {
            if (!Active || truck == null) return;
            if (photo != null && photo.Active) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            bool cabin = Current == Shot.None && chase != null && chase.mode == CameraMode.Cabin;

            // ---- 画角・傾き・ぼかし ----
            if (!cabin)   // 運転席はホイールで ChaseCamera がズームする
            {
                float scroll = GameInput.Scroll;
                if (Current == Shot.Orbit && GameInput.FastHeld) orbitDist = Mathf.Clamp(orbitDist - scroll * 1.2f, 6f, 40f);
                else if (Mathf.Abs(scroll) > 0.01f) Zoom *= Mathf.Pow(0.9f, scroll);
                Zoom *= Mathf.Pow(0.4f, GameInput.ViewZoomAxis * dt);
                Zoom = Mathf.Clamp(Zoom, 0.2f, 2f);
            }
            if (Current != Shot.None) Roll = Mathf.Clamp(Roll + GameInput.RollAxis * 35f * dt, -45f, 45f);
            if (GameInput.ViewResetPressed) { ResetLook(); orbitDist = 13f; }
            if (GameInput.DofPressed) DofLevel = (DofLevel + 1) % DofNames.Length;

            float t = player != null ? player.Time : 0f;
            if (Mathf.Abs(t - lastT) > 1f) { snap = true; fixedValid = false; }   // 時刻を飛ばした
            lastT = t;

            Vector2 drag = DragDelta(dt);
            Shot shot = Current;
            if (shot == Shot.Director) shot = UpdateDirector(t);

            switch (shot)
            {
                case Shot.Orbit: UpdateOrbit(dt, drag, Current == Shot.Director); break;
                case Shot.Fixed: UpdateFixed(dt, t); break;
                case Shot.Aerial: UpdateAerial(dt); break;
                case Shot.Pace: UpdatePace(dt); break;
                case Shot.Free: UpdateFree(dt, drag); break;
                default:
                    // 追走：ChaseCamera の画角に倍率をかける（ChaseCamera は自分の値から毎フレーム入れ直すので重ならない）
                    if (!cabin) cam.fieldOfView = Mathf.Clamp(cam.fieldOfView * Zoom, 5f, 100f);
                    break;
            }
            snap = false;
            UpdateDof();
        }

        Vector2 DragDelta(float dt)
        {
            bool held = GameInput.LeftMouseHeld || GameInput.RightMouseHeld;
            if (!held) dragging = false;
            else if (!dragging && (GameInput.LeftMouseDown || GameInput.RightMouseDown))
                dragging = GameInput.RightMouseDown || EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject();
            Vector2 d = dragging ? GameInput.PointerDelta : Vector2.zero;
            return d + GameInput.ViewStick * 150f * dt;
        }

        void Place(Vector3 pos, Quaternion look, float fov, float follow, float dt)
        {
            Quaternion rot = look * Quaternion.Euler(0f, 0f, -Roll);
            if (snap) cam.transform.SetPositionAndRotation(pos, rot);
            else
            {
                cam.transform.position = pos;
                cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, rot, 1f - Mathf.Exp(-follow * dt));
            }
            cam.fieldOfView = Mathf.Clamp(fov * Zoom, 4f, 100f);
        }

        Vector3 Center { get { return truck.transform.position + Vector3.up * 1.8f; } }
        float TruckYaw { get { return truck.transform.eulerAngles.y; } }

        // ---- 周回 ----
        void UpdateOrbit(float dt, Vector2 drag, bool auto)
        {
            if (!auto && drag.sqrMagnitude > 1e-4f)
            {
                orbitYaw += drag.x;
                orbitPitch = Mathf.Clamp(orbitPitch - drag.y, -4f, 75f);
                orbitIdle = 0f;
            }
            else orbitIdle += dt;
            if (auto || orbitIdle > 2f) orbitYaw += 9f * dt;   // 触らないとゆっくり回る
            Vector3 c = Center;
            Vector3 pos = c + Quaternion.Euler(orbitPitch, TruckYaw + orbitYaw, 0f) * new Vector3(0f, 0f, -orbitDist);
            pos.y = Mathf.Max(pos.y, truck.transform.position.y + 0.4f);
            Place(pos, Quaternion.LookRotation(c - pos, Vector3.up), 45f, 30f, dt);
        }

        // ---- 定点 ----
        void UpdateFixed(float dt, float t)
        {
            Vector3 target = Center + truck.Velocity * 0.25f;
            if (fixedValid)
            {
                if (Blocked(fixedPos, target)) blockedFor += dt; else blockedFor = 0f;
                if (FixedDone(t)) fixedValid = false;
            }
            if (!fixedValid) { PlaceFixed(t); snap = true; }
            float d = Vector3.Distance(fixedPos, target);
            // 遠いほど望遠にして、トラックの見える大きさを揃える（中継のカメラのように）
            float fov = Mathf.Clamp(2f * Mathf.Atan(5.5f / Mathf.Max(d, 1f)) * Mathf.Rad2Deg, 7f, 55f);
            Place(fixedPos, Quaternion.LookRotation(target - fixedPos, Vector3.up), fov, 10f, dt);
        }

        /// <summary>今の定点で撮り終えたか（遠ざかった・見えなくなった・長く撮った）。</summary>
        bool FixedDone(float t)
        {
            Vector3 to = fixedPos - truck.transform.position;
            float d = to.magnitude;
            bool passed = Vector3.Dot(truck.transform.forward, to) < 0f;
            return d > 90f || (passed && d > 32f) || t - fixedSince > 12f || blockedFor > 0.6f;
        }

        /// <summary>トラックがこの先に来る所の脇に、カメラを置く。</summary>
        void PlaceFixed(float t)
        {
            int seg = data.SegmentAt(t);
            float[] leads = { 3.5f, 2.5f, 5f, 1.5f };
            Vector2[] offsets = { new Vector2(11f, 2.2f), new Vector2(8f, 4.5f), new Vector2(15f, 7f), new Vector2(6f, 1.6f) };
            Vector3 now = Center;
            foreach (float lead in leads)
            {
                float tt = Mathf.Min(t + lead, data.Duration);
                if (data.SegmentAt(tt) != seg) continue;
                Vector3 p;
                Quaternion r;
                data.TruckPoseAt(tt, out p, out r);
                Vector3 right = r * Vector3.right, fwd = r * Vector3.forward;
                for (int s = 0; s < 2; s++)
                {
                    int side = s == 0 ? fixedSide : -fixedSide;
                    foreach (Vector2 o in offsets)
                    {
                        Vector3 c = p + right * side * o.x + Vector3.up * o.y + fwd * 2f;
                        if (Physics.CheckSphere(c, 0.6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        if (Blocked(c, p + Vector3.up * 1.8f) || Blocked(c, now)) continue;
                        fixedPos = c;
                        fixedSide = -side;   // 次は反対側から撮る
                        fixedValid = true;
                        fixedSince = t;
                        blockedFor = 0f;
                        return;
                    }
                }
            }
            // 置ける所が無いとき：トラックの斜め上
            fixedPos = now + truck.transform.right * 6f * fixedSide + Vector3.up * 12f + truck.transform.forward * 10f;
            fixedValid = true;
            fixedSince = t;
            blockedFor = 0f;
        }

        /// <summary>a から b が見えないか（トラックと周りの車は、さえぎる物に数えない）。</summary>
        bool Blocked(Vector3 a, Vector3 b)
        {
            RaycastHit hit;
            if (!Physics.Linecast(a, b, out hit, ~0, QueryTriggerInteraction.Ignore)) return false;
            return hit.rigidbody == null;
        }

        // ---- 空撮 ----
        void UpdateAerial(float dt)
        {
            aerialClock += dt;
            float swing = 35f * Mathf.Sin(aerialClock * 0.08f);
            Vector3 want = truck.transform.position + Quaternion.Euler(0f, TruckYaw + 160f + swing, 0f) * new Vector3(0f, 26f, 30f);
            Vector3 pos = snap ? want : Vector3.SmoothDamp(cam.transform.position, want, ref aerialVel, 0.7f, Mathf.Infinity, dt);
            if (snap) aerialVel = Vector3.zero;
            Vector3 look = truck.transform.position + truck.transform.forward * 6f;
            Place(pos, Quaternion.LookRotation(look - pos, Vector3.up), 38f, 6f, dt);
        }

        // ---- 並走 ----
        void UpdatePace(float dt)
        {
            Vector3 want = truck.transform.TransformPoint(new Vector3(4.6f * paceSide, 1.3f, 2.5f));
            Vector3 pos = snap ? want : Vector3.SmoothDamp(cam.transform.position, want, ref paceVel, 0.15f, Mathf.Infinity, dt);
            if (snap) paceVel = Vector3.zero;
            Vector3 look = truck.transform.TransformPoint(new Vector3(0f, 1.9f, -1.5f));
            Place(pos, Quaternion.LookRotation(look - pos, Vector3.up), 52f, 14f, dt);
        }

        // ---- 自由 ----
        void UpdateFree(float dt, Vector2 drag)
        {
            freeYaw += drag.x;
            freePitch = Mathf.Clamp(freePitch - drag.y, -85f, 85f);
            Quaternion rot = Quaternion.Euler(freePitch, freeYaw, 0f);
            Vector3 tp = truck.transform.position;
            Vector3 pos = cam.transform.position + (tp - lastTruckPos);   // トラックの動きに付いていく
            lastTruckPos = tp;
            Vector2 m = GameInput.FlyMove;
            float up = (GameInput.LookRight ? 1f : 0f) - (GameInput.LookLeft ? 1f : 0f);
            float speed = GameInput.FastHeld ? 24f : 7f;
            pos += rot * new Vector3(m.x, 0f, m.y) * speed * dt + Vector3.up * up * speed * dt;
            Vector3 off = pos - tp;
            if (off.magnitude > 120f) pos = tp + off.normalized * 120f;
            snap = true;   // 自由カメラは追いかけずにそのまま置く
            Place(pos, rot, 55f, 0f, dt);
        }

        // ---- おまかせ ----
        Shot UpdateDirector(float t)
        {
            bool cut = t >= directorUntil || snap;
            if (!cut && directorShot == Shot.Fixed && fixedValid && FixedDone(t)) cut = true;
            if (!cut && player != null && !player.Playing && directorShot != Shot.Orbit) return directorShot;   // 止めている間は切り替えない
            if (!cut) return directorShot;

            // 定点を多めに。同じ画が続かないようにする（定点だけは続いてよい）
            Shot next;
            int guard = 0;
            do
            {
                int r = rng.Next(9);
                next = r < 4 ? Shot.Fixed : r < 6 ? Shot.Pace : r < 8 ? Shot.Aerial : Shot.Orbit;
            } while (next == directorShot && next != Shot.Fixed && ++guard < 10);
            directorShot = next;
            directorUntil = t + (next == Shot.Fixed ? 12f : 5f + (float)rng.NextDouble() * 3f);
            if (next == Shot.Pace) paceSide = rng.Next(2) == 0 ? 1 : -1;
            if (next == Shot.Orbit) { orbitYaw = (float)rng.NextDouble() * 360f; orbitPitch = 10f + (float)rng.NextDouble() * 20f; }
            fixedValid = false;
            snap = true;
            return directorShot;
        }

        // ---- ぼかし（被写界深度）：トラックにピントを合わせる ----
        void UpdateDof()
        {
            if (DofLevel == 0)
            {
                if (dofVolume != null) dofVolume.weight = 0f;
                return;
            }
            EnsureDof();
            dofVolume.weight = 1f;
            float d = Vector3.Distance(cam.transform.position, Center);
            dof.focusDistance.Override(Mathf.Max(0.3f, d));
            // 画角から焦点距離を出し、ぼけが見えるよう少し大げさにする
            float f = 12f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            dof.focalLength.Override(Mathf.Clamp(f * 3f, 35f, 300f));
            dof.aperture.Override(DofLevel == 1 ? 5.6f : 1.8f);
        }

        void EnsureDof()
        {
            if (dofVolume != null) return;
            GameObject go = new GameObject("ReplayDepthOfField");
            go.transform.SetParent(transform, false);
            dofVolume = go.AddComponent<Volume>();
            dofVolume.isGlobal = true;
            dofVolume.priority = 100f;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            dof = profile.Add<DepthOfField>(true);
            dof.mode.Override(DepthOfFieldMode.Bokeh);
            dofVolume.profile = profile;
        }

        void OnDestroy()
        {
            if (dofVolume != null && dofVolume.profile != null) Destroy(dofVolume.profile);
        }
    }
}
