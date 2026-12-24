using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Text = UnityEngine.UI.Text;

namespace DekotoraLegend
{
    /// <summary>
    /// パーツショップ（Shop シーン）の進行役。パーツを買い、その場で付け外しもできる。
    ///   ・購入して装着：お金を払って持ち物に入れ、そのまま付ける
    ///   ・試着：買う前に付けて、トラックの見た目とステータスを確かめる（買わずに店を出ると元に戻る）
    ///   ・持っているパーツは、車庫と同じように付け外しできる
    /// 車庫のカスタマイズは「持っているパーツの付け外し」だけ。買うのはここだけ（PartShop）。
    /// 画面は左に細いパーツ一覧、右下にステータスの帯。残りの右上の広いところにトラックを見せる。
    /// 一覧の行は短く（名前・効果・ボタン）、選んだ行（マウスを乗せた・パッドで選んだ）だけメリット・デメリットを出す。
    /// ステータスは「今の装備（試着なし）→ 試着と選んだパーツを付けたとき」で比べる。
    /// トラックの見え方は ShowroomViewControl で変えられる（ドラッグで回す・ホイールで寄る・向きのボタン）。
    /// 「UI を隠す」（Tab・パッドの上のボタン）でトラックだけを画面のまん中に見せ、もう一度押すと戻る。
    /// 見せる場所（ショールーム・駐車場・商店街・港）と時間帯は ShopEnvironment で切り替える（UI を隠しているときは ←→ / ↑↓）。
    /// 建物・照明・カメラ・画面（ShopCanvas）はシーンに置いたオブジェクト。トラックは再生時に組み立てる。
    /// シーンは「シーンツール → ショップ → UI を作る」で作れる。
    /// </summary>
    public class ShopScene : MonoBehaviour
    {
        [Header("シーン")]
        [Tooltip("トラックを置く場所")]
        [SerializeField] Transform truckSpot;
        [SerializeField] Camera sceneCamera;

        [Header("上の帯")]
        [SerializeField] Text statusText;

        [Header("パーツ一覧")]
        [SerializeField] GameObject shopPanel;
        [SerializeField] RectTransform partList;
        [SerializeField] PartItemView partItemPrefab;
        [Tooltip("パーツ一覧のカテゴリ見出し")]
        [SerializeField] Text sectionLabelPrefab;
        [Tooltip("パーツ一覧の左の、カテゴリの列（無ければ今までどおり全部を1本に並べる）")]
        [SerializeField] PartCategoryColumn categoryColumn;
        bool columnHooked;
        ShowroomLayout.Refs layout = new ShowroomLayout.Refs();

        [Header("ステータス（右下の帯）")]
        [Tooltip("速度・ハンドリング・重量・かっこよさ・燃料・燃費 の順")]
        [SerializeField] StatRowView[] statRows = new StatRowView[6];
        [Tooltip("比べている内容（「選んだパーツを付けると」など）")]
        [SerializeField] Text compareText;
        [SerializeField] Text sizeText;
        [Tooltip("試着中のパーツと、全部買ったときの値段")]
        [SerializeField] Text trialText;

        [Header("カメラ")]
        [Tooltip("トラックを画面の上へずらす角度（下のステータスの帯にかからないように）")]
        [SerializeField] float cameraPitch = 4f;

        [Header("場所と時間帯")]
        [Tooltip("見せる場所（先頭がはじめの場所）")]
        [SerializeField] ShopSpot[] spots;
        [Tooltip("空・光・霧・画面の仕上げをかけるシーンの環境の置き場（空ならシーンから探す）")]
        [SerializeField] SceneEnvironment sceneEnvironment;
        [Tooltip("場所のボタン（spots と同じ順）")]
        [SerializeField] UnityEngine.UI.Button[] spotButtons;
        [Tooltip("時間帯のボタン（朝・昼・夕方・夜 の順）")]
        [SerializeField] UnityEngine.UI.Button[] timeButtons;

        [Header("ビュー操作")]
        [Tooltip("ここにマウスがあるときは、ドラッグ・ホイールでカメラを動かさない（一覧・帯など）")]
        [SerializeField] RectTransform[] viewBlockers;
        [Tooltip("「UI を隠す」で隠すもの（一覧・ステータスの帯・ビューのボタンなど）")]
        [SerializeField] GameObject[] hideInViewMode;
        [Tooltip("UI を隠しているときだけ出す案内（「Tab：UI を戻す」など）")]
        [SerializeField] GameObject viewModeHint;

        [Header("お知らせ")]
        [SerializeField] GameObject toast;
        [SerializeField] Text toastText;

