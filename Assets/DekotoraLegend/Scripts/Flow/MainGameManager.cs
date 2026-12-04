using System.Collections;
using UnityEngine;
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
                    instance.NewGame();
                }
                return instance;
            }
        }

        // ---- このプレイの状態（セーブはまだない）----
        public PlayerState State { get; private set; }
        public TruckLook Look { get; private set; }

        // ---- いま受けている仕事（Garage で決めて Drive で使う）----
        public JobDef Job { get; private set; }
        public LoadBalance Balance { get; private set; }
        public bool Strapped { get; private set; }

        /// <summary>前の配送の結果（Drive で作り、Garage で見せる）。</summary>
        public JobSettlement LastResult { get; set; }

        public bool Loading { get; private set; }

        LoadingScreen loadingScreen;   // シーンを切り替えるあいだに出す画面（プレハブが無ければ黒いフェード）
        bool loadingScreenTried;
        float fade;          // 0：見える 1：真っ暗（ロード画面が無いときだけ使う）
        Texture2D black;

        /// <summary>はじめから遊ぶ。</summary>
        public void NewGame()
        {
            State = new PlayerState();
            Look = TruckLook.Load();
            SyncGarageParts();
            Job = null;
            LastResult = null;
            RollWeather();
        }

        /// <summary>今夜の天気を決める（雨・雪の夜は報酬が上がるが、路面が滑り、荷崩れしやすい。雨上がり・霧は見え方だけ）。</summary>
        public void RollWeather()
        {
            State.weather = Weather.Roll();
        }

        /// <summary>仕事を受けて、積み込みの決め方を記録する。</summary>
        public void AcceptJob(JobDef job, LoadBalance balance, bool strapped)
        {
            Job = job;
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
                    + "メニュー「デコトラ・レジェンド → ロード画面を作る」で作れます。今は黒いフェードで切り替えます。");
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
            if (screen != null) yield return screen.Show(GameScenes.Heading(sceneName));
            else yield return Fade(1f, 0.35f);
            float shownAt = Time.unscaledTime;

            // 前のシーンで作った材質の使い回しを捨てる（シーンと一緒に消えているため）
            Prim.ClearCache();
            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
            if (op == null)
            {
                Debug.LogError("[MainGameManager] シーン「" + sceneName + "」を開けません。Build Settings に登録してください"
                    + "（メニュー：デコトラ・レジェンド → 本番のシーンを作る）。");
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
            if (screen != null)
            {
                screen.SetProgress(1f);
                yield return screen.Hide();
            }
            else yield return Fade(0f, 0.45f);
            Loading = false;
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
