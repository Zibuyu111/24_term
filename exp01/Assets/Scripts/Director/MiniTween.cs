using System;
using System.Collections;
using UnityEngine;

namespace Exp01.Util
{
    public enum Ease
    {
        Linear,
        InQuad,
        OutQuad,
        InOutQuad,
        InCubic,
        OutCubic,
        OutBack,
    }

    /// <summary>
    /// 极小的补间工具（内置，避免外部依赖；接口对齐主流补间库，
    /// 想换成 DOTween 时只需改动调用点）。
    /// </summary>
    public static class MiniTween
    {
        public sealed class Tween
        {
            internal MonoBehaviour Host;
            internal Coroutine Routine;
            internal bool Alive;

            public void Kill()
            {
                if (!Alive) return;
                Alive = false;
                if (Routine != null && Host != null)
                {
                    Host.StopCoroutine(Routine);
                    Routine = null;
                }
            }
        }

        /// <summary>from → to 的浮点补间，每帧 apply(value)。返回句柄可 Kill。</summary>
        public static Tween To(
            MonoBehaviour host, float from, float to, float duration,
            Action<float> apply, Ease ease = Ease.OutCubic, Action onComplete = null)
        {
            var t = new Tween { Host = host, Alive = true };
            if (duration <= 0f || apply == null || host == null)
            {
                apply?.Invoke(to);
                t.Alive = false;
                onComplete?.Invoke();
                return t;
            }
            t.Routine = host.StartCoroutine(Run(t, from, to, duration, apply, ease, onComplete));
            return t;
        }

        private static IEnumerator Run(
            Tween t, float from, float to, float duration,
            Action<float> apply, Ease ease, Action onComplete)
        {
            var time = 0f;
            apply(from);
            while (t.Alive && time < duration)
            {
                time += Mathf.Min(Time.deltaTime, 0.05f);
                var k = Mathf.Clamp01(time / duration);
                apply(Mathf.LerpUnclamped(from, to, Evaluate(k, ease)));
                yield return null;
            }
            if (t.Alive)
            {
                t.Alive = false;
                apply(to);
                onComplete?.Invoke();
            }
        }

        public static float Evaluate(float k, Ease ease)
        {
            switch (ease)
            {
                case Ease.InQuad: return k * k;
                case Ease.OutQuad: return 1f - (1f - k) * (1f - k);
                case Ease.InOutQuad:
                    return k < 0.5f ? 2f * k * k : 1f - Mathf.Pow(-2f * k + 2f, 2f) * 0.5f;
                case Ease.InCubic: return k * k * k;
                case Ease.OutCubic: return 1f - Mathf.Pow(1f - k, 3f);
                case Ease.OutBack:
                {
                    const float c1 = 1.70158f;
                    const float c3 = c1 + 1f;
                    var x = k - 1f;
                    return 1f + c3 * x * x * x + c1 * x * x;
                }
                default: return k;
            }
        }
    }
}
