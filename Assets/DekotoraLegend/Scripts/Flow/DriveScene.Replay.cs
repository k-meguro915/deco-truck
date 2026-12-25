using UnityEngine;
using UnityEngine.EventSystems;
using Text = UnityEngine.UI.Text;

namespace DekotoraLegend
{
    /// <summary>
    /// 走行シーンのリプレイ。走っている間は ReplayRecorder が記録し、結果の画面の「リプレイを見る」で再生する。
    ///   ・再生中はトラック・周りの車の物理と AI を止め、ReplayPlayer が記録の位置に置き直す
    ///   ・視点は追走・運転席（ChaseCamera）と、周回・定点・空撮・並走・自由・おまかせ（ReplayCamera）
    ///   ・画角・傾き・ぼかしを変えられる。F の撮影モードで写真も撮れる（撮影モードの間は再生が止まる）
    ///   ・Tab で画面とマウスを隠す（録画するとき。おまかせの視点と合わせて使う）
    ///   ・長距離便で IC を降りて町へ移った便は、高速の区間も見られるよう、高速を消さずに隠しておく
    ///   ・結果の画面の「リプレイを保存」でファイルにする（ReplayFile）。車庫の一覧から見に来たときは、
    ///     同じ依頼・見た目・天気・時間帯でシーンを組み立て、走らずにすぐ再生する。終えると車庫へ戻る
    /// 画面（下の帯）は ReplayView。「シーンツール → 走行（町） → UI を作る」で作る。
    /// </summary>
    public partial class DriveScene
    {
        [Header("リプレイ")]
        [Tooltip("リプレイの下の帯（再生バー・時間・速さ・視点）")]
        [SerializeField] ReplayView replayView;
        [Tooltip("結果の画面の「リプレイを保存」ボタン（保存したら押せなくする）")]
        [SerializeField] UnityEngine.UI.Button replaySaveButton;

        DamageEffects effects;
        ReplayRecorder recorder;
        ReplayPlayer replay;
        ReplayCamera replayCam;
        ReplayData watching;               // 車庫の一覧から見に来たリプレイ（走らないで再生だけ）
        SignPainter painter;
        GameObject replayHighway;          // 町へ移った後も、リプレイのために隠して残す高速
        float townFarClip = 1400f;
        bool replayUiHidden, photoWasActive;
        int replayView01;                  // ReplayShots の番号

        // 視点の順番（C で次へ）。None は ChaseCamera の視点（0：追走、1：運転席）
        static readonly ReplayCamera.Shot[] ReplayShots =
        {
            ReplayCamera.Shot.None, ReplayCamera.Shot.None, ReplayCamera.Shot.Orbit, ReplayCamera.Shot.Fixed,
            ReplayCamera.Shot.Aerial, ReplayCamera.Shot.Pace, ReplayCamera.Shot.Free, ReplayCamera.Shot.Director,
        };

        const string ReplayKeys = "Space：再生・一時停止　←/→：5秒戻す・進める　↑/↓：速さ　C：視点　F：撮影モード　Tab：画面を隠す　Backspace：終わる";
        const string ReplayAdjustKeys = "ホイール：画角　Z/X：傾き　B：ぼかし　R：元に戻す";

        void SetupReplay()
        {
            recorder = ReplayRecorder.Attach(gameObject, truck, signals, effects);
            cam.targetTruck = truck;
            replayCam = ReplayCamera.Attach(sceneCamera, cam, truck, photo);
            if (sceneCamera != null) townFarClip = sceneCamera.farClipPlane;
            if (replayView != null)
            {
                replayView.Seeked += v => { if (replay != null) replay.Seek(v * replay.Duration); };
                replayView.gameObject.SetActive(false);
            }
        }

