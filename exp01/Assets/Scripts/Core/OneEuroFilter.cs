using UnityEngine;

namespace Exp01.Core
{
    /// <summary>
    /// One Euro Filter（Casiez et al. 2012）：自适应低通滤波。
    /// 静止时低截止频率（防抖动），快速移动时自动提高截止（防拖影）。
    /// 参数按归一化坐标（0..1）调过，Inspector 可改。
    /// </summary>
    public class OneEuroFilter
    {
        private readonly float _minCutoff;
        private readonly float _beta;
        private readonly float _dCutoff;
        private float _xPrev;
        private float _dxPrev;
        private bool _initialized;

        public OneEuroFilter(float minCutoff = 2.0f, float beta = 1.5f, float dCutoff = 1.0f)
        {
            _minCutoff = minCutoff;
            _beta = beta;
            _dCutoff = dCutoff;
        }

        private static float Alpha(float cutoff, float dt)
        {
            var tau = 1f / (2f * Mathf.PI * cutoff);
            return 1f / (1f + tau / dt);
        }

        public float Filter(float x, float dt)
        {
            if (dt <= 0f) dt = 1e-4f;
            if (!_initialized)
            {
                _xPrev = x;
                _dxPrev = 0f;
                _initialized = true;
                return x;
            }

            var dx = (x - _xPrev) / dt;
            var dxSmooth = Mathf.Lerp(_dxPrev, dx, Alpha(_dCutoff, dt));
            var cutoff = _minCutoff + _beta * Mathf.Abs(dxSmooth);
            var result = Mathf.Lerp(_xPrev, x, Alpha(cutoff, dt));
            _xPrev = result;
            _dxPrev = dxSmooth;
            return result;
        }

        /// <summary>目标丢失后调用，重新捕获时避免从旧值插值跳变。</summary>
        public void Reset() => _initialized = false;
    }
}
