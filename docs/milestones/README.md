# 一期里程碑与验收计划（M1–M6）

需求基线见 [DESIGN.md](../DESIGN.md)（`R1`–`R16`），网络协议见 [network-protocol.md](../specs/network-protocol.md)，工程与 AOT 配方见 [development.md](../development.md)。本表为里程碑状态唯一权威。

## 总览

| 里程碑 | 名称 | 覆盖需求 | 状态 | 核心出口判据 |
|---|---|---|---|---|
| [M1](M1-工程骨架与AOT基准对齐.md) | 工程骨架与 AOT 基准对齐 | 工程底座 | 已完成 | `Tetris.sln` 构建/单测/依赖守卫跑通；Godot 4.8 `.csproj` 与 `export_presets.cfg` 对齐 AOT 规范；`godot_ai` 本地就绪且被 gitignore/导出排除；Android NativeAOT Release APK 导出冒烟通过 |
| M2 | 纯 C# 核心引擎 + 单元测试 | R1(核心), R4, R7, R8, R10, R11(计算), R13 | 已完成 | 规则、SRS/180° 踢墙、T-Spin/Mini、Hold、Ghost、垃圾行抵消与顶起上限全部有通过的单测 |
| M3 | 程序化渲染、音效与单人模式 | R1, R8, R9, R10, R12, R15(单人) | 已完成 | 可玩马拉松 & 40L Sprint；顶端虚线 Next1、Next4、空心 Ghost、Hold、垃圾行预警条、主棋盘濒危红色外发光双级闪烁与 `ChiptuneBgm` 齐备 |
| M4 | 多端输入系统（键盘/手柄/虚拟按键） | R5, R6 | 已完成 | DAS/ARR/SDF 可调；左右 4+4 多点触控可用；手柄连接自动隐藏虚拟按键并居中放大棋盘 |
| M5 | 局域网 UDP 自动发现与 1v1 ENet 对战 | R2, R3, R11, R12, R13, R14, R15(联机), R16 | 已完成 | 热点直连与同 Wi-Fi 自动发现房间 + 手动 IP 兜底；多局连打赛制（默认 5 局，可配 1/5/10/15/20）；1v1 实时小窗、攻防弹道/抵消爆闪/受击红晕、对手濒危红边、顶起与小局/总结算跑通 |
| M6 | Android NativeAOT Release 发布与真机验收 | R1–R16 全量 | 已完成 | Android `linux-bionic-arm64` Release APK（`E:\learn\keys` 签名）通过真机/热点双机多局 1v1 实战验收；Windows 以开发测试为主 |
| M7 | T-Spin 20 关阶梯练习模式 | R17 | 已完成 | 主菜单入口、5×4 选关与顺序解锁/重玩、20 关纯 C# 题库与 20 条确定性通关单测全绿、进度 AOT 安全持久化 |

---

## M1：工程骨架与 AOT 基准对齐

详细实施规格见 [M1-工程骨架与AOT基准对齐.md](M1-工程骨架与AOT基准对齐.md)。