        MainGameManager gm;
        PlayerState state;
        TruckController truck;
        ChaseCamera cam;
        float toastUntil;
        bool leaving;
        ShowroomViewControl view;
        ShopEnvironment env;
        bool uiHidden;
        GameObject selectedBeforeHide;
        PartItemView focused;         // 選んでいる行（マウスを乗せた・パッドで選んだ）
        GameObject lastSelected;
        readonly List<KeyValuePair<PartItemView, CustomPart>> partItems = new List<KeyValuePair<PartItemView, CustomPart>>();

        /// <summary>試着しているカテゴリと、試着の前に付けていたパーツ（無ければ null）。</summary>
        readonly Dictionary<PartCategory, CustomPart> trialBefore = new Dictionary<PartCategory, CustomPart>();
        /// <summary>試着を始めたときの燃料。タンクの小さい車種を試着すると燃料が減るので、やめたら戻す。</summary>
        float fuelBeforeTrial = -1f;

        void Awake()
        {
            gm = MainGameManager.Instance;
            state = gm.State;
            GameInput.MenuMode = true;
            truck = ShowroomUI.BuildParkedTruck(transform, truckSpot, gm);
            cam = ShowroomUI.SetupCamera(sceneCamera, truck, GarageView.Side);
            view = GetComponent<ShowroomViewControl>();
            if (view == null) view = gameObject.AddComponent<ShowroomViewControl>();
            view.cam = cam;
            view.blockers = viewBlockers;

            // メッキに周りを映す反射プローブ（画面の仕上げは SceneEnvironment のプリセット）
            NightVisuals.AttachTruckProbe(truck.transform);
            if (sceneEnvironment == null) sceneEnvironment = FindAnyObjectByType<SceneEnvironment>();
            if (sceneEnvironment == null)
                Debug.LogWarning("[ShopScene] SceneEnvironment がありません。「シーンツール → ショップ → UI を作る」で足せます。");
            env = gameObject.AddComponent<ShopEnvironment>();
            env.spots = spots;
            env.scene = sceneEnvironment;
            env.cam = cam != null ? cam.cam : sceneCamera;
            env.truck = truck;
            env.Begin();
            if (toast != null) toast.SetActive(false);
            if (viewModeHint != null) viewModeHint.SetActive(false);
            if (shopPanel != null) layout = ShowroomLayout.Apply(shopPanel.transform.parent, true);
            fold = new ShowroomFold(layout, shopPanel, true);
            fold.Frame(cam, view, cameraPitch);
        }

        void Start()
        {
            if (statusText == null)
            {
                Debug.LogWarning("[ShopScene] ショップの UI がありません。「シーンツール → ショップ → UI を作る」で作ってください。");
                return;
            }
            BuildPartList();
            Refresh();
            RefreshEnvButtons();
            ShowroomUI.SelectFirst(shopPanel);
        }

        void Update()
        {
            fold.Frame(cam, view, cameraPitch);
            if (GameInput.EscapePressed) fold.Back();
            // カメラを回す・寄るは ShowroomViewControl。ここは UI を隠す・戻すだけ
            if (GameInput.ViewTogglePressed || (uiHidden && (GameInput.PausePressed || GameInput.MenuBackPressed))) ToggleUi();
            // UI を隠しているときは、矢印キー・十字キーで場所（左右）と時間帯（上下）を切り替える
            if (uiHidden && env != null && env.Count > 0)
            {
                Vector2Int d = GameInput.DirPressed;
                if (d.x != 0) { env.Next(d.x); AfterEnvChange(); }
                else if (d.y != 0) { env.NextTime(d.y); AfterEnvChange(); }
            }
            // パッド・キーボードで選んだボタンの行を「選んでいる行」にする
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
            if (toast != null && toast.activeSelf && Time.unscaledTime > toastUntil) toast.SetActive(false);
        }

        /// <summary>シーンを出るとき（どこへ行くときも）、買わなかった試着を外す。</summary>
        void OnDestroy() { EndTrials(); }

        void OnEnable() { MenuBackAssist.Override += MenuBack; }
        void OnDisable() { MenuBackAssist.Override -= MenuBack; }

        ShowroomFold fold;   // 右上に畳んだ、場所・時間帯と向きの列

        /// <summary>パッドの B：列を開いているときは、店を出ずに列を閉じる。</summary>
        bool MenuBack(GameObject selected) { return fold != null && fold.Back(); }

        void Toast(string s)
        {
            if (toast == null) return;
            toastText.text = s;
            toast.SetActive(true);
            toastUntil = Time.unscaledTime + 3f;
        }

