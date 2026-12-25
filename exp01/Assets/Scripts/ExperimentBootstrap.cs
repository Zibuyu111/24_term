using UnityEngine;
using UnityEngine.Rendering;
using Exp01.Core;
using Exp01.Director;
using Exp01.Gesture;
using Exp01.Input;
using Exp01.Particles;
using Exp01.UI;
#if MEDIAPIPE_ENABLED
using Exp01.MediaPipe;
#endif

namespace Exp01
{
    /// <summary>
    /// 场景装配器：挂在任意空物体上，Awake 幂等搭建全部节点，不必手工搭场景。
    /// 也可用编辑器菜单 24Term → Setup Exp01 Scene 一键生成并保存场景。
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class ExperimentBootstrap : MonoBehaviour
    {
        private void Awake() => Build();

        [ContextMenu("Rebuild Now")]
        public void Build()
        {
            // —— 1. 相机 ——
            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                cam.transform.position = new Vector3(0f, 0f, -10f);
            }
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.015f, 0.015f, 0.03f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;

            // —— 2. 各层节点 ——
            var webcam = FindOrCreate<WebcamFeed>("WebcamFeed");
            var tracking = FindOrCreate<HandTrackingManager>("HandTracking");
            var recognizer = FindOrCreate<GestureRecognizer>("GestureRecognizer");
            var keyboard = FindOrCreate<KeyboardGestureSimulator>("KeyboardSim");
            var field = FindOrCreate<ParticleField>("Particles"); // RequireComponent 自动加 ParticleSystem
            var seed = FindOrCreateSeed();
            var director = FindOrCreate<ParticleDirector>("ParticleDirector");
            var hud = FindOrCreate<DebugHUD>("DebugHUD");
            var fake = FindOrCreate<FakeHandSource>("FakeHandSource");

#if MEDIAPIPE_ENABLED
            FindOrCreate<MediaPipeHandSource>("MediaPipeHandSource");
            // 有真实手源时关闭假手（HandTrackingManager 也会优先选 MediaPipe）
            fake.enabled = false;
#else
            // 无插件：假手自动演示，全管线（识别→状态机→粒子）可跑
            fake.enabled = true;
#endif

            // —— 3. URP Bloom（非 URP 管线时静默跳过，粒子仍可见，只是没辉光） ——
            if (GraphicsSettings.currentRenderPipeline != null && FindFirstObjectByType<Volume>() == null)
            {
                var volumeGo = new GameObject("BloomVolume");
                var volume = volumeGo.AddComponent<Volume>();
                volume.isGlobal = true;
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                var bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>(true);
                bloom.intensity.Override(1.4f);
                bloom.threshold.Override(0.55f);
                bloom.tint.Override(new Color(1f, 0.72f, 0.32f));
                volume.profile = profile;
            }

            // —— 4. 接线 ——
            director.SetRefs(recognizer, keyboard, field, seed);
            hud.SetRefs(cam, tracking, recognizer, director, webcam);
        }

        private static T FindOrCreate<T>(string name) where T : Component
        {
            var existing = FindFirstObjectByType<T>();
            if (existing != null) return existing;
            return new GameObject(name, typeof(T)).GetComponent<T>();
        }

        private static SeedVisual FindOrCreateSeed()
        {
            var existing = FindFirstObjectByType<SeedVisual>();
            if (existing != null) return existing;

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "SeedVisual";
            var colliderRef = quad.GetComponent<MeshCollider>();
#if UNITY_EDITOR
            if (colliderRef != null) DestroyImmediate(colliderRef);
#else
            if (colliderRef != null) Destroy(colliderRef);
#endif
            quad.transform.position = new Vector3(0f, 0f, -0.3f);
            return quad.AddComponent<SeedVisual>();
        }
    }
}
