# 实验01 · 安装与验收手册

> 照着做即可。遇到问题查最下面的排查表。

## 第 0 步 · 打开工程（约 5 分钟）

1. Unity Hub → **Add project from disk** → 选 `24_term/exp01/`（版本已钉死 **6000.3.28f1**，本机已安装该编辑器）。
2. 首次打开会自动解析 URP 17.0.3 等包，等 Console 安静、无红色报错。
3. 菜单 **24Term → Setup Exp01 Scene**：
   - 自动尝试创建 URP 资产（`Assets/Settings/Exp01_URP.asset`）并设为默认管线；
   - 若自动创建失败（Console 有黄字提示），手动两下：**Assets → Create → Rendering → URP Asset (with Universal Renderer)** → 命名后拖进 **Project Settings → Graphics → Render Pipeline Asset**。不配 URP 也能跑（Built-in 渲染，只是没有 Bloom 辉光）。
   - 场景自动生成并保存为 `Assets/Scenes/Exp01.unity`。
4. **Play**。

### M0 验收
- [ ] Game 视图看到摄像头画面（镜像、压暗），画面上方漂浮金色粒子云；
- [ ] 因为还没装 MediaPipe，`FakeHandSource` 自动演示：两只假手每 7 秒一次「靠近→分开」循环，粒子跟着聚/散，HUD 提示如何启用 MediaPipe；
- [ ] **Tab** 启用键盘模拟器后：**Q**（按住）聚拢、**E** 爆散、**F**（按住）凝成种子、**G** 释放——这就是 M3 的手感调参环境。

## 第 1 步 · 安装 MediaPipe 插件（M1，约 10 分钟）

