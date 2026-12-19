# AGENTS.md（根：常驻规矩）

本文件只放跨目录常驻规矩，每条保持简洁并指向唯一权威文档；同一信息只写一处。

## 开工读序

1. 本文件。
2. [docs/DESIGN.md](docs/DESIGN.md)：一期需求追踪（`R1`–`R16`）、架构分层、核心规则、攻击与输入/UI 规格。
3. [docs/specs/network-protocol.md](docs/specs/network-protocol.md)：局域网 UDP 发现（热点/Wi-Fi）与 ENet 二进制协议契约。
4. [docs/development.md](docs/development.md)：本机工具链、Godot 4.8 NativeAOT（PC & Android `linux-bionic`）配置、验证分层与提交流程。
5. [docs/milestones/README.md](docs/milestones/README.md)：M1–M6 里程碑范围、交付物与验收判据。

冲突裁决：用户最新指令 > 本文件 > `docs/specs/network-protocol.md` / `docs/DESIGN.md` > `docs/development.md` / `docs/milestones/README.md`。

## 仓库图

| 路径 | 放什么 |
|---|---|
| `src/Tetris.Core/` | 纯 C# 核心引擎与协议编解码（零 `GodotSharp` / `System.Net` / OpenSSL 依赖） |
| `src/Tetris.Core.Tests/` | xUnit 单元测试（规则、踢墙、T-Spin、垃圾行抵消与顶起、协议往返） |
| `src/Tetris.Godot/` | Godot 4.8.0 C# 客户端工程（渲染、音效、输入/手柄/虚拟按键、UDP/ENet、UI 场景） |
| `docs/` | 设计基线、网络协议契约、开发与 AOT 手册、里程碑计划 |
| `build/` | 本地构建与 PC/Android AOT 导出产物（gitignored） |

## 常驻规矩

1. **`docs/DESIGN.md` 是需求与设计唯一基线**：需求编号 `R1`–`R16` 不可删减或偏离；变更设计须同批更新对应文档。→ [DESIGN.md](docs/DESIGN.md)
2. **一事实一归宿**：本文件放跨目录规矩；游戏规则与 UI/输入归 [DESIGN.md](docs/DESIGN.md)；线格式与房间状态机归 [network-protocol.md](docs/specs/network-protocol.md)；工程/AOT/验证流程归 [development.md](docs/development.md)；排期与验收归 [milestones/README.md](docs/milestones/README.md)。
3. **分层隔离**：`Tetris.Core` 严禁引用 `GodotSharp`、`System.Net`、`System.Security.Cryptography`；所有核心规则与攻击计算必须在 `Tetris.Core` 实现并配套单元测试。
4. **NativeAOT 与 Android `linux-bionic` 约束**：禁止反射式序列化与 `[Rpc]` 反射依赖，禁止调用依赖 OpenSSL/JNI 的 `.NET` API（如 `RandomNumberGenerator`、`SHA256`、`HttpClient` HTTPS）；联机协议使用手写二进制编解码，随机源使用纯托管确定性 PRNG 或 `/dev/urandom` 等非 OpenSSL 方案，存档使用 `System.Text.Json` Source Generation 或手写编解码。→ [development.md](docs/development.md)
5. **Godot 编辑器操作先探活 MCP**：涉及场景、节点、资源、导出预设修改时，优先探活并使用 Godot MCP。→ [development.md](docs/development.md)
6. **验证匹配改动**：按 L1（构建与单测）/ L2（文档编码、链接与规范）/ L3（Android NativeAOT Release APK 导出冒烟，Windows 以开发测试为主）执行；汇报只写实际运行过的命令与结果。→ [development.md](docs/development.md)
7. **一任务一提交**：使用 Conventional Commit（`feat`/`fix`/`docs`/`refactor`/`chore`/`test`），本地提交不 push；完成后停下汇报并等待确认。→ [development.md](docs/development.md)
8. **文档格式**：所有 Markdown 使用 UTF-8（无 BOM）与 LF 换行。

## 红线

- **不 push**：提交留在本地，由用户推送。
- **不伪造绿灯**：未运行的测试或导出如实写「未跑」；未实现的门禁如实写「待实现」。
- **不动外部参考仓库**：`E:\learn\mahjong` 等外部项目仅作只读参考，严禁修改。
- **不提交密钥与签名文件**：keystore、密码、签名脚本一律存放在仓外 `E:\learn\keys\`，通过环境变量注入构建，严禁写入 `export_presets.cfg` 或提交到 Git。
- **不删减必填内容**：需求编号 `R1`–`R16`、协议契约字段与里程碑验收判据只增不减（变更须经用户确认）。
