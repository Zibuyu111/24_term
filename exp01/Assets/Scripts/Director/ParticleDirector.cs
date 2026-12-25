using UnityEngine;
using Exp01.Gesture;
using Exp01.Input;
using Exp01.Particles;
using Exp01.Util;

namespace Exp01.Director
{
    /// <summary>
    /// 联调层（M4 核心）：把 IGestureProvider 的帧与事件翻译成粒子参数动画。
    /// 连续量（聚拢强度/中心）用指数平滑跟随；离散事件（凝/释/爆）用 MiniTween 补间。
    /// 键盘模拟器（Tab 启用）优先于真实识别，方便无摄像头调手感。
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public class ParticleDirector : MonoBehaviour
    {
        [Header("引用（留空自动查找）")]
        [SerializeField] private GestureRecognizer _recognizer;
        [SerializeField] private KeyboardGestureSimulator _keyboard;
        [SerializeField] private ParticleField _field;
        [SerializeField] private SeedVisual _seed;

        [Header("手感（调参区）")]
        [Tooltip("聚拢强度跟随速率（指数平滑）")]
        [SerializeField, Range(2f, 20f)] private float _gatherSmoothing = 8f;
        [Tooltip("中心跟随双手的速率")]
        [SerializeField, Range(2f, 30f)] private float _centerFollowRate = 12f;
        [Tooltip("握拳凝聚时长")]
        [SerializeField] private float _condenseInDuration = 0.8f;
        [Tooltip("张掌散种时长")]
        [SerializeField] private float _condenseOutDuration = 0.45f;
        [Tooltip("释放种子的爆散强度系数")]
        [SerializeField] private float _releaseBurstScale = 0.55f;
        [Tooltip("丢手后画面冻结时长（防误判；超时后缓缓散回待机）")]
        [SerializeField] private float _handsLostFreezeSeconds = 1f;

        public string ProviderName { get; private set; } = "-";

        private MiniTween.Tween _condenseTween;
        private float _condense;
        private float _gather;
        private float _handsLostTimer;
        private Vector3 _center;

        public void SetRefs(GestureRecognizer recognizer, KeyboardGestureSimulator keyboard,
                            ParticleField field, SeedVisual seed)
        {
            _recognizer = recognizer;
            _keyboard = keyboard;
            _field = field;
            _seed = seed;
        }

        private void Awake()
        {
            if (_recognizer == null) _recognizer = FindFirstObjectByType<GestureRecognizer>();
            if (_keyboard == null) _keyboard = FindFirstObjectByType<KeyboardGestureSimulator>();
            if (_field == null) _field = FindFirstObjectByType<ParticleField>();
            if (_seed == null) _seed = FindFirstObjectByType<SeedVisual>();
        }

        private void OnEnable()
        {
            if (_recognizer != null) _recognizer.OnGestureEvent += HandleEvent;
            if (_keyboard != null) _keyboard.OnGestureEvent += HandleEvent;
        }

        private void OnDisable()
        {
            if (_recognizer != null) _recognizer.OnGestureEvent -= HandleEvent;
            if (_keyboard != null) _keyboard.OnGestureEvent -= HandleEvent;
        }

        private void Update()
        {
            IGestureProvider provider = _keyboard != null && _keyboard.Active ? _keyboard : _recognizer;
            if (provider == null) return;
            ProviderName = provider.GetType().Name;

            var frame = provider.Frame;
            var dt = Mathf.Max(Time.deltaTime, 1e-4f);

            if (frame.state != GestureState.NoHands)
            {
                _handsLostTimer = 0f;

                // 中心与聚拢强度连续跟随（凝种植入时中心即种子位置）
                _center = Vector3.Lerp(_center, frame.center, 1f - Mathf.Exp(-_centerFollowRate * dt));
                var gatherTarget = frame.condensing ? 1f : frame.gatherStrength;
                _gather = Mathf.Lerp(_gather, gatherTarget, 1f - Mathf.Exp(-_gatherSmoothing * dt));
            }
            else if (_handsLostTimer < _handsLostFreezeSeconds)
            {
                // 冻结窗口：什么都不衰减，避免关键点跳变/瞬时丢帧造成闪变
                _handsLostTimer += dt;
            }
            else
            {
                // 冻结结束：缓缓散回待机云
                _gather = Mathf.Lerp(_gather, 0f, 1f - Mathf.Exp(-2.5f * dt));
                if (_condense > 0.001f && (_condenseTween == null || !_condenseTween.Alive))
                    _condenseTween = MiniTween.To(this, _condense, 0f, 1.2f,
                        v => _condense = v, Ease.InOutQuad,
                        () => { if (_seed != null) _seed.SetTarget(0f); });
            }

            var turbulence = Mathf.Clamp01(1f - 0.4f * _gather - 0.6f * _condense);
            if (_field != null)
                _field.ApplyParams(new ParticleParams
                {
                    center = _center,
                    gather = _gather,
                    condense = _condense,
                    turbulence = Mathf.Max(0.15f, turbulence),
                });

            if (_seed != null) _seed.SetTarget(_condense);
        }

        private void HandleEvent(GestureEvent e)
        {
            switch (e.type)
            {
                case GestureEventType.Burst:
                    if (_field != null) _field.Burst(e.strength);
                    if (_seed != null) _seed.Punch(e.strength * 0.35f);
                    break;

                case GestureEventType.CondenseStart:
                    _condenseTween?.Kill();
                    _condenseTween = MiniTween.To(this, _condense, 1f, _condenseInDuration,
                        v => _condense = v, Ease.InQuad);
                    break;

                case GestureEventType.CondenseEnd:
                    _condenseTween?.Kill();
                    if (_field != null) _field.Burst(e.strength * _releaseBurstScale);
                    if (_seed != null) _seed.Punch(e.strength * 0.5f);
                    _condenseTween = MiniTween.To(this, _condense, 0f, _condenseOutDuration,
                        v => _condense = v, Ease.OutCubic);
                    break;

                // GatherStart / GatherEnd / HandsFound / HandsLost：
                // 连续量由 Frame 驱动，冻结逻辑由 Update 的计时器处理，此处无需动作。
            }
        }
    }
}
