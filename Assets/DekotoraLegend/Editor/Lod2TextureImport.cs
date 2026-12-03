// PLATEAU LOD2 の外壁写真（Resources/Highways/lod2tex）を元の解像度（4096）のまま取り込む設定（エディタ専用）
#if UNITY_EDITOR
using UnityEditor;

public class Lod2TextureImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').Contains("/Highways/lod2tex/")) return;
        TextureImporter ti = (TextureImporter)assetImporter;
        ti.maxTextureSize = 4096;
        ti.textureCompression = TextureImporterCompression.Compressed;
        ti.mipmapEnabled = true;
        ti.anisoLevel = 8;
        ti.sRGBTexture = true;
        ti.alphaSource = TextureImporterAlphaSource.None;
    }
}
#endif
