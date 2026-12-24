using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace DekotoraLegend
{
    /// <summary>
    /// 本番のゲームの進行役（シーンをまたいで1つだけ残る）。
    /// プレイヤーの状態・見た目・受けた仕事・前の配送の結果を持ち、フェードしながらシーンを切り替える。
    /// どのシーンから再生しても動くよう、最初に Instance を呼んだときに自動で作られる。
    ///
    /// 流れ：Title → Garage（案件選択・車両準備・積み込み）→ Drive_Town（走行・納品）→ Garage …
    /// 動作確認用の SampleScene では、これとは別の全部入りの GameManager が動く。
    /// </summary>
    public class MainGameManager : MonoBehaviour
    {
        static MainGameManager instance;

        public static MainGameManager Instance
        {
            get
            {
                if (instance == null)
                {
                    GameObject go = new GameObject("MainGameManager");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<MainGameManager>();
                    // タイトルを通らずにシーンから再生したとき（エディタでの確認）も、セーブがあれば続きから
                    if (!instance.LoadGame()) instance.NewGame();
                }
                return instance;
            }
        }

        // ---- このプレイの状態（自動セーブ。SaveGame）----
        public PlayerState State { get; private set; }
        public TruckLook Look { get; private set; }

        // ---- いま受けている仕事（Garage で決めて Drive で使う）----
        public JobDef Job { get; private set; }
        public LoadBalance Balance { get; private set; }
        public bool Strapped { get; private set; }

        /// <summary>前の配送の結果（Drive で作り、Garage で見せる）。</summary>
        public JobSettlement LastResult { get; set; }

        public bool Loading { get; private set; }

        /// <summary>車庫の一覧から選んだ、見に行くリプレイ（走行のシーンがこれを見て、走らずに再生する）。</summary>
        public ReplayData PendingReplay { get; set; }

        /// <summary>保存したリプレイを見に行く（走行のシーンを同じ依頼で組み立てて再生し、終えたら車庫へ戻る）。</summary>
        public void WatchReplay(ReplayData data)
        {
            if (data == null || Loading) return;
            PendingReplay = data;
            GoTo(GameScenes.DriveTown);
        }

        /// <summary>ノベルを流しているあいだ true（このあいだ、シーンの側は操作を受けない）。</summary>
        public bool NovelPlaying { get; private set; }

        NovelScreen novelScreen;       // ノベルの画面（プレハブが無ければノベルは飛ばす）
        bool novelScreenTried;
        LoadingScreen loadingScreen;   // シーンを切り替えるあいだに出す画面（プレハブが無ければ黒いフェード）
        bool loadingScreenTried;
        float fade;          // 0：見える 1：真っ暗（ロード画面が無いときだけ使う）
        Texture2D black;

        /// <summary>はじめから遊ぶ（メモリの中だけ。セーブを消すのは StartNewGame）。</summary>
        public void NewGame()
        {
            State = new PlayerState();
            Look = new TruckLook();
            SyncGarageParts();
            Job = null;
            LastResult = null;
            State.day = 0;
            State.weather = State.AreaWeather(AreaCatalog.HomeId);
        }

        /// <summary>タイトルの「はじめる」：セーブと自作の絵柄を消して、はじめから。</summary>
        public void StartNewGame()
        {
            SaveGame.Delete();
            NewGame();
        }

        /// <summary>セーブから続きを読む。セーブが無い・読めないときは false（状態は変えない）。</summary>
        public bool LoadGame()
        {
            SaveData d = SaveGame.Read();
            if (d == null) return false;
            State = PlayerState.FromSave(d);
            Look = TruckLook.FromJson(d.lookJson);
            SyncGarageParts();
            Job = null;
            LastResult = null;
            PendingReplay = null;
            State.weather = State.AreaWeather(AreaCatalog.HomeId);
            Debug.Log("[MainGameManager] セーブを読みました（" + d.savedAt + "、" + (State.day + 1) + "日目、所持金 ¥" + State.money.ToString("N0") + "）");
            return true;
        }

        /// <summary>今の状態を自動セーブに書く。</summary>
        public void SaveNow()
        {
            if (State == null) return;
            SaveData d = State.ToSave();
            d.lookJson = Look != null ? JsonUtility.ToJson(Look) : "";
            SaveGame.Write(d);
        }

        /// <summary>車庫か店にいるか（ここにいるあいだの状態は、そのまま続きにできる）。</summary>
        static bool InSavableScene
        {
            get
            {
                string s = SceneManager.GetActiveScene().name;
                return s == GameScenes.Garage || s == GameScenes.Shop;
            }
        }

        void OnApplicationQuit()
        {
            if (InSavableScene) SaveNow();
        }

        /// <summary>
        /// 次の夜へ（車庫に戻るたび）。1日進み、エリアごとの天気が週間の天気（AreaData.week）で切り替わる。
        /// 車庫ではいつものエリアの天気にする（雨・雪の夜は報酬が上がるが、路面が滑り、荷崩れしやすい。雨上がり・霧は見え方だけ）。
        /// </summary>
        public void NextNight()
        {
            State.day++;
            State.weather = State.AreaWeather(AreaCatalog.HomeId);
        }

        /// <summary>仕事を受けて、積み込みの決め方を記録する。</summary>
        public void AcceptJob(JobDef job, LoadBalance balance, bool strapped)
        {
            Job = job;
            if (job != null) State.weather = job.weather;   // 走る所（依頼のエリア）の今夜の天気
            Balance = balance;
            Strapped = strapped;
        }

        public void ClearJob() { Job = null; }

        /// <summary>ガレージの見た目を保存し、ガレージで選んだパーツを装備に入れ直す。</summary>
        public void SaveLook(TruckLook look)
        {
            Look = look.Clone();
            Look.Save();
            SyncGarageParts();
            SaveNow();
        }

        /// <summary>ガレージの見た目で選んでいるパーツを装備に入れる（持っていないものは外す）。</summary>
        public void SyncGarageParts()
        {
            foreach (PartCategory c in PartCategories.All)
            {
                if (!PartCategories.InGarage(c)) continue;
                CustomPart p = PartCatalog.Get(Look.PartIn(c));
                if (p != null && !State.Owns(p)) { Look.SetPart(c, null); p = null; }
                if (p != null) State.Equip(p); else State.Unequip(c);
            }
            State.lookPopularity = Look.Coolness();
        }

        // =====================================================================
        // シーンの切り替え
        // =====================================================================
        public void GoTo(string sceneName)
        {
            if (Loading) return;
            if (InSavableScene) SaveNow();   // 車庫・店で買った・直した・付け替えた分を、出る前に保存する
            StartCoroutine(LoadRoutine(sceneName));
        }

        /// <summary>ロード画面（初めて使うときにプレハブから作り、シーンをまたいで使い回す）。</summary>
        LoadingScreen GetLoadingScreen()
        {
            if (loadingScreen != null || loadingScreenTried) return loadingScreen;
            loadingScreenTried = true;
            LoadingScreen prefab = Resources.Load<LoadingScreen>(LoadingScreen.ResourcePath);
            if (prefab == null)
            {
                Debug.LogWarning("[MainGameManager] ロード画面のプレハブ（Resources/" + LoadingScreen.ResourcePath + "）がありません。"
                    + "「シーンツール → 共通の画面 → ロード画面を作る」で作れます。今は黒いフェードで切り替えます。");
                return null;
            }
            loadingScreen = Instantiate(prefab, transform);
            loadingScreen.gameObject.SetActive(false);
            return loadingScreen;
        }

        IEnumerator LoadRoutine(string sceneName)
        {
            Loading = true;
            LoadingScreen screen = GetLoadingScreen();
            if (screen != null)
            {
                // 走りに出るときは、行き先と荷物・納期・報酬を見せる
                JobDef job = sceneName == GameScenes.DriveTown ? Job : null;
                string heading = job != null ? Destinations.Name(job) + "へ" : GameScenes.Heading(sceneName);
                string detail = job != null ? job.cargoName + " " + (job.cargoKg / 1000f).ToString("F1") + "t　納期 " + FlowUI.Time(job.timeLimitSec)
                    + "　報酬 " + FlowUI.Yen(job.reward) : "";
                yield return screen.Show(heading, detail);
            }
            else yield return Fade(1f, 0.35f);
            float shownAt = Time.unscaledTime;

            // 前のシーンで作った材質の使い回しを捨てる（シーンと一緒に消えているため）
            Prim.ClearCache();
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            if (op == null)
            {
                Debug.LogError("[MainGameManager] シーン「" + sceneName + "」を開けません。Build Settings に登録してください"
                    + "（シーンツール → 全体 → 本番のシーンを作る）。");
                if (screen != null) yield return screen.Hide(); else yield return Fade(0f, 0.2f);
                Loading = false;
                yield break;
            }

            // 読み込みが終わっても、すぐには切り替えない（進み具合を見せ、ロード画面が一瞬で消えないようにする）
            op.allowSceneActivation = false;
            while (op.progress < 0.9f)
            {
                if (screen != null) screen.SetProgress(op.progress / 0.9f * 0.9f);
                yield return null;
            }
            if (screen != null)
            {
                screen.SetProgress(0.9f);
                while (Time.unscaledTime - shownAt < screen.MinShowSeconds) yield return null;
            }
            // ここから新しいシーンの組み立て（町やトラックを作る Awake）が走る
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
            yield return null;   // 新しいシーンの Start が終わるのを1フレーム待つ
            if (InSavableScene) SaveNow();   // 車庫に戻った（次の夜になった）所で保存する
            if (screen != null)
            {
                screen.SetProgress(1f);
                yield return screen.Hide();
            }
            else yield return Fade(0f, 0.45f);
            Loading = false;
        }

        // =====================================================================
        // ノベル
        // =====================================================================
        /// <summary>ノベルの画面（初めて使うときにプレハブから作り、シーンをまたいで使い回す）。</summary>
        public NovelScreen GetNovelScreen()
        {
            if (novelScreen != null || novelScreenTried) return novelScreen;
            novelScreenTried = true;
            NovelScreen prefab = Resources.Load<NovelScreen>(NovelScreen.ResourcePath);
            if (prefab == null)
            {
                Debug.LogWarning("[MainGameManager] ノベルの画面のプレハブ（Resources/" + NovelScreen.ResourcePath + "）がありません。"
                    + "「シーンツール → 共通の画面 → ノベル画面を作る」で作れます。今はノベルを飛ばします。");
                return null;
            }
            novelScreen = Instantiate(prefab, transform);
            novelScreen.gameObject.SetActive(false);
            return novelScreen;
        }

        /// <summary>
        /// きっかけを順に見て、条件に合うノベルのイベントを流す（1つのきっかけで1つまで）。
        /// 流すものが無ければ、すぐ onDone を呼ぶ。
        /// pauseWorld：走行中など、流しているあいだゲームの時間と音を止める。
        /// エンディング（終わったらタイトルへ）のイベントを流したときは onDone を呼ばずにタイトルへ移る。
        /// </summary>
        public void PlayNovels(IList<NovelTiming> timings, NovelContext ctx, Action onDone, bool pauseWorld = false)
        {
            bool any = false;
            foreach (NovelTiming t in timings)
                if (NovelDirector.Pick(t, State, ctx) != null) { any = true; break; }
            if (!any || NovelPlaying || GetNovelScreen() == null)
            {
                if (onDone != null) onDone();
                return;
            }
            StartCoroutine(NovelRoutine(timings, ctx, onDone, pauseWorld));
        }

        public void PlayNovel(NovelTiming timing, NovelContext ctx, Action onDone, bool pauseWorld = false)
        {
            PlayNovels(new[] { timing }, ctx, onDone, pauseWorld);
        }

        /// <summary>台本を1本そのまま流す（オープニングのシーンなど、イベントを通さないとき）。</summary>
        public void PlayScript(NovelScript script, Action onDone, bool pauseWorld = false)
        {
            if (script == null || NovelPlaying || GetNovelScreen() == null)
            {
                if (onDone != null) onDone();
                return;
            }
            StartCoroutine(NovelRoutine(null, null, onDone, pauseWorld, script));
        }

        /// <summary>流しているノベルを最後まで飛ばす（今の台本の残りを読まずに終える）。</summary>
        public void SkipNovel()
        {
            if (NovelPlaying && novelScreen != null) novelScreen.Abort();
        }

        IEnumerator NovelRoutine(IList<NovelTiming> timings, NovelContext ctx, Action onDone, bool pauseWorld, NovelScript single = null)
        {
            NovelPlaying = true;
            bool menuBefore = GameInput.MenuMode;
            GameInput.MenuMode = true;
            // 後ろの画面のボタンが、Enter や A で押されないようにする
            GameObject selectedBefore = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            float timeScaleBefore = Time.timeScale;
            if (pauseWorld)
            {
                Time.timeScale = 0f;
                AudioListener.pause = true;
            }

            while (Loading) yield return null;   // ロード画面が消えてから始める

            NovelScreen screen = GetNovelScreen();
            bool opened = false, toTitle = false;
            if (single != null)
            {
                yield return screen.Open();
                opened = true;
                yield return screen.Play(single);
            }
            if (timings != null) foreach (NovelTiming t in timings)
            {
                NovelEvent ev = NovelDirector.Pick(t, State, ctx);
                if (ev == null) continue;
                if (!opened) { yield return screen.Open(); opened = true; }
                State.story.MarkSeen(ev.Id);
                yield return screen.Play(ev.script);
                State.story.Set(ev.setFlag);
                if (ev.after == NovelAfter.GoToTitle) { toTitle = true; break; }
            }
            if (opened && !toTitle) yield return screen.Close();

            if (pauseWorld)
            {
                Time.timeScale = timeScaleBefore;
                AudioListener.pause = false;
            }
            GameInput.MenuMode = menuBefore;
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null && selectedBefore != null)
                EventSystem.current.SetSelectedGameObject(selectedBefore);
            NovelPlaying = false;

            if (toTitle)
            {
                ClearJob();
                GoTo(GameScenes.Title);
                // ロード画面（ノベルの画面より手前）が出きってから、ノベルの画面を片付ける
                float until = Time.unscaledTime + 1f;
                while (Loading && Time.unscaledTime < until) yield return null;
                if (screen != null) screen.gameObject.SetActive(false);
            }
            else if (onDone != null) onDone();
        }

        IEnumerator Fade(float to, float seconds)
        {
            float from = fade;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                fade = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            fade = to;
        }

        void OnGUI()
        {
            if (fade <= 0.001f) return;
            if (black == null)
            {
                black = new Texture2D(1, 1);
                black.SetPixel(0, 0, Color.black);
                black.Apply();
            }
            GUI.depth = -1000;
            Color c = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), black);
            GUI.color = c;
        }
    }
}
