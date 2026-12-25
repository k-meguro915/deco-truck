using UnityEngine;
using UnityEngine.EventSystems;
using Text = UnityEngine.UI.Text;
using Button = UnityEngine.UI.Button;

namespace DekotoraLegend
{
    /// <summary>
    /// 町の走行（Drive_Town シーン）の進行役。Garage で受けた仕事を運び、納品か失敗で精算して車庫へ戻る。
    /// カメラ・月明かり・月・画面（DriveCanvas：計器・ナビ・ミラー・一時停止・結果）はシーンに置いたオブジェクト。
    /// 町（道・建物・車）とトラックは再生時に組み立てる（町は手続きで作るため）。
    /// シーンは「シーンツール → 走行（町） → UI を作る」で作れる。
    /// 中身は SampleScene の GameManager の走行部分と同じ（ライバル・無線はまだ移していない）。
    /// 長距離便（実在の高速道路）は DriveScene.Highway.cs：町の代わりに高速の区間を組み立てて走り、
    /// 届け先に町の届け先が付いていれば、IC を降りた後に町へ移って続きを走る。
    /// 仕事を受けずにこのシーンから再生したときは、町の最初の仕事で走る（動作確認用）。
    /// </summary>
    public partial class DriveScene : MonoBehaviour
    {
        enum Phase { Driving, Paused, Result, Replay }

        [Header("シーン")]
        [SerializeField] Camera sceneCamera;
        [Tooltip("夜は月明かり、昼は太陽になる")]
        [SerializeField] Light mainLight;
        [SerializeField] GameObject moon;
        [Tooltip("空・光・霧・画面の仕上げ（時間帯の環境プリセット）。空ならシーンから探し、無ければ作る")]
        [SerializeField] SceneEnvironment environment;

        [Header("画面")]
        [Tooltip("撮影モードのあいだ画面を隠すのに使う")]
        [SerializeField] CanvasGroup hud;
        [Tooltip("疲れると周期的に暗くなる黒い幕")]
        [SerializeField] UnityEngine.UI.Image fatigueOverlay;

        [Header("計器")]
        [Tooltip("下の中央の計器盤（タコメーター・速度計・燃料・水温・エアー圧・警告灯）。運転席の視点では隠す")]
        [SerializeField] DriveMeters meters;
        [Tooltip("左上のデジタコ（荷物・損傷・疲労・急な操作の警告）")]
        [SerializeField] DigitacoPanel digitaco;
        [Tooltip("文字の計器（計器盤のある画面では、速度・燃料・ウインカー・納期・距離の行は無いか隠してある）")]
        [SerializeField] Text timeText;
        [SerializeField] Text distanceText;
        [SerializeField] Text speedText;
        [SerializeField] Text blinkerText;
        [SerializeField] Text fuelText;
        [SerializeField] Text damageText;
        [SerializeField] Text cargoText;
        [SerializeField] Text fatigueText;

        [Header("ナビ")]
        [Tooltip("右上の地図の枠（運転席の視点では隠す）")]
        [SerializeField] GameObject naviFrame;
        [SerializeField] UnityEngine.UI.RawImage naviMap;
        [Tooltip("地図の下の到着情報の帯（配送先までの距離・納期までの残り）")]
        [SerializeField] NaviArrivalBar naviArrival;
        [Tooltip("運転席の視点のときだけ出す、速度・距離・納期の帯")]
        [SerializeField] CabinHud cabinHud;
        [SerializeField] GameObject cuePanel;
        [SerializeField] Text cueArrowText;
        [SerializeField] Text cueText;

        [Header("ミラー")]
        [SerializeField] GameObject leftMirrorFrame;
        [SerializeField] UnityEngine.UI.RawImage leftMirror;
        [SerializeField] GameObject rightMirrorFrame;
        [SerializeField] UnityEngine.UI.RawImage rightMirror;

        [Header("案内")]
        [Tooltip("給油所・休憩所・納品場所の案内")]
        [SerializeField] GameObject banner;
        [SerializeField] Text bannerText;
        [Tooltip("右下の操作説明")]
        [SerializeField] Text helpText;
        [Tooltip("運転席の視点に切り替えた直後に右上に出す操作説明")]
        [SerializeField] Text cabinHelpText;
        [Tooltip("運転席の視点で、しばらくしてから右下に出す短い操作説明")]
        [SerializeField] Text cabinHintText;
        [SerializeField] GameObject toast;
        [SerializeField] Text toastText;

        [Header("一時停止")]
        [SerializeField] GameObject pausePanel;
        [SerializeField] Button resumeButton;

        [Header("結果")]
        [SerializeField] GameObject resultPanel;
        [SerializeField] Text resultTitleText;
        [SerializeField] Text resultJobText;
        [SerializeField] Text resultLinesText;
        [SerializeField] Text resultMoneyText;
        [Tooltip("結果画面（運送伝票・運転日報のタブ）。無い前の版の画面では、上の文字だけで出す")]
        [SerializeField] ResultSheetView resultSheet;
        [SerializeField] Button resultBackButton;

