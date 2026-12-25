using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Text = UnityEngine.UI.Text;
using Button = UnityEngine.UI.Button;
using Toggle = UnityEngine.UI.Toggle;

namespace DekotoraLegend
{
    /// <summary>
    /// 車庫（Garage シーン）の進行役。ハブメニューから、依頼・カスタマイズ・ショップに行く。
    ///   ハブ ─ 依頼（案件選択）→ 積み込み（重量配分・荷物の固定・時間帯）→ 出発（Drive_Town へ）
    ///       ├ カスタマイズ（持っているパーツの付け外し・修理・給油）→ ハブ
    ///       └ パーツショップ（Shop シーン。パーツを買うのはここだけ）
    /// 建物・照明・カメラ・画面（GarageCanvas）はシーンに置いたオブジェクト。トラックだけは装備に合わせて再生時に組み立てる。
    /// トラックの組み立て・ステータス表示・パーツの1行は ShowroomUI（ショップと共通）。
    /// 固定のボタンは OnClick からここの公開メソッドを呼ぶ。一覧（案件・パーツ）はプレハブを並べる。
    /// シーンは「シーンツール → 車庫 → UI を作る」で作れる。
    /// カスタマイズの画面はショップと同じ配置：左に細いパーツ一覧（下に整備・補給）、右下にステータスの帯、右上の広いところにトラック。
    /// 選んだ行（マウスを乗せた・パッドで選んだ）だけメリット・デメリットを出し、ステータスは「今の装備 → そのパーツを付けると」で比べる。
    /// トラックの見え方は ShowroomViewControl（ドラッグで回す・ホイールで寄る・向きのボタン）、「UI を隠す」（Tab・X）でトラックだけを見せる。
    /// 前の版の配置（右にステータスの大きいパネル）のシーンでも動く（比べ・ビュー操作は無し）。
    /// 見た目の細かいカスタム（色・内装・小物）と絵柄エディタはまだ SampleScene だけ。
    /// </summary>
    public class GarageScene : MonoBehaviour
    {
        enum Step { Hub, Jobs, Customize, Loading }

        [Header("シーン")]
        [Tooltip("トラックを置く場所")]
        [SerializeField] Transform truckSpot;
        [SerializeField] Camera sceneCamera;

        [Header("上の帯")]
        [Tooltip("前の版の上の帯の文字（今の版は帯を置かない。情報はハブのカードと右下の計器に出す）")]
        [SerializeField] Text statusText;

        [Header("ハブメニュー")]
        [SerializeField] GameObject hubPanel;
        [Tooltip("前回の配送の結果や、次にやることの案内")]
        [SerializeField] Text hubNoteText;

        [Tooltip("ハブメニューの「出発前の確認」カード（所持金・天気・燃料・損傷・疲労・会社の成績）")]
        [SerializeField] GarageStatusCard statusCard;
        [Tooltip("ハブの右下の計器（燃料など）。ハブのときだけ出す")]
        [SerializeField] GameObject hubGauges;
        [SerializeField] FuelMeterView fuelMeter;
        [SerializeField] FatigueMeterView fatigueMeter;
        [SerializeField] DamageMeterView damageMeter;

        [Header("依頼（案件選択）")]
        [SerializeField] GameObject jobsPanel;
        [SerializeField] Text weatherText;
        [SerializeField] RectTransform jobList;
        [SerializeField] JobItemView jobItemPrefab;
        [Tooltip("B案：左の一覧の1行と、右の詳細（両方あるときはこちらを使い、無ければ jobItemPrefab の札で並べる）")]
        [SerializeField] JobRowView jobRowPrefab;
        [Tooltip("依頼一覧の段の見出し（無ければ、段に分けずに並べる）")]
        [SerializeField] JobSectionView jobSectionPrefab;
        [SerializeField] JobDetailView jobDetail;
        [Tooltip("依頼を決定したときに地図の上に開く詳細の枠。無い前の版の画面では、詳細はいつも出ている")]
        [SerializeField] JobPanelView jobPanel;
        [Tooltip("エリア別の一覧：都道府県のタブと見出し（あれば、一覧をエリアごとに分けて L / R で切り替える）")]
        [SerializeField] AreaPanelView areaPanel;
        [Tooltip("エリア別の一覧：右の地図（選んでいるエリアの都県をハイライトする）")]
        [SerializeField] AreaMapView areaMap;

        [Header("カスタマイズ")]
        [Tooltip("パーツ一覧の左の、カテゴリの列（無ければ今までどおり全部を1本に並べる）")]
        [SerializeField] PartCategoryColumn categoryColumn;
        bool columnHooked;
        [SerializeField] GameObject prepPanel;
        [SerializeField] RectTransform partList;
        [SerializeField] PartItemView partItemPrefab;
        [Tooltip("パーツ一覧のカテゴリ見出し")]
        [SerializeField] Text sectionLabelPrefab;
        [Tooltip("ステータスの帯（前の版はステータスのパネル）")]
        [SerializeField] GameObject statusPanel;
        [Tooltip("速度・ハンドリング・重量・かっこよさ・燃料・燃費 の順")]
        [SerializeField] StatRowView[] statRows = new StatRowView[6];
        [Tooltip("比べている内容（「選んだパーツを付けると」など）。空なら前の版の表示（比べない）")]
        [SerializeField] Text compareText;
        [SerializeField] Text loadText;
        [SerializeField] Text sizeText;
        [SerializeField] Button repairButton;
        [SerializeField] Button fuelButton;
        [SerializeField] Button restButton;

        [Header("カスタマイズのビュー操作")]
        [Tooltip("カスタマイズのときだけ出すもの（向きのボタンの列・操作の案内）")]
        [SerializeField] GameObject[] customizeOnly;
        [Tooltip("ここにマウスがあるときは、ドラッグ・ホイールでカメラを動かさない（一覧・帯など）")]
        [SerializeField] RectTransform[] viewBlockers;
        [Tooltip("「UI を隠す」で隠すもの")]
        [SerializeField] GameObject[] hideInViewMode;
        [Tooltip("UI を隠しているときだけ出す案内")]
        [SerializeField] GameObject viewModeHint;
        [Tooltip("カスタマイズのとき、トラックを画面の上へずらす角度（下のステータスの帯にかからないように）")]
        [SerializeField] float cameraPitch = 4f;

