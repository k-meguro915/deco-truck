// 環境プリセットの標準アセットを作る（エディタ専用）
// ・プリセット：Assets/DekotoraLegend/Data/Resources/Environments/<ID>.asset（EnvironmentDefaults の値）
// ・空の材質：Assets/DekotoraLegend/Data/Environments/Sky/DekoSky_<ID>.mat（朝・昼・夕方・夜・夜の商店街・港。Dekotora/Sky）
// ・画面の仕上げ：Assets/DekotoraLegend/Data/Environments/Post/Post_Night・Post_Twilight・Post_Day.asset（URP の VolumeProfile）
//   値は走行シーンの仕上げ（NightVisuals）と同じ。カメラを回す画面でも使うので、動きのブレは入れない
// ・プリセットが1つも無いときは、エディタを開いたときに自動で作る
// ・「データツール → 標準アセット → 環境プリセット」で、足りないものだけ作る（既存は上書きしない）
// ・古い版のアセット（dataVersion が古い）には、あとから増えた値（昼の明るさ・遠くの霧）だけを標準の値で足す
// ・SceneEnvironment を置くとき（車庫・ショップのシーンを作るとき）にも、足りなければ作る
using System.IO;
using DekotoraLegend;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[InitializeOnLoad]
public static class EnvironmentAssetGenerator
{
    const string PresetFolder = "Assets/DekotoraLegend/Data/Resources/" + EnvironmentCatalog.ResourceFolder;
    const string SkyFolder = "Assets/DekotoraLegend/Data/Environments/Sky";
    const string PostFolder = "Assets/DekotoraLegend/Data/Environments/Post";

