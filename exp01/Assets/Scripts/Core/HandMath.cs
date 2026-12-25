using UnityEngine;

namespace Exp01.Core
{
    /// <summary>MediaPipe 21 点手部模型的关键索引。</summary>
    public static class HandLandmark
    {
        public const int Wrist = 0;
        public const int IndexMcp = 5;
        public const int MiddleMcp = 9;
        public const int RingMcp = 13;
        public const int PinkyMcp = 17;

        /// <summary>四指指尖（不含拇指），拳/掌判定用。</summary>
        public static readonly int[] LongFingertips = { 8, 12, 16, 20 };

        /// <summary>掌心近似点：手腕 + 四个手指根的质心。</summary>
        public static readonly int[] PalmPoints = { Wrist, IndexMcp, MiddleMcp, RingMcp, PinkyMcp };
    }

    /// <summary>摄像头图像空间的原始手（x/y 均为 0..1，y 朝下）。</summary>
    public struct RawHand
    {
        public bool tracked;
        public bool isLeft;
        public Vector2[] points;
    }

    /// <summary>映射到 Unity 世界平面（z=0）后的手。</summary>
    public struct WorldHand
    {
        public bool tracked;
        public bool isLeft;
        public Vector3[] points;
        public Vector3 palmCenter;
        /// <summary>掌长（腕到中指根），世界单位。</summary>
        public float palmSize;
        /// <summary>四指尖到腕距离 ÷ 掌长：真手实测 拳≈0.9-1.2，张开≈2.0+。</summary>
        public float fistRatio;
    }

    /// <summary>手几何计算。RawHand（Vector2）与 WorldHand（Vector3）各一套，避免装箱。</summary>
    public static class HandMath
    {
        public const int PointCount = 21;

        public static Vector2 PalmCenter(Vector2[] p)
        {
            var sum = Vector2.zero;
            foreach (var i in HandLandmark.PalmPoints) sum += p[i];
            return sum / HandLandmark.PalmPoints.Length;
        }

        public static float PalmSize(Vector2[] p) =>
            Vector2.Distance(p[HandLandmark.Wrist], p[HandLandmark.MiddleMcp]);

        public static float FistRatio(Vector2[] p)
        {
            var palm = PalmSize(p);
            if (palm < 1e-5f) return 5f;
            var wrist = p[HandLandmark.Wrist];
            float sum = 0f;
            foreach (var i in HandLandmark.LongFingertips) sum += Vector2.Distance(p[i], wrist);
            return sum / (HandLandmark.LongFingertips.Length * palm);
        }

        public static Vector3 PalmCenter(Vector3[] p)
        {
            var sum = Vector3.zero;
            foreach (var i in HandLandmark.PalmPoints) sum += p[i];
            return sum / HandLandmark.PalmPoints.Length;
        }

        public static float PalmSize(Vector3[] p) =>
            Vector3.Distance(p[HandLandmark.Wrist], p[HandLandmark.MiddleMcp]);

        public static float FistRatio(Vector3[] p, float palmSize)
        {
            if (palmSize < 1e-5f) return 5f;
            var wrist = p[HandLandmark.Wrist];
            float sum = 0f;
            foreach (var i in HandLandmark.LongFingertips) sum += Vector3.Distance(p[i], wrist);
            return sum / (HandLandmark.LongFingertips.Length * palmSize);
        }
    }

    /// <summary>手部数据生产者。实现：MediaPipeHandSource（真实）、FakeHandSource（调试）。</summary>
    public interface IHandSource
    {
        /// <summary>每帧由 HandTrackingManager 调用；异步实现可以为空操作。</summary>
        void Tick();
        RawHand Left { get; }
        RawHand Right { get; }
        bool AnyTracked { get; }
    }
}
