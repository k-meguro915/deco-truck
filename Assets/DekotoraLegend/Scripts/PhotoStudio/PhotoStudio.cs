using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Button = UnityEngine.UI.Button;

namespace DekotoraLegend
{
    /// <summary>
    /// 撮影スタジオ（どのシーンからでも使える共通の部品）：走った記録を巻き戻して瞬間を選び、カメラと演出を決めて、1 枚の写真に残す。
    ///
    /// 使い方：
    ///   1. ReplayRecorder で走りを記録する
    ///   2. PhotoStage に、カメラ・トラック・記録と、あれば「おすすめの瞬間」「場所ごとの演出」を入れて PhotoStudio.Open
    ///   3. Retry / Leave で次の動きを決める。同じシーンに戻るときは Close（カメラ・時間・電飾・時間帯を、開く前に戻す）。
    ///      別のシーンへ移るときは、そのまま移ってよい
    /// 自分の画面（速度計など）は、開く前に使う側で隠しておく。
    ///
    /// 止めているあいだは Time.timeScale を 0 にし、トラックは ReplayPlayer、演出は IPhotoEffect.Rebuild がその瞬間の形に置く。
    /// カメラは PhotoRig、仕上げは PhotoLook、保存は PhotoFile、画面の部品は PhotoStudioView。
    /// </summary>
    [DefaultExecutionOrder(110)]    // トラックを置いて、ほかのカメラの処理が終わったあとに、カメラを置く
    public class PhotoStudio : MonoBehaviour
    {
        // ---- 調整 ----
        static readonly string[] FrameNames = { "画面のまま", "横 16:9", "正方形 1:1", "縦 4:5", "縦 9:16" };
        static readonly float[] FrameAspects = { 0f, 16f / 9f, 1f, 0.8f, 9f / 16f };
        const float SettleSeconds = 0.12f;  // 時間・カメラを動かし終えてから、演出を置き直すまで
        const float StepSeconds = 0.1f;     // 時間の前後ボタンで動く長さ
        const float MessageSeconds = 3.5f;

        PhotoStage stage;
        PhotoStudioView view;
        PhotoRig rig;
        PhotoLook look;
        readonly List<PhotoStudioView.Row> effectRows = new List<PhotoStudioView.Row>();
        readonly float[] values = new float[PhotoStudioView.Specs.Length];
        int frame;

        float changedAt, meterAt, messageUntil;
        bool timeDirty, cameraDirty, meterDirty;
        bool saving, hidden, opened;
        Texture2D savedTexture;

        // 開く前の様子（Close で戻す）
        ChaseCamera chase;
        CameraMode chaseMode;
        bool menuBefore;
        float timeScaleBefore, fovBefore;
        TimeOfDay.Mode timeBefore;
        int lightsBefore;

        /// <summary>「もう一度」「終わる」のボタン。</summary>
        public event Action Retry, Leave;
        /// <summary>写真を保存したとき（ファイルの場所）。</summary>
        public event Action<string> Saved;

        /// <summary>開けるか（画面のプレハブがあり、記録に撮れる長さがあるか）。</summary>
        public static bool CanOpen(ReplayData data)
        {
            if (!PhotoStudioView.Exists)
            {
                Debug.LogWarning("[PhotoStudio] 画面のプレハブ（Resources/" + PhotoStudioView.ResourcePath + "）がありません。"
                    + "「シーンツール → 共通の画面 → 撮影スタジオを作る」で作れます。");
                return false;
            }
            return data != null && data.Playable;
        }

        /// <summary>撮影スタジオを開く。開けないときは null（先に CanOpen で確かめる）。</summary>
        public static PhotoStudio Open(Transform parent, PhotoStage stage)
        {
            if (!CanOpen(stage.data)) return null;
            GameObject go = new GameObject("PhotoStudio");
            go.transform.SetParent(parent, false);
            PhotoStudio s = go.AddComponent<PhotoStudio>();
            s.stage = stage;
            s.Begin();
            return s;
        }

