using UnityEngine;
using UnityEngine.EventSystems;

namespace DekotoraLegend
{
    /// <summary>
    /// 止めたトラックを見るときのビュー操作（ショップで使う。ほかの画面にも付けられる）。
    ///   ・マウス：UI の無いところを左か右でドラッグ＝回す（左右・上下）　ホイール＝寄る・引く
    ///   ・パッド：右スティック＝回す　ZR / ZL＝寄る・引く　右スティック押し込み＝向きを切り替え　左スティック押し込み＝元に戻す
    ///   ・キー：Q / E＝左右に回す　+ / −＝寄る・引く　V＝向きを切り替え　R＝元に戻す
    /// カメラ（ChaseCamera のガレージ表示）の向き・見下ろす角度・距離を変えるだけ。動きはカメラがなめらかにする。
    /// </summary>
    public class ShowroomViewControl : MonoBehaviour
    {
        /// <summary>切り替えで回る向き（運転席は飾りの小物が無いので入れない）。</summary>
        public static readonly GarageView[] Views = { GarageView.Side, GarageView.Front, GarageView.Rear, GarageView.Top };

        [Tooltip("動かすカメラ（ShopScene が入れる）")]
        public ChaseCamera cam;
        [Tooltip("ここにマウスがあるときは、ドラッグ・ホイールでカメラを動かさない（一覧のスクロールなどに使う）")]
        public RectTransform[] blockers;

        [Header("決まり")]
        [Tooltip("マウスのドラッグで回る速さ")]
        [SerializeField] float dragSpeed = 1.6f;
        [Tooltip("右スティック・キーで回る速さ（度 / 秒）")]
        [SerializeField] float stickSpeed = 120f;
        [Tooltip("見下ろす角度を足せる範囲（度）")]
        [SerializeField] Vector2 tiltRange = new Vector2(-15f, 45f);
        [Tooltip("距離の倍率の範囲（小さいほど寄る）")]
        [SerializeField] Vector2 zoomRange = new Vector2(0.45f, 1.6f);

        float yaw, tilt, zoom = 1f;
        bool dragging;

        /// <summary>今の向き。</summary>
        public GarageView View { get { return cam != null ? cam.garageView : GarageView.Side; } }

        /// <summary>向きを変え、回した分・寄った分を元に戻す。</summary>
        public void SetView(GarageView v)
        {
            if (cam == null) return;
            cam.garageView = v;
            ResetAngles();
        }

        /// <summary>次の向きにする（横 → 前 → 後ろ → 上 → 横 …）。</summary>
        public void NextView()
        {
            int i = System.Array.IndexOf(Views, View);
            SetView(Views[(i + 1) % Views.Length]);
        }

        /// <summary>向きはそのままで、回した分・寄った分を元に戻す。</summary>
        public void ResetAngles()
        {
            yaw = 0f;
            tilt = 0f;
            zoom = 1f;
            Apply();
        }

        void Update()
        {
            if (cam == null) return;
            float dt = Time.unscaledDeltaTime;

            // ---- マウス：UI の無いところで押したときだけドラッグにする ----
            bool overUi = PointerOverUi();
            if ((GameInput.LeftMouseDown || GameInput.RightMouseDown) && !overUi) dragging = true;
            if (!GameInput.AnyMouseHeld) dragging = false;

            Vector2 turn = Vector2.zero;
            if (dragging) turn += GameInput.PointerDelta * dragSpeed;
            turn += GameInput.ViewStick * stickSpeed * dt;
            if (GameInput.LookLeft) turn.x -= stickSpeed * 0.8f * dt;
            if (GameInput.LookRight) turn.x += stickSpeed * 0.8f * dt;
            yaw += turn.x;
            tilt = Mathf.Clamp(tilt - turn.y * 0.6f, tiltRange.x, tiltRange.y);   // 下へドラッグ＝上から見る

            // ---- 寄る・引く ----
            float z = GameInput.ViewZoomAxis * 1.4f * dt;
            if (!overUi) z += GameInput.Scroll * 0.12f;
            if (Mathf.Abs(z) > 1e-4f) zoom = Mathf.Clamp(zoom * Mathf.Exp(-z), zoomRange.x, zoomRange.y);

            if (GameInput.ViewCyclePressed) NextView();
            if (GameInput.ViewResetPressed) ResetAngles();
            Apply();
        }

        void Apply()
        {
            if (cam == null) return;
            cam.garageYaw = yaw;
            cam.garageTilt = tilt;
            cam.garageZoom = zoom;
        }

        /// <summary>マウスが UI（押せるもの、または blockers のパネル）の上にあるか。</summary>
        bool PointerOverUi()
        {
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return true;
            if (blockers == null) return false;
            Vector2 p = GameInput.PointerPosition;
            foreach (RectTransform r in blockers)
                if (r != null && r.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(r, p, null))
                    return true;
            return false;
        }
    }
}
