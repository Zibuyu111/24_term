# 24_term · 交互实验仓库

一个学期制的交互实验仓库：每个实验一个 Unity 工程 + 一份计划文档 + 一份安装/验收文档。

## 目录结构

```
24_term/
├── README.md                    ← 你在这里
├── docs/                         ← 所有实验的文档
│   ├── experiment-01-plan.md     ← 实验01 计划（架构 / 里程碑 / 风险）
│   └── experiment-01-setup.md    ← 实验01 安装与验收手册（照着做即可）
└── exp01/                        ← 实验01 的 Unity 工程根目录（Unity Hub 直接 Add 这个文件夹）
    └── Assets/
        ├── Scripts/              ← 全部 C# 源码（分层：Core / Gesture / Particles / Director / Input / UI）
        ├── Editor/               ← 编辑器一键装配菜单（24Term → Setup Exp01 Scene）
        ├── MediaPipeBridge/      ← MediaPipe 桥接（未定义 MEDIAPIPE_ENABLED 时整文件不编译）
        └── StreamingAssets/models/hand_landmarker.task  ← MediaPipe 手部模型（已下载好）
```

## 快速开始（实验01）

1. Unity Hub → Add project from disk → 选择 `exp01/` → 用 **Unity 6000.3.28f1** 打开（本机已安装）。
2. 等待首次编译（会自动下载 URP 17.0.3 等包）。
3. 菜单 **24Term → Setup Exp01 Scene** → 自动生成并保存场景。
4. 按 **Play**：无 MediaPipe 插件时自动用 FakeHandSource 演示聚/散循环；装好插件后即可真实双手驱动。
5. 完整步骤、MediaPipe 插件安装与验收清单见 `docs/experiment-01-setup.md`。

## 实验列表

| # | 名称 | 状态 | 验收目标 |
|---|------|------|----------|
| 01 | 双手唤醒粒子（MediaPipe + Unity Particle System） | 🚧 进行中 | 摄像头识别双手 → 聚拢/爆散/握拳成种/张掌散种 |

## 操作速查（实验01 运行时）

| 按键 | 作用 |
|------|------|
| `Tab` | 启用/关闭键盘手势模拟器（接管真实手势） |
| `Q`（按住） | 模拟双手聚拢 |
| `E` | 模拟爆散 |
| `F`（按住） | 模拟握拳凝聚成种子 |
| `G` | 模拟张掌释放种子 |
| `F1` | 调试 HUD 开关（状态 + 原始指标 + 骨架点） |
