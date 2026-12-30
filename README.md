<div align="center">
  <img src="src/Tetris.Godot/icon.png" alt="Tetris" width="96" />
  <h1>Tetris</h1>
  <p><strong>现代俄罗斯方块 · 局域网 1v1 对战 · Godot 4.8 + .NET 10 NativeAOT</strong></p>
  <p>
    <a href="https://github.com/gaodayihao/Tetris/releases"><img src="https://img.shields.io/github/v/release/gaodayihao/Tetris?include_prereleases&label=Release" alt="Release" /></a>
    <img src="https://img.shields.io/badge/Godot-4.8%20Mono-478CBF?logo=godotengine&logoColor=white" alt="Godot 4.8 Mono" />
    <img src="https://img.shields.io/badge/.NET-10%20NativeAOT-512BD4?logo=dotnet&logoColor=white" alt=".NET 10 NativeAOT" />
    <img src="https://img.shields.io/badge/Platform-Android%20arm64%20%7C%20Windows%20Dev-2ea44f" alt="Platform" />
  </p>
</div>

现代俄罗斯方块游戏，基于 Godot 4.8 与 C#（.NET 10）构建。核心规则与协议层独立于引擎（`Tetris.Core`），支持单人无尽马拉松、40 行竞速、T-Spin 40 关阶梯练习（含全关逐步动态演示），以及支持手机热点直连与同 Wi-Fi 自动发现的局域网 1v1 对战。发布产物通过 GitHub Actions 以 NativeAOT 方式仅打包签名版 Android `arm64-v8a` APK。

## 游戏截图

### 主界面

![主界面](docs/assets/screenshots/main-menu.png)

*主界面提供无尽马拉松、40 行竞速、T-Spin 练习、局域网 1v1 对战及设置入口，右下角显示当前版本号；Android 端自动隐藏 PC 键盘键位说明。*

### 单人模式（无尽马拉松 / 40 行竞速）

![单人模式](docs/assets/screenshots/marathon.png)

*完整展示 Hold 暂存框、右侧 Next 1–4 预览、顶端出生区虚线 Next 1、空心 Ghost 落点、垃圾行预警条与左右 4+4 触控虚拟按键。*

### T-Spin 40 关阶梯练习

![T-Spin 练习选关](docs/assets/screenshots/tspin-levels.png)

*40 关由浅入深覆盖入门 TSS/TSD/Mini、搭顶、Hold 控序、180°/ISO/NEO/FIN/TST/DT 炮及场景构建与毕业全消，按关解锁且支持重复练习。*

### T-Spin 逐步动态演示

![T-Spin 动态演示](docs/assets/screenshots/tspin-demo.png)

*练习模式内置逐步动态演示与按键高亮提示，直观拆解踢墙与落位步骤。*

### 局域网 1v1 对战大厅

![局域网对战大厅](docs/assets/screenshots/lan-lobby.png)

*基于 UDP 47888 多网卡定向广播自动发现房间，兼容热点直连与同 Wi-Fi，同时提供手动 IP 直连兜底与多局连打盘数配置。*

## 核心特性

- **单人模式**：包含无尽马拉松与 40 行竞速（40L Sprint），支持本地最高分、最佳用时与最佳 PPS 持久化存档（`user://records.json`）。
- **T-Spin 40 关阶梯练习**：Lv.1–20 技巧篇与 Lv.21–40 场景构建篇，全关配套逐步动态演示与虚拟按键高亮，进度自动保存。
- **现代 Guideline 规则**：纯托管 7-Bag 随机出块、SRS 90° 与 SRS+ 180° 踢墙、3-Corner T-Spin（含 Mini 与第 5 踢晋升）、Lock Delay（0.5s / 最多 15 次重置）、B2B、Combo 与 PC（全消）。
- **局域网 1v1 对战**：UDP 多网卡定向广播自动发现（端口 `47888`）+ ENet 低延迟同步（端口 `47889`），兼容手机开热点直连与同 Wi-Fi，支持手动 IP 直连兜底、可配 `1 / 5 / 10 / 15 / 20` 局连打赛制、对手实时缩略棋盘与攻防能量弹道/抵消爆闪/受击红晕特效。
- **多端输入与适配**：支持键盘（可调 DAS/ARR/SDF）、Android 左侧 4 方向 + 右侧 4 功能多点触控虚拟按键（支持自定义布局），以及手柄热插拔自动隐藏虚拟按键并居中放大棋盘；Android 端支持重力感知横屏翻转。
- **街机视觉与程序化音频**：提供高光果冻块与经典极简皮肤切换、简洁特效/省电模式、双级濒危红色外发光预警，以及代码合成的 SFX 与 4 声道 8-bit Chiptune BGM（高堆叠自动加速）。
- **零依赖内核与 NativeAOT 发布**：`Tetris.Core` 零 `GodotSharp` / `System.Net` / OpenSSL 依赖，协议采用手写小端二进制编解码，Android 端通过 `linux-bionic-arm64` NativeAOT 编译发布。

## 玩法规则速览

