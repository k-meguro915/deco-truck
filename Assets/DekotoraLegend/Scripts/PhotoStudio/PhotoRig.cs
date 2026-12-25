using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 撮影スタジオのカメラ。トラックを中心に回る。位置はトラックから見た形で持つので、時間を動かしてもついていく。
    /// 左ドラッグ・右スティック：回す、右ドラッグ：ずらす、ホイール・L / R：寄る・離れる。
    /// </summary>
    public class PhotoRig
    {
        struct Angle
        {
            public float yaw, pitch, dist;
            public Angle(float yaw, float pitch, float dist) { this.yaw = yaw; this.pitch = pitch; this.dist = dist; }
        }

        // ---- 調整 ----
        public static readonly string[] AngleNames = { "正面ななめ", "真横", "後ろななめ", "見上げる", "見下ろす" };
        /// <summary>AngleNames の順。yaw は、トラックの後ろから前を見る向きが 0、正面から見る向きが 180。</summary>
        static readonly Angle[] Angles = { new Angle(215f, 5f, 14f), new Angle(90f, 4f, 15f), new Angle(-35f, 7f, 14f), new Angle(200f, -8f, 11f), new Angle(150f, 32f, 18f) };
        const float MinDist = 3f, MaxDist = 45f;

        readonly Camera cam;
        readonly TruckController truck;
        Vector3 pivot;
        float yaw, pitch, dist = 14f;
        bool orbiting, panning;

        public float Fov = 40f, Roll;

        public PhotoRig(Camera cam, TruckController truck)
        {
            this.cam = cam;
            this.truck = truck;
        }

        /// <summary>トラックのまんなか（トラックから見た位置）。</summary>
        Vector3 Center { get { return new Vector3(0f, 1.9f, -truck.ExtendM * 0.5f); } }
        public Vector3 Focus { get { return truck.transform.TransformPoint(Center); } }

        public void SetAngle(int i)
        {
            Angle a = Angles[i];
            pivot = Center;
            yaw = a.yaw;
            pitch = a.pitch;
            dist = a.dist + truck.ExtendM * 0.6f;
        }

        /// <summary>今のカメラの構図のまま、トラックを中心に回せる形に直す。</summary>
        public void TakeView()
        {
            Transform t = cam.transform;
            dist = Mathf.Clamp(Vector3.Dot(Focus - t.position, t.forward), MinDist, MaxDist);
            pivot = truck.transform.InverseTransformPoint(t.position + t.forward * dist);
            yaw = Mathf.DeltaAngle(truck.transform.eulerAngles.y, t.eulerAngles.y);
            pitch = Mathf.DeltaAngle(0f, t.eulerAngles.x);
            Fov = cam.fieldOfView;
            Roll = 0f;
        }

        /// <summary>操作を受ける。overUi はマウスが画面の部品の上にあるか。動いたら true。</summary>
        public bool Move(bool overUi)
        {
            if (GameInput.LeftMouseDown && !overUi) orbiting = true;
            if (GameInput.RightMouseDown && !overUi) panning = true;
            if (!GameInput.LeftMouseHeld) orbiting = false;
            if (!GameInput.RightMouseHeld) panning = false;

            float dt = Time.unscaledDeltaTime;
            Vector2 turn = GameInput.ViewStick * (70f * dt);
            if (orbiting) turn += GameInput.PointerDelta * 1.6f;
            Vector2 slide = panning ? GameInput.PointerDelta : Vector2.zero;
            float zoom = (GameInput.PadUpHeld ? 1f : 0f) - (GameInput.PadDownHeld ? 1f : 0f);
            float near = Mathf.Exp(-zoom * dt - (overUi ? 0f : GameInput.Scroll * 0.09f));
            if (turn.sqrMagnitude < 1e-6f && slide.sqrMagnitude < 1e-6f && Mathf.Abs(near - 1f) < 1e-5f) return false;

            yaw += turn.x;
            pitch = Mathf.Clamp(pitch - turn.y, -30f, 85f);
            dist = Mathf.Clamp(dist * near, MinDist, MaxDist);
            if (slide != Vector2.zero)
            {
                Vector3 move = (cam.transform.right * -slide.x + cam.transform.up * -slide.y) * (dist * 0.012f);
                pivot += truck.transform.InverseTransformDirection(move);
                pivot = new Vector3(Mathf.Clamp(pivot.x, -10f, 10f), Mathf.Clamp(pivot.y, 0.2f, 12f), Mathf.Clamp(pivot.z, -20f, 20f));
            }
            return true;
        }

        public void Place()
        {
            Quaternion rot = Quaternion.Euler(pitch, truck.transform.eulerAngles.y + yaw, 0f);
            Vector3 at = truck.transform.TransformPoint(pivot) - rot * Vector3.forward * dist;
            at.y = Mathf.Max(at.y, truck.transform.position.y + 0.3f);      // 路面の下へ潜らない
            cam.transform.SetPositionAndRotation(at, rot * Quaternion.Euler(0f, 0f, Roll));
            cam.fieldOfView = Fov;
        }
    }
}
