# 实验01 · 双手唤醒粒子 —— 实施计划

> 状态：🚧 开发中 · 目标：打通「摄像头输入 → 手势识别 → 粒子控制 → 动画驱动」四个基础模块
> 工程位置：`exp01/`（Unity 6000.3.28f1 + URP 17.0.3）· 验收手册：[experiment-01-setup.md](experiment-01-setup.md)

## 预期效果（验收目标）

1. 打开程序，摄像头识别双手（HUD 上能看到骨架点）。
2. 双手靠近，金色粒子向中心（双手中点）聚集。
3. 双手快速分开，粒子向四周爆散。
4. 双手握拳，粒子逐渐凝聚成一粒发光的种子。
5. 张开手掌，种子重新化作粒子爆散。

成功标准：四个模块（输入/识别/粒子/动画）全部打通，且以上 5 个效果能连续、稳定地演示。

---

## 数据流架构（核心设计原则：三层解耦）

```
摄像头 WebcamTexture
   │
   ▼
[IHandSource]  ────────────── MediaPipeHandSource（真实，LIVE_STREAM 回调）
   │  RawHand(21×2 归一化点)  └─ FakeHandSource（调试：无摄像头跑通全管线）
   ▼
HandTrackingManager           归一化坐标 → 世界平面（镜像/翻Y） + One Euro 平滑
   │  WorldHand(世界坐标 + palmCenter + fistRatio)
   ▼
GestureRecognizer             拳/掌/距离判定（阈值+滞回+持续时间三重去抖）→ GestureFrame + GestureEvent
   │
   ▼                    （另一条平行支线：KeyboardGestureSimulator，IGestureProvider 调试实现）
ParticleDirector              事件 → 补间动画（凝聚 InQuad 0.8s / 释放 OutCubic 0.45s）；连续量 → 指数平滑
   │  ParticleParams(center, gather, condense, turbulence)
   ▼
ParticleField                 CPU 每帧模拟 2000 粒子：home漂移/聚拢涡旋/凝聚/爆散冲量
   +
SeedVisual                    发光种子（quad billboard，condense 驱动显形 + 呼吸）
```

**关键决策：粒子层不直接读摄像头数据，只听 `IGestureProvider` 的帧与事件。** 因此手感调参可以用键盘模拟器（Q聚/E爆/F拳/G掌）独立完成——手感是这类项目最大的时间黑洞，解耦后调手感时不用对着摄像头挥手。MediaPipe 桥接用 `MEDIAPIPE_ENABLED` 编译宏隔离，插件未导入时工程照常编译、用假手演示。

## 技术选型（已按本机环境定案）

| 项 | 选择 | 依据 |
|---|---|---|
| Unity | **6000.3.28f1** | 本机已安装（编辑器在 `~/Unity/Hub/Editor/`） |
| 渲染管线 | **URP 17.0.3** | 官方模板钦定版本；金色粒子需要 Bloom |
| 手部追踪 | **MediaPipeUnityPlugin v0.16.3**（homuler） | Tasks API `HandLandmarker`，支持 Unity 6，预编译包无需自行编译 MediaPipe |
| 模型 | `hand_landmarker.task`（float16, 7.8MB） | 已下载至 `exp01/Assets/StreamingAssets/models/`，桥接层用 `modelAssetBuffer` 直读 |
| 动画驱动 | **内置 MiniTween**（~100 行补间工具） | 计划原文用 DOTween；为保证零依赖开箱即编译，先用内置工具（缓动接口对齐），想换 DOTween 时只动 `ParticleDirector` 一处 |
| 粒子 | Unity Particle System + **CPU 模拟**（GetParticles/SetParticles 均不调，直接 SetParticles 写回） | 2000 粒子量级 CPU 富余，参数化行为精确可控 |
| 平滑 | **One Euro Filter** | 快速移动低延迟、静止低抖动，~40 行 |

## 里程碑

