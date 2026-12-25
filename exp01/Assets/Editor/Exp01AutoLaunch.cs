using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 首次自动化启动辅助：由命令行 -executeMethod Exp01AutoLaunch.Run 调用。
/// 1. 场景不存在时执行 Exp01SceneSetup.Setup()，否则打开已有场景；
/// 2. 定义 MEDIAPIPE_ENABLED（触发重编译，插件导入后才参与编译）；
/// 3. 重编译结束后自动进入 Play 模式（SessionState 保证只在本次编辑器会话触发一次）。
/// </summary>
[InitializeOnLoad]
public static class Exp01AutoLaunch
{
    private const string AutoPlayKey = "Exp01.AutoPlay.Request";
    private const string StartedKey = "Exp01.AutoPlay.Started";

    static Exp01AutoLaunch()
    {
        EditorApplication.update += Poll;
    }

    private static void Poll()
    {
        if (!SessionState.GetBool(AutoPlayKey, false)) return; // 未请求自动 Play，保持轻量轮询
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (SessionState.GetBool(StartedKey, false)) return;
        SessionState.SetBool(StartedKey, true);

        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlaying || EditorApplication.isCompiling) return;
            if (!File.Exists("Assets/Scenes/Exp01.unity"))
            {
                Debug.LogWarning("[Exp01AutoLaunch] 场景缺失，取消自动 Play。");
                return;
            }
            Debug.Log("[Exp01AutoLaunch] 自动进入 Play 模式。");
            EditorApplication.isPlaying = true;
        };
    }

    /// <summary>-executeMethod 入口。</summary>
    public static void Run()
    {
        Debug.Log("[Exp01AutoLaunch] 开始自动装配...");

        if (File.Exists("Assets/Scenes/Exp01.unity"))
            EditorSceneManager.OpenScene("Assets/Scenes/Exp01.unity");
        else
            Exp01SceneSetup.Setup();

        var target = NamedBuildTarget.Standalone;
        var defs = PlayerSettings.GetScriptingDefineSymbols(target);
        if (!defs.Contains("MEDIAPIPE_ENABLED"))
        {
            PlayerSettings.SetScriptingDefineSymbols(target,
                string.IsNullOrEmpty(defs) ? "MEDIAPIPE_ENABLED" : defs + ";MEDIAPIPE_ENABLED");
            Debug.Log("[Exp01AutoLaunch] 已定义 MEDIAPIPE_ENABLED，等待重编译后自动 Play。");
        }
        else
        {
            Debug.Log("[Exp01AutoLaunch] MEDIAPIPE_ENABLED 已存在，无需修改。");
        }

        SessionState.SetBool(AutoPlayKey, true);
        SessionState.SetBool(StartedKey, false);
        EditorApplication.update -= Poll;
        EditorApplication.update += Poll;
        Debug.Log("[Exp01AutoLaunch] 装配完成。");
    }
}