        void Begin()
        {
            menuBefore = GameInput.MenuMode;
            timeScaleBefore = Time.timeScale;
            timeBefore = TimeOfDay.Current;
            fovBefore = stage.camera.fieldOfView;
            if (HasLights) lightsBefore = stage.styler.Current.lightPattern;
            chase = stage.camera.GetComponent<ChaseCamera>();
            if (chase != null)
            {
                chaseMode = chase.mode;
                chase.ShowExterior();       // 運転席の視点で隠していた屋根の飾りやガラスを戻す
                chase.mode = CameraMode.Chase;
                chase.enabled = false;
            }
            opened = true;
            GameInput.MenuMode = true;

            view = PhotoStudioView.Create(transform);
            rig = new PhotoRig(stage.camera, stage.truck);
            look = PhotoLook.Create(transform, stage.camera, stage.truck);
            for (int i = 0; i < values.Length; i++) values[i] = PhotoStudioView.Specs[i].start;
            Wire();
            RefreshLabels();
            view.ShowFrame(FrameAspects[frame]);

            stage.player.Begin();
            Pause();
            int first = Mathf.Min(stage.firstMoment, stage.moments.Count - 1);
            while (first >= 0 && stage.moments[first].time < 0f) first--;
            if (first >= 0) PickMoment(first);
            else { SeekTo(stage.data.Duration); PickAngle(0); }
            Select(view.save);
            if (stage.message != null) Say(stage.message);
        }

        /// <summary>スタジオを閉じて、開く前の様子に戻す（トラックは、走り終えた所に戻る）。</summary>
        public void Close()
        {
            if (!opened) return;
            stage.player.End();
            if (HasLights) stage.styler.Current.lightPattern = lightsBefore;
            stage.camera.fieldOfView = fovBefore;
            if (chase != null)
            {
                chase.mode = chaseMode;
                chase.enabled = true;
            }
            bool changedTime = TimeOfDay.Current != timeBefore;
            RestoreGlobals();
            Time.timeScale = timeScaleBefore;
            GameInput.MenuMode = menuBefore;
            if (changedTime && stage.environment != null) stage.environment.Apply(TimeOfDay.Preset);
            Destroy(gameObject);
        }

        /// <summary>シーンをまたいで残るものを戻す。</summary>
        void RestoreGlobals()
        {
            if (!opened) return;
            opened = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            TimeOfDay.Current = timeBefore;
            TrafficSignal.ClockOverride = float.NaN;
        }

        void OnDestroy()
        {
            RestoreGlobals();
            if (savedTexture != null) Destroy(savedTexture);
        }

        // =====================================================================
        // 画面とのつなぎ
        // =====================================================================
        bool HasLights { get { return stage.styler != null && stage.styler.Current != null; } }

        void Wire()
        {
            view.time.minValue = 0f;
            view.time.maxValue = stage.data.Duration;
            view.time.onValueChanged.AddListener(t => { Pause(); SeekTo(t); });
            view.play.onClick.AddListener(TogglePlay);
            view.back.onClick.AddListener(() => { Pause(); SeekTo(stage.player.Time - StepSeconds); });
            view.forward.onClick.AddListener(() => { Pause(); SeekTo(stage.player.Time + StepSeconds); });

            view.momentTemplate.gameObject.SetActive(false);
            view.momentRow.SetActive(stage.moments.Count > 0);
            for (int i = 0; i < stage.moments.Count; i++)
            {
                int k = i;
                Button b = view.AddMoment(stage.moments[i].name);
                b.onClick.AddListener(() => PickMoment(k));
                UiLock.Set(b, stage.moments[i].time < 0f);     // そこまで走っていない
            }
            for (int i = 0; i < view.angles.Length; i++)
            {
                int k = i;
                view.angles[i].onClick.AddListener(() => PickAngle(k));
            }

            view.effectTemplate.root.SetActive(false);
            foreach (IPhotoEffect effect in stage.effects)
            {
                IPhotoEffect e = effect;
                PhotoStudioView.Row row = view.AddEffectRow();
                row.label.text = e.Name;
                row.slider.minValue = 0f;
                row.slider.maxValue = 2f;
                row.slider.onValueChanged.AddListener(v =>
                {
                    e.Amount = v;
                    row.value.text = Percent(v);
                    TouchTime();
                });
                effectRows.Add(row);
            }
            for (int i = 0; i < view.rows.Length; i++)
            {
                StudioValue key = (StudioValue)i;
                view.rows[i].slider.minValue = PhotoStudioView.Specs[i].min;
                view.rows[i].slider.maxValue = PhotoStudioView.Specs[i].max;
                view.rows[i].slider.onValueChanged.AddListener(v => Change(key, v));
            }

            view.lights.gameObject.SetActive(HasLights);
            view.lights.onClick.AddListener(NextLights);
            view.daytime.gameObject.SetActive(stage.environment != null);
            view.daytime.onClick.AddListener(NextDaytime);
            view.frame.onClick.AddListener(() =>
            {
                frame = (frame + 1) % FrameAspects.Length;
                view.ShowFrame(FrameAspects[frame]);
                RefreshLabels();
            });
            view.reset.onClick.AddListener(ResetValues);
            view.save.onClick.AddListener(() => { if (!saving) StartCoroutine(Save()); });
            view.retry.gameObject.SetActive(stage.retryLabel != null);
            view.retryText.text = stage.retryLabel;
            view.retry.onClick.AddListener(() => { if (!saving && Retry != null) Retry(); });
            view.leave.gameObject.SetActive(stage.leaveLabel != null);
            view.leaveText.text = stage.leaveLabel;
            view.leave.onClick.AddListener(() => { if (!saving && Leave != null) Leave(); });
        }

