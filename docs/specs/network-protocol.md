# 局域网发现与 1v1 联机协议契约（network-protocol）

本文件定义局域网 UDP 自动发现（`R3`）、ENet 二进制对战协议（`R2`、`R11`）与房间状态机的唯一权威线格式。所有整数字段一律采用 **小端序（Little-Endian）**，编解码代码位于 `src/Tetris.Core/Protocol/`（零反射、`BinaryReader`/`BinaryWriter` 或 `BinaryPrimitives`）。

## 1. UDP 局域网自动发现（R3）

### 1.1 端口与广播策略（兼容热点与同 Wi-Fi）

- 发现端口：`47888`（UDP）。
- 游戏传输端口：默认 `47889`（ENet/UDP），可由房主配置并随信标下发。
- 广播周期：房主处于 `Lobby` 等待客机状态时，每 `1000ms` 发送一次信标。
- **多网卡定向广播（关键）**：手机开热点（A 连 B 热点）或 PC 双网卡/虚拟网卡环境下，仅向 `255.255.255.255` 发包经常被系统路由到错误网卡。房主每次发信标时必须：
  1. 枚举所有 `OperationalStatus == Up` 且非回环（`NetworkInterfaceType != Loopback`）的 IPv4 网卡地址。
  2. 对每个 `UnicastIPAddressInformation`，计算子网定向广播地址 `broadcastIp = ip | ~subnetMask`，发送一份 UDP 信标。
  3. 额外向 `255.255.255.255:47888` 发送一份兜底信标（目标地址去重）。
  4. 单个网卡发送异常（如 `SocketException`）仅跳过该网卡并记录日志，不中断其余网卡广播。
- **客机监听**：绑定 `0.0.0.0:47888`（开启 `ReuseAddress`；若端口被占用则给出明确错误提示）。记录每个房间的 `senderIp`（取自 UDP `ReceiveFrom` 源地址，而非信标内自报 IP，避免多网卡/NAT 地址失真）。
- **多网卡合并与择优连接**：同一房主在多网卡环境下会从多个源 IP 发出相同 `RoomId` 的信标；客机必须按 `RoomId` 合并显示为单个房间条目，并保留全部未过期的候选源 IP（各 IP 独立按 `3500ms` 过期清理）。玩家点击加入时并行尝试所有候选 IP，首个连通的 ENet 连接生效并立即断开其余候选连接。
- **过期清理**：若某房间超过 `3500ms` 未收到新信标，则从房间列表移除。
- **手动输入 IP 兜底**：局域网大厅 UI 必须同时提供「输入房主 IP + 端口（默认 `47889`）直接加入」入口，应对路由器禁用广播或热点隔离场景。

### 1.2 发现信标包格式（最大 256 字节）

| 偏移 | 字段 | 类型 | 说明 |
|---|---|---|---|
| 0 | `Magic` | `4 bytes ASCII` | 固定 `"TTR1"` (`0x54 0x54 0x52 0x31`) |
| 4 | `ProtocolVersion` | `u8` | 当前固定 `1` |
| 5 | `RoomId` | `u32` | 房主随机生成的临时房间标识（用于去重） |
| 9 | `GamePort` | `u16` | ENet 监听端口（默认 `47889`） |
| 11 | `PlayerCount` | `u8` | 当前房间内玩家数（`1` 或 `2`） |
| 12 | `MaxPlayers` | `u8` | 一期固定 `2` |
| 13 | `RoomState` | `u8` | `0 = Lobby`, `1 = Countdown`, `2 = Playing`, `3 = Result` |
| 14 | `HostNameLen` | `u8` | UTF-8 字节长度（上限 `32`） |
| 15 | `HostName` | `N bytes UTF-8` | 房主显示昵称 |
| 15+N | `RoomNameLen` | `u8` | UTF-8 字节长度（上限 `32`） |
| 16+N | `RoomName` | `M bytes UTF-8` | 房间名 |