        [Header("積み込み")]
        [SerializeField] GameObject loadingPanel;
        [Tooltip("トラックの絵（荷物の位置・重心・固定ベルト）とメーター。無ければ前の版の文字だけの画面")]
        [SerializeField] LoadingView loadView;
        [SerializeField] Text jobText;
        [Tooltip("前寄り・中央・後ろ寄り の順")]
        [SerializeField] Toggle[] balanceToggles = new Toggle[3];
        [SerializeField] Text balanceNoteText;
        [SerializeField] Toggle strapToggle;
        [SerializeField] Text summaryText;
        [SerializeField] Text fuelWarningText;
        [SerializeField] Button departButton;

        [Header("お知らせ")]
        [SerializeField] GameObject toast;
        [SerializeField] Text toastText;

        MainGameManager gm;
        PlayerState state;
        TruckController truck;
        ChaseCamera cam;
        JobDef pending;                 // 選んだ案件（雨の夜の条件を入れたもの）
        LoadBalance balance = LoadBalance.Center;
        bool strapped;
        float toastUntil;
        Step step;
        ShowroomViewControl view;
        bool uiHidden;
        GameObject selectedBeforeHide;
        PartItemView focused;         // 選んでいる行（マウスを乗せた・パッドで選んだ）
        GameObject lastSelected;
        readonly List<KeyValuePair<PartItemView, CustomPart>> partItems = new List<KeyValuePair<PartItemView, CustomPart>>();

        static readonly string[] BalanceNotes =
        {
            "前輪に荷重。ハンドルは効くが、駆動輪（後輪）が軽くなり坂で空転しやすい。",
            "バランス型。迷ったらこれ。",
            "後輪に荷重。坂に強いが、前輪が軽くなり曲がりにくい。",
        };

        void Awake()
        {
            gm = MainGameManager.Instance;
            state = gm.State;
            GameInput.MenuMode = true;

            truck = ShowroomUI.BuildParkedTruck(transform, truckSpot, gm);
            cam = ShowroomUI.SetupCamera(sceneCamera, truck, GarageView.Front);
            if (compareText != null)
            {
                // 今の配置：カスタマイズのときだけ、ショップと同じビュー操作を使う
                view = GetComponent<ShowroomViewControl>();
                if (view == null) view = gameObject.AddComponent<ShowroomViewControl>();
                view.cam = cam;
                view.blockers = viewBlockers;
                view.enabled = false;
            }
            if (toast != null) toast.SetActive(false);
            if (viewModeHint != null) viewModeHint.SetActive(false);
            if (areaPanel != null) areaPanel.onPick = a => ShowArea(a, true);
            if (jobPanel != null)
            {
                if (jobPanel.closeButton != null) jobPanel.closeButton.onClick.AddListener(() => CloseJobPanel(true));
                jobPanel.Close();
            }
        }

        ShowroomLayout.Refs layout = new ShowroomLayout.Refs();
        ShowroomFold fold;   // カスタマイズの右上に畳んだ、向きの列

        void Start()
        {
            if (compareText != null && prepPanel != null) layout = ShowroomLayout.Apply(prepPanel.transform.parent, false);
            fold = new ShowroomFold(layout, prepPanel, false);
            if (areaMap != null)
            {
                // 選んでいる県も、ボタンの ON と同じ金色に
                areaMap.onLine = UiTheme.Gold;
                areaMap.onFill = new Color(UiTheme.Gold.r, UiTheme.Gold.g, UiTheme.Gold.b, 0.3f);
            }
            if (hubPanel != null) ShowroomLayout.Hub(hubPanel.transform as RectTransform);
            if (hubPanel == null && jobsPanel == null)
            {
                Debug.LogWarning("[GarageScene] 車庫の UI がありません。「シーンツール → 車庫 → UI を作る」で作ってください。");
                return;
            }
            if (hubPanel == null)
                Debug.LogWarning("[GarageScene] ハブメニューがありません。「シーンツール → 車庫 → UI を作る」をもう一度実行すると足されます。");
            ShowStep(hubPanel != null ? Step.Hub : Step.Jobs);
            PlayStory();
        }

        /// <summary>車庫に入ったときのノベル（配送のあと → 車庫）。</summary>
        void PlayStory()
        {
            JobSettlement last = gm.LastResult;
            NovelContext ctx = new NovelContext();
            if (last != null)
            {
                ctx.destinationId = last.destinationId;
                ctx.hasResult = true;
                ctx.delivered = last.delivered;
            }
            gm.PlayNovels(NovelDirector.GarageTimings(last), ctx, null);
            if (last != null) last.storyPlayed = true;
        }

        // =====================================================================
        // トラックとカメラ
        // =====================================================================
        void Update()
        {
            if (step == Step.Jobs && areaPanel != null && fullBoard != null && !JobPanelOpen)
            {
                // L / R（Q / E）でエリアを切り替える
                if (GameInput.MenuPrevTabPressed) ShowArea(AreaCatalog.Step(currentArea, -1), true);
                else if (GameInput.MenuNextTabPressed) ShowArea(AreaCatalog.Step(currentArea, 1), true);
            }
            // キーボードの Esc（ゲームパッドの B は MenuBackAssist が受け、「受ける」のときだけ JobsBackOverride に来る）
            if (step == Step.Jobs && !SettingsPanel.BlocksBack && GameInput.EscapePressed) JobsCancel();
            if (step == Step.Customize && view != null)
            {
                fold.Frame(cam, view, cameraPitch);
                if (GameInput.EscapePressed) fold.Back();
                // カメラを回す・寄るは ShowroomViewControl。ここは UI を隠す・戻すと、選んでいる行
                if (GameInput.ViewTogglePressed || (uiHidden && (GameInput.PausePressed || GameInput.MenuBackPressed))) ToggleUi();
                GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                if (sel != lastSelected)
                {
                    lastSelected = sel;
                    PartItemView row = sel != null ? sel.GetComponentInParent<PartItemView>() : null;
                    if (row != null)
                    {
                        Focus(row);
                        if (sel == row.gameObject) lastSelected = ShowroomFold.SelectRowButton(row);   // 行に移ってきたら、開いて出たボタンを選ぶ
                    }
                    fold.Selected(sel);
                }
            }
            else ShowroomUI.OrbitCamera(cam);   // 右ドラッグで車のまわりを回る
            if (toast != null && toast.activeSelf && Time.unscaledTime > toastUntil) toast.SetActive(false);
        }

