using System;
using UnityEngine;
using Exp01.Gesture;

namespace Exp01.Input
{
    // 本命名空间名会遮蔽 UnityEngine.Input，别名必须声明在命名空间体内（优先级高于外层命名空间成员）
    using Input = UnityEngine.Input;
    /// <summary>
    /// 调试手势源：键盘直接驱动 IGestureProvider，绕过摄像头与识别（M3 手感调参主力）。
    /// Tab 启用/关闭；启用后 ParticleDirector 由它接管。
    /// Q（按住）聚拢 · E 爆散 · F（按住）握拳凝聚 · G 张掌释放。
    /// </summary>
    [DefaultExecutionOrder(-55)]
    public class KeyboardGestureSimulator : MonoBehaviour, IGestureProvider
    {
        [Tooltip("聚拢强度爬升速度")]
        [SerializeField, Range(1f, 12f)] private float _gatherRampSpeed = 6f;

        public bool Active => isActiveAndEnabled && _userEnabled;
        public GestureFrame Frame { get; private set; }
        public event Action<GestureEvent> OnGestureEvent;

        private bool _userEnabled;
        private bool _condensing;
        private float _gather;

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                _userEnabled = !_userEnabled;
                Debug.Log(_userEnabled
                    ? "[KeyboardSim] 已接管手势：Q聚(按住) E爆 F拳(按住) G掌，鼠标位置=粒子中心"
                    : "[KeyboardSim] 已交还真实手势识别");
                // 接管中途退出时补发释放事件，避免粒子卡在种子状态
                if (!_userEnabled && _condensing)
                {
                    _condensing = false;
                    Emit(GestureEventType.CondenseEnd, 0.7f);
                }
            }
            if (!Active) return;

            var fistHeld = Input.GetKey(KeyCode.F);
            if (fistHeld && !_condensing)
            {
                _condensing = true;
                Emit(GestureEventType.CondenseStart);
            }
            if (!fistHeld && _condensing)
            {
                _condensing = false;
                Emit(GestureEventType.CondenseEnd, 0.7f);
            }

            if (Input.GetKeyDown(KeyCode.E)) Emit(GestureEventType.Burst, 1f);
            if (Input.GetKeyDown(KeyCode.G))
            {
                if (_condensing)
                {
                    _condensing = false;
                    Emit(GestureEventType.CondenseEnd, 1f); // 张掌：种子爆散
                }
                else
                {
                    Emit(GestureEventType.Burst, 0.6f);
                }
            }

            var gatherHeld = Input.GetKey(KeyCode.Q);
            _gather = Mathf.MoveTowards(_gather, gatherHeld ? 1f : 0f, _gatherRampSpeed * Time.deltaTime);

            Frame = new GestureFrame
            {
                state = _condensing ? GestureState.Condensing
                    : gatherHeld ? GestureState.Gathering
                    : GestureState.Idle,
                center = MouseWorldCenter(),
                gatherStrength = _condensing ? 1f : _gather,
                condensing = _condensing,
                distanceRatio = -1f,
                fistRatioLeft = fistHeld ? 1f : 2.2f,
                fistRatioRight = fistHeld ? 1f : 2.2f,
                leftTracked = true,
                rightTracked = true,
            };
        }

        private Vector3 MouseWorldCenter()
        {
            var cam = Camera.main;
            if (cam == null) return Vector3.zero;
            // 正交相机在 z=-10，粒子平面 z=0：深度参数传相机到平面的距离
            var depth = -cam.transform.position.z;
            return cam.ScreenToWorldPoint(new Vector3(Input.mousePosition.x, Input.mousePosition.y, depth));
        }

        private void Emit(GestureEventType type, float strength = 1f) =>
            OnGestureEvent?.Invoke(new GestureEvent
            {
                type = type,
                strength = strength,
                center = Frame.center,
            });
    }
}