        MainGameManager gm;
        PlayerState state;
        JobDef job;

        CourseInfo course;
        TruckController truck;
        ChaseCamera cam;
        NaviMap navi;
        SideMirrors mirrors;
        TruckStyler styler;
        TruckSignals signals;
        DecoLightShow lightShow;
        PhotoMode photo;
        RainFX rainFx;

        Phase phase;
        float elapsed, stuckTimer, rolledTimer, remainingDistance, remainingTimer;
        float domeBase = -1f;
        bool mirrorsOn = true;
        bool lastCabin;
        float cabinSince;
        float toastUntil;
        string serviceText;
        float serviceFuelBought;
        int serviceYen;
        JobSettlement result;

        /// <summary>操作の説明（今の割り当てから作る。キーコンフィグで変えたらそれに合わせて変わる）。</summary>
        public static string DriveHelp(bool pad)
        {
            if (pad)
                return InputBindings.Join(InputBindings.Help(BindAction.Accel, true), InputBindings.Help(BindAction.Brake, true), "左スティック：ハンドル", InputBindings.Help(BindAction.Handbrake, true)) + "\n"
                     + InputBindings.Join(InputBindings.Help(BindAction.Horn, true), InputBindings.Help2(BindAction.BlinkerLeft, BindAction.BlinkerRight, true, "左右ウインカー"),
                         InputBindings.Help(BindAction.Hazard, true), InputBindings.Help(BindAction.LightPattern, true)) + "\n"
                     + InputBindings.Join(InputBindings.Help(BindAction.Camera, true), InputBindings.Help(BindAction.Mirror, true), InputBindings.Help2(BindAction.MusicPrev, BindAction.MusicNext, true, "カセット"),
                         InputBindings.Help(BindAction.Photo, true), InputBindings.Help(BindAction.Pause, true, "一時停止（設定・配送の断念もここから）"));
            return InputBindings.Join(InputBindings.Help2(BindAction.Accel, BindAction.Brake, false, "アクセル・ブレーキ"), InputBindings.Help2(BindAction.SteerLeft, BindAction.SteerRight, false, "ハンドル"),
                       InputBindings.Help(BindAction.Handbrake, false)) + "\n"
                 + InputBindings.Join(InputBindings.Help(BindAction.Horn, false), InputBindings.Help2(BindAction.BlinkerLeft, BindAction.BlinkerRight, false, "左右ウインカー"), InputBindings.Help(BindAction.Hazard, false)) + "\n"
                 + InputBindings.Join(InputBindings.Help(BindAction.Camera, false), InputBindings.Help(BindAction.Mirror, false), InputBindings.Help(BindAction.MusicNext, false, "カセット"),
                       InputBindings.Help(BindAction.LightPattern, false), InputBindings.Help(BindAction.Photo, false)) + "\n"
                 + InputBindings.Join(InputBindings.Help(BindAction.Auto, false), InputBindings.Help(BindAction.GiveUp, false, "断念"), InputBindings.Help(BindAction.Pause, false));
        }

