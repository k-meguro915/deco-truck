using UnityEngine;
using UnityEngine.EventSystems;
using Text = UnityEngine.UI.Text;
using Button = UnityEngine.UI.Button;

namespace DekotoraLegend
{
    /// <summary>
    /// 花吹雪走行（Drive_Petal シーン）の進行役。依頼の上では「デコトラ雑誌の掲載」。祭りの後の川沿いの桜並木を走り、
    /// 道に積もった花びらを何枚舞わせられるかを競う。コースの数か所で写真を撮り、結果の画面に雑誌の誌面として並べる。
    ///   ・コースは PetalCourse（祭り会場から大鳥居までの 1 本道）、枚数の数え方は PetalField、舞う絵は PetalStorm、撮影は PetalPhotos、決まりは PetalRules
    ///   ・大鳥居をくぐったらゴール。少し流してから、舞わせた枚数で精算する（上限は無い）
    ///   ・ゴールの前に時間になったら、その時の枚数で精算する
    ///   ・断念・大破・横転・ガス欠・コースの外へ落ちたら中止
    /// 画面は「シーンツール → 花吹雪走行 → シーンと UI を作る」で作る。
    /// 依頼を受けずにこのシーンから再生したときは、花吹雪走行の依頼で走る（動作確認用）。
    /// </summary>
    public class PetalScene : MonoBehaviour
    {
        enum Phase { Driving, Paused, Result }

        [Header("シーン")]
        [SerializeField] Camera sceneCamera;
        [SerializeField] Light mainLight;
        [SerializeField] GameObject moon;
        [SerializeField] SceneEnvironment environment;

        [Header("走行中の画面")]
        [Tooltip("撮影モード・結果のあいだ隠す")]
        [SerializeField] CanvasGroup hudGroup;
        [SerializeField] PetalHud hud;
        [SerializeField] UnityEngine.UI.RawImage naviMap;
        [SerializeField] Text helpText;
        [SerializeField] GameObject toast;
        [SerializeField] Text toastText;

        [Header("一時停止")]
        [SerializeField] GameObject pausePanel;
        [SerializeField] Button resumeButton;

        [Header("結果")]
        [SerializeField] GameObject resultPanel;
        [SerializeField] Text resultTitleText;
        [SerializeField] Text resultCountText;
        [SerializeField] Text resultLinesText;
        [SerializeField] Text resultMoneyText;
        [SerializeField] Button resultBackButton;
        [Tooltip("雑誌の誌面（撮った写真）")]
        [SerializeField] PetalPage resultPage;

        MainGameManager gm;
        PlayerState state;
        JobDef job;
        CourseInfo course;
        TruckController truck;
        ChaseCamera cam;
        NaviMap navi;
        SideMirrors mirrors;
        bool mirrorsOn = true;
        TruckStyler styler;
        TruckSignals signals;
        PhotoMode photo;
        PetalCourse petals;
        PetalStorm storm;
        PetalField field;
        PetalPhotos press;
        Attention attention;
        CityLights city;

        Phase phase;
        float elapsed, stuckTimer, rolledTimer, toastUntil;
        JobSettlement result;
        float goalAt = -1f;   // 大鳥居をくぐった時刻。それまでは -1
        const float GoalSeconds = 3f;   // くぐってから結果を出すまで（走ったまま花吹雪を見る）
        int shownRank;   // 達成の知らせを出した段階

        // =====================================================================
        // 組み立て
        // =====================================================================
        void Awake()
        {
            gm = MainGameManager.Instance;
            state = gm.State;
            job = gm.Job;
            if (sceneCamera == null) sceneCamera = Camera.main;
            if (hud == null)
                Debug.LogWarning("[PetalScene] 花吹雪走行の UI がありません。「シーンツール → 花吹雪走行 → シーンと UI を作る」で作ってください。");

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

            SignPainter painter = SignPainter.Create(transform);
            painter.Custom = CustomDesign.Load();
            styler = TruckStyler.Attach(truck, painter);
            styler.Apply(gm.Look);
            DecoLightShow lightShow = DecoLightShow.Attach(truck, styler);
            DamageEffects.Attach(truck);
            photo = PhotoMode.Attach(gameObject, cam, truck, lightShow);
            ThoughtBubbles.Hidden = () => photo.Active || phase != Phase.Driving;
            RainFX rain = RainFX.Attach(gameObject, truck, sceneCamera);
            signals = TruckSignals.Attach(truck);
            signals.SetHorn(state.Equipped<HornPart>(PartCategory.Horn));
            storm = PetalStorm.Create(transform, truck, sceneCamera);
            field = PetalField.Create(transform, petals, truck, storm);
            press = PetalPhotos.Create(transform, petals, truck, cam, sceneCamera);
            navi = NaviMap.Create(transform, course, truck.transform);   // ゴールまでの道筋と印を出す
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
            SetActive(resultPanel, false);
            SetActive(toast, false);
        }