        // =====================================================================
        // 一覧
        // =====================================================================
        void BuildPartList()
        {
            ShowroomUI.Clear(partList);
            partItems.Clear();
            focused = null;
            if (categoryColumn != null)
            {
                categoryColumn.ShowCounts = false;   // 列が細いので、数は出さない
                categoryColumn.Setup(ShowroomUI.ListedCategories(), c => PartCatalog.InCategory(c).Count, PartCategory.Aero);
                if (!columnHooked)
                {
                    columnHooked = true;
                    categoryColumn.Changed += () => { BuildPartList(); Refresh(); };
                }
            }
            bool all = categoryColumn == null || !categoryColumn.Selected.HasValue;
            foreach (PartCategory c in ShowroomUI.ListedCategories())
            {
                if (categoryColumn != null && !categoryColumn.Shows(c)) continue;
                List<CustomPart> list = PartCatalog.InCategory(c);
                if (list.Count == 0) continue;
                if (all) ShowroomUI.AddSection(sectionLabelPrefab, partList, c);
                foreach (CustomPart p in list)
                {
                    PartItemView v = Instantiate(partItemPrefab, partList);
                    ShowroomLayout.SlimRow(v);
                    ShowroomUI.FillPartRow(v, p);
                    CustomPart part = p;
                    v.actionButton.onClick.AddListener(() => MainAction(part));
                    if (v.subButton != null) v.subButton.onClick.AddListener(() => ToggleTrial(part));
                    v.Hovered += Focus;
                    partItems.Add(new KeyValuePair<PartItemView, CustomPart>(v, p));
                }
            }
        }

        /// <summary>行を選ぶ：その行だけメリット・デメリットを出し、ステータスの比べにそのパーツを入れる。</summary>
        void Focus(PartItemView v)
        {
            if (v == focused) return;
            bool carry = ShowroomFold.HasSelection(focused);
            focused = v;
            Refresh();
            if (carry) lastSelected = ShowroomFold.SelectRowButton(v);   // 前の行のボタンは消えるので、選んでいる所も一緒に移す
        }

        CustomPart FocusedPart()
        {
            if (focused == null) return null;
            foreach (KeyValuePair<PartItemView, CustomPart> kv in partItems)
                if (kv.Key == focused) return kv.Value;
            return null;
        }

        /// <summary>行の「装着中・試着中・所有・値段」とボタンを今の状態に合わせる。</summary>
        void RefreshPartItems()
        {
            foreach (KeyValuePair<PartItemView, CustomPart> kv in partItems)
            {
                CustomPart p = kv.Value;
                PartItemView v = kv.Key;
                bool own = state.Owns(p);
                bool on = state.IsEquipped(p);
                bool trying = on && !own;
                bool isFocused = v == focused;
                // 金の行の上では色を付けず、濃い文字のまま
                string tag = trying ? "試着中" : on ? "装着中" : own ? "所有" : "";
                if (tag.Length > 0 && !isFocused)
                    tag = "<color=" + (trying ? "#8ec9ff" : on ? "#7FE0A0" : "#D3DBF2") + ">" + tag + "</color>";
                v.nameText.text = p.displayName;
                // 持っていれば値段の所に状態を、試着中は値段も要るので効果の頭に出す
                v.priceText.text = own ? tag : FlowUI.Yen(p.price);
                v.effectText.text = trying ? tag + "　" + ShowroomLayout.ShortEffect(p, 2) : ShowroomLayout.ShortEffect(p);
                v.meritText.gameObject.SetActive(false);   // メリット・デメリットは右下に出す（行の高さを変えない）
                ShowroomLayout.SlimRowFocus(v, isFocused);

                // 狭い一覧に入るよう、ボタンの文字は短く
                if (!own) ShowroomUI.SetButton(v.actionButton, "買う", state.money >= p.price);
                else ShowroomUI.SetButton(v.actionButton, on ? "外す" : "装着する", true);

                if (v.subButton != null)
                {
                    // 持っているパーツは試着が要らないので、ボタンを出さない
                    v.subButton.gameObject.SetActive(!own);
                    if (!own) ShowroomUI.SetButton(v.subButton, trying ? "やめる" : "試着", true);
                }
            }
        }