        void Toast(string s)
        {
            if (toast == null) return;
            toastText.text = s;
            toast.SetActive(true);
            toastUntil = Time.unscaledTime + 3f;
        }

        // =====================================================================
        // 画面の切り替え
        // =====================================================================
        void ShowStep(Step s)
        {
            if (uiHidden) ToggleUi();
            if (JobPanelOpen) CloseJobPanel(false);
            step = s;
            SetCustomizeView(s == Step.Customize);
            if (customizeOnly != null)
                foreach (GameObject g in customizeOnly) Show(g, s == Step.Customize && !fold.IsFolded(g));
            fold.Show(s == Step.Customize);
            Show(hubPanel, s == Step.Hub);
            Show(hubGauges, s == Step.Hub);
            Show(jobsPanel, s == Step.Jobs);
            Show(prepPanel, s == Step.Customize);
            Show(statusPanel, s == Step.Customize);
            Show(loadingPanel, s == Step.Loading);
            GameObject panel = null;
            switch (s)
            {
                case Step.Hub: RefreshHub(); panel = hubPanel; break;
                case Step.Jobs: BuildJobList(); panel = jobsPanel; break;
                case Step.Customize: BuildPartList(); RefreshPrep(); panel = prepPanel; break;
                case Step.Loading: RefreshLoading(); panel = loadingPanel; break;
            }
            RefreshStatusBar();
            UiTheme.ApplyAll();   // 今できた行やボタンも、すぐ同じ見た目にする
            ShowroomUI.SelectFirst(panel);
            if (s == Step.Jobs) SelectPickedRow();   // エリアのタブより先に、選んでいる依頼の行へ
        }

        static void Show(GameObject panel, bool on)
        {
            if (panel != null) panel.SetActive(on);
        }

        /// <summary>
        /// カスタマイズのときはショップと同じ見せ方（横から、トラックを右上へ。ドラッグ・ホイールで動かせる）、
        /// ほかの画面では前からの見せ方（右ドラッグで回る）にする。
        /// </summary>
        void SetCustomizeView(bool on)
        {
            if (view == null || cam == null) return;
            if (on == view.enabled) return;
            if (on)
            {
                view.enabled = true;
                view.SetView(GarageView.Side);
                fold.Reframe();
                fold.Frame(cam, view, cameraPitch);
            }
            else
            {
                view.SetView(GarageView.Front);   // 回した分・寄った分も戻る
                view.enabled = false;
                cam.garagePitch = 0f;
                cam.garageWide = 0f;
                cam.garageShift = 0f;
            }
        }

        // =====================================================================
        // ハブメニュー
        // =====================================================================
        void RefreshHub()
        {
            RefreshRestButton();
            if (hubNoteText == null) return;
            JobSettlement last = gm.LastResult;
            if (last == null)
            {
                hubNoteText.text = "依頼を受けて荷物を運ぼう。\nカスタマイズでは、持っているパーツの付け外しと、修理・給油ができる。新しいパーツはパーツショップで買える。疲れていたら「仮眠と食事」で休もう。";
                return;
            }
            string head = last.delivered ? "<color=#66ff99>" + last.title + "</color>" : "<color=#ff6655>" + last.title + "</color>";
            hubNoteText.text = "前回の配送：" + head + "　収益 " + (last.income >= 0 ? "+" : "-") + FlowUI.Yen(Mathf.Abs(last.income))
                + (state.damage >= 30f || state.fuel < 8f ? "\n<color=#ffe08a>カスタマイズで修理・給油をしておこう。</color>" : "")
                + (state.fatigue >= 50f ? "\n<color=#ffe08a>疲れている。「仮眠と食事」で休んでおこう。</color>" : "");
        }

        void RefreshStatusBar()
        {
            if (statusCard != null) statusCard.Show(state);
            if (fuelMeter != null) fuelMeter.Show(state.fuel, state.TankLiters);
            if (fatigueMeter != null) fatigueMeter.Show(state.fatigue);
            if (damageMeter != null) damageMeter.Show(state.damage);
            if (statusText == null) return;   // 上の帯は外した（今の版）
            if (step == Step.Hub && statusCard != null)
            {
                statusText.text = "車庫";   // 所持金・天気・車と運転手の状態・会社の成績は、ハブのカードに出す
                return;
            }
            statusText.text = "車庫　｜　所持金 " + FlowUI.Yen(state.money)
                + "　｜　信頼 " + state.trust
                + "　｜　人気 " + state.Popularity
                + "　｜　配送 " + state.deliveries + "件"
                + "　｜　燃料 " + state.fuel.ToString("F1") + " / " + state.TankLiters.ToString("F0") + "L"
                + "　｜　損傷 " + state.damage.ToString("F0") + "%"
                + "　｜　疲労 " + state.fatigue.ToString("F0") + "%"
                + "　｜　" + (state.raining ? "<color=#8ec9ff>今夜は" + Weather.NameOf(state.weather) + "</color>" : "今夜は" + Weather.NameOf(state.weather));
        }