        // =====================================================================
        // 組み立て
        // =====================================================================
        void Awake()
        {
            gm = MainGameManager.Instance;
            state = gm.State;
            job = gm.Job;
            watching = gm.PendingReplay;   // 車庫の一覧から保存したリプレイを見に来たとき（走らない）
            if (watching != null)
            {
                job = watching.header.job;
                TimeOfDay.Current = (TimeOfDay.Mode)Mathf.Clamp(watching.header.timeOfDay, 0, 3);   // 組み立ての前に（保存はしない）
            }
            if (sceneCamera == null) sceneCamera = Camera.main;
            if (timeText == null && meters == null && digitaco == null)
                Debug.LogWarning("[DriveScene] 走行の UI がありません。「シーンツール → 走行（町） → UI を作る」で作ってください。");

            BuildTimer bt = new BuildTimer("走行画面の起動" + (job != null && job.highway ? "（長距離便）" : "（町）"));
            NaviMap.ClearMapData();
            course = CourseBuilder.Build(transform);
            bt.Mark("町のコース（道・建物・車）");
            skyline = SkylineRing.Create(transform, new Color(0.035f, 0.04f, 0.085f)).gameObject;
            bt.Mark("遠景のビル（スカイライン）");
            RememberTown();
            bt.Mark("町の地図を覚える");
            truck = TruckController.Create(transform, gm.State.Equipped<TruckTypePart>(PartCategory.Chassis));
            TrafficCar.Player = truck.Body;   // 一般車が、後ろから迫るトラックに道を譲るため
            truck.Incident += ShowToast;
            mirrors = SideMirrors.Create(truck.transform);

            cam = sceneCamera.GetComponent<ChaseCamera>();
            if (cam == null) cam = sceneCamera.gameObject.AddComponent<ChaseCamera>();
            cam.target = truck.transform;
            cam.targetBody = truck.Body;
            cam.cam = sceneCamera;

            bt.Mark("トラック・ミラー・カメラ");
            painter = SignPainter.Create(transform);
            painter.Custom = watching != null && watching.design != null ? watching.design : CustomDesign.Load();
            styler = TruckStyler.Attach(truck, painter);
            styler.Apply(watching != null && watching.header.look != null ? watching.header.look : gm.Look);
            lightShow = DecoLightShow.Attach(truck, styler);
            effects = DamageEffects.Attach(truck);
            photo = PhotoMode.Attach(gameObject, cam, truck, lightShow);
            ThoughtBubbles.Hidden = () => photo.Active || phase != Phase.Driving;   // 一般車の思考吹き出しは走っている間だけ
            rainFx = RainFX.Attach(gameObject, truck, sceneCamera);
            signals = TruckSignals.Attach(truck);
            signals.SetHorn(watching != null ? WatchedHorn() : state.Equipped<HornPart>(PartCategory.Horn));
            SetupReplay();
            SetupExtras();   // 一般車が譲る・ダイジェスト・ショーケースなど（DriveScene.Extras.cs）
            bt.Mark("デコの見た目・電飾・効果");
            if (job != null && job.highway) EnterHighway();   // 長距離便：町を隠して高速の区間を作る
            bt.Mark("高速の組み立て（EnterHighway）");
            navi = NaviMap.Create(transform, course, truck.transform);
            ShowNaviInCab();   // 運転席の視点では右上の地図を隠すので、車内のナビ画面に映す
            NightVisuals.Setup(sceneCamera, truck.transform, transform, CourseBuilder.RoadMaterials);
            EngineAudio audio = gameObject.AddComponent<EngineAudio>();
            audio.truck = truck;
            // 曲はデジタコの下のカセットの行（CassetteLine）に出す。その行が無い前の版の画面だけ、お知らせで知らせる
            bool cassetteLine = digitaco != null && digitaco.GetComponentInChildren<CassetteLine>(true) != null;
            EngineAudio.NowPlaying = cassetteLine ? (System.Action<string>)null : n => ShowToast(n.Length > 0 ? "♪ カセット：" + n : "カセットを止めた");

            // 時間帯の環境プリセット（空・光・霧・映り込み・画面の仕上げ）・雨・街の明かり（雨はプリセットに重ねるので順番は自由）
            bt.Mark("ナビ・夜の見た目・音");
            if (watching != null) TimeOfDay.Current = (TimeOfDay.Mode)Mathf.Clamp(watching.header.timeOfDay, 0, 3);   // 保存はしない
            else TimeOfDay.Load();
            if (environment == null) environment = SceneEnvironment.FindOrCreate(sceneCamera, mainLight, moon);
            else environment.Bind(sceneCamera, mainLight, moon);
            EnvironmentPreset preset = TimeOfDay.Preset;
            environment.Apply(preset);
            rainFx.SetWeather(watching != null ? (WeatherKind)watching.header.weather : state.weather);
            city = CityLights.Apply(transform, preset != null ? preset.cityLights : 1f, truck.transform);
            environment.Changed += p => { if (city != null) city.SetLevel(p.cityLights); };   // 時間帯が移る途中・街灯の色を変えたときも合わせる

            // 再生時に作られる絵（地図・ミラー）を画面に貼る
            if (naviMap != null) naviMap.texture = navi.MapTexture;
            if (leftMirror != null) leftMirror.texture = mirrors.LeftTexture;
            if (rightMirror != null) rightMirror.texture = mirrors.RightTexture;
            SetActive(pausePanel, false);
            SetActive(resultPanel, false);
            SetActive(toast, false);
            bt.Mark("空・光・雨・街の明かり・画面");
            bt.Log(transform);
        }

        void Start()
        {
            if (watching != null) { StartWatching(); return; }
            if (job == null)
            {
                // Garage を通らずに再生したとき（動作確認用）
                job = JobGenerator.First(state);
                gm.AcceptJob(job, LoadBalance.Center, false);
                ShowToast("（仕事を受けずに始めたので「" + job.name + "」で走ります）");
            }
            BuildTimer bt = new BuildTimer("走り出しの準備（StartDriving）");
            StartDriving();
            bt.Log(null);
            // 走り出す前のノベル（流すあいだは時間と音を止める）
            gm.PlayNovel(NovelTiming.DriveStart, NovelCtx(false), null, true);
        }

        static void SetActive(GameObject go, bool on)
        {
            if (go != null && go.activeSelf != on) go.SetActive(on);
        }

        static void SetText(Text t, string s)
        {
            if (t != null && t.text != s) t.text = s;
        }