        void Refresh()
        {
            RefreshPartItems();
            RefreshStats();
            if (sizeText != null) sizeText.text = ShowroomUI.SizeLine(state);
            if (trialText != null)
            {
                int total = 0;
                List<string> names = new List<string>();
                foreach (CustomPart p in TrialParts()) { total += p.price; names.Add(p.displayName); }
                trialText.gameObject.SetActive(names.Count > 0);
                trialText.text = "試着中：" + string.Join("・", names.ToArray()) + "　全部買うと " + FlowUI.Yen(total)
                    + "　買わずに店を出ると元に戻る";
                if (layout.clearTrials != null) layout.clearTrials.SetActive(names.Count > 0);
                if (layout.detail != null)
                {
                    layout.detail.gameObject.SetActive(names.Count == 0);
                    layout.detail.text = ShowroomLayout.Merit(FocusedPart()).Replace("\n", "　");
                }
            }
            RefreshStatusBar();
            TruckController shown = ShowroomUI.RefreshTruck(truck, state);
            if (shown != null && shown != truck)
            {
                // 車種を替えるとトラックを作り直すので、カメラ・映り込み・場所の切り替えも新しいトラックに持ち替える
                truck = shown;
                ShowroomUI.Retarget(cam, truck);
                NightVisuals.AttachTruckProbe(truck.transform);
                if (env != null) env.truck = truck;
            }
        }

        /// <summary>
        /// ステータスの帯：今の装備（試着なし）と、試着＋選んだパーツを付けたときを比べる。
        /// </summary>
        void RefreshStats()
        {
            TruckStats before = StatsWith(trialBefore);
            CustomPart f = FocusedPart();
            bool preview = f != null && !state.IsEquipped(f);
            TruckStats after = preview
                ? StatsWith(new Dictionary<PartCategory, CustomPart> { { f.category, f } })
                : state.Stats(0f);
            ShowroomUI.ShowStatsCompare(statRows, state, before, after);
            if (compareText != null)
            {
                string what = preview && trialBefore.Count > 0 ? "試着と「" + f.displayName + "」を付けると"
                    : preview ? "「" + f.displayName + "」を付けると"
                    : trialBefore.Count > 0 ? "試着しているパーツを付けると"
                    : "";
                compareText.text = what.Length > 0 ? "<color=#FFD166>" + what + "</color>" : "今の装備";
            }
        }

        /// <summary>一部のカテゴリの装備を入れ替えたときのステータス（入れ替えはすぐ戻す。null は外す）。</summary>
        TruckStats StatsWith(Dictionary<PartCategory, CustomPart> swap) { return ShowroomUI.StatsWith(state, swap, 0f); }

        void RefreshStatusBar()
        {
            if (statusText == null) return;
            if (layout.info != null)
            {
                statusText.text = "パーツショップ";
                layout.info.text = "人気 " + state.Popularity
                    + "　　燃料 " + state.fuel.ToString("F0") + " / " + state.TankLiters.ToString("F0") + " L"
                    + "　　損傷 " + (state.damage >= 30f ? "<color=#FF9B8A>" : "<color=#ffffff>") + state.damage.ToString("F0") + "%</color>"
                    + "　　<size=36><color=#FFD166>" + FlowUI.Yen(state.money) + "</color></size>";
                return;
            }
            statusText.text = "パーツショップ" + (env != null && env.Count > 0 ? "（" + env.Label + "）" : "") + "　｜　所持金 " + FlowUI.Yen(state.money)
                + "　｜　人気 " + state.Popularity + (trialBefore.Count > 0 ? "（試着中）" : "")
                + "　｜　燃料 " + state.fuel.ToString("F1") + " / " + state.TankLiters.ToString("F0") + "L"
                + "　｜　損傷 " + state.damage.ToString("F0") + "%";
        }

        // =====================================================================
        // 購入・付け外し・試着
        // =====================================================================
        /// <summary>行のボタン：持っていなければ購入して装着、持っていれば付け外し。</summary>
        void MainAction(CustomPart p)
        {
            if (!state.Owns(p))
            {
                if (!PartShop.Buy(state, p, true)) return;
                trialBefore.Remove(p.category);   // 試着していたなら、そのまま自分のものになる
                Toast(p.displayName + "を購入して装着した（残り " + FlowUI.Yen(state.money) + "）");
            }
            else
            {
                // 試着中のカテゴリで持っているパーツを選んだら、試着は終わり
                trialBefore.Remove(p.category);
                if (state.IsEquipped(p)) state.Unequip(p.category);
                else state.Equip(p);
            }
            Refresh();
        }

        /// <summary>行のサブボタン：持っていないパーツを試しに付ける・やめる。</summary>
        void ToggleTrial(CustomPart p)
        {
            if (state.Owns(p)) return;
            if (state.IsEquipped(p))
            {
                EndTrial(p.category);
            }
            else
            {
                if (trialBefore.Count == 0) fuelBeforeTrial = state.fuel;
                if (!trialBefore.ContainsKey(p.category)) trialBefore[p.category] = state.Equipped(p.category);
                state.Equip(p);
            }
            Refresh();
        }

