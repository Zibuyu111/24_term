using System.Linq;
using UnityEngine;

namespace Exp01.Core
{
    /// <summary>
    /// 把 IHandSource 的归一化坐标映射到世界平面（z=0）并做 One Euro 平滑。
    /// 横轴按主相机 aspect 保持画面比例一致（镜像模式与屏幕上的摄像头预览对齐）。
    /// </summary>
    [DefaultExecutionOrder(-60)]
    public class HandTrackingManager : MonoBehaviour
    {
        [Header("手数据源（留空自动寻找：优先 MediaPipe，其次 Fake）")]
        [SerializeField] private MonoBehaviour _handSourceBehaviour;

        [Header("世界映射")]
        [Tooltip("世界平面高度 = 正交相机 orthographicSize 的两倍")]
        [SerializeField] private float _worldHeight = 10f;
        [Tooltip("镜像 X：屏幕上的摄像头画面是镜像的，保持手势与视觉一致")]
        [SerializeField] private bool _mirrorX = true;

        [Header("One Euro 平滑")]
        [SerializeField] private float _minCutoff = 2.0f;
        [SerializeField] private float _beta = 1.5f;
        [SerializeField] private float _dCutoff = 1.0f;

        public IHandSource Source { get; private set; }
        public string SourceName { get; private set; } = "(未找到)";
        public WorldHand Left { get; private set; }
        public WorldHand Right { get; private set; }
        public bool AnyTracked => Left.tracked || Right.tracked;

        private OneEuroFilter[] _filtersLeft;
        private OneEuroFilter[] _filtersRight;
        private readonly Vector3[] _pointsLeft = new Vector3[HandMath.PointCount];
        private readonly Vector3[] _pointsRight = new Vector3[HandMath.PointCount];

        private void Update()
        {
            if (Source == null && !ResolveSource())
            {
                Left = default;
                Right = default;
                return;
            }

            Source.Tick();
            Left = BuildHand(Source.Left, _pointsLeft, _filtersLeft);
            Right = BuildHand(Source.Right, _pointsRight, _filtersRight);
        }

        private bool ResolveSource()
        {
            if (_handSourceBehaviour is IHandSource pinned)
            {
                Use(pinned);
                return true;
            }

            var found = FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
                .OfType<IHandSource>()
                .Where(s => s is MonoBehaviour b && b.isActiveAndEnabled)
                .ToArray();
            if (found.Length == 0) return false;

            IHandSource best = found.FirstOrDefault(f => f.GetType().Name.Contains("MediaPipe"))
                               ?? found.First();
            Use(best);

            if (best.GetType().Name.Contains("Fake"))
                Debug.LogWarning(
                    "[HandTracking] 当前没有 MediaPipe 源，使用 FakeHandSource 演示。安装插件后参考 docs/experiment-01-setup.md。");
            return true;
        }

        private void Use(IHandSource source)
        {
            Source = source;
            SourceName = source.GetType().Name;
            if (_filtersLeft == null)
            {
                _filtersLeft = MakeFilters();
                _filtersRight = MakeFilters();
            }
        }

        private OneEuroFilter[] MakeFilters()
        {
            var arr = new OneEuroFilter[HandMath.PointCount * 2];
            for (var i = 0; i < arr.Length; i++) arr[i] = new OneEuroFilter(_minCutoff, _beta, _dCutoff);
            return arr;
        }

        private WorldHand BuildHand(RawHand raw, Vector3[] points, OneEuroFilter[] filters)
        {
            if (!raw.tracked || raw.points == null || raw.points.Length < HandMath.PointCount)
            {
                if (filters != null)
                    foreach (var f in filters) f.Reset();
                return new WorldHand { tracked = false, points = points };
            }

            var dt = Mathf.Max(Time.deltaTime, 1e-4f);
            var width = _worldHeight * Aspect();
            for (var i = 0; i < HandMath.PointCount; i++)
            {
                var uv = raw.points[i];
                var fx = filters[i * 2].Filter(uv.x, dt);
                var fy = filters[i * 2 + 1].Filter(uv.y, dt);
                points[i] = new Vector3(
                    (_mirrorX ? 0.5f - fx : fx - 0.5f) * width,
                    (0.5f - fy) * _worldHeight,
                    0f);
            }

            var palmSize = HandMath.PalmSize(points);
            return new WorldHand
            {
                tracked = true,
                isLeft = raw.isLeft,
                points = points,
                palmCenter = HandMath.PalmCenter(points),
                palmSize = palmSize,
                fistRatio = HandMath.FistRatio(points, palmSize),
            };
        }

        private static float Aspect()
        {
            var cam = Camera.main;
            return cam != null && cam.aspect > 0.01f ? cam.aspect : 16f / 9f;
        }
    }
}