        void Select(Button b)
        {
            if (b != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(b.gameObject);
        }

        // =====================================================================
        // 進行
        // =====================================================================
        /// <summary>依頼の届け先の道筋の番号（届け先が見つからなければ 0）。</summary>
        int CourseIndexOf(JobDef j)
        {
            DestinationData d = DestinationCatalog.Get(j.destinationId);
            if (d == null)
            {
                Debug.LogWarning("[DriveScene] 依頼「" + j.name + "」の届け先 ID「" + j.destinationId + "」がありません。道筋 0 で走ります。");
                return 0;
            }
            return Mathf.Clamp(d.courseIndex, 0, Mathf.Max(0, course.destinations.Count - 1));
        }

        void StartDriving()
        {
            if (gm.Strapped) state.money -= Tuning.StrapPrice;

            truck.SetParked(true);
            truck.Place(course.startPosition, course.startRotation);
            truck.ApplyLoadout(state, job, gm.Balance, gm.Strapped);
            course.StartTraffic();
            truck.SetParked(false);
            if (hw == null) course.Select(CourseIndexOf(job));   // 高速の区間は道筋が1本だけ
            truck.AutoRoute = course.route;
            truck.AutoSpeed = course.routeSpeed;
            truck.AutoStopIndex = course.routeStopIndex;
            truck.AutoStopSignal = course.routeStopSignal;
            truck.AutoStopAxis = course.routeStopAxis;

            elapsed = 0f;
            remainingTimer = 0f;
            remainingDistance = course.Remaining(course.startPosition) + aheadDistance;
            stuckTimer = 0f;
            rolledTimer = 0f;
            phase = Phase.Driving;
            recorder.Begin(MakeReplayHeader(), painter.Custom, course.traffic, hw != null && course == hw.info);
            ExtrasOnStart();
            navi.Active = true;
            cam.mode = CameraMode.Chase;
            cam.Snap();
            if (toast == null || !toast.activeSelf) ShowToast("出発！ " + job.name + "（納期 " + FlowUI.Time(job.timeLimitSec) + "）");
        }

        void Update()
        {
            if (gm.NovelPlaying) return;   // ノベルを流しているあいだは止める（走り出す前・着いたとき）
            GameInput.MenuMode = phase != Phase.Driving && phase != Phase.Replay;
            // 運転席の視点では画面上のミラーを出さず、キャブ横のミラー本体に映す
            bool cabinView = cam.mode == CameraMode.Cabin;
            mirrors.Visible = phase == Phase.Driving && (mirrorsOn || cabinView);
            if (truck.DomeLight != null)
            {
                if (domeBase < 0f) domeBase = truck.DomeLight.intensity;
                float want = cabinView && phase == Phase.Driving ? domeBase * 0.28f : domeBase;
                truck.DomeLight.intensity = Mathf.MoveTowards(truck.DomeLight.intensity, want, domeBase * 2f * Time.deltaTime);
            }
            if (cabinView != lastCabin) { lastCabin = cabinView; cabinSince = Time.time; }

            UpdateScreen();
            if (phase == Phase.Replay) { UpdateReplay(); return; }

            if (phase == Phase.Paused)
            {
                if (GameInput.PausePressed && !SettingsPanel.BlocksBack) Resume();   // 設定画面を開いているあいだの Esc は、設定を閉じる
                return;
            }
            if (phase != Phase.Driving) return;

            if (GameInput.PausePressed && !photo.Active) { Pause(); return; }
            if (GameInput.LightPatternPressed) CycleLightPattern();
            if (GameInput.PhotoPressed && !photo.Active) photo.Enter();
            if (photo.Active) return;

            elapsed += Time.deltaTime;
            state.fatigue = Mathf.Min(100f, state.fatigue + Tuning.FatiguePerSecond * fatigueScale * Time.deltaTime);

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
            if (truck.Autopilot) AutoBlinker();

            remainingTimer -= Time.deltaTime;
            if (remainingTimer <= 0f)
            {
                remainingTimer = 0.2f;
                remainingDistance = course.Remaining(truck.transform.position) + aheadDistance;
            }

            if (GameInput.GiveUpPressed) { Finish(false, "配送を断念した"); return; }
            if (state.damage >= 100f) { Finish(false, "車両が大破した"); return; }
            if (truck.MissedExit) { Finish(false, MissZone.Reason(truck.MissReason)); return; }
            if (elapsed > job.timeLimitSec + 60f) { Finish(false, "大幅な遅延で受け取りを断られた"); return; }

            UpdateService();
            if (state.fuel <= 0f && truck.SpeedKmh < 1f && ServiceZone.Current == null) stuckTimer += Time.deltaTime; else stuckTimer = 0f;
            if (stuckTimer > 4f) { Finish(false, "ガス欠で立ち往生した"); return; }

            if (Vector3.Dot(truck.transform.up, Vector3.up) < 0.3f) rolledTimer += Time.deltaTime; else rolledTimer = 0f;
            if (rolledTimer > 3f) { Finish(false, "横転してしまった"); return; }

            UpdateStage();   // 本物の地図の下道 → 高速の本線（出発地）
            // 長距離便で町の届け先が付いていれば、IC を降りた先で町へ移る（納品はまだ）
            if (truck.InDeliveryZone && hw != null && townAfter != null) { GoToTown(); return; }
            if (truck.InDeliveryZone && truck.SpeedKmh < 3f) Finish(true, null);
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
            // 一時停止のまま抜けても、次のシーンが止まらないようにする
            Time.timeScale = 1f;
            AudioListener.pause = false;
            TruckController.FuelScale = 1f;   // 高速の燃費の倍率を残さない
            TrafficSignal.ClockOverride = float.NaN;   // リプレイの途中で抜けても、信号の時計を戻す
            EngineAudio.NowPlaying = null;
            if (TollBar.Passed == (System.Action<bool>)OnTollPassed) TollBar.Passed = null;
        }

        void Finish(bool delivered, string failReason)
        {
            recorder.Stop();
            signals.ResetAll();
            navi.Active = false;
            if (delivered && hw != null && tollPaid == 0) OnTollPassed(true);   // 高速のまま納品したときも精算する
            result = delivered
                ? JobSettlement.Delivered(state, job, elapsed, job.timeLimitSec, truck.Cargo.Integrity, tollPaid)
                : JobSettlement.Failed(state, job, failReason, tollPaid);
            ExtrasOnFinish();   // 運転マナー・鮮度・届け先での出会い
            gm.LastResult = result;
            if (recorder.Data != null)
            {
                recorder.Data.header.delivered = result.delivered;
                recorder.Data.header.resultTitle = result.title;
            }

            course.StopTraffic();
            truck.Autopilot = false;
            truck.SetParked(true);
            cam.mode = CameraMode.Orbit;
            phase = Phase.Result;
            // 届け先に着いたときのノベルを流してから、結果を出す
            gm.PlayNovel(NovelTiming.Arrive, NovelCtx(true), ShowResult);
        }

        /// <summary>ノベルのイベントを選ぶときの、この便の様子。</summary>
        NovelContext NovelCtx(bool hasResult)
        {
            return new NovelContext
            {
                destinationId = job != null ? job.destinationId : "",
                hasResult = hasResult && result != null,
                delivered = result != null && result.delivered,
            };
        }

        /// <summary>給油所・休憩所：停まっている間に給油・休憩する。</summary>
        void UpdateService()
        {
            UpdateAutoRest();
            ServiceZone z = ServiceZone.Current;
            serviceText = null;
            if (z == null) { serviceFuelBought = 0f; serviceYen = 0; return; }
            bool stopped = truck.SpeedKmh < 2f;
            if (z.kind == ServiceZone.Kind.Fuel)
            {
                if (!stopped) { serviceText = "<color=#9fe8ff>給油所：停まると給油（1L " + Tuning.FuelPricePerLiter + "円）</color>"; return; }
                float room = state.TankLiters - state.fuel;
                if (room <= 0.01f) { serviceText = "<color=#66ff99>満タン！（" + serviceFuelBought.ToString("F1") + "L・" + FlowUI.Yen(serviceYen) + "）</color>"; return; }
                float add = Mathf.Min(room, 5f * Time.deltaTime);
                state.fuel += add;
                serviceFuelBought += add;
                int pay = Mathf.CeilToInt(serviceFuelBought * Tuning.FuelPricePerLiter) - serviceYen;
                state.money -= pay;
                serviceYen += pay;
                serviceText = "<color=#9fe8ff>給油中… " + state.fuel.ToString("F1") + " / " + state.TankLiters.ToString("F0") + "L（" + FlowUI.Yen(serviceYen) + "）</color>";
            }
            else
            {
                if (!stopped) { serviceText = "<color=#ffe08a>" + z.label + "：停まると休憩（疲れがとれる）</color>"; return; }
                TalkAtRest(z);   // 顔なじみとの会話（同じ所では 1 回）
                state.fatigue = Mathf.Max(0f, state.fatigue - 7f * Time.deltaTime);
                serviceText = state.fatigue > 0.5f
                    ? "<color=#ffe08a>休憩中… 疲労 " + state.fatigue.ToString("F0") + "%</color>"
                    : "<color=#66ff99>すっきりした！</color>";
            }
        }

        /// <summary>
        /// 車内のナビ。元のダッシュの上のモニターは画面の一部が隠れて見えにくいので消し、
        /// 運転席から全部見える位置（フロントガラス上の左寄り）に吊り下げ式のモニターを付けて、走行中のナビの地図を映す。
        /// </summary>
        void ShowNaviInCab()
        {
            Texture map = navi != null ? navi.MapTexture : null;
            if (map == null) return;
            // 新しい内装には、ダッシュの上に地図用の画面（DT_NavMap）がある。そこへそのまま映す
            Material onDash = null;
            foreach (TruckController.MatSlot sl in truck.Slots)
            {
                if (sl.renderer == null || !sl.name.StartsWith("DT_NavMap")) continue;
                if (onDash == null)
                {
                    onDash = new Material(Prim.Mat(Color.white, 0f, 0f, 0.9f));
                    onDash.mainTexture = map;
                    onDash.EnableKeyword("_EMISSION");
                    if (onDash.HasProperty("_EmissionMap")) onDash.SetTexture("_EmissionMap", map);
                    onDash.SetColor("_EmissionColor", Color.white * 0.95f);
                }
                Material[] ms = sl.renderer.sharedMaterials;
                if (sl.index < ms.Length) { ms[sl.index] = onDash; sl.renderer.sharedMaterials = ms; }
            }
            if (onDash != null) return;

            // 元のモニターの画面は消しておく（黒い画面）
            Material off = Prim.Mat(new Color(0.02f, 0.02f, 0.025f), 0f, 0f, 0.9f);
            foreach (TruckController.MatSlot sl in truck.Slots)
            {
                if (sl.renderer == null || !sl.name.StartsWith("DT_Nav")) continue;
                Material[] mats = sl.renderer.sharedMaterials;
                if (sl.index < mats.Length) { mats[sl.index] = off; sl.renderer.sharedMaterials = mats; }
            }

            Transform old = truck.transform.Find("CabNavi");
            if (old != null) Destroy(old.gameObject);
            Transform t = new GameObject("CabNavi").transform;
            t.SetParent(truck.transform, false);
            // 運転席の左前（ダッシュの中央の上）。前の道をさえぎらず、全体が見える位置。画面は運転手の方へ向ける
            Vector3 eye = TruckController.CabEye + new Vector3(0f, 0.07f, 0.32f);
            // 運転手の左前、ダッシュボードの上（HUD に隠れず、前の道もさえぎらない高さ）
            Vector3 pos = new Vector3(0.2f, 2.2f, 4.5f);
            t.localPosition = pos;
            t.localRotation = Quaternion.LookRotation(pos - eye, Vector3.up);
            const float W = 0.30f, H = 0.19f;
            Material body = Prim.Mat(new Color(0.03f, 0.03f, 0.035f), 0f, 0.3f, 0.6f);
            Material gold = Prim.Mat(new Color(0.85f, 0.65f, 0.25f), 0.15f, 0.9f, 0.8f);
            Prim.Box("NaviBody", t, new Vector3(0f, 0f, 0.012f), Quaternion.identity, new Vector3(W + 0.03f, H + 0.03f, 0.025f), body);
            Prim.Box("NaviTrim", t, new Vector3(0f, 0f, 0.026f), Quaternion.identity, new Vector3(W + 0.045f, H + 0.045f, 0.006f), gold);
            // ダッシュへの台
            Prim.Box("NaviStay", t, new Vector3(0f, -H * 0.5f - 0.06f, 0.04f), Quaternion.identity, new Vector3(0.04f, 0.12f, 0.04f), body);
            // 地図（左の正方形）とメニュー（右の帯）
            Material scr = new Material(Prim.Mat(Color.white, 0f, 0f, 0.9f));
            scr.mainTexture = map;
            scr.EnableKeyword("_EMISSION");
            if (scr.HasProperty("_EmissionMap")) scr.SetTexture("_EmissionMap", map);
            scr.SetColor("_EmissionColor", Color.white * 0.95f);
            // 上に地図（横長に切り出す）、下にメニューの帯
            const float menuH = 0.03f;
            float mapW = W - 0.01f, mapH = H - menuH - 0.015f;
            float vh = mapH / mapW * 0.5f;
            Quad(t, "NaviMapScreen", new Vector3(0f, H * 0.5f - 0.005f - mapH * 0.5f, -0.006f), mapW, mapH, scr, new Rect(0f, 0.5f - vh, 1f, vh * 2f));
            Texture2D menuTex = Resources.Load<Texture2D>("NavMenu");
            if (menuTex != null)
            {
                Material menu = Prim.MatTex(menuTex, Color.white, 1.2f, 0f, 0.9f);
                Quad(t, "NaviMenu", new Vector3(0f, -H * 0.5f + 0.005f + menuH * 0.5f, -0.006f), mapW, menuH, menu, new Rect(0f, 0f, 1f, 1f));
            }
        }

        /// <summary>手前（-Z）を向いた四角い板。</summary>
        static void Quad(Transform parent, string name, Vector3 center, float w, float h, Material mat, Rect uv)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            Mesh m = new Mesh();
            m.vertices = new[] { new Vector3(-w * 0.5f, -h * 0.5f, 0f), new Vector3(w * 0.5f, -h * 0.5f, 0f), new Vector3(w * 0.5f, h * 0.5f, 0f), new Vector3(-w * 0.5f, h * 0.5f, 0f) };
            m.uv = new[] { new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMin, uv.yMax) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>電飾の点灯パターンを次へ。選んだパターンは見た目として保存する。</summary>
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

        /// <summary>自動運転のときは、案内の手前でウインカーを出す。</summary>
        void AutoBlinker()
        {
            if (course.cues == null) return;
            int idx = navi.CurrentIndex;
            Blinker want = Blinker.Off;
            foreach (NaviCue c in course.cues)
            {
                if (c.index + 2 < idx) continue;
                float d = course.routeDist[c.index] - course.routeDist[Mathf.Min(idx, c.index)];
                if (d > 70f) break;
                if (c.icon == NaviIcon.Left || c.icon == NaviIcon.KeepLeft || c.icon == NaviIcon.Goal) want = Blinker.Left;
                else if (c.icon == NaviIcon.Right || c.icon == NaviIcon.KeepRight) want = Blinker.Right;
                break;
            }
            signals.AutoRequest(want);
        }

        void ShowToast(string message)
        {
            if (toast == null) return;
            toastText.text = message;
            toast.SetActive(true);
            toastUntil = Time.time + 3.5f;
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
            Finish(false, "配送を断念した");
        }

        /// <summary>この便を失敗にしてタイトルへ。</summary>
        public void QuitToTitle()
        {
            bool finished = phase == Phase.Result;
            Resume();
            if (!finished) Finish(false, "配送を断念した");
            gm.ClearJob();
            gm.GoTo(GameScenes.Title);
        }

        public void BackToGarage()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            gm.ClearJob();
            gm.NextNight();
            gm.GoTo(GameScenes.Garage);
        }

