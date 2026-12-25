using UnityEngine;
using Exp01.Util;

namespace Exp01.Particles
{
    /// <summary>每帧由 Director 喂进来的行为参数，全部为 0..1 或世界坐标。</summary>
    public struct ParticleParams
    {
        public Vector3 center;
        /// <summary>聚拢强度（0..1，双手靠的越近越强）。</summary>
        public float gather;
        /// <summary>凝聚成种子程度（0..1，握拳驱动）。</summary>
        public float condense;
        /// <summary>待机漂浮强度（0..1）。</summary>
        public float turbulence;
    }

    /// <summary>
    /// CPU 模拟的粒子场：聚 / 散 / 凝 / 爆全部在这一个类。
    /// 位置自管数组积分，每帧仅 SetParticles 写回（不依赖引擎内力场，行为精确可控）。
    /// </summary>
    [DefaultExecutionOrder(-20)]
    [RequireComponent(typeof(ParticleSystem))]
    public class ParticleField : MonoBehaviour
    {
        [Header("规模")]
        [SerializeField] private int _count = 2000;
        [SerializeField] private float _fieldRadius = 4.5f;
        [Tooltip("z 方向压扁，让云更像一个盘面")]
        [SerializeField] private float _fieldFlatness = 0.4f;

        [Header("力（手感调参区）")]
        [Tooltip("拉回自身 home 点的弹簧")]
        [SerializeField] private float _homeSpring = 0.9f;
        [Tooltip("待机漂浮强度（Perlin 漂移幅度）")] [SerializeField] private float _turbulenceAmp = 2.4f;
        [Tooltip("聚拢时吸向中心的拉力")] [SerializeField] private float _gatherPull = 5.5f;
        [Tooltip("聚拢时绕中心的涡旋切向力，出金色旋涡感")] [SerializeField] private float _gatherSwirl = 1.6f;
        [Tooltip("凝聚时收向种子的拉力")] [SerializeField] private float _condensePull = 30f;
        [Tooltip("凝聚目标半径（condense=1 时种子附近的光环）")] [SerializeField] private float _condenseRadius = 0.16f;
        [Tooltip("速度阻尼（指数衰减率）")] [SerializeField] private float _damping = 3.4f;
        [Tooltip("速度上限")] [SerializeField] private float _maxSpeed = 20f;
        [Tooltip("爆散冲量速度")] [SerializeField] private float _burstSpeed = 15f;

        [Header("外观")]
        [SerializeField] private Color _colorCore = new Color(1f, 0.84f, 0.42f);
        [SerializeField] private Color _colorEdge = new Color(1f, 0.55f, 0.16f);
        [SerializeField] private float _sizeMin = 0.05f;
        [SerializeField] private float _sizeMax = 0.11f;

        public ParticleParams Current { get; private set; }

        private ParticleSystem _ps;
        private ParticleSystem.Particle[] _particles;
        private Vector3[] _pos, _vel, _home;
        private float[] _seed, _size;
        private bool _init;

        /// <summary>由 ParticleDirector 每帧（更早的执行顺序）调用。</summary>
        public void ApplyParams(ParticleParams p) => Current = p;

        /// <summary>向四周爆散的径向冲量（strength 0..1）。</summary>
        public void Burst(float strength)
        {
            EnsureInit();
            strength = Mathf.Clamp01(strength);
            var c = Current.center;
            for (var i = 0; i < _count; i++)
            {
                var dir = _pos[i] - c;
                if (dir.sqrMagnitude < 1e-6f) dir = Random.insideUnitSphere;
                dir.Normalize();
                _vel[i] += dir * (_burstSpeed * strength * (0.35f + 0.65f * Random.value))
                         + Random.insideUnitSphere * (0.3f * _burstSpeed * strength);
            }
        }

        private void Update()
        {
            EnsureInit();
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            var p = Current;
            var damp = Mathf.Exp(-_damping * dt);
            var noiseT = Time.time * 0.18f;

            for (var i = 0; i < _count; i++)
            {
                // home 点随 Perlin 噪声漂移（待机时的"呼吸"漂浮）
                var home = _home[i] + new Vector3(
                    Mathf.PerlinNoise(_seed[i], noiseT) - 0.5f,
                    Mathf.PerlinNoise(_seed[i] + 37.7f, noiseT) - 0.5f,
                    Mathf.PerlinNoise(_seed[i] + 91.3f, noiseT) - 0.5f) * (_turbulenceAmp * (0.25f + 0.75f * p.turbulence));

                var acc = (home - _pos[i]) * _homeSpring;

                if (p.gather > 0.001f)
                {
                    var toCenter = p.center - _pos[i];
                    acc += toCenter * (_gatherPull * p.gather);
                    // 绕中心的切向力：聚拢时带旋涡感
                    acc += new Vector3(-toCenter.y, toCenter.x, toCenter.z * 0.2f) * (_gatherSwirl * p.gather);
                }

                if (p.condense > 0.001f)
                {
                    // 目标：中心附近半径随 condense 收缩的小球（种子周围的光尘）
                    var dir = _pos[i] - p.center;
                    var targetRadius = _condenseRadius + (1f - p.condense) * 2.2f;
                    var target = p.center + dir.normalized * targetRadius;
                    acc += (target - _pos[i]) * (_condensePull * p.condense);
                }

                _vel[i] += acc * dt;
                _vel[i] *= damp;
                var speed = _vel[i].magnitude;
                if (speed > _maxSpeed) _vel[i] *= _maxSpeed / speed;
                _pos[i] += _vel[i] * dt;

                _particles[i].position = _pos[i];
                _particles[i].startSize = _size[i] * (1f - 0.72f * p.condense);
            }

            _ps.SetParticles(_particles, _count);
        }

        private void EnsureInit()
        {
            if (_init) return;
            _init = true;

            _ps = GetComponent<ParticleSystem>();
            var main = _ps.main;
            main.loop = false;
            main.playOnAwake = true;
            main.startLifetime = 99999f; // 永不消亡：粒子生灭完全自管
            main.startSpeed = 0f;
            main.startSize = 1f;
            main.maxParticles = _count;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = _ps.emission;
            emission.rateOverTime = 0f;

            var renderer = GetComponent<ParticleSystemRenderer>();
            renderer.material = GlowAssets.AdditiveMaterial();

            _particles = new ParticleSystem.Particle[_count];
            _pos = new Vector3[_count];
            _vel = new Vector3[_count];
            _home = new Vector3[_count];
            _seed = new float[_count];
            _size = new float[_count];

            var origin = transform.position;
            for (var i = 0; i < _count; i++)
            {
                var ball = Random.insideUnitSphere;
                _home[i] = origin + new Vector3(ball.x, ball.y, ball.z * _fieldFlatness) * _fieldRadius;
                _pos[i] = _home[i] + Random.insideUnitSphere * 0.25f;
                _vel[i] = Vector3.zero;
                _seed[i] = Random.value * 137f;
                _size[i] = Random.Range(_sizeMin, _sizeMax);

                _particles[i].position = _pos[i];
                _particles[i].velocity = Vector3.zero;
                _particles[i].startColor = Color.Lerp(_colorCore, _colorEdge, Random.value);
                _particles[i].startSize = _size[i];
                _particles[i].startLifetime = 99999f;
                _particles[i].remainingLifetime = 99999f;
                _particles[i].randomSeed = (uint)Random.Range(1, int.MaxValue);
            }

            _ps.Clear();
            _ps.Emit(_count);
            _ps.SetParticles(_particles, _count);
        }
    }
}
