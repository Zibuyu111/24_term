using System;
using UnityEngine;
using Exp01.Core;

namespace Exp01.Gesture
{
    /// <summary>手势阈值。全部为「除以掌长」的归一化量，与手离摄像头的远近无关。</summary>
    [Serializable]
    public class GestureThresholds
    {
        [Header("拳 / 掌判定（指尖到腕距离 ÷ 掌长。真手：拳≈0.9-1.5，张开≈2.0+）")]
        [Tooltip("低于该值判定为握拳（进入）。拳对摄像头时指关节被遮挡，模型估值偏高，1.25 常够不到")]
        public float fistEnter = 1.45f;
        [Tooltip("高于该值才解除握拳（滞回，防半握抖动）")]
        public float fistExit = 1.7f;
        [Tooltip("高于该值判定为张开手掌")]
        public float palmOpenEnter = 1.75f;
        [Tooltip("低于该值才解除张开手掌")]
        public float palmOpenExit = 1.55f;

        [Header("双手距离（双掌心距离 ÷ 掌长）")]
        [Tooltip("低于该值进入聚拢")]
        public float gatherEnter = 1.8f;
        [Tooltip("高于该值才退出聚拢")]
        public float gatherExit = 2.6f;
        [Tooltip("分开速度超过该值（掌长/秒）才触发爆散。推理延迟会摊薄速度峰值，1.6 实测偏严")]
        public float burstSeparationSpeed = 1.2f;

        [Header("去抖：进入状态需持续该时长")]
        public float holdTime = 0.15f;
    }