        // =====================================================================
        // 画面（シーンの UI に値を入れる）
        // =====================================================================
        void UpdateScreen()
        {
            // 撮影モード中は PhotoMode が表示するので、こちらは隠す
            if (hud != null) hud.alpha = (photo != null && photo.Active) || phase == Phase.Replay ? 0f : 1f;
            if (replayView != null) SetActive(replayView.gameObject, phase == Phase.Replay && !photo.Active && !replayUiHidden);
            if (toast != null && toast.activeSelf && (Time.time > toastUntil || phase == Phase.Result || phase == Phase.Replay)) toast.SetActive(false);

            bool driving = phase != Phase.Result && phase != Phase.Replay;
            bool cabin = cam.mode == CameraMode.Cabin;

            // 疲労：視界が周期的に暗くなる
            if (fatigueOverlay != null)
            {
                float fatigue01 = driving ? Mathf.InverseLerp(Tuning.FatigueEffectStart, 100f, state.fatigue) : 0f;
                float a = fatigue01 * (0.2f + 0.45f * Mathf.Max(0f, Mathf.Sin(Time.time * 0.9f)));
                fatigueOverlay.color = new Color(0f, 0f, 0f, a);
            }

            // 計器
            float remain = job.timeLimitSec - elapsed;
            SetText(timeText, remain >= 0f
                ? "納期まで　<b>" + FlowUI.Time(remain) + "</b>"
                : "<color=#ff6655>納期超過　<b>" + FlowUI.Time(-remain) + "</b></color>");
            SetText(distanceText, "配送先まで　" + remainingDistance.ToString("F0") + " m");
            SetText(speedText, "速度　<size=42><b>" + truck.SpeedKmh.ToString("F0") + "</b></size> km/h");
            SetText(blinkerText, BlinkerText());
            SetText(fuelText, Gauge("燃料", state.fuel, state.fuel < 3f, "L"));
            SetText(damageText, Gauge("車両損傷", state.damage, state.damage >= 60f, "%"));
            SetText(cargoText, Gauge("荷物", truck.Cargo.Integrity, truck.Cargo.Integrity < 80f, "%") + FreshnessText());
            SetText(fatigueText, Gauge("疲労", state.fatigue, state.fatigue >= Tuning.FatigueEffectStart, "%"));
            if (digitaco != null)
            {
                SetActive(digitaco.gameObject, driving);
                if (driving)
                {
                    ServiceZone zone = ServiceZone.Current;
                    digitaco.Show(new DigitacoValues
                    {
                        cargo = truck.Cargo.Integrity,
                        strapped = truck.Cargo.Strapped,
                        damage = state.damage,
                        fatigue = state.fatigue,
                        fatigueWarn = Tuning.FatigueEffectStart,
                        velocity = truck.Body.linearVelocity,
                        forward = truck.transform.forward,
                        right = truck.transform.right,
                        braking = truck.BrakeInput > 0.05f,
                        moving = truck.SpeedKmh > 1f,
                        resting = zone != null && zone.kind == ServiceZone.Kind.Rest && truck.SpeedKmh < 2f,
                        fresh = CargoState.IsFresh(job),
                        freshness = CargoState.Freshness(job, state, elapsed, job.timeLimitSec),
                    });
                }
            }
            if (meters != null)
            {
                bool showMeters = driving && !cabin;   // 運転席の視点では車内の計器を見る
                SetActive(meters.gameObject, showMeters);
                if (showMeters)
                    meters.Show(new MeterValues
                    {
                        kmh = truck.SpeedKmh,
                        rpm = truck.EngineRpm,
                        fuel = state.fuel,
                        tank = state.TankLiters,
                        damage = state.damage,
                        pedal = truck.ControlEnabled ? GameInput.Vertical : 0f,
                        handbrake = truck.ControlEnabled && GameInput.Handbrake,
                        blinker = signals.Mode,
                        blinkOn = signals.LampOn,
                    });
            }

            // 給油所・休憩所・納品場所の案内
            string b = !driving ? null : serviceText != null ? serviceText
                : truck.InDeliveryZone ? "<color=#66ff99>納品場所。停車すると納品完了</color>" : null;
            SetActive(banner, b != null);
            if (b != null) SetText(bannerText, b);

            // ミラー（運転席の視点ではキャブ横のミラー本体に映すので、画面には出さない）
            bool showMirrors = driving && mirrorsOn && !cabin;
            SetActive(leftMirrorFrame, showMirrors);
            SetActive(rightMirrorFrame, showMirrors);

            // ナビ（右上の地図は追従視点のときだけ。運転席視点では車内のナビ画面を見る）
            SetActive(naviFrame, driving && !cabin);
            if (naviArrival != null && driving && !cabin) naviArrival.Show(remainingDistance, remain);
            // 運転席の視点：ナビと計器を隠すので、速度・距離・納期だけを下の真ん中に出す
            if (cabinHud != null)
            {
                bool showCab = driving && cabin;
                SetActive(cabinHud.gameObject, showCab);
                if (showCab) cabinHud.Show(truck.SpeedKmh, remainingDistance, remain);
            }
            UpdateCue(driving);

            // 操作説明：運転席の視点では、前が見えるよう切り替えてから数秒だけ出す
            string help = GameInput.PadConnected ? DriveHelp(true) + (cabin ? "\n右スティック：見回す" : "")
                : DriveHelp(false) + (cabin ? "\n" + InputBindings.Join("マウス：見回す", InputBindings.Help2(BindAction.LookLeft, BindAction.LookRight, false, "左右を見る"), "ホイール：ズーム") : "");
            bool recent = Time.time - cabinSince < 6f;
            SetActive(helpText != null ? helpText.gameObject : null, driving && !cabin);
            SetActive(cabinHelpText != null ? cabinHelpText.gameObject : null, driving && cabin && recent);
            SetActive(cabinHintText != null ? cabinHintText.gameObject : null, driving && cabin && !recent);
            if (!cabin) SetText(helpText, help); else SetText(cabinHelpText, help);
        }