校验规则：`Magic != "TTR1"` 或 `ProtocolVersion != 1` 或长度不匹配时直接丢弃。

## 2. ENet 1v1 传输与二进制消息协议（R2、R11）

### 2.1 传输架构与通道划分

- 同步模型：**本地 0 延迟模拟 + ENet 状态与事件同步**。双方各自在本地运行 `TetrisGame` 保持零输入延迟；通过 ENet 同步紧凑棋盘快照、垃圾行攻击事件与对局结算事件。
- 通道划分：
  - **Channel 0（Reliable Ordered）**：握手、准备、开局、垃圾行攻击、Top-Out、结算、再来一局、心跳。
  - **Channel 1（Unreliable Sequenced）**：`BoardSnapshot`（约 `15–20 Hz` 节流发送，或在锁块/消行/Hold 变化时立即补发一帧；允许丢旧帧）。
- 通用包头（每条 ENet 消息固定 2 字节起头）：

| 偏移 | 字段 | 类型 | 说明 |
|---|---|---|---|
| 0 | `MsgType` | `u8` | 消息类型编号（`0x01`–`0x0B`） |
| 1 | `SenderPlayerId` | `u8` | 发送方 `PlayerId`（房主固定 `0`，客机 `1`；预留 `2..254` 多人扩展） |
| 2.. | `Payload` | 变长 | 按 `MsgType` 解析 |

### 2.2 消息目录与字节布局

| `MsgType` | 名称 | 通道 | Payload 字段（小端序） |
|---|---|---|---|
| `0x01` | `Hello` | Ch0 | `u8 ProtocolVersion(=1)`, `u8 NameLen(<=32)`, `UTF-8 PlayerName` |
| `0x02` | `Welcome` | Ch0 | `u8 AssignedPlayerId`, `u8 RejectReason(0=OK,1=Full,2=VersionMismatch,3=InMatch)`, `u8 HostNameLen`, `UTF-8 HostName` |
| `0x03` | `ReadyState` | Ch0 | `u8 PlayerId`, `u8 IsReady(0/1)` |
| `0x04` | `MatchStart` | Ch0 | `u32 MatchId`, `u32 SeedPlayer0`, `u32 SeedPlayer1`（房主可配同种子，默认 `SeedPlayer1 == SeedPlayer0`）, `u16 CountdownMs(=3000)`, `u16 ComboTimeoutMs(0=无限时, 默认2000)`, `u8 CurrentRound(1..N)`, `u8 TotalRounds(1/5/10/15/20, 默认5)` |
| `0x05` | `BoardSnapshot` | Ch1 | `u32 Seq`, `u32 Score`, `u16 Lines`, `i16 Combo`, `u8 PendingGarbage`, `u8 Flags`(bit0=B2B, bit1=HasHold), `u8 HoldPiece(0..7)`, `u8 ActivePiece(0..7)`, `u8 ActiveRot(0..3)`, `i8 ActiveX`, `i8 ActiveY`, `u8[110] GridNibbles` |
| `0x06` | `GarbageAttack` | Ch0 | `u32 MatchId`, `u32 AttackSeq`, `u8 TargetPlayerId`, `u8 Lines(>=1)`, `u8 HoleColumn(0..9)`, `u8 ReasonCode`(0=Normal,1=Tetris,2=TSpin,3=TSpinMini,4=PC) |
| `0x07` | `PlayerTopOut` | Ch0 | `u32 MatchId`, `u8 PlayerId`, `u32 FinalScore`, `u16 FinalLines`, `u32 ElapsedMs` |
| `0x08` | `MatchResult` | Ch0 | `u32 MatchId`, `u8 WinnerPlayerId(255=Draw)`, `u8 Reason(0=TopOut,1=Disconnect)`, `u32 Score0`, `u32 Score1`, `u16 Lines0`, `u16 Lines1`, `u8 CurrentRound`, `u8 TotalRounds`, `u8 Wins0`, `u8 Wins1`, `u8 IsSeriesFinal(0=小局结算, 1=总结算)` |
| `0x09` | `RematchRequest` | Ch0 | `u32 MatchId`, `u8 PlayerId`, `u8 WantRematch(0/1)`（小局结算用作「继续下一局」，总结算用作「再来一轮」） |
| `0x0A` | `Ping` | Ch0 | `u32 TimestampMs` |
| `0x0B` | `Pong` | Ch0 | `u32 EchoTimestampMs` |

