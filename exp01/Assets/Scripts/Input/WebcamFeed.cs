using UnityEngine;
using UnityEngine.UI;

namespace Exp01.Core
{
    /// <summary>
    /// 摄像头画面：镜像、压暗、cover 适配铺满背景。
    /// 画布为 Screen Space - Camera 并放在粒子平面更深处，保证粒子画在画面上方。
    /// WebCamTexture 同时被 MediaPipeHandSource 复用作为推理输入。
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class WebcamFeed : MonoBehaviour
    {
        [SerializeField] private int _requestedWidth = 1280;
        [SerializeField] private int _requestedHeight = 720;
        [SerializeField] private int _fps = 30;
        [Tooltip("背景压暗比例：让金色粒子更醒目")]
        [SerializeField, Range(0f, 1f)] private float _dim = 0.55f;
        [SerializeField] private Camera _targetCamera;

        public WebCamTexture Texture { get; private set; }
        public bool IsPlaying => Texture != null && Texture.isPlaying;
        public string DeviceName { get; private set; } = "-";

        private RawImage _image;
        private Camera _cam;

        private void Start()
        {
            if (_targetCamera != null) _cam = _targetCamera;
            else _cam = Camera.main;

            Texture = new WebCamTexture(_requestedWidth, _requestedHeight, _fps);
            Texture.Play();
            DeviceName = Texture.deviceName;
            BuildUi();
        }

        private void BuildUi()
        {
            var canvasGo = new GameObject("WebcamCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _cam;
            // 相机在 z=-10，粒子在 z=0；画布放 z=-4（粒子后面）
            canvas.planeDistance = 6f;

            var imageGo = new GameObject("WebcamRawImage");
            imageGo.transform.SetParent(canvasGo.transform, false);
            _image = imageGo.AddComponent<RawImage>();
            _image.texture = Texture;
            _image.color = new Color(1f, 1f, 1f, 1f - _dim);
            _image.raycastTarget = false;

            var rect = _image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.localScale = new Vector3(-1f, 1f, 1f); // 镜像，符合照镜子的直觉
        }

        private void Update()
        {
            if (Texture == null || !Texture.didUpdateThisFrame || _image == null) return;

            // cover 适配：按画面/摄像头宽高比裁切 uvRect
            var viewAspect = (float)Screen.width / Screen.height;
            if (Texture.width == 0 || Texture.height == 0) return;
            var texAspect = (float)Texture.width / Texture.height;

            if (texAspect > viewAspect)
            {
                var w = viewAspect / texAspect;
                _image.uvRect = new Rect((1f - w) * 0.5f, 0f, w, 1f);
            }
            else
            {
                var h = texAspect / viewAspect;
                _image.uvRect = new Rect(0f, (1f - h) * 0.5f, 1f, h);
            }
        }

        private void OnDestroy()
        {
            if (Texture == null) return;
            Texture.Stop();
            Destroy(Texture);
            Texture = null;
        }
    }
}