- **目标**：搭建三工程解决方案与 Godot 4.8.0 C# 最小可运行工程，尽早锁定 NativeAOT 配置与 Godot MCP 插件隔离策略。
- **交付物**：
  - `Directory.Build.props`、`Directory.Packages.props`、`global.json`、`Tetris.sln`、`.gitignore`（忽略 `build/`、`bin/`、`obj/`、`.godot/`、`src/Tetris.Godot/addons/godot_ai/`、`src/Tetris.Godot/addons/.godot_ai_update/`、`src/Tetris.Godot/android/`）。
  - `src/Tetris.Core/Tetris.Core.csproj`（纯 C#，零引擎依赖）与最小占位 `CoreInfo.cs`。
  - `src/Tetris.Core.Tests/Tetris.Core.Tests.csproj`（xUnit，含 `AssemblyDependencyTests` 与 `SmokeTests`）。
  - `src/Tetris.Godot/`（Godot 4.8.0 工程，`project.godot` 锁横屏 `1280×720`、`Tetris.Godot.csproj` 含 AOT 与 `TrimmerRootAssembly`、`export_presets.cfg` 含 Windows Desktop 与 Android 权限、`linux-bionic` 及 `exclude_filter="addons/godot_ai/*"`、`Startup.tscn`/`Startup.cs`）。
  - 本地安装并启用 [`hi-godot/godot-ai`](https://github.com/hi-godot/godot-ai) 插件（不提交 Git）。
- **验收标准**：
  - `dotnet build Tetris.sln` 退出码 0（零警告，含 `TreatWarningsAsErrors=true`）。
  - `dotnet test Tetris.sln` 退出码 0（`AssemblyDependencyTests` 验证 `Tetris.Core` 未引用 `GodotSharp`、`System.Net`、`System.Security.Cryptography`）。
  - `git status` 不追踪 `addons/godot_ai/`；Godot MCP 探活正常。
  - Windows headless JIT `--smoke` 退出码 0（开发测试烟测）。
  - Android NativeAOT（`linux-bionic-arm64`）Release APK 导出冒烟通过（签名 keystore 存放在仓外 `E:\learn\keys\`，环境变量注入；APK 含原生 `.so` 且不含托管 `Tetris.*.dll` / `addons/godot_ai/`）。

## M2：纯 C# 核心方块引擎 + 单元测试

- **目标**：完整实现无 UI 的确定性俄罗斯方块核心库与手写二进制协议层。
- **交付物**：
  - 棋盘（10×40）、方块形状与 4 旋转态、7-Bag 随机出块（纯托管 PRNG）。
  - SRS 90° 与 SRS+ 180° 踢墙表。
  - 3-Corner T-Spin 与 T-Spin Mini 判定（含第 5 踢晋升规则）。
  - Lock Delay（0.5s，最多 15 次重置，下探新低 `minY` 清零重置计数）、重力公式、Soft/Hard Drop。
  - 单周期单次 Hold（`R7`）、`Next[0..3]` 缓冲队列（`R8`）、`ghostY` 计算（`R10`）。
  - Guideline 计分表与对战攻击表（Single/Double/Triple/Tetris/TSpin/Mini/B2B/Combo/PC=10）。
  - 垃圾行 FIFO 队列：消行抵消、同波同列缺口、落块未消行时顶起、单次上限 8 行（`R11`、`R13`）、待生成总数统计（`R12`）。
  - `src/Tetris.Core/Protocol/` 发现信标与 ENet 消息手写小端编解码（含 110 字节 `GridNibbles`）。
- **验收标准**：
  - `dotnet test Tetris.sln` 全绿，单元测试覆盖：7-Bag 完整度、SRS 墙角踢墙与 I 块踢墙、180° 钻洞踢墙、T-Spin Mini vs 正式 T-Spin vs TST 第 5 踢晋升、非旋转落地不误判 T-Spin、Hold 单周期限制与重置、Lock Delay 15 次上限、垃圾行 FIFO 抵消与余量反打、单次顶起上限 8 行与超限保留、Top-Out（Block Out / Lock Out / 顶起溢出）、PC=10、协议所有消息往返字节一致性。

## M3：程序化渲染、音效与单人模式

- **目标**：完成纯程序化画面与音效，跑通单人马拉松与 40L Sprint 完整闭环。
- **交付物**：
  - 主菜单（单人马拉松 / 40L Sprint / 局域网对战 / 设置）。
  - `BoardRenderer`：10×20 可见网格 + 顶端 2 行出生区虚线 `Next[0]` 轮廓（受阻变红预警，`R9`）+ 空心 Ghost 落点（`R10`）+ 霓虹微发光方块。
  - 侧边栏：左侧 `Hold` 框与 `GarbageGauge` 垃圾行预警条（`R12`，含 8 行上限刻度线）；右侧 `Next[0..3]` 预览列表（`R8`）与模式统计卡片。
  - 特效与音频：Hard Drop 拖影、消行闪烁、T-Spin/B2B/Combo/PC 飘字、微震动、主棋盘濒危红色外发光双级闪烁（`R15`）、程序化 PCM 音效、`ChiptuneBgm`（FC 8-bit 4 声道代码合成经典《货郎》BGM，含高堆叠加速变奏与 BGM/SFX 独立音量/静音设置）。
  - AOT 安全本地存档：`user://records.json`（最高分/最佳 40L 时间/最佳 PPS）与 `user://settings.json`。
- **验收标准**：
  - PC 端可流畅游玩马拉松（升级加速、Top-Out 结算、重开）与 40L Sprint（消满 40 行立即结束并保存最佳成绩）。
  - 目视核验 `R8`（下 4 个方块）、`R9`（棋盘顶端虚线 Next 1）、`R10`（空心 Ghost）、`R12`（预警条组件可响应调试注入垃圾行）、`R15`（堆叠达 15/17 行或 Next1 受阻时四周红色外发光双级闪烁）均清晰无遮挡。
  - `ChiptuneBgm` 可无缝循环播放 4 声道《货郎》旋律，高堆叠（最高行 `>= 15`）时触发加速，暂停/Top-Out 与 BGM/SFX 独立音量/静音开关均生效。

## M4：多端输入系统（键盘 + 手柄 + Android 虚拟按键）

- **目标**：落地竞技级操作手感与 Android 触控/手柄无缝切换。
- **交付物**：
  - `DasArrProcessor`（可调 DAS/ARR/SDF 并从设置持久化加载）。
  - `VirtualPad`（`R6`）：左侧 4 方向键（左/右/下 Soft Drop/上 Hard Drop），右侧 4 功能键（逆时针/顺时针/180°/暂存），独立触控指针 ID 支持真正多点触控与按下高亮。
  - `GamepadDetector`（`R5`）：启动检测与 `JoyConnectionChanged` 热插拔监听；手柄连接时自动隐藏虚拟按键并重算布局使主棋盘居中放大；PC 提供设置项「强制显示虚拟按键」用于桌面验收。
- **验收标准**：
  - 键盘与手柄全键位操作流畅，按住左/右能正确触发 DAS/ARR，上键/Hard Drop 不连发。
  - 开启强制显示虚拟按键时，可同时验证左右手 4+4 按钮布局不遮挡棋盘/Hold/Next/预警条。
  - 插入/断开手柄（或在 Android 真机连接/断开蓝牙手柄）时虚拟按键自动隐藏/恢复。

## M5：局域网 UDP 自动发现与 1v1 ENet 对战

- **目标**：实现热点直连与同 Wi-Fi 下自动发现开房对战。
- **交付物**：
  - `LanDiscovery`：多网卡 IPv4 定向广播（`ip | ~mask`）+ `255.255.255.255` 兜底（端口 `47888`），`senderIp` 取自包源地址，3.5s 过期清理。
  - `LanLobby` 场景：创建房间（含可配置 Combo 限时选项：默认无限时 / 可选 `2.0s`、`3.0s`、`4.0s`；以及总盘数选项：`1 / 5 / 10 / 15 / 20`，默认 `5` 局 `R16`）、自动刷新房间列表、手动输入 IP + 端口直连兜底、双方 Ready 状态。
  - `ENetMatchSession`：Channel 0 可靠消息（握手、开局倒计时、垃圾行攻击、Top-Out、结算、Rematch、心跳超时）与 Channel 1 快照同步（`BoardSnapshot` 约 15–20 Hz）。
  - `VersusMatch` 场景：主棋盘 + 对手缩略棋盘（含当前方块、Hold、分数、行数、连击、当前局数/比分、对手垃圾预警与对手濒危红边 `R15`）+ 攻防能量弹道/抵消爆闪/受击红晕微震（`R14`）+ 每小局双人结算等待双方点击继续（`R16`）+ 打满总盘数后总结算/再来一轮。
- **验收标准**：
  - 同机双开（或两台 PC）在同一 Wi-Fi 下可自动发现并完成多局 1v1 对战（包含消行攻击、抵消、顶起与 Top-Out 结算、Rematch）。
  - 热点环境（手机 A 开热点，设备 B 连接热点）实测自动发现房间并完成对战；手动 IP 直连可用。
  - 1v1 对战中能清晰看出发出攻击（能量弹道飞向对手）、抵消（预警条青白爆闪）、被攻击/顶起（预警条红闪 + 红晕微震）与双方濒危红光预警（含叠加待顶起垃圾行）。
  - 多局连打（`R16`）：默认 5 局及可配 `1 / 5 / 10 / 15 / 20` 局，每局结束后展示双人结算并等双方都点击继续才开下一局，打满后展示总结算（胜场/累计分/累计消行）。
  - 一方强退或断网 5s 内另一方正确收到断线提示并可返回大厅，不卡死。

## M6：Android NativeAOT Release 发布与真机验收

- **目标**：产出使用仓外 `E:\learn\keys\` 签名的 Android `linux-bionic-arm64` Release APK，完成 `R1`–`R16` 全需求端到端真机验收（一期 Windows 以开发测试为主，导出为可选项）。
- **交付物**：
  - `build/android/` Android NativeAOT Release APK（`arm64-v8a`，已签名）。
- **验收标准**：
  - Android APK `lib/arm64-v8a/` 含原生 `.so` 且不含 `Tetris.Godot.dll` / `Tetris.Core.dll` 托管程序集与 `addons/godot_ai/`。
  - Android 真机 `adb logcat` 无 `libc.so abort` 或未捕获异常（`libmonosgen-2.0.so` 探测告警除外）。
  - 真机逐项通过 `R1`–`R16` 检查清单（含蓝牙手柄接入隐藏虚拟按键、双机热点联机对战、多局连打与小局/总结算、攻防特效、濒危红光闪烁与垃圾行机制）。
