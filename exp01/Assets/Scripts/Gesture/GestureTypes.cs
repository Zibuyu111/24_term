using System;
using UnityEngine;

namespace Exp01.Gesture
{
    /// <summary>离散手势状态（连续量见 GestureFrame.gatherStrength）。</summary>
    public enum GestureState
    {
        /// <summary>画面里没有手。</summary>
        NoHands,
        /// <summary>有手，无特殊手势。</summary>
        Idle,
        /// <summary>双手靠拢中（聚）。</summary>
        Gathering,
        /// <summary>握拳凝聚中（种子成形）。</summary>
        Condensing,
    }

    public enum GestureEventType
    {
        HandsFound,
        HandsLost,
        GatherStart,
        GatherEnd,
        /// <summary>粒子向四周爆散（快速分开 / 张掌释放）。</summary>
        Burst,
        CondenseStart,
        CondenseEnd,
    }

    public struct GestureEvent
    {
        public GestureEventType type;
        /// <summary>事件强度（Burst: 0..1；CondenseEnd: 释放爆散强度）。</summary>
        public float strength;
        public Vector3 center;
    }

    /// <summary>每帧由 provider 产出的手势快照。</summary>
    public struct GestureFrame
    {
        public GestureState state;
        public Vector3 center;
        /// <summary>双掌心距离 ÷ 掌长；无双手为 -1。</summary>
        public float distanceRatio;
        /// <summary>0..1 连续聚拢强度（由距离平滑映射，非开关量）。</summary>
        public float gatherStrength;
        public bool condensing;
        public float fistRatioLeft;
        public float fistRatioRight;
        public bool leftTracked;
        public bool rightTracked;
    }

    /// <summary>
    /// 手势提供者：ParticleDirector 的唯一输入口。
    /// 真实实现 = GestureRecognizer；调试实现 = KeyboardGestureSimulator（Tab 启用后接管）。
    /// </summary>
    public interface IGestureProvider
    {
        bool Active { get; }
        GestureFrame Frame { get; }
        event Action<GestureEvent> OnGestureEvent;
    }
}