### 2.3 `GridNibbles`（110 字节）压缩格式

- 编码范围：可见行 `y = 0..19` 与缓冲底 2 行 `y = 20..21`，共 `22` 行 × `10` 列 = `220` 格。
- 每格占 `4 bit`（`CellKind` 取值 `0..8`，`0 = Empty`、`1..7 = I/O/T/S/Z/J/L`、`8 = Garbage`）。
- 打包顺序：按行优先（`index = y * 10 + x`），偶数格放低 4 位、奇数格放高 4 位：`byte[i] = (cell[2*i] & 0x0F) | ((cell[2*i+1] & 0x0F) << 4)`，总计固定 `110` 字节。
- `BoardSnapshot` 不包含 `Next` 队列，减少无关带宽；对手小窗仅需渲染其网格、当前下落块、Hold、分数、行数、连击与待生成垃圾行数。

## 3. 房间状态机与异常处理

```text
Lobby --(双方 Ready)--> Countdown (3000ms) --(倒计时结束)--> Playing
  ^                                                            |
  |                                      (任一方 TopOut)        | (断线)
  |                                            v               v
  |                                       RoundResult     SeriesResult
  |                                     (IsSeriesFinal=0) (IsSeriesFinal=1)
  |                                        |        |          |
  |                          (未打满且双方继续)  (已打满)      |
  |                                        v        v          |
  |                                   Countdown  SeriesResult  |
  +--------------(任一方取消/返回大厅)--------------------------+
  +--------------(双方点击再来一轮)-----> Countdown (重置第 1 局)
```

- **多局连打赛制（R16）**：开房默认 `TotalRounds = 5`（房主可在 `1 / 5 / 10 / 15 / 20` 中选择）。每小局结束广播 `MatchResult(IsSeriesFinal = 0)`（携带当前局数、总盘数与双方胜场 `Wins0` / `Wins1`），显示两位玩家本局结算并等待**双方均发送 `RematchRequest(WantRematch=1)`（「继续」）**后进入下一小局 `Countdown`；当 `CurrentRound == TotalRounds` 时直接广播 `IsSeriesFinal = 1` 展示总结算（总胜场、累计分数、累计消行），此时点击「再来一轮」重置为第 1 局。

- **房主权威结算**：客机触发 Top-Out 时向房主发 `PlayerTopOut`，由房主判定并广播 `MatchResult`（若极短时间窗口内双方同时 Top-Out，可判定 `WinnerPlayerId = 255` 平局或按先到达序结算）。
- **攻击转发与路由**：
  - 房主发出的 `GarbageAttack` 直接发给客机（`TargetPlayerId = 1`）。
  - 客机发出的 `GarbageAttack` 发给房主（`TargetPlayerId = 0`）；后续扩展多人时，仅需由房主按 `TargetPlayerId` 转发即可。
- **心跳与断线**：`Playing` 与 `Lobby` 期间每 `1000ms` 互发 `Ping`/`Pong`；若连续 `5000ms` 未收到对端任何数据包或 ENet 触发 Disconnect：
  - `Playing` 阶段：视为对端断线判负，本地展示「对手已断开连接」结算并允许返回大厅。
  - `Lobby` / `Result` 阶段：客机断开时房主回到等待态并恢复 UDP 信标广播；房主断开时客机退回大厅列表并提示房主已解散房间。
- **Android 防睡眠/广播权限**：Android 导出预设必须开启 `internet`、`access_network_state`、`access_wifi_state`、`change_wifi_multicast_state`（见 [development.md](../development.md)）。