        void RefreshLabels()
        {
            for (int i = 0; i < effectRows.Count; i++)
            {
                effectRows[i].slider.SetValueWithoutNotify(stage.effects[i].Amount);
                effectRows[i].value.text = Percent(stage.effects[i].Amount);
            }
            for (int i = 0; i < view.rows.Length; i++)
            {
                view.rows[i].slider.SetValueWithoutNotify(values[i]);
                view.rows[i].value.text = Format((StudioValue)i, values[i]);
            }
            if (HasLights)
                view.lightsText.text = "電飾：" + DecoLightShow.PatternNames[Mathf.Clamp(stage.styler.Current.lightPattern, 0, DecoLightShow.PatternNames.Length - 1)];
            view.daytimeText.text = "時間帯：" + TimeOfDay.Names[(int)TimeOfDay.Current];
            view.frameText.text = "写真の形：" + FrameNames[frame];
        }

        static string Percent(float v) { return Mathf.RoundToInt(v * 100f) + "%"; }

        static string Format(StudioValue key, float v)
        {
            switch (key)
            {
                case StudioValue.Bright: return (v > 0.005f ? "+" : "") + v.ToString("F1");
                case StudioValue.Zoom:
                case StudioValue.Roll: return v.ToString("F0") + "°";
                case StudioValue.Glow: return Percent(v / PhotoStudioView.Specs[(int)key].max);
                default: return Percent(v);
            }
        }

        float Value(StudioValue key) { return values[(int)key]; }

        void Change(StudioValue key, float v)
        {
            values[(int)key] = v;
            view.rows[(int)key].value.text = Format(key, v);
            if (key == StudioValue.Zoom) { rig.Fov = v; TouchCamera(); }
            if (key == StudioValue.Roll) rig.Roll = v;
            if (key == StudioValue.Flash) TouchMeter();
        }

        void SetValue(StudioValue key, float v)
        {
            PhotoStudioView.Spec s = PhotoStudioView.Specs[(int)key];
            v = Mathf.Clamp(v, s.min, s.max);
            view.rows[(int)key].slider.SetValueWithoutNotify(v);
            Change(key, v);
        }

        void ResetValues()
        {
            foreach (PhotoStudioView.Row r in effectRows) r.slider.value = 1f;
            for (int i = 0; i < values.Length; i++)
                if (i != (int)StudioValue.Zoom) SetValue((StudioValue)i, PhotoStudioView.Specs[i].start);   // 画角は、選んだ瞬間・角度の構図なので残す
        }

        /// <summary>電飾の光り方（この撮影だけ）。</summary>
        void NextLights()
        {
            stage.styler.Current.lightPattern = (stage.styler.Current.lightPattern + 1) % DecoLightShow.PatternNames.Length;
            RefreshLabels();
        }

        /// <summary>時間帯（この撮影だけ。保存はしない）。</summary>
        void NextDaytime()
        {
            TimeOfDay.Current = (TimeOfDay.Mode)(((int)TimeOfDay.Current + 1) % TimeOfDay.Names.Length);
            stage.environment.Apply(TimeOfDay.Preset);
            TouchMeter();
            RefreshLabels();
        }

        void Say(string message)
        {
            view.messageText.text = message;
            view.messageBox.SetActive(true);
            messageUntil = Time.unscaledTime + MessageSeconds;
        }

        // =====================================================================
        // 時間・瞬間・角度
        // =====================================================================
        void Pause()
        {
            if (stage.player.Playing) TouchCamera();      // 演出は、止めた瞬間の形のまま残す
            stage.player.Playing = false;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            view.playText.text = "再生";
        }

        void TogglePlay()
        {
            if (stage.player.Playing) { Pause(); return; }
            if (stage.player.Time >= stage.data.Duration - 0.05f) stage.player.Seek(0f);
            stage.player.Playing = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            view.playText.text = "停止";
        }

        void SeekTo(float t)
        {
            stage.player.Seek(t);
            TouchTime();
        }