### M0 — 环境搭建 ✅（代码已就位，见 setup 文档）
- [x] 工程骨架（URP 17.0.3 / ugui 2.0.0 / ProjectVersion 钉死 6000.3.28f1）
- [x] `WebcamFeed`：摄像头画面镜像 + 压暗铺满背景
- [x] 一键装配菜单 `24Term → Setup Exp01 Scene`（自动生成场景 + 尝试配置 URP 资产）
- **验收**：Play 后 Game 视图看到摄像头画面；无插件时 FakeHandSource 自动演示聚散循环

### M1 — 手部追踪管线
- [x] `HandLandmarker` 桥接（numHands=2，LIVE_STREAM 异步回调，结果锁保护）
- [x] 坐标映射：归一化 → 世界平面（镜像 X、翻转 Y、正交相机平面）
- [x] One Euro 平滑（静止防抖、挥动防拖影）
- [x] 调试可视化：HUD 骨架点 + 实时指标
- **验收**：双手 42 点稳定跟踪，快速挥动无明显漂移，≥30fps

### M2 — 手势状态机
- [x] 三个归一化度量（全部除以掌长，与远近无关）：拳比（四指尖到腕/掌长）、掌比、双手距离比
- [x] 状态：`NoHands / Idle / Gathering / Condensing` + 事件 `GatherStart/GatherEnd/Burst/CondenseStart/CondenseEnd/HandsFound/HandsLost`
- [x] 三重去抖：滞回阈值（拳 <1.25 进入 / >1.45 解除；距离 <1.6 / >2.6）+ 持续 0.15s 才提交 + 丢手冻结 1s（冻结期不衰减任何参数）
- **验收**：五个手势连续使用 2 分钟无误触发

### M3 — 粒子系统
- [x] 金色 Additive 粒子 + URP Bloom（shader 双 SubShader，Built-in 下也能渲染）
- [x] `ParticleField` CPU 模拟：home 弹簧 + Perlin 漂移（待机活）、聚拢拉力+涡旋切向力、凝聚拉力+半径收缩、爆散径向冲量
- [x] `KeyboardGestureSimulator`（Tab 启用）+ `FakeHandSource`（F=拳 G=掌 自动聚散循环）
- **验收**：不接摄像头，纯键盘调出四种形态且手感舒服（**不过关不进 M4**）

### M4 — 联调 ⭐ 第一个验收目标
- [x] Director 订阅事件：凝聚 InQuad 0.8s；释放 OutCubic 0.45s + 0.5 强度爆散；中心指数跟随（12/s）
- [x] 连续量：gatherStrength → 平滑聚拢强度；爆散强度随分离速度（≥1.6 掌长/s 触发，上限 clamp）
- [x] 丢手冻结 1s 后缓缓散回 Idle
- **验收**：预期效果 1–5 全部达成

### M5 — 种子细节 + 打磨
- [x] 种子 = 发光 quad billboard（非 mesh）：condense 驱动显形、正弦呼吸脉动、释放时 punch 回弹
- [ ] 待机漂浮手感微调（Perlin 幅度/频率）
- [ ] 全程 ≥60fps 确认
- **验收**：完整演示流畅、无卡顿

## 已定决策（原待确认问题）

1. **握拳触发**：默认「双手同时握拳」才凝聚（`requireBothHandsForFist` 可切成单手）——意图明确不易误触。
2. **种子载体**：发光 quad + 粒子环绕，不上 mesh——工作量小、效果稳。
3. **部署**：先 Linux 编辑器内演示；打包（Windows 演示）在 M5 之后单独做，MediaPipe 原生库随包分发即可。

## 风险与对策

| 风险 | 对策 |
|---|---|
| MediaPipe 插件与 6000.3 兼容问题 | 桥接层只依赖公开 Tasks API；万一不行退回 v0.14.1 unitypackage 或「Python MediaPipe + OSC」方案（一天可通） |
| 握拳误判（半握、握东西） | 三重去抖 + HUD 实时指标对着调阈值 |
| 双手交叠关键点跳变 | One Euro 平滑 + 丢手冻结 1s |
| CPU 推理帧率不足 | 先 CPU 保稳（float16 模型足够轻），后续切 GPU delegate 只改一个字段 |
| 摄像头被其他应用占用 | setup 文档给了排查命令 |

总工作量：约 4–5 天（M2/M3 可并行，M4 联调为第一验收目标）。