        /// <summary>リプレイの見出し：あとで同じシーンを組み立てられるよう、依頼・見た目・天気・時間帯を残す。</summary>
        ReplayHeader MakeReplayHeader()
        {
            HornPart horn = state.Equipped<HornPart>(PartCategory.Horn);
            System.Collections.Generic.List<string> parts = new System.Collections.Generic.List<string>();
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

        HornPart WatchedHorn()
        {
            string id = watching.header.hornId;
            return string.IsNullOrEmpty(id) ? null : PartCatalog.Get(id) as HornPart;
        }

        /// <summary>保存したリプレイを見に来たとき：周りの車を記録に結び付けて、すぐ再生する。</summary>
        void StartWatching()
        {
            // 記録したときに付けていたパーツを付けた、見るためだけの状態で積む（自分のセーブの状態は変えない）
            PlayerState shown = new PlayerState();
            if (watching.header.look != null)   // 前の版のファイル（付けていたパーツが無い）でも、ガレージで選んだパーツは出す
                foreach (string id in watching.header.look.parts)
                    shown.Equip(PartCatalog.Get(id));
            if (watching.header.equippedIds != null)
                foreach (string id in watching.header.equippedIds)
                    shown.Equip(PartCatalog.Get(id));
            shown.weather = (WeatherKind)watching.header.weather;
            truck.ApplyLoadout(shown, job, LoadBalance.Center, false);
            truck.SetParked(true);
            for (int i = 0; i < watching.segments.Count; i++)
            {
                ReplayData.Segment s = watching.segments[i];
                CourseInfo stage = StageAt(i, watching.segments.Count);
                s.Bind(stage != null ? stage.traffic : s.highway && hw != null ? hw.info.traffic : cityCourse.traffic);
            }
            foreach (ReplayData.Segment s in watching.segments)
                foreach (TrafficCar c in s.cars)
                    if (c != null) c.running = false;
            cityCourse.StopTraffic();
            if (hw != null) hw.info.StopTraffic();   // 生成役が車を出し入れしないように
            foreach (Stage st in stages) st.info.StopTraffic();
            phase = Phase.Result;
            SetActive(resultPanel, false);
            BeginReplay(watching);
        }

        /// <summary>町へ移るときの高速：記録中なら消さずに隠す（リプレイで見せる）。</summary>
        void DropHighway(GameObject root)
        {
            if (recorder != null && recorder.Recording)
            {
                replayHighway = root;
                root.SetActive(false);
            }
            else Destroy(root);
        }

        // =====================================================================
        // ボタンから呼ぶ（OnClick に登録してある）
        // =====================================================================
        /// <summary>結果の画面の「リプレイを見る」。</summary>
        public void StartReplay()
        {
            if (phase != Phase.Result || recorder == null || recorder.Data == null || !recorder.Data.Playable) return;
            BeginReplay(recorder.Data);
        }

        /// <summary>結果の画面の「リプレイを保存」。</summary>
        public void SaveReplay()
        {
            if (recorder == null || recorder.Data == null) return;
            string path = ReplayFile.Save(recorder.Data);
            if (replaySaveButton != null)
            {
                Text label = replaySaveButton.GetComponentInChildren<Text>();
                if (label != null) label.text = path != null ? "保存した\n<size=15>車庫の「リプレイ」で見る</size>" : "保存できなかった";
                replaySaveButton.interactable = path == null;
            }
            if (path != null) Debug.Log("[Replay] 保存した: " + path);
            Select(resultBackButton);
        }

        void BeginReplay(ReplayData data)
        {
            if (data == null || !data.Playable) { if (watching != null) LeaveWatching(); return; }
            replay = new ReplayPlayer(data, truck, signals, effects);
            replay.SegmentShown += ShowReplaySegment;
            phase = Phase.Replay;
            SetActive(resultPanel, false);
            Deselect();
            replayUiHidden = false;
            photoWasActive = false;
            replay.Begin();
            replayCam.Begin(data, replay);
            SetReplayView(0);
        }

        /// <summary>リプレイを終えて、結果の画面へ戻る。</summary>
        public void EndReplay()
        {
            if (phase != Phase.Replay) return;
            digesting = false;
            if (photo.Active) photo.Exit();
            replay.End();
            replay = null;
            replayCam.End();
            Cursor.visible = true;
            if (watching != null) { phase = Phase.Result; LeaveWatching(); return; }
            phase = Phase.Result;
            cam.mode = CameraMode.Orbit;
            SetActive(resultPanel, true);
            Select(resultBackButton);
        }

        /// <summary>保存したリプレイを見終えて、車庫へ戻る。</summary>
        void LeaveWatching()
        {
            gm.PendingReplay = null;
            TimeOfDay.Load();   // 見るために変えた時間帯を、自分の設定に戻す
            gm.GoTo(GameScenes.Garage);
        }

        public void ToggleReplayPlay()
        {
            if (replay == null) return;
            if (!replay.Playing && replay.Time >= replay.Duration - 0.01f) replay.Seek(0f);   // 最後まで見たら頭から
            replay.Playing = !replay.Playing;
            Deselect();   // ボタンを選んだままだと、Space で 2 回押したことになる
        }

        // =====================================================================
        // 再生中
        // =====================================================================
        void UpdateReplay()
        {
            // 撮影モードの間と、抜けた直後のフレーム（同じキーで抜けたとき）は、ここでは何もしない
            bool photoNow = photo.Active;
            bool justLeft = photoWasActive && !photoNow;
            photoWasActive = photoNow;
            if (photoNow) return;
            if (justLeft) { SetReplayView(replayView01); return; }   // 撮影モードは抜けるときに追走のカメラを戻すので、今の視点に合わせ直す

            if (GameInput.PhotoPressed) { photo.Enter(); photoWasActive = true; return; }
            if (GameInput.GiveUpPressed || GameInput.MenuBackPressed) { EndReplay(); return; }
            if (GameInput.ShootPressed) ToggleReplayPlay();
            Vector2Int d = GameInput.DirPressed;
            if (d.x != 0) replay.Seek(replay.Time + d.x * 5f);
            if (d.y != 0) replay.ChangeSpeed(d.y);
            bool viewKey = GameInput.CameraPressed;
            if (viewKey) SetReplayView((replayView01 + 1) % ReplayShots.Length);
            if (GameInput.HelpPressed && !viewKey)   // パッドの X は視点だけ（Tab で隠す）
            {
                replayUiHidden = !replayUiHidden;
                Cursor.visible = !replayUiHidden;   // 録画するときは、マウスも消す
            }

            replay.Tick(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            DigestTick();   // ダイジェストのときは、カットの終わりで次のカットへ
            if (phase != Phase.Replay) return;
            if (replayView != null)
                replayView.Show(replay.Time, replay.Duration, replay.Playing, replay.Speed, ReplayViewName(), DigestCaption() ?? replayCam.AdjustText,
                    ReplayKeys + "\n" + ReplayViewHelp());
        }

        string ReplayViewName()
        {
            string digest = DigestTitle();
            if (digest != null) return digest;
            if (replayView01 == 0) return "追走";
            if (replayView01 == 1) return "運転席";
            return replayCam.ShotName(ReplayShots[replayView01]);
        }

        string ReplayViewHelp()
        {
            switch (ReplayShots[replayView01])
            {
                case ReplayCamera.Shot.None: return replayView01 == 1 ? "マウス：見回す　ホイール：ズーム　B：ぼかし" : "ホイール：画角　B：ぼかし　R：元に戻す";
                case ReplayCamera.Shot.Orbit: return "ドラッグ：回す　Shift+ホイール：距離　" + ReplayAdjustKeys;
                case ReplayCamera.Shot.Free: return "WASD：動かす　Q/E：下・上　ドラッグ：向き　Shift：速く　" + ReplayAdjustKeys;
                default: return ReplayAdjustKeys;
            }
        }

        void SetReplayView(int index)
        {
            replayView01 = index;
            ReplayCamera.Shot shot = ReplayShots[index];
            replayCam.SetShot(shot);
            cam.enabled = shot == ReplayCamera.Shot.None;
            if (shot == ReplayCamera.Shot.None)
            {
                cam.mode = index == 1 ? CameraMode.Cabin : CameraMode.Chase;
                cam.Snap();
            }
        }

        /// <summary>見せる区間に合わせて、高速と町を出し分ける。</summary>
        void ShowReplaySegment(bool highway)
        {
            int count = replay != null ? replay.SegmentCount : 0;
            if (replay != null && StageAt(replay.ShownSegment, count) != null)   // 本物の地図の下道がある便：区間ごとの世界だけを出す
            {
                for (int i = 0; i < stages.Count; i++)
                    if (stages[i].root != null) stages[i].root.SetActive(i == replay.ShownSegment);
                if (cityRoot != null) cityRoot.SetActive(false);
                if (skyline != null) skyline.SetActive(false);
                if (sceneCamera != null) sceneCamera.farClipPlane = highway ? 6000f : RealTownFarClip;
                return;
            }
            GameObject hwRoot = hw != null ? hw.root : replayHighway;
            if (hwRoot != null && hwRoot.activeSelf != highway) hwRoot.SetActive(highway);
            if (cityRoot != null && cityRoot.activeSelf == highway) cityRoot.SetActive(!highway);
            if (skyline != null && skyline.activeSelf == highway) skyline.SetActive(!highway);
            if (sceneCamera != null) sceneCamera.farClipPlane = highway ? 6000f : townFarClip;
        }

        static void Deselect()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
    }
}