| 项目 | 说明 |
| --- | --- |
| 棋盘与出块 | `10 × 40` 逻辑棋盘（`10 × 20` 可见区 + 顶部 2 行出生区），纯托管确定性 7-Bag 出块 |
| 旋转与踢墙 | SRS 90° 踢墙 + SRS+ 180° 踢墙（含 `I` 块与钻洞踢墙表） |
| T-Spin 判定 | 3-Corner 规则（区分正式 T-Spin 与 Mini，含第 5 踢晋升正式 TSD） |
| 辅助显示 | 单周期单次 Hold、`Next[0..3]` 预览列表、顶端出生区虚线 `Next[0]`、空心 Ghost 落点 |
| Lock Delay 与计分 | 落地锁块延迟 `0.5s`（最多 `15` 次重置，下探新低清零），支持 Soft/Hard Drop、B2B、Combo 与 PC（全消） |
| 对战攻击与垃圾行 | 按消行技巧计算攻击，支持垃圾行 FIFO 队列抵消与余量反打；落块未消行时顶起，单次最多 `8` 行，配垃圾行预警条与数字提示 |

详细规则与需求追踪见 [设计文档](docs/DESIGN.md)，线格式与房间状态机见 [网络协议契约](docs/specs/network-protocol.md)。

## 架构概览

项目采用严格分层架构：渲染、音效、输入与网络传输集中在 Godot 客户端层，所有游戏规则、T-Spin 练习题库与协议编解码均沉淀在零引擎依赖的 `Tetris.Core` 中，并由 `Tetris.Core.Tests` 提供确定性单元测试覆盖。

```mermaid
flowchart TB
  subgraph Client["Tetris.Godot（Godot 4.8 C# 客户端）"]
    direction LR
    UI["界面与场景<br/>MainMenu · SinglePlayer · TSpinPractice<br/>LanLobby · VersusMatch"]
    Render["渲染与音效<br/>BoardRenderer · OpponentBoard<br/>AttackFx · ChiptuneBgm · ProceduralSfx"]
    Input["多端输入<br/>键盘 DAS/ARR · 4+4 虚拟按键<br/>手柄热插拔 · 重力横屏"]
    Net["局域网传输<br/>UDP 47888 发现 · ENet 47889<br/>Ch0 可靠事件 / Ch1 快照同步"]
  end

  subgraph Core["Tetris.Core（纯 C# 核心库）"]
    direction LR
    Engine["引擎与规则<br/>TetrisGame · GarbageQueue<br/>SRS/180° · T-Spin · 7-Bag"]
    Practice["练习题库<br/>TSpinLevelCatalog (40 关)<br/>TSpinPracticeSession"]
    Proto["手写二进制协议<br/>DiscoveryBeaconCodec<br/>NetProtocolCodec · GridNibbles"]
  end

  Tests["Tetris.Core.Tests<br/>xUnit 单元测试与依赖守卫"]

  Client --> Core
  Tests --> Core
```

| 工程目录 | 职责 |
| --- | --- |
| `src/Tetris.Core/` | 纯 C# 核心引擎、规则、攻击计算、40 关 T-Spin 题库与手写二进制协议编解码（零 `GodotSharp` / `System.Net` / OpenSSL 依赖） |
| `src/Tetris.Core.Tests/` | xUnit 单元测试（SRS/180° 踢墙、T-Spin、垃圾行抵消与顶起、40 关题库验证、协议往返与依赖守卫） |
| `src/Tetris.Godot/` | Godot 4.8.0 C# 客户端（场景 UI、程序化渲染与音效、多端输入、UDP/ENet 联机与本地存档） |

## 下载与试玩

- 前往 [GitHub Releases](https://github.com/gaodayihao/Tetris/releases) 下载签名版 **Android `arm64-v8a` NativeAOT APK** 与 `SHA256SUMS.txt` 校验文件（要求 Android 8.0 / API 26+）。
- Release 仅打包 Android 端；同一正式签名可直接覆盖旧版本升级并保留本地存档，升级后可在主界面右下角核对当前版本号。
- 校验下载文件完整性：`sha256sum -c SHA256SUMS.txt`。

## 从源码构建

环境前提：

- [.NET SDK 10.0.401](https://dotnet.microsoft.com/download)（由 `global.json` 锁定）
- [Godot 4.8.0-stable](https://godotengine.org/)（Mono / .NET 版）
- （可选，仅导出 Android APK）JDK 17、Android SDK（`platforms;android-36`、`build-tools;36.1.0`）与 NDK r27（`27.2.12479018`）

常用命令：

```sh
dotnet build Tetris.sln
dotnet test Tetris.sln
```

用 Godot 4.8 Mono 打开 `src/Tetris.Godot` 并运行 `Startup.tscn` 即可在桌面端启动开发调试；Android NativeAOT 导出、签名环境变量注入及 GitHub Actions 自动发布流程见 [开发与 AOT 手册](docs/development.md)。

## 文档导航

| 文档 | 内容 |
| --- | --- |
| [设计文档](docs/DESIGN.md) | 需求追踪（`R1`–`R17`）、核心规则、攻击机制与输入/UI 规格 |
| [网络协议契约](docs/specs/network-protocol.md) | UDP 局域网自动发现信标与 ENet 二进制消息格式、房间状态机 |
| [开发与 AOT 手册](docs/development.md) | 本机工具链、Godot 4.8 NativeAOT 配置、验证分层与 CI 发布说明 |
| [里程碑计划](docs/milestones/README.md) | 阶段目标、交付物与验收状态 |
| [开发约定](AGENTS.md) | 跨目录常驻规矩、提交规范与红线 |
