// Blender で描いた建物の外壁（Resources/Facades）と下道の地面（Resources/Ground）の取り込み設定（エディタ専用）
//   facade_S_V.png    色（a = ツヤ）
//   facade_S_V_n.png  凹凸（法線。色の変換をしない）
//   facade_S_V_e.png  夜の明かり
#if UNITY_EDITOR
using UnityEditor;

public class FacadeTextureImport : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        string p = assetPath.Replace('\\', '/');
        bool ground = p.Contains("/Resources/Ground/");
        if (!p.Contains("/Resources/Facades/") && !ground) return;
        TextureImporter ti = (TextureImporter)assetImporter;
        ti.maxTextureSize = ground ? 2048 : 1024;
        ti.mipmapEnabled = true;
        ti.anisoLevel = 8;
        ti.wrapMode = UnityEngine.TextureWrapMode.Repeat;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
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
#endif

#if UNITY_EDITOR
// 道路・街の部品（Resources/CityKit.fbx）は、伸ばした形を作るために頂点を読めるようにする
public class CityKitModelImport : UnityEditor.AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (!assetPath.Replace('\\', '/').EndsWith("/Resources/CityKit.fbx")) return;
        UnityEditor.ModelImporter mi = (UnityEditor.ModelImporter)assetImporter;
        mi.isReadable = true;
        mi.importAnimation = false;
        mi.materialImportMode = UnityEditor.ModelImporterMaterialImportMode.ImportStandard;
    }
}
#endif