        IEnumerable<CustomPart> TrialParts()
        {
            foreach (PartCategory c in trialBefore.Keys)
            {
                CustomPart p = state.Equipped(c);
                if (p != null && !state.Owns(p)) yield return p;
            }
        }

        /// <summary>カテゴリの試着をやめ、前に付けていたパーツに戻す。</summary>
        void EndTrial(PartCategory c)
        {
            CustomPart before;
            if (!trialBefore.TryGetValue(c, out before)) return;
            trialBefore.Remove(c);
            if (before != null) state.Equip(before);
            else state.Unequip(c);
            if (trialBefore.Count == 0 && fuelBeforeTrial >= 0f)
            {
                state.fuel = Mathf.Max(state.fuel, Mathf.Min(fuelBeforeTrial, state.TankLiters));
                fuelBeforeTrial = -1f;
            }
        }

        void EndTrials()
        {
            foreach (PartCategory c in new List<PartCategory>(trialBefore.Keys)) EndTrial(c);
        }

        // =====================================================================
        // 場所と時間帯
        // =====================================================================
        /// <summary>場所を選ぶ（ボタンから。spots の番号）。</summary>
        public void SelectSpot(int index)
        {
            if (env == null || env.Count == 0) return;
            env.Select(index);
            AfterEnvChange();
        }

        /// <summary>時間帯を選ぶ（ボタンから。0：朝 1：昼 2：夕方 3：夜）。</summary>
        public void SelectTime(int mode)
        {
            if (env == null || env.Count == 0) return;
            env.SetTime((TimeOfDay.Mode)Mathf.Clamp(mode, 0, TimeOfDay.Names.Length - 1));
            AfterEnvChange();
        }

        void AfterEnvChange()
        {
            RefreshEnvButtons();
            RefreshStatusBar();
            if (uiHidden) Toast(env.Label);   // UI を隠しているときは、どこにしたかを知らせる
        }

        /// <summary>場所と時間帯のボタンに、今の選択の印を付ける（屋内では時間帯を押せない）。</summary>
        void RefreshEnvButtons()
        {
            if (env == null || env.Count == 0) return;
            if (spotButtons != null)
                for (int i = 0; i < spotButtons.Length; i++)
                {
                    if (spotButtons[i] == null) continue;
                    ShopSpot sp = i < env.spots.Length ? env.spots[i] : null;
                    spotButtons[i].gameObject.SetActive(sp != null);
                    if (sp == null) continue;
                    ShowroomUI.SetButton(spotButtons[i], sp.displayName, true);
                    UiButtonSkin.SetOn(spotButtons[i], i == env.Current);
                }
            bool indoor = env.CurrentSpot != null && env.CurrentSpot.indoor;
            fold.SetPlace(env.Label);
            if (timeButtons != null)
                for (int i = 0; i < timeButtons.Length && i < TimeOfDay.Names.Length; i++)
                    if (timeButtons[i] != null)
                    {
                        ShowroomUI.SetButton(timeButtons[i], TimeOfDay.Names[i], !indoor);
                        UiButtonSkin.SetOn(timeButtons[i], !indoor && i == (int)env.CurrentTime);
                    }
        }

        // =====================================================================
        // ビュー（向きのボタン・UI を隠す）
        // =====================================================================
        public void ViewSide() { if (view != null) view.SetView(GarageView.Side); }
        public void ViewFront() { if (view != null) view.SetView(GarageView.Front); }
        public void ViewRear() { if (view != null) view.SetView(GarageView.Rear); }
        public void ViewTop() { if (view != null) view.SetView(GarageView.Top); }
        public void ResetView() { if (view != null) view.ResetAngles(); }

        /// <summary>UI を隠してトラックを画面のまん中に見せる・戻す。</summary>
        public void ToggleUi()
        {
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
            else ShowroomUI.SelectFirst(shopPanel);
        }

        // =====================================================================
        // ボタンから呼ぶ（OnClick に登録してある）
        // =====================================================================
        public void BackToGarage() { Leave(GameScenes.Garage); }
        public void GoToTitle() { Leave(GameScenes.Title); }

        /// <summary>試着中のものを全部やめる。</summary>
        public void ClearTrials()
        {
            if (trialBefore.Count == 0) return;
            EndTrials();
            Refresh();
            Toast("試着をやめて、元のパーツに戻した");
        }

        void Leave(string scene)
        {
            if (leaving) return;
            leaving = true;
            // ロード画面のあいだも試着したままに見えないよう、出る前に戻しておく
            EndTrials();
            gm.GoTo(scene);
        }
    }
}
