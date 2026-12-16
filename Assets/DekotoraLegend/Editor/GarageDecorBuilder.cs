// 車庫（Garage シーン）の作り込みを、エディターでシーンに置いて保存する（エディタ専用）
// ・「シーンツール → 車庫 → 作り込みを置く」で Garage.unity を開き、ルート「GarageDecor」の下に
//   一台分の建物（GarageInterior）・外の前庭と道路と街並み（GarageExterior）・小物（GarageProps）・空気感（GarageAtmosphere）・
//   照明と映り込み（GarageLighting）を置いて保存する。空は夜の空（環境プリセット Garage_Night。無ければ Night から作る）
// ・ゲーム中には作らない（車庫を開くたびに作ると重いため）。ゲーム中は GarageWeatherFX が拠点の今夜の天気に合わせて
//   雨・雪を降らせ、地面を濡らし、水たまりと雨音を出し入れする
// ・作った絵（PNG）・材質・メッシュ・雨音（WAV）・映り込みの画像（EXR）は Assets/DekotoraLegend/Materials/Garage/Decor に保存する
// ・もう一度実行すると、GarageDecor と Decor フォルダを消して作り直す（ここに手で加えた変更は消える）
// ・置いた物は静的（まとめて描く・映り込みに写る）にする。映り込みはエディターで写して画像にする（トラックは入らない）
using System.Collections.Generic;
using System.IO;
using DekotoraLegend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GarageDecorBuilder
{
    const string RootName = "GarageDecor";
    const string PresetFolder = "Assets/DekotoraLegend/Data/Resources/Environments";
    const string NightPresetId = "Garage_Night";
    const string Folder = "Assets/DekotoraLegend/Materials/Garage/Decor";
    static readonly string[] TexProps = { "_BaseMap", "_MainTex", "_BumpMap", "_EmissionMap", "_DetailAlbedoMap" };

    [DekoTool(DekoToolKind.Scene, "車庫", "作り込みを置く", 32, "工具や棚などの置き物（GarageDecor の下）を置き直す", Scene = "Garage")]
    public static void BuildFromMenu()
    {
        Scene scene;
        if (!UiFactory.OpenSceneForEdit(GameScenes.Garage, out scene)) return;
        try
        {
            EditorUtility.DisplayProgressBar("車庫の作り込み", "作っています…", 0.1f);
            Build(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[GarageDecorBuilder] 車庫の作り込みを置いて保存しました。");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    /// <summary>作り込み（GarageDecor）がもう置いてあるか。</summary>
    public static bool Has(Scene scene) { return UiFactory.FindRoot(scene, RootName) != null; }

    /// <summary>作り込みを置き直す（前のものは消す）。保存は呼ぶ側で。</summary>
    public static void Build(Scene scene)
    {
        // 前に置いたものと、作ったアセットを消す
        GameObject old = UiFactory.FindRoot(scene, RootName);
        if (old != null) Object.DestroyImmediate(old);
        if (AssetDatabase.IsValidFolder(Folder)) AssetDatabase.DeleteAsset(Folder);
        UiFactory.EnsureFolder(Folder);
        Prim.ClearCache();

        AudioClip rain = SaveRainClip();

        GameObject rootGo = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(rootGo, scene);
        Transform root = rootGo.transform;
        GarageInterior.Build(root);
        Renderer[] wet;
        Light moon;
        GarageExterior.Build(root, out wet, out moon);
        GarageProps.Build(root);
        GarageAtmosphere.Build(root, rain);
        GarageWeatherFX fx = root.GetComponentInChildren<GarageWeatherFX>(true);
        if (fx != null) fx.wet = wet;
        ReflectionProbe probe = GarageLighting.Build(root);
        UseNightSky(scene, moon);

        EditorUtility.DisplayProgressBar("車庫の作り込み", "絵・材質を保存しています…", 0.4f);
        SaveAssets(root, Folder);
        MarkStatic(root);
        MarkBuildingStatic(scene, "GarageBuilding");

        EditorUtility.DisplayProgressBar("車庫の作り込み", "映り込みを写しています…", 0.8f);
        BakeProbe(probe, Folder + "/GarageReflection.exr");
    }

    // ---------------------------------------------------------------------
    /// <summary>
    /// 外が見えるので、空は夜の空にする：環境プリセット Garage_Night（無ければ Night を写して、車庫の中が暗くなりすぎない
    /// 程度に明るさを足して作る。あれば手で直した値を残す）をシーンの環境にかけ、月明かりのライトをつなぐ。
    /// </summary>
    static void UseNightSky(Scene scene, Light moon)
    {
        string path = PresetFolder + "/" + NightPresetId + ".asset";
        EnvironmentPreset preset = AssetDatabase.LoadAssetAtPath<EnvironmentPreset>(path);
        if (preset == null)
        {
            EnvironmentPreset night = AssetDatabase.LoadAssetAtPath<EnvironmentPreset>(PresetFolder + "/" + EnvironmentCatalog.Night + ".asset");
            if (night == null)
            {
                Debug.LogWarning("[GarageDecorBuilder] 環境プリセット Night がありません。「データツール → 標準アセット → 環境プリセット」で作ってから、もう一度置いてください。");
                return;
            }
            preset = Object.Instantiate(night);
            preset.displayName = "車庫（夜・外が見える）";
            preset.ambientSky = new Color(0.075f, 0.08f, 0.105f);
            preset.ambientEquator = new Color(0.06f, 0.065f, 0.085f);
            preset.ambientGround = new Color(0.04f, 0.04f, 0.045f);
            preset.fogStart = 30f;
            preset.fogEnd = 420f;
            AssetDatabase.CreateAsset(preset, path);
            AssetDatabase.SaveAssets();
            EnvironmentCatalog.Reload();
        }
        GameObject envGo = UiFactory.FindRoot(scene, "Environment");
        SceneEnvironment env = envGo != null ? envGo.GetComponent<SceneEnvironment>() : null;
        if (env == null)
        {
            Debug.LogWarning("[GarageDecorBuilder] シーンに Environment がありません。「シーンツール → 車庫 → UI を作る」のあとで、もう一度置いてください。");
            return;
        }
        env.source = SceneEnvironment.Source.Fixed;
        env.preset = preset;
        env.sun = moon;
        EditorUtility.SetDirty(env);
    }

    // ---------------------------------------------------------------------
    /// <summary>作った絵・メッシュ・材質をアセットに保存し、シーンの物から保存したものを指すようにする。</summary>
    internal static void SaveAssets(Transform root, string folder)
    {
        Dictionary<Texture, Texture> texMap = new Dictionary<Texture, Texture>();
        Dictionary<Material, Material> matDone = new Dictionary<Material, Material>();
        HashSet<string> used = new HashSet<string>();

        foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh m = mf.sharedMesh;
            if (m == null || EditorUtility.IsPersistent(m)) continue;
            AssetDatabase.CreateAsset(m, Unique(used, folder, m.name, "mesh", ".asset"));
        }

        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null || EditorUtility.IsPersistent(m) || matDone.ContainsKey(m)) continue;
                foreach (string p in TexProps)
                {
                    if (!m.HasProperty(p)) continue;
                    Texture t = m.GetTexture(p);
                    if (t == null || EditorUtility.IsPersistent(t)) continue;
                    Texture saved;
                    if (!texMap.TryGetValue(t, out saved))
                    {
                        saved = SaveTexture(t as Texture2D, used, folder);
                        texMap[t] = saved;
                    }
                    if (saved != null) m.SetTexture(p, saved);
                }
                // 光る材質：GI の印が「光らない」（EmissiveIsBlack）のままだと、保存したときに URP が _EMISSION を外してしまう
                if (m.IsKeywordEnabled("_EMISSION")) m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                AssetDatabase.CreateAsset(m, Unique(used, folder, r.gameObject.name, "mat", ".mat"));
                matDone[m] = m;
            }
        }
        AssetDatabase.SaveAssets();
    }

    /// <summary>絵を PNG にして取り込む（名前が _n で終わるものは法線マップとして取り込む）。</summary>
    static Texture SaveTexture(Texture2D t, HashSet<string> used, string folder)
    {
        if (t == null) return null;
        string path = Unique(used, folder, t.name, "tex", ".png");
        File.WriteAllBytes(path, t.EncodeToPNG());
        AssetDatabase.ImportAsset(path);
        TextureImporter imp = (TextureImporter)AssetImporter.GetAtPath(path);
        bool normal = t.name.EndsWith("_n");
        imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        imp.sRGBTexture = !normal;
        imp.alphaSource = TextureImporterAlphaSource.FromInput;
        imp.wrapMode = t.wrapMode;
        imp.filterMode = FilterMode.Trilinear;
        imp.anisoLevel = 8;
        imp.mipmapEnabled = true;
        imp.maxTextureSize = Mathf.Max(t.width, 256);
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>雨音を WAV にして取り込む。</summary>
    static AudioClip SaveRainClip()
    {
        AudioClip c = RainFX.MakeRainClip();
        float[] d = new float[c.samples * c.channels];
        c.GetData(d, 0);
        string path = Folder + "/GarageRain.wav";
        using (BinaryWriter w = new BinaryWriter(File.Create(path)))
        {
            int bytes = d.Length * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
            w.Write((short)1); w.Write((short)c.channels); w.Write(c.frequency);
            w.Write(c.frequency * c.channels * 2); w.Write((short)(c.channels * 2)); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (float f in d) w.Write((short)Mathf.RoundToInt(Mathf.Clamp(f, -1f, 1f) * 32767f));
        }
        Object.DestroyImmediate(c);
        AssetDatabase.ImportAsset(path);
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }

    static string Unique(HashSet<string> used, string folder, string name, string fallback, string ext)
    {
        string b = string.IsNullOrEmpty(name) ? fallback : name;
        foreach (char ch in Path.GetInvalidFileNameChars()) b = b.Replace(ch, '_');
        string n = b;
        for (int i = 1; used.Contains(n.ToLowerInvariant()); i++) n = b + "_" + i;
        used.Add(n.ToLowerInvariant());
        return folder + "/" + n + ext;
    }

    // ---------------------------------------------------------------------
    /// <summary>形のある物を静的にする（まとめて描く・映り込みに写る）。光の筋・ほこり・水たまりは映り込みには入れない。</summary>
    internal static void MarkStatic(Transform root)
    {
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            string n = r.gameObject.name;
            bool air = n == "GarageShafts" || n == "GPuddle";
            StaticEditorFlags f = StaticEditorFlags.BatchingStatic;
            if (!air && r.enabled) f |= StaticEditorFlags.ReflectionProbeStatic;
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, f);
        }
    }

    /// <summary>シーンに前からある建物（GarageBuilding・ShopBuilding）も映り込みに写るようにする。</summary>
    internal static void MarkBuildingStatic(Scene scene, string buildingName)
    {
        GameObject b = UiFactory.FindRoot(scene, buildingName);
        if (b == null) return;
        foreach (MeshRenderer r in b.GetComponentsInChildren<MeshRenderer>(true))
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, GameObjectUtility.GetStaticEditorFlags(r.gameObject) | StaticEditorFlags.ReflectionProbeStatic);
    }

    /// <summary>映り込みを写して EXR に保存し、反射プローブに付ける。</summary>
    internal static void BakeProbe(ReflectionProbe probe, string path)
    {
        if (probe == null) return;
        // 写すあいだは、まわりの映り込み（シーンに残っている前の空。明るい水色）を消す。
        // 消さないと、つやのある床や壁に空が映った状態で写り、ゲーム中の床が白っぽい水色になる
        float keep = RenderSettings.reflectionIntensity;
        RenderSettings.reflectionIntensity = 0f;
        bool ok;
        try { ok = UnityEditor.Lightmapping.BakeReflectionProbe(probe, path); }
        finally { RenderSettings.reflectionIntensity = keep; }
        if (!ok)
        {
            Debug.LogWarning("[GarageDecorBuilder] 映り込みを写せませんでした。");
            return;
        }
        AssetDatabase.ImportAsset(path);
        probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
        SavePreview(path);
    }

    /// <summary>調査用：写した映り込みの 6 面を横に並べた PNG を RoadData/compare/（名前）_preview.png に書き出す。</summary>
    static void SavePreview(string path)
    {
        TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp == null) return;
        bool readable = imp.isReadable;
        TextureImporterCompression comp = imp.textureCompression;
        imp.isReadable = true;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.SaveAndReimport();
        try
        {
            Cubemap cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (cube == null) return;
            int n = Mathf.Min(cube.width, 256);
            int step = cube.width / n;
            Texture2D strip = new Texture2D(n * 6, n, TextureFormat.RGB24, false);
            CubemapFace[] faces = { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ };
            for (int f = 0; f < 6; f++)
            {
                Color[] px = cube.GetPixels(faces[f]);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        Color c = px[(cube.width - 1 - y * step) * cube.width + x * step];
                        c = new Color(c.r / (1f + c.r), c.g / (1f + c.g), c.b / (1f + c.b));
                        strip.SetPixel(f * n + x, y, new Color(Mathf.Pow(c.r, 1f / 2.2f), Mathf.Pow(c.g, 1f / 2.2f), Mathf.Pow(c.b, 1f / 2.2f)));
                    }
            }
            string dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "RoadData", "compare");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, Path.GetFileNameWithoutExtension(path) + "_preview.png"), strip.EncodeToPNG());
            Object.DestroyImmediate(strip);
        }
        finally
        {
            imp.isReadable = readable;
            imp.textureCompression = comp;
            imp.SaveAndReimport();
        }
    }
}