1. 下载 [MediaPipeUnityPlugin v0.16.3](https://github.com/homuler/MediaPipeUnityPlugin/releases/tag/v0.16.3) 的 **`.unitypackage`** 资产（Releases 页面 7 个资产里选 `MediaPipeUnityPlugin.*.unitypackage`；嫌大也可选 `com.github.homuler.mediapipe-*.tgz` 用 Package Manager 的 *add package from tarball* 导入）。
2. 双击 unitypackage → 全部导入（约 200MB，含各平台原生库）。
3. **Edit → Project Settings → Player → Other Settings → Scripting Define Symbols**，追加：`MEDIAPIPE_ENABLED`
   （定义后 `Assets/MediaPipeBridge/MediaPipeHandSource.cs` 才参与编译——这是没装插件也保持工程可编译的隔离机制。）
4. 等待重编译。模型文件已就位：`Assets/StreamingAssets/models/hand_landmarker.task`（若丢失，重下：
   `curl -L -o exp01/Assets/StreamingAssets/models/hand_landmarker.task https://storage.googleapis.com/mediapipe-models/hand_landmarker/hand_landmarker/float16/latest/hand_landmarker.task`）。
5. 再 Play：HUD 的「手数据源」应显示 `MediaPipeHandSource`（Bootstrap 在插件可用时自动禁用 FakeHandSource，不用手动切换）。

### M1 验收
- [ ] 双手入镜，HUD 上两手各 21 个骨架点（左绿右蓝）跟手稳定；
- [ ] 快速挥手无拖影/抖动；`Status` 显示「运行中 · 2 只手」；
- [ ] Statistics 面板 ≥30fps（CPU 推理）。

## 第 2 步 · 调阈值（M2，对着 HUD 调）

Play 后观察 HUD 三行指标，对着调 `GestureRecognizer` 组件上的 `thresholds`：

| 指标 | 含义 | 默认阈值 |
|---|---|---|
| `fistRatio`（左/右） | 四指尖到腕距离 ÷ 掌长。真手：握拳 ≈0.9–1.2，张开 ≈2.0+ | 进入 <1.25，解除 >1.45 |
| `distanceRatio` | 双掌心距离 ÷ 掌长 | 聚拢 <1.6，解除 >2.6；分开速度 >1.6/s 触发爆散 |
| 状态行 | `Idle / Gathering / Condensing` | 持续 0.15s 才切换 |

### M2 验收
- [ ] 五个手势（靠近/分开/双拳/张开/离开画面）各试 10 次，无误触发、无漏触发；
- [ ] 半握拳、握住水杯不误触发凝聚（滞回+持续时间去抖兜底）。

## 第 3 步 · M4 联调验收 ⭐ 第一个验收目标

对着摄像头完整做一遍剧本，连续 2 分钟：

- [ ] **靠近** → 粒子聚向双手中点，带轻微涡旋感，中心随手实时移动；
- [ ] **快速分开** → 粒子爆散（慢慢分开不爆，只有快速分开才爆——分离速度阈值）；
- [ ] **双手握拳** → 约 0.8s 凝聚成一粒发光种子（呼吸脉动）；
- [ ] **张开手掌** → 种子 punch 弹一下后爆散成粒子云；
- [ ] **突然离开画面** → 画面冻结 1 秒，然后粒子缓缓散回待机云。

## 第 4 步 · M5 打磨

- [ ] 微调 `ParticleField`：`_gatherSwirl`（涡旋）、`_turbulenceAmp`（待机漂浮）、`_burstSpeed`（爆散力度）；
- [ ] 微调 `ParticleDirector`：`_gatherSmoothing`、`_centerFollowRate`、凝聚/释放时长；
- [ ] URP Bloom：`BloomVolume` 上调 intensity（1.0–2.0）让金色更「燃」；
- [ ] 全程 ≥60fps。

## 排查表

| 症状 | 处理 |
|---|---|
| Play 后摄像头画面黑 | 被其他应用占用（QQ/微信/wechat 常见）。`fuser -v /dev/video0` 看占用；或 `ls /dev/video*` 确认设备存在（笔记本一般 video0） |
| Console 报 `DllNotFoundException: mediapipe_unity` | unitypackage 没导全（原生库缺失），重新导入；确认用的 v0.16.3 而不是旧版包 |
| HUD 一直显示 `未检测到手` | 光线太暗 / 手离摄像头太远；确认 `MediaPipeHandSource.Status` 无红色报错（模型路径、StreamingAssets 完整） |
| 帧率低于 30 | 在 `MediaPipeHandSource` 上把 Delegate 改 GPU（Linux 下 MediaPipe GPU delegate 可用；不行再退回 CPU 并降低 WebcamFeed 分辨率） |
| URP 自动创建失败 / 画面全粉 | 用手动路径：Assets → Create → Rendering → URP Asset (with Universal Renderer)，拖到 Graphics 设置；Bloom 需要相机勾 **Post Processing**（脚本已自动创建全局 Volume，相机组件上的勾也要勾上——Setup 菜单会尝试勾） |
| 粒子没有辉光只有亮斑 | Bloom 没生效：确认 Project Settings → Graphics 指向 Exp01_URP，相机勾了 Post Processing |
| `MEDIAPIPE_ENABLED` 加了但桥接不编译 | 加完后 Unity 需重新编译：Ctrl+R 或重开工程；确认拼写无误 |

## 工程结构速查

```
Assets/Scripts/Core/       HandMath（21点索引/掌心/拳比）、OneEuroFilter、HandTrackingManager（映射+平滑）、IHandSource
Assets/Scripts/Gesture/    GestureTypes（枚举/帧/事件/IGestureProvider）、GestureRecognizer（状态机）
Assets/Scripts/Particles/  ParticleField（CPU 粒子模拟）、SeedVisual（发光种子）、GlowAssets（运行时生成光晕贴图）
Assets/Scripts/Director/   MiniTween（内置补间）、ParticleDirector（事件→动画 联调层）
Assets/Scripts/Input/      WebcamFeed、FakeHandSource、KeyboardGestureSimulator
Assets/Scripts/UI/         DebugHUD（F1）
Assets/Scripts/            ExperimentBootstrap（Awake 幂等装配全场景）
Assets/Editor/             Exp01SceneSetup（24Term 菜单）
Assets/MediaPipeBridge/    MediaPipeHandSource（需 MEDIAPIPE_ENABLED）
Assets/Shaders/            AdditiveGlow.shader（URP + Built-in 双通道）
```
