// 町の走行（Drive_Town シーン）のカメラ・月明かり・月・画面（uGUI）を置く（エディタ専用）
// ・メニュー「デコトラ・レジェンド → 走行（町）の UI を作る」で Drive_Town.unity を開いて作り、保存する
// ・町（道・建物・車）とトラックは再生時に組み立てるので、ここでは置かない
// ・月の材質は Assets/DekotoraLegend/Materials/Drive に保存する
// ・すでにあるもの（DriveCanvas・Moonlight・Moon・材質）は作り直さない（手で直した内容を消さないため）
using System;
using DekotoraLegend;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Text = UnityEngine.UI.Text;
using Object = UnityEngine.Object;

public static class DriveSceneBuilder
{
    const string CanvasName = "DriveCanvas";
    const string MaterialFolder = "Assets/DekotoraLegend/Materials/Drive";
    static readonly Color NightSky = new Color(0.035f, 0.04f, 0.085f);

    [MenuItem("デコトラ・レジェンド/走行（町）の UI を作る")]
    public static void BuildFromMenu()
    {
        Scene scene;
        if (!UiFactory.OpenSceneForEdit(GameScenes.DriveTown, out scene)) return;
        if (Build(scene)) EditorSceneManager.SaveScene(scene);
    }

    /// <summary>シーンにカメラ・明かり・画面を置く。何か置いたら true。</summary>
    public static bool Build(Scene scene)
    {
        bool changed = false;
        DriveScene controller = UiFactory.FindOrCreateRoot<DriveScene>(scene, GameScenes.DriveTown);
        UiFactory.EnsureEventSystem(scene);
        bool hadCamera = Array.Exists(scene.GetRootGameObjects(), g => g.GetComponentInChildren<Camera>(true) != null);
        Camera cam = UiFactory.EnsureCamera(scene, NightSky);
        if (!hadCamera) { SetupCamera(cam); changed = true; }

        GameObject moonlight = UiFactory.FindRoot(scene, "Moonlight");
        if (moonlight == null)
        {
            moonlight = BuildMoonlight(scene);
            changed = true;
        }
        GameObject moon = UiFactory.FindRoot(scene, "Moon");
        if (moon == null) { moon = BuildMoon(scene); changed = true; }

        // 空・光・霧・画面の仕上げは、プレイヤーが選んだ時間帯の環境プリセット（エディタでは夜で見え方を合わせる）
        bool hadEnvironment = UiFactory.FindRoot(scene, "Environment") != null;
        SceneEnvironment environment = EnvironmentAssetGenerator.EnsureSceneEnvironment(scene, cam, moonlight.GetComponent<Light>(),
            EnvironmentCatalog.Night, moon, SceneEnvironment.Source.PlayerTime);
        if (!hadEnvironment) changed = true;

        SerializedObject so = new SerializedObject(controller);
        UiFactory.SetRef(so, "sceneCamera", cam);
        UiFactory.SetRef(so, "mainLight", moonlight.GetComponent<Light>());
        UiFactory.SetRef(so, "moon", moon);
        UiFactory.SetRef(so, "environment", environment);
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject canvasGo = UiFactory.FindRoot(scene, CanvasName);
        if (canvasGo != null)
        {
            Debug.Log("[DriveSceneBuilder] " + CanvasName + " はもうあります（作り直しません）。");
            Selection.activeGameObject = canvasGo;
        }
        else
        {
            BuildCanvas(scene, controller);
            changed = true;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        if (changed) Debug.Log("[DriveSceneBuilder] 走行（町）の画面などを " + scene.path + " に作りました。");
        return true;
    }

    // =====================================================================
    // 環境・カメラ・月
    // =====================================================================
    static void SetupCamera(Camera c)
    {
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = NightSky;
        c.nearClipPlane = 0.2f;
        c.farClipPlane = 1400f;
        c.fieldOfView = 60f;
        c.cullingMask = ~((1 << NaviMap.NaviLayer) | (1 << SignPainter.SignLayer));
        c.transform.position = new Vector3(0f, 8f, -14f);
        c.transform.rotation = Quaternion.Euler(18f, 0f, 0f);

        // URP ならポストプロセス（ブルーム等）を有効にする。URP が無くても動くようリフレクションで行う
        Type t = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
        if (t == null) return;
        Component data = c.GetComponent(t);
        if (data == null) data = c.gameObject.AddComponent(t);
        System.Reflection.PropertyInfo p = t.GetProperty("renderPostProcessing");
        if (p != null) p.SetValue(data, true, null);
    }

    static GameObject BuildMoonlight(Scene scene)
    {
        GameObject go = new GameObject("Moonlight");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        Light l = go.AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = new Color(0.6f, 0.7f, 1f);
        l.intensity = 0.35f;
        l.shadows = LightShadows.Soft;
        return go;
    }

    static GameObject BuildMoon(Scene scene)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Moon";
        Object.DestroyImmediate(go.GetComponent<Collider>());
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.position = new Vector3(-500f, 520f, 1900f);
        go.transform.localScale = Vector3.one * 46f;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.sharedMaterial = SaveMaterial("Moon", new Color(0.95f, 0.95f, 0.85f), 2.2f, mr.sharedMaterial);
        return go;
    }

