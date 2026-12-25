using System.Text;
using UnityEngine;
using Exp01.Core;
using Exp01.Director;
using Exp01.Gesture;

namespace Exp01.UI
{
    // Exp01.Input 命名空间会遮蔽 UnityEngine.Input（本文件通过其类型引用它），显式别名避开
    using Input = UnityEngine.Input;
    /// <summary>
    /// 左上角调试面板 + 手部骨架点绘制（F1 开关）。
    /// 调阈值全靠它：状态 / 原始指标 / 数据源 / 帧率一屏可见。
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class DebugHUD : MonoBehaviour
    {
        [SerializeField] private bool _showAtStart = true;
        [SerializeField] private Camera _camera;

        private bool _show;
        private HandTrackingManager _tracking;
        private GestureRecognizer _recognizer;
        private ParticleDirector _director;
        private WebcamFeed _webcam;

        private float _fps;
        private GUIStyle _style;
        private Texture2D _dot;

        private const int LandmarkCount = HandMath.PointCount;

        public void SetRefs(Camera camera, HandTrackingManager tracking, GestureRecognizer recognizer,
                            ParticleDirector director, WebcamFeed webcam)
        {
            _camera = camera;
            _tracking = tracking;
            _recognizer = recognizer;
            _director = director;
            _webcam = webcam;
        }

        private void Awake() => _show = _showAtStart;

        private void Update()
        {
            _fps = 1f / Mathf.Max(Time.unscaledDeltaTime, 1e-5f);
            if (Input.GetKeyDown(KeyCode.F1)) _show = !_show;

            if (_tracking == null) _tracking = FindFirstObjectByType<HandTrackingManager>();
            if (_recognizer == null) _recognizer = FindFirstObjectByType<GestureRecognizer>();
            if (_director == null) _director = FindFirstObjectByType<ParticleDirector>();
            if (_webcam == null) _webcam = FindFirstObjectByType<WebcamFeed>();
            if (_camera == null) _camera = Camera.main;
        }

        private void OnGUI()
        {
            if (!_show) return;

            if (_dot == null)
            {
                _dot = new Texture2D(3, 3);
                for (var y = 0; y < 3; y++)
                for (var x = 0; x < 3; x++) _dot.SetPixel(x, y, Color.white);
                _dot.Apply();
            }
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true, wordWrap = false };

            var frame = _recognizer != null ? _recognizer.Frame : default;

            var sb = new StringBuilder(600);
            sb.AppendLine($"<b>实验01 · 双手唤醒粒子</b>   {_fps:0} fps");
            sb.AppendLine($"手势源: {(_director != null ? _director.ProviderName : "-")}"
                        + $"   手数据源: {(_tracking != null ? _tracking.SourceName : "-")}");
            sb.AppendLine($"状态: <b>{frame.state}</b>   聚拢 {frame.gatherStrength:0.00}"
                        + $"   凝聚 {(frame.condensing ? "●" : "○")}");
            sb.AppendLine($"距离比 {frame.distanceRatio:0.00}   拳比 L {frame.fistRatioLeft:0.00}"
                        + $"  R {frame.fistRatioRight:0.00}");
            sb.AppendLine($"摄像头: {(_webcam != null && _webcam.IsPlaying ? _webcam.DeviceName : "未开启")}");
            sb.AppendLine(MediaPipeHint.Text);
            sb.AppendLine("<color=#888>Tab=键盘模拟器  Q聚(按住) E爆 F拳(按住) G掌  F1=本面板</color>");

            GUI.Label(new Rect(12, 12, 900, 200), sb.ToString(), _style);

            DrawHandSkeleton(_tracking != null ? _tracking.Left : default, new Color(0.35f, 1f, 0.5f, 0.9f));
            DrawHandSkeleton(_tracking != null ? _tracking.Right : default, new Color(0.35f, 0.75f, 1f, 0.9f));
        }

        private void DrawHandSkeleton(WorldHand hand, Color color)
        {
            if (!hand.tracked || _camera == null) return;

            var prevColor = GUI.color;
            GUI.color = color;
            for (var i = 0; i < LandmarkCount; i++)
            {
                var screenPoint = _camera.WorldToScreenPoint(hand.points[i]);
                if (screenPoint.z <= 0f) continue;
                var rect = new Rect(screenPoint.x - 2f, Screen.height - screenPoint.y - 2f, 4f, 4f);
                GUI.DrawTexture(rect, _dot, ScaleMode.StretchToFill);
            }
            GUI.color = prevColor;
        }

        /// <summary>把「MediaPipe 未启用」的提示封装成编译器宏可见的小类。</summary>
        private static class MediaPipeHint
        {
#if MEDIAPIPE_ENABLED
            public const string Text = "";
#else
            public const string Text =
                "<color=orange>MediaPipe 未启用 → FakeHandSource 演示中。安装插件后定义 MEDIAPIPE_ENABLED（见 docs/experiment-01-setup.md）</color>";
#endif
        }
    }
}
