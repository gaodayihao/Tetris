# 一期设计基线（DESIGN）

本文是一期项目的需求与设计唯一基线。任何工程师或 Agent 接手时，必须以本文的 `R1`–`R16` 需求编号、规则数值、攻击表、输入映射与界面约束为准；网络包字节布局与房间状态机见 [network-protocol.md](specs/network-protocol.md)，AOT 工具链与验证分层见 [development.md](development.md)，排期与验收判据见 [milestones/README.md](milestones/README.md)。

## 1. 一期需求追踪矩阵（R1–R16）

| 编号 | 需求描述 | 归属模块 | 设计章节 | 里程碑 |
|---|---|---|---|---|
| R1 | 支持单人游玩（无尽马拉松 + 40 行竞速，本地最高分/最佳时间存档） | `Tetris.Core` / `Tetris.Godot` | [§5](#5-单人模式规格r1) | M2, M3 |
| R2 | 支持局域网 1v1 联机对战（协议按 `PlayerId` 抽象预留多人扩展位） | `Tetris.Godot.Network` / `Tetris.Core.Protocol` | [network-protocol.md](specs/network-protocol.md) | M5 |
| R3 | 局域网直接 UDP 自动发现房间，兼容热点直连（A 连 B 热点）与同 Wi-Fi，保留手动 IP 兜底 | `Tetris.Godot.Network` | [network-protocol.md §1](specs/network-protocol.md#1-udp-局域网自动发现r3) | M5 |
| R4 | 完整现代俄罗斯方块技巧：SRS、SRS+ 180° 踢墙、3-Corner T-Spin（含 Mini）、7-Bag、Lock Delay、B2B、Combo、PC | `Tetris.Core` | [§3](#3-现代俄罗斯方块核心规则r4r7r8r9r10) | M2 |
| R5 | Android 支持手柄；检测到连接手柄时自动隐藏虚拟按键（并居中放大棋盘） | `Tetris.Godot.Input` / `UI` | [§6.3](#63-手柄支持与自动隐藏虚拟按键r5) | M4, M6 |
| R6 | 虚拟按键：左 4 方向（左/右/下加速下落 Soft Drop/上直落定位 Hard Drop）；右 4 功能（逆时针/顺时针/180°/暂存） | `Tetris.Godot.Input` | [§6.2](#62-触控虚拟按键r6) | M4 |
| R7 | 一个方块下落周期内可暂存/替换一次方块（Hold） | `Tetris.Core` | [§3.7](#37-暂存holdr7) | M2, M3 |
| R8 | 预知下 4 个方块（`Next[0..3]`） | `Tetris.Core` / `Render` | [§3.8](#38-预览与落点辅助r8r9r10) | M2, M3 |
| R9 | 屏幕/棋盘最顶端生成区以虚线轮廓显示下一个方块（`Next[0]`），右侧列表同时完整显示下 4 个 | `Tetris.Godot.Render` | [§3.8](#38-预览与落点辅助r8r9r10) | M3 |
| R10 | 以空心方块轮廓（Ghost Piece）提示当前方块最终下落位置 | `Tetris.Core` / `Render` | [§3.8](#38-预览与落点辅助r8r9r10) | M2, M3 |
| R11 | 联机对战时按消行技巧向对手发送垃圾行惩罚，支持消行抵消、B2B、Combo、PC | `Tetris.Core` / `Network` | [§4](#4-对战攻击与垃圾行机制r11r12r13) | M2, M5 |
| R12 | 玩家可以预知将有多少垃圾行生成（预警条 + 数字显示） | `Tetris.Core` / `Render` | [§4.4](#44-垃圾行预警条r12) | M3, M5 |
| R13 | 垃圾行在下一个方块周期生成（落块未消行时顶起，单次最多 8 行） | `Tetris.Core` | [§4.3](#43-垃圾行顶起规则r13) | M2, M5 |
| R14 | 攻击对手、抵消与被对手攻击时提供清晰视觉特效（能量弹道、抵消爆闪、受击红晕与震动） | `Tetris.Godot.Render` | [§6.5](#65-程序化视觉与音效) | M5 |
| R15 | 快要失败时，棋盘四周以红色外发光闪烁提示（按有效危险高度双级闪烁，1v1 对手小窗同步红边预警） | `Tetris.Godot.Render` | [§6.5](#65-程序化视觉与音效) | M3, M5 |
| R16 | 1v1 多局连打赛制：默认连打 5 局（开房可配置 `1 / 5 / 10 / 15 / 20` 局）；每局结束出双人结算并等双方都点击继续后开始下一局；打完总盘数出总结算 | `Tetris.Core.Protocol` / `Tetris.Godot.Network` / `UI` | [network-protocol.md §3](specs/network-protocol.md#3-房间状态机与异常处理) | M5 |
| R17 | T-Spin 40 关阶梯练习模式：Lv.1–20 技巧篇（入门 TSS/TSD/Mini 到搭顶/Hold/180°/ISO/NEO/FIN/TST/DT 炮/三连 TSD/垃圾行抵消/TSD 接全消 PC）+ Lv.21–40 场景构建篇（单块补墙造檐/双块联动与 Hold 控序/Donation/TKI-3/FIN 与 ISO 现搭/错位双连与 DT 炮现搭/残局搭檐/毕业全消），配套全关逐步动态演示与按键高亮；按关解锁，已通关可重复练习，进度持久化至 `user://records.json` | `Tetris.Core.Practice` / `Tetris.Godot.UI` | [§5](#5-单人模式规格r1) | M7 |

### 一期非目标（Non-Goals）

- 不做公网匹配服务器、账号系统、排位 Elo 或强退扣分。
- 一期 UI 仅做 1v1 对战画面（协议字段保留 `PlayerId` 供后续扩展 2–4 人）。
- 不做复杂骨骼动画与重型 3D 渲染；UI 视觉采用 AI 辅助生成的 2D 精绘贴图集（现代日系街机风）+ 轻量开源字体 + Godot 2D Shader 演出，音效与 BGM 仍为纯程序化合成。
- 不做断线重连后对局恢复；一期联机断线超过超时阈值即判负并可一键返回大厅或重开。

## 2. 技术栈与分层架构

### 2.1 运行与构建基线

- 引擎：Godot `4.8.0-stable` Mono（本机路径 `D:\Program Files\Godot_v4.8-stable_mono_win64`）。
- 目标框架：`net10.0`、`LangVersion=latest`、`Nullable=enable`、`ImplicitUsings=enable`、`TreatWarningsAsErrors=true`。
- 发布目标：一期主打 **Android（`linux-bionic-arm64` NativeAOT Release APK）**；Windows Desktop 以本地开发与测试为主（发布导出为可选项）。
- AOT 约束与 Godot 工程配置对齐参考项目，具体参数与禁止 API 见 [development.md](development.md)。

### 2.2 工程与依赖方向

```text
src/
├── Tetris.Core/                # 纯 C# 核心库（零 GodotSharp / System.Net / OpenSSL 依赖）
│   ├── Model/                  # PieceType, RotationState, CellKind, Board, ActivePiece, ClearResult, GarbageBatch
│   ├── Rules/                  # TetrominoData, SrsWallKicks, Bag7Randomizer, TSpinDetector, AttackCalculator, ScoreCalculator
│   ├── Engine/                 # TetrisGame, GameConfig, GameSnapshot, GameEvent, GameMode
│   └── Protocol/               # 手写 BinaryReader/BinaryWriter 协议包与编解码
├── Tetris.Core.Tests/          # xUnit 单元测试（仅引用 Tetris.Core）
└── Tetris.Godot/               # Godot 4.8.0 C# 客户端（引用 Tetris.Core）
    ├── Scripts/
    │   ├── Input/              # InputAction, DasArrProcessor, GamepadDetector, VirtualPad
    │   ├── Render/             # BoardRenderer, NextPreviewRenderer, HoldRenderer, GarbageGauge, EffectsLayer
    │   ├── Audio/              # ProceduralSfx, ChiptuneBgm (FC 8-bit 4 声道 PCM 合成)
    │   ├── Network/            # LanDiscovery, ENetMatchSession, NetworkConfig
    │   ├── Persistence/        # RecordsStore, SettingsStore (AOT 安全序列化)
    │   └── UI/                 # MainMenu, SinglePlayerHud, LanLobby, VersusMatchHud, SettingsPanel
    └── Scenes/                 # MainMenu.tscn, SinglePlayer.tscn, LanLobby.tscn, VersusMatch.tscn
```

依赖规则：`Tetris.Godot` → `Tetris.Core`；`Tetris.Core.Tests` → `Tetris.Core`；`Tetris.Core` 不反向依赖任何项目或引擎 API。

### 2.3 AOT 安全原则

- 联机消息、发现信标与棋盘快照一律使用手写定长/小端二进制编解码，禁止 JSON/BinaryFormatter/反射序列化。
- 不依赖 Godot `[Rpc]` 特性反射分发；ENet 数据包通过 `ENetMultiplayerPeer` 或底层 ENet API 显式收发与解析。
- 存档（`user://records.json`、`user://settings.json`）使用 `System.Text.Json` Source Generation（`[JsonSerializable]`）或手写读写。
- 禁止调用 `System.Security.Cryptography.RandomNumberGenerator`、`SHA256`、`HttpClient`（HTTPS）；随机种子在非 Windows/Android 平台通过 `/dev/urandom` 读取字节或结合时间戳与进程熵初始化纯托管 PRNG。

## 3. 现代俄罗斯方块核心规则（R4、R7、R8、R9、R10）

### 3.1 棋盘与坐标系

- 逻辑尺寸：`Width = 10` 列（`x ∈ [0, 9]`），`Height = 40` 行（`y ∈ [0, 39]`）。
- 可见区域：`y ∈ [0, 19]` 共 20 行；`y ∈ [20, 39]` 为隐藏缓冲行（Buffer Zone）。
- 核心逻辑坐标系：原点 `(0, 0)` 在棋盘左下角，`+X` 向右，`+Y` 向上。渲染层负责将 `y` 映射为屏幕自顶向下坐标（`screenY = (visibleTopRow - y) * cellSize`）。
- 单元格状态 `CellKind : byte`：`0 = Empty`，`1 = I`，`2 = O`，`3 = T`，`4 = S`，`5 = Z`，`6 = J`，`7 = L`，`8 = Garbage`。

### 3.2 出生位置与 Top-Out 判定

- 出生旋转态均为 `0`。
- `J / L / S / T / Z` 出生锚点 `(4, 20)`，占用 `x ∈ [3, 5]`、`y ∈ [20, 21]`。
- `O` 出生锚点 `(4, 20)`，占用 `x ∈ [4, 5]`、`y ∈ [20, 21]`。
- `I` 出生锚点 `(3, 18)`（4×4 包围盒左下角），`0` 态占用 `x ∈ [3, 6]`、`y = 20`。
- Top-Out 条件（任一触发即结束对局）：
  - **Block Out**：新方块出生（含顶起垃圾行后出生）的 4 个格子任一与已有非空格重叠。
  - **Lock Out**：方块锁定时，其 4 个格子全部位于 `y >= 20`。

### 3.3 7-Bag 随机出块

- 每次袋空时放入 `[I, O, T, S, Z, J, L]` 各 1 个，使用 Fisher-Yates 洗牌算法配合纯托管确定性 PRNG（如 `Xoshiro128PlusPlus` 或 `SplitMix64`）打乱。
- 种子来源：单人局使用新熵种子；联机 1v1 双方各自独立生成或由房主下发独立种子（`seedA`、`seedB`）以支持无冲突确定性调试与复现。

### 3.4 方块形状与 4 种旋转态（`+Y` 向上）

4 种旋转态记为 `0`（出生）、`R`（顺时针 90°）、`2`（180°）、`L`（逆时针 90°）。下表列出各方块相对于锚点 `(px, py)` 的 4 个格子偏移 `(dx, dy)`：

| 方块 | 态 `0` | 态 `R` | 态 `2` | 态 `L` |
|---|---|---|---|---|
| `T` | `(-1,0) (0,0) (1,0) (0,1)` | `(0,1) (0,0) (0,-1) (1,0)` | `(-1,0) (0,0) (1,0) (0,-1)` | `(0,1) (0,0) (0,-1) (-1,0)` |
| `J` | `(-1,1) (-1,0) (0,0) (1,0)` | `(0,1) (1,1) (0,0) (0,-1)` | `(-1,0) (0,0) (1,0) (1,-1)` | `(0,1) (0,0) (-1,-1) (0,-1)` |
| `L` | `(1,1) (-1,0) (0,0) (1,0)` | `(0,1) (0,0) (0,-1) (1,-1)` | `(-1,0) (0,0) (1,0) (-1,-1)` | `(-1,1) (0,1) (0,0) (0,-1)` |
| `S` | `(0,1) (1,1) (-1,0) (0,0)` | `(0,1) (0,0) (1,0) (1,-1)` | `(0,0) (1,0) (-1,-1) (0,-1)` | `(-1,1) (-1,0) (0,0) (0,-1)` |
| `Z` | `(-1,1) (0,1) (0,0) (1,0)` | `(1,1) (0,0) (1,0) (0,-1)` | `(-1,0) (0,0) (0,-1) (1,-1)` | `(0,1) (-1,0) (0,0) (-1,-1)` |
| `O` | `(0,0) (1,0) (0,1) (1,1)` | `(0,0) (1,0) (0,1) (1,1)` | `(0,0) (1,0) (0,1) (1,1)` | `(0,0) (1,0) (0,1) (1,1)` |
| `I` | `(0,2) (1,2) (2,2) (3,2)` | `(2,3) (2,2) (2,1) (2,0)` | `(0,1) (1,1) (2,1) (3,1)` | `(1,3) (1,2) (1,1) (1,0)` |

配色采用 Guideline 标准色（暗色背景下加霓虹微发光描边）：`I` 青、`O` 黄、`T` 紫、`S` 绿、`Z` 红、`J` 蓝、`L` 橙、`Garbage` 深灰蓝。

### 3.5 SRS 与 SRS+ 180° 踢墙表（`+Y` 向上）

旋转测试顺序遍历对应偏移 `(dx, dy)`，取首个 4 格均未越界且均为空格的偏移并记录 `kickIndex`（0-based）：

**JLSTZ 90° SRS 踢墙表：**

| 转移 | Test 0 | Test 1 | Test 2 | Test 3 | Test 4（第 5 踢） |
|---|---|---|---|---|---|
| `0 -> R` | `(0,0)` | `(-1,0)` | `(-1,+1)` | `(0,-2)` | `(-1,-2)` |
| `R -> 0` | `(0,0)` | `(+1,0)` | `(+1,-1)` | `(0,+2)` | `(+1,+2)` |
| `R -> 2` | `(0,0)` | `(+1,0)` | `(+1,-1)` | `(0,+2)` | `(+1,+2)` |
| `2 -> R` | `(0,0)` | `(-1,0)` | `(-1,+1)` | `(0,-2)` | `(-1,-2)` |
| `2 -> L` | `(0,0)` | `(+1,0)` | `(+1,+1)` | `(0,-2)` | `(+1,-2)` |
| `L -> 2` | `(0,0)` | `(-1,0)` | `(-1,-1)` | `(0,+2)` | `(-1,+2)` |
| `L -> 0` | `(0,0)` | `(-1,0)` | `(-1,-1)` | `(0,+2)` | `(-1,+2)` |
| `0 -> L` | `(0,0)` | `(+1,0)` | `(+1,+1)` | `(0,-2)` | `(+1,-2)` |

**I 90° SRS 踢墙表：**

| 转移 | Test 0 | Test 1 | Test 2 | Test 3 | Test 4（第 5 踢） |
|---|---|---|---|---|---|
| `0 -> R` | `(0,0)` | `(-2,0)` | `(+1,0)` | `(-2,-1)` | `(+1,+2)` |
| `R -> 0` | `(0,0)` | `(+2,0)` | `(-1,0)` | `(+2,+1)` | `(-1,-2)` |
| `R -> 2` | `(0,0)` | `(-1,0)` | `(+2,0)` | `(-1,+2)` | `(+2,-1)` |
| `2 -> R` | `(0,0)` | `(+1,0)` | `(-2,0)` | `(+1,-2)` | `(-2,+1)` |
| `2 -> L` | `(0,0)` | `(+2,0)` | `(-1,0)` | `(+2,+1)` | `(-1,-2)` |
| `L -> 2` | `(0,0)` | `(-2,0)` | `(+1,0)` | `(-2,-1)` | `(+1,+2)` |
| `L -> 0` | `(0,0)` | `(+1,0)` | `(-2,0)` | `(+1,-2)` | `(-2,+1)` |
| `0 -> L` | `(0,0)` | `(-1,0)` | `(+2,0)` | `(-1,+2)` | `(+2,-1)` |

**SRS+ 180° 踢墙表：**

| 方块 | 转移 | 测试序列 |
|---|---|---|
| JLSTZ | `0 -> 2` | `(0,0), (0,+1), (+1,+1), (-1,+1), (+1,0), (-1,0)` |
| JLSTZ | `2 -> 0` | `(0,0), (0,-1), (-1,-1), (+1,-1), (-1,0), (+1,0)` |
| JLSTZ | `R -> L` | `(0,0), (+1,0), (+1,+2), (+1,+1), (0,+2), (0,+1)` |
| JLSTZ | `L -> R` | `(0,0), (-1,0), (-1,+2), (-1,+1), (0,+2), (0,+1)` |
| I | `0 -> 2` | `(0,0), (0,+1)` |
| I | `2 -> 0` | `(0,0), (0,-1)` |
| I | `R -> L` | `(0,0), (+1,0)` |
| I | `L -> R` | `(0,0), (-1,0)` |
| O | 任意 180° | `(0,0)`（无位移） |

### 3.6 3-Corner T-Spin 判定（含 Mini）

在方块锁定瞬间判定，须同时满足：

1. 当前方块为 `T`。
2. 最后一次改变方块位置的成功操作是旋转（90° 或 180°；若后续发生了水平移动或重力/软降下移一格，则清除该标记）。
3. 围绕 `T` 中心 `(px, py)` 的 4 个对角格 `(px±1, py±1)` 中，至少有 **3 个**被占用（棋盘左右边界与底边界外视为已占用）。

区分正式 **T-Spin** 与 **T-Spin Mini**：

| 朝向 | 前角（面向 T 尖端） | 后角 |
|---|---|---|
| `0`（朝上） | `(-1,+1), (+1,+1)` | `(-1,-1), (+1,-1)` |
| `R`（朝右） | `(+1,+1), (+1,-1)` | `(-1,+1), (-1,-1)` |
| `2`（朝下） | `(-1,-1), (+1,-1)` | `(-1,+1), (+1,+1)` |
| `L`（朝左） | `(-1,+1), (-1,-1)` | `(+1,+1), (+1,-1)` |

- 若 2 个前角均被占用，判定为正式 **T-Spin**。
- 若仅 1 个前角被占用且本次 90° 旋转使用了第 5 个踢墙偏移（`kickIndex == 4`，例如 TST 踢墙），晋升为正式 **T-Spin**。
- 否则判定为 **T-Spin Mini**。

### 3.7 暂存（Hold，R7）

- 维护布尔状态 `holdUsedThisTurn`。
- 玩家触发 Hold 且 `holdUsedThisTurn == false` 时：
  - 若暂存槽为空：将当前方块类型存入暂存槽，从 Next 队列弹出新方块并按 `0` 态出生。
  - 若暂存槽非空：交换当前方块与暂存槽类型，新当前方块重置为 `0` 态并按出生坐标放置。
  - 置 `holdUsedThisTurn = true`，重置 Lock Delay 计时与重置次数，清除 T-Spin 旋转标记。
- 仅在方块锁定进入下一周期时将 `holdUsedThisTurn` 重置为 `false`。
- 触发 Hold 后若出生位置与已有格子重叠，触发 Block Out。

### 3.8 预览与落点辅助（R8、R9、R10）

- **Next 4 预览（R8）**：核心引擎保证 Next 队列始终至少缓冲 `>= 4` 个方块（不足时自动从 7-Bag 补满），对外暴露 `Next[0..3]`。右侧 UI 面板按顺序完整渲染 `Next[0]`、`Next[1]`、`Next[2]`、`Next[3]`。
- **顶端出生区虚线预览（R9）**：在主棋盘可见区域（`y ∈ [0, 19]`）正上方的 2 行出生提示带（对应 `y ∈ [20, 21]`）内，按 `Next[0]` 的精确出生列坐标以**虚线轮廓**绘制下一个方块。若该虚线轮廓与缓冲行内已堆叠的方块重叠，则虚线改为红色高亮，提示即将 Block Out。
- **空心 Ghost 落点（R10）**：核心引擎计算当前方块垂直向下平移至即将碰撞的最大距离 `ghostY`（`ghostY <= active.Y`），渲染层在 `ghostY` 处以空心描边（对应方块主色半透明）绘制落点提示。当 `ghostY == active.Y` 时仍保持在当前方块下层或弱化显示，避免遮挡当前实心方块。

### 3.9 重力、Lock Delay 与计分

- **标准 Guideline 重力公式**（马拉松模式）：第 `L` 级每下落 1 行耗时 `T(L) = (0.8 - (L - 1) * 0.007)^(L - 1)` 秒（`L >= 15` 时最低钳制至约 `0.007s/行` 或 `20G`）。每消除 10 行升 1 级。
- **40 行竞速（40L Sprint）**：固定 `L = 1` 重力。
- **软降（Soft Drop）**：按住下键按 `SDF` 倍率加速下落（默认 `20×`；设置为 `0` 或 `∞` 表示瞬降至 Ghost）；每下落 1 格 +1 分。
- **硬降（Hard Drop）**：立即移至 `ghostY` 并立刻锁定（跳过 Lock Delay）；每下落 1 格 +2 分。
- **Lock Delay（Extended Placement Lock Down）**：方块下方接触障碍时开始累计锁定延迟，阈值为 `max(0.5s, T(L))`（1 级 / 40L / 1v1 为 `1.0s`，与当前自然下落周期对齐；4 级及以上保底 `0.5s`）。期间每次成功的水平移动或旋转会将计时器归零并使 `lockResetCount + 1`，上限 `15` 次；达到上限后只要再次落地即立即锁定。若方块下降到严格低于本周期历史最低 `minY` 的高度，重置 `lockResetCount = 0`。

**Guideline 计分表（基础分 × `Level`）：**

| 动作 | 基础分 | 是否计入 B2B |
|---|---|---|
| Single / Double / Triple / Tetris | `100 / 300 / 500 / 800` | 仅 Tetris |
| T-Spin Mini（0 行 / 1 行 / 2 行） | `100 / 200 / 400` | 有消行时（1/2 行） |
| T-Spin（0 行 / 1 行 / 2 行 / 3 行） | `400 / 800 / 1200 / 1600` | 有消行时（1/2/3 行） |
| B2B（连续高价值消行） | 上述基础分 `× 1.5`（向下取整） | 延续 B2B 链 |
| 普通消行（Single/Double/Triple） | 按上表 | 断开 B2B 链 |
| Combo（`combo >= 1`） | 额外 `+ 50 × combo × Level` | 不影响 B2B 链 |
| Perfect Clear（全消） | 单/双/三/四消额外 `+800 / +1200 / +1800 / +2000`（B2B PC 四消 `+3200`） × `Level` | 按主动作 |

注：首次消行 `combo = 0`，连续第 2 次消行 `combo = 1`；未消行的落块或距上次消行超过限时连击窗口（核心引擎默认 **2.0 秒**，`DefaultComboTimeoutSeconds = 2.0`）都会将 `combo` 重置为 `-1`（即无连击态）。1v1 开房时默认 **无限时**（`ComboTimeoutMs = 0`，通过 `MatchStart.ComboTimeoutMs` 同步给客机），房主亦可选配置限时（`2.0s / 3.0s / 4.0s`）。

## 4. 对战攻击与垃圾行机制（R11、R12、R13）

### 4.1 Guideline 对战攻击表

仅在 `linesCleared > 0` 时计算本轮输出攻击行数 `attack`：

| 消行类型 | 基础攻击行数 |
|---|---|
| Single（1 行） | `0` |
| Double（2 行） | `1` |
| Triple（3 行） | `2` |
| Tetris（4 行） | `4` |
| T-Spin Mini Single | `0` |
| T-Spin Mini Double | `1` |
| T-Spin Single | `2` |
| T-Spin Double | `4` |
| T-Spin Triple | `6` |

- **B2B 加成**：若本次为 Tetris 或带消行的 T-Spin/T-Spin Mini，且上一轮有消行的动作也保持了 B2B 链，则 `attack += 1`。
- **Combo 加成表**：按当前连击索引 `combo`（首次消行 `combo = 0`，第 2 次 `combo = 1`，……）：`[0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 4, 5]`（`combo >= 11` 封顶为 `5`）。`attack += comboBonus`。
- **全消（Perfect Clear / PC）**：消行后若整个 10×40 棋盘为空，固定为 **10 行**（若原 `attack > 10` 则取 `attack`，即 `attack = Math.Max(10, attack)`，避免 PC 反而在高 Combo 下变弱）。

### 4.2 垃圾行队列与抵消（Countering）

- 每名玩家维护待接收垃圾行 FIFO 队列：`Queue<GarbageBatch>`，其中 `GarbageBatch(int Lines, int HoleColumn)`。
- `HoleColumn` 取值 `[0, 9]`，由**发送方**在发包时基于其独立确定性 RNG 生成并随包携带，同一波 `GarbageBatch` 内所有垃圾行**共用同一列缺口**（方便对手挖掘反打）。
- **抵消规则**：玩家本次消行算出 `attack > 0` 时：
  1. 从队列头部依次扣除待生成的垃圾行数（`cancel = min(batch.Lines, remainingAttack)`）。
  2. 若某个 `GarbageBatch` 行数被扣至 0 则出队。
  3. 仅当队列已清空且仍有 `remainingAttack > 0` 时，才将剩余行数作为 `GarbageAttack(Lines = remainingAttack, HoleColumn)` 发送给对手。

### 4.3 垃圾行顶起规则（R13）

- **触发时机**：严格在某方块锁定后且 `linesCleared == 0` 时执行（在生成下一个方块之前）。
- **单次上限**：每次落块最多顶起 **8 行**垃圾行；队列中超出 8 行的部分保留在队列头部，待后续未消行的落块周期继续顶起。
- **缺口语义**：逐行从队列头部消费（若跨批次则保留各自批次的 `HoleColumn`）；整行除 `HoleColumn` 为 `Empty` 外，其余 9 列均为 `Garbage`。
- **溢出处理**：将棋盘现有格子整体上移 `riseCount` 行，空出底部 `0 .. riseCount-1` 行填入垃圾行。若原本位于顶部的非空格被推至 `>= 40` 行导致溢出，或紧接着生成新方块触发 Block Out，则立即判定 Top-Out。

### 4.4 垃圾行预警条（R12）

- 在主棋盘左侧边缘（与棋盘等高）常驻竖直垃圾行预警条（Garbage Gauge）。
- 显示内容：
  - 总待生成行数数值标签（`0` 时弱化隐藏或显示空槽）。
  - 按队列批次顺序自底向上分色堆积：累计行数 `1–3` 黄色、`4–7` 橙色、`>= 8` 红色并带轻微呼吸闪烁提示。
  - 若当前队列超过单次顶起上限 8 行，在第 8 行刻度位置画水平分隔线，直观区分“下周期立即顶起”与“后续延迟顶起”。

## 5. 单人模式规格（R1）

- **无尽马拉松（Marathon）**：起始 Level 1，每消 10 行升 1 级，直至 Top-Out。记录并持久化最高分、最高行数、最高等级、T-Spin 总数、最佳 PPS。
- **40 行竞速（40L Sprint）**：固定 Level 1 重力，累计消除行数 `>= 40` 瞬间结算成功。记录并持久化最佳用时（毫秒）及对应 PPS（已落块数 / 秒数）。
- **重开与暂停**：单人模式支持暂停（Esc / 手柄 Start / 顶部暂停按钮）与一键重开（R 键 / 菜单按钮）。
- **本地存档**：保存至 `user://records.json` 与 `user://settings.json`（含 DAS/ARR/SDF、`BgmVolume`/`SfxVolume`/`BgmMuted`/`SfxMuted`、键位与虚拟按键开关偏好、`UseClassicBlockSkin` 经典极简方块皮肤、`SimpleEffectsMode` 简洁特效/省电模式、`AutoRotateLandscape` 重力自动翻转横屏），均使用 AOT 安全序列化。

## 6. UI 布局、多端输入与视听规格（R5、R6）

### 6.1 统一横屏布局（1280×720 基准）

Godot 窗口拉伸模式统一为 `canvas_items` + `expand`，PC 与 Android 均锁横屏。Android 端默认开启游戏内重力感应自动翻转横屏（`AutoRotateLandscape`，滞回阈值 + 0.35s 防抖 + 平放保护，通过显式 `DisplayServer.ScreenSetOrientation` 切换 `Landscape` / `ReverseLandscape`，系统锁定竖屏时仍可随充电/手柄方向自动翻转；设置面板可关闭）。

**1v1 对战（Android 无手柄 / 触控模式）：**

```text
+----------------------------------------------------------------------------+
| [返回]        1v1 VERSUS · 第 2/5 局 · 比分 1 : 0 · 01:23          [设置]  |
+----------------------------------------------------------------------------+
|  +-----------+    +--+  +--------------+  +--------+    +---------------+  |
|  |   HOLD    |    |预|  | [虚线 Next1] |  | NEXT 1 |    | 对手 · 分数   |  |
|  +-----------+    |警|  +--------------+  | NEXT 2 |    | [预][对手小窗]|  |
|  +-----------+    |条|  |              |  | NEXT 3 |    |   ~140×280    |  |
|  | SCORE     |    |  |  |   主棋盘     |  | NEXT 4 |    |  [Hold][红边] |  |
|  | 18,600 [▾]|    |  |  |   10 × 20    |  +--------+    +---------------+  |
|  +-----------+    |  |  |  (满高不缩)  |                                   |
|  (点击展开详情)   |  |  |              |                      [⇄ Hold]     |
|     [▲ HD]        |  |  |              |                 [180°]    [↻]     |
|  [◀]      [▶]     |  |  |              |                       [↺]         |
|     [▼ SD]        +--+  +--------------+                                   |
+----------------------------------------------------------------------------+
```

**说明：**

- **主棋盘满高不缩**：中央安全区仅放置 `[垃圾预警条 + 主棋盘 + Next 1-4]`（总宽约 `540px`，完全避开左右虚拟按键间的 `746px` 安全区）；触控模式与手柄/PC 模式下主棋盘均保持满高，不因虚拟按键而缩小。
- **左上角（左十字键上方）**：`HOLD` 框 + **可折叠分数卡**。所有模式下默认折叠（仅显示 `SCORE` 主数字；40L 竞速额外常驻 `LINES: x / 40` 一行），点击卡片向下展开 2 列紧凑详情（等级/行数/PPS/T-Spin/Combo/最佳，总高度仍留在左十字键上方不遮挡）。
- **右上角（右 4 图标键上方）**：1v1 **对手缩略棋盘**，触控模式下约 `140×280`；连接手柄或 PC 隐藏虚拟按键后，下半屏释放，对手小窗向下放大至约 `190×380` 增强对峙感。
- **触控虚拟按键**：左 4 方向键（保留 `▲ HD`、`▼ SD`、`◀`、`▶`）与右 4 功能键（纯矢量图标、无文字）分居左右下角大拇指热区。
- **单人模式**：采用与 1v1 一致的「满高不缩主棋盘 + 左上 `HOLD` 与默认折叠分数卡」布局，仅隐藏右上对手小窗。

### 6.2 触控虚拟按键（R6）

| 区域 | 按键（位置） | 显示形式 | 功能 | 触发特性 |
|---|---|---|---|---|
| 左侧 4 方向 | `◀`（左） | 箭头字符 | 左移 | 支持按住触发 DAS/ARR |
| 左侧 4 方向 | `▶`（右） | 箭头字符 | 右移 | 支持按住触发 DAS/ARR |
| 左侧 4 方向 | `▼ SD`（下） | 箭头 + 文字 | Soft Drop（加速下落） | 按住持续加速 |
| 左侧 4 方向 | `▲ HD`（上） | 箭头 + 文字 | Hard Drop（直落定位） | 按下瞬间触发 1 次，禁连发 |
| 右侧 4 功能 | 上（`Hold`） | 纯矢量双箭头图标（无文字） | 暂存/替换 | 按下触发 1 次 |
| 右侧 4 功能 | 左（`180°`） | 纯矢量双弧翻转图标（无文字） | 旋转 180° | 按下触发 1 次 |
| 右侧 4 功能 | 右（`CW`） | 纯矢量顺时针弧箭头图标（无文字） | 顺时针旋转 90° | 按下触发 1 次 |
| 右侧 4 功能 | 下（`CCW`） | 纯矢量逆时针弧箭头图标（无文字） | 逆时针旋转 90° | 按下触发 1 次 |

实现要求：必须基于独立触控指针 ID（`InputEventScreenTouch` / `InputEventScreenDrag`）处理多点触控，确保左手按住方向键移动的同时右手可无缝点击旋转与暂存，且手指在十字键内滑动时能正确切换方向或释放旧方向。

### 6.3 手柄支持与自动隐藏虚拟按键（R5）

- 启动时检查 `Input.GetConnectedJoypads().Count > 0`，并监听 `Input.JoyConnectionChanged(long device, bool connected)` 动态响应热插拔。
- 显示策略：
  - `hasGamepad == true`：**强制隐藏虚拟按键**，并触发布局重算（主棋盘居中放大）。
  - `hasGamepad == false` 且运行于 Android（`OS.HasFeature("android")` 或 `OS.HasFeature("mobile")`）：自动显示虚拟按键。
  - PC 无手柄默认隐藏虚拟按键，但设置菜单提供调试开关“强制显示虚拟按键”便于桌面端验收触控布局。
- 默认手柄键位映射（Xbox / Android 通用布局）：
  - 十字键 / 左摇杆（死区 `0.5`）：左 / 右 / 下（Soft Drop）/ 上（Hard Drop）。
  - `A`（South，下）：逆时针旋转（CCW）。
  - `B`（East，右）：顺时针旋转（CW）。
  - `X`（West，左）：180° 旋转。
  - `Y`（North，上）或 `LB / RB / LT / RT`：暂存（Hold）。
  - `Start`：暂停 / 菜单。

### 6.4 键盘默认键位与 DAS/ARR/SDF 参数

- 键盘默认：`← / →` 移动，`↓` Soft Drop，`Space` 或 `↑` Hard Drop，`Z` 逆时针，`X` 顺时针，`A` 180° 旋转，`C` 或 `Shift` Hold，`Esc` 暂停，`R` 重开（单人）。
- 默认手感参数（设置界面可调并持久化）：
  - `DAS`（Delayed Auto Shift）：默认 `150ms`（可调范围 `50–300ms`）。
  - `ARR`（Auto Repeat Rate）：默认 `33ms`（可调范围 `0–100ms`，`0ms` 为瞬移到底）。
  - `SDF`（Soft Drop Factor）：默认 `20×`（可选 `5× / 10× / 20× / ∞瞬降`）。

### 6.5 视觉主题、动态特效与音效

- **视觉主题（Modern Japanese Arcade）**：活力电光蓝紫主调（参考 *Puyo Puyo Tetris*），主菜单/大厅绚丽动感，对局中央棋盘区保持深午夜半透明高对比底确保竞技清晰度。
  - 2D 贴图资产位于 `src/Tetris.Godot/Assets/UI/`（主菜单/对局背景、立体 `TETRIS` Logo、8 色高光果冻方块图集、九宫格高光按钮/毛玻璃面板/触控键帽、4 个模式图标、`VICTORY!` / `CLEAR!` / `KO!` 结算徽章）。
  - 开源字体位于 `src/Tetris.Godot/Assets/Fonts/`（Fredoka 可变粗圆体 + ZCOOL KuaiLe 站酷快乐体，均 SIL OFL 1.1，总计约 1.67 MB），配深靛蓝粗描边提升可读性。
  - 设置面板提供**经典极简方块皮肤**开关（`UseClassicBlockSkin`，可随时切回原版程序化方块）与**简洁特效 / 省电模式**开关（`SimpleEffectsMode`，关闭动态背景 Shader、按钮弹性动画与消行爆裂粒子）。
- **动态背景与 UI 反馈特效**：
  - 轻量化 `arcade_bg.gdshader`（兼容 `gl_compatibility`）：缓慢斜向流光扫过、星尘微粒闪烁，并与 R15 濒危状态联动在舞台边缘泛起红色警报脉冲。
  - 按钮悬停/按压微缩放 Tween 与弹窗弹出动画（省电模式下自动关闭）。
  - Hard Drop 垂直拖影残光。
  - 消行白色高亮闪烁（短促 `~120ms`，不阻塞核心逻辑）+ 横向扫光解散 + 彩色星芒/光片爆裂粒子（按消行数 / Tetris / T-Spin / PC 递增规模）。
  - `T-SPIN!` / `T-SPIN MINI!` / `TETRIS!` / `BACK-TO-BACK` / `COMBO ×N` / `PERFECT CLEAR!` 粗描边弹跳街机飘字。
  - Hard Drop / 垃圾行顶起 / KO 微震动。
- 程序化音效（`AudioStreamGenerator` 或启动时预生成 `AudioStreamWav` PCM 缓冲）：移动、旋转、软降、硬降、锁定、暂存、普通消行、Tetris、T-Spin、B2B、随 Combo 音高递升的连击音、垃圾行来袭警报、垃圾行顶起、KO 结算。
- **背景音乐（FC 8-bit 芯片音乐合成）**：
  - **曲目**：经典俄罗斯方块 Theme A（《货郎 / Korobeiniki》，19 世纪俄罗斯民歌，公有领域旋律），纯 C# 代码编曲与合成，零外部音频资源依赖、NativeAOT 完全安全。
  - **4 声道 FC/NES APU 风格合成器**：
    - 声道 1（主旋律）：方波（Pulse/Square，50% / 25% 占空比 + 简易包络）。
    - 声道 2（和声/副旋律）：方波（Pulse/Square，25% 占空比，低音量衬托）。
    - 声道 3（低音 Bassline）：三角波（Triangle）。
    - 声道 4（节奏打击乐）：短促伪随机白噪声（Noise，纯托管 LFSR 实现，零 OpenSSL 依赖）。
  - **播放与动态反馈**：启动时按音符序列预合成为无缝循环的 `AudioStreamWav`（22.05 kHz / 44.1 kHz 16-bit PCM）；标准速度约 `144 BPM`，当棋盘最高行 `>= 15`（危急高堆叠）或高关卡时平滑切换至加速版（约 `172 BPM`）；暂停时自动暂停或衰减；Top-Out 时停止 BGM 并播放 8-bit 结束短音阶。
  - **独立控制**：设置界面提供 BGM 与 SFX 独立音量滑块和静音开关，持久化至 `user://settings.json`（`BgmVolume` / `SfxVolume` / `BgmMuted` / `SfxMuted`）。
- **攻防与抵消特效（R14）**：
  - **发出攻击**：消行产生对外攻击时，从消行中心发射高亮能量弹道粒子/光束（1–3 行青金、4+ 行/T-Spin/PC 紫金高亮），沿贝塞尔弧线飞向对手小窗并触发对手小窗边缘受击闪光。
  - **抵消垃圾行**：攻击抵消待生成垃圾行时，在己方垃圾行预警条位置触发青白色护盾爆闪与 `"-N 抵消"` 飘字。
  - **被攻击 / 顶起**：收到新垃圾行时预警条红闪脉冲；垃圾行顶起时主棋盘边缘闪过受击红晕并触发轻微向上冲击震动。
- **濒危红色外发光闪烁（R15）**：
  - 有效危险高度定义：`effectiveDangerRow = maxOccupiedRow + Math.Min(pendingGarbage, 8)`（单人局 `pendingGarbage = 0`）。
  - 一级预警（`effectiveDangerRow >= 15`，距顶 ≤ 5 行）：主棋盘四周开启红色外发光呼吸闪烁，并与 `ChiptuneBgm` 加速（约 `172 BPM`）同步联动。
  - 二级紧急（`effectiveDangerRow >= 17` 或 `Next 1` 虚线预览受阻）：闪烁频率显著加快、外发光强度增强。
  - 1v1 对手小窗：根据 `BoardSnapshot` 计算对手有效危险高度，满足濒危条件时对手小窗同步显示红色警示外发光边框。
