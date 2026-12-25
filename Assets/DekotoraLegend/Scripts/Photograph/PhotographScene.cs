using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Text = UnityEngine.UI.Text;
using Button = UnityEngine.UI.Button;

namespace DekotoraLegend
{
    /// <summary>
    /// 撮影走行（Drive_Photograph シーン）の進行役。桜並木のコースを自由に走り、走り終えたら撮影スタジオ（PhotoStudio）で
    /// 巻き戻して、瞬間・角度・演出を決め、愛車の 1 枚を残す。シーンは花吹雪走行（Drive_Petal）を写して作った。
    ///   ・得点・目標・時間制限・報酬・失敗は無い。日も進まない
    ///   ・大鳥居をくぐるか、一時停止の「ここで走り終えて、撮影へ」でスタジオへ。大破・横転・ガス欠でも、そこまでの走りで撮れる
    ///   ・燃料・傷・疲れは、撮影のあいだだけ満タン・無傷にし、シーンを出るときに元へ戻す
    /// スタジオはどのシーンでも使える共通の部品で、ここは「走る」所と、桜並木の瞬間・花びらを渡す所（PetalPhotoStage）だけを受け持つ。
    /// </summary>
    public class PhotographScene : MonoBehaviour
    {
        enum Phase { Driving, Paused, Studio }

        [Header("シーン")]
        [SerializeField] Camera sceneCamera;
        [SerializeField] Light mainLight;
        [SerializeField] GameObject moon;
        [SerializeField] SceneEnvironment environment;

        [Header("走行中の画面")]
        [Tooltip("撮影モード・スタジオのあいだ隠す")]
        [SerializeField] CanvasGroup hudGroup;
        [SerializeField] PetalHud hud;
        [SerializeField] UnityEngine.UI.RawImage naviMap;
        [SerializeField] Text helpText;
        [SerializeField] GameObject toast;
        [SerializeField] Text toastText;

        [Header("一時停止")]
        [SerializeField] GameObject pausePanel;
        [SerializeField] Button resumeButton;

        const float GoalSeconds = 3f;   // 大鳥居をくぐってから、スタジオへ移るまで

        MainGameManager gm;
        PlayerState state;
        CourseInfo course;
        TruckController truck;
        ChaseCamera cam;
        NaviMap navi;
        SideMirrors mirrors;
        bool mirrorsOn = true;
        TruckStyler styler;
        TruckSignals signals;
        DamageEffects effects;
        PhotoMode photo;
        PetalCourse petals;
        PetalStorm storm;
        PetalField field;
        SignPainter painter;
        ReplayRecorder recorder;
        CityLights city;

        Phase phase;
        float stuckTimer, rolledTimer, toastUntil, goalAt = -1f;
        float savedFuel, savedDamage, savedFatigue;

        // =====================================================================
        // 組み立て
        // =====================================================================
        void Awake()
        {
            gm = MainGameManager.Instance;
            state = gm.State;
            if (sceneCamera == null) sceneCamera = Camera.main;

            // 撮影のあいだだけ、満タン・無傷にする
            savedFuel = state.fuel;
            savedDamage = state.damage;
            savedFatigue = state.fatigue;
            state.fuel = state.TankLiters;
            state.damage = 0f;
            state.fatigue = 0f;

            NaviMap.ClearMapData();
            petals = PetalCourse.Build(transform);
            course = petals.Info;
            SkylineRing.Create(transform, new Color(0.035f, 0.04f, 0.085f));

            truck = TruckController.Create(transform, state.Equipped<TruckTypePart>(PartCategory.Chassis));
            truck.Incident += ShowToast;
            mirrors = SideMirrors.Create(truck.transform);

            cam = sceneCamera.GetComponent<ChaseCamera>();
            if (cam == null) cam = sceneCamera.gameObject.AddComponent<ChaseCamera>();
            RoadBeam beam = truck.GetComponentInChildren<RoadBeam>(true);
            if (beam != null) beam.LightPaleRoad();   // 花びらの積もった路面にもライトを当てる
            cam.target = truck.transform;
            cam.targetBody = truck.Body;
            cam.cam = sceneCamera;

            painter = SignPainter.Create(transform);
            painter.Custom = CustomDesign.Load();
            styler = TruckStyler.Attach(truck, painter);
            styler.Apply(gm.Look.Clone());      // スタジオで電飾の光り方を変えても、車庫の見た目は変えない
            DecoLightShow lightShow = DecoLightShow.Attach(truck, styler);
            effects = DamageEffects.Attach(truck);
            photo = PhotoMode.Attach(gameObject, cam, truck, lightShow);
            ThoughtBubbles.Hidden = () => photo.Active || phase != Phase.Driving;
            RainFX rain = RainFX.Attach(gameObject, truck, sceneCamera);
            signals = TruckSignals.Attach(truck);
            signals.SetHorn(state.Equipped<HornPart>(PartCategory.Horn));
            storm = PetalStorm.Create(transform, truck, sceneCamera);
            field = PetalField.Create(transform, petals, truck, storm);     // 枚数は使わない。走った風で花びらを舞わせるため
            recorder = ReplayRecorder.Attach(gameObject, truck, signals, effects);
            navi = NaviMap.Create(transform, course, truck.transform);
            NightVisuals.Setup(sceneCamera, truck.transform, transform, new[] { petals.Road });
            EngineAudio audio = gameObject.AddComponent<EngineAudio>();
            audio.truck = truck;
            EngineAudio.NowPlaying = n => ShowToast(n.Length > 0 ? "♪ カセット：" + n : "カセットを止めた");

            TimeOfDay.Load();
            if (environment == null) environment = SceneEnvironment.FindOrCreate(sceneCamera, mainLight, moon);
            else environment.Bind(sceneCamera, mainLight, moon);
            EnvironmentPreset preset = TimeOfDay.Preset;
            environment.Apply(preset);
            rain.SetWeather(state.weather);
            city = CityLights.Apply(transform, preset != null ? preset.cityLights : 1f, truck.transform);
            environment.Changed += p => { if (city != null) city.SetLevel(p.cityLights); };

            if (naviMap != null) naviMap.texture = navi.MapTexture;
            SetActive(pausePanel, false);
            SetActive(toast, false);
        }

