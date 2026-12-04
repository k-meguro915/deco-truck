// 町の走行（Drive_Town シーン）のカメラ・月明かり・月・画面（uGUI）を置く（エディタ専用）
// ・メニュー「デコトラ・レジェンド → 走行（町）の UI を作る」で Drive_Town.unity を開いて作り、保存する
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
    const float MeterScale = 0.8f;     // 計器盤の縮尺（画面では 784×264）
    static readonly Vector2 MetersSize = new Vector2(980f, 330f);   // 計器盤の大きさ（縮尺 1 のとき）。変えたら、メニューで古い計器盤が作り直される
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
            if (EnsureMeters(canvasGo, controller)) changed = true;
            else Debug.Log("[DriveSceneBuilder] " + CanvasName + " はもうあります（作り直しません）。");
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
        UiFactory.Anchor(info, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(470f, InfoHeight));
        info.GetComponent<UnityEngine.UI.VerticalLayoutGroup>().padding = new RectOffset(22, 22, 14, 14);
        // 速度・燃料・ウインカー・納期・配送先までの距離は、下の中央の計器盤（BuildMeters）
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
            if (((RectTransform)current.transform).sizeDelta == MetersSize) return false;   // 今の並び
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
    ///   左に大きいタコメーター、右に大きい速度計、間の上にウインカーと警告灯、その下に小さい計器（燃料・水温・エアー圧）、
    ///   いちばん下に表示画面（配送先までの距離・納期までの残り）。
    /// 中は縮尺 1 の大きさで組み、計器盤ごと MeterScale 倍にする（大きさは Meters の Scale で変えられる）。
    /// 追従視点のカメラ（ChaseCamera）は、トラックが計器盤より上に映るように構えてある。
    /// </summary>
    static DriveMeters BuildMeters(Transform hud)
    {
        RectTransform root = UiFactory.Child("Meters", hud);
        UiFactory.Anchor(root, BottomCenter, BottomCenter, BottomCenter, new Vector2(0f, 6f), MetersSize);
        root.localScale = new Vector3(MeterScale, MeterScale, 1f);
        DriveMeters meters = root.gameObject.AddComponent<DriveMeters>();
        Color numeral = new Color(0.95f, 0.95f, 0.92f);

        // ---- メーターフード（メッキの縁と、暗い盤）----
        UiFactory.Fill(root, new Color(0.72f, 0.74f, 0.8f, 0.95f), true);
        RectTransform face = UiFactory.Child("Face", root);
        UiFactory.Stretch(face);
        face.offsetMin = new Vector2(6f, 6f);
        face.offsetMax = new Vector2(-6f, -6f);
        UiFactory.Fill(face, new Color(0.025f, 0.03f, 0.045f, 0.9f), true);

        // ---- タコメーター（左。0〜35 ×100 回転、500 ごとに数字、100 ごとに目盛り、2800 から赤）----
        GaugeDial tachDial = Dial(root, "TachGauge", new Vector2(175f, 160f), 300f, -135f, 270f);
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
        GaugeDial speedDial = Dial(root, "SpeedGauge", new Vector2(805f, 160f), 300f, -135f, 270f);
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
        UiFactory.Anchor(left.rectTransform, Vector2.zero, Vector2.zero, Center, new Vector2(362f, 292f), new Vector2(50f, 44f));
        Text right = UiFactory.Label("RightArrow", root, "▶", 38, FontStyle.Bold, meters.arrowOff);
        UiFactory.Anchor(right.rectTransform, Vector2.zero, Vector2.zero, Center, new Vector2(618f, 292f), new Vector2(50f, 44f));
        Text fuelLamp = Lamp(root, "FuelLamp", "給油", new Vector2(430f, 292f), meters.lampOff);
        Text parkLamp = Lamp(root, "ParkLamp", "駐車", new Vector2(490f, 292f), meters.lampOff);
        Text exhaustLamp = Lamp(root, "ExhaustLamp", "排気", new Vector2(550f, 292f), meters.lampOff);

        // ---- 間：小さい計器（燃料・水温・エアー圧。上半分の弧）----
        AnalogGauge fuel = SmallGauge(root, "FuelGauge", new Vector2(385f, 195f), "燃料", "E", "F", 0f, 1f, 0f, 0.125f, 2f, numeral);
        AnalogGauge water = SmallGauge(root, "WaterGauge", new Vector2(490f, 195f), "水温", "C", "H", 0f, 1f, 0.85f, 1f, 1.5f, numeral);
        AnalogGauge air = SmallGauge(root, "AirGauge", new Vector2(595f, 195f), "エアー", "0", "10", 0f, DriveMeters.AirMax, 0f, 0.4f, 4f, numeral);

        // ---- 間の下：表示画面（配送先までの距離・納期までの残り）----
        RectTransform display = UiFactory.Child("Display", root);
        UiFactory.Anchor(display, Vector2.zero, Vector2.zero, Center, new Vector2(490f, 68f), new Vector2(270f, 88f));
        UiFactory.Fill(display, new Color(0.015f, 0.05f, 0.035f, 0.95f), true);
        Text displayText = UiFactory.Label("Text", display, "配送先　0.0km\n納期まで　0:00", 21, FontStyle.Bold, new Color(0.55f, 1f, 0.7f));
        displayText.lineSpacing = 1.1f;
        UiFactory.Stretch(displayText.rectTransform);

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
        UiFactory.SetRef(so, "displayText", displayText);
        so.ApplyModifiedPropertiesWithoutUndo();
        return meters;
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
    static Text Lamp(RectTransform parent, string name, string text, Vector2 center, Color off)
    {
        RectTransform box = UiFactory.Child(name, parent);
        UiFactory.Anchor(box, Vector2.zero, Vector2.zero, Center, center, new Vector2(54f, 30f));
        UiFactory.Fill(box, new Color(0f, 0f, 0f, 0.6f), true);
        Text t = UiFactory.Label("Text", box, text, 16, FontStyle.Bold, off);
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