        void UpdateCue(bool driving)
        {
            NaviCue next = default(NaviCue);
            bool found = false;
            int idx = navi.CurrentIndex;
            if (driving && course.cues != null)
                foreach (NaviCue c in course.cues)
                    if (c.index > idx) { next = c; found = true; break; }
            SetActive(cuePanel, found);
            if (!found) return;

            float d = Mathf.Max(0f, course.routeDist[next.index] - course.routeDist[idx]);
            string arrow, text;
            if (d > 1500f && next.icon != NaviIcon.Goal)
            {
                arrow = "↑";
                text = "道なりに　" + FormatDistance(d);
            }
            else
            {
                switch (next.icon)
                {
                    case NaviIcon.Left: arrow = "←"; break;
                    case NaviIcon.Right: arrow = "→"; break;
                    case NaviIcon.KeepLeft: arrow = "↖"; break;
                    case NaviIcon.KeepRight: arrow = "↗"; break;
                    case NaviIcon.Goal: arrow = "★"; break;
                    default: arrow = "↑"; break;
                }
                text = (d < 30f ? "まもなく　" : FormatDistance(d) + "先　") + next.text;
            }
            SetText(cueArrowText, arrow);
            SetText(cueText, text);
        }

        void ShowResult()
        {
            SetActive(pausePanel, false);
            SetActive(resultPanel, true);
            if (resultSheet != null)
            {
                resultSheet.Show(result, job, state);   // 演出の間は飛ばすボタン、終わったら「車庫へ戻る」を選ぶ
                return;
            }
            SetText(resultTitleText, result.delivered ? "<color=#66ff99>" + result.title + "</color>" : "<color=#ff6655>" + result.title + "</color>");
            SetText(resultJobText, job.name);
            SetText(resultLinesText, string.Join("\n", result.Lines));
            SetText(resultMoneyText, "所持金　" + FlowUI.Yen(state.money) + "　／　信頼　" + state.trust + "　／　人気　" + state.Popularity);
            Select(resultBackButton);
        }

        // ---- ウインカーの表示（メーターの緑の矢印）----
        string BlinkerText()
        {
            Blinker m = signals.Mode;
            bool on = signals.LampOn;
            string lit = "<color=#33ff66>", dim = "<color=#2a3a2e>";
            bool l = on && (m == Blinker.Left || m == Blinker.Hazard);
            bool r = on && (m == Blinker.Right || m == Blinker.Hazard);
            return "<size=40>" + (l ? lit : dim) + "◀</color>　" + (r ? lit : dim) + "▶</color></size>";
        }

        static string Gauge(string label, float value, bool warn, string unit)
        {
            string body = label + "　" + value.ToString(unit == "L" ? "F1" : "F0") + unit;
            return warn ? "<color=#ff6655>" + body + "</color>" : body;
        }

        static string FormatDistance(float m)
        {
            if (m >= 1000f) return (m / 1000f).ToString("F1") + "km";
            if (m >= 100f) return (Mathf.Round(m / 50f) * 50f).ToString("F0") + "m";
            return (Mathf.Round(m / 10f) * 10f).ToString("F0") + "m";
        }
    }
}