        void Start()
        {
            JobDef job = JobGenerator.FirstOf(state, JobKind.Petal);    // 積み荷の重さを決めるためだけに使う（依頼は受けない）
            truck.SetParked(true);
            truck.Place(course.startPosition, course.startRotation);
            truck.ApplyLoadout(state, job, LoadBalance.Center, false);
            truck.SetParked(false);
            truck.AutoRoute = petals.AutoRoute;
            truck.AutoSpeed = course.routeSpeed;

            field.BeginRun(0);
            if (hud != null) hud.Begin(Attention.Of(state.Looks), naviMap, mirrors);
            navi.Active = true;
            phase = Phase.Driving;
            cam.mode = CameraMode.Chase;
            cam.Snap();
            recorder.Begin(MakeHeader(job), painter.Custom, new List<TrafficCar>(), false);
            ShowToast("好きなように走ろう。走り終えたら、いちばんの瞬間を選んで撮れる");
        }

        ReplayHeader MakeHeader(JobDef job)
        {
            HornPart horn = state.Equipped<HornPart>(PartCategory.Horn);
            List<string> parts = new List<string>();
            foreach (CustomPart p in state.AllEquipped) if (p != null) parts.Add(p.Id);
            return new ReplayHeader
            {
                equippedIds = parts,
                job = job.Clone(),
                look = gm.Look.Clone(),
                hornId = horn != null ? horn.Id : "",
                weather = (int)state.weather,
                timeOfDay = (int)TimeOfDay.Current,
            };
        }

        // =====================================================================
        // 進行
        // =====================================================================
        void Update()
        {
            GameInput.MenuMode = phase != Phase.Driving;
            mirrors.Visible = phase == Phase.Driving && !photo.Active && (cam.mode == CameraMode.Cabin || (mirrorsOn && hud != null && hud.cockpit != null));
            field.Running = phase == Phase.Driving && !photo.Active;
            UpdateScreen();

            if (phase == Phase.Paused)
            {
                if (GameInput.PausePressed && !SettingsPanel.BlocksBack) Resume();
                return;
            }
            if (phase != Phase.Driving) return;

            if (GameInput.PausePressed && !photo.Active) { Pause(); return; }
            if (GameInput.PhotoPressed && !photo.Active) photo.Enter();
            if (photo.Active) return;

            if (goalAt >= 0f)
            {
                if (Time.time - goalAt > GoalSeconds) OpenStudio(null);
                return;
            }
            if (GameInput.CameraPressed) cam.ToggleDriveView();
            if (GameInput.MirrorPressed)
            {
                mirrorsOn = !mirrorsOn;
                ShowToast(mirrorsOn ? "サイドミラー：表示" : "サイドミラー：非表示");
            }
            if (GameInput.AutoPressed)
            {
                truck.Autopilot = !truck.Autopilot;
                ShowToast(truck.Autopilot ? "テスト用の自動運転：ON（Pで解除）" : "自動運転：OFF");
            }

            // うまく走れなくても失敗にはせず、そこまでの走りで撮る
            const string soFar = "ここまでの走りで撮影しよう";
            if (GameInput.GiveUpPressed || state.damage >= 100f || truck.transform.position.y < -5f) { OpenStudio(soFar); return; }
            if (state.fuel <= 0f && truck.SpeedKmh < 1f) stuckTimer += Time.deltaTime; else stuckTimer = 0f;
            if (Vector3.Dot(truck.transform.up, Vector3.up) < 0.3f) rolledTimer += Time.deltaTime; else rolledTimer = 0f;
            if (stuckTimer > 4f || rolledTimer > 3f) { OpenStudio(soFar); return; }

            if (petals.Passed(truck.transform.position))
            {
                goalAt = Time.time;
                storm.Finale(course.goalPosition, petals.Path.Rotation(petals.GoalS) * Vector3.right, GoalSeconds);
                ShowToast("<color=#ff9ed8><b>大鳥居をくぐった！</b></color>　このあと、写真を撮ろう");
            }
        }

