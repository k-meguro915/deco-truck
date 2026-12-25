using UnityEngine;
using UnityEngine.EventSystems;
using Text = UnityEngine.UI.Text;
using Button = UnityEngine.UI.Button;

namespace DekotoraLegend
{
    /// <summary>
    /// 宣伝走行（Drive_Promo シーン）の進行役。評判で受けられる変わった依頼で、荷物は届けず、
    /// 決まった時間のあいだ町を自由に走り、何人に見てもらえるかを競う。人の多い場所（PromoTown）を覚えて回るほど稼げる。
    /// 町・トラック・カメラ・空の部品は配送（DriveScene）と同じ物を使うが、進め方・画面・精算は別に持つ。
    ///   ・時間は出発から数え、時間になったら、その時の人数で精算する（報酬に上限は無い）
    ///   ・地図は出すが、道順・行き先の案内は出さない
    ///   ・断念・大破・横転・ガス欠・町の外へ落ちたら失敗
    /// 画面は「シーンツール → 宣伝走行 → シーンと UI を作る」で作る。
    /// 依頼を受けずにこのシーンから再生したときは、宣伝走行の依頼で走る（動作確認用）。
    /// </summary>
    public class PromoScene : MonoBehaviour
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
        [SerializeField] PromoHud hud;
        [SerializeField] UnityEngine.UI.RawImage naviMap;
        [Tooltip("前の版の画面にある、曲がり角の案内（今は使わないので隠す）")]
        [SerializeField] GameObject cuePanel;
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
        AttentionReactions reactions;
        PromoCrowd crowd;
        PromoEffects effects;
        CityLights city;

        Phase phase;
        float elapsed, stuckTimer, rolledTimer, toastUntil;
        JobSettlement result;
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
                Debug.LogWarning("[PromoScene] 宣伝走行の UI がありません。「シーンツール → 宣伝走行 → シーンと UI を作る」で作ってください。");

            NaviMap.ClearMapData();
            course = CourseBuilder.Build(transform);
            PromoCourse.Apply(course);
            SkylineRing.Create(transform, new Color(0.035f, 0.04f, 0.085f));

            truck = TruckController.Create(transform, state.Equipped<TruckTypePart>(PartCategory.Chassis));
            TrafficCar.Player = truck.Body;
            truck.Incident += ShowToast;
            mirrors = SideMirrors.Create(truck.transform);

            cam = sceneCamera.GetComponent<ChaseCamera>();
            if (cam == null) cam = sceneCamera.gameObject.AddComponent<ChaseCamera>();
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
            reactions = truck.gameObject.AddComponent<AttentionReactions>();
            reactions.truck = truck;
            reactions.signals = signals;
            reactions.Course = () => course;
            reactions.Running = () => phase == Phase.Driving && !photo.Active;