        void Start()
        {
            if (job == null || job.kind != JobKind.Petal)
            {
                // Garage を通らずに再生したとき（動作確認用）
                job = JobGenerator.FirstOf(state, JobKind.Petal);
                gm.AcceptJob(job, LoadBalance.Center, false);
            }
            if (gm.Strapped) state.money -= Tuning.StrapPrice;

            truck.SetParked(true);
            truck.Place(course.startPosition, course.startRotation);
            truck.ApplyLoadout(state, job, gm.Balance, gm.Strapped);
            truck.SetParked(false);
            truck.AutoRoute = petals.AutoRoute;
            truck.AutoSpeed = course.routeSpeed;

            attention = Attention.Of(state.Looks);
            field.BeginRun(attention.level);
            if (hud != null) hud.Begin(attention, naviMap, mirrors);
            navi.Active = true;
            phase = Phase.Driving;
            cam.mode = CameraMode.Chase;
            cam.Snap();
            ShowToast("カーブをきれいに抜けて、速さで花びらを舞わせよう！");
            Debug.Log("[PetalScene] ゴールまで " + petals.Remain(truck.transform.position).ToString("F0") + "m・目標 " + PetalRules.GoalList(job.viewerGoal) + "・注目度 " + attention.level);
        }

        // =====================================================================
        // 進行
        // =====================================================================
        void Update()
        {
            GameInput.MenuMode = phase != Phase.Driving;
            mirrors.Visible = phase == Phase.Driving && !photo.Active && (cam.mode == CameraMode.Cabin || (mirrorsOn && hud != null && hud.cockpit != null));
            field.Running = phase == Phase.Driving && !photo.Active && goalAt < 0f;
            UpdateScreen();

            if (phase == Phase.Paused)
            {
                if (GameInput.PausePressed && !SettingsPanel.BlocksBack) Resume();
                return;
            }
            if (phase != Phase.Driving) return;

            if (GameInput.PausePressed && !photo.Active) { Pause(); return; }
            if (GameInput.LightPatternPressed) CycleLightPattern();
            if (GameInput.PhotoPressed && !photo.Active) photo.Enter();
            if (photo.Active) return;

            press.Step(field.Count);     // 撮影は黙って行う（写真は結果の画面で見る）

            if (goalAt >= 0f)
            {
                // ゴールのあと：点も時間も止めて、少し走らせてから結果へ
                if (Time.time - goalAt > GoalSeconds)
                {
                    press.EnsureGoal(field.Count);
                    Finish(PetalSettlement.Done(state, job, field, elapsed, true));
                }
                return;
            }
            elapsed += Time.deltaTime;
            state.fatigue = Mathf.Min(100f, state.fatigue + Tuning.FatiguePerSecond * Time.deltaTime);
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

            if (GameInput.GiveUpPressed) { Fail("雑誌の撮影を断念した"); return; }
            if (state.damage >= 100f) { Fail("車両が大破した"); return; }
            if (state.fuel <= 0f && truck.SpeedKmh < 1f) stuckTimer += Time.deltaTime; else stuckTimer = 0f;
            if (stuckTimer > 4f) { Fail("ガス欠で立ち往生した"); return; }
            if (Vector3.Dot(truck.transform.up, Vector3.up) < 0.3f) rolledTimer += Time.deltaTime; else rolledTimer = 0f;
            if (rolledTimer > 3f) { Fail("横転してしまった"); return; }

            if (truck.transform.position.y < -5f) { Fail("コースの外へ落ちてしまった"); return; }

            if (petals.Passed(truck.transform.position))
            {
                goalAt = Time.time;
                storm.Finale(course.goalPosition, petals.Path.Rotation(petals.GoalS) * Vector3.right, GoalSeconds);
                ShowToast("<color=#ff9ed8><b>ゴール！</b></color>　大鳥居をくぐった");
                return;
            }
            if (elapsed >= job.timeLimitSec)
                Finish(PetalSettlement.Done(state, job, field, elapsed, false));
        }