        /// <summary>走るのを終えて、撮影スタジオへ。</summary>
        void OpenStudio(string message)
        {
            if (!PhotoStudioView.Exists)
            {
                ShowToast("撮影スタジオの画面がありません（シーンツール → 共通の画面 → 撮影スタジオを作る）");
                goalAt = -1f;
                return;
            }
            recorder.Stop();
            ReplayData data = recorder.Data;
            if (!PhotoStudio.CanOpen(data))
            {
                LeaveTo(GameScenes.DrivePhotograph);    // 走り出してすぐ終えた：撮れる場面が無いので、走り直す
                return;
            }
            phase = Phase.Studio;
            field.Running = false;
            signals.ResetAll();
            navi.Active = false;
            truck.Autopilot = false;
            truck.SetParked(true);
            SetActive(pausePanel, false);
            SetActive(toast, false);
            if (hudGroup != null)
            {
                hudGroup.alpha = 0f;
                hudGroup.blocksRaycasts = false;
            }

            PhotoStage stage = new PhotoStage
            {
                camera = sceneCamera,
                truck = truck,
                data = data,
                player = new ReplayPlayer(data, truck, signals, effects),
                styler = styler,
                environment = environment,
                moments = PetalPhotoStage.Moments(petals, data),
                firstMoment = 1,
                message = message,
                retryLabel = "もう一度走る",
                leaveLabel = "車庫へ戻る",
            };
            stage.effects.Add(new PetalPhotoEffect(storm, goalAt >= 0f ? goalAt - data.clockStart : -1f, GoalSeconds));
            PhotoStudio studio = PhotoStudio.Open(transform, stage);
            studio.Retry += () => LeaveTo(GameScenes.DrivePhotograph);
            studio.Leave += () => LeaveTo(GameScenes.Garage);
        }

        void LeaveTo(string scene)
        {
            if (gm.Loading) return;
            Time.timeScale = 1f;
            enabled = false;        // 画面が切り替わるまでのあいだに、進行が動かないように
            Restore();
            gm.GoTo(scene);
        }

        /// <summary>撮影のあいだだけ変えていた燃料・傷・疲れを、元へ戻す。</summary>
        void Restore()
        {
            if (state == null) return;
            state.fuel = savedFuel;
            state.damage = savedDamage;
            state.fatigue = savedFatigue;
        }

        void Pause()
        {
            phase = Phase.Paused;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            SetActive(pausePanel, true);
            if (resumeButton != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(resumeButton.gameObject);
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            EngineAudio.NowPlaying = null;
            Restore();
        }

        // =====================================================================
        // ボタンから呼ぶ（OnClick に登録してある）
        // =====================================================================
        public void Resume()
        {
            phase = Phase.Driving;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SetActive(pausePanel, false);
        }

        /// <summary>「ここで走り終えて、撮影へ」。</summary>
        public void GiveUp()
        {
            Resume();
            OpenStudio(null);
        }

        public void QuitToTitle()
        {
            Resume();
            LeaveTo(GameScenes.Title);
        }

        public void BackToGarage()
        {
            Resume();
            LeaveTo(GameScenes.Garage);
        }

        // =====================================================================
        // 画面
        // =====================================================================
        void UpdateScreen()
        {
            bool driving = phase != Phase.Studio;
            if (hudGroup != null) hudGroup.alpha = driving && !photo.Active ? 1f : 0f;
            if (toast != null && toast.activeSelf && Time.unscaledTime > toastUntil) toast.SetActive(false);
            if (!driving) return;
            if (hud != null)
            {
                float kmh = truck.SpeedKmh, remain = petals.Remain(truck.transform.position);
                if (hud.cockpit != null)
                {
                    hud.cockpit.Show(truck, state, signals, cam.mode == CameraMode.Cabin, mirrorsOn);
                    hud.cockpit.Hint(kmh < PetalRules.WeakKmh ? "そっと舞う" : kmh < PetalRules.StrongKmh ? "よく舞う" : "花吹雪！", new Color(1f, 0.7f, 0.86f));
                }
                if (hud.goalDistanceText != null)
                    hud.goalDistanceText.text = remain > 0f ? "大鳥居まで " + remain.ToString("N0") + "m" : "<color=#ff9ed8>ゴール！</color>";
            }
            if (helpText != null) helpText.text = DriveScene.DriveHelp(GameInput.PadConnected);
        }

        void ShowToast(string message)
        {
            if (toast == null) return;
            if (toastText != null) toastText.text = message;
            toast.SetActive(true);
            toastUntil = Time.unscaledTime + 3.5f;
        }

        static void SetActive(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }
    }
}