            crowd = PromoCrowd.Create(transform, course, truck);
            if (hud != null && hud.countText != null)
            {
                effects = PromoEffects.Create((RectTransform)hud.transform, hud.countText.rectTransform, sceneCamera);
                crowd.Noticed = effects.Play;
            }
            navi = NaviMap.Create(transform, course, truck.transform, false);   // 地図だけ。道順は出さない
            NightVisuals.Setup(sceneCamera, truck.transform, transform, CourseBuilder.RoadMaterials);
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
            SetActive(cuePanel, false);
        }

        void Start()
        {
            if (job == null || job.kind != JobKind.Promo)
            {
                // Garage を通らずに再生したとき（動作確認用）
                job = JobGenerator.FirstOf(state, JobKind.Promo);
                gm.AcceptJob(job, LoadBalance.Center, false);
            }
            if (gm.Strapped) state.money -= Tuning.StrapPrice;

            truck.SetParked(true);
            truck.Place(course.startPosition, course.startRotation);
            truck.ApplyLoadout(state, job, gm.Balance, gm.Strapped);
            course.StartTraffic();
            truck.SetParked(false);
            truck.AutoRoute = course.route;
            truck.AutoSpeed = course.routeSpeed;
            truck.AutoStopIndex = course.routeStopIndex;
            truck.AutoStopSignal = course.routeStopSignal;
            truck.AutoStopAxis = course.routeStopAxis;

            reactions.BeginRun(state.Looks);
            crowd.BeginRun(reactions.Level.level);
            if (hud != null) hud.Begin(reactions.Level, BrandCatalog.Of(job), mirrors);
            navi.Active = true;
            phase = Phase.Driving;
            cam.mode = CameraMode.Chase;
            cam.Snap();
            ShowToast("人の多い場所を回って、" + FlowUI.Time(job.timeLimitSec) + " でできるだけ大勢に見てもらおう！");
            Debug.Log("[PromoScene] 沿道の人 " + crowd.Total + " 人・目標 " + PromoRules.GoalList(job.viewerGoal) + "・注目度 " + reactions.Level.level);
        }

        // =====================================================================
        // 進行
        // =====================================================================
        void Update()
        {
            GameInput.MenuMode = phase != Phase.Driving;
            mirrors.Visible = phase == Phase.Driving && !photo.Active && (cam.mode == CameraMode.Cabin || (mirrorsOn && hud != null && hud.cockpit != null));
            crowd.Running = phase == Phase.Driving && !photo.Active;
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

            if (GameInput.GiveUpPressed) { Fail("宣伝走行を断念した"); return; }
            if (state.damage >= 100f) { Fail("車両が大破した"); return; }
            if (state.fuel <= 0f && truck.SpeedKmh < 1f) stuckTimer += Time.deltaTime; else stuckTimer = 0f;
            if (stuckTimer > 4f) { Fail("ガス欠で立ち往生した"); return; }
            if (Vector3.Dot(truck.transform.up, Vector3.up) < 0.3f) rolledTimer += Time.deltaTime; else rolledTimer = 0f;
            if (rolledTimer > 3f) { Fail("横転してしまった"); return; }

            if (truck.transform.position.y < -5f) { Fail("町の外へ落ちてしまった"); return; }

            if (elapsed >= job.timeLimitSec)
                Finish(PromoSettlement.Done(state, job, crowd.PeopleCount, crowd.CarCount, elapsed));
        }

        void Fail(string reason) { Finish(PromoSettlement.Failed(state, job, reason)); }

        void Finish(JobSettlement r)
        {
            result = r;
            gm.LastResult = r;
            phase = Phase.Result;
            crowd.Running = false;
            signals.ResetAll();
            navi.Active = false;
            course.StopTraffic();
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
            Fail("宣伝走行を断念した");
        }

        public void QuitToTitle()
        {
            Resume();
            Fail("宣伝走行を断念した");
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
            int count = crowd.Count - (effects != null ? effects.Flying : 0);   // 画面の人数は、光が着いてから増やす
            int rank = PromoRules.Rank(job.viewerGoal, count);
            if (rank > shownRank)
            {
                shownRank = rank;
                ShowToast("<color=" + PromoRules.RankColor(rank) + "><b>" + PromoRules.RankTitle(rank) + "</b></color>　" + PromoRules.Goal(job.viewerGoal, rank) + "人に見てもらえた");
            }
            if (hud != null && hud.cockpit != null) hud.cockpit.Show(truck, state, signals, cam.mode == CameraMode.Cabin, mirrorsOn);
            if (hud != null)
                hud.Show(count, job.viewerGoal,
                    Time.time - (effects != null ? Mathf.Max(effects.LastArrive, crowd.LastGain - 1f) : crowd.LastGain), job.timeLimitSec - elapsed, truck.SpeedKmh);
            if (helpText != null) helpText.text = DriveScene.DriveHelp(GameInput.PadConnected);
        }

        void ShowResult()
        {
            SetActive(pausePanel, false);
            SetActive(resultPanel, true);
            int rank = PromoRules.Rank(job.viewerGoal, crowd.Count);
            if (resultTitleText != null)
                resultTitleText.text = "<color=" + (result.delivered ? PromoRules.RankColor(rank) : "#ccd1e0") + ">" + result.title + "</color>";
            if (resultCountText != null)
                resultCountText.text = "見てもらえた人　<size=72><b>" + crowd.Count + "</b></size>人";
            if (resultLinesText != null) resultLinesText.text = string.Join("\n", result.Lines);
            if (resultMoneyText != null)
                resultMoneyText.text = "所持金　" + FlowUI.Yen(state.money) + "　／　信頼　" + state.trust + "　／　人気　" + state.Popularity;
            Select(resultBackButton);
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