        // =====================================================================
        // 依頼（案件選択）
        // =====================================================================
        void BuildJobList()
        {
            if (weatherText != null) weatherText.text = state.WeatherLine;
            ShowroomUI.Clear(jobList);
            // 依頼は JobGenerator が作る（元のデータは Resources/Jobs の JobData アセット）
            List<JobDef> board = JobGenerator.Board(state);
            if (jobRowPrefab != null && jobDetail != null)
            {
                if (areaPanel != null)
                {
                    fullBoard = board;
                    ShowArea(currentArea, false);
                }
                else BuildJobRows(board);
                return;
            }
            foreach (JobDef j in board)
            {
                bool locked = JobGenerator.IsLocked(j, state);
                JobItemView v = Instantiate(jobItemPrefab, jobList);
                v.Show(j, state, locked);
                v.acceptButton.onClick.AddListener(() => AcceptJob(j));
            }
        }

        // ---- エリア別：都道府県のタブで一覧を分け、右の地図でその都県をハイライトする ----
        static string currentArea = "";   // 車庫に戻ってきても、前に見ていたエリアを開く（空なら最初に開くエリア）
        List<JobDef> fullBoard;                  // 全エリアの依頼

        void ShowArea(string a, bool select)
        {
            a = AreaCatalog.Resolve(a);
            currentArea = a;
            List<JobDef> list = new List<JobDef>();
            int cleared = 0;
            if (fullBoard != null)
                foreach (JobDef j in fullBoard)
                {
                    if (j.areaId != a) continue;
                    list.Add(j);
                    if (state.HasCleared(j.id)) cleared++;
                }
            if (JobPanelOpen) CloseJobPanel(false);
            areaPanel.Show(a, state, cleared, list.Count);
            if (areaMap != null)
            {
                areaMap.Highlight(a);
                areaMap.ShowWeather(state);
            }
            if (weatherText != null) weatherText.text = PlayerState.WeatherLineOf(state.AreaWeather(a), AreaCatalog.Name(a) + "の今夜の天気");
            ShowroomUI.Clear(jobList);
            BuildJobRows(list);
            if (select) SelectPickedRow();
        }

        /// <summary>パッドで動かせるように、選んでいる依頼の行を選ぶ（行が無ければそのまま）。</summary>
        void SelectPickedRow()
        {
            if (pickedRow == null || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(pickedRow.gameObject);
        }

        // ---- B案：左に短い一覧、右に選んだ依頼の詳細 ----
        readonly List<JobRowView> jobRows = new List<JobRowView>();
        JobRowView pickedRow;

        void BuildJobRows(List<JobDef> board)
        {
            jobRows.Clear();
            pickedRow = null;
            JobRowView first = null;
            // 段（腕を見込んだ依頼・魅せる指名・いつもの便）に分け、段の頭に見出しを置く
            Dictionary<JobDef, JobTraits.Section> heads = new Dictionary<JobDef, JobTraits.Section>();
            if (jobSectionPrefab != null)
            {
                List<JobDef> sorted = new List<JobDef>();
                foreach (JobTraits.Section sec in JobTraits.Sections(board, state))
                {
                    heads[sec.jobs[0]] = sec;
                    sorted.AddRange(sec.jobs);
                }
                board = sorted;
            }
            foreach (JobDef j in board)
            {
                JobTraits.Section head;
                if (heads.TryGetValue(j, out head)) Instantiate(jobSectionPrefab, jobList).Show(head);
                bool locked = JobGenerator.IsLocked(j, state);
                JobRowView r = Instantiate(jobRowPrefab, jobList);
                r.Show(j, state, locked);
                r.onPicked = PickJob;
                // 決定（A・Enter・クリック）で、詳細の「受ける」へ移る
                if (r.button != null) r.button.onClick.AddListener(() => FocusAccept(r));
                jobRows.Add(r);
                if (first == null && !locked) first = r;
            }
            if (first == null && jobRows.Count > 0) first = jobRows[0];
            LinkJobRowNavigation();
            if (jobDetail.acceptButton != null)
            {
                jobDetail.acceptButton.onClick.RemoveAllListeners();
                jobDetail.acceptButton.onClick.AddListener(() =>
                {
                    if (pickedRow != null && !pickedRow.Locked) AcceptJob(pickedRow.Job);
                });
            }
            if (first != null) PickJob(first);
            else jobDetail.Show(null, state, false);
        }

        /// <summary>
        /// 依頼の行の上下の移動を、一覧の中の隣の行にする。
        /// 自動の移動のままだと、一覧の外（隠れている）の行より、下の「ハブに戻る」のほうが近いと判断されて、
        /// パッドで下へ動かすと先に「ハブに戻る」が選ばれていた。いちばん下の行からだけ、下で「ハブに戻る」へ出る。
        /// 右は詳細の「受ける」ボタン。
        /// </summary>
        void LinkJobRowNavigation()
        {
            Button back = JobsBackButton();
            Button accept = jobDetail != null ? jobDetail.acceptButton : null;
            for (int i = 0; i < jobRows.Count; i++)
            {
                Button b = jobRows[i].button;
                if (b == null) continue;
                UnityEngine.UI.Navigation n = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit };
                n.selectOnUp = i > 0 ? jobRows[i - 1].button : null;
                n.selectOnDown = i + 1 < jobRows.Count ? jobRows[i + 1].button : back;
                n.selectOnRight = jobPanel != null ? null : accept;   // 詳細の枠があるときは、決定で開く
                b.navigation = n;
            }
            LinkJobPanelNavigation();
            if (back != null && jobRows.Count > 0 && jobRows[jobRows.Count - 1].button != null)
            {
                UnityEngine.UI.Navigation n = back.navigation;
                n.mode = UnityEngine.UI.Navigation.Mode.Explicit;
                n.selectOnUp = jobRows[jobRows.Count - 1].button;
                n.selectOnRight = jobPanel != null ? null : accept;
                back.navigation = n;
            }
        }

        Button JobsBackButton()
        {
            if (jobsPanel != null)
                foreach (Button b in jobsPanel.GetComponentsInChildren<Button>(true))
                    if (b.name == "BackToHubButton") return b;
            return null;
        }