    static EnvironmentAssetGenerator()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.FindAssets("t:" + nameof(EnvironmentPreset), new[] { "Assets" }).Length == 0) Generate();
            else UpgradeExisting();
        };
    }

    [DekoTool(DekoToolKind.Data, "標準アセット", "環境プリセット", 11, "足りない環境プリセットだけ作る（あるものは上書きしない）")]
    public static void Generate()
    {
        UiFactory.EnsureFolder(PresetFolder);
        int made = 0, upgraded = 0;
        foreach (EnvironmentPreset p in EnvironmentDefaults.Create())
        {
            string path = PresetFolder + "/" + p.name + ".asset";
            if (File.Exists(path))
            {
                if (Upgrade(AssetDatabase.LoadAssetAtPath<EnvironmentPreset>(path), p)) upgraded++;
                Object.DestroyImmediate(p);
                continue;
            }
            p.skybox = SkyFor(p.name);
            p.post = PostFor(p.name);
            AssetDatabase.CreateAsset(p, path);
            made++;
        }
        AssetDatabase.SaveAssets();
        EnvironmentCatalog.Reload();
        if (made > 0) Debug.Log("[EnvironmentAssetGenerator] 環境プリセットを " + made + " 個作りました（" + PresetFolder + "）");
        if (upgraded > 0) Debug.Log("[EnvironmentAssetGenerator] 古い環境プリセット " + upgraded + " 個に、新しい値（昼の明るさ・遠くの霧・夜空・街灯の色）を足しました");
    }

    /// <summary>標準のプリセットのうち、古い版のアセットだけに新しい値を足す（足りないアセットは作らない）。</summary>
    static void UpgradeExisting()
    {
        int upgraded = 0;
        foreach (EnvironmentPreset p in EnvironmentDefaults.Create())
        {
            if (Upgrade(AssetDatabase.LoadAssetAtPath<EnvironmentPreset>(PresetFolder + "/" + p.name + ".asset"), p)) upgraded++;
            Object.DestroyImmediate(p);
        }
        if (upgraded == 0) return;
        AssetDatabase.SaveAssets();
        EnvironmentCatalog.Reload();
        Debug.Log("[EnvironmentAssetGenerator] 古い環境プリセット " + upgraded + " 個に、新しい値（昼の明るさ・遠くの霧・夜空・街灯の色）を足しました");
    }

    /// <summary>古い版のアセットに、あとから増えた値を標準の値で足す（ほかの値は触らない）。足したら true。</summary>
    static bool Upgrade(EnvironmentPreset asset, EnvironmentPreset defaults)
    {
        if (asset == null || asset.dataVersion >= EnvironmentPreset.CurrentDataVersion) return false;
        if (asset.dataVersion < 2 && Shader.Find("Dekotora/Sky") == null) return false;   // 空のシェーダーがまだ読み込まれていない（次に開いたときに足す）
        if (asset.dataVersion < 1)
        {
            asset.daylight = defaults.daylight;
            asset.fogStartFar = defaults.fogStartFar;
            asset.fogEndFar = defaults.fogEndFar;
        }
        if (asset.dataVersion < 2)
        {
            // 空：前の標準の空（Skybox/Procedural の Sky_<ID>）か、空なし（夜）のままなら、Dekotora/Sky の空にする（手で選んだ空は残す）
            Material sky = asset.skybox;
            bool standard = sky == null || (sky.shader != null && sky.shader.name == "Skybox/Procedural" && sky.name == "Sky_" + asset.name);
            if (standard)
            {
                Material deko = SkyFor(asset.name);
                if (deko != null) asset.skybox = deko;
            }
            asset.streetLightColor = defaults.streetLightColor;
            asset.streetLightTint = defaults.streetLightTint;
        }
        asset.dataVersion = EnvironmentPreset.CurrentDataVersion;
        EditorUtility.SetDirty(asset);
        return true;
    }

    /// <summary>ID のプリセットのアセット（無ければ標準のアセットを作ってから探す）。</summary>
    public static EnvironmentPreset Load(string id)
    {
        string path = PresetFolder + "/" + id + ".asset";
        EnvironmentPreset p = AssetDatabase.LoadAssetAtPath<EnvironmentPreset>(path);
        if (p != null) return p;
        Generate();
        return AssetDatabase.LoadAssetAtPath<EnvironmentPreset>(path);
    }

    // =====================================================================
    // 空の材質（Dekotora/Sky。朝・昼・夕方・夜と、夜の商店街・港。屋内には無い）
    // =====================================================================
    static Material SkyFor(string id)
    {
        switch (id)
        {
            case EnvironmentCatalog.Morning:
                return Sky(id, new Color(0.36f, 0.52f, 0.78f), new Color(0.86f, 0.8f, 0.74f), new Color(0.42f, 0.4f, 0.38f), 0.55f,
                    new Color(0.18f, 0.1f, 0.05f), 0.08f, 18f, 0.03f, 0.7f, 0f);
            case EnvironmentCatalog.Day:
                return Sky(id, new Color(0.24f, 0.45f, 0.86f), new Color(0.72f, 0.8f, 0.9f), new Color(0.4f, 0.4f, 0.38f), 0.6f,
                    Color.black, 0.1f, 22f, 0.028f, 0.45f, 0f);
            case EnvironmentCatalog.Evening:
                return Sky(id, new Color(0.2f, 0.24f, 0.45f), new Color(1f, 0.56f, 0.32f), new Color(0.3f, 0.25f, 0.24f), 0.45f,
                    new Color(0.45f, 0.16f, 0.06f), 0.1f, 16f, 0.035f, 1.1f, 0.3f);
            case EnvironmentCatalog.Night:
                // 月は走行シーンの月のオブジェクトが出るので、空には描かない。地平に街明かりの照り返し
                return Sky(id, new Color(0.008f, 0.01f, 0.028f), new Color(0.045f, 0.055f, 0.1f), new Color(0.02f, 0.02f, 0.03f), 0.5f,
                    new Color(0.12f, 0.07f, 0.04f), 0.08f, 0f, 0.02f, 0f, 2.2f);
            case EnvironmentCatalog.NightShotengai:
                // 商店街：暖かい街明かりが強く、星は少なめ。空に小さな月
                return Sky(id, new Color(0.012f, 0.01f, 0.025f), new Color(0.07f, 0.05f, 0.08f), new Color(0.02f, 0.02f, 0.03f), 0.5f,
                    new Color(0.2f, 0.09f, 0.05f), 0.1f, 14f, 0.012f, 0.25f, 1.0f);
            case EnvironmentCatalog.NightPort:
                // 港：海の上は暗く、星が多い。空に小さな月
                return Sky(id, new Color(0.006f, 0.012f, 0.03f), new Color(0.04f, 0.07f, 0.12f), new Color(0.015f, 0.02f, 0.035f), 0.5f,
                    new Color(0.06f, 0.08f, 0.12f), 0.06f, 14f, 0.012f, 0.25f, 2.6f);
            default: return null;   // 屋内は色で塗りつぶす
        }
    }

    static Material Sky(string id, Color zenith, Color horizon, Color ground, float sharpness,
        Color horizonGlow, float glowHeight, float sunDisk, float sunSize, float sunGlow, float stars)
    {
        string path = SkyFolder + "/DekoSky_" + id + ".mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        Shader s = Shader.Find("Dekotora/Sky");
        if (s == null) { Debug.LogWarning("[EnvironmentAssetGenerator] Dekotora/Sky シェーダーが見つかりません。"); return null; }
        UiFactory.EnsureFolder(SkyFolder);
        Material m = new Material(s);
        m.SetColor("_ZenithColor", zenith);
        m.SetColor("_HorizonColor", horizon);
        m.SetColor("_GroundColor", ground);
        m.SetFloat("_HorizonSharpness", sharpness);
        m.SetColor("_HorizonGlowColor", horizonGlow);
        m.SetFloat("_HorizonGlowHeight", glowHeight);
        m.SetFloat("_SunDisk", sunDisk);
        m.SetFloat("_SunSize", sunSize);
        m.SetFloat("_SunGlow", sunGlow);
        m.SetFloat("_StarIntensity", stars);
        m.SetFloat("_Exposure", 1f);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // =====================================================================
    // 画面の仕上げ（NightVisuals の値。day：0 夜〜1 昼）
    // =====================================================================
    static VolumeProfile PostFor(string id)
    {
        switch (id)
        {
            case EnvironmentCatalog.Day: return Post("Post_Day", 1f);
            case EnvironmentCatalog.Morning:
            case EnvironmentCatalog.Evening: return Post("Post_Twilight", 0.6f);
            // 走る夜：電飾が際立つよう、景色を持ち上げず（露出控えめ）、コントラスト強め・色は少し抑える。
            // アセット（Post_NightDrive）は Post_Night を元に手で作ったもの。無いときだけ夜の値で作る
            case EnvironmentCatalog.Night:
            case EnvironmentCatalog.NightPort:
            case EnvironmentCatalog.NightShotengai: return Post("Post_NightDrive", 0f);
            default: return Post("Post_Night", 0f);   // ガレージの夜・屋内・タイトル
        }
    }

    static VolumeProfile Post(string name, float day)
    {
        string path = PostFolder + "/" + name + ".asset";
        VolumeProfile existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (existing != null) return existing;
        UiFactory.EnsureFolder(PostFolder);

        VolumeProfile p = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(p, path);

        Bloom bloom = Add<Bloom>(p);
        bloom.threshold.Override(Mathf.Lerp(1.05f, 1.35f, day));
        bloom.intensity.Override(Mathf.Lerp(1.15f, 0.35f, day));
        bloom.scatter.Override(0.72f);
        bloom.highQualityFiltering.Override(true);
        bloom.tint.Override(new Color(1f, 0.93f, 0.86f));
        bloom.dirtTexture.Override(LensDirt());
        bloom.dirtIntensity.Override(Mathf.Lerp(2.2f, 0.4f, day));

        Add<Tonemapping>(p).mode.Override(TonemappingMode.ACES);

        ColorAdjustments ca = Add<ColorAdjustments>(p);
        ca.postExposure.Override(Mathf.Lerp(0.45f, 0.15f, day));
        ca.contrast.Override(Mathf.Lerp(12f, 8f, day));
        ca.saturation.Override(Mathf.Lerp(12f, 4f, day));

        WhiteBalance wb = Add<WhiteBalance>(p);
        wb.temperature.Override(Mathf.Lerp(-8f, 2f, day));
        wb.tint.Override(Mathf.Lerp(3f, 0f, day));

        ShadowsMidtonesHighlights smh = Add<ShadowsMidtonesHighlights>(p);
        smh.shadows.Override(Vector4.Lerp(new Vector4(0.92f, 0.96f, 1.12f, 0f), new Vector4(1f, 1f, 1.03f, 0f), day));
        smh.highlights.Override(Vector4.Lerp(new Vector4(1.06f, 1.0f, 0.94f, 0f), new Vector4(1.02f, 1.0f, 0.98f, 0f), day));

        Vignette vg = Add<Vignette>(p);
        vg.intensity.Override(Mathf.Lerp(0.3f, 0.18f, day));
        vg.smoothness.Override(0.45f);

        FilmGrain fg = Add<FilmGrain>(p);
        fg.type.Override(FilmGrainLookup.Thin1);
        fg.intensity.Override(0.05f);
        fg.response.Override(0.85f);

        EditorUtility.SetDirty(p);
        AssetDatabase.SaveAssets();
        return p;
    }

    /// <summary>VolumeProfile に効果を足し、アセットの中に保存する（使う値だけ上書きのチェックを入れる）。</summary>
    static T Add<T>(VolumeProfile p) where T : VolumeComponent
    {
        T c = p.Add<T>(false);
        c.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(c, p);
        return c;
    }

    static Texture2D LensDirt()
    {
        string path = PostFolder + "/LensDirt.asset";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;
        Texture2D t = NightVisuals.MakeLensDirt();
        t.name = "LensDirt";
        AssetDatabase.CreateAsset(t, path);
        return t;
    }

    // =====================================================================
    // シーンに SceneEnvironment を置く（車庫・ショップのエディタ部品から呼ぶ）
    // =====================================================================
    /// <summary>
    /// シーンに「Environment」（SceneEnvironment と、画面の仕上げの Volume）を置き、プリセットをかけて見え方を合わせる。
    /// すでにあれば、空いている欄（カメラ・太陽・月・プリセット）だけを埋める（source は新しく置いたときだけ入れる）。
    /// source が PlayerTime のシーン（走行）は、エディタでは presetId のプリセットで見え方を合わせる。
    /// </summary>
    public static SceneEnvironment EnsureSceneEnvironment(UnityEngine.SceneManagement.Scene scene, Camera cam, Light sun, string presetId,
        GameObject moon = null, SceneEnvironment.Source source = SceneEnvironment.Source.Fixed)
    {
        GameObject go = UiFactory.FindRoot(scene, "Environment");
        if (go == null)
        {
            go = new GameObject("Environment");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
        }
        SceneEnvironment env = go.GetComponent<SceneEnvironment>();
        if (env == null)
        {
            env = go.AddComponent<SceneEnvironment>();
            env.source = source;
        }
        if (env.moon == null) env.moon = moon;
        if (env.post == null)
        {
            GameObject v = new GameObject("EnvironmentPost");
            v.transform.SetParent(go.transform, false);
            env.post = v.AddComponent<Volume>();
            env.post.isGlobal = true;
            env.post.priority = 100f;
        }
        if (env.cam == null) env.cam = cam;
        if (env.sun == null) env.sun = sun;
        if (env.preset == null) env.preset = Load(presetId);

        // エディタでも見え方が合うよう、このシーンの環境の設定にかけておく（シーンを「アクティブ」にして書き込む）
        PreviewInScene(env);
        EditorUtility.SetDirty(env);
        return env;
    }

    /// <summary>SceneEnvironment のはじめのプリセットを、そのシーンにかける（エディタで見え方を確かめる）。</summary>
    public static void PreviewInScene(SceneEnvironment env)
    {
        UnityEngine.SceneManagement.Scene scene = env.gameObject.scene;
        UnityEngine.SceneManagement.Scene prev = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.IsValid() && scene.isLoaded) UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
        env.Apply(env.StartPreset);
        if (prev.IsValid() && prev.isLoaded) UnityEngine.SceneManagement.SceneManager.SetActiveScene(prev);
        if (env.cam != null) EditorUtility.SetDirty(env.cam);
        if (env.sun != null) EditorUtility.SetDirty(env.sun);
        if (env.post != null) EditorUtility.SetDirty(env.post);
        if (scene.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
    }
}

/// <summary>SceneEnvironment のインスペクターに「このプリセットをシーンにかける」ボタンを足す。</summary>
[CustomEditor(typeof(SceneEnvironment))]
public class SceneEnvironmentEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();
        SceneEnvironment env = (SceneEnvironment)target;
        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            if (GUILayout.Button("このプリセットをシーンにかける（見た目の確認）"))
                EnvironmentAssetGenerator.PreviewInScene(env);
        }
        EditorGUILayout.HelpBox(
            "再生すると、はじめのプリセットが自動でかかります。ここではエディタで見え方を確かめるために、シーンの環境の設定（空・光・霧）と画面の仕上げに書き込みます。"
            + "映り込みの絵（空・夜の街明かり）は再生中だけ作られます。",
            MessageType.None);
    }
}
