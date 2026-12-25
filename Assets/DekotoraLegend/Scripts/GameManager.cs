using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DekotoraLegend
{
    /// <summary>
    /// ゲーム全体の進行役。再生ボタンを押すと自動で起動し、
    /// コース・車両・カメラ・画面表示をすべてその場で組み立てる。
    ///
    /// 流れ：案件選択 → 荷物確認 → 車両準備 → 積み込み → ルート走行 → 納品・評価
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        enum Phase { JobSelect, CargoCheck, VehiclePrep, Loading, Driving, Result, Garage, Design, RoutePick }

        static GameManager instance;

        PlayerState state;
        CourseInfo course;
        TruckController truck;
        Light mainLight;            // 夜は月明かり、昼は太陽
        GameObject moonObj;
        SceneEnvironment environment;   // 時間帯の環境プリセットをかける（再生時に作る）
        CityLights cityLights;          // 街の明かり（時間帯が移り変わる途中も、環境に合わせて明るさを変える）
        float domeBase = -1f;
        bool lastCabin;
        float cabinSince;
        ChaseCamera cam;
        EngineAudio audioCtl;
        NaviMap navi;
        RivalTruck rival;

        // ---- ガレージ（見た目のカスタマイズ）----
        SignPainter painter;
        TruckStyler styler;
        TruckLook look;
        TruckLook garageEdit, garageApplied;
        int garageTab;
        Vector2 garageScroll;
        float garageApplyAt = -1f;
        GUIStyle sOption, sField;
        TruckSignals signals;
        LaneEtiquette manners;
        RunDigest digest;               // 走行ダイジェストとショーケース          // 合図と車間で一般車が譲る・割り込み・サンキューハザード・分岐の先読み
        bool rivalAnnounced;
        SideMirrors mirrors;
        bool mirrorsOn = true;
        DecoLightShow lightShow;     // 電飾の点灯パターン（L）と、壊れて切れる球
        DamageEffects damageFx;      // 火花・ぶつかる音・煙
        PhotoMode photo;             // 撮影モード（F）
        RadioChatter radio;          // 無線（配車係・仲間・銀河丸・届け先）
        RainFX rainFx;               // 雨の夜
        CustomDesign design;         // 自分で描いた絵柄・貼った画像
        DesignEditor editor;         // 絵柄エディタ

        // ---- この便の状態（無線・勝負）----
        float timeCut;               // 追加便を受けて短くなった納期（秒）
        int extraReward;             // 追加便の報酬
        bool extraPlanned, extraOffered;
        int leader;                  // 1：自分が前、-1：銀河丸が前、0：まだ決まっていない
        float leaderCheckAt, lastTauntAt;
        readonly HashSet<string> radioDone = new HashSet<string>();
        float TimeLimit { get { return job.timeLimitSec - timeCut; } }

        // ---- 実在の高速道路の長距離便 ----
        CourseInfo cityCourse;
        GameObject cityRoot;
        NaviMap.MapData cityMap;
        GameObject skyline;
        RealHighwayBuilder.Result hw;
        float fatigueScale = 1f;
        const string HighwayResource = "Highways/tomei_meishin";
        string serviceText;
        float serviceFuelBought;
        int serviceYen;

        /// <summary>SA・PA：給油所や駐車場で停まっている間、給油・休憩する。</summary>
        RealHighwayBuilder.RestStop autoRest;       // 自動運転で立ち寄っている SA・PA
        bool autoRestDone;

        /// <summary>自動運転中、燃料が少ないか疲れていたら、次の SA・PA に寄る（給油は SA だけ）。</summary>
        void UpdateAutoRest()
        {
            if (hw == null || !truck.Autopilot) return;
            if (autoRest == null)
            {
                foreach (RealHighwayBuilder.RestStop r in hw.rests)
                {
                    float ahead = r.sDiverge - hw.streamer.PlayerS;
                    if (ahead < 260f || ahead > 700f || r.route == null) continue;
                    bool needFuel = r.fuel && state.fuel < 10f;
                    bool needRest = state.fatigue > 50f;
                    if (!needFuel && !needRest) continue;
                    autoRest = r;
                    autoRestDone = false;
                    truck.AutoRoute = r.route;
                    truck.AutoSpeed = r.speed;
                    ShowToast("自動運転：" + r.label + "に寄ります（" + (needFuel ? "給油" : "休憩") + "）");
                    break;
                }
                return;
            }
            // 給油・休憩が終わったら出発
            if (!autoRestDone)
            {
                ServiceZone z = ServiceZone.Current;
                bool done = z != null && truck.SpeedKmh < 2f &&
                    (z.kind == ServiceZone.Kind.Fuel ? state.fuel >= state.TankLiters - 0.05f : state.fatigue <= 0.5f);
                if (done)
                {
                    autoRestDone = true;
                    truck.AutoSpeed = autoRest.resumeSpeed;
                    ShowToast("自動運転：本線に戻ります");
                }
            }
            if (hw.streamer.PlayerS > autoRest.sMerge + 220f) autoRest = null;
        }

        void UpdateService()
        {
            UpdateAutoRest();
            ServiceZone z = ServiceZone.Current;
            serviceText = null;
            if (z == null) { serviceFuelBought = 0f; serviceYen = 0; if (truck.SpeedKmh > 20f) talkedZone = null; return; }
            bool stopped = truck.SpeedKmh < 2f;
            if (z.kind == ServiceZone.Kind.Fuel)
            {
                if (!stopped) { serviceText = "<color=#9fe8ff>給油所：停まると給油（1L " + Tuning.FuelPricePerLiter + "円）</color>"; return; }
                float room = state.TankLiters - state.fuel;
                if (room <= 0.01f) { serviceText = "<color=#66ff99>満タン！（" + serviceFuelBought.ToString("F1") + "L・" + Yen(serviceYen) + "）</color>"; return; }
                float add = Mathf.Min(room, 5f * Time.deltaTime);
                state.fuel += add;
                serviceFuelBought += add;
                int pay = Mathf.CeilToInt(serviceFuelBought * Tuning.FuelPricePerLiter) - serviceYen;
                state.money -= pay;
                serviceYen += pay;
                serviceText = "<color=#9fe8ff>給油中… " + state.fuel.ToString("F1") + " / " + state.TankLiters.ToString("F0") + "L（" + Yen(serviceYen) + "）</color>";
            }
            else
            {
                if (!stopped) { serviceText = "<color=#ffe08a>" + z.label + "：停まると休憩（疲れがとれる）</color>"; return; }
                // 停まったら、顔なじみと少し話す（派手な車には写真好きも寄ってくる：評判 +1）
                if (talkedZone != z && radio != null)
                {
                    talkedZone = z;
                    bool fan;
                    RoadsideTalk.PaTalk((who, line) => radio.Say(who, line), state.Looks, out fan);
                    if (fan) { state.AddFame(job != null ? job.areaId : AreaCatalog.HomeId, 1); ShowToast("PAで愛車を撮ってもらった（評判 +1）"); }
                }
                state.fatigue = Mathf.Max(0f, state.fatigue - 7f * Time.deltaTime);
                serviceText = state.fatigue > 0.5f
                    ? "<color=#ffe08a>休憩中… 疲労 " + state.fatigue.ToString("F0") + "%</color>"
                    : "<color=#66ff99>すっきりした！ 本線へ戻ろう</color>";
            }
        }
        int pickFrom = -1, pickTo = -1;
        ServiceZone talkedZone;         // 顔なじみと話した PA（同じ所で何度も話さない）
        Vector2 pickScroll;
        Texture2D frameTex;

        Phase phase;
        JobDef job;
        LoadBalance balance = LoadBalance.Center;
        bool strapped;
        float elapsed;
        float stuckTimer;
        float rolledTimer;
        float remainingDistance;
        float remainingTimer;
        string toast = "";
        float toastUntil;

        string resultTitle = "";
        readonly List<string> resultLines = new List<string>();

        // ---- IMGUI ----
        Font font;
        GUIStyle sLabel, sSmall, sTitle, sHead, sButton, sPanel, sHud;
        Texture2D panelTex;

        // =====================================================================
        // 起動
        // =====================================================================
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            // この全部入りの GameManager は動作確認用の SampleScene だけで動く（本番のシーンは MainGameManager が進める）
            if (SceneManager.GetActiveScene().name != GameScenes.TestScene) return;

            // 開いているシーンの既存オブジェクトは休ませる（ポストプロセス用の Volume だけ残す）
            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name.Contains("Volume")) continue;
                go.SetActive(false);
            }

            Prim.ClearCache();
            GameObject root = new GameObject("DekotoraLegend");
            instance = root.AddComponent<GameManager>();
        }

        void Awake()
        {
            SetupEnvironment();
            NaviMap.ClearMapData();
            course = CourseBuilder.Build(transform);
            cityCourse = course;
            Transform cr = transform.Find("Course");
            cityRoot = cr != null ? cr.gameObject : null;
            cityMap = NaviMap.Capture();
            skyline = SkylineRing.Create(transform, new Color(0.035f, 0.04f, 0.085f)).gameObject;
            truck = TruckController.Create(transform);
            TrafficCar.Player = truck.Body;   // 一般車が、後ろから迫るトラックに道を譲るため
            truck.Incident += ShowToast;
            mirrors = SideMirrors.Create(truck.transform);

            SetupCamera();
            painter = SignPainter.Create(transform);
            design = CustomDesign.Load();
            painter.Custom = design;
            editor = DesignEditor.Attach(gameObject);
            styler = TruckStyler.Attach(truck, painter);
            look = TruckLook.Load();
            styler.Apply(look);
            lightShow = DecoLightShow.Attach(truck, styler);
            damageFx = DamageEffects.Attach(truck);
            photo = PhotoMode.Attach(gameObject, cam, truck, lightShow);
            ThoughtBubbles.Hidden = () => photo.Active || phase != Phase.Driving;   // 一般車の思考吹き出しは走っている間だけ
            radio = RadioChatter.Attach(gameObject, truck);
            radio.Hidden = () => photo.Active || phase != Phase.Driving;
            rainFx = RainFX.Attach(gameObject, truck, cam.cam);
            signals = TruckSignals.Attach(truck);
            signals.SetHorn(PartCatalog.Get(look.PartIn(PartCategory.Horn)) as HornPart);
            manners = truck.gameObject.AddComponent<LaneEtiquette>();
            manners.truck = truck;
            manners.signals = signals;
            manners.Course = () => course;
            manners.NaviIndex = () => navi != null ? navi.CurrentIndex : 0;
            manners.Running = () => phase == Phase.Driving && !photo.Active;
            manners.Toast = ShowToast;
            digest = gameObject.AddComponent<RunDigest>();
            digest.truck = truck;
            digest.chase = cam;
            digest.Traffic = () => course.traffic;
            digest.Rival = () => rival != null ? rival.gameObject : null;
            truck.Incident += digest.OnIncident;
            manners.Moment = digest.Mark;
            navi = NaviMap.Create(transform, course, truck.transform);
            ShowNaviInCab();
            if (course.rivalRoute != null)
            {
                RivalTruck.Player = truck.transform;
                rival = RivalTruck.Create(transform, course.rivalRoute, course.rivalSpeed, course.rivalGoalIndex,
                    course.routeStopIndex, course.routeStopSignal, course.routeStopAxis);
                navi.SetRival(rival.transform);
            }
            NightVisuals.Setup(cam.cam, truck.transform, transform, CourseBuilder.RoadMaterials);

            audioCtl = gameObject.AddComponent<EngineAudio>();
            EngineAudio.NowPlaying = n => ShowToast(n.Length > 0 ? "♪ カセット：" + n : "カセットを止めた");
            audioCtl.truck = truck;

            state = new PlayerState();
            SyncGarageParts();
            TimeOfDay.Load();
            environment = SceneEnvironment.FindOrCreate(cam.cam, mainLight, moonObj);
            environment.Changed += p => { if (cityLights != null) cityLights.SetLevel(p.cityLights); };
            RefreshAtmosphere();
            EnterMenu(Phase.JobSelect);
        }

        /// <summary>時間帯（空・太陽・霧・街の明かり）と雨を、今の設定に合わせ直す。</summary>
        void RefreshAtmosphere()
        {
            if (cam == null || environment == null) return;
            // 時間帯の環境プリセット・雨・街の明かりをかけ直す（高速道路では遠くまで描くので、遠くの霧の値になる。街は調べ直す）
            EnvironmentPreset preset = TimeOfDay.Preset;
            environment.Apply(preset);
            if (rainFx != null)
            {
                rainFx.SetWeather(state != null ? state.weather : WeatherKind.Clear);
            }
            cityLights = CityLights.Apply(transform, preset != null ? preset.cityLights : 1f,
                truck != null ? truck.transform : null, rival != null ? rival.transform : null);
        }

        void SetupEnvironment()
        {
            // 空・まわりの明るさ・霧・映り込みは、時間帯の環境プリセットが受け持つ（RefreshAtmosphere）

            GameObject moon = new GameObject("Moonlight");
            moon.transform.SetParent(transform, false);
            moon.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            Light l = moon.AddComponent<Light>();
            mainLight = l;
            l.type = LightType.Directional;
            l.color = new Color(0.6f, 0.7f, 1f);
            l.intensity = 0.35f;
            l.shadows = LightShadows.Soft;

            // 月
            moonObj = Prim.Sphere("Moon", transform, new Vector3(-500f, 520f, 1900f), 46f, Prim.Mat(new Color(0.95f, 0.95f, 0.85f), 2.2f));
        }

        void SetupCamera()
        {
            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            go.transform.SetParent(transform, false);
            Camera c = go.AddComponent<Camera>();
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color(0.035f, 0.04f, 0.085f);
            c.nearClipPlane = 0.2f;
            c.farClipPlane = 1400f;
            c.fieldOfView = 60f;
            c.cullingMask = ~((1 << NaviMap.NaviLayer) | (1 << SignPainter.SignLayer));
            go.AddComponent<AudioListener>();
            cam = go.AddComponent<ChaseCamera>();
            cam.target = truck.transform;
            cam.targetBody = truck.Body;
            cam.cam = c;

            // URP の場合はポストプロセス（ブルーム等）を有効にする。URP が無くても動くようリフレクションで行う
            try
            {
                Type t = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
                if (t != null)
                {
                    Component data = go.GetComponent(t);
                    if (data == null) data = go.AddComponent(t);
                    System.Reflection.PropertyInfo p = t.GetProperty("renderPostProcessing");
                    if (p != null) p.SetValue(data, true, null);
                }
            }
            catch (Exception)
            {
                // 見た目だけの設定なので、失敗しても続行する
            }
        }

        // =====================================================================
        // 進行
        // =====================================================================
        void EnterMenu(Phase next)
        {
            if (hw != null) LeaveHighway();
            phase = next;
            if (radio != null) radio.Clear();
            if (next == Phase.JobSelect && state != null && rainFx != null)
            {
                // 今夜の天気を決める（雨の夜は報酬が上がるが、路面が滑り、荷崩れしやすい）
                state.weather = Weather.Roll();
                rainFx.SetWeather(state.weather);
            }
            course.StopTraffic();
            truck.SetParked(true);
            truck.Place(course.startPosition - Vector3.up * 0.1f, course.startRotation);
            truck.ApplyLoadout(state, null, LoadBalance.Center, false);
            if (rival != null) rival.Park(30f);
            cam.mode = CameraMode.Orbit;
        }

        void StartDriving()
        {
            if (strapped) state.money -= Tuning.StrapPrice;
            if (job.highway) EnterHighway(job);

            truck.SetParked(true);
            truck.Place(course.startPosition, course.startRotation);
            truck.ApplyLoadout(state, job, balance, strapped);
            course.StartTraffic();
            truck.SetParked(false);
            {
                DestinationData dd = DestinationCatalog.Get(job.destinationId);
                course.Select(dd != null ? Mathf.Clamp(dd.courseIndex, 0, Mathf.Max(0, course.destinations.Count - 1)) : 0);
            }
            if (rival != null)
            {
                rival.SetPath(course.rivalRoute, course.rivalSpeed, course.rivalGoalIndex,
                    course.routeStopIndex, course.routeStopSignal, course.routeStopAxis);
                rival.passRoom = course.rivalPassRoom;
            }
            // 高速料金（ETC）：出口の料金所を通ったときに精算する
            tollPaid = 0;
            TollBar.Passed = OnTollPassed;
            truck.AutoRoute = course.route;
            truck.AutoSpeed = course.routeSpeed;
            truck.AutoStopIndex = course.routeStopIndex;
            truck.AutoStopSignal = course.routeStopSignal;
            truck.AutoStopAxis = course.routeStopAxis;

            elapsed = 0f;
            if (manners != null) manners.ResetRun();
            if (digest != null) digest.BeginRun();
            remainingTimer = 0f;
            remainingDistance = course.Remaining(course.startPosition);
            stuckTimer = 0f;
            rolledTimer = 0f;
            phase = Phase.Driving;
            if (navi != null) navi.Active = true;
            if (rival != null)
            {
                rival.Park(30f);
                rival.Launch(2.5f);
                rivalAnnounced = false;
            }
            cam.mode = CameraMode.Chase;
            cam.Snap();
            string destName = DestName(job);
            ShowToast(rival != null
                ? "出発！ 「" + RivalTruck.RivalName + "」も" + destName + "を狙っている。先に着け！"
                : "出発！ " + job.name + "（納期 " + FormatTime(TimeLimit) + "）");

            // 無線と勝負の準備
            timeCut = 0f;
            extraReward = 0;
            extraOffered = false;
            extraPlanned = UnityEngine.Random.value < 0.65f;
            leader = 0;
            leaderCheckAt = 0f;
            lastTauntAt = -100f;
            radioDone.Clear();
            radio.Clear();
            radio.Say(RadioChatter.Dispatcher, job.name + "、出発確認。行き先は" + destName + "の" + DestPlace(job) + "だ。" +
                (state.raining ? "雨だからな、無理はするなよ。" : "気をつけてな。"));
            if (rival != null) radio.Say(RivalTruck.RivalName, Pick(RivalStartLines));
        }

        bool prewarmed;

        void Update()
        {
            // 案件選びの画面が出たら、首都高の建物データを先に読んでおく（最初の出発を速くする）
            if (!prewarmed && phase == Phase.JobSelect && Time.frameCount > 60)
            {
                prewarmed = true;
                ShutoBuildingSet.Prewarm();
            }
            if (phase == Phase.Design)
            {
                GameInput.MenuMode = true;
                if (!editor.IsOpen) phase = Phase.Garage;
                return;
            }
            UpdatePadMenu();
            if (phase == Phase.Garage) { UpdateGarage(); return; }
            // 運転席の視点では画面上のミラーを出さず、キャブ横のミラー本体に映す
            bool cabinView = cam != null && cam.mode == CameraMode.Cabin;
            if (mirrors != null) mirrors.Visible = phase == Phase.Driving && (mirrorsOn || cabinView);
            // 運転席の視点では車内灯を暗くして、窓の外を見やすくする（フロントガラスへの映り込みも減る）
            if (truck != null && truck.DomeLight != null)
            {
                if (domeBase < 0f) domeBase = truck.DomeLight.intensity;
                float want = cabinView && phase == Phase.Driving ? domeBase * 0.28f : domeBase;
                truck.DomeLight.intensity = Mathf.MoveTowards(truck.DomeLight.intensity, want, domeBase * 2f * Time.deltaTime);
            }
            if (cabinView != lastCabin) { lastCabin = cabinView; cabinSince = Time.time; }
            if (phase != Phase.Driving) return;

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
                remainingDistance = course.Remaining(truck.transform.position);
            }

            if (GameInput.GiveUpPressed) { FinishJob(false, "配送を断念した"); return; }
            if (state.damage >= 100f) { FinishJob(false, "車両が大破した"); return; }
            if (truck.MissedExit) { FinishJob(false, MissZone.Reason(truck.MissReason)); return; }
            if (elapsed > TimeLimit + 60f) { FinishJob(false, "大幅な遅延で受け取りを断られた"); return; }

            UpdateService();
            if (state.fuel <= 0f && truck.SpeedKmh < 1f && ServiceZone.Current == null) stuckTimer += Time.deltaTime; else stuckTimer = 0f;
            if (stuckTimer > 4f) { FinishJob(false, "ガス欠で立ち往生した"); return; }

            if (Vector3.Dot(truck.transform.up, Vector3.up) < 0.3f) rolledTimer += Time.deltaTime; else rolledTimer = 0f;
            if (rolledTimer > 3f) { FinishJob(false, "横転してしまった"); return; }

            if (rival != null && rival.Delivered && !rivalAnnounced)
            {
                rivalAnnounced = true;
                ShowToast("「" + RivalTruck.RivalName + "」に先を越された…！ それでも荷物は届けよう");
                radio.Say(RivalTruck.RivalName, Pick(RivalWinLines));
            }
            UpdateRace();
            UpdateRadio();

            if (truck.InDeliveryZone && truck.SpeedKmh < 3f) FinishJob(true, null);
        }

        void FinishJob(bool delivered, string failReason)
        {
            if (signals != null) signals.ResetAll();
            if (digest != null) digest.EndRun();
            if (navi != null) navi.Active = false;
            float cargo = truck.Cargo.Integrity;
            int popularity = state.AreaPopularity(job.areaId);
            int safety = state.SafetyCost;
            resultLines.Clear();

            if (delivered)
            {
                float late = elapsed - TimeLimit;
                float timeFactor = (late <= 0f) ? 1f : (late <= 30f ? 0.6f : 0.3f);
                int basePay = Mathf.RoundToInt(job.reward * timeFactor);
                // 鮮魚は鮮度で値が変わる（100% で満額、20% で 6 割）
                float fresh = CargoState.IsFresh(job) ? CargoState.Freshness(job, state, elapsed, TimeLimit) : -1f;
                if (fresh >= 0f) basePay = Mathf.RoundToInt(basePay * Mathf.Lerp(0.6f, 1f, (fresh - 20f) / 80f));
                int cargoLoss = Mathf.RoundToInt((100f - cargo) / 100f * job.penalty);
                bool showcase = late <= 0f && cargo >= 80f;
                int popBonus = showcase ? Mathf.RoundToInt(job.reward * popularity / 200f) : 0;
                // ライバルとの勝負：先に着けば賞金（連勝で上がる）。負けると取引先の評価が下がる
                bool rivalLost = rival != null && !rival.Delivered;
                string oldTitle = state.RivalTitle;
                if (rival != null)
                {
                    if (rivalLost) { state.rivalWins++; state.rivalStreak++; }
                    else { state.rivalLosses++; state.rivalStreak = 0; }
                }
                int rivalBonus = rivalLost ? 10000 + Mathf.RoundToInt(job.reward * 0.2f / 1000f) * 1000 + (state.rivalStreak - 1) * 5000 : 0;
                int rivalPenalty = (rival != null && rival.Delivered) ? Mathf.RoundToInt(basePay * 0.2f) : 0;
                int extra = timeFactor >= 1f ? extraReward : extraReward / 2;
                int income = basePay + popBonus + rivalBonus + extra - rivalPenalty - cargoLoss - safety;

                int trustDelta;
                if (late <= 0f && cargo >= 90f) trustDelta = 8;
                else if (late <= 0f) trustDelta = 4;
                else if (late <= 30f) trustDelta = -5;
                else trustDelta = -10;

                int fameDelta = showcase ? Mathf.RoundToInt(state.Looks / 10f) : 0;
                if (rivalLost) fameDelta += 5;
                if (rivalPenalty > 0) trustDelta -= 2;
                // 運転マナー（割り込み・分岐直前の車線変更で信頼が下がり、サンキューハザードで評判が上がる）
                if (manners != null) { trustDelta += manners.TrustDelta; fameDelta += manners.FameDelta; }

                state.money += income;
                trustDelta = state.AddTrust(job.areaId, trustDelta);   // 下限 0 で止まった分は数えない
                state.AddFame(job.areaId, fameDelta);
                state.deliveries++;
                state.MarkCleared(job.id);

                resultTitle = (late <= 0f) ? "納品完了" : "納品完了（遅延）";
                resultLines.Add("所要時間　" + FormatTime(elapsed) + " ／ 納期 " + FormatTime(TimeLimit)
                    + (late > 0f ? "　<color=#ff6655>" + late.ToString("F0") + "秒遅れ</color>" : "　<color=#66ff99>間に合った</color>"));
                resultLines.Add("荷物の状態　" + cargo.ToString("F0") + "%" + (fresh >= 0f ? "　／　鮮度　" + fresh.ToString("F0") + "%" : ""));
                string meet = RoadsideTalk.Encounter(DestName(job) + DestPlace(job), job.cargoKind, late <= 0f, cargo);
                if (meet.Length > 0) resultLines.Add("<color=#ffe08a>" + meet + "</color>");
                resultLines.Add("");
                resultLines.Add("報酬　+" + Yen(basePay) + (timeFactor < 1f ? "（遅延で減額）" : ""));
                if (popBonus > 0) resultLines.Add("看板車両ボーナス（人気 " + popularity + "）　+" + Yen(popBonus));
                else if (popularity > 0) resultLines.Add("看板車両ボーナス　なし（納期を守り、荷物80%以上で発生）");
                if (extra > 0) resultLines.Add("追加便の報酬　+" + Yen(extra) + (extra < extraReward ? "（遅延で半額）" : ""));
                if (rivalBonus > 0) resultLines.Add("<color=#66ff99>「" + RivalTruck.RivalName + "」に勝った！"
                    + (state.rivalStreak >= 2 ? "（" + state.rivalStreak + "連勝）" : "") + "　+" + Yen(rivalBonus) + "　評判+5</color>");
                if (rival != null)
                {
                    resultLines.Add("銀河丸との勝負　" + state.rivalWins + "勝" + state.rivalLosses + "敗");
                    if (state.RivalTitle != oldTitle && state.RivalTitle.Length > 0)
                        resultLines.Add("<color=#ffd24a><b>称号「" + state.RivalTitle + "」を手に入れた！</b></color>");
                }
                if (rivalPenalty > 0) resultLines.Add("<color=#ff6655>「" + RivalTruck.RivalName + "」に先を越された（取引先の評価が下がった）　-" + Yen(rivalPenalty) + "</color>");
                if (cargoLoss > 0) resultLines.Add("<color=#ff6655>荷物の損害　-" + Yen(cargoLoss) + "</color>");
                if (safety > 0) resultLines.Add("<color=#ff6655>保安コスト　-" + Yen(safety) + "</color>");
                if (tollPaid > 0) resultLines.Add("<color=#ff6655>高速料金（ETC・出口で精算済み）　-" + Yen(tollPaid) + "</color>");
                int net = income - tollPaid;
                resultLines.Add("<b>収益　" + (net >= 0 ? "+" : "-") + Yen(Mathf.Abs(net)) + "</b>");
                if (manners != null && manners.Summary().Length > 0) resultLines.Add(manners.Summary());
                resultLines.Add("");
                resultLines.Add("信頼　" + Signed(trustDelta) + "　／　評判（人気に加算）　" + Signed(fameDelta));
            }
            else
            {
                int fine = job.penalty / 2;
                if (rival != null) { state.rivalLosses++; state.rivalStreak = 0; }
                // 大破したらレッカーで運び、応急修理をする（損傷100%のままだと、次も出発してすぐ「大破」で終わる）
                int tow = 0;
                if (state.damage >= 100f) { tow = Tuning.TowPrice; state.damage = Tuning.TowRepairDamage; }
                state.money -= fine + safety + tow;
                // 信頼は 0 より下げない（0 未満だと最初の便まで受けられなくなり、先へ進めなくなる）
                int trustLoss = -state.AddTrust(job.areaId, -15);
                resultTitle = "配送失敗";
                resultLines.Add(failReason);
                resultLines.Add("");
                resultLines.Add("<color=#ff6655>違約金　-" + Yen(fine) + "</color>");
                if (safety > 0) resultLines.Add("<color=#ff6655>保安コスト　-" + Yen(safety) + "</color>");
                if (tollPaid > 0) resultLines.Add("<color=#ff6655>高速料金（ETC）　-" + Yen(tollPaid) + "</color>");
                if (tow > 0) resultLines.Add("<color=#ff6655>レッカー・応急修理　-" + Yen(tow) + "（損傷 " + Tuning.TowRepairDamage.ToString("F0") + "% まで直した）</color>");
                resultLines.Add("信頼　-" + trustLoss);
            }

            resultLines.Add("車両損傷　" + state.damage.ToString("F0") + "%　／　残り燃料　" + state.fuel.ToString("F1") + "L　／　疲労　" + state.fatigue.ToString("F0") + "%");

            course.StopTraffic();
            if (rival != null) rival.Stop();
            radio.Clear();
            truck.SetParked(true);
            cam.mode = CameraMode.Orbit;
            phase = Phase.Result;
        }

        // =====================================================================
        // ゲームパッドでのメニュー操作
        //   十字キー（左スティック）の上下で選ぶ、左右で選択肢を切り替える、A で決定、B で戻る。
        //   IMGUI のボタンを Btn / PadGrid で包み、呼ばれた順の番号で「選んでいる項目」を決める。
        //   決定は Repaint のときに true を返す（マウスのクリックと同じく、次のフレームで画面が切り替わる）。
        // =====================================================================
        int navFocus, navTotal, navCounter, navActivate = -1, navDelta, navScrollFrames;
        bool navBack, navFocusIsGrid;
        float navFocusY;
        Phase navPhase;
        Texture2D focusTex;

        void UpdatePadMenu()
        {
            GameInput.MenuMode = phase != Phase.Driving;
            if (phase != navPhase) { navPhase = phase; navFocus = 0; navActivate = -1; navDelta = 0; }
            if (phase == Phase.Driving || !GameInput.PadConnected) return;
            Vector2Int m = GameInput.MenuMove;
            int total = Mathf.Max(1, navTotal);
            if (m.y != 0)
            {
                navFocus = ((navFocus - m.y) % total + total) % total;
                navScrollFrames = 3;
            }
            else if (m.x != 0)
            {
                if (navFocusIsGrid) navDelta = m.x;
                else { navFocus = ((navFocus + m.x) % total + total) % total; navScrollFrames = 3; }
            }
            if (GameInput.MenuOkPressed) navActivate = navFocus;
            if (GameInput.MenuBackPressed) navBack = true;
            if (navScrollFrames > 0 && --navScrollFrames == 0)
            {
                // 選んだ項目が見えるように、一覧をスクロールする
                float y = Mathf.Max(0f, navFocusY - 260f);
                jobScroll.y = y;
                garageScroll.y = y;
                prepScroll.y = y;
            }
        }

        bool NavShow { get { return GameInput.PadConnected && phase != Phase.Driving; } }

        void DrawFocus(Rect r)
        {
            if (focusTex == null)
            {
                focusTex = new Texture2D(1, 1);
                focusTex.SetPixel(0, 0, Color.white);
                focusTex.Apply();
            }
            Color c = GUI.color;
            GUI.color = new Color(1f, 0.82f, 0.25f, 0.95f);
            const float t = 4f;
            GUI.DrawTexture(new Rect(r.x - t, r.y - t, r.width + t * 2f, t), focusTex);
            GUI.DrawTexture(new Rect(r.x - t, r.yMax, r.width + t * 2f, t), focusTex);
            GUI.DrawTexture(new Rect(r.x - t, r.y, t, r.height), focusTex);
            GUI.DrawTexture(new Rect(r.xMax, r.y, t, r.height), focusTex);
            GUI.color = c;
        }

        bool Btn(string text, GUIStyle style, params GUILayoutOption[] opts)
        {
            int i = navCounter++;
            bool repaint = Event.current.type == EventType.Repaint;
            bool fire = false;
            if (repaint && GUI.enabled)
            {
                if (navActivate == i) { fire = true; navActivate = -1; }
                if (navBack && (text == "戻る" || text == "やめる")) { fire = true; navBack = false; }
            }
            bool clicked = GUILayout.Button(text, style, opts);
            if (repaint && NavShow && i == navFocus)
            {
                Rect r = GUILayoutUtility.GetLastRect();
                navFocusY = r.y;
                DrawFocus(r);
            }
            return clicked || fire;
        }

        /// <summary>選択肢の並び（SelectionGrid / Toolbar）。選んでいる間は十字キーの左右で切り替える。</summary>
        int PadGrid(int value, string[] names, int perRow, GUIStyle style, params GUILayoutOption[] opts)
        {
            int i = navCounter++;
            bool repaint = Event.current.type == EventType.Repaint;
            int v = value;
            if (repaint && i == navFocus && GUI.enabled)
            {
                navFocusIsGrid = true;
                if (navDelta != 0) { v = Mathf.Clamp(value + navDelta, 0, names.Length - 1); navDelta = 0; }
                if (navActivate == i) navActivate = -1;
            }
            int g = GUILayout.SelectionGrid(v, names, perRow, style, opts);
            if (repaint && NavShow && i == navFocus)
            {
                Rect r = GUILayoutUtility.GetLastRect();
                navFocusY = r.y;
                DrawFocus(r);
            }
            return g != value ? g : v;
        }

        // =====================================================================
        // 銀河丸との勝負と、無線
        // =====================================================================
        static readonly string[] RivalStartLines =
        {
            "よう新入り。今夜も先に行かせてもらうぜ。",
            "その電飾、見かけ倒しじゃなきゃいいがな！",
            "夜街道は俺の庭だ。ついて来られるもんなら来てみな。",
            "荷物より自分の心配をしな。じゃあな！",
        };
        static readonly string[] RivalPassedLines =
        {
            "なにっ…！ まだ勝負はついてねえぞ！",
            "ちっ、やるじゃねえか。だが出口までは長いぜ。",
            "抜いたくらいでいい気になるなよ！",
        };
        static readonly string[] RivalAheadLines =
        {
            "お先に失礼！ デコトラは飾りじゃねえんだよ。",
            "ミラーに映るのが精一杯だな！",
            "遅い遅い！ 荷物が腐っちまうぜ。",
        };
        static readonly string[] RivalWinLines =
        {
            "納品完了！ 今夜も俺の勝ちだな。",
            "悪いな、先に着いちまった。また来な。",
        };

        static string Pick(string[] lines) { return lines[UnityEngine.Random.Range(0, lines.Length)]; }

        /// <summary>雨の夜の条件を入れた案件（中身は JobGenerator）。</summary>
        JobDef Weathered(JobDef j) { return JobGenerator.Weathered(j, state.raining); }

        /// <summary>道なりで、銀河丸と自分のどちらが前か（抜いた・抜かれたを無線と表示で知らせる）。</summary>
        void UpdateRace()
        {
            if (rival == null || rival.Delivered || !rival.gameObject.activeInHierarchy) return;
            if (Time.time < leaderCheckAt) return;
            leaderCheckAt = Time.time + 0.25f;
            float mine = (navi != null && course.routeDist != null) ? course.routeDist[Mathf.Clamp(navi.CurrentIndex, 0, course.routeDist.Length - 1)] : 0f;
            float gap = rival.Traveled - mine;
            int now = gap < -8f ? 1 : (gap > 8f ? -1 : leader);
            if (now == leader || now == 0) return;
            bool first = leader == 0;
            leader = now;
            if (first && now == -1) return;           // 出だしは銀河丸が前（いつものこと）
            if (now == 1)
            {
                ShowToast("「" + RivalTruck.RivalName + "」を抜いた！ このまま逃げ切れ！");
                if (digest != null) digest.Mark("追い抜き", "銀河丸を追い抜き");
                if (Time.time - lastTauntAt > 8f) { radio.Say(RivalTruck.RivalName, Pick(RivalPassedLines)); lastTauntAt = Time.time; }
            }
            else
            {
                ShowToast("「" + RivalTruck.RivalName + "」に抜き返された！");
                if (Time.time - lastTauntAt > 8f) { radio.Say(RivalTruck.RivalName, Pick(RivalAheadLines)); lastTauntAt = Time.time; }
            }
        }

        /// <summary>道の途中の無線：工事の知らせ、出口の念押し、追加便の相談、届け先からの声。</summary>
        void UpdateRadio()
        {
            if (course.route == null || course.routeDist == null) return;
            float total = course.routeDist[course.routeDist.Length - 1];
            float progress = total - remainingDistance;
            foreach (NaviCue c in course.cues)
            {
                float d = course.routeDist[Mathf.Clamp(c.index, 0, course.routeDist.Length - 1)] - progress;
                if (c.text.StartsWith("工事") && d < 480f && d > 0f && Once("work"))
                    radio.Say(RadioChatter.Buddy, "こちら浪花丸。この先の工事で右の1車線だけになってるぞ。"
                        + (rival != null ? "銀河丸もそこで詰まるはずだ、狙い目だぜ！" : "幅に気をつけろよ。"));
                if (c.text.StartsWith("事故") && d < 900f && d > 0f && Once("accident"))
                    radio.Say(RadioChatter.Buddy, "こちら浪花丸。この先で事故だ、左の車線がふさがってる。早めに右へ寄っとけ！"
                        + (rival != null ? "銀河丸より先に抜けちまえ。" : ""));
                if ((c.text.StartsWith("事故") || c.text.StartsWith("渋滞")) && d < 900f && d > 0f && hw != null && hw.jamDelaySec > 0f && Once("jamtime"))
                {
                    timeCut -= hw.jamDelaySec;
                    radio.Say(RadioChatter.Dispatcher, "届け先には渋滞のことを連絡しておいた。納期を" + Mathf.CeilToInt(hw.jamDelaySec) + "秒延ばしてもらったぞ。");
                }
                if (c.text.StartsWith("渋滞") && d < 900f && d > 0f && Once("jam"))
                    radio.Say(RadioChatter.Dispatcher, "この先、渋滞してるらしい。焦らず車間をあけて走れよ。納期は気にしすぎるな。");
                if (job.highway && (c.text.Contains("出口　左へ") || c.text.Contains("出口　右へ")) && d < 700f && d > 0f && Once("exit"))
                    radio.Say(RadioChatter.Dispatcher, job.destLabel + "で降りるぞ。左の車線から出口だ。通り過ぎるなよ！");
                if (c.text.StartsWith("市場出口") && d < 650f && d > 0f && Once("exit"))
                    radio.Say(RadioChatter.Dispatcher, "市場出口で降りろよ。左の車線だ。通り過ぎたら次は30km先だぞ。");
            }
            if (state.raining && elapsed > 14f && Once("rain"))
                radio.Say(RadioChatter.Buddy, "雨で路面がツルツルだ。カーブの手前でしっかり落とせよ。荷台もしっかりな。");
            if (state.damage >= 50f && Once("damage"))
                radio.Say(RadioChatter.Dispatcher, "おい、車から煙が出てるって連絡が来たぞ！ 無理せず届けてくれ。");

            // 追加便の相談（1回だけ。受けると報酬が増え、納期が短くなる）
            if (extraPlanned && !extraOffered && progress > 1400f && remainingDistance > 900f && !radio.Busy)
            {
                extraOffered = true;
                int pay = Mathf.RoundToInt(job.reward * 0.35f / 1000f) * 1000;
                const float cut = 20f;
                radio.Ask(RadioChatter.Dispatcher,
                    DestName(job) + "で急ぎの追加の荷がある。一緒に積んでくれ。報酬+" + Yen(pay) + "、ただし納期は" + cut.ToString("F0") + "秒早まる。受けるか？",
                    () => { extraReward = pay; timeCut += cut; ShowToast("追加便を受けた（報酬+" + Yen(pay) + "・納期-" + cut.ToString("F0") + "秒）"); },
                    () => radio.Say(RadioChatter.Dispatcher, "わかった、ほかを当たる。本便を頼んだぞ。"));
            }

            // 届け先からの声
            if (hw != null)
            {
                foreach (RealHighwayBuilder.RestStop r in hw.rests)
                {
                    float ahead = r.sDiverge - hw.streamer.PlayerS;
                    if (ahead < 450f || ahead > 900f) continue;
                    bool lowFuel = r.fuel && state.fuel < 12f;
                    bool tired = state.fatigue > 45f;
                    if ((lowFuel || tired) && Once("rest_" + r.label))
                        radio.Say(RadioChatter.Dispatcher, lowFuel
                            ? "燃料が心細いな。この先の" + r.label + "で給油していけ。左の車線から入れるぞ。"
                            : "だいぶ疲れてるだろ。この先の" + r.label + "でひと休みしていけ。");
                }
            }
            if (remainingDistance < 320f && Once("arrive"))
            {
                if (job.highway)
                {
                    radio.Say(job.destPlace, "長旅おつかれさん！ 出口を降りた先の構内、緑の枠に着けてくれ。");
                    return;
                }
                DestinationData dest = DestinationCatalog.Get(job.destinationId);
                if (dest != null && !string.IsNullOrEmpty(dest.radioLine))
                    radio.Say(string.IsNullOrEmpty(dest.radioCaller) ? dest.placeName : dest.radioCaller, dest.radioLine);
            }
        }

        bool Once(string key) { return radioDone.Add(key); }

        static string DestName(JobDef j) { return Destinations.Name(j); }
        static string DestPlace(JobDef j) { return Destinations.Place(j); }

        string HighwayRouteText(JobDef j)
        {
            HighwayRoute r = HighwayRoute.Load(j.highwayRoute);
            if (r == null) return "";
            HighwayRoute.Joint a = r.Joints[j.fromJoint], b = r.Joints[j.toJoint];
            float dir = b.s >= a.s ? 1f : -1f;
            string side = b.OutSide(dir) > 0 ? "右" : "左";
            bool shuto = a.shuto || b.shuto;
            string scale = shuto ? (b.shuto && a.shuto ? "首都高は実際の大きさ" : "首都高は実際の大きさ、東名・名神は約1/20") : "ゲームでは約1/20に縮めてある";
            return r.Name + "　" + a.Label + " → " + b.Label + "（実際の距離 約" + j.realKm.ToString(j.realKm < 10f ? "F1" : "F0") + "km。" + scale + "）\n"
                + "料金所 → 加速車線から本線へ合流 → 案内標識の出口を確認しながら走る → " + b.Label + " の出口（" + side + "車線）→ 物流センターで停車\n"
                + "出口を通り過ぎると配送失敗。青い案内標識が見えたら" + side + "車線へ。" + (b.OutSide(dir) > 0 ? "（首都高には右側の出口もある）" : "")
                + "\n高速料金（大型車・ETC）約" + Yen(RealHighwayBuilder.TollYen(r, j.fromJoint, j.toJoint)) + "　出口の料金所で所持金から精算";
        }

        /// <summary>選んだ区間の長距離便を作る（中身は JobGenerator）。</summary>
        JobDef MakeHighwayJob(HighwayRoute r, int from, int to)
        {
            JobDef j = JobGenerator.Highway(r, HighwayResource, from, to);
            // 難所 JCT と、またぐ車線の数で難度★を決め、難しいほど報酬を上げる（1 段で +8%）
            JctDifficulty.Result d = JctDifficulty.Evaluate(r, from, to);
            if (j != null && d.stars > 1) j.reward = Mathf.RoundToInt(j.reward * (1f + 0.08f * (d.stars - 1)) / 100f) * 100;
            return j;
        }

        void EnterHighway(JobDef j)
        {
            HighwayRoute r = HighwayRoute.Load(j.highwayRoute);
            if (r == null) return;
            if (hw != null) LeaveHighway();
            cityCourse.StopTraffic();
            if (cityRoot != null) cityRoot.SetActive(false);
            if (skyline != null) skyline.SetActive(false);
            Material[] rm = CourseBuilder.RoadMaterials;
            hw = RealHighwayBuilder.Build(transform, r, j.fromJoint, j.toJoint, rm[0], rm.Length > 1 ? rm[1] : rm[0]);
            hw.streamer.Truck = truck.transform;
            autoRest = null;
            course = hw.info;
            cam.cam.farClipPlane = 6000f;
            RefreshAtmosphere();
            TruckController.FuelScale = 0.3f;
            fatigueScale = 0.22f;
            RecreateNavi();
        }

        void LeaveHighway()
        {
            if (hw != null && hw.root != null) Destroy(hw.root);
            hw = null;
            course = cityCourse;
            if (cityRoot != null) cityRoot.SetActive(true);
            if (skyline != null) skyline.SetActive(true);
            cam.cam.farClipPlane = 1400f;
            RefreshAtmosphere();
            TruckController.FuelScale = 1f;
            fatigueScale = 1f;
            NaviMap.Restore(cityMap);
            RecreateNavi();
            course.Select(0);
            if (rival != null)
            {
                rival.SetPath(course.rivalRoute, course.rivalSpeed, course.rivalGoalIndex,
                    course.routeStopIndex, course.routeStopSignal, course.routeStopAxis);
                rival.passRoom = course.rivalPassRoom;
            }
        }

        // ---- 高速料金（ETC）----
        int tollPaid;

        void OnTollPassed(bool exit)
        {
            if (phase != Phase.Driving || hw == null) return;
            if (!exit)
            {
                ShowToast("ETC　ピンポーン　高速に入った（料金は出口の料金所で精算）");
                return;
            }
            if (tollPaid > 0) return;
            int fee = hw.tollYen;
            if (fee <= 0) return;
            state.money -= fee;
            tollPaid = fee;
            ShowToast("ETC　高速料金 " + Yen(fee) + " を精算した");
        }

        void RecreateNavi()
        {
            if (navi != null) Destroy(navi.gameObject);
            navi = NaviMap.Create(transform, course, truck.transform);
            if (rival != null) navi.SetRival(rival.transform);
            ShowNaviInCab();
        }

        // ---- 長距離便：路線と IC を選ぶ ----
        void DrawRoutePick(float w, float h)
        {
            HighwayRoute r = HighwayRoute.Load(HighwayResource);
            BeginPanel(new Rect(40f, 90f, w - 80f, h - 130f));
            GUILayout.Label("長距離便：実在の高速道路", sTitle);
            if (r == null)
            {
                GUILayout.Label("路線データが見つからない（Resources/" + HighwayResource + "）", sLabel);
                if (Btn("戻る", sButton, GUILayout.Height(48f))) phase = Phase.JobSelect;
                EndPanel();
                return;
            }
            GUILayout.Label("路線：" + r.Name + "（谷町JCT〜西宮）　首都高3号は実際の大きさ　出典：国土数値情報（高速道路時系列データ）・国土地理院 標高タイル・© OpenStreetMap contributors・3D都市モデル（Project PLATEAU）東京都23区（国土交通省）をインディゴ株式会社が加工したデータ（CC BY 4.0）", sSmall);
            List<int> ids = new List<int>();
            List<string> names = new List<string>();
            for (int i = 0; i < r.Joints.Count; i++)
            {
                if (!r.Joints[i].Selectable) continue;
                ids.Add(i);
                names.Add(r.Joints[i].Label);
            }
            int fromSel = ids.IndexOf(pickFrom), toSel = ids.IndexOf(pickTo);
            if (fromSel < 0) { fromSel = 0; pickFrom = ids[0]; }
            if (toSel < 0) { toSel = ids.IndexOf(ids.Find(k => r.Joints[k].name == "名古屋")); if (toSel < 0) toSel = ids.Count - 1; pickTo = ids[toSel]; }

            pickScroll = GUILayout.BeginScrollView(pickScroll, GUILayout.Height(h - 470f));
            GUILayout.Label("<b>出発IC</b>（ここの料金所から乗る）", sLabel);
            fromSel = PadGrid(fromSel, names.ToArray(), 6, sButton, GUILayout.Height(Mathf.Ceil(names.Count / 6f) * 44f));
            GUILayout.Space(10f);
            GUILayout.Label("<b>到着IC</b>（ここで降りて物流センターへ）", sLabel);
            toSel = PadGrid(toSel, names.ToArray(), 6, sButton, GUILayout.Height(Mathf.Ceil(names.Count / 6f) * 44f));
            GUILayout.EndScrollView();
            pickFrom = ids[fromSel];
            pickTo = ids[toSel];

            GUILayout.Space(8f);
            HighwayRoute.Joint a = r.Joints[pickFrom], b = r.Joints[pickTo];
            float pdir = b.s >= a.s ? 1f : -1f;
            string why = "";
            if (pickFrom == pickTo) why = "出発と到着に別の出入口を選んでください";
            else if (!a.CanEnter(pdir)) why = a.Label + " には" + (pdir > 0f ? "下り（西）" : "上り（都心）") + "方面の入口がありません";
            else if (!b.CanExit(pdir)) why = b.Label + " には" + (pdir > 0f ? "下り（西）" : "上り（都心）") + "方面の出口がありません";
            else if ((b.OutS(pdir) - a.InS(pdir)) * pdir < 500f || r.RealKmBetween(a.InS(pdir), b.OutS(pdir)) < 1.5f) why = "出発と到着が近すぎます（1.5km 以上はなれた所を選んでください）";
            bool ok = why.Length == 0;
            if (ok)
            {
                JobDef preview = Weathered(MakeHighwayJob(r, pickFrom, pickTo));
                GUILayout.Label(a.Label + " → " + b.Label + "　<color=#9fd8ff>実際の距離 約" + preview.realKm.ToString("F0") + "km</color>　"
                    + "納期 " + FormatTime(preview.timeLimitSec) + "　報酬 <color=#ffd24a>" + Yen(preview.reward) + "</color>　荷物：" + preview.cargoName
                    + "\n" + JctDifficulty.Describe(JctDifficulty.Evaluate(r, pickFrom, pickTo)), sLabel);
            }
            else GUILayout.Label("<color=#ff8866>" + why + "</color>", sLabel);
            GUI.enabled = ok;
            if (Btn("この区間の仕事を確認する", sButton, GUILayout.Height(56f)))
            {
                job = Weathered(MakeHighwayJob(r, pickFrom, pickTo));
                phase = Phase.CargoCheck;
            }
            GUI.enabled = true;
            if (Btn("戻る", sButton, GUILayout.Height(48f))) phase = Phase.JobSelect;
            EndPanel();
        }

        static string RouteText(JobDef j)
        {
            const string hw = "入口ランプ → 本線へ合流 → 工事の車線規制（右車線のみ）→ S字カーブ → 左車線から市場出口へ\n→ ";
            const string tail = "\n出口を通り過ぎると配送失敗。案内標識を見て、早めに左車線へ。";
            DestinationData d = DestinationCatalog.Get(j.destinationId);
            if (d == null) return hw + "（届け先 " + j.destinationId + " が無い）" + tail;
            return "配送先まで約" + d.approxKm.ToString("F1") + "km。" + hw + d.routeNote + tail;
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
            look.lightPattern = p;
            look.Save();
            ShowToast("電飾：" + DecoLightShow.PatternNames[p]);
        }

        void ShowToast(string message)
        {
            toast = message;
            toastUntil = Time.time + 3.5f;
        }

        // =====================================================================
        // 画面表示（IMGUI。仮UI）
        // =====================================================================
        static string Yen(int v) { return "¥" + v.ToString("N0"); }
        static string Signed(int v) { return (v >= 0 ? "+" : "") + v; }

        static string FormatTime(float sec)
        {
            int s = Mathf.Max(0, Mathf.FloorToInt(sec));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        static string FragilityText(float f)
        {
            if (f < 0.8f) return "丈夫";
            if (f < 1.5f) return "ふつう";
            return "とても壊れやすい";
        }

        void EnsureStyles()
        {
            if (sLabel != null) return;

            font = Font.CreateDynamicFontFromOSFont(
                new[] { "Yu Gothic UI", "Meiryo UI", "Meiryo", "MS Gothic", "Hiragino Sans", "Noto Sans CJK JP" }, 28);

            panelTex = new Texture2D(1, 1);
            panelTex.SetPixel(0, 0, new Color(0.02f, 0.02f, 0.04f, 0.82f));
            panelTex.Apply();

            sLabel = new GUIStyle(GUI.skin.label);
            sLabel.font = font;
            sLabel.fontSize = 26;
            sLabel.richText = true;
            sLabel.wordWrap = true;
            sLabel.normal.textColor = Color.white;

            sSmall = new GUIStyle(sLabel);
            sSmall.fontSize = 21;
            sSmall.normal.textColor = new Color(0.8f, 0.82f, 0.88f);

            sHead = new GUIStyle(sLabel);
            sHead.fontSize = 30;
            sHead.fontStyle = FontStyle.Bold;

            sTitle = new GUIStyle(sLabel);
            sTitle.fontSize = 44;
            sTitle.fontStyle = FontStyle.Bold;

            sHud = new GUIStyle(sLabel);
            sHud.fontSize = 28;

            sButton = new GUIStyle(GUI.skin.button);
            sButton.font = font;
            sButton.fontSize = 26;
            sButton.richText = true;
            sButton.padding = new RectOffset(18, 18, 10, 10);

            sPanel = new GUIStyle(GUI.skin.box);
            sPanel.normal.background = panelTex;
        }

        void BeginPanel(Rect r)
        {
            GUI.Box(r, GUIContent.none, sPanel);
            GUILayout.BeginArea(new Rect(r.x + 28f, r.y + 20f, r.width - 56f, r.height - 40f));
        }

        void EndPanel()
        {
            GUILayout.EndArea();
        }

        void OnGUI()
        {
            if (photo != null && photo.Active) return;   // 撮影モード中は PhotoMode が表示する
            if (phase == Phase.Design) return;            // 絵柄エディタが表示する
            EnsureStyles();
            navCounter = 0;
            if (Event.current.type == EventType.Repaint) navFocusIsGrid = false;
            try { DrawAll(); }
            finally
            {
                if (Event.current.type == EventType.Repaint)
                {
                    navTotal = navCounter;
                    navBack = false;          // 戻るボタンのない画面では捨てる
                }
            }
        }

        void DrawAll()
        {

            // 1080p 基準の座標で描いて、画面サイズに合わせて拡大縮小する
            // 横幅が足りない画面では全体を縮めて、パネルが重ならないようにする
            float scale = Mathf.Min(Screen.height / 1080f, Screen.width / 1760f);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            float h = Screen.height / scale;

            if (phase == Phase.Driving)
            {
                DrawHud(w, h);
            }
            else
            {
                DrawStatusBar(w);
                switch (phase)
                {
                    case Phase.JobSelect: DrawJobSelect(h); break;
                    case Phase.CargoCheck: DrawCargoCheck(h); break;
                    case Phase.VehiclePrep: DrawVehiclePrep(w, h); break;
                    case Phase.Garage: DrawGarage(w, h); break;
                    case Phase.Loading: DrawLoading(h); break;
                    case Phase.Result: DrawResult(w, h); break;
                    case Phase.RoutePick: DrawRoutePick(w, h); break;
                }
            }

            if (Time.time < toastUntil)
            {
                Rect r = new Rect(w * 0.5f - 520f, 130f, 1040f, 64f);
                GUI.Box(r, GUIContent.none, sPanel);
                GUIStyle centered = new GUIStyle(sHud);
                centered.alignment = TextAnchor.MiddleCenter;
                GUI.Label(r, toast, centered);
            }
        }

        void DrawStatusBar(float w)
        {
            Rect r = new Rect(0f, 0f, w, 64f);
            GUI.Box(r, GUIContent.none, sPanel);
            string text = "『デコトラ・レジェンド』章1　｜　所持金 " + Yen(state.money)
                + "　｜　信頼 " + state.trust
                + "　｜　人気 " + state.Popularity
                + "　｜　配送 " + state.deliveries + "件"
                + "　｜　燃料 " + state.fuel.ToString("F1") + " / " + state.TankLiters.ToString("F0") + "L"
                + "　｜　損傷 " + state.damage.ToString("F0") + "%"
                + "　｜　疲労 " + state.fatigue.ToString("F0") + "%";
            GUI.Label(new Rect(24f, 16f, w - 48f, 40f), text, sSmall);
        }

        // ---- ① 案件選択 ----
        Vector2 jobScroll;

        void DrawJobSelect(float h)
        {
            BeginPanel(new Rect(40f, 90f, 860f, h - 130f));
            GUILayout.Label("案件選択", sTitle);
            GUILayout.Label(TimeOfDay.IsDay ? state.WeatherLine.Replace("今夜の", "") : state.WeatherLine, sSmall);
            string rec = "銀河丸との勝負　" + state.rivalWins + "勝" + state.rivalLosses + "敗"
                + (state.rivalStreak >= 2 ? "（" + state.rivalStreak + "連勝中）" : "");
            if (state.RivalTitle.Length > 0) rec += "　称号「<color=#ffd24a>" + state.RivalTitle + "</color>」";
            GUILayout.Label(rec, sSmall);
            GUILayout.Space(6f);
            if (Btn("<b>実在の高速道路で長距離便</b>　東名・名神の IC を選んで走る →", sButton, GUILayout.Height(54f)))
            {
                phase = Phase.RoutePick;
            }
            // 時間帯（朝・昼・夕方・夜）
            GUILayout.BeginHorizontal();
            GUILayout.Label("時間帯", sLabel, GUILayout.Width(90f));
            for (int i = 0; i < TimeOfDay.Names.Length; i++)
            {
                bool cur = (int)TimeOfDay.Current == i;
                if (Btn(cur ? "<color=#ffd24a>● " + TimeOfDay.Names[i] + "</color>" : TimeOfDay.Names[i], sButton, GUILayout.Height(34f)) && !cur)
                {
                    TimeOfDay.Save((TimeOfDay.Mode)i);
                    if (environment != null) environment.TransitionTo(TimeOfDay.Preset);   // 空・光・街の明かりがなめらかに移る
                }
            }
            GUILayout.EndHorizontal();
            // 天気（確かめ用。ふだんは案件選択に戻るたびに決まる）
            GUILayout.BeginHorizontal();
            GUILayout.Label("天気", sLabel, GUILayout.Width(90f));
            for (int i = 0; i < Weather.Names.Length; i++)
            {
                bool cur = (int)state.weather == i;
                if (Btn(cur ? "<color=#ffd24a>● " + Weather.Names[i] + "</color>" : Weather.Names[i], sButton, GUILayout.Height(34f)) && !cur)
                {
                    state.weather = (WeatherKind)i;
                    if (rainFx != null) rainFx.SetWeather(state.weather);
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);

            jobScroll = GUILayout.BeginScrollView(jobScroll);
            foreach (JobDef j in JobGenerator.Board(state))
            {
                if (j.kind != JobKind.Delivery) continue;   // 宣伝走行・花吹雪走行は専用のシーンだけ
                bool locked = JobGenerator.IsLocked(j, state);
                GUILayout.Label(j.name + "　<color=#ffd24a>" + Yen(j.reward) + "</color>　<color=#9fd8ff>→ " + DestName(j) + "</color>", sHead);
                GUILayout.Label("荷物：" + j.cargoName + "（" + (j.cargoKg / 1000f).ToString("F1") + "t・" + FragilityText(j.fragility)
                    + "）　納期：" + FormatTime(j.timeLimitSec), sLabel);
                GUILayout.Label(j.description, sSmall);
                if (locked)
                    GUILayout.Label("<color=#ff6655>人気 " + j.requiredPopularity + " 以上で受注できる（現在 " + state.Popularity + "）</color>", sSmall);
                GUI.enabled = !locked;
                if (Btn("この案件を確認する", sButton, GUILayout.Height(46f)))
                {
                    job = j;
                    phase = Phase.CargoCheck;
                }
                GUI.enabled = true;
                GUILayout.Space(12f);
            }
            GUILayout.EndScrollView();

            EndPanel();
        }

        // ---- ② 荷物確認 ----
        void DrawCargoCheck(float h)
        {
            BeginPanel(new Rect(40f, 90f, 820f, h - 130f));
            GUILayout.Label("荷物確認", sTitle);
            GUILayout.Label(job.name, sHead);
            GUILayout.Label(job.description, sSmall);
            GUILayout.Space(14f);
            GUILayout.Label("届け先　　" + DestName(job) + "（" + DestPlace(job) + "）", sLabel);
            if (state.raining) GUILayout.Label("<color=#8ec9ff>天気　　　雨（報酬アップ・路面が滑る・荷崩れしやすい）</color>", sLabel);
            GUILayout.Label("荷物　　　" + job.cargoName, sLabel);
            GUILayout.Label("重量　　　" + (job.cargoKg / 1000f).ToString("F1") + " t", sLabel);
            GUILayout.Label("荷崩れ　　" + FragilityText(job.fragility), sLabel);
            GUILayout.Label("納期　　　" + FormatTime(job.timeLimitSec) + "（30秒遅れまで報酬6割、60秒遅れまで3割）", sLabel);
            GUILayout.Label("報酬　　　" + Yen(job.reward), sLabel);
            GUILayout.Label("違約金　　荷物が全損で " + Yen(job.penalty) + "、配送失敗で " + Yen(job.penalty / 2), sLabel);
            int bonus = Mathf.RoundToInt(job.reward * state.Popularity / 200f);
            GUILayout.Label("看板車両ボーナス見込み　+" + Yen(bonus) + "（人気 " + state.Popularity + "。納期厳守・荷物80%以上）", sLabel);
            GUILayout.Space(14f);
            GUILayout.Label(job.highway ? HighwayRouteText(job) : RouteText(job), sSmall);

            GUILayout.FlexibleSpace();
            if (Btn("この仕事を受ける → 車両準備", sButton, GUILayout.Height(60f))) phase = Phase.VehiclePrep;
            if (Btn("戻る", sButton, GUILayout.Height(48f))) phase = job.highway ? Phase.RoutePick : Phase.JobSelect;
            EndPanel();
        }

        // ---- ③ 車両準備 ----
        Vector2 prepScroll;

        /// <summary>ガレージの見た目で選んでいるパーツを、PlayerState の装備に入れる（持っていないものは外す）。</summary>
        void SyncGarageParts()
        {
            foreach (PartCategory c in PartCategories.All)
            {
                if (!PartCategories.InGarage(c)) continue;
                CustomPart p = PartCatalog.Get(look.PartIn(c));
                if (p != null && !state.Owns(p)) { look.SetPart(c, null); p = null; }
                if (p != null) state.Equip(p); else state.Unequip(c);
            }
            state.lookPopularity = look.Coolness();
            signals.SetHorn(state.Equipped<HornPart>(PartCategory.Horn));
        }

        /// <summary>ガレージで選んだパーツのうち、まだ持っていないものの値段の合計。</summary>
        int GarageCost(TruckLook l)
        {
            int cost = 0;
            foreach (PartCategory c in PartCategories.All)
            {
                CustomPart p = PartCatalog.Get(l.PartIn(c));
                if (p != null && !state.Owns(p)) cost += p.price;
            }
            return cost;
        }

        /// <summary>ガレージの「パーツ」タブの1行：「なし」＋そのカテゴリのパーツから1つ選ぶ。</summary>
        void GaragePartRow(TruckLook e, PartCategory c)
        {
            List<CustomPart> list = PartCatalog.InCategory(c);
            if (list.Count == 0) return;
            string[] names = new string[list.Count + 1];
            names[0] = "なし";
            int cur = 0;
            string id = e.PartIn(c);
            for (int i = 0; i < list.Count; i++)
            {
                CustomPart p = list[i];
                names[i + 1] = state.Owns(p) ? p.displayName : p.displayName + "（" + Yen(p.price) + "）";
                if (p.Id == id) cur = i + 1;
            }
            int v = Row(PartCategories.Name(c), cur, names, Mathf.Min(4, names.Length));
            if (v != cur) e.SetPart(c, v == 0 ? null : list[v - 1]);
        }

        /// <summary>ステータス1行：名前・バー・数字。</summary>
        void StatRow(string name, float value01, string valueText, Color color)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, sLabel, GUILayout.Width(170f));
            Rect r = GUILayoutUtility.GetRect(220f, 36f, GUILayout.Width(220f), GUILayout.Height(36f));
            if (Event.current.type == EventType.Repaint)
            {
                Rect bar = new Rect(r.x, r.y + 11f, r.width, 16f);
                Color c = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.15f);
                GUI.DrawTexture(bar, Texture2D.whiteTexture);
                GUI.color = color;
                GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * Mathf.Clamp01(value01), bar.height), Texture2D.whiteTexture);
                GUI.color = c;
            }
            GUILayout.Space(10f);
            GUILayout.Label(valueText, sSmall);
            GUILayout.EndHorizontal();
        }

        void DrawVehiclePrep(float w, float h)
        {
            bool changed = false;

            BeginPanel(new Rect(40f, 90f, 860f, h - 130f));
            GUILayout.Label("車両準備：カスタム", sTitle);
            GUILayout.Label("派手に飾るほど人気は上がるが、走りは難しくなる。性能パーツで走りを補える。", sSmall);
            GUILayout.Space(6f);
            prepScroll = GUILayout.BeginScrollView(prepScroll);
            foreach (PartCategory c in PartCategories.All)
            {
                if (PartCategories.InGarage(c)) continue;
                List<CustomPart> list = PartCatalog.InCategory(c);
                if (list.Count == 0) continue;
                if (c == PartCategory.Engine)
                {
                    GUILayout.Space(6f);
                    GUILayout.Label("<color=#9fe8ff>― 性能パーツ（見た目は変わらない）―</color>", sHead);
                }
                GUILayout.Label("<color=#c8c8d0>【" + PartCategories.Name(c) + "】</color>", sSmall);
                foreach (CustomPart p in list)
                {
                    bool on = state.IsEquipped(p);
                    bool own = state.Owns(p);
                    string status = on ? "<color=#66ff99>装着中</color>" : (own ? "所有（未装着）" : Yen(p.price));
                    GUILayout.Label(p.displayName + "　" + status, sHead);
                    string fx = p.EffectText;
                    if (fx.Length > 0) GUILayout.Label("<color=#ffe08a>" + fx + "</color>", sSmall);
                    if (!string.IsNullOrEmpty(p.merit) || !string.IsNullOrEmpty(p.demerit))
                        GUILayout.Label("▲ " + p.merit + "\n<color=#ff8866>▼ " + p.demerit + "</color>", sSmall);
                    if (!own)
                    {
                        GUI.enabled = state.money >= p.price;
                        if (Btn("購入して装着（" + Yen(p.price) + "）", sButton, GUILayout.Height(46f)))
                        {
                            state.money -= p.price;
                            state.MarkOwned(p);
                            state.Equip(p);
                            changed = true;
                        }
                        GUI.enabled = true;
                    }
                    else if (Btn(on ? "外す" : "装着する", sButton, GUILayout.Height(46f)))
                    {
                        if (on) state.Unequip(c); else state.Equip(p);
                        changed = true;
                    }
                    GUILayout.Space(8f);
                }
            }
            GUILayout.EndScrollView();
            EndPanel();

            BeginPanel(new Rect(w - 700f, 90f, 660f, h - 130f));
            GUILayout.Label("車両ステータス", sTitle);
            TruckStats st = state.Stats(job.cargoKg);
            StatRow("速度", st.SpeedBar, "最高 " + st.topSpeedKmh.ToString("F0") + " km/h", new Color(1f, 0.45f, 0.3f));
            StatRow("ハンドリング", st.handling / 100f, st.handling + " / 100", new Color(0.35f, 0.85f, 1f));
            StatRow("重量", st.MassBar, (st.massKg / 1000f).ToString("F2") + " t", new Color(0.75f, 0.75f, 0.8f));
            StatRow("かっこよさ", st.LooksBar, st.looks.ToString(), new Color(1f, 0.4f, 0.85f));
            StatRow("燃料", st.TankBar, state.fuel.ToString("F1") + " / " + st.tankLiters.ToString("F0") + " L", new Color(1f, 0.8f, 0.25f));
            StatRow("燃費", st.efficiency / 100f, st.efficiency + " / 100", new Color(0.4f, 1f, 0.5f));
            GUILayout.Label("加速 " + TruckController.EstimateAcceleration(st.massKg, st.powerMul).ToString("F1") + " m/s²　荷物 " + (job.cargoKg / 1000f).ToString("F1") + " t 込み（重いほど曲がりにくく、燃費も悪い）", sSmall);
            GUILayout.Label("かっこよさ ＝ パーツ " + state.PartsPopularity + " ＋ 内装の小物 " + state.lookPopularity, sSmall);
            GUILayout.Space(4f);
            GUILayout.Label("人気 " + state.Popularity + "（かっこよさ＋評判 " + state.fame + "）　保安コスト " + Yen(state.SafetyCost) + " / 件", sSmall);
            string clr = state.Clearance < 0.25f ? "<color=#ff8866>（低い：段差・坂は徐行）</color>" : "";
            string wid = state.Width > Tuning.BaseWidth + 0.01f ? "<color=#ff8866>（広い：工事の狭路に注意）</color>" : "";
            GUILayout.Label("車高 " + (state.Clearance * 100f).ToString("F0") + " cm" + clr + "　車幅 " + state.Width.ToString("F1") + " m" + wid, sSmall);

            GUILayout.Space(16f);
            GUILayout.Label("整備・補給", sHead);

            int repairCost = Mathf.CeilToInt(state.damage) * Tuning.RepairPricePerPercent;
            GUI.enabled = state.damage > 0.5f && state.money >= repairCost;
            if (Btn("修理する（損傷 " + state.damage.ToString("F0") + "% → 0%　" + Yen(repairCost) + "）", sButton, GUILayout.Height(46f)))
            {
                state.money -= repairCost;
                state.damage = 0f;
            }
            GUI.enabled = true;
            if (state.damage >= 60f) GUILayout.Label("<color=#ff6655>損傷60%以上：エンジン出力が落ちている</color>", sSmall);

            float room = state.TankLiters - state.fuel;
            float add = Mathf.Min(10f, room);
            int fuelCost = Mathf.CeilToInt(add * Tuning.FuelPricePerLiter);
            GUI.enabled = add > 0.1f && state.money >= fuelCost;
            if (Btn("給油 +" + add.ToString("F0") + "L（" + Yen(fuelCost) + "）　現在 " + state.fuel.ToString("F1") + "L", sButton, GUILayout.Height(46f)))
            {
                state.money -= fuelCost;
                state.fuel = Mathf.Min(state.TankLiters, state.fuel + add);
            }
            GUI.enabled = true;
            GUILayout.Label("1件あたりの消費は 8〜12L ほど。重いほど減りが早い。", sSmall);

            GUI.enabled = state.fatigue > 1f && state.money >= Tuning.RestPrice;
            if (Btn("仮眠と食事（疲労 " + state.fatigue.ToString("F0") + "% → 0%　" + Yen(Tuning.RestPrice) + "）", sButton, GUILayout.Height(46f)))
            {
                state.money -= Tuning.RestPrice;
                state.fatigue = 0f;
            }
            GUI.enabled = true;
            if (state.fatigue >= Tuning.FatigueEffectStart) GUILayout.Label("<color=#ff6655>疲労50%以上：ハンドルの反応が鈍り、視界が暗くなる</color>", sSmall);

            GUILayout.FlexibleSpace();
            if (Btn("見た目を細かくカスタマイズ（ガレージ・無料）", sButton, GUILayout.Height(56f))) EnterGarage();
            GUILayout.Space(8f);
            if (Btn("積み込みへ", sButton, GUILayout.Height(60f))) phase = Phase.Loading;
            if (Btn("戻る", sButton, GUILayout.Height(48f))) phase = Phase.CargoCheck;
            EndPanel();

            if (changed) truck.ApplyLoadout(state, null, LoadBalance.Center, false);
        }

        // =====================================================================
        // ガレージ：見た目の細かいカスタマイズ（見た目だけ・無料）
        // =====================================================================
        static readonly string[] GarageTabs = { "外装の色", "荷台の絵・行灯", "内装", "パーツ" };
        static readonly GarageView[] TabViews = { GarageView.Front, GarageView.Side, GarageView.Interior, GarageView.Top };
        static readonly string[] ViewNames = { "前", "横", "後ろ", "運転席", "上" };
        static readonly GarageView[] ViewList = { GarageView.Front, GarageView.Side, GarageView.Rear, GarageView.Interior, GarageView.Top };
        static readonly string[] OnOff = { "あり", "なし" };

        void EnterGarage()
        {
            garageEdit = look.Clone();
            garageApplied = look.Clone();
            garageTab = 0;
            garageScroll = Vector2.zero;
            phase = Phase.Garage;
            cam.mode = CameraMode.Garage;
            cam.garageView = GarageView.Front;
            cam.garageYaw = 0f;
            truck.PreviewAllParts(true);
            Input.imeCompositionMode = IMECompositionMode.On;
        }

        void ExitGarage(bool keep)
        {
            if (keep)
            {
                // まだ持っていないパーツ（値段のあるもの）を選んでいたら、ここで買う
                int cost = GarageCost(garageEdit);
                if (cost > state.money)
                {
                    ShowToast("お金が足りない（パーツ代 " + Yen(cost) + "）");
                    return;
                }
                foreach (PartCategory c in PartCategories.All)
                {
                    CustomPart p = PartCatalog.Get(garageEdit.PartIn(c));
                    if (p != null && !state.Owns(p)) { state.money -= p.price; state.MarkOwned(p); }
                }
                look = garageEdit.Clone();
                look.Save();
                ShowToast(cost > 0 ? "見た目を保存した（パーツ代 " + Yen(cost) + "）" : "見た目を保存した");
            }
            styler.Apply(look);
            SyncGarageParts();
            truck.ApplyLoadout(state, null, LoadBalance.Center, false);
            truck.PreviewAllParts(false);
            Input.imeCompositionMode = IMECompositionMode.Auto;
            cam.mode = CameraMode.Orbit;
            phase = Phase.VehiclePrep;
        }

        void UpdateGarage()
        {
            // 右ドラッグで車のまわりを回る
            if (GameInput.RightMouseHeld && cam.garageView != GarageView.Interior)
                cam.garageYaw += GameInput.LookDelta.x * 1.5f;
            if (garageApplyAt > 0f && Time.unscaledTime >= garageApplyAt)
            {
                garageApplyAt = -1f;
                styler.Apply(garageEdit);
                signals.SetHorn(PartCatalog.Get(garageEdit.PartIn(PartCategory.Horn)) as HornPart);
                garageApplied = garageEdit.Clone();
            }
        }

        void DrawGarage(float w, float h)
        {
            if (sOption == null)
            {
                sOption = new GUIStyle(sButton);
                sOption.fontSize = 21;
                sOption.onNormal.textColor = new Color(1f, 0.85f, 0.3f);
                sOption.onHover.textColor = new Color(1f, 0.85f, 0.3f);
                sOption.fontStyle = FontStyle.Normal;
                sField = new GUIStyle(GUI.skin.textField);
                sField.font = font;
                sField.fontSize = 28;
                sField.padding = new RectOffset(10, 10, 6, 6);
            }

            BeginPanel(new Rect(30f, 80f, 860f, h - 110f));
            GUILayout.Label("ガレージ：見た目のカスタマイズ", sTitle);
            GUILayout.Label("見た目だけ・無料。何度でも変えられる（走りや報酬には関わらない）", sSmall);
            GUILayout.Space(6f);
            int tab = PadGrid(garageTab, GarageTabs, GarageTabs.Length, sButton, GUILayout.Height(52f));
            if (tab != garageTab)
            {
                garageTab = tab;
                garageScroll = Vector2.zero;
                cam.garageView = TabViews[tab];
                cam.garageYaw = 0f;
            }
            GUILayout.Space(8f);

            garageScroll = GUILayout.BeginScrollView(garageScroll, false, true);
            TruckLook e = garageEdit;
            bool textChanged = false;
            switch (garageTab)
            {
                case 0:
                    e.cabColor = Row("キャブの色", e.cabColor, LookCatalog.PaintNames, 5);
                    e.sideColor = Row("サイドバンパーの色", e.sideColor, LookCatalog.PaintNames, 5);
                    e.chrome = Row("メッキの色", e.chrome, LookCatalog.ChromeNames, 3);
                    e.bulbs = Row("電飾（電球）の色", e.bulbs, LookCatalog.BulbNames, 4);
                    e.lightPattern = Row("電飾の点灯パターン（走行中も L キーで切り替え）", e.lightPattern, DecoLightShow.PatternNames, 3);
                    e.neon = Row("車体下のネオン", e.neon, LookCatalog.NeonNames, 4);
                    GUILayout.Label("※電飾の光が周りを照らすのは「大型ライト・電飾」を装着したとき", sSmall);
                    break;
                case 1:
                    if (Btn("✎ 絵柄エディタ（自由に描く・画像やスタンプを貼る）", sButton, GUILayout.Height(60f)))
                    {
                        phase = Phase.Design;
                        editor.Open(painter, design, () => { phase = Phase.Garage; });
                    }
                    GUILayout.Label("※自分で描いた絵や貼った画像は、下の「荷台の絵」と文字の上に重なる", sSmall);
                    GUILayout.Space(8f);
                    textChanged |= TextRow("行灯の文字（8文字まで）", ref e.andonText);
                    e.andonStyle = Row("行灯の色", e.andonStyle, LookCatalog.AndonNames, 6);
                    e.mural = Row("荷台の絵", e.mural, LookCatalog.MuralNames, 3);
                    textChanged |= TextRow("荷台の横の文字（8文字まで）", ref e.muralText);
                    textChanged |= TextRow("荷台の後ろの文字（縦書き・8文字まで）", ref e.rearText);
                    e.muralTextColor = Row("荷台の文字の色", e.muralTextColor, LookCatalog.TextColorNames, 5);
                    GUILayout.Label("※ガレージでは全パーツを仮に付けて表示。行灯と荷台の絵は「大型ライト・電飾」を装着すると走行中も見える", sSmall);
                    ViewHint(GarageView.Side, GarageView.Rear);
                    break;
                case 2:
                    e.wall = Row("壁・助手席", e.wall, LookCatalog.WallNames, 3);
                    e.ceiling = Row("天井・背面・カーテン", e.ceiling, LookCatalog.CeilingNames, 3);
                    e.dashTop = Row("ダッシュボードの上", e.dashTop, LookCatalog.DashTopNames, 4);
                    e.seat = Row("運転席のシート", e.seat, LookCatalog.SeatNames, 3);
                    e.panel = Row("センターパネル・ハンドルの柱", e.panel, LookCatalog.PanelNames, 4);
                    e.floor = Row("床", e.floor, LookCatalog.FloorNames, 3);
                    e.knob = Row("シフトノブ", e.knob, LookCatalog.KnobNames, 3);
                    e.wheel = Row("ハンドル", e.wheel, LookCatalog.WheelNames, 5);
                    e.domeLight = Row("室内灯の色", e.domeLight, LookCatalog.DomeNames, 5);
                    e.chandelier = Row("シャンデリア", e.chandelier ? 0 : 1, OnOff, 2) == 0;
                    e.corsage = Row("花のコサージュ", e.corsage ? 0 : 1, OnOff, 2) == 0;
                    break;
                default:
                    foreach (PartCategory c in PartCategories.All)
                    {
                        if (!PartCategories.InGarage(c)) continue;
                        GaragePartRow(e, c);
                        if (c == PartCategory.Horn)
                        {
                            if (Btn("♪ ホーンを鳴らしてみる（走行中は H キー）", sOption, GUILayout.Height(46f)))
                            {
                                signals.SetHorn(PartCatalog.Get(e.PartIn(PartCategory.Horn)) as HornPart);
                                signals.TestHorn(0.9f);
                            }
                            GUILayout.Space(10f);
                        }
                    }
                    int cost = GarageCost(e);
                    if (cost > 0) GUILayout.Label("<color=#ffe08a>決定すると、まだ持っていないパーツを買う（" + Yen(cost) + "）</color>", sSmall);
                    GUILayout.Label("※バンパー・メッキ・電飾・サイドの大きなパーツは、前の画面（車両準備）で装着する", sSmall);
                    break;
            }
            GUILayout.EndScrollView();

            GUILayout.Space(8f);
            int exit = 0;
            GUILayout.BeginHorizontal();
            if (Btn("標準に戻す", sButton, GUILayout.Height(54f))) garageEdit = e = new TruckLook();
            if (Btn("やめる", sButton, GUILayout.Height(54f))) exit = 1;
            if (Btn("決定して戻る", sButton, GUILayout.Height(54f))) exit = 2;
            GUILayout.EndHorizontal();
            EndPanel();
            if (exit > 0) { ExitGarage(exit == 2); return; }

            // 視点の切り替え（右下）
            Rect vr = new Rect(w - 700f, h - 108f, 670f, 84f);
            GUI.Box(vr, GUIContent.none, sPanel);
            GUILayout.BeginArea(new Rect(vr.x + 14f, vr.y + 10f, vr.width - 28f, vr.height - 20f));
            GUILayout.BeginHorizontal();
            GUILayout.Label("視点", sLabel, GUILayout.Width(70f));
            int vi = System.Array.IndexOf(ViewList, cam.garageView);
            int nv = PadGrid(vi, ViewNames, ViewNames.Length, sOption, GUILayout.Height(54f));
            if (nv != vi) { cam.garageView = ViewList[nv]; cam.garageYaw = 0f; }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            GUI.Label(new Rect(w - 700f, h - 140f, 670f, 30f), "右ドラッグで回す", sSmall);

            // 変更をトラックへ（文字入力は打ち終わるまで少し待つ）
            if (!garageEdit.SameAs(garageApplied))
            {
                float delay = textChanged ? 0.6f : 0f;
                if (garageApplyAt < 0f || !textChanged) garageApplyAt = Time.unscaledTime + delay;
            }
        }

        int Row(string label, int value, string[] names, int perRow)
        {
            GUILayout.Label(label, sHead);
            int rows = Mathf.CeilToInt(names.Length / (float)perRow);
            int v = PadGrid(value, names, perRow, sOption, GUILayout.Height(rows * 48f));
            GUILayout.Space(10f);
            return v;
        }

        bool TextRow(string label, ref string text)
        {
            GUILayout.Label(label, sHead);
            string t = GUILayout.TextField(text ?? "", 8, sField, GUILayout.Height(52f));
            GUILayout.Space(10f);
            if (t == text) return false;
            text = t;
            return true;
        }

        void ViewHint(params GarageView[] views)
        {
            // 荷台の絵は横と後ろで見比べられるよう、ボタンを出す
            GUILayout.BeginHorizontal();
            if (Btn("横から見る", sOption, GUILayout.Height(46f))) { cam.garageView = GarageView.Side; cam.garageYaw = 0f; }
            if (Btn("後ろから見る", sOption, GUILayout.Height(46f))) { cam.garageView = GarageView.Rear; cam.garageYaw = 0f; }
            if (Btn("前から見る", sOption, GUILayout.Height(46f))) { cam.garageView = GarageView.Front; cam.garageYaw = 0f; }
            GUILayout.EndHorizontal();
        }

        // ---- ④ 積み込み ----
        void DrawLoading(float h)
        {
            BeginPanel(new Rect(40f, 90f, 820f, h - 130f));
            GUILayout.Label("積み込み", sTitle);
            GUILayout.Label(job.cargoName + "　" + (job.cargoKg / 1000f).ToString("F1") + "t　（" + FragilityText(job.fragility) + "）", sHead);
            GUILayout.Space(12f);

            GUILayout.Label("重量配分", sHead);
            balance = (LoadBalance)PadGrid((int)balance, new[] { "前寄り", "中央", "後ろ寄り" }, 3, sButton, GUILayout.Height(52f));
            string balanceNote;
            if (balance == LoadBalance.Front) balanceNote = "前輪に荷重。ハンドルは効くが、駆動輪（後輪）が軽くなり坂で空転しやすい。";
            else if (balance == LoadBalance.Rear) balanceNote = "後輪に荷重。坂に強いが、前輪が軽くなり曲がりにくい。";
            else balanceNote = "バランス型。迷ったらこれ。";
            GUILayout.Label(balanceNote, sSmall);
            GUILayout.Space(16f);

            GUILayout.Label("荷崩れ対策", sHead);
            bool canStrap = state.money >= Tuning.StrapPrice;
            if (!canStrap) strapped = false;
            GUI.enabled = canStrap;
            if (Btn(strapped ? "固定ベルトあり（" + Yen(Tuning.StrapPrice) + "）　✔" : "固定ベルトを使う（" + Yen(Tuning.StrapPrice) + "）", sButton, GUILayout.Height(52f)))
                strapped = !strapped;
            GUI.enabled = true;
            GUILayout.Label("荷物へのダメージを半分にする。壊れやすい荷物ほど効果が大きい。", sSmall);

            GUILayout.Space(16f);
            if (state.fuel < 8f) GUILayout.Label("<color=#ff6655>燃料が少ない（" + state.fuel.ToString("F1") + "L）。ガス欠になると配送失敗。</color>", sLabel);

            GUILayout.FlexibleSpace();
            GUILayout.Label("操作：W/S または ↑/↓ = アクセル・ブレーキ（停止中のSで後退）　A/D または ←/→ = ハンドル\nSpace = サイドブレーキ　C = 視点切替　V = サイドミラー　M = カセット（曲を替える）　Backspace = 配送を断念", sSmall);
            if (Btn("出発する", sButton, GUILayout.Height(64f))) StartDriving();
            if (Btn("戻る", sButton, GUILayout.Height(48f))) phase = Phase.VehiclePrep;
            EndPanel();
        }

        // ---- ⑤ 走行中 ----
        void DrawHud(float w, float h)
        {
            // 疲労：視界が周期的に暗くなる
            float fatigue01 = Mathf.InverseLerp(Tuning.FatigueEffectStart, 100f, state.fatigue);
            if (fatigue01 > 0f)
            {
                float a = fatigue01 * (0.2f + 0.45f * Mathf.Max(0f, Mathf.Sin(Time.time * 0.9f)));
                GUI.color = new Color(0f, 0f, 0f, a);
                GUI.DrawTexture(new Rect(0f, 0f, w, h), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }

            float remain = TimeLimit - elapsed;
            string timeText = remain >= 0f
                ? "納期まで　<b>" + FormatTime(remain) + "</b>"
                : "<color=#ff6655>納期超過　<b>" + FormatTime(-remain) + "</b></color>";
            float dist = remainingDistance;

            Rect r = new Rect(24f, 24f, 470f, rival != null ? 468f : 420f);
            GUI.Box(r, GUIContent.none, sPanel);
            GUILayout.BeginArea(new Rect(r.x + 22f, r.y + 14f, r.width - 44f, r.height - 28f));
            GUILayout.Label(timeText, sHud);
            GUILayout.Label("配送先まで　" + dist.ToString("F0") + " m", sHud);
            GUILayout.BeginHorizontal();
            GUILayout.Label("速度　<size=42><b>" + truck.SpeedKmh.ToString("F0") + "</b></size> km/h", sHud, GUILayout.Height(58f));
            GUILayout.FlexibleSpace();
            GUILayout.Label(BlinkerText(), sHud, GUILayout.Height(58f));
            GUILayout.EndHorizontal();
            GUILayout.Label(Gauge("燃料", state.fuel, state.fuel < 3f, "L"), sHud);
            GUILayout.Label(Gauge("車両損傷", state.damage, state.damage >= 60f, "%"), sHud);
            GUILayout.Label(Gauge("荷物", truck.Cargo.Integrity, truck.Cargo.Integrity < 80f, "%"), sHud);
            if (CargoState.IsFresh(job))
            {
                float fr = CargoState.Freshness(job, state, elapsed, TimeLimit);
                GUILayout.Label(Gauge("鮮度", fr, fr < 70f, "%"), sHud);
            }
            GUILayout.Label(Gauge("疲労", state.fatigue, state.fatigue >= Tuning.FatigueEffectStart, "%"), sHud);
            if (rival != null) GUILayout.Label(RivalLine(), sHud);
            GUILayout.EndArea();

            if (serviceText != null)
            {
                GUIStyle centered = new GUIStyle(sHead);
                centered.alignment = TextAnchor.MiddleCenter;
                Rect g = new Rect(w * 0.5f - 430f, h - 200f, 860f, 60f);
                GUI.Box(g, GUIContent.none, sPanel);
                GUI.Label(g, serviceText, centered);
            }

            if (truck.InDeliveryZone)
            {
                GUIStyle centered = new GUIStyle(sHead);
                centered.alignment = TextAnchor.MiddleCenter;
                Rect g = new Rect(w * 0.5f - 400f, h - 200f, 800f, 60f);
                GUI.Box(g, GUIContent.none, sPanel);
                GUI.Label(g, "<color=#66ff99>納品場所。停車すると納品完了</color>", centered);
            }

            // 運転席の視点では、メーターやハンドルにかからないよう、ミラーと操作説明を上へ寄せる
            bool cabin = cam != null && cam.mode == CameraMode.Cabin;
            if (mirrorsOn && mirrors != null && !cabin)
            {
                const float mw = 200f, mh = 360f;   // 実際のトラックのミラーと同じ縦長（SideMirrors の映像も 5:9）
                float my = cabin ? 470f : h - mh - 24f;
                DrawMirror(new Rect(28f, my, mw, mh), mirrors.LeftTexture, "左ミラー");
                DrawMirror(new Rect(w - mw - 28f, my, mw, mh), mirrors.RightTexture, "右ミラー");
            }

            DrawNavi(w, cabin);

            string help;
            if (GameInput.PadConnected)
            {
                help = DriveScene.DriveHelp(true);
                if (cabin) help += "\n右スティック：見回す";
            }
            else
            {
                help = DriveScene.DriveHelp(false);
                if (cabin) help += "\nマウス：見回す　Q/E：左右を見る　ホイール：ズーム";
            }
            // 運転席の視点では、前が見えるよう操作説明は切り替えてから数秒だけ出す
            if (!cabin || Time.time - cabinSince < 6f)
                GUI.Label(new Rect(w - 760f, cabin ? 28f : h - 140f, 740f, 170f), help, sSmall);
            else
                GUI.Label(new Rect(w - 560f, h - 34f, 540f, 30f), "C：視点　マウス：見回す　Q/E：左右を見る", sSmall);
        }

        // ---- ウインカーの表示（メーターの緑の矢印）----
        string BlinkerText()
        {
            if (signals == null) return "";
            Blinker m = signals.Mode;
            bool on = signals.LampOn;
            string lit = "<color=#33ff66>", dim = "<color=#2a3a2e>";
            bool l = on && (m == Blinker.Left || m == Blinker.Hazard);
            bool r = on && (m == Blinker.Right || m == Blinker.Hazard);
            return "<size=40>" + (l ? lit : dim) + "◀</color>　" + (r ? lit : dim) + "▶</color></size>";
        }

        /// <summary>自動運転のときは、案内の手前でウインカーを出す。</summary>
        void AutoBlinker()
        {
            if (navi == null || course == null || course.cues == null) return;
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

        // ---- カーナビ：右上に地図、上の中央に次の案内 ----
        const float NaviSize = 380f;

        void DrawNavi(float w, bool cabin)
        {
            if (navi == null || navi.MapTexture == null) return;
            if (frameTex == null)
            {
                frameTex = new Texture2D(1, 1);
                frameTex.SetPixel(0, 0, Color.white);
                frameTex.Apply();
            }
            // 右上の地図は追従視点のときだけ。運転席視点では車内のナビ画面（タブレット）を見る
            if (!cabin)
            {
                Rect r = new Rect(w - NaviSize - 28f, 28f, NaviSize, NaviSize);
                GUI.color = new Color(0f, 0f, 0f, 0.85f);
                GUI.DrawTexture(new Rect(r.x - 9f, r.y - 9f, r.width + 18f, r.height + 18f), frameTex);
                GUI.color = new Color(0.78f, 0.8f, 0.84f, 1f);
                GUI.DrawTexture(new Rect(r.x - 4f, r.y - 4f, r.width + 8f, r.height + 8f), frameTex);
                GUI.color = Color.white;
                GUI.DrawTexture(r, navi.MapTexture);
            }

            // 次の案内
            int idx = navi.CurrentIndex;
            NaviCue next = default(NaviCue);
            bool found = false;
            foreach (NaviCue c in course.cues)
                if (c.index > idx) { next = c; found = true; break; }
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
            Rect g = new Rect(w * 0.5f - 360f, 24f, 720f, 92f);
            GUI.Box(g, GUIContent.none, sPanel);
            GUIStyle big = new GUIStyle(sTitle);
            big.alignment = TextAnchor.MiddleCenter;
            big.fontSize = 60;
            GUI.Label(new Rect(g.x + 10f, g.y, 100f, g.height), "<color=#ffb347>" + arrow + "</color>", big);
            GUIStyle line = new GUIStyle(sHead);
            line.alignment = TextAnchor.MiddleLeft;
            line.wordWrap = false;
            GUI.Label(new Rect(g.x + 120f, g.y, g.width - 130f, g.height), text, line);
        }

        /// <summary>ライバルとの差（道なりの距離）。</summary>
        string RivalLine()
        {
            string name = RivalTruck.RivalName;
            if (rival.Delivered) return "<color=#ff6655>" + name + "　納品済み（負け）</color>";
            float mine = (navi != null && course.routeDist != null) ? course.routeDist[Mathf.Clamp(navi.CurrentIndex, 0, course.routeDist.Length - 1)] : 0f;
            float gap = rival.Traveled - mine;
            if (Mathf.Abs(gap) < 15f) return "<color=#ffd24a>" + name + "　並んでいる</color>";
            return gap > 0f
                ? "<color=#ff8866>2位　" + name + " 前方 " + gap.ToString("F0") + "m</color>"
                : "<color=#66ff99>1位　" + name + " 後方 " + (-gap).ToString("F0") + "m</color>";
        }

        static string FormatDistance(float m)
        {
            if (m >= 1000f) return (m / 1000f).ToString("F1") + "km";
            if (m >= 100f) return (Mathf.Round(m / 50f) * 50f).ToString("F0") + "m";
            return (Mathf.Round(m / 10f) * 10f).ToString("F0") + "m";
        }

        /// <summary>ミラー1枚を描く。カメラ映像を左右反転して、鏡に映ったように見せる。</summary>
        void DrawMirror(Rect r, Texture tex, string label)
        {
            if (tex == null) return;
            if (frameTex == null)
            {
                frameTex = new Texture2D(1, 1);
                frameTex.SetPixel(0, 0, Color.white);
                frameTex.Apply();
            }
            // 外枠：黒い縁とメッキの縁
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.DrawTexture(new Rect(r.x - 9f, r.y - 9f, r.width + 18f, r.height + 18f), frameTex);
            GUI.color = new Color(0.78f, 0.8f, 0.84f, 1f);
            GUI.DrawTexture(new Rect(r.x - 4f, r.y - 4f, r.width + 8f, r.height + 8f), frameTex);
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(r, tex, new Rect(1f, 0f, -1f, 1f));
            // ラベル
            Rect lr = new Rect(r.x + 8f, r.y + 4f, 160f, 30f);
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(lr.x - 4f, lr.y, 118f, 28f), frameTex);
            GUI.color = Color.white;
            GUI.Label(lr, label, sSmall);
        }

        static string Gauge(string label, float value, bool warn, string unit)
        {
            string body = label + "　" + value.ToString(unit == "L" ? "F1" : "F0") + unit;
            return warn ? "<color=#ff6655>" + body + "</color>" : body;
        }

        // ---- ⑥ 納品・評価 ----
        void DrawResult(float w, float h)
        {
            if (digest != null && digest.Busy) return;   // ダイジェスト・ショーケースの間は RunDigest が表示する
            BeginPanel(new Rect(w * 0.5f - 520f, 140f, 1040f, h - 240f));
            GUILayout.Label(resultTitle + "：" + job.name, sTitle);
            GUILayout.Space(10f);
            for (int i = 0; i < resultLines.Count; i++)
            {
                if (resultLines[i].Length == 0) GUILayout.Space(12f);
                else GUILayout.Label(resultLines[i], sLabel);
            }
            GUILayout.FlexibleSpace();
            if (digest != null)
            {
                GUILayout.BeginHorizontal();
                if (digest.CanPlay && Btn("走行ダイジェストを見る", sButton, GUILayout.Height(56f))) digest.Play();
                if (Btn("ショーケース（愛車を見せる）", sButton, GUILayout.Height(56f))) digest.Showcase();
                GUILayout.EndHorizontal();
            }
            if (Btn("次の案件へ", sButton, GUILayout.Height(64f)))
            {
                strapped = false;
                EnterMenu(Phase.JobSelect);
            }
            EndPanel();
        }
    }
}