        void PickMoment(int i)
        {
            PhotoMoment m = stage.moments[i];
            Pause();
            SeekTo(m.time);
            List<Vector3> points = PhotoLens.TruckPoints(stage.truck);
            if (m.include != null) points.AddRange(m.include);
            PhotoLens.Frame(stage.camera, m.eye, points, m.margin);
            rig.TakeView();
            SetValue(StudioValue.Zoom, rig.Fov);
            SetValue(StudioValue.Roll, 0f);
        }

        void PickAngle(int i)
        {
            rig.SetAngle(i);
            SetValue(StudioValue.Zoom, PhotoStudioView.Specs[(int)StudioValue.Zoom].start);
        }

        // =====================================================================
        // 毎フレーム
        // =====================================================================
        void TouchTime() { timeDirty = true; TouchCamera(); }
        void TouchCamera() { cameraDirty = true; TouchMeter(); }
        void TouchMeter() { meterDirty = true; changedAt = Time.unscaledTime; }

        void LateUpdate()
        {
            if (!opened) return;
            ReplayPlayer player = stage.player;
            bool wasPlaying = player.Playing;
            player.Tick(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            if (wasPlaying)
            {
                foreach (IPhotoEffect e in stage.effects) e.Step(stage.data, player.Time, Time.deltaTime);
                if (!player.Playing) { Pause(); TouchCamera(); }    // 最後まで来た
            }
            view.time.SetValueWithoutNotify(player.Time);
            view.timeText.text = FlowUI.Time(player.Time) + " / " + FlowUI.Time(player.Duration);
            if (view.messageBox.activeSelf && Time.unscaledTime > messageUntil) view.messageBox.SetActive(false);

            if (!saving)
            {
                if (GameInput.ViewTogglePressed) Hide(!hidden);
                bool overUi = !hidden && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (rig.Move(overUi)) TouchCamera();
            }
            rig.Place();
            look.Apply(Value(StudioValue.Bright), Value(StudioValue.Glow), Value(StudioValue.Blur), Value(StudioValue.Flash), rig.Focus);
            Refresh();
        }

        /// <summary>動かし終えたら、演出を置き直して、明るさを測り直す（再生中は、明るさだけ、ときどき）。</summary>
        void Refresh()
        {
            float now = Time.unscaledTime;
            if (stage.player.Playing)
            {
                if (now - meterAt > 0.5f) { meterAt = now; look.Meter(); }
                return;
            }
            if (now - changedAt <= SettleSeconds) return;
            if (timeDirty) foreach (IPhotoEffect e in stage.effects) e.Rebuild(stage.data, stage.player.Time);
            if (cameraDirty) foreach (IPhotoEffect e in stage.effects) e.CameraMoved();
            if (meterDirty) { meterAt = now; look.Meter(); }
            timeDirty = cameraDirty = meterDirty = false;
        }

        void Hide(bool on)
        {
            hidden = on;
            view.group.alpha = on ? 0f : 1f;
            view.group.interactable = view.group.blocksRaycasts = !on;
            if (!on) Select(view.save);
        }

        // =====================================================================
        // 保存
        // =====================================================================
        IEnumerator Save()
        {
            saving = true;
            Pause();
            Hide(true);
            // どのシーンの画面も写真に入らないように、出ている画面をまとめて消しておく
            List<Canvas> screens = new List<Canvas>();
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isRootCanvas && c.enabled && c.renderMode != RenderMode.WorldSpace) { c.enabled = false; screens.Add(c); }

            // 演出と明るさが落ち着き、輪郭のちらつき止め（TAA）が効くまで待つ
            float until = Time.unscaledTime + 1.5f;
            while ((timeDirty || cameraDirty || meterDirty || !look.Settled) && Time.unscaledTime < until) yield return null;
            for (int i = 0; i < 12; i++) yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();

            foreach (Canvas c in screens) if (c != null) c.enabled = true;
            Texture2D photo = PhotoFile.Crop(shot, FrameAspects[frame]);
            Destroy(shot);
            string error, path = PhotoFile.Save(photo, out error);
            saving = false;
            Hide(false);
            if (path == null)
            {
                Destroy(photo);
                Say("写真を保存できなかった：" + error);
                yield break;
            }
            if (savedTexture != null) Destroy(savedTexture);
            savedTexture = photo;
            view.savedPhoto.texture = photo;
            view.savedFitter.aspectRatio = (float)photo.width / photo.height;
            view.savedText.text = "保存した　" + photo.width + "×" + photo.height;
            view.savedBox.SetActive(true);
            Say("写真を保存した：ピクチャ／デコトラ・レジェンド");
            if (Saved != null) Saved(path);
        }

        static void Select(Button b)
        {
            if (b != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(b.gameObject);
        }
    }
}
