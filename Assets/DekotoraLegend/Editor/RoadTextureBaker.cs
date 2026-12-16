// 道路の絵を前もって画像に書き出す（エディタ専用）
// ・「素材ツール → 道路の絵 → 道路の絵を書き出す」で、BakedTextures.Roads の全部を
//   Resources/BakedTextures/road_名前.png（色。a = 艶）・_e.png（夜の白線の光）・_n.png（凹凸）に書き出す（上書き）
// ・画像が足りないときは、エディタを開いたときに足りない分だけ書き出す
// ・走行画面ではこの画像を読むだけになるので、道路の絵を作る時間（1 枚 1.5 秒ほど）がかからない
using System.IO;
using DekotoraLegend;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class RoadTextureBaker
{
    const string Folder = "Assets/DekotoraLegend/Resources/" + BakedTextures.Folder;

    static RoadTextureBaker()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (Missing() > 0) Bake(false);
        };
    }

    [DekoTool(DekoToolKind.Asset, "道路の絵", "道路の絵を書き出す", 10, "道路の絵を全部書き出す（ゲームの起動が速くなる）")]
    static void BakeAll() { Bake(true); }

    static string FilePath(BakedTextures.RoadSpec s, string suffix) { return Folder + "/road_" + s.name + suffix + ".png"; }

    /// <summary>画像が揃っていない道路の絵の数。</summary>
    static int Missing()
    {
        int n = 0;
        foreach (BakedTextures.RoadSpec s in BakedTextures.Roads)
            if (!File.Exists(FilePath(s, "")) || !File.Exists(FilePath(s, "_e")) || !File.Exists(FilePath(s, "_n"))) n++;
        return n;
    }

    /// <summary>道路の絵を書き出す。all が false なら、画像が揃っていないものだけ。</summary>
    public static void Bake(bool all)
    {
        Directory.CreateDirectory(Folder);
        int made = 0;
        try
        {
            for (int i = 0; i < BakedTextures.Roads.Length; i++)
            {
                BakedTextures.RoadSpec s = BakedTextures.Roads[i];
                bool have = File.Exists(FilePath(s, "")) && File.Exists(FilePath(s, "_e")) && File.Exists(FilePath(s, "_n"));
                if (have && !all) continue;
                EditorUtility.DisplayProgressBar("道路の絵を書き出す", s.name, (float)i / BakedTextures.Roads.Length);
                Texture2D em, nrm;
                Texture2D tex = BakedTextures.Generate(s, out em, out nrm);
                File.WriteAllBytes(FilePath(s, ""), tex.EncodeToPNG());
                File.WriteAllBytes(FilePath(s, "_e"), em.EncodeToPNG());
                File.WriteAllBytes(FilePath(s, "_n"), nrm.EncodeToPNG());
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(em);
                Object.DestroyImmediate(nrm);
                made++;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
        AssetDatabase.Refresh();
        Debug.Log("[RoadTextureBaker] 道路の絵を " + made + " 種類書き出した（" + Folder + "）");
    }
}

// 書き出した道路の絵の取り込み設定：横は端で止め、縦はくり返す。凹凸は法線マップ（色の変換をしない）
public class RoadTextureImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        string p = assetPath.Replace('\\', '/');
        if (!p.Contains("/Resources/" + BakedTextures.Folder + "/road_")) return;
        TextureImporter ti = (TextureImporter)assetImporter;
        ti.maxTextureSize = 2048;
        ti.mipmapEnabled = true;
        ti.anisoLevel = 8;
        ti.filterMode = FilterMode.Trilinear;
        ti.wrapModeU = TextureWrapMode.Clamp;
        ti.wrapModeV = TextureWrapMode.Repeat;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.isReadable = false;
        if (p.EndsWith("_n.png"))
        {
            ti.textureType = TextureImporterType.NormalMap;
            ti.sRGBTexture = false;
        }
        else
        {
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaSource = p.EndsWith("_e.png") ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = false;
        }
    }
}