        // ---- 詳細の枠（決定で地図の上に開き、キャンセルで閉じる）----
        bool JobPanelOpen { get { return jobPanel != null && jobPanel.IsOpen; } }

        /// <summary>枠の中は「閉じる」と「受ける」の左右だけ（一覧の行へは、キャンセルで戻る）。</summary>
        void LinkJobPanelNavigation()
        {
            if (jobPanel == null || jobPanel.closeButton == null) return;
            Button accept = jobDetail != null ? jobDetail.acceptButton : null;
            jobPanel.closeButton.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnRight = accept };
            if (accept != null)
                accept.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnLeft = jobPanel.closeButton };
        }

        void OpenJobPanel(JobRowView r)
        {
            jobPanel.Open((RectTransform)r.transform);
            DimJobRows(true);
            Button accept = jobDetail != null ? jobDetail.acceptButton : null;
            bool canAccept = !r.Locked && accept != null && accept.gameObject.activeInHierarchy && accept.interactable;
            Button target = canAccept ? accept : jobPanel.closeButton;
            if (target != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(target.gameObject);
        }

        /// <summary>枠を閉じる。select なら、選んでいた依頼の行へ戻る。</summary>
        void CloseJobPanel(bool select)
        {
            if (jobPanel == null) return;
            jobPanel.Close();
            DimJobRows(false);
            if (select) SelectPickedRow();
        }

        /// <summary>枠を開いている間は、選んでいない行を薄くする。</summary>
        void DimJobRows(bool on)
        {
            foreach (JobRowView x in jobRows)
            {
                if (x == null) continue;
                CanvasGroup g = x.GetComponent<CanvasGroup>();
                if (g == null) g = x.gameObject.AddComponent<CanvasGroup>();
                g.alpha = on && x != pickedRow ? 0.45f : 1f;
            }
        }

        /// <summary>依頼を決定したら、詳細の「受ける」を選ぶ（受けられない依頼のときは行のまま）。枠があれば、枠を開く。</summary>
        void FocusAccept(JobRowView r)
        {
            PickJob(r);
            if (jobPanel != null) { OpenJobPanel(r); return; }
            Button accept = jobDetail != null ? jobDetail.acceptButton : null;
            if (r.Locked || accept == null || !accept.gameObject.activeInHierarchy || !accept.interactable || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(accept.gameObject);
        }

        /// <summary>
        /// 依頼一覧のキャンセル（B・Esc）：依頼の行なら「ハブに戻る」へ、「受ける」なら選んでいた依頼の行へ移る。
        /// </summary>
        void OnEnable() { MenuBackAssist.Override += JobsBackOverride; }
        void OnDisable() { MenuBackAssist.Override -= JobsBackOverride; }

        /// <summary>依頼一覧で「受ける」を選んでいるときの B は、戻るボタンではなく、選んでいた依頼の行へ戻す。</summary>
        bool JobsBackOverride(GameObject sel)
        {
            if (step == Step.Customize && fold.Back()) return true;   // カスタマイズで向きの列を開いているときは、列を閉じる
            if (step == Step.Jobs && JobPanelOpen) { CloseJobPanel(true); return true; }   // 枠を開いているときの B は、枠を閉じる
            if (step != Step.Jobs || jobDetail == null || jobDetail.acceptButton == null || sel != jobDetail.acceptButton.gameObject) return false;
            if (pickedRow == null || pickedRow.button == null) return false;
            EventSystem.current.SetSelectedGameObject(pickedRow.button.gameObject);
            return true;
        }

        void JobsCancel()
        {
            if (JobPanelOpen) { CloseJobPanel(true); return; }
            if (EventSystem.current == null || jobDetail == null) return;
            GameObject sel = EventSystem.current.currentSelectedGameObject;
            if (sel == null) return;
            Button accept = jobDetail.acceptButton;
            if (accept != null && sel == accept.gameObject)
            {
                if (pickedRow != null && pickedRow.button != null) EventSystem.current.SetSelectedGameObject(pickedRow.button.gameObject);
                return;
            }
            if (sel.GetComponentInParent<JobRowView>() != null)
            {
                Button back = JobsBackButton();
                if (back != null && back.gameObject.activeInHierarchy) EventSystem.current.SetSelectedGameObject(back.gameObject);
            }
        }

        void PickJob(JobRowView r)
        {
            if (r == pickedRow) return;
            pickedRow = r;
            foreach (JobRowView x in jobRows) if (x != null) x.SetPicked(x == r);
            jobDetail.Show(r.Job, state, r.Locked);
            if (JobPanelOpen) DimJobRows(true);
        }

        void AcceptJob(JobDef j)
        {
            pending = j;
            ShowStep(Step.Loading);
        }

        // =====================================================================
        // カスタマイズ（パーツ・整備・補給）
        // =====================================================================
        /// <summary>持っているパーツだけを並べる（買うのはパーツショップ）。</summary>
        void BuildPartList()
        {
            ShowroomUI.Clear(partList);
            partItems.Clear();
            focused = null;
            if (categoryColumn != null)
            {
                categoryColumn.Setup(ShowroomUI.ListedCategories(), c => PartCatalog.InCategory(c).FindAll(p => state.Owns(p)).Count, null);
                if (!columnHooked)
                {
                    columnHooked = true;
                    categoryColumn.Changed += () => { BuildPartList(); RefreshPrep(); };
                }
            }
            bool all = categoryColumn == null || !categoryColumn.Selected.HasValue;
            bool any = false;
            foreach (PartCategory c in ShowroomUI.ListedCategories())
            {
                if (categoryColumn != null && !categoryColumn.Shows(c)) continue;
                List<CustomPart> list = PartCatalog.InCategory(c).FindAll(p => state.Owns(p));
                if (list.Count == 0) continue;
                any = true;
                if (all) ShowroomUI.AddSection(sectionLabelPrefab, partList, c);
                foreach (CustomPart p in list)
                {
                    PartItemView v = Instantiate(partItemPrefab, partList);
                    if (compareText != null) ShowroomLayout.SlimRow(v);
                    ShowroomUI.FillPartRow(v, p);
                    if (v.subButton != null) v.subButton.gameObject.SetActive(false);
                    CustomPart part = p;
                    v.actionButton.onClick.AddListener(() => PartAction(part));
                    v.Hovered += Focus;
                    partItems.Add(new KeyValuePair<PartItemView, CustomPart>(v, p));
                }
            }
            Text hint = Instantiate(sectionLabelPrefab, partList);
            hint.text = (any ? "" : "<color=#c8c8c8>このカテゴリのパーツは、まだ持っていない。</color>\n")
                + "<color=#ffe08a>新しいパーツは、ハブの「パーツショップ」で買える（試着もできる）。</color>";
            hint.fontSize = 20;
            hint.fontStyle = FontStyle.Normal;
            UiTheme.ApplyTo(hint.gameObject);
            RefreshPartItems();
        }

        /// <summary>パーツの行の「装着中・所有」とボタンを今の状態に合わせる。</summary>
        void RefreshPartItems()
        {
            foreach (KeyValuePair<PartItemView, CustomPart> kv in partItems)
            {
                CustomPart p = kv.Value;
                bool on = state.IsEquipped(p);
                kv.Key.nameText.text = p.displayName + "　" + (on ? "<color=#66ff99>装着中</color>" : "所有（未装着）");
                ShowroomUI.SetButton(kv.Key.actionButton, on ? "外す" : "装着する", true);
                if (compareText == null) continue;   // 前の版の配置：メリット・デメリットは全部の行に出す
                bool isFocused = kv.Key == focused;
                string tag = on ? "装着中" : "所有";
                kv.Key.nameText.text = p.displayName;
                kv.Key.priceText.text = isFocused ? tag : "<color=" + (on ? "#7FE0A0" : "#D3DBF2") + ">" + tag + "</color>";
                kv.Key.effectText.text = ShowroomLayout.ShortEffect(p);
                kv.Key.meritText.gameObject.SetActive(false);   // メリット・デメリットは右下に出す
                ShowroomLayout.SlimRowFocus(kv.Key, isFocused);
            }
        }

        /// <summary>付け外し（持っているパーツだけ）。</summary>
        void PartAction(CustomPart p)
        {
            if (!state.Owns(p)) return;
            if (state.IsEquipped(p)) state.Unequip(p.category);
            else state.Equip(p);
            TruckController shown = ShowroomUI.RefreshTruck(truck, state);
            if (shown != truck)
            {
                // 車種を替えたので、トラックを作り直した
                truck = shown;
                ShowroomUI.Retarget(cam, truck);
            }
            RefreshPartItems();
            RefreshPrep();
            RefreshStatusBar();
        }

        /// <summary>行を選ぶ：その行だけメリット・デメリットを出し、ステータスの比べにそのパーツを入れる。</summary>
        void Focus(PartItemView v)
        {
            if (v == focused) return;
            bool carry = compareText != null && ShowroomFold.HasSelection(focused);
            focused = v;
            RefreshPartItems();
            RefreshPrep();
            if (carry) lastSelected = ShowroomFold.SelectRowButton(v);   // 前の行のボタンは消えるので、選んでいる所も一緒に移す
        }

        CustomPart FocusedPart()
        {
            if (focused == null) return null;
            foreach (KeyValuePair<PartItemView, CustomPart> kv in partItems)
                if (kv.Key == focused) return kv.Value;
            return null;
        }

        /// <summary>ステータス：今の装備と、選んだパーツを付けたとき（付けていなければ）を比べる。</summary>
        void ShowStats(float cargoKg)
        {
            if (compareText == null) { ShowroomUI.ShowStats(statRows, state, cargoKg); return; }   // 前の版の配置
            TruckStats now = state.Stats(cargoKg);
            CustomPart f = FocusedPart();
            bool preview = f != null && !state.IsEquipped(f);
            TruckStats after = preview
                ? ShowroomUI.StatsWith(state, new Dictionary<PartCategory, CustomPart> { { f.category, f } }, cargoKg)
                : now;
            ShowroomUI.ShowStatsCompare(statRows, state, now, after);
            compareText.text = preview ? "<color=#FFD166>「" + f.displayName + "」を付けると</color>" : "今の装備";
            if (layout.detail != null) layout.detail.text = ShowroomLayout.Merit(f).Replace("\n", "　");
        }

        void RefreshPrep()
        {
            // 依頼を受ける前は荷物なしで計る
            float cargoKg = pending != null ? pending.cargoKg : 0f;
            ShowStats(cargoKg);
            loadText.text = (pending != null ? "荷物 " + (cargoKg / 1000f).ToString("F1") + " t 込み" : "荷物なし") + "　人気 " + state.Popularity
                + "　保安コスト " + FlowUI.Yen(state.SafetyCost) + " / 件";
            sizeText.text = ShowroomUI.SizeLine(state);
            if (layout.head != null)
                layout.head.text = "カスタマイズ　<size=24><color=#D3DBF2>所持金</color></size> <size=32>" + FlowUI.Yen(state.money) + "</size>";

            int repairCost = Mathf.CeilToInt(state.damage) * Tuning.RepairPricePerPercent;
            ShowroomUI.SetButton(repairButton, "修理する（損傷 " + state.damage.ToString("F0") + "% → 0%　" + FlowUI.Yen(repairCost) + "）",
                state.damage > 0.5f);
            float add = state.TankLiters - state.fuel;   // 1 回で満タンにする
            int fuelCost = Mathf.CeilToInt(add * Tuning.FuelPricePerLiter);
            ShowroomUI.SetButton(fuelButton, "満タンにする +" + add.ToString("F1") + "L（" + FlowUI.Yen(fuelCost) + "）　現在 " + state.fuel.ToString("F1") + "L",
                add > 0.1f);
            RefreshRestButton();
        }

        /// <summary>「仮眠と食事」のボタン（ハブにある。前の版ではカスタマイズの整備・補給）。</summary>
        void RefreshRestButton()
        {
            if (restButton != null && hubPanel != null && restButton.transform.parent == hubPanel.transform)
            {
                ShowroomUI.SetButton(restButton, "仮眠と食事", state.fatigue > 1f);
                UiButtonSkin.Of(restButton).SetIcon("rest", state.fatigue > 1f
                    ? "疲労 " + state.fatigue.ToString("F0") + "% → 0%　" + FlowUI.Yen(Tuning.RestPrice)
                    : "疲れていない（" + FlowUI.Yen(Tuning.RestPrice) + "）");
                return;
            }
            ShowroomUI.SetButton(restButton, "仮眠と食事（疲労 " + state.fatigue.ToString("F0") + "% → 0%　" + FlowUI.Yen(Tuning.RestPrice) + "）",
                state.fatigue > 1f);
        }

        void AfterService()
        {
            if (step == Step.Customize)
            {
                RefreshPrep();
                RefreshPartItems();
            }
            else if (step == Step.Hub) RefreshHub();
            RefreshStatusBar();
        }

        // =====================================================================
        // 積み込み
        // =====================================================================
        void RefreshLoading()
        {
            RefreshTimeOfDay();
            if (jobText != null)
                jobText.text = pending.name + "　荷物：" + pending.cargoName + " " + (pending.cargoKg / 1000f).ToString("F1") + "t（"
                    + FlowUI.Fragility(pending.fragility) + "）";
            for (int i = 0; i < balanceToggles.Length; i++)
                if (balanceToggles[i] != null) balanceToggles[i].SetIsOnWithoutNotify(i == (int)balance);
            if (balanceNoteText != null) balanceNoteText.text = BalanceNotes[(int)balance];
            strapToggle.SetIsOnWithoutNotify(strapped);
            Text strapLabel = strapToggle.GetComponentInChildren<Text>(true);
            if (strapLabel != null)
            {
                if (loadView != null) strapLabel.text = strapped ? "使う　✔" : "使わない";
                else strapLabel.text = strapped ? "固定ベルトあり（" + FlowUI.Yen(Tuning.StrapPrice) + "）　✔" : "固定ベルトを使う（" + FlowUI.Yen(Tuning.StrapPrice) + "）";
            }
            if (summaryText != null)
                summaryText.text = "納期 " + FlowUI.Time(pending.timeLimitSec) + "　報酬 " + FlowUI.Yen(pending.reward)
                    + "　届け先 " + Destinations.Name(pending);
            if (fuelWarningText != null)
            {
                fuelWarningText.gameObject.SetActive(state.fuel < 8f);
                fuelWarningText.text = "燃料が少ない（" + state.fuel.ToString("F1") + "L）。ガス欠になると配送失敗。";
            }
            if (loadView != null) loadView.Show(pending, state, balance, strapped);
            ShowroomUI.SetButton(departButton, "出発する", !strapped || state.money >= Tuning.StrapPrice);
        }

        // =====================================================================
        // 時間帯（積み込みの画面で選ぶ。走る画面は保存した時間帯で始まる）
        // =====================================================================
        static readonly string[] TimeNotes =
        {
            "朝：朝焼けの中を走る。街の明かりはまばら",
            "昼：いちばん見通しがいい。電飾は目立たない",
            "夕方：夕焼けの空。電飾が灯りはじめる",
            "夜：電飾がいちばん映える。デコトラの本番",
        };

        GameObject timeRow;
        Toggle[] timeToggles;
        Text timeNote;

        /// <summary>
        /// 積み込みの画面の右上に、時間帯（朝・昼・夕方・夜）を選ぶ札を出す。
        /// シーンを作り直さなくて済むよう、重量配分のボタンと説明の文字を複製して組む（はじめて開いたときに1回だけ）。
        /// </summary>
        void BuildTimeOfDayRow()
        {
            if (timeRow != null || loadingPanel == null) return;
            Toggle sample = null;
            foreach (Toggle t in balanceToggles) if (t != null) { sample = t; break; }
            if (sample == null) return;

            RectTransform card = new GameObject("TimeOfDayCard", typeof(RectTransform)).GetComponent<RectTransform>();
            card.SetParent(loadingPanel.transform, false);
            card.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;   // パネルの縦の並びには入れない
            card.anchorMin = card.anchorMax = new Vector2(1f, 1f);
            card.pivot = new Vector2(0f, 1f);
            card.anchoredPosition = new Vector2(24f, 0f);
            card.sizeDelta = new Vector2(560f, 150f);
            UnityEngine.UI.Image back = card.gameObject.AddComponent<UnityEngine.UI.Image>();
            back.color = new Color(0.07f, 0.08f, 0.12f, 0.92f);

            Text label = sample.GetComponentInChildren<Text>(true);
            Text head = NewText(card, "Header", "時間帯", label, 26, FontStyle.Bold, Color.white, new Vector2(16f, -10f), new Vector2(528f, 34f));
            head.alignment = TextAnchor.MiddleLeft;

            RectTransform row = new GameObject("TimeRow", typeof(RectTransform)).GetComponent<RectTransform>();
            row.SetParent(card, false);
            row.anchorMin = row.anchorMax = new Vector2(0f, 1f);
            row.pivot = new Vector2(0f, 1f);
            row.anchoredPosition = new Vector2(16f, -48f);
            row.sizeDelta = new Vector2(528f, 52f);
            UnityEngine.UI.HorizontalLayoutGroup h = row.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            h.spacing = 8f;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = true;
            UnityEngine.UI.ToggleGroup group = row.gameObject.AddComponent<UnityEngine.UI.ToggleGroup>();
            group.allowSwitchOff = false;

            timeToggles = new Toggle[TimeOfDay.Names.Length];
            for (int i = 0; i < timeToggles.Length; i++)
            {
                Toggle t = Instantiate(sample, row);
                t.name = "Time" + (TimeOfDay.Mode)i;
                t.onValueChanged = new Toggle.ToggleEvent();   // 複製元（重量配分）の呼び先を外す
                t.group = group;
                Text tl = t.GetComponentInChildren<Text>(true);
                if (tl != null) tl.text = TimeOfDay.Names[i];
                TimeOfDay.Mode m = (TimeOfDay.Mode)i;
                t.onValueChanged.AddListener(on => { if (on) SetTimeOfDay(m); });
                timeToggles[i] = t;
            }
            Color small = balanceNoteText != null ? balanceNoteText.color : new Color(0.75f, 0.77f, 0.82f);
            timeNote = NewText(card, "Note", "", label, 19, FontStyle.Normal, small, new Vector2(16f, -108f), new Vector2(528f, 30f));
            timeNote.alignment = TextAnchor.MiddleLeft;
            timeRow = card.gameObject;
        }

        static Text NewText(RectTransform parent, string name, string text, Text like, int size, FontStyle style, Color color, Vector2 pos, Vector2 sizeDelta)
        {
            RectTransform r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0f, 1f);
            r.anchoredPosition = pos;
            r.sizeDelta = sizeDelta;
            Text t = r.gameObject.AddComponent<Text>();
            if (like != null) t.font = like.font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.raycastTarget = false;
            return t;
        }

        void RefreshTimeOfDay()
        {
            BuildTimeOfDayRow();
            if (timeToggles == null) return;
            int cur = (int)TimeOfDay.Load();
            for (int i = 0; i < timeToggles.Length; i++)
                if (timeToggles[i] != null) timeToggles[i].SetIsOnWithoutNotify(i == cur);
            if (timeNote != null) timeNote.text = TimeNotes[Mathf.Clamp(cur, 0, TimeNotes.Length - 1)];
        }

        /// <summary>走るときの時間帯を決めて保存し、車庫の空にもすぐ反映する（選んだ時間帯をその場で確かめられる）。</summary>
        void SetTimeOfDay(TimeOfDay.Mode m)
        {
            TimeOfDay.Save(m);
            RefreshTimeOfDay();
            SceneEnvironment env = SceneEnvironment.Active;
            if (env != null) env.TransitionTo(EnvironmentCatalog.ForTime(m));
        }

        void SetBalance(LoadBalance b, bool on)
        {
            if (!on) return;
            balance = b;
            RefreshLoading();
        }

        // =====================================================================
        // ボタンから呼ぶ（OnClick / OnValueChanged に登録してある）
        // =====================================================================
        public void GoToTitle() { gm.GoTo(GameScenes.Title); }
        public void ShowHub() { ShowStep(Step.Hub); }
        public void ShowJobs() { ShowStep(Step.Jobs); }
        public void ShowCustomize() { ShowStep(Step.Customize); }
        /// <summary>撮影走行へ（依頼は受けない）。</summary>
        public void GoToPhotograph() { gm.GoTo(GameScenes.DrivePhotograph); }
        public void GoToShop() { gm.GoTo(GameScenes.Shop); }

        // ---- カスタマイズのビュー（向きのボタン・UI を隠す）----
        public void ViewSide() { if (view != null) view.SetView(GarageView.Side); }
        public void ViewFront() { if (view != null) view.SetView(GarageView.Front); }
        public void ViewRear() { if (view != null) view.SetView(GarageView.Rear); }
        public void ViewTop() { if (view != null) view.SetView(GarageView.Top); }
        public void ResetView() { if (view != null) view.ResetAngles(); }

        /// <summary>UI を隠してトラックを画面のまん中に見せる・戻す（カスタマイズのときだけ）。</summary>
        public void ToggleUi()
        {
            if (!uiHidden && step != Step.Customize) return;
            uiHidden = !uiHidden;
            if (hideInViewMode != null)
                foreach (GameObject g in hideInViewMode) if (g != null && !fold.IsFolded(g)) g.SetActive(!uiHidden);
            fold.Show(!uiHidden);
            if (viewModeHint != null) viewModeHint.SetActive(uiHidden);
            if (toast != null && uiHidden) toast.SetActive(false);
            if (cam != null) cam.garageCentered = uiHidden;
            if (EventSystem.current == null) return;
            if (uiHidden)
            {
                selectedBeforeHide = EventSystem.current.currentSelectedGameObject;
                EventSystem.current.SetSelectedGameObject(null);
            }
            else if (selectedBeforeHide != null && selectedBeforeHide.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(selectedBeforeHide);
            else ShowroomUI.SelectFirst(prepPanel);
        }

        public void Repair()
        {
            int cost = Mathf.CeilToInt(state.damage) * Tuning.RepairPricePerPercent;
            if (state.damage <= 0.5f) return;   // お金が足りなくても直せる（所持金は 0 で止まる）
            state.money -= cost;
            state.damage = 0f;
            AfterService();
        }

        public void Refuel()
        {
            float add = state.TankLiters - state.fuel;   // 1 回で満タンにする
            int cost = Mathf.CeilToInt(add * Tuning.FuelPricePerLiter);
            if (add <= 0.1f) return;
            state.money -= cost;
            state.fuel = Mathf.Min(state.TankLiters, state.fuel + add);
            AfterService();
        }

        public void Rest()
        {
            if (state.fatigue <= 1f) return;
            state.money -= Tuning.RestPrice;
            state.fatigue = 0f;
            AfterService();
        }

        public void SetBalanceFront(bool on) { SetBalance(LoadBalance.Front, on); }
        public void SetBalanceCenter(bool on) { SetBalance(LoadBalance.Center, on); }
        public void SetBalanceRear(bool on) { SetBalance(LoadBalance.Rear, on); }

        public void SetStrapped(bool on)
        {
            strapped = on;
            RefreshLoading();
        }

        public void Depart()
        {
            if (pending == null || (strapped && state.money < Tuning.StrapPrice)) return;
            gm.AcceptJob(pending, balance, strapped);
            gm.GoTo(GameScenes.DriveFor(pending));
        }
    }
}
