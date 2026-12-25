#if MEDIAPIPE_ENABLED
// 需要：导入 MediaPipeUnityPlugin v0.16+（homuler）并在 Player Settings 定义 MEDIAPIPE_ENABLED。
// 参考其官方样例 HandLandmarkerRunner 的 CPU 路径写成最小桥接：
//   - LIVE_STREAM + 回调线程推送结果（锁保护），主线程 Tick 落盘
//   - 模型 byte[] 走 BaseOptions.modelAssetBuffer，不依赖样例的 AssetLoader/ResourceManager
//   - 摄像头纹理与 WebcamFeed 共用
using System;
using System.Collections;
using System.IO;
// Stopwatch 别名导入：避免 System.Diagnostics.Debug 与 UnityEngine.Debug 二义
using StopwatchAlias = System.Diagnostics.Stopwatch;
using Mediapipe;
using Mediapipe.Tasks.Core;
using Mediapipe.Tasks.Vision.Core;
using Mediapipe.Tasks.Vision.HandLandmarker;
using Mediapipe.Unity.Experimental;
using UnityEngine;
using Exp01Core = Exp01.Core;

namespace Exp01.MediaPipe
{
    /// <summary>MediaPipe Tasks HandLandmarker → IHandSource。</summary>
    [DefaultExecutionOrder(-90)]
    public class MediaPipeHandSource : MonoBehaviour, Exp01Core.IHandSource
    {
        [Header("模型（StreamingAssets 下相对路径）")]
        [SerializeField] private string _modelRelativePath = "models/hand_landmarker.task";

        [Header("推理")]
        [SerializeField] private int _numHands = 2;
        [SerializeField] private BaseOptions.Delegate _delegate = BaseOptions.Delegate.CPU;
        [SerializeField, Range(0f, 1f)] private float _minDetectionConfidence = 0.5f;

        [Header("共享摄像头（留空自动找 WebcamFeed）")]
        [SerializeField] private Exp01Core.WebcamFeed _webcam;

        public Exp01Core.RawHand Left { get; private set; }
        public Exp01Core.RawHand Right { get; private set; }
        public bool AnyTracked => Left.tracked || Right.tracked;
        public string Status { get; private set; } = "初始化中";

        private HandLandmarker _landmarker;
        private TextureFramePool _pool;
        private WebCamTexture _cam;
        private bool _running;

        // 回调线程 → 主线程 的最新结果（锁保护的双缓冲）
        private readonly object _lock = new object();
        private Vector2[][] _latestHands = Array.Empty<Vector2[]>();
        private bool[] _latestIsLeft = Array.Empty<bool>();
        private readonly StopwatchAlias _clock = StopwatchAlias.StartNew();
        private long _lastCallbackMs = -100000;

        // Tick 为空操作：结果由回调线程推送（见接口注释）
        void Exp01Core.IHandSource.Tick() => PublishLatest();

        private void OnEnable()
        {
            if (!_running) StartCoroutine(Run());
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            _running = false;
            _cam = null;
            try { _landmarker?.Close(); } catch (Exception e) { Debug.LogWarning($"[MediaPipeHandSource] Close 异常：{e.Message}"); }
            _landmarker = null;
            _pool?.Dispose();
            _pool = null;
            Status = "已停止";
        }