    static Material SaveMaterial(string name, Color color, float emission, Material baseMat)
    {
        UiFactory.EnsureFolder(MaterialFolder);
        string path = MaterialFolder + "/" + name + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        Material m = new Material(baseMat);
        m.color = color;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.3f);
        if (m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // =====================================================================
    // 画面
    // =====================================================================
    static void BuildCanvas(Scene scene, DriveScene controller)
    {
        RectTransform canvas = UiFactory.MakeCanvas(scene, CanvasName);
        SerializedObject so = new SerializedObject(controller);

        // 走行中の表示はまとめて HUD に入れる（撮影モードで隠す）
        RectTransform hud = UiFactory.Child("HUD", canvas);
        UiFactory.Stretch(hud);
        CanvasGroup group = hud.gameObject.AddComponent<CanvasGroup>();
        UiFactory.SetRef(so, "hud", group);

        // ---- 疲労の暗幕 ----
        RectTransform fatigue = UiFactory.Child("FatigueOverlay", hud);
        UiFactory.Stretch(fatigue);
        UiFactory.SetRef(so, "fatigueOverlay", UiFactory.Fill(fatigue, new Color(0f, 0f, 0f, 0f)));

        // ---- 計器（左上）----
        RectTransform info = UiFactory.Panel("InfoPanel", hud);
        UiFactory.Anchor(info, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(470f, 420f));
        info.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().padding = new RectOffset(22, 22, 14, 14);
        UiFactory.SetRef(so, "timeText", HudLine("TimeText", info, "納期まで　<b>0:00</b>"));
        UiFactory.SetRef(so, "distanceText", HudLine("DistanceText", info, "配送先まで　0 m"));
        RectTransform speedRow = UiFactory.Child("SpeedRow", info);
        UiFactory.Height(speedRow, 58f);
        Text speed = UiFactory.Label("SpeedText", speedRow, "速度　<size=42><b>0</b></size> km/h", UiFactory.HeadSize, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
        UiFactory.Stretch(speed.rectTransform);
        Text blinker = UiFactory.Label("BlinkerText", speedRow, "<size=40>◀　▶</size>", UiFactory.HeadSize, FontStyle.Bold, new Color(0.16f, 0.23f, 0.18f), TextAnchor.MiddleRight);
        UiFactory.Stretch(blinker.rectTransform);
        UiFactory.SetRef(so, "speedText", speed);
        UiFactory.SetRef(so, "blinkerText", blinker);
        UiFactory.SetRef(so, "fuelText", HudLine("FuelText", info, "燃料　0.0L"));
        UiFactory.SetRef(so, "damageText", HudLine("DamageText", info, "車両損傷　0%"));
        UiFactory.SetRef(so, "cargoText", HudLine("CargoText", info, "荷物　100%"));
        UiFactory.SetRef(so, "fatigueText", HudLine("FatigueText", info, "疲労　0%"));

        // ---- ナビの地図（右上）と次の案内（上の中央）----
        UnityEngine.UI.RawImage map;
        GameObject naviFrame = Framed("NaviFrame", hud, new Vector2(1f, 1f), new Vector2(-28f, -28f), new Vector2(380f, 380f), null, out map);
        UiFactory.SetRef(so, "naviFrame", naviFrame);
        UiFactory.SetRef(so, "naviMap", map);

        RectTransform cue = UiFactory.Child("CuePanel", hud);
        UiFactory.Anchor(cue, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(720f, 92f));
        UiFactory.Fill(cue, UiFactory.PanelColor, true);
        Text arrow = UiFactory.Label("ArrowText", cue, "↑", 60, FontStyle.Bold, new Color(1f, 0.7f, 0.28f));
        UiFactory.Anchor(arrow.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(100f, 0f));
        Text cueText = UiFactory.Label("CueText", cue, "道なりに　1.0km", UiFactory.HeadSize, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
        UiFactory.AnchorOffsets(cueText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), new Vector2(120f, 0f), new Vector2(-10f, 0f));
        UiFactory.SetRef(so, "cuePanel", cue.gameObject);
        UiFactory.SetRef(so, "cueArrowText", arrow);
        UiFactory.SetRef(so, "cueText", cueText);

        // ---- サイドミラー（左下・右下）。映像は左右反転して鏡に見せる ----
        UnityEngine.UI.RawImage left, right;
        GameObject leftFrame = Framed("LeftMirror", hud, new Vector2(0f, 0f), new Vector2(28f, 110f), new Vector2(360f, 240f), "左ミラー", out left);
        GameObject rightFrame = Framed("RightMirror", hud, new Vector2(1f, 0f), new Vector2(-28f, 110f), new Vector2(360f, 240f), "右ミラー", out right);
        left.uvRect = new Rect(1f, 0f, -1f, 1f);
        right.uvRect = new Rect(1f, 0f, -1f, 1f);
        UiFactory.SetRef(so, "leftMirrorFrame", leftFrame);
        UiFactory.SetRef(so, "leftMirror", left);
        UiFactory.SetRef(so, "rightMirrorFrame", rightFrame);
        UiFactory.SetRef(so, "rightMirror", right);

        // ---- 給油所・休憩所・納品場所の案内（下の中央）----
        RectTransform banner = UiFactory.Child("Banner", hud);
        UiFactory.Anchor(banner, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 140f), new Vector2(860f, 60f));
        UiFactory.Fill(banner, UiFactory.PanelColor, true);
        Text bannerText = UiFactory.Label("BannerText", banner, "<color=#66ff99>納品場所。停車すると納品完了</color>", UiFactory.HeadSize, FontStyle.Bold, Color.white);
        UiFactory.Stretch(bannerText.rectTransform);
        UiFactory.SetRef(so, "banner", banner.gameObject);
        UiFactory.SetRef(so, "bannerText", bannerText);

        // ---- 操作説明 ----
        Text help = UiFactory.Label("HelpText", hud, "W/S：アクセル・ブレーキ　A/D：ハンドル", UiFactory.SmallSize, FontStyle.Normal, UiFactory.SmallColor, TextAnchor.LowerRight);
        UiFactory.Anchor(help.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 380f), new Vector2(740f, 170f));
        Text cabinHelp = UiFactory.Label("CabinHelpText", hud, "W/S：アクセル・ブレーキ　A/D：ハンドル", UiFactory.SmallSize, FontStyle.Normal, UiFactory.SmallColor, TextAnchor.UpperRight);
        UiFactory.Anchor(cabinHelp.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -28f), new Vector2(740f, 200f));
        Text cabinHint = UiFactory.Label("CabinHintText", hud, "C：視点　マウス：見回す　Q/E：左右を見る", UiFactory.SmallSize, FontStyle.Normal, UiFactory.SmallColor, TextAnchor.LowerRight);
        UiFactory.Anchor(cabinHint.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 4f), new Vector2(560f, 30f));
        cabinHelp.gameObject.SetActive(false);
        cabinHint.gameObject.SetActive(false);
        UiFactory.SetRef(so, "helpText", help);
        UiFactory.SetRef(so, "cabinHelpText", cabinHelp);
        UiFactory.SetRef(so, "cabinHintText", cabinHint);

        // ---- お知らせ ----
        RectTransform toast = UiFactory.Child("Toast", hud);
        UiFactory.Anchor(toast, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -280f), new Vector2(1040f, 64f));
        UiFactory.Fill(toast, UiFactory.PanelColor, true);
        Text toastText = UiFactory.Label("ToastText", toast, "出発！", UiFactory.HeadSize, FontStyle.Bold, Color.white);
        UiFactory.Stretch(toastText.rectTransform);
        UiFactory.SetRef(so, "toast", toast.gameObject);
        UiFactory.SetRef(so, "toastText", toastText);

        // ---- 一時停止 ----
        RectTransform pause = UiFactory.Child("PausePanel", canvas);
        UiFactory.Stretch(pause);
        UnityEngine.UI.Image dim = UiFactory.Fill(pause, new Color(0f, 0f, 0f, 0.5f));
        dim.raycastTarget = true;   // 後ろを押せないようにする
        RectTransform pauseBox = UiFactory.Panel("PauseBox", pause);
        UiFactory.Anchor(pauseBox, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600f, 400f));
        pauseBox.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().spacing = 14f;
        UiFactory.Para("HeaderText", pauseBox, "一時停止", UiFactory.TitleSize, Color.white, true);
        UnityEngine.UI.Button resume = UiFactory.Button("ResumeButton", pauseBox, "走行に戻る", 64f, 30);
        UnityEngine.UI.Button giveUp = UiFactory.Button("GiveUpButton", pauseBox, "配送を断念する（違約金）", 52f, 26);
        UnityEngine.UI.Button toTitle = UiFactory.Button("TitleButton", pauseBox, "タイトルへ（この便は失敗になる）", 52f, 26);
        UnityEventTools.AddPersistentListener(resume.onClick, controller.Resume);
        UnityEventTools.AddPersistentListener(giveUp.onClick, controller.GiveUp);
        UnityEventTools.AddPersistentListener(toTitle.onClick, controller.QuitToTitle);
        UiFactory.SetRef(so, "pausePanel", pause.gameObject);
        UiFactory.SetRef(so, "resumeButton", resume);

        // ---- 結果 ----
        RectTransform result = UiFactory.Child("ResultPanel", canvas);
        UiFactory.Stretch(result);
        UiFactory.Fill(result, new Color(0f, 0f, 0f, 0.35f)).raycastTarget = true;
        RectTransform box = UiFactory.Panel("ResultBox", result);
        UiFactory.Anchor(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1040f, 800f));
        Text rTitle = UiFactory.Para("TitleText", box, "納品完了", UiFactory.TitleSize, Color.white, true);
        Text rJob = UiFactory.Para("JobText", box, "案件名", UiFactory.SmallSize, UiFactory.SmallColor);
        UiFactory.Spacer(box, 8f).GetComponent<UnityEngine.UI.LayoutElement>().flexibleHeight = 0f;
        Text rLines = UiFactory.Para("LinesText", box, "所要時間　0:00 ／ 納期 0:00\n荷物の状態　100%\n\n報酬　+¥0", UiFactory.BodySize, Color.white);
        UiFactory.Spacer(box, 8f);
        Text rMoney = UiFactory.Para("MoneyText", box, "所持金　¥0　／　信頼　0　／　人気　0", UiFactory.BodySize, Color.white);
        UnityEngine.UI.Button back = UiFactory.Button("BackButton", box, "車庫へ戻る", 64f, 32);
        UnityEventTools.AddPersistentListener(back.onClick, controller.BackToGarage);
        UiFactory.SetRef(so, "resultPanel", result.gameObject);
        UiFactory.SetRef(so, "resultTitleText", rTitle);
        UiFactory.SetRef(so, "resultJobText", rJob);
        UiFactory.SetRef(so, "resultLinesText", rLines);
        UiFactory.SetRef(so, "resultMoneyText", rMoney);
        UiFactory.SetRef(so, "resultBackButton", back);

        so.ApplyModifiedPropertiesWithoutUndo();

        // エディタでは走行中の表示だけ見えるようにしておく（再生中は DriveScene が切り替える）
        pause.gameObject.SetActive(false);
        result.gameObject.SetActive(false);
        Selection.activeGameObject = canvas.gameObject;
    }

    /// <summary>計器の1行（太字・白）。</summary>
    static Text HudLine(string name, Transform parent, string text)
    {
        Text t = UiFactory.Para(name, parent, text, UiFactory.HeadSize, Color.white, true);
        UiFactory.Height(t, 40f);
        return t;
    }

    /// <summary>
    /// 黒い縁とメッキの縁の付いた映像の枠（ナビの地図・ミラー）。corner の隅に置く。
    /// label があれば左上に小さく名前を出す。
    /// </summary>
    static GameObject Framed(string name, Transform parent, Vector2 corner, Vector2 pos, Vector2 size, string label, out UnityEngine.UI.RawImage image)
    {
        RectTransform frame = UiFactory.Child(name, parent);
        UiFactory.Anchor(frame, corner, corner, corner, pos, size + new Vector2(18f, 18f));
        UiFactory.Fill(frame, new Color(0f, 0f, 0f, 0.85f));
        RectTransform chrome = UiFactory.Child("Chrome", frame);
        UiFactory.Stretch(chrome);
        chrome.offsetMin = new Vector2(5f, 5f);
        chrome.offsetMax = new Vector2(-5f, -5f);
        UiFactory.Fill(chrome, new Color(0.78f, 0.8f, 0.84f, 1f));
        RectTransform view = UiFactory.Child("View", frame);
        UiFactory.Stretch(view);
        view.offsetMin = new Vector2(9f, 9f);
        view.offsetMax = new Vector2(-9f, -9f);
        image = view.gameObject.AddComponent<UnityEngine.UI.RawImage>();
        image.color = Color.white;
        image.raycastTarget = false;
        if (!string.IsNullOrEmpty(label))
        {
            RectTransform tag = UiFactory.Child("Label", frame);
            UiFactory.Anchor(tag, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(13f, -13f), new Vector2(118f, 28f));
            UiFactory.Fill(tag, new Color(0f, 0f, 0f, 0.55f));
            Text t = UiFactory.Label("Text", tag, label, UiFactory.SmallSize, FontStyle.Normal, Color.white);
            UiFactory.Stretch(t.rectTransform);
        }
        return frame.gameObject;
    }
}
