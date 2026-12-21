using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 描画の負荷を下げる設定（GPU オクルージョンカリング）を入れたり切ったりする。
///
/// 道・建物・一般車は走り出すときにスクリプトで作るので、エディタで前もって計算する
/// ふつうのオクルージョンカリング（Occlusion Culling ウィンドウの Bake）は使えない。
/// 代わりに URP の GPU Resident Drawer と GPU オクルージョンカリングを使う：
///   ・前のフレームの奥行きから、手前の物に隠れている物を GPU で毎フレーム見つけて描かない
///   ・走り出してから作った物・動く物（一般車）にも効く
///   ・同じメッシュとマテリアルの物をまとめて描くので、CPU の描画の手間も減る
/// 使える条件：PC 用の描画設定が Forward+（いまの PC_Renderer はそう）、
///   Graphics 設定の「BatchRendererGroup Variants」が Keep All（ここで合わせる）。
/// URP の標準マテリアル（Lit）の物が対象。自作シェーダー（Dekotora/〜）の物はいつも通り描かれる（隠れていても消えない）。
/// プレイ中に切り替えて、Rendering Debugger（Window → Analysis）や Profiler で負荷を比べられる。
/// </summary>
public static class RenderingSetup
{
    const string Menu = "デコトラ・レジェンド/描画/";

    [MenuItem(Menu + "GPU オクルージョンカリングを入れる", false, 40)]
    static void Enable() { Apply(true); }

    [MenuItem(Menu + "GPU オクルージョンカリングを切る", false, 41)]
    static void Disable() { Apply(false); }

    [MenuItem(Menu + "GPU オクルージョンカリングを入れる", true)]
    static bool CanEnable() { return Asset() != null && !IsOn(Asset()); }

    [MenuItem(Menu + "GPU オクルージョンカリングを切る", true)]
    static bool CanDisable() { return Asset() != null && IsOn(Asset()); }

    static UniversalRenderPipelineAsset Asset()
    {
        return GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
    }

    static bool IsOn(UniversalRenderPipelineAsset a)
    {
        return a.gpuResidentDrawerMode == GPUResidentDrawerMode.InstancedDrawing && a.gpuResidentDrawerEnableOcclusionCullingInCameras;
    }

    static void Apply(bool on)
    {
        UniversalRenderPipelineAsset a = Asset();
        if (a == null) { Debug.LogWarning("[描画] URP の設定が見つからない"); return; }

        // GPU Resident Drawer は DOTS インスタンシングのシェーダーを使うので、ビルドで消されないようにしておく
        if (on && EditorGraphicsSettings.batchRendererGroupShaderStrippingMode != BatchRendererGroupStrippingMode.KeepAll)
        {
            // 書き換えの API が無いので、Graphics 設定（ProjectSettings/GraphicsSettings.asset）の値を直接変える
            SerializedObject gs = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
            SerializedProperty brg = gs.FindProperty("m_BrgStripping");
            if (brg != null)
            {
                brg.intValue = (int)BatchRendererGroupStrippingMode.KeepAll;
                gs.ApplyModifiedProperties();
            }
            if (EditorGraphicsSettings.batchRendererGroupShaderStrippingMode != BatchRendererGroupStrippingMode.KeepAll)
                Debug.LogWarning("[描画] Project Settings → Graphics の「BatchRendererGroup Variants」を Keep All にしてください（ビルドで必要）");
        }

        Undo.RecordObject(a, on ? "GPU オクルージョンカリングを入れる" : "GPU オクルージョンカリングを切る");
        a.gpuResidentDrawerMode = on ? GPUResidentDrawerMode.InstancedDrawing : GPUResidentDrawerMode.Disabled;
        a.gpuResidentDrawerEnableOcclusionCullingInCameras = on;
        EditorUtility.SetDirty(a);
        AssetDatabase.SaveAssets();
        Debug.Log("[描画] GPU オクルージョンカリングを" + (on ? "入れた" : "切った") + "（" + a.name + "）");
    }
}