        private IEnumerator Run()
        {
            _running = true;

            // 1) 摄像头就绪
            var webcam = _webcam != null ? _webcam : FindFirstObjectByType<Exp01Core.WebcamFeed>();
            if (webcam == null)
            {
                Status = "找不到 WebcamFeed";
                yield break;
            }
            while (webcam.Texture == null || !webcam.Texture.isPlaying) yield return null;
            _cam = webcam.Texture;

            // 2) 读模型 bytes（桌面平台 StreamingAssets 直读）
            var modelPath = Path.Combine(Application.streamingAssetsPath, _modelRelativePath);
            if (!File.Exists(modelPath))
            {
                Status = $"模型不存在：{modelPath}";
                Debug.LogError("[MediaPipeHandSource] " + Status);
                yield break;
            }
            var modelBytes = File.ReadAllBytes(modelPath);

            // 3) 创建 landmarker（LIVE_STREAM：推理在 MediaPipe 线程，结果经回调回来）
            var options = new HandLandmarkerOptions(
                new BaseOptions(_delegate, modelAssetBuffer: modelBytes),
                runningMode: Mediapipe.Tasks.Vision.Core.RunningMode.LIVE_STREAM,
                numHands: _numHands,
                minHandDetectionConfidence: _minDetectionConfidence,
                minHandPresenceConfidence: 0.5f,
                minTrackingConfidence: 0.5f,
                resultCallback: OnResult);

            try
            {
                // 注：若所用插件版本的该重载不含第二个参数，可改为 CreateFromOptions(options)。
                _landmarker = HandLandmarker.CreateFromOptions(options, null);
            }
            catch (Exception e)
            {
                Status = $"创建失败：{e.Message}";
                Debug.LogError("[MediaPipeHandSource] " + Status + "（CPU delegate 一般最稳；GPU 失败可换回 CPU）");
                yield break;
            }
            Status = "运行中（未检测到手）";

            _pool = new TextureFramePool(_cam.width, _cam.height, TextureFormat.RGBA32, 10);
            long lastTimestamp = 0;
            var endOfFrame = new WaitForEndOfFrame();

            // 4) 每帧喂图（CPU 拷贝路径，参照官方样例 ImageReadMode.CPU）
            while (_running && _cam != null && _cam.isPlaying)
            {
                yield return endOfFrame;

                if (!_pool.TryGetTextureFrame(out var frame)) continue;

                // flipY=true：ReadPixels 保留 WebCamTexture 内存方向（行0=画面底部），
                // 而 MediaPipe ImageFrame 约定行0=顶部，不翻转会得到上下颠倒的图（y 反向）。
                // 镜像交给 HandTrackingManager 统一处理。
                frame.ReadTextureOnCPU(_cam, false, true);
                var image = frame.BuildCPUImage();
                frame.Release();

                var ts = Math.Max(lastTimestamp + 1, _clock.ElapsedMilliseconds);
                lastTimestamp = ts;
                _landmarker.DetectAsync(image, ts,
                    new Mediapipe.Tasks.Vision.Core.ImageProcessingOptions());

                if (_clock.ElapsedMilliseconds - _lastCallbackMs > 2000)
                    Status = "运行中（未检测到手）";
            }
        }

        /// <summary>LIVE_STREAM 回调（MediaPipe 工作线程）：只做拷贝 + 存指针，不做任何 Unity API 调用。</summary>
        private void OnResult(HandLandmarkerResult result, Image image, long timestamp)
        {
            var hands = Array.Empty<Vector2[]>();
            var isLeft = Array.Empty<bool>();
            try
            {
                var n = result.handLandmarks?.Count ?? 0;
                hands = new Vector2[n][];
                isLeft = new bool[n];
                for (var h = 0; h < n; h++)
                {
                    var lms = result.handLandmarks[h].landmarks;
                    var pts = new Vector2[lms.Count];
                    for (var i = 0; i < pts.Length; i++)
                        pts[i] = new Vector2(lms[i].x, lms[i].y);
                    hands[h] = pts;

                    string label = null;
                    var handednessList = result.handedness;
                    if (handednessList != null && handednessList.Count > h && handednessList[h].categories.Count > 0)
                        label = handednessList[h].categories[0].categoryName;
                    isLeft[h] = label == "Left";
                }
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning($"[MediaPipeHandSource] 回调解析异常：{e.Message}");
                return;
            }

            lock (_lock)
            {
                _latestHands = hands;
                _latestIsLeft = isLeft;
                _lastCallbackMs = _clock.ElapsedMilliseconds;
            }
        }

        /// <summary>把回调线程的最新结果搬到主线程属性上（每帧由 HandTrackingManager 调用）。</summary>
        private void PublishLatest()
        {
            Vector2[][] hands;
            bool[] isLeft;
            lock (_lock)
            {
                hands = _latestHands;
                isLeft = _latestIsLeft;
            }

            Left = default;
            Right = default;
            for (var h = 0; h < hands.Length; h++)
            {
                var pts = hands[h];
                if (pts == null || pts.Length < Exp01Core.HandMath.PointCount) continue;
                var hand = new Exp01Core.RawHand { tracked = true, isLeft = isLeft[h], points = pts };

                if (isLeft[h] && !Left.tracked) Left = hand;
                else if (!isLeft[h] && !Right.tracked) Right = hand;
                else if (!Left.tracked) Left = hand;
                else if (!Right.tracked) Right = hand;
            }

            if (Left.tracked || Right.tracked)
                Status = $"运行中 · {hands.Length} 只手";
        }
    }
}
#endif
