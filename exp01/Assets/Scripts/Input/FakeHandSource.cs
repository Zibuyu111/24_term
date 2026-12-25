using UnityEngine;
using Exp01.Core;

namespace Exp01.Input
{
    // 本命名空间名会遮蔽 UnityEngine.Input，别名必须声明在命名空间体内（优先级高于外层命名空间成员）
    using Input = UnityEngine.Input;
    /// <summary>
    /// 调试手源：合成两只「假手」驱动完整管线（识别 → 状态机 → 粒子），无需摄像头与 MediaPipe。
    /// 自动模式下双手每 cycleSeconds 循环一次「靠近 → 分开」；按住 F = 双手握拳，G = 张开。
    /// 拳比/距离比与真手同量级（拳≈1.0，张开≈2.1），因此识别阈值对假手/真手通用。
    /// </summary>
    [DefaultExecutionOrder(-70)]
    public class FakeHandSource : MonoBehaviour, IHandSource
    {
        [Tooltip("自动循环周期：双手靠近→分开")] [SerializeField] private float _cycleSeconds = 7f;
        [Tooltip("掌长对应的屏幕归一化尺寸")] [SerializeField] private float _palmUnit = 0.09f;

        public RawHand Left { get; private set; }
        public RawHand Right { get; private set; }
        public bool AnyTracked => Left.tracked || Right.tracked;

        private readonly Vector2[] _left = new Vector2[HandMath.PointCount];
        private readonly Vector2[] _right = new Vector2[HandMath.PointCount];
        private float _t;

        // 张开手掌模板：腕在原点、掌长 1（腕→中指根距离），指尖距腕约 2.1–2.4 掌长。
        private static readonly Vector2[] OpenTemplate =
        {
            new(0.00f, 0.00f), new(-0.30f, 0.25f), new(-0.62f, 0.52f), new(-0.86f, 0.82f), new(-1.00f, 1.10f),
            new(-0.38f, 0.92f), new(-0.44f, 1.40f), new(-0.42f, 1.80f), new(-0.40f, 2.12f),
            new(0.00f, 1.00f), new(0.02f, 1.52f), new(0.02f, 1.98f), new(0.00f, 2.36f),
            new(0.38f, 0.92f), new(0.44f, 1.38f), new(0.44f, 1.78f), new(0.42f, 2.10f),
            new(0.72f, 0.82f), new(0.82f, 1.16f), new(0.84f, 1.44f), new(0.82f, 1.70f),
        };

        // 握拳模板：指尖卷回掌心，距腕约 0.9–1.1 掌长。
        private static readonly Vector2[] FistTemplate =
        {
            new(0.00f, 0.00f), new(-0.30f, 0.25f), new(-0.60f, 0.50f), new(-0.44f, 0.78f), new(-0.14f, 0.95f),
            new(-0.38f, 0.92f), new(-0.40f, 1.16f), new(-0.34f, 1.02f), new(-0.28f, 0.92f),
            new(0.00f, 1.00f), new(0.02f, 1.22f), new(0.00f, 1.06f), new(-0.02f, 0.96f),
            new(0.38f, 0.92f), new(0.40f, 1.12f), new(0.36f, 1.00f), new(0.30f, 0.92f),
            new(0.72f, 0.82f), new(0.76f, 1.02f), new(0.72f, 0.94f), new(0.68f, 0.88f),
        };

        public void Tick()
        {
            _t += Time.deltaTime;

            // 距离比循环 1.15(近) → 4.0(远)，正好穿过聚拢/爆散阈值
            var k = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * _t / _cycleSeconds);
            var ratio = Mathf.Lerp(1.15f, 4.0f, k);
            var sep = ratio * _palmUnit;
            var cy = 0.5f + 0.04f * Mathf.Sin(_t * 0.7f);

            var curl = Input.GetKey(KeyCode.F) ? 1f : 0f;
            // 掌心放在循环位置上；模板原点在腕，腕在掌心下方约 0.55 掌长（图像 y 向下为正）
            var anchorL = new Vector2(0.5f - sep * 0.5f, cy + 0.55f * _palmUnit);
            var anchorR = new Vector2(0.5f + sep * 0.5f, cy + 0.55f * _palmUnit);
            BuildHand(_left, anchorL, curl, mirror: false);
            BuildHand(_right, anchorR, curl, mirror: true);

            Left = new RawHand { tracked = true, isLeft = true, points = _left };
            Right = new RawHand { tracked = true, isLeft = false, points = _right };
        }

        private void BuildHand(Vector2[] dst, Vector2 wrist, float curl, bool mirror)
        {
            var sx = (mirror ? -1f : 1f) * _palmUnit;
            for (var i = 0; i < HandMath.PointCount; i++)
            {
                var p = Vector2.LerpUnclamped(OpenTemplate[i], FistTemplate[i], curl);
                // 模板 y 向上（指尖朝上）→ 图像空间 y 向下取负
                dst[i] = wrist + new Vector2(p.x * sx, -p.y * _palmUnit);
            }
        }
    }
}