    /// <summary>
    /// 手势状态机：WorldHand → 状态 + 事件。
    /// 三重去抖：滞回阈值 + 持续时间（进入需保持，解除即时）+ 丢手冻结（由 Director 处理）。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class GestureRecognizer : MonoBehaviour, IGestureProvider
    {
        public GestureThresholds thresholds = new GestureThresholds();
        [Tooltip("需要双手同时握拳才凝聚（更不易误触发；关掉则单手握拳即可）")]
        public bool requireBothHandsForFist = true;

        public bool Active => isActiveAndEnabled;
        public GestureFrame Frame { get; private set; }
        public event Action<GestureEvent> OnGestureEvent;

        private HandTrackingManager _tracking;

        // 单手拳判定（滞回 + 持续时间）
        private bool _fistL, _fistR;
        private float _fistHoldL, _fistHoldR;
        private bool _fistRawL, _fistRawR;

        // 提交后的状态
        private bool _condensing, _gathering, _bothTracked;
        private float _condenseHold, _gatherHold;
        private bool _condenseRaw, _gatherRaw;

        private float _prevValidRatio = float.PositiveInfinity; // 最近一次双手都在时的距离比（丢帧期间保持）
        private float _ratioSpeed;
        private float _lastBurstTime = -10f;
        private Vector3 _center;

        private void Update()
        {
            if (_tracking == null)
                _tracking = FindFirstObjectByType<HandTrackingManager>();
            if (_tracking == null)
            {
                NoHands();
                return;
            }

            var L = _tracking.Left;
            var R = _tracking.Right;
            var both = L.tracked && R.tracked;
            var any = L.tracked || R.tracked;

            // —— 单手握拳（滞回 + 进入保持 holdTime） ——
            _fistRawL = L.tracked && L.fistRatio < (_fistL ? thresholds.fistExit : thresholds.fistEnter);
            _fistRawR = R.tracked && R.fistRatio < (_fistR ? thresholds.fistExit : thresholds.fistEnter);
            _fistL = Commit(_fistRawL, ref _fistHoldL, _fistL);
            _fistR = Commit(_fistRawR, ref _fistHoldR, _fistR);

            bool fistSignal = requireBothHandsForFist ? _fistL && _fistR : _fistL || _fistR;
            var newCondensing = Commit(fistSignal, ref _condenseHold, _condensing);

            // —— 双手距离与分离速度 ——
            // 速度基于最近一帧「有效」距离比：快速分开时常丢跟踪 1-2 帧，
            // 若直接用上一帧（此时为无穷大）会把速度抹成负数，爆散就永远差一点。
            float ratio = both ? DistanceRatio(L, R) : float.PositiveInfinity;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            _ratioSpeed = both && !float.IsInfinity(_prevValidRatio)
                ? (ratio - _prevValidRatio) / dt
                : 0f;
            if (both) _prevValidRatio = ratio;

            bool rawGather = both && ratio < (_gathering ? thresholds.gatherExit : thresholds.gatherEnter);
            var newGathering = Commit(rawGather, ref _gatherHold, _gathering);

            _center = UpdateCenter(L, R, _center);

            // —— 事件 ——
            if (both && !_bothTracked) Emit(GestureEventType.HandsFound);
            if (!any && _bothTracked) Emit(GestureEventType.HandsLost);

            if (newCondensing && !_condensing) Emit(GestureEventType.CondenseStart);
            if (!newCondensing && _condensing)
            {
                // 释放时的爆散强度：张开手掌则更猛
                bool palmsOpen = PalmOpen(L) && PalmOpen(R);
                Emit(GestureEventType.CondenseEnd, palmsOpen ? 1f : 0.4f);
            }

            var burstFired = false;
            if (newGathering && !_gathering && !newCondensing) Emit(GestureEventType.GatherStart);
            if (!newGathering && _gathering)
            {
                Emit(GestureEventType.GatherEnd);
                // 聚拢中快速分开 → 爆散；强度随分离速度提升
                if (both && _ratioSpeed > thresholds.burstSeparationSpeed)
                {
                    _lastBurstTime = Time.time;
                    burstFired = true;
                    Emit(GestureEventType.Burst, BurstStrength());
                }
            }

            // 快速分开兜底：不要求先进入聚拢状态（从中间距离甩开也能爆散），节流 0.35s 防连发
            if (!burstFired && both && !newCondensing
                && _ratioSpeed > thresholds.burstSeparationSpeed
                && Time.time - _lastBurstTime > 0.35f)
            {
                _lastBurstTime = Time.time;
                Emit(GestureEventType.Burst, BurstStrength());
            }

            _gathering = newGathering;
            _condensing = newCondensing;
            _bothTracked = both;

            // —— 帧快照 ——
            float gatherStrength = both
                ? 1f - Mathf.SmoothStep(thresholds.gatherEnter, thresholds.gatherExit, ratio)
                : 0f;
            if (newCondensing) gatherStrength = 1f;

            Frame = new GestureFrame
            {
                state = !any ? GestureState.NoHands
                    : newCondensing ? GestureState.Condensing
                    : newGathering ? GestureState.Gathering
                    : GestureState.Idle,
                center = _center,
                distanceRatio = both ? ratio : -1f,
                gatherStrength = gatherStrength,
                condensing = newCondensing,
                fistRatioLeft = L.tracked ? L.fistRatio : -1f,
                fistRatioRight = R.tracked ? R.fistRatio : -1f,
                leftTracked = L.tracked,
                rightTracked = R.tracked,
            };
        }

        private void NoHands()
        {
            if (_bothTracked) Emit(GestureEventType.HandsLost);
            _bothTracked = false;
            Frame = new GestureFrame { state = GestureState.NoHands, center = _center };
        }

        /// <summary>进入需持续 holdTime，解除即时。防误触发主要防"进入"。</summary>
        private bool Commit(bool raw, ref float hold, bool committed)
        {
            if (raw == committed) { hold = 0f; return committed; }
            if (!raw) { hold = 0f; return false; }
            hold += Time.deltaTime;
            if (hold >= thresholds.holdTime) { hold = 0f; return true; }
            return committed;
        }

        private static float DistanceRatio(WorldHand l, WorldHand r)
        {
            var avgPalm = (l.palmSize + r.palmSize) * 0.5f;
            return avgPalm < 1e-5f ? float.PositiveInfinity
                : Vector3.Distance(l.palmCenter, r.palmCenter) / avgPalm;
        }

        private bool PalmOpen(WorldHand h) => h.tracked && h.fistRatio > thresholds.palmOpenExit;

        /// <summary>爆散强度：超过阈值越多越猛，0.45 起步。</summary>
        private float BurstStrength() => Mathf.Clamp01(
            0.45f + 0.55f * (_ratioSpeed - thresholds.burstSeparationSpeed)
                  / thresholds.burstSeparationSpeed);

        private static Vector3 UpdateCenter(WorldHand l, WorldHand r, Vector3 fallback)
        {
            if (l.tracked && r.tracked) return (l.palmCenter + r.palmCenter) * 0.5f;
            if (l.tracked) return l.palmCenter;
            if (r.tracked) return r.palmCenter;
            return fallback;
        }

        private void Emit(GestureEventType type, float strength = 1f)
        {
            OnGestureEvent?.Invoke(new GestureEvent { type = type, strength = strength, center = _center });
        }
    }
}
