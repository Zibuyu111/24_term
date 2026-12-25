using UnityEngine;
using Exp01.Util;

namespace Exp01.Particles
{
    /// <summary>
    /// 发光的「种子」：quad 始终面向相机，由 condense 值驱动显形 + 正弦呼吸脉动；
    /// Punch() 给释放时的回弹。挂在一个 quad mesh 上（Bootstrap 负责创建）。
    /// </summary>
    public class SeedVisual : MonoBehaviour
    {
        [Tooltip("condense=1 时的满尺寸（世界单位）")]
        [SerializeField] private float _maxScale = 0.5f;
        [SerializeField] private float _pulseSpeed = 3.2f;
        [SerializeField, Range(0f, 0.3f)] private float _pulseAmount = 0.1f;

        private float _target;
        private float _current;
        private float _punch;
        private MeshRenderer _renderer;
        private Material _material;

        public void SetTarget(float t) => _target = Mathf.Clamp01(t);

        /// <summary>瞬时弹跳量（释放爆散时的视觉反馈）。</summary>
        public void Punch(float amount) => _punch += amount;

        private void Awake()
        {
            _renderer = GetComponent<MeshRenderer>();
            if (_renderer == null)
            {
                Debug.LogError("[SeedVisual] 需要 MeshRenderer（建议挂在内置 Quad 上）");
                enabled = false;
                return;
            }

            // 更亮的独立材质实例（种子比粒子亮）
            _material = new Material(GlowAssets.AdditiveMaterial()) { mainTexture = GlowAssets.Glow() };
            if (_material.HasProperty("_TintColor"))
                _material.SetColor("_TintColor", new Color(1f, 0.96f, 0.82f));
            if (_material.HasProperty("_Intensity"))
                _material.SetFloat("_Intensity", 3.2f);
            _renderer.sharedMaterial = _material;

            transform.localScale = Vector3.one * 0.0001f;
            _renderer.enabled = false;
        }

        private void Update()
        {
            var dt = Mathf.Max(Time.deltaTime, 1e-4f);
            _current = Mathf.Lerp(_current, _target, 1f - Mathf.Exp(-9f * dt));
            _punch = Mathf.Lerp(_punch, 0f, 1f - Mathf.Exp(-14f * dt));

            var pulse = 1f + Mathf.Sin(Time.time * _pulseSpeed) * _pulseAmount;
            var scale = Mathf.Max(0.0001f, _maxScale * (_current + _punch) * pulse);
            transform.localScale = new Vector3(scale, scale, scale);

            var cam = Camera.main;
            if (cam != null)
                transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position, Vector3.up);

            _renderer.enabled = scale > 0.005f;
        }
    }
}
