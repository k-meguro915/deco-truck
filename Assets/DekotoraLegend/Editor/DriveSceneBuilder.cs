// 町の走行（Drive_Town シーン）のカメラ・月明かり・月・画面（uGUI）を置く（エディタ専用）
// ・「シーンツール → 走行（町） → UI を作る」で Drive_Town.unity を開いて作り、保存する
// ・町（道・建物・車）とトラックは再生時に組み立てるので、ここでは置かない
// ・月の材質は Assets/DekotoraLegend/Materials/Drive に保存する
// ・すでにあるもの（DriveCanvas・Moonlight・Moon・材質）は作り直さない（手で直した内容を消さないため）
// ・ただし計器盤（Meters）が無いか古い並びの画面には、計器盤だけ作り直す（文字の速度・燃料・ウインカー・納期・距離の行は隠す。消さない）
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
    const float InfoHeight = 170f;     // 左上の文字の計器（損傷・荷物・疲労の3行。納期・距離は計器盤の表示画面）
    const float BannerY = 280f;        // 給油所などの案内（下の中央、計器盤の上）
    const float MeterScale = 0.8f;     // 計器盤の縮尺（画面では 784×240。真ん中の帯は高さ 156）
    const float DigitacoScale = 0.8f;  // デジタコの縮尺（画面では 384×200）
    static readonly Vector2 MirrorView = new Vector2(200f, 360f);   // サイドミラーの映像（実際のトラックと同じ縦長。SideMirrors の映像も 5:9）
    const float MirrorY = 24f;         // サイドミラーの枠の下の端（画面の下から）
    const float HelpY = 414f;          // 右下の操作説明の下の端（右ミラーの上）
    static readonly Vector2 MetersSize = new Vector2(980f, 300f);   // 計器盤の大きさ（縮尺 1 のとき）。変えたら、メニューで古い計器盤が作り直される
    static readonly Color NightSky = new Color(0.035f, 0.04f, 0.085f);

    [DekoTool(DekoToolKind.Scene, "走行（町）", "UI を作る", 50, "Drive_Town を開いてメーター・ナビ・リプレイなどの UI を作り、保存する", Scene = "Drive_Town")]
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
            bool added = EnsureMeters(canvasGo, controller);
            added |= EnsureDigitaco(canvasGo, controller);
            added |= EnsureDigitacoFresh(controller);
            added |= EnsureCassetteLine(controller);
            added |= EnsureResultSheet(controller);
            added |= EnsureAttentionPanel(controller);
            added |= EnsureNaviBar(canvasGo, controller);
            added |= EnsureMirrorShape(canvasGo);
            added |= EnsureReplay(canvasGo, controller);
            added |= EnsureResultButtons(controller);
            added |= EnsureCabinHud(canvasGo, controller);
            added |= EnsureSettings(canvasGo);
            if (added) changed = true;
            else Debug.Log("[DriveSceneBuilder] " + CanvasName + " はもうあります（作り直しません）。");
            Selection.activeGameObject = canvasGo;
        }
        else
        {
            BuildCanvas(scene, controller);
            EnsureReplay(UiFactory.FindRoot(scene, CanvasName), controller);
            EnsureResultButtons(controller);
            EnsureCabinHud(UiFactory.FindRoot(scene, CanvasName), controller);
            EnsureSettings(UiFactory.FindRoot(scene, CanvasName));
            changed = true;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        if (changed) Debug.Log("[DriveSceneBuilder] 走行（町）の画面などを " + scene.path + " に作りました。");
        return true;
    }

    // =====================================================================
    // 環境・カメラ・月
    // =====================================================================
    /// <summary>夜の屋外のカメラの設定（オープニングのシーンでも使う）。</summary>
    internal static void SetupCamera(Camera c)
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

    internal static GameObject BuildMoonlight(Scene scene)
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

    internal static GameObject BuildMoon(Scene scene)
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

        // ---- デジタコ（左上：荷物・損傷・疲労・急な操作の警告）----
        // 速度・燃料・ウインカー・納期・配送先までの距離は、下の中央の計器盤（BuildMeters）
        UiFactory.SetRef(so, "digitaco", BuildDigitaco(hud));

        // ---- ナビの地図（右上）と次の案内（上の中央）----
        UnityEngine.UI.RawImage map;
        GameObject naviFrame = Framed("NaviFrame", hud, new Vector2(1f, 1f), new Vector2(-28f, -28f), new Vector2(380f, 380f), null, out map);
        UiFactory.SetRef(so, "naviFrame", naviFrame);
        UiFactory.SetRef(so, "naviMap", map);
        UiFactory.SetRef(so, "naviArrival", AddNaviBar(naviFrame));   // 地図の下に配送先までの距離・納期までの残り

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
        GameObject leftFrame = Framed("LeftMirror", hud, new Vector2(0f, 0f), new Vector2(28f, MirrorY), MirrorView, "左ミラー", out left);
        GameObject rightFrame = Framed("RightMirror", hud, new Vector2(1f, 0f), new Vector2(-28f, MirrorY), MirrorView, "右ミラー", out right);
        left.uvRect = new Rect(1f, 0f, -1f, 1f);
        right.uvRect = new Rect(1f, 0f, -1f, 1f);
        UiFactory.SetRef(so, "leftMirrorFrame", leftFrame);
        UiFactory.SetRef(so, "leftMirror", left);
        UiFactory.SetRef(so, "rightMirrorFrame", rightFrame);
        UiFactory.SetRef(so, "rightMirror", right);

        // ---- 計器盤（下の中央）----
        UiFactory.SetRef(so, "meters", BuildMeters(hud));

        // ---- 給油所・休憩所・納品場所の案内（下の中央、計器盤の上）----
        RectTransform banner = UiFactory.Child("Banner", hud);
        UiFactory.Anchor(banner, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, BannerY), new Vector2(860f, 60f));
        UiFactory.Fill(banner, UiFactory.PanelColor, true);
        Text bannerText = UiFactory.Label("BannerText", banner, "<color=#66ff99>納品場所。停車すると納品完了</color>", UiFactory.HeadSize, FontStyle.Bold, Color.white);
        UiFactory.Stretch(bannerText.rectTransform);
        UiFactory.SetRef(so, "banner", banner.gameObject);
        UiFactory.SetRef(so, "bannerText", bannerText);

        // ---- 操作説明 ----
        Text help = UiFactory.Label("HelpText", hud, "W/S：アクセル・ブレーキ　A/D：ハンドル", UiFactory.SmallSize, FontStyle.Normal, UiFactory.SmallColor, TextAnchor.LowerRight);
        UiFactory.Anchor(help.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, HelpY), new Vector2(740f, 170f));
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
        UiFactory.SetRef(so, "resultPanel", result.gameObject);
        BuildResultSheet(so, result, controller);

        so.ApplyModifiedPropertiesWithoutUndo();

        // エディタでは走行中の表示だけ見えるようにしておく（再生中は DriveScene が切り替える）
        pause.gameObject.SetActive(false);
        result.gameObject.SetActive(false);
        Selection.activeGameObject = canvas.gameObject;
    }

    // =====================================================================
    // 計器盤（メーターフード：タコメーター・速度計・小さい計器・警告灯・表示画面）
    // =====================================================================

    /// <summary>
    /// 計器盤が無いか、古い置き方・並びの画面に、今の計器盤を作る（大きさ MetersSize が違えば古いとみなす）。
    /// 文字の速度・燃料・ウインカー・納期・距離の行は隠し（消さない）、左上の文字の計器を縮め、案内（Banner）を計器盤の上に置く。作ったら true。
    /// </summary>
    static bool EnsureMeters(GameObject canvasGo, DriveScene controller)
    {
        SerializedObject so = new SerializedObject(controller);
        SerializedProperty refProp = so.FindProperty("meters");
        DriveMeters current = refProp != null ? refProp.objectReferenceValue as DriveMeters : null;
        if (current != null)
        {
            SerializedProperty engine = new SerializedObject(current).FindProperty("engineLamp");
            bool hasEngine = engine != null && engine.objectReferenceValue != null;
            if (((RectTransform)current.transform).sizeDelta == MetersSize && hasEngine) return false;   // 今の並び
            Object.DestroyImmediate(current.gameObject);   // 古い並びは作り直す
        }
        Transform hud = canvasGo.transform.Find("HUD");
        if (hud == null)
        {
            Debug.LogWarning("[DriveSceneBuilder] " + CanvasName + " に HUD が無いので、計器盤を足せませんでした。");
            return false;
        }
        Transform old = hud.Find("Meters");
        if (old != null) Object.DestroyImmediate(old.gameObject);   // 参照の切れた作りかけ

        UiFactory.SetRef(so, "meters", BuildMeters(hud));
        so.ApplyModifiedPropertiesWithoutUndo();

        Transform info = hud.Find("InfoPanel");
        if (info != null)
        {
            foreach (string n in new[] { "SpeedRow", "FuelText", "TimeText", "DistanceText" })
            {
                Transform t = info.Find(n);
                if (t != null) t.gameObject.SetActive(false);
            }
            RectTransform rt = (RectTransform)info;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, InfoHeight);
        }
        Transform banner = hud.Find("Banner");
        if (banner != null)
        {
            RectTransform rt = (RectTransform)banner;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, BannerY);
        }
        Debug.Log("[DriveSceneBuilder] 計器盤（タコメーター・速度計・燃料・水温・エアー圧・警告灯・表示画面）を下の中央に作りました。"
            + "文字の速度・燃料・納期・距離の行は隠してあります。");
        return true;
    }

    /// <summary>
    /// 計器盤（下の中央）。国産の大型トラックによくある並びのメーターフード：
    ///   左に大きいタコメーター、右に大きい速度計、間の上にウインカーと警告灯、その下に小さい計器（燃料・水温・エアー圧）。
    ///   フードは真ん中の帯を低くし、大きい計器のところだけ丸い山にして、トラックの後ろの路面を見せる（MeterHood）。
    ///   配送先までの距離・納期までの残りは、ナビの下の帯（AddNaviBar）。
    /// 中は縮尺 1 の大きさで組み、計器盤ごと MeterScale 倍にする（大きさは Meters の Scale で変えられる）。
    /// 追従視点のカメラ（ChaseCamera）は、トラックが計器盤より上に映るように構えてある。
    /// </summary>
    internal static DriveMeters BuildMeters(Transform hud)
    {
        RectTransform root = UiFactory.Child("Meters", hud);
        UiFactory.Anchor(root, BottomCenter, BottomCenter, BottomCenter, new Vector2(0f, 6f), MetersSize);
        root.localScale = new Vector3(MeterScale, MeterScale, 1f);
        DriveMeters meters = root.gameObject.AddComponent<DriveMeters>();
        Color numeral = new Color(0.95f, 0.95f, 0.92f);

        // ---- メーターフード（真ん中の帯と、大きい計器を囲む丸い山。メッキの縁と暗い盤）----
        MeterHood hood = root.gameObject.AddComponent<MeterHood>();
        hood.raycastTarget = false;
        hood.midHeight = 195f;
        hood.leftCenter = new Vector2(175f, 150f);
        hood.rightCenter = new Vector2(805f, 150f);
        hood.radius = 150f;

        // ---- タコメーター（左。0〜35 ×100 回転、500 ごとに数字、100 ごとに目盛り、2800 から赤）----
        GaugeDial tachDial = Dial(root, "TachGauge", new Vector2(175f, 150f), 280f, -135f, 270f);
        tachDial.majorCount = 8;
        tachDial.minorPerMajor = 4;
        tachDial.minorLength = 0.06f;
        tachDial.zoneFrom = 2800f / DriveMeters.TachMax;
        tachDial.zoneTo = 1f;
        for (int i = 0; i <= 7; i++)
            DialLabel(tachDial, "Num" + (i * 5), (i * 5).ToString(), tachDial.AngleAt(i / 7f), 0.66f, 22, numeral);
        Text tachUnit = UiFactory.Label("Unit", tachDial.transform, "×100 r/min", 15, FontStyle.Normal, UiFactory.SmallColor);
        UiFactory.Anchor(tachUnit.rectTransform, Center, Center, Center, new Vector2(0f, -72f), new Vector2(140f, 22f));
        AnalogGauge tach = Needle(tachDial, 0f, DriveMeters.TachMax, 0.84f, 7f, 15f, 12f);

        // ---- 速度計（右。0〜160km/h、20 ごとに数字、10 ごとに目盛り、100 から赤。下に数字でも）----
        GaugeDial speedDial = Dial(root, "SpeedGauge", new Vector2(805f, 150f), 280f, -135f, 270f);
        speedDial.majorCount = 9;
        speedDial.minorPerMajor = 1;
        speedDial.zoneFrom = 100f / DriveMeters.SpeedMax;
        speedDial.zoneTo = 1f;
        for (int i = 0; i <= 8; i++)
            DialLabel(speedDial, "Num" + (i * 20), (i * 20).ToString(), speedDial.AngleAt(i / 8f), 0.66f, 22, numeral);
        Text digits = UiFactory.Label("SpeedDigits", speedDial.transform, "0", 36, FontStyle.Bold, Color.white);
        UiFactory.Anchor(digits.rectTransform, Center, Center, Center, new Vector2(0f, -58f), new Vector2(120f, 42f));
        Text unit = UiFactory.Label("Unit", speedDial.transform, "km/h", 16, FontStyle.Normal, UiFactory.SmallColor);
        UiFactory.Anchor(unit.rectTransform, Center, Center, Center, new Vector2(0f, -90f), new Vector2(120f, 22f));
        AnalogGauge speed = Needle(speedDial, 0f, DriveMeters.SpeedMax, 0.84f, 7f, 15f, 10f);

        // ---- 間の上：ウインカーと警告灯 ----
        Text left = UiFactory.Label("LeftArrow", root, "◀", 38, FontStyle.Bold, meters.arrowOff);
        UiFactory.Anchor(left.rectTransform, Vector2.zero, Vector2.zero, Center, new Vector2(345f, 160f), new Vector2(50f, 44f));
        Text right = UiFactory.Label("RightArrow", root, "▶", 38, FontStyle.Bold, meters.arrowOff);
        UiFactory.Anchor(right.rectTransform, Vector2.zero, Vector2.zero, Center, new Vector2(635f, 160f), new Vector2(50f, 44f));
        Text fuelLamp = Lamp(root, "FuelLamp", "給油", new Vector2(400f, 160f), meters.lampOff);
        Text parkLamp = Lamp(root, "ParkLamp", "駐車", new Vector2(460f, 160f), meters.lampOff);
        Text exhaustLamp = Lamp(root, "ExhaustLamp", "排気", new Vector2(520f, 160f), meters.lampOff);
        Text engineLamp = Lamp(root, "EngineLamp", "エンジン", new Vector2(580f, 160f), meters.lampOff, 13);

        // ---- 間：小さい計器（燃料・水温・エアー圧。上半分の弧）----
        AnalogGauge fuel = SmallGauge(root, "FuelGauge", new Vector2(385f, 70f), "燃料", "E", "F", 0f, 1f, 0f, 0.125f, 2f, numeral);
        AnalogGauge water = SmallGauge(root, "WaterGauge", new Vector2(490f, 70f), "水温", "C", "H", 0f, 1f, 0.85f, 1f, 1.5f, numeral);
        AnalogGauge air = SmallGauge(root, "AirGauge", new Vector2(595f, 70f), "エアー", "0", "10", 0f, DriveMeters.AirMax, 0f, 0.4f, 4f, numeral);

        SerializedObject so = new SerializedObject(meters);
        UiFactory.SetRef(so, "tachGauge", tach);
        UiFactory.SetRef(so, "speedGauge", speed);
        UiFactory.SetRef(so, "speedDigits", digits);
        UiFactory.SetRef(so, "fuelGauge", fuel);
        UiFactory.SetRef(so, "waterGauge", water);
        UiFactory.SetRef(so, "airGauge", air);
        UiFactory.SetRef(so, "leftArrow", left);
        UiFactory.SetRef(so, "rightArrow", right);
        UiFactory.SetRef(so, "fuelLamp", fuelLamp);
        UiFactory.SetRef(so, "parkLamp", parkLamp);
        UiFactory.SetRef(so, "exhaustLamp", exhaustLamp);
        UiFactory.SetRef(so, "engineLamp", engineLamp);
        so.ApplyModifiedPropertiesWithoutUndo();
        return meters;
    }

    /// <summary>
    /// 町の走行と同じ計器盤とサイドミラーを、ほかの遊びの画面に置く（ModeCockpit）。計器盤のすぐ上に、速さの目安の言葉の札も付ける。
    /// </summary>
    internal static ModeCockpit BuildCockpit(RectTransform hud)
    {
        RectTransform root = UiFactory.Child("Cockpit", hud);
        UiFactory.Stretch(root);
        ModeCockpit c = root.gameObject.AddComponent<ModeCockpit>();
        c.leftFrame = Framed("LeftMirror", root, new Vector2(0f, 0f), new Vector2(28f, MirrorY), MirrorView, "左ミラー", out c.leftMirror);
        c.rightFrame = Framed("RightMirror", root, new Vector2(1f, 0f), new Vector2(-28f, MirrorY), MirrorView, "右ミラー", out c.rightMirror);
        c.leftMirror.uvRect = c.rightMirror.uvRect = new Rect(1f, 0f, -1f, 1f);
        c.meters = BuildMeters(root);

        // ---- 速さの目安の言葉（2 つの大きい計器の山の間）----
        RectTransform plate = UiFactory.Child("HintPlate", root);
        UiFactory.Anchor(plate, BottomCenter, BottomCenter, BottomCenter, new Vector2(0f, c.plateY), new Vector2(248f, 48f));
        plate.gameObject.AddComponent<UiKeep>();   // 色は ModeCockpit が付ける
        c.plate = plate;
        c.plateEdge = UiFactory.Fill(plate, Color.white, true);
        RectTransform face = UiFactory.Child("Face", plate);
        UiFactory.Stretch(face);
        face.offsetMin = new Vector2(2f, 2f);
        face.offsetMax = new Vector2(-2f, -2f);
        UiFactory.Fill(face, new Color(0.04f, 0.063f, 0.133f, 1f), true);
        c.plateText = UiFactory.Label("HintText", plate, "", 22, FontStyle.Bold, Color.white);
        UiFactory.Stretch(c.plateText.rectTransform);
        return c;
    }

    /// <summary>右下の操作説明（右のミラーの上）。</summary>
    internal static Text BuildHelp(RectTransform hud)
    {
        Text help = UiFactory.Label("HelpText", hud, "", UiFactory.SmallSize, FontStyle.Normal, UiFactory.SmallColor, TextAnchor.LowerRight);
        UiFactory.Anchor(help.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, HelpY), new Vector2(740f, 130f));
        return help;
    }

    static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
    static readonly Vector2 BottomCenter = new Vector2(0.5f, 0f);

    /// <summary>丸い文字盤（計器盤の左下の隅から center の位置、直径 size）。</summary>
    static GaugeDial Dial(RectTransform parent, string name, Vector2 center, float size, float startAngle, float sweep)
    {
        RectTransform rt = UiFactory.Child(name, parent);
        UiFactory.Anchor(rt, Vector2.zero, Vector2.zero, Center, center, new Vector2(size, size));
        GaugeDial dial = rt.gameObject.AddComponent<GaugeDial>();
        dial.raycastTarget = false;
        dial.startAngle = startAngle;
        dial.sweep = sweep;
        return dial;
    }

    /// <summary>小さい計器（直径 100、上半分の弧。両端に文字、下に名前。zoneFrom〜zoneTo は赤い帯）。</summary>
    static AnalogGauge SmallGauge(RectTransform parent, string name, Vector2 center, string title, string minText, string maxText,
        float min, float max, float zoneFrom, float zoneTo, float response, Color numeral)
    {
        GaugeDial d = Dial(parent, name, center, 100f, -60f, 120f);
        d.shadowSize = 4f;
        d.bezelWidth = 5f;
        d.majorCount = 3;
        d.minorPerMajor = 1;
        d.majorWidth = 2.5f;
        d.majorLength = 0.16f;
        d.minorWidth = 1.5f;
        d.minorLength = 0.09f;
        d.zoneFrom = zoneFrom;
        d.zoneTo = zoneTo;
        d.zoneWidth = 0.1f;
        DialLabel(d, "Min", minText, d.AngleAt(0f), 0.52f, 14, numeral);
        DialLabel(d, "Max", maxText, d.AngleAt(1f), 0.52f, 14, numeral);
        Text t = UiFactory.Label("Name", d.transform, title, 13, FontStyle.Normal, UiFactory.SmallColor);
        UiFactory.Anchor(t.rectTransform, Center, Center, Center, new Vector2(0f, -20f), new Vector2(80f, 18f));
        return Needle(d, min, max, 0.7f, 3.5f, 6f, response);
    }

    /// <summary>警告灯（暗い角丸の枠に文字。点くと DriveMeters が文字の色を変える）。</summary>
    static Text Lamp(RectTransform parent, string name, string text, Vector2 center, Color off, int fontSize = 16)
    {
        RectTransform box = UiFactory.Child(name, parent);
        UiFactory.Anchor(box, Vector2.zero, Vector2.zero, Center, center, new Vector2(56f, 30f));
        UiFactory.Fill(box, new Color(0f, 0f, 0f, 0.6f), true);
        Text t = UiFactory.Label("Text", box, text, fontSize, FontStyle.Bold, off);
        UiFactory.Stretch(t.rectTransform);
        return t;
    }

    /// <summary>文字盤の数字（角度 deg、盤面の半径の frac 倍のところ）。</summary>
    static void DialLabel(GaugeDial dial, string name, string text, float deg, float frac, int size, Color color)
    {
        Text t = UiFactory.Label(name, dial.transform, text, size, FontStyle.Bold, color);
        UiFactory.Anchor(t.rectTransform, Center, Center, Center, dial.LabelPosition(deg, frac), new Vector2(64f, 32f));
    }

    /// <summary>針（文字盤いっぱいの大きさで中心で回す）と、値で針を回す AnalogGauge を付ける。数字より後ろに置くので上に描かれる。</summary>
    static AnalogGauge Needle(GaugeDial dial, float min, float max, float length, float width, float hub, float response)
    {
        RectTransform rt = UiFactory.Child("Needle", dial.transform);
        UiFactory.Stretch(rt);
        GaugeNeedle n = rt.gameObject.AddComponent<GaugeNeedle>();
        n.raycastTarget = false;
        n.length = length;
        n.width = width;
        n.hubRadius = hub;
        AnalogGauge g = dial.gameObject.AddComponent<AnalogGauge>();
        g.needle = rt;
        g.min = min;
        g.max = max;
        g.startAngle = dial.startAngle;
        g.sweep = dial.sweep;
        g.response = response;
        rt.localRotation = Quaternion.Euler(0f, 0f, -dial.startAngle);   // エディタでは 0 を指しておく
        return g;
    }

    // =====================================================================
    // デジタコ（左上：荷物・損傷・疲労・急な操作の警告）
    // =====================================================================

    /// <summary>
    /// デジタコが無い画面に作り、左上の文字の計器（InfoPanel）を隠す（消さない）。作ったら true。
    /// </summary>
    static bool EnsureDigitaco(GameObject canvasGo, DriveScene controller)
    {
        SerializedObject so = new SerializedObject(controller);
        SerializedProperty refProp = so.FindProperty("digitaco");
        if (refProp != null && refProp.objectReferenceValue != null) return false;
        Transform hud = canvasGo.transform.Find("HUD");
        if (hud == null)
        {
            Debug.LogWarning("[DriveSceneBuilder] " + CanvasName + " に HUD が無いので、デジタコを足せませんでした。");
            return false;
        }
        Transform old = hud.Find("Digitaco");
        if (old != null) Object.DestroyImmediate(old.gameObject);   // 参照の切れた作りかけ

        UiFactory.SetRef(so, "digitaco", BuildDigitaco(hud));
        so.ApplyModifiedPropertiesWithoutUndo();
        Transform info = hud.Find("InfoPanel");
        if (info != null) info.gameObject.SetActive(false);
        Debug.Log("[DriveSceneBuilder] 左上にデジタコ（荷物・損傷・疲労・急な操作の警告）を作りました。文字の計器（InfoPanel）は隠してあります。");
        return true;
    }

    /// <summary>
    /// 左上のデジタコ（運行記録計）風の機器。中は縮尺 1 の大きさ（480×250、左上の隅から下へ測る）で組み、DigitacoScale 倍にする。
    ///   左：荷物（荷台の絵・%・固定）、損傷（トラックの絵・%）、疲労（カップ5つ・連続運転の時間）
    ///   右：警告（急ブレーキなど）、「休憩しませんか」
    /// </summary>
    static DigitacoPanel BuildDigitaco(Transform hud)
    {
        RectTransform root = UiFactory.Child("Digitaco", hud);
        UiFactory.Anchor(root, TopLeft, TopLeft, TopLeft, new Vector2(24f, -24f), new Vector2(480f, 250f));
        root.localScale = new Vector3(DigitacoScale, DigitacoScale, 1f);
        DigitacoPanel panel = root.gameObject.AddComponent<DigitacoPanel>();
        Color lcd = panel.lcd;
        Color value = new Color(0.91f, 1f, 0.91f);

        // ---- 本体（メッキの縁・黒い本体・液晶）----
        UiFactory.Fill(root, new Color(0.72f, 0.74f, 0.8f, 0.95f), true);
        Box(root, "Body", 6f, 6f, 468f, 238f, new Color(0.047f, 0.055f, 0.078f, 0.95f), true);
        Text header = UiFactory.Label("Header", root, "運行記録計", 13, FontStyle.Normal, new Color(0.54f, 0.56f, 0.63f), TextAnchor.MiddleLeft);
        Place(header.rectTransform, 22f, 12f, 140f, 20f);
        UnityEngine.UI.Image led = Box(root, "Led", 450f, 17f, 10f, 10f, panel.good, true);
        Box(root, "Lcd", 18f, 38f, 444f, 196f, new Color(0.06f, 0.1f, 0.08f, 1f), true);

        // ---- 荷物：荷台と箱3つ（箱は右下の角を軸に、後ろへ傾く）----
        Box(root, "CargoBed", 30f, 84f, 84f, 7f, new Color(0.42f, 0.45f, 0.5f));
        Color boxColor = new Color(0.79f, 0.64f, 0.42f);
        RectTransform[] boxes =
        {
            TipBox(root, "CargoBox1", 34f, 62f, 22f, 22f, boxColor),
            TipBox(root, "CargoBox2", 58f, 62f, 22f, 22f, boxColor),
            TipBox(root, "CargoBox3", 84f, 64f, 22f, 20f, boxColor),
        };
        LcdText(root, "CargoName", "荷物", 130f, 62f, 44f, 28f, 17, lcd);
        Text cargoText = LcdText(root, "CargoText", "100%", 176f, 58f, 80f, 34f, 24, value);
        cargoText.fontStyle = FontStyle.Bold;
        Box(root, "StrapFrame", 258f, 64f, 48f, 24f, new Color(0.2f, 0.29f, 0.23f), true);
        Box(root, "StrapInner", 260f, 66f, 44f, 20f, new Color(0.06f, 0.1f, 0.08f), true);
        Text strap = LcdText(root, "StrapLamp", "固定", 258f, 64f, 48f, 24f, 14, panel.dim);
        strap.alignment = TextAnchor.MiddleCenter;

        // ---- 損傷：横から見たトラック（キャブ・荷台・タイヤ）----
        UnityEngine.UI.Image[] parts =
        {
            Box(root, "TruckCab", 30f, 112f, 24f, 24f, panel.good, true),
            Box(root, "TruckBox", 56f, 106f, 58f, 30f, panel.good),
            Box(root, "TruckWheel1", 35f, 132f, 11f, 11f, panel.good, true),
            Box(root, "TruckWheel2", 74f, 132f, 11f, 11f, panel.good, true),
            Box(root, "TruckWheel3", 95f, 132f, 11f, 11f, panel.good, true),
        };
        LcdText(root, "DamageName", "損傷", 130f, 112f, 44f, 28f, 17, lcd);
        Text damageText = LcdText(root, "DamageText", "0%", 176f, 108f, 80f, 34f, 24, value);
        damageText.fontStyle = FontStyle.Bold;

        // ---- 疲労：コーヒーカップ5つと連続運転の時間 ----
        UnityEngine.UI.Image[] cups = new UnityEngine.UI.Image[10];   // 本体と取っ手の組
        for (int i = 0; i < 5; i++)
        {
            float x = 30f + i * 23f;
            cups[i * 2] = Box(root, "Cup" + (i + 1), x, 166f, 14f, 17f, panel.cupFull, true);
            cups[i * 2 + 1] = Box(root, "CupHandle" + (i + 1), x + 14f, 170f, 5f, 8f, panel.cupFull, true);
        }
        LcdText(root, "DriveName", "連続運転", 152f, 162f, 80f, 28f, 15, lcd);
        Text driveText = LcdText(root, "DriveTimeText", "0:00", 234f, 158f, 76f, 34f, 24, value);
        driveText.fontStyle = FontStyle.Bold;
        Text freshText = BuildFreshText(root);
        BuildCassetteLine(root);

        // ---- 右：警告と「休憩しませんか」（枠の色が変わる）----
        UnityEngine.UI.Image warnBox = Box(root, "WarnBox", 314f, 60f, 134f, 44f, panel.dim, true);
        Box(root, "WarnInner", 316f, 62f, 130f, 40f, new Color(0.1f, 0.08f, 0.03f), true);
        Text warnText = LcdText(root, "WarnText", "安全運転", 314f, 60f, 134f, 44f, 19, panel.dim);
        warnText.alignment = TextAnchor.MiddleCenter;
        warnText.fontStyle = FontStyle.Bold;
        UnityEngine.UI.Image restBox = Box(root, "RestBox", 314f, 140f, 134f, 44f, panel.dim, true);
        Box(root, "RestInner", 316f, 142f, 130f, 40f, new Color(0.1f, 0.08f, 0.03f), true);
        Text restText = LcdText(root, "RestText", "休憩しませんか", 314f, 140f, 134f, 44f, 15, panel.dim);
        restText.alignment = TextAnchor.MiddleCenter;

        SerializedObject so = new SerializedObject(panel);
        UiFactory.SetRefs(so, "boxes", boxes);
        UiFactory.SetRef(so, "cargoText", cargoText);
        UiFactory.SetRef(so, "strapLamp", strap);
        UiFactory.SetRef(so, "freshText", freshText);
        UiFactory.SetRefs(so, "truckParts", parts);
        UiFactory.SetRef(so, "damageText", damageText);
        UiFactory.SetRefs(so, "cups", cups);
        UiFactory.SetRef(so, "driveTimeText", driveText);
        UiFactory.SetRef(so, "restLamp", restBox);
        UiFactory.SetRef(so, "restText", restText);
        UiFactory.SetRef(so, "warnBox", warnBox);
        UiFactory.SetRef(so, "warnText", warnText);
        UiFactory.SetRef(so, "led", led);
        so.ApplyModifiedPropertiesWithoutUndo();
        return panel;
    }

    /// <summary>デジタコの下の段の「鮮度」（鮮魚のときだけ文字が入る）。</summary>
    static Text BuildFreshText(Transform root)
    {
        Text t = LcdText(root, "FreshText", "", 30f, 196f, 280f, 34f, 20, new Color(0.62f, 0.91f, 0.71f, 1f));
        t.fontStyle = FontStyle.Bold;
        return t;
    }

    /// <summary>前に作ったデジタコに「鮮度」の段が無ければ足す。足したら true。</summary>
    static bool EnsureDigitacoFresh(DriveScene controller)
    {
        SerializedObject so = new SerializedObject(controller);
        SerializedProperty refProp = so.FindProperty("digitaco");
        DigitacoPanel panel = refProp != null ? refProp.objectReferenceValue as DigitacoPanel : null;
        if (panel == null) return false;
        SerializedObject pso = new SerializedObject(panel);
        SerializedProperty fp = pso.FindProperty("freshText");
        if (fp == null || fp.objectReferenceValue != null) return false;
        Transform old = panel.transform.Find("FreshText");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        UiFactory.SetRef(pso, "freshText", BuildFreshText(panel.transform));
        pso.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[DriveSceneBuilder] デジタコに「鮮度」の段を足しました。");
        return true;
    }

    /// <summary>前の版のデジタコに、下のカセットの行が無ければ足す。足したら true。</summary>
    static bool EnsureCassetteLine(DriveScene controller)
    {
        SerializedObject so = new SerializedObject(controller);
        SerializedProperty refProp = so.FindProperty("digitaco");
        DigitacoPanel panel = refProp != null ? refProp.objectReferenceValue as DigitacoPanel : null;
        if (panel == null || panel.transform.Find("Cassette") != null) return false;
        BuildCassetteLine(panel.transform);
        Debug.Log("[DriveSceneBuilder] デジタコの下に、カセット（BGM）の行を足しました。");
        return true;
    }

    /// <summary>
    /// デジタコの下の、カセットの1行（「♪ 02 高速ブルース　RND」）。デジタコの子なので、縮尺もデジタコと同じ
    /// （数はデジタコの中の座標。デジタコの本体は 480×250）。中身は CassetteLine が入れる。
    /// </summary>
    static CassetteLine BuildCassetteLine(Transform digitaco)
    {
        RectTransform root = UiFactory.Child("Cassette", digitaco);
        Place(root, 0f, 262f, 480f, 60f);
        CassetteLine line = root.gameObject.AddComponent<CassetteLine>();
        Color lcd = new Color(0.62f, 0.91f, 0.71f, 1f);

        // ---- 本体（デジタコと同じメッキの縁・黒い本体・液晶）----
        RectTransform body = UiFactory.Child("Body", root);
        UiFactory.Stretch(body);
        UiFactory.Fill(body, new Color(0.72f, 0.74f, 0.8f, 0.95f), true);
        Box(body, "Inner", 5f, 5f, 470f, 50f, new Color(0.047f, 0.055f, 0.078f, 0.95f), true);
        Box(body, "Lcd", 9f, 9f, 462f, 42f, new Color(0.06f, 0.1f, 0.08f, 1f), true);

        Text note = LcdText(body, "NoteMark", "♪", 22f, 9f, 28f, 42f, 24, lcd);
        note.fontStyle = FontStyle.Bold;
        Text title = LcdText(body, "TitleText", "02 高速ブルース", 52f, 9f, 330f, 42f, 22, new Color(0.91f, 1f, 0.91f));
        title.horizontalOverflow = HorizontalWrapMode.Wrap;   // 長い曲名は切る
        title.verticalOverflow = VerticalWrapMode.Truncate;
        Box(body, "ModeFrame", 396f, 16f, 62f, 28f, lcd, true);
        Box(body, "ModeInner", 398f, 18f, 58f, 24f, new Color(0.06f, 0.1f, 0.08f, 1f), true);
        Text mode = LcdText(body, "ModeText", "RND", 396f, 16f, 62f, 28f, 16, lcd);
        mode.alignment = TextAnchor.MiddleCenter;

        line.titleText = title;
        line.modeText = mode;
        line.body = body.gameObject;
        EditorUtility.SetDirty(line);
        return line;
    }

    // =====================================================================
    // 結果画面（運送伝票・運転日報のタブ）
    // =====================================================================

    /// <summary>前の版の結果画面（文章を並べた箱）を、運送伝票・運転日報のタブの画面に替える。替えたら true。</summary>
    static bool EnsureResultSheet(DriveScene controller)
    {
        SerializedObject so = new SerializedObject(controller);
        SerializedProperty panelProp = so.FindProperty("resultPanel");
        GameObject panel = panelProp != null ? panelProp.objectReferenceValue as GameObject : null;
        if (panel == null) return false;
        Transform sheet = panel.transform.Find("ResultSheet");
        if (sheet != null && sheet.Find("Skip") != null) return false;   // 演出の部品まである
        if (sheet != null) Object.DestroyImmediate(sheet.gameObject);     // 演出の無い前の版は作り直す
        Transform old = panel.transform.Find("ResultBox");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        BuildResultSheet(so, (RectTransform)panel.transform, controller);
        so.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[DriveSceneBuilder] 結果画面を、運送伝票・運転日報のタブ（演出つき）の画面に替えました。");
        return true;
    }

    static Color Hex(string hex)
    {
        Color c;
        ColorUtility.TryParseHtmlString(hex, out c);
        return c;
    }

    /// <summary>文字（x・y は親の左上から）。</summary>
    static Text SheetText(Transform parent, string name, string text, float x, float y, float w, float h, int size, Color c,
        TextAnchor align = TextAnchor.MiddleLeft, bool bold = false, bool fit = false)
    {
        Text t = UiFactory.Label(name, parent, text, size, bold ? FontStyle.Bold : FontStyle.Normal, c, align);
        Place(t.rectTransform, x, y, w, h);
        if (fit)
        {
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Max(12, size - 8);
            t.resizeTextMaxSize = size;
        }
        return t;
    }

    /// <summary>見た目の位置を変えずに、軸（拡大・回転の中心）を動かす。</summary>
    static void Pivot(RectTransform rt, float px, float py)
    {
        Vector2 size = rt.sizeDelta;
        Vector2 delta = new Vector2((px - rt.pivot.x) * size.x, (py - rt.pivot.y) * size.y);
        rt.pivot = new Vector2(px, py);
        rt.anchoredPosition += delta;
    }

    static UnityEngine.UI.Image Circle(Transform parent, string name, float x, float y, float size, Color c)
    {
        RectTransform rt = UiFactory.Child(name, parent);
        Place(rt, x, y, size, size);
        UnityEngine.UI.Image img = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
        img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>
    /// 結果画面：上にタブ（運送伝票・運転日報）、その下に 1200×840 の紙、いちばん下に「車庫へ戻る」。
    /// 画面の真ん中に置く。数は 1920×1080 の画面での大きさ。
    /// </summary>
    static ResultSheetView BuildResultSheet(SerializedObject so, RectTransform panel, DriveScene controller)
    {
        RectTransform root = UiFactory.Child("ResultSheet", panel);
        UiFactory.Anchor(root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200f, 1000f));
        ResultSheetView view = root.gameObject.AddComponent<ResultSheetView>();

        // ---- タブ ----
        UnityEngine.UI.Button slipTab = UiFactory.Button("SlipTab", root, "運送伝票", 60f, 28);
        Place((RectTransform)slipTab.transform, 0f, 0f, 260f, 60f);
        view.slipTabOn = Box(slipTab.transform, "On", 24f, 50f, 212f, 6f, UiFactory.Accent).gameObject;
        UnityEngine.UI.Button logTab = UiFactory.Button("LogTab", root, "運転日報", 60f, 28);
        Place((RectTransform)logTab.transform, 272f, 0f, 260f, 60f);
        view.logTabOn = Box(logTab.transform, "On", 24f, 50f, 212f, 6f, UiFactory.Accent).gameObject;
        view.logTabOn.SetActive(false);
        UnityEventTools.AddPersistentListener(slipTab.onClick, view.ShowSlip);
        UnityEventTools.AddPersistentListener(logTab.onClick, view.ShowLog);

        BuildSlip(root, view);
        BuildLog(root, view);

        UnityEngine.UI.Button back = UiFactory.Button("BackButton", root, "車庫へ戻る", 72f, 32);
        Place((RectTransform)back.transform, 450f, 924f, 300f, 72f);
        UnityEventTools.AddPersistentListener(back.onClick, controller.BackToGarage);
        view.backButton = back;

        // 演出の間だけ出る、画面全体の透明なボタン（押すと演出を飛ばす）
        RectTransform skipRt = UiFactory.Child("Skip", root);
        Place(skipRt, -600f, -200f, 2400f, 1400f);
        UiFactory.Fill(skipRt, new Color(0f, 0f, 0f, 0f)).raycastTarget = true;
        UnityEngine.UI.Button skip = skipRt.gameObject.AddComponent<UnityEngine.UI.Button>();
        skip.transition = UnityEngine.UI.Selectable.Transition.None;
        skip.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
        UnityEventTools.AddPersistentListener(skip.onClick, view.Skip);
        skipRt.gameObject.SetActive(false);
        view.skipButton = skip;
        view.ClearOverlays();   // 演出用の透明な部品に、塗られない印を付ける

        UiFactory.SetRef(so, "resultSheet", view);
        UiFactory.SetRef(so, "resultBackButton", back);
        UiFactory.SetRef(so, "resultTitleText", null);
        UiFactory.SetRef(so, "resultJobText", null);
        UiFactory.SetRef(so, "resultLinesText", null);
        UiFactory.SetRef(so, "resultMoneyText", null);
        EditorUtility.SetDirty(view);
        return view;
    }

    /// <summary>運送伝票：クリーム色の紙。左に運賃の内訳と収益、右に運行の記録と特記事項、右下にハンコ。</summary>
    static void BuildSlip(Transform root, ResultSheetView view)
    {
        Color paper = Hex("#f3ecd9"), ink = Hex("#2a2520"), brown = Hex("#6b5c48"), dots = Hex("#a89a82");
        RectTransform slip = UiFactory.Child("Slip", root);
        Place(slip, 0f, 60f, 1200f, 840f);
        UiFactory.Fill(slip, paper, true).raycastTarget = true;
        view.slip = slip.gameObject;

        view.slipHead = SheetText(slip, "HeadText", "運送伝票　No.0012　東京エリア", 40f, 24f, 700f, 30f, 21, brown);
        view.slipJob = SheetText(slip, "JobText", "商店街へ野菜配送", 40f, 56f, 760f, 52f, 38, ink, TextAnchor.MiddleLeft, true, true);
        view.slipDest = SheetText(slip, "DestText", "届け先：中野商店街", 700f, 70f, 460f, 38f, 23, brown, TextAnchor.MiddleRight, false, true);
        Box(slip, "Rule1", 40f, 122f, 1120f, 2f, brown);
        Box(slip, "Rule2", 40f, 128f, 1120f, 2f, brown);

        // ---- 左：運賃の内訳 ----
        SheetText(slip, "FeeCaption", "運賃の内訳", 40f, 150f, 400f, 30f, 20, brown);
        const int feeCount = 8;
        view.feeRows = new ResultSheetView.PairRow[feeCount];
        for (int i = 0; i < feeCount; i++)
        {
            RectTransform row = UiFactory.Child("Fee" + (i + 1), slip);
            Place(row, 40f, 186f + i * 46f, 530f, 46f);
            ResultSheetView.PairRow r = new ResultSheetView.PairRow { root = row.gameObject };
            r.left = SheetText(row, "Label", "報酬", 0f, 0f, 380f, 42f, 23, ink, TextAnchor.MiddleLeft, false, true);
            r.right = SheetText(row, "Yen", "¥48,000", 300f, 0f, 230f, 42f, 24, ink, TextAnchor.MiddleRight);
            Box(row, "Dots", 0f, 42f, 530f, 1f, dots);
            view.feeRows[i] = r;
        }
        view.totalFlash = Box(slip, "TotalFlash", 34f, 562f, 542f, 76f, new Color(1f, 0.84f, 0.35f, 0f), true);
        SheetText(slip, "TotalLabel", "収益", 40f, 566f, 200f, 70f, 28, ink, TextAnchor.MiddleLeft, true);
        view.slipTotal = SheetText(slip, "TotalText", "+¥47,640", 220f, 562f, 350f, 76f, 52, ink, TextAnchor.MiddleRight, true);
        Pivot(view.slipTotal.rectTransform, 1f, 0.5f);
        Box(slip, "TotalRule1", 40f, 640f, 530f, 3f, ink);
        Box(slip, "TotalRule2", 40f, 647f, 530f, 3f, ink);
        view.slipMoney = SheetText(slip, "MoneyText", "所持金　¥312,400", 40f, 664f, 530f, 34f, 22, brown);

        // ---- 右：運行の記録・特記事項 ----
        SheetText(slip, "RecordCaption", "運行の記録", 630f, 150f, 400f, 30f, 20, brown);
        view.recordRows = new ResultSheetView.PairRow[3];
        for (int i = 0; i < 3; i++)
        {
            RectTransform row = UiFactory.Child("Record" + (i + 1), slip);
            Place(row, 630f, 186f + i * 46f, 530f, 46f);
            ResultSheetView.PairRow r = new ResultSheetView.PairRow { root = row.gameObject };
            r.left = SheetText(row, "Label", "所要時間 7:42 ／ 納期 9:00", 0f, 0f, 380f, 42f, 22, ink, TextAnchor.MiddleLeft, false, true);
            r.right = SheetText(row, "Value", "間に合った", 330f, 0f, 200f, 42f, 23, ink, TextAnchor.MiddleRight, true);
            Pivot(r.right.rectTransform, 1f, 0.5f);
            view.recordRows[i] = r;
        }
        // 信頼の棒（下地・増えた分・前からの分。幅は ResultSheetView が入れる）
        view.trustBack = Box(slip, "TrustBar", 630f, 326f, 530f, 10f, Hex("#ddd2b8"), true).rectTransform;
        view.trustGain = Box(view.trustBack, "Gain", 0f, 0f, 0f, 10f, Hex("#6cc3ff"), true).rectTransform;
        view.trustFill = Box(view.trustBack, "Fill", 0f, 0f, 0f, 10f, Hex("#3f8fd0"), true).rectTransform;
        SheetText(slip, "NoteCaption", "特記事項", 630f, 344f, 400f, 30f, 20, brown);
        const int noteCount = 6;
        view.noteTexts = new Text[noteCount];
        for (int i = 0; i < noteCount; i++)
            view.noteTexts[i] = SheetText(slip, "Note" + (i + 1), "・運転マナー 良好（信頼 +2・評判 +1）", 630f, 378f + i * 39f, 530f, 37f, 21, ink, TextAnchor.MiddleLeft, false, true);
        view.slipVehicle = SheetText(slip, "VehicleText", "車両　損傷 14%・燃料 22.4L・疲労 38%", 630f, 626f, 320f, 34f, 20, brown, TextAnchor.MiddleLeft, false, true);

        BuildAttentionPanel(slip, view);

        // ---- ハンコ（朱の丸に、紙の色の丸を重ねて輪にする）----
        // 朱の点（ハンコを押したときに飛ぶ）
        RectTransform inkDots = UiFactory.Child("InkDots", slip);
        Place(inkDots, 940f, 635f, 200f, 200f);
        Color shu = new Color(0.78f, 0.2f, 0.12f, 0.85f);
        Circle(inkDots, "Dot1", 4f, 40f, 12f, shu);
        Circle(inkDots, "Dot2", 186f, 28f, 8f, shu);
        Circle(inkDots, "Dot3", 172f, 178f, 14f, shu);
        Circle(inkDots, "Dot4", 22f, 184f, 7f, shu);
        Circle(inkDots, "Dot5", 100f, 0f, 6f, shu);
        inkDots.gameObject.SetActive(false);
        view.inkDots = inkDots.gameObject;

        RectTransform stamp = UiFactory.Child("Stamp", slip);
        Place(stamp, 955f, 650f, 170f, 170f);
        Pivot(stamp, 0.5f, 0.5f);   // 真ん中を軸に、大きく出て縮む
        stamp.localEulerAngles = new Vector3(0f, 0f, 14f);
        view.stampRing = Circle(stamp, "Ring", 0f, 0f, 170f, shu);
        view.stampInner = Circle(stamp, "Inner", 9f, 9f, 152f, paper);
        view.stampText = SheetText(stamp, "StampText", "納品", 0f, 0f, 170f, 170f, 54, shu, TextAnchor.MiddleCenter, true);
        view.stamp = stamp.gameObject;

        // 失敗のときに紙を暗くする
        RectTransform shade = UiFactory.Child("FailShade", slip);
        UiFactory.Stretch(shade);
        view.failShade = UiFactory.Fill(shade, new Color(0f, 0f, 0f, 0f), true);
        shade.SetSiblingIndex(stamp.GetSiblingIndex());   // ハンコの下
    }

    /// <summary>注目度の帯が無い結果画面に足す。足したら true。</summary>
    static bool EnsureAttentionPanel(DriveScene controller)
    {
        SerializedProperty p = new SerializedObject(controller).FindProperty("resultSheet");
        ResultSheetView view = p != null ? p.objectReferenceValue as ResultSheetView : null;
        if (view == null || view.slip == null || view.attentionPanel != null) return false;
        BuildAttentionPanel((RectTransform)view.slip.transform, view);
        Transform shade = view.slip.transform.Find("FailShade");
        if (shade != null) view.attentionPanel.transform.SetSiblingIndex(shade.GetSiblingIndex());   // 失敗の暗幕・ハンコの下
        EditorUtility.SetDirty(view);
        Debug.Log("[DriveSceneBuilder] 結果画面に、注目度の帯を足しました。");
        return true;
    }

    /// <summary>注目度の帯：伝票の左下（ハンコの左）。左に段階、右に見た目で得した分。</summary>
    static void BuildAttentionPanel(RectTransform slip, ResultSheetView view)
    {
        Color gray = Hex("#c7ccd8");
        RectTransform panel = Box(slip, "Attention", 34f, 710f, 890f, 112f, Hex("#1b2033"), true).rectTransform;
        view.attentionPanel = panel.gameObject;
        view.attentionCaption = SheetText(panel, "Caption", "注目度", 24f, 10f, 180f, 30f, 19, gray);
        view.attentionStars = SheetText(panel, "Stars", "★★★", 204f, 10f, 130f, 30f, 24, Hex("#ffd75a"), TextAnchor.MiddleRight);
        Pivot(view.attentionStars.rectTransform, 1f, 0.5f);
        view.attentionName = SheetText(panel, "Name", "街の主役", 24f, 44f, 320f, 56f, 38, Hex("#ffd75a"), TextAnchor.MiddleLeft, true, true);
        Pivot(view.attentionName.rectTransform, 0f, 0.5f);
        Box(panel, "Line", 362f, 18f, 2f, 76f, Hex("#3a4258"));
        view.attentionGain = SheetText(panel, "GainText", "見た目で得した分　+¥39,600", 386f, 12f, 484f, 48f, 29, Color.white, TextAnchor.MiddleLeft, true, true);
        view.attentionDetail = SheetText(panel, "DetailText", "評判 +17　／　周りの車 12 台が反応", 386f, 62f, 484f, 38f, 20, gray, TextAnchor.MiddleLeft, false, true);
    }

    /// <summary>運転日報：その便であったことを 1 行ずつ（丸い印・出来事・結果）。下に収益と信頼・車両。</summary>
    static void BuildLog(Transform root, ResultSheetView view)
    {
        Color gray = Hex("#c7ccd8"), dim = Hex("#a9aec0"), card = Hex("#161b2b");
        RectTransform log = UiFactory.Child("Log", root);
        Place(log, 0f, 60f, 1200f, 840f);
        UiFactory.Fill(log, new Color(0.04f, 0.055f, 0.11f, 0.96f), true).raycastTarget = true;
        view.log = log.gameObject;

        view.logTitle = SheetText(log, "TitleText", "納品完了", 36f, 18f, 300f, 60f, 40, Hex("#66ff99"), TextAnchor.MiddleLeft, true);
        Pivot(view.logTitle.rectTransform, 0f, 0.5f);
        view.logJob = SheetText(log, "JobText", "商店街へ野菜配送　／　東京", 300f, 28f, 860f, 44f, 24, gray, TextAnchor.MiddleLeft, false, true);

        const int rowCount = 10;
        view.logRows = new ResultSheetView.LogRow[rowCount];
        view.logClips = new UnityEngine.UI.RectMask2D[rowCount];
        for (int i = 0; i < rowCount; i++)
        {
            RectTransform row = UiFactory.Child("Row" + (i + 1), log);
            Place(row, 36f, 90f + i * 57f, 1128f, 57f);
            ResultSheetView.LogRow r = new ResultSheetView.LogRow { root = row.gameObject };
            r.markBack = Circle(row, "MarkBack", 0f, 8f, 42f, Hex("#1f3a2a"));
            Pivot(r.markBack.rectTransform, 0.5f, 0.5f);
            r.mark = SheetText(row, "Mark", "時", 0f, 8f, 42f, 42f, 22, Hex("#66ff99"), TextAnchor.MiddleCenter, true);
            Pivot(r.mark.rectTransform, 0.5f, 0.5f);
            // 文字は左から書かれていくように、枠（RectMask2D）の中に置く
            RectTransform clip = UiFactory.Child("TextClip", row);
            Place(clip, 60f, 0f, 760f, 56f);
            view.logClips[i] = clip.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            r.text = SheetText(clip, "Text", "7:42 で着いた（納期 9:00）", 0f, 0f, 760f, 56f, 25, Color.white, TextAnchor.MiddleLeft, false, true);
            r.result = SheetText(row, "Result", "間に合った", 830f, 0f, 298f, 56f, 23, Hex("#66ff99"), TextAnchor.MiddleRight, true, true);
            Box(row, "Line", 0f, 56f, 1128f, 1f, Hex("#222838"));
            view.logRows[i] = r;
        }

        // 下のまとまり（収益・信頼）。演出でまとめてせり上げる
        RectTransform bottom = UiFactory.Child("Bottom", log);
        UiFactory.Stretch(bottom);
        view.logBottom = bottom;
        Box(bottom, "MoneyCard", 36f, 674f, 700f, 140f, card, true);
        view.logFormula = SheetText(bottom, "FormulaText", "報酬 ¥48,000 ＋ 看板車両ボーナス ¥4,800 − 引かれた分 ¥5,160", 56f, 686f, 660f, 32f, 19, dim, TextAnchor.MiddleLeft, false, true);
        SheetText(bottom, "TotalLabel", "収益", 56f, 724f, 80f, 74f, 24, Color.white);
        view.logTotal = SheetText(bottom, "TotalText", "+¥47,640", 130f, 720f, 340f, 80f, 50, Hex("#ffd75a"), TextAnchor.MiddleLeft, true);
        Pivot(view.logTotal.rectTransform, 0f, 0.5f);
        view.logMoney = SheetText(bottom, "MoneyText", "所持金　¥312,400", 470f, 736f, 250f, 50f, 20, gray, TextAnchor.MiddleRight, false, true);
        Box(bottom, "TrustCard", 756f, 674f, 408f, 140f, card, true);
        view.logTrust = SheetText(bottom, "TrustText", "東京の信頼 +8　評判 +2", 776f, 694f, 370f, 44f, 23, Color.white, TextAnchor.MiddleLeft, false, true);
        view.logVehicle = SheetText(bottom, "VehicleText", "損傷 14%・燃料 22.4L・疲労 38%", 776f, 748f, 370f, 40f, 20, dim, TextAnchor.MiddleLeft, false, true);
        log.gameObject.SetActive(false);
    }

    static readonly Vector2 TopLeft = new Vector2(0f, 1f);

    /// <summary>左上の隅から右へ x、下へ y の所に、幅 w・高さ h で置く。</summary>
    static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        UiFactory.Anchor(rt, TopLeft, TopLeft, TopLeft, new Vector2(x, -y), new Vector2(w, h));
    }

    /// <summary>四角（rounded なら角丸）。</summary>
    static UnityEngine.UI.Image Box(Transform parent, string name, float x, float y, float w, float h, Color c, bool rounded = false)
    {
        RectTransform rt = UiFactory.Child(name, parent);
        Place(rt, x, y, w, h);
        return UiFactory.Fill(rt, c, rounded);
    }

    /// <summary>荷台の箱（右下の角を軸に回るので、傾くと後ろへ倒れる）。</summary>
    static RectTransform TipBox(Transform parent, string name, float x, float y, float w, float h, Color c)
    {
        RectTransform rt = UiFactory.Child(name, parent);
        UiFactory.Anchor(rt, TopLeft, TopLeft, new Vector2(1f, 0f), new Vector2(x + w, -(y + h)), new Vector2(w, h));
        UiFactory.Fill(rt, c);
        return rt;
    }

    /// <summary>液晶の文字（左寄せ）。</summary>
    static Text LcdText(Transform parent, string name, string text, float x, float y, float w, float h, int size, Color c)
    {
        Text t = UiFactory.Label(name, parent, text, size, FontStyle.Normal, c, TextAnchor.MiddleLeft);
        Place(t.rectTransform, x, y, w, h);
        return t;
    }

    // =====================================================================
    // ナビの到着情報の帯（配送先までの距離・納期までの残り）
    // =====================================================================

    const float NaviBarHeight = 54f;   // 帯の分だけ、ナビの枠を下へ伸ばす（地図の大きさはそのまま）

    /// <summary>到着情報の帯が無い画面のナビに足す。足したら true。</summary>
    static bool EnsureNaviBar(GameObject canvasGo, DriveScene controller)
    {
        SerializedObject so = new SerializedObject(controller);
        SerializedProperty refProp = so.FindProperty("naviArrival");
        if (refProp != null && refProp.objectReferenceValue != null) return false;
        Transform frame = canvasGo.transform.Find("HUD/NaviFrame");
        if (frame == null)
        {
            Debug.LogWarning("[DriveSceneBuilder] " + CanvasName + " に HUD/NaviFrame が無いので、ナビの到着情報を足せませんでした。");
            return false;
        }
        Transform old = frame.Find("ArrivalBar");
        if (old != null)   // 参照の切れた作りかけ：枠を元の高さに戻してから作り直す
        {
            Object.DestroyImmediate(old.gameObject);
            ((RectTransform)frame).sizeDelta -= new Vector2(0f, NaviBarHeight);
        }
        UiFactory.SetRef(so, "naviArrival", AddNaviBar(frame.gameObject));
        so.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[DriveSceneBuilder] ナビの下に到着情報の帯（配送先までの距離・納期までの残り）を足しました。");
        return true;
    }

    /// <summary>
    /// ナビの枠を下へ伸ばし、地図の下に到着情報の帯を置く（実際のカーナビの、画面の下の残り距離・到着の表示の位置）。
    /// 左に「配送先　12.3km」、右に「納期まで　4:32」。
    /// </summary>
    static NaviArrivalBar AddNaviBar(GameObject frameGo)
    {
        RectTransform frame = (RectTransform)frameGo.transform;
        frame.sizeDelta += new Vector2(0f, NaviBarHeight);
        Transform view = frame.Find("View");
        if (view != null) ((RectTransform)view).offsetMin = new Vector2(9f, 9f + NaviBarHeight);

        RectTransform bar = UiFactory.Child("ArrivalBar", frame);
        UiFactory.AnchorOffsets(bar, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(9f, 9f), new Vector2(-9f, 5f + NaviBarHeight));
        UiFactory.Fill(bar, new Color(0.06f, 0.16f, 0.25f, 1f));
        NaviArrivalBar nb = bar.gameObject.AddComponent<NaviArrivalBar>();

        BarText(bar, "DistanceLabel", "配送先", 12f, 64f, 16, nb.labelColor, false);
        Text dist = BarText(bar, "DistanceText", "0.0km", 74f, 116f, 26, nb.valueColor, true);
        Text timeLabel = BarText(bar, "TimeLabel", "納期まで", 196f, 80f, 16, nb.labelColor, false);
        Text time = BarText(bar, "TimeText", "0:00", 278f, 96f, 26, nb.valueColor, true);

        SerializedObject so = new SerializedObject(nb);
        UiFactory.SetRef(so, "distanceText", dist);
        UiFactory.SetRef(so, "timeLabel", timeLabel);
        UiFactory.SetRef(so, "timeText", time);
        so.ApplyModifiedPropertiesWithoutUndo();
        return nb;
    }

    /// <summary>帯の中の文字（左から x、幅 w、帯の高さいっぱい・左寄せ）。</summary>
    static Text BarText(RectTransform bar, string name, string text, float x, float w, int size, Color c, bool bold)
    {
        Text t = UiFactory.Label(name, bar, text, size, bold ? FontStyle.Bold : FontStyle.Normal, c, TextAnchor.MiddleLeft);
        UiFactory.AnchorOffsets(t.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(x + w, 0f));
        return t;
    }

    // =====================================================================
    // サイドミラー（縦長）
    // =====================================================================

    /// <summary>
    /// 横長だった古いサイドミラーの枠を縦長にし、下へ寄せる。右下の操作説明は右ミラーの上へ動かす。変えたら true。
    /// </summary>
    // =====================================================================
    // リプレイ（結果の画面の「リプレイを見る」と、再生中の下の帯）
    // =====================================================================
    /// <summary>リプレイの下の帯（ReplayPanel）が無ければ作る。作ったら true。</summary>
    /// <summary>
    /// 設定画面（プレハブ）と、一時停止の「設定」ボタン（「走行に戻る」の下）が無ければ置く。置いたら true。
    /// </summary>
    static bool EnsureSettings(GameObject canvasGo)
    {
        if (canvasGo == null) return false;
        bool added;
        SettingsPanel panel = SettingsUiBuilder.EnsureIn(canvasGo.transform, out added);
        RectTransform box = canvasGo.transform.Find("PausePanel/PauseBox") as RectTransform;
        if (box == null || box.Find(SettingsUiBuilder.ButtonName) != null) return added;
        UnityEngine.UI.Button b = SettingsUiBuilder.MakeOpenButton(box, panel, 52f, 26);
        Transform resume = box.Find("ResumeButton");
        if (resume != null) b.transform.SetSiblingIndex(resume.GetSiblingIndex() + 1);
        // ボタンが 1 つ増えた分、枠を伸ばす
        if (box.sizeDelta.y < 470f) box.sizeDelta = new Vector2(box.sizeDelta.x, 470f);
        return true;
    }

    static bool EnsureReplay(GameObject canvasGo, DriveScene controller)
    {
        if (canvasGo == null) return false;
        bool changed = false;
        SerializedObject so = new SerializedObject(controller);

        Transform panel = canvasGo.transform.Find("ReplayPanel");
        if (panel == null)
        {
            ReplayView view = BuildReplayPanel(canvasGo.transform, controller);
            UiFactory.SetRef(so, "replayView", view);
            changed = true;
        }
        else if (LayoutReplayTop(panel)) changed = true;
        so.ApplyModifiedPropertiesWithoutUndo();
        return changed;
    }

    // =====================================================================
    // 運転席の視点の帯（速度・配送先までの距離・納期までの残り）
    // =====================================================================

    /// <summary>運転席の視点の帯が無ければ、HUD の下の真ん中に足す。足したら true。</summary>
    static bool EnsureCabinHud(GameObject canvasGo, DriveScene controller)
    {
        if (canvasGo == null) return false;
        SerializedObject so = new SerializedObject(controller);
        SerializedProperty refProp = so.FindProperty("cabinHud");
        if (refProp == null || refProp.objectReferenceValue != null) return false;
        Transform hud = canvasGo.transform.Find("HUD");
        if (hud == null)
        {
            Debug.LogWarning("[DriveSceneBuilder] " + CanvasName + " に HUD が無いので、運転席の視点の帯を足せませんでした。");
            return false;
        }
        Transform old = hud.Find("CabinHud");
        if (old != null) Object.DestroyImmediate(old.gameObject);   // 参照の切れた作りかけ
        UiFactory.SetRef(so, "cabinHud", BuildCabinHud(hud));
        so.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[DriveSceneBuilder] 運転席の視点の帯（速度・配送先までの距離・納期までの残り）を足しました。");
        return true;
    }

    /// <summary>
    /// 画面の下の真ん中の帯（運転席の視点のときだけ出す）。左から「62 km/h」「配送先 1.2km」「納期まで 3:10」。
    /// 前が見えるよう、低く・半透明にする。
    /// </summary>
    static CabinHud BuildCabinHud(Transform hud)
    {
        RectTransform root = UiFactory.Child("CabinHud", hud);
        UiFactory.Anchor(root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(560f, 60f));
        UiFactory.Fill(root, new Color(0.02f, 0.04f, 0.08f, 0.6f), true);
        CabinHud ch = root.gameObject.AddComponent<CabinHud>();

        Text speed = UiFactory.Label("SpeedText", root, "<size=40><b>0</b></size> km/h", 18, FontStyle.Normal, new Color(0.95f, 0.97f, 1f), TextAnchor.MiddleLeft);
        speed.supportRichText = true;
        UiFactory.AnchorOffsets(speed.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(182f, 0f));

        RectTransform bar = UiFactory.Child("Arrival", root);
        UiFactory.AnchorOffsets(bar, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(176f, 0f), new Vector2(0f, 0f));
        NaviArrivalBar nb = bar.gameObject.AddComponent<NaviArrivalBar>();
        BarText(bar, "DistanceLabel", "配送先", 4f, 60f, 16, nb.labelColor, false);
        Text dist = BarText(bar, "DistanceText", "0.0km", 62f, 104f, 26, nb.valueColor, true);
        Text timeLabel = BarText(bar, "TimeLabel", "納期まで", 172f, 78f, 16, nb.labelColor, false);
        Text time = BarText(bar, "TimeText", "0:00", 250f, 96f, 26, nb.valueColor, true);
        SerializedObject bso = new SerializedObject(nb);
        UiFactory.SetRef(bso, "distanceText", dist);
        UiFactory.SetRef(bso, "timeLabel", timeLabel);
        UiFactory.SetRef(bso, "timeText", time);
        bso.ApplyModifiedPropertiesWithoutUndo();

        SerializedObject so = new SerializedObject(ch);
        UiFactory.SetRef(so, "speedText", speed);
        UiFactory.SetRef(so, "arrival", nb);
        so.ApplyModifiedPropertiesWithoutUndo();
        root.gameObject.SetActive(false);   // 運転席の視点のときだけ DriveScene が出す
        return ch;
    }

    /// <summary>
    /// 結果画面の「車庫へ戻る」の左右に、リプレイを見る・保存、走行ダイジェスト・ショーケースのボタンが無ければ作る。作ったら true。
    /// 結果画面（ResultSheet）を作り直すと一緒に消えるので、EnsureResultSheet の後に呼ぶ。
    /// </summary>
    static bool EnsureResultButtons(DriveScene controller)
    {
        SerializedObject so = new SerializedObject(controller);
        SerializedProperty p = so.FindProperty("resultSheet");
        ResultSheetView view = p != null ? p.objectReferenceValue as ResultSheetView : null;
        if (view == null || view.extraButtons != null) return false;

        RectTransform row = UiFactory.Child("ExtraButtons", view.transform);
        Place(row, 0f, 924f, 1200f, 72f);
        if (view.backButton != null) row.SetSiblingIndex(view.backButton.transform.GetSiblingIndex());   // 演出を飛ばすボタンの下
        UnityEngine.UI.Button replay = ResultButton(row, "ReplayButton", "リプレイを見る", 0f);
        UnityEngine.UI.Button save = ResultButton(row, "SaveReplayButton", "リプレイを保存", 222f);
        UnityEngine.UI.Button digest = ResultButton(row, "DigestButton", "走行ダイジェスト", 766f);
        UnityEngine.UI.Button show = ResultButton(row, "ShowcaseButton", "ショーケース", 988f);
        UnityEventTools.AddPersistentListener(replay.onClick, controller.StartReplay);
        UnityEventTools.AddPersistentListener(save.onClick, controller.SaveReplay);
        UnityEventTools.AddPersistentListener(digest.onClick, controller.StartDigest);
        UnityEventTools.AddPersistentListener(show.onClick, controller.StartShowcase);

        view.extraButtons = row.gameObject;
        EditorUtility.SetDirty(view);
        UiFactory.SetRef(so, "replaySaveButton", save);
        so.ApplyModifiedPropertiesWithoutUndo();
        Debug.Log("[DriveSceneBuilder] 結果画面に、リプレイ・ダイジェスト・ショーケースのボタンを足しました。");
        return true;
    }

    static UnityEngine.UI.Button ResultButton(Transform row, string name, string text, float x)
    {
        UnityEngine.UI.Button b = UiFactory.Button(name, row, text, 72f, 22);
        Place((RectTransform)b.transform, x, 0f, 212f, 72f);
        return b;
    }

    /// <summary>
    /// 上の行の視点と状態（状態の後ろに画角・傾き・ぼかしを出すので広く取る）。前の版の帯も並べ直す。変えたら true。
    /// </summary>
    static bool LayoutReplayTop(Transform panel)
    {
        bool changed = false;
        changed |= PlaceTop(panel.Find("ViewText"), 230f, 290f);
        changed |= PlaceTop(panel.Find("StateText"), 530f, 570f);
        return changed;
    }

    static bool PlaceTop(Transform t, float x, float w)
    {
        RectTransform rt = t as RectTransform;
        if (rt == null) return false;
        Vector2 pos = new Vector2(x, -14f), size = new Vector2(w, 40f);
        if (rt.anchoredPosition == pos && rt.sizeDelta == size) return false;
        UiFactory.Anchor(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size);
        return true;
    }

    /// <summary>リプレイの下の帯：左に視点と時間、真ん中に再生バー、右にボタン、その下に操作説明。</summary>
    static ReplayView BuildReplayPanel(Transform canvas, DriveScene controller)
    {
        const float H = 150f;
        RectTransform panel = UiFactory.Child("ReplayPanel", canvas);
        UiFactory.AnchorOffsets(panel, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, H));
        UiFactory.Fill(panel, new Color(0.02f, 0.02f, 0.04f, 0.72f));
        ReplayView view = panel.gameObject.AddComponent<ReplayView>();

        Color accent = new Color(1f, 0.7f, 0.28f);
        Text title = UiFactory.Label("TitleText", panel, "● リプレイ", 26, FontStyle.Bold, UiFactory.Accent, TextAnchor.MiddleLeft);
        UiFactory.Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -14f), new Vector2(200f, 40f));
        Text viewText = UiFactory.Label("ViewText", panel, "視点：追走", 26, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
        Text stateText = UiFactory.Label("StateText", panel, "再生中　×1", 26, FontStyle.Bold, accent, TextAnchor.MiddleLeft);
        LayoutReplayTop(panel);
        Text timeText = UiFactory.Label("TimeText", panel, "0:00 / 0:00", 26, FontStyle.Bold, Color.white, TextAnchor.MiddleRight);
        UiFactory.Anchor(timeText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-560f, -14f), new Vector2(260f, 40f));

        // ---- 再生バー ----
        RectTransform seekRt = UiFactory.Child("Seek", panel);
        UiFactory.AnchorOffsets(seekRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(40f, -86f), new Vector2(-560f, -62f));
        UnityEngine.UI.Image bg = UiFactory.Fill(seekRt, new Color(0.16f, 0.17f, 0.24f), true);
        bg.raycastTarget = true;   // バーのどこを押しても飛べるように
        RectTransform fillArea = UiFactory.Child("FillArea", seekRt);
        UiFactory.Stretch(fillArea);
        RectTransform fill = UiFactory.Child("Fill", fillArea);
        UiFactory.Stretch(fill);
        UiFactory.Fill(fill, UiFactory.Accent, true);
        RectTransform handleArea = UiFactory.Child("HandleArea", seekRt);
        UiFactory.AnchorOffsets(handleArea, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(10f, 0f), new Vector2(-10f, 0f));
        RectTransform handle = UiFactory.Child("Handle", handleArea);
        UiFactory.Anchor(handle, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(20f, 16f));
        UnityEngine.UI.Image knob = UiFactory.Fill(handle, Color.white, true);
        knob.raycastTarget = true;
        UnityEngine.UI.Slider slider = seekRt.gameObject.AddComponent<UnityEngine.UI.Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = knob;
        slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };   // 十字キーは再生の操作に使う

        // ---- ボタン（右）----
        UnityEngine.UI.Button play = UiFactory.Button("PlayButton", panel, "一時停止", 56f, 26);
        UiFactory.Anchor((RectTransform)play.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-300f, -18f), new Vector2(220f, 56f));
        play.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
        UnityEventTools.AddPersistentListener(play.onClick, controller.ToggleReplayPlay);
        UnityEngine.UI.Button end = UiFactory.Button("EndButton", panel, "リプレイを終わる", 56f, 26);
        UiFactory.Anchor((RectTransform)end.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -18f), new Vector2(240f, 56f));
        end.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
        UnityEventTools.AddPersistentListener(end.onClick, controller.EndReplay);

        // ---- 操作説明（下）----
        Text help = UiFactory.Label("HelpText", panel, "Space：再生・一時停止", UiFactory.SmallSize, FontStyle.Normal, UiFactory.SmallColor, TextAnchor.UpperLeft);
        UiFactory.AnchorOffsets(help.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(40f, 6f), new Vector2(-40f, 56f));

        SerializedObject vs = new SerializedObject(view);
        UiFactory.SetRef(vs, "seek", slider);
        UiFactory.SetRef(vs, "timeText", timeText);
        UiFactory.SetRef(vs, "stateText", stateText);
        UiFactory.SetRef(vs, "viewText", viewText);
        UiFactory.SetRef(vs, "helpText", help);
        UiFactory.SetRef(vs, "playLabel", play.GetComponentInChildren<Text>());
        vs.ApplyModifiedPropertiesWithoutUndo();

        panel.gameObject.SetActive(false);   // 再生中だけ DriveScene が出す
        return view;
    }

    static bool EnsureMirrorShape(GameObject canvasGo)
    {
        Vector2 frameSize = MirrorView + new Vector2(18f, 18f);   // Framed の縁の分
        bool changed = false;
        foreach (string n in new[] { "HUD/LeftMirror", "HUD/RightMirror" })
        {
            RectTransform rt = canvasGo.transform.Find(n) as RectTransform;
            if (rt == null || (rt.sizeDelta == frameSize && Mathf.Approximately(rt.anchoredPosition.y, MirrorY))) continue;
            rt.sizeDelta = frameSize;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, MirrorY);
            changed = true;
        }
        RectTransform help = canvasGo.transform.Find("HUD/HelpText") as RectTransform;
        if (help != null && !Mathf.Approximately(help.anchoredPosition.y, HelpY))
        {
            help.anchoredPosition = new Vector2(help.anchoredPosition.x, HelpY);
            changed = true;
        }
        if (changed) Debug.Log("[DriveSceneBuilder] サイドミラーを縦長（" + MirrorView.x + "×" + MirrorView.y + "）にして下へ寄せ、操作説明を右ミラーの上へ動かしました。");
        return changed;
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
