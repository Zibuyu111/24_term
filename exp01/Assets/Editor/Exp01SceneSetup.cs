using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Exp01;

/// <summary>
/// 编辑器一键装配：菜单 24Term → Setup Exp01 Scene。
/// 生成场景、跑一遍 Bootstrap.Build()、尝试创建并指定 URP 资产，最后保存场景。
/// </summary>
public static class Exp01SceneSetup
{
    private const string ScenesFolder = "Assets/Scenes";
    private const string SettingsFolder = "Assets/Settings";

    [MenuItem("24Term/Setup Exp01 Scene")]
    public static void Setup()
    {
        // 1. URP：未配置默认管线时尝试自动创建
        if (GraphicsSettings.defaultRenderPipeline == null)
        {
            if (TryCreateUrpAssets())
                Debug.Log("[Exp01] URP 资产已创建并设为默认管线（Bloom 生效）。");
            else
                Debug.LogWarning(
                    "[Exp01] URP 自动配置未完成。手动路径：Assets → Create → Rendering → URP Asset (with Universal Renderer)，" +
                    "拖到 Project Settings → Graphics。当前用 Built-in 渲染也能跑（无 Bloom 辉光）。");
        }

        // 2. 新建场景（自带相机与灯光）
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // 3. Bootstrap 装配
        var go = new GameObject("Exp01Bootstrap");
        go.AddComponent<ExperimentBootstrap>().Build();

        // 4. 保存
        if (!Directory.Exists(ScenesFolder)) Directory.CreateDirectory(ScenesFolder);
        EditorSceneManager.SaveScene(scene, $"{ScenesFolder}/Exp01.unity");
        Debug.Log("[Exp01] 完成：场景已保存到 Assets/Scenes/Exp01.unity，按 Play 即可运行。");
    }

    /// <summary>尽力而为的 URP 资产创建（失败时走手动路径，不阻塞）。
    /// 按 URP 17 的真实 API 写：UniversalRendererData.postProcessData 是 public 字段；
    /// 管线资产上的 m_RendererDataList / m_DefaultRendererIndex 是 internal 序列化字段，走 SerializedObject。</summary>
    private static bool TryCreateUrpAssets()
    {
        try
        {
            // URP 包内置的必需资源（URP 17 已无 UniversalShaders.asset，PostProcessData 仍在 Runtime/Data）
            var postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            if (postProcessData == null)
            {
                Debug.LogWarning("[Exp01] 未在 URP 包内找到 Runtime/Data/PostProcessData.asset，转手动配置。");
                return false;
            }

            if (!Directory.Exists(SettingsFolder)) Directory.CreateDirectory(SettingsFolder);

            var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            // postProcessData 字段名在 URP 各小版本间有差异（public/带m_前缀），用 FindProperty 兼容两者
            var soRenderer = new SerializedObject(rendererData);
            var ppProp = soRenderer.FindProperty("postProcessData") ?? soRenderer.FindProperty("m_PostProcessData");
            if (ppProp != null)
            {
                ppProp.objectReferenceValue = postProcessData;
                soRenderer.ApplyModifiedPropertiesWithoutUndo();
            }
            AssetDatabase.CreateAsset(rendererData, $"{SettingsFolder}/Exp01_Renderer.asset");

            var pipelineAsset = ScriptableObject.CreateInstance<UniversalRenderPipelineAsset>();
            var so = new SerializedObject(pipelineAsset);
            var list = so.FindProperty("m_RendererDataList");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = rendererData;
            so.FindProperty("m_DefaultRendererIndex").intValue = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(pipelineAsset, $"{SettingsFolder}/Exp01_URP.asset");

            AssetDatabase.SaveAssets();
            GraphicsSettings.defaultRenderPipeline = pipelineAsset;
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Exp01] URP 自动创建异常：{e.Message}");
            return false;
        }
    }
}
