using UnityEngine;

namespace DekotoraLegend
{
    /// <summary>
    /// オープニング（Opening シーン）の進行役。タイトルで「はじめる」を押すと、このシーンを通って車庫へ行く。
    /// 3D の舞台（OpeningStage：深夜の高速をデコトラが追い越していく）を作り、シーンに付けた台本（NovelScript）を流す。
    /// 台本の各行の「演出」で舞台のカメラが切り替わる。読み終えたら車庫へ移る。
    /// 台本が付いていなければ Resources/Novel/Scripts/op（Data/Novel/op.csv から作る台本）を流す。
    /// Esc（パッドは B）でオープニングを飛ばせる。
    /// シーンはメニュー「デコトラ・レジェンド → 本番のシーンを作る」で作れる（無ければエディタを開いたときに自動で作る）。
    /// </summary>
    public class OpeningScene : MonoBehaviour
    {
        public const string DefaultScriptPath = "Novel/Scripts/op";

        [Tooltip("オープニングの台本。空なら Resources/" + DefaultScriptPath + " を流す")]
        [SerializeField] NovelScript script;

        [Tooltip("文を出しているあいだ、後ろの 3D の場面にかける暗さ（0 で暗くしない）。ノベルの画面の標準は 0.35")]
        [SerializeField, Range(0f, 1f)] float textDim = 0.08f;

        MainGameManager gm;
        OpeningStage stage;
        bool leaving;

        void Awake()
        {
            GameInput.MenuMode = true;
        }

        void Start()
        {
            gm = MainGameManager.Instance;
            Camera cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
            stage = FindAnyObjectByType<OpeningStage>();
            if (stage == null) stage = new GameObject("OpeningStage").AddComponent<OpeningStage>();
            stage.Begin(cam);
            NovelScreen.LineStarted += OnLine;
            NovelScreen screen = gm.GetNovelScreen();
            if (screen != null) screen.DimOverride = textDim;
            if (script == null) script = Resources.Load<NovelScript>(DefaultScriptPath);
            if (script == null || script.lines.Count == 0)
            {
                Debug.LogWarning("[OpeningScene] オープニングの台本がありません（Resources/" + DefaultScriptPath + "）。"
                    + "メニュー「デコトラ・レジェンド → ノベル → CSV から台本を読み込む」で作れます。今は車庫へ進みます。");
                Leave();
                return;
            }
            gm.PlayScript(script, Leave);
        }

        void Update()
        {
            if (leaving || gm == null || !gm.NovelPlaying) return;
            if (GameInput.PausePressed || GameInput.MenuBackPressed) gm.SkipNovel();
        }

        void OnLine(NovelLine line)
        {
            if (stage != null && line != null) stage.OnLine(line);
        }

        void OnDestroy()
        {
            NovelScreen.LineStarted -= OnLine;
            // ノベルの画面はシーンをまたいで使うので、暗さを元に戻す
            if (gm != null)
            {
                NovelScreen screen = gm.GetNovelScreen();
                if (screen != null) screen.DimOverride = -1f;
            }
        }

        void Leave()
        {
            if (leaving) return;
            leaving = true;
            gm.GoTo(GameScenes.Garage);
        }
    }
}