        void Fail(string reason) { Finish(PetalSettlement.Failed(state, job, reason)); }

        void Finish(JobSettlement r)
        {
            result = r;
            gm.LastResult = r;
            phase = Phase.Result;
            field.Running = false;
            signals.ResetAll();
            navi.Active = false;
            truck.Autopilot = false;
            truck.SetParked(true);
            cam.mode = CameraMode.Orbit;
            ShowResult();
        }

        void Pause()
        {
            phase = Phase.Paused;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            SetActive(pausePanel, true);
            Select(resumeButton);
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            EngineAudio.NowPlaying = null;
        }

        void CycleLightPattern()
        {
            TruckLook cur = styler.Current;
            if (cur == null) return;
            int p = (cur.lightPattern + 1) % DecoLightShow.PatternNames.Length;
            cur.lightPattern = p;
            gm.Look.lightPattern = p;
            gm.Look.Save();
            ShowToast("電飾：" + DecoLightShow.PatternNames[p]);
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

        public void GiveUp()
        {
            Resume();
            Fail("雑誌の撮影を断念した");
        }

        public void QuitToTitle()
        {
            Resume();
            Fail("雑誌の撮影を断念した");
            gm.ClearJob();
            gm.GoTo(GameScenes.Title);
        }

        public void BackToGarage()
        {
            gm.ClearJob();
            gm.NextNight();
            gm.GoTo(GameScenes.Garage);
        }

        // =====================================================================
        // 画面
        // =====================================================================
        void UpdateScreen()
        {
            bool driving = phase != Phase.Result;
            if (hudGroup != null) hudGroup.alpha = driving && !photo.Active ? 1f : 0f;
            if (toast != null && toast.activeSelf && (Time.time > toastUntil || !driving)) toast.SetActive(false);
            if (!driving) return;
            int count = field.Count;
            int rank = PromoRules.Rank(job.viewerGoal, count);
            if (rank > shownRank)
            {
                shownRank = rank;
                ShowToast("<color=" + PromoRules.RankColor(rank) + "><b>" + PetalRules.Title(rank) + "</b></color>　" + PromoRules.Goal(job.viewerGoal, rank).ToString("N0") + "枚 舞わせた");
            }
            if (hud != null && hud.cockpit != null) hud.cockpit.Show(truck, state, signals, cam.mode == CameraMode.Cabin, mirrorsOn);
            if (hud != null)
                hud.Show(count, job.viewerGoal, field, job.timeLimitSec - elapsed, truck.SpeedKmh, petals.Remain(truck.transform.position));
            if (helpText != null) helpText.text = DriveScene.DriveHelp(GameInput.PadConnected);
        }

        void ShowResult()
        {
            SetActive(pausePanel, false);
            SetActive(resultPanel, true);
            int rank = PromoRules.Rank(job.viewerGoal, field.Count);
            if (resultTitleText != null)
                resultTitleText.text = "<color=" + (result.delivered ? PromoRules.RankColor(rank) : "#ccd1e0") + ">" + result.title + "</color>";
            if (resultCountText != null)
                resultCountText.text = "舞わせた花びら　<size=72><b>" + field.Count.ToString("N0") + "</b></size>枚";
            if (resultLinesText != null) resultLinesText.text = string.Join("\n", result.Lines);
            if (resultMoneyText != null)
                resultMoneyText.text = "所持金　" + FlowUI.Yen(state.money) + "　／　信頼　" + state.trust + "　／　人気　" + state.Popularity;
            if (resultPage != null)
                resultPage.Show(press.Shots, result.delivered ? PetalRules.Placement(rank) : "", result.delivered ? PetalRules.Headline(rank) : "桜の夜は、まだ続く。", resultBackButton);
            else
            {
                Debug.LogWarning("[PetalScene] 写真の誌面がありません。「シーンツール → 花吹雪走行 → シーンと UI を作る」を実行してください。");
                Select(resultBackButton);
            }
        }

        void ShowToast(string message)
        {
            if (toast == null) return;
            if (toastText != null) toastText.text = message;
            toast.SetActive(true);
            toastUntil = Time.time + 3.5f;
        }

        static void SetActive(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }

        static void Select(Button b)
        {
            if (b != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(b.gameObject);
        }
    }
}
