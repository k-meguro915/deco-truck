using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// 撮影モード（走行中に F）。時間を止めて、カメラを自由に動かして写真を撮る。
    /// 電飾は止まらずに光り続ける（DecoLightShow が実時間で動かす）。
    /// 写真は「ピクチャ」フォルダの「デコトラ・レジェンド」に PNG で保存する。
    /// </summary>
    public class PhotoMode : MonoBehaviour
    {
        ChaseCamera chase;
        Camera cam;
        TruckController truck;
        DecoLightShow lights;

        public bool Active { get; private set; }
        bool hideUi, showHelp = true;
        float yaw, pitch, fov, savedFov, savedTimeScale = 1f;
        int exitFrame = -1;
        string message = "";
        float messageUntil;

        GUIStyle sText, sPanel;
        Texture2D panelTex;

        const float MaxDistance = 30f;     // 車からこれ以上は離れない

        public static PhotoMode Attach(GameObject host, ChaseCamera chase, TruckController truck, DecoLightShow lights)
        {
            PhotoMode p = host.AddComponent<PhotoMode>();
            p.chase = chase;
            p.cam = chase.cam;
            p.truck = truck;
            p.lights = lights;
            return p;
        }

        public static string PhotoFolder
        {
            get
            {
                string pics = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                if (string.IsNullOrEmpty(pics)) pics = Application.persistentDataPath;
                return Path.Combine(pics, "デコトラ・レジェンド");
            }
        }

        int enterFrame = -1;

        public void Enter()
        {
            if (Active || Time.frameCount == exitFrame) return;
            Active = true;
            enterFrame = Time.frameCount;
            savedTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            chase.enabled = false;              // 追従カメラを止め、ここで動かす
            Vector3 e = cam.transform.rotation.eulerAngles;
            yaw = e.y;
            pitch = e.x > 180f ? e.x - 360f : e.x;
            savedFov = cam.fieldOfView;
            fov = Mathf.Clamp(savedFov, 20f, 80f);
            AudioListener.pause = true;
        }

        public void Exit()
        {
            if (!Active) return;
            Active = false;
            exitFrame = Time.frameCount;
            Time.timeScale = savedTimeScale <= 0f ? 1f : savedTimeScale;
            cam.fieldOfView = savedFov;
            chase.enabled = true;
            chase.Snap();
            AudioListener.pause = false;
        }

        void Update()
        {
            if (!Active) return;
            // 入った同じフレームの F で、すぐ抜けてしまわないようにする
            if (Time.frameCount != enterFrame && (GameInput.PhotoPressed || GameInput.EscapePressed)) { Exit(); return; }
            float dt = Time.unscaledDeltaTime;

            // 向き：マウスのボタン（左右どちらでも）を押しながら動かす
            if (GameInput.LeftMouseHeld || GameInput.RightMouseHeld)
            {
                Vector2 d = GameInput.LookDelta;
                yaw += d.x;
                pitch = Mathf.Clamp(pitch - d.y, -85f, 85f);
            }
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);

            // 移動：W/S 前後、A/D 左右、Q/E 下上、Shift で速く
            float speed = GameInput.FastHeld ? 12f : 3.5f;
            Vector3 move = rot * new Vector3(GameInput.PhotoSide, 0f, GameInput.PhotoForward);
            if (GameInput.LookRight || GameInput.PadUpHeld) move += Vector3.up;
            if (GameInput.LookLeft || GameInput.PadDownHeld) move -= Vector3.up;
            Vector3 pos = cam.transform.position + move * speed * dt;
            Vector3 c = truck.transform.position;
            Vector3 off = pos - c;
            if (off.magnitude > MaxDistance) pos = c + off.normalized * MaxDistance;
            pos.y = Mathf.Max(pos.y, c.y + 0.25f);
            cam.transform.SetPositionAndRotation(pos, rot);

            // ズーム：ホイール
            float scroll = GameInput.Scroll;
            if (Mathf.Abs(scroll) > 0.01f) fov = Mathf.Clamp(fov - scroll * 4f, 15f, 90f);
            cam.fieldOfView = fov;

            if (GameInput.HelpPressed) showHelp = !showHelp;
            if (GameInput.ShootPressed && !hideUi) StartCoroutine(Shoot());
        }

        IEnumerator Shoot()
        {
            hideUi = true;
            yield return null;                      // 文字を消した画面を1枚描いてから
            string dir = PhotoFolder;
            string path = null;
            try
            {
                Directory.CreateDirectory(dir);
                path = Path.Combine(dir, "Dekotora_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png");
                ScreenCapture.CaptureScreenshot(path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("写真を保存できなかった: " + ex.Message);
                path = null;
            }
            yield return new WaitForEndOfFrame();
            yield return null;
            hideUi = false;
            message = path != null ? "写真を保存した：" + dir : "写真を保存できなかった";
            messageUntil = Time.unscaledTime + 4f;
        }

        void EnsureStyles()
        {
            if (sText != null) return;
            Font font = Font.CreateDynamicFontFromOSFont(
                new[] { "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS Gothic", "Hiragino Sans", "Noto Sans CJK JP" }, 24);
            sText = new GUIStyle(GUI.skin.label) { font = font, fontSize = 22, richText = true, wordWrap = true };
            sText.normal.textColor = Color.white;
            panelTex = new Texture2D(1, 1);
            panelTex.SetPixel(0, 0, new Color(0.02f, 0.02f, 0.04f, 0.7f));
            panelTex.Apply();
            sPanel = new GUIStyle(GUI.skin.box);
            sPanel.normal.background = panelTex;
        }

        void OnGUI()
        {
            if (!Active || hideUi) return;
            EnsureStyles();
            float scale = Mathf.Min(Screen.height / 1080f, Screen.width / 1760f);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float h = Screen.height / scale;

            string pattern = lights != null ? DecoLightShow.PatternNames[Mathf.Clamp(lights.Pattern, 0, DecoLightShow.PatternNames.Length - 1)] : "";
            string text = "<b>撮影モード</b>（時間停止中）　電飾：" + pattern;
            if (showHelp)
            {
                if (GameInput.PadConnected)
                    text += "\n右スティック：向き　左スティック・ZL/ZR：移動　R/L：上・下　左スティック押し込み：速く"
                          + "\n右スティック押し込み＋上下：ズーム　" + InputBindings.Help(BindAction.LightPattern, true) + "　A：撮影　X：説明を隠す　" + InputBindings.Describe(BindAction.Photo, true) + " / B：戻る";
                else
                    text += "\nマウスのボタンを押しながら動かす：向き　W/A/S/D：移動　Q/E：下・上　Shift：速く"
                          + "\nホイール：ズーム　" + InputBindings.Help(BindAction.LightPattern, false) + "　Space / Enter：撮影　Tab：説明を隠す　" + InputBindings.Describe(BindAction.Photo, false) + " / Esc：戻る";
            }
            float ph = showHelp ? 118f : 46f;
            Rect r = new Rect(24f, h - ph - 24f, 980f, ph);
            GUI.Box(r, GUIContent.none, sPanel);
            GUI.Label(new Rect(r.x + 16f, r.y + 8f, r.width - 32f, r.height - 12f), text, sText);

            if (Time.unscaledTime < messageUntil)
                GUI.Label(new Rect(24f, 24f, 1400f, 40f), message, sText);
        }

        void OnDisable()
        {
            if (Active) Exit();
        }
    }
}
