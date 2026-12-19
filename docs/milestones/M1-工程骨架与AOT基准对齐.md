# M1：工程骨架与 AOT 基准对齐

里程碑：`M1`　状态：见 [milestones/README.md](README.md)
关联基线：[DESIGN.md](../DESIGN.md) · [development.md](../development.md) · [network-protocol.md](../specs/network-protocol.md)

## 1. 目标与范围边界

一句话：**一次建好可长期开发的 3 工程骨架、依赖守卫测试、Godot 4.8.0 横屏工程、`hi-godot/godot-ai` 本地 MCP 隔离配置与 Windows Desktop 最小 NativeAOT 导出冒烟。** 本阶段结束时还没有可玩的俄罗斯方块棋盘，但任何工程师或 Agent 都能按文档完成构建、单测、打开编辑器并验证 AOT 独立启动。

### 1.1 本阶段包含

- Git 仓库初始化与根级配置（`.gitignore`、`.gitattributes`、`.editorconfig`、`global.json`、`Directory.Build.props`、`Directory.Packages.props`）。
- `Tetris.sln` 与 3 个工程（`Tetris.Core`、`Tetris.Core.Tests`、`Tetris.Godot`）及单向依赖。
- 架构依赖守卫单测（`AssemblyDependencyTests`）与基础冒烟单测（`SmokeTests`）。
- Godot 4.8.0 最小横屏工程（`project.godot`、`Tetris.Godot.csproj`、`export_presets.cfg`、`Scenes/Startup.tscn`、`Scripts/Startup.cs`）。
- 本地安装 [`hi-godot/godot-ai`](https://github.com/hi-godot/godot-ai) 插件到 `src/Tetris.Godot/addons/godot_ai/`，并配置 Git 忽略与导出排除。
- L1（构建/单测）、L2（文档规范）与 L3 前置自检 + Windows Desktop 最小 NativeAOT 导出冒烟。

### 1.2 本阶段不包含（明确去向）

| 项 | 去向 |
|---|---|
| 棋盘模型、7-Bag、SRS/180° 踢墙、T-Spin、Hold、Ghost、垃圾行引擎与协议编解码 | M2 |
| 程序化渲染、顶端虚线预览、垃圾行预警条、音效、马拉松/40L Sprint、本地存档 | M3 |
| DAS/ARR/SDF 处理器、手柄热插拔隐藏虚拟按键、左右 4+4 多点触控 | M4 |
| UDP 多网卡发现、ENet 1v1 房间/对战 HUD、结算与 Rematch | M5 |
| Android `linux-bionic-arm64` 真机 APK 验收与 `R1`–`R13` 全量端到端检查 | M6 |

## 2. 文件清单与精确配置规格

### 2.1 根级工程文件

| 文件 | 关键配置 |
|---|---|
| `.gitignore` | `bin/`、`obj/`、`build/`、`.godot/`、`.vs/`、`.mcp/`、`*.user`、`*.uid`、`src/Tetris.Godot/addons/godot_ai/`、`src/Tetris.Godot/addons/.godot_ai_update/`、`src/Tetris.Godot/android/` |
| `.gitattributes` | `* text=auto eol=lf`；`*.md`、`*.cs`、`*.csproj`、`*.props`、`*.json`、`*.tscn`、`*.godot`、`*.cfg`、`*.sln`、`*.ps1` 强制 `eol=lf`；`*.png`/`*.ico`/`*.wav`/`*.apk`/`*.exe` 标记 `binary` |
| `.editorconfig` | `root = true`；全局 `charset = utf-8`、`end_of_line = lf`、`insert_final_newline = true`；`*.cs` 4 空格缩进；`*.{csproj,props,json}` 2 空格缩进 |
| `global.json` | `{ "sdk": { "version": "10.0.401", "rollForward": "latestPatch" } }` |
| `Directory.Build.props` | `TargetFramework=net10.0`、`LangVersion=latest`、`Nullable=enable`、`ImplicitUsings=enable`、`TreatWarningsAsErrors=true` |
| `Directory.Packages.props` | `ManagePackageVersionsCentrally=true`；集中管理测试包版本 `Microsoft.NET.Test.Sdk`、`xunit`、`xunit.runner.visualstudio`（版本与本机缓存或参考项目 `E:\learn\mahjong\Directory.Packages.props` 对齐：`17.14.1` / `2.9.3` / `3.1.4`） |

### 2.2 解决方案与 3 工程依赖方向

| 工程 | 路径 | SDK / 类型 | 引用 |
|---|---|---|---|
| `Tetris.Core` | `src/Tetris.Core/Tetris.Core.csproj` | `Microsoft.NET.Sdk` 类库 | 无（严禁引用 `GodotSharp`、`System.Net`、`System.Security.Cryptography`） |
| `Tetris.Core.Tests` | `src/Tetris.Core.Tests/Tetris.Core.Tests.csproj` | `Microsoft.NET.Sdk` xUnit | `Tetris.Core`、CPM 测试包 |
| `Tetris.Godot` | `src/Tetris.Godot/Tetris.Godot.csproj` | `Godot.NET.Sdk/4.8.0` | `Tetris.Core`（详见 [development.md §2.2](../development.md#22-godot-客户端-csproj-配方基于参考项目迁移至-480)） |

- `src/Tetris.Core/CoreInfo.cs`：最小占位静态类，暴露 `public const string EngineName = "Tetris.Core";` 与 `public const int ProtocolVersion = 1;`，供 `Tetris.Godot` 与测试工程验证跨程序集调用。
- `src/Tetris.Core.Tests/AssemblyDependencyTests.cs`：通过 `typeof(CoreInfo).Assembly.GetReferencedAssemblies()` 断言不存在名称等于或以 `.` 分隔前缀匹配 `GodotSharp`、`System.Net`、`System.Security.Cryptography` 的引用。
- `src/Tetris.Core.Tests/SmokeTests.cs`：断言 `CoreInfo.EngineName == "Tetris.Core"` 且 `CoreInfo.ProtocolVersion == 1`。
- `src/Tetris.Godot/Tetris.Godot.csproj`：严格采用 [development.md §2.2](../development.md#22-godot-客户端-csproj-配方基于参考项目迁移至-480) 配方（`PublishAot` 条件、`ManagePackageVersionsCentrally=false`、`WarningsNotAsErrors=IL2104;IL3053`、`linux-bionic-*` 实验性属性与 `-Wl,--undefined-version`、3 个 `TrimmerRootAssembly`：`Tetris.Godot` / `Tetris.Core` / `GodotSharp`）。

### 2.3 Godot 4.8.0 工程配置

`src/Tetris.Godot/project.godot` 关键键值（`config_version=5`）：

| Section / Key | 值 |
|---|---|
| `application/config/name` | `"Tetris"` |
| `application/config/version` | `"0.1.0"` |
| `application/run/main_scene` | `"res://Scenes/Startup.tscn"` |
| `application/config/features` | `PackedStringArray("4.8", "C#", "GL Compatibility")` |
| `display/window/size/viewport_width` | `1280` |
| `display/window/size/viewport_height` | `720` |
| `display/window/stretch/mode` | `"canvas_items"` |
| `display/window/stretch/aspect` | `"expand"` |
| `display/window/handheld/orientation` | `4`（横屏传感器） |
| `dotnet/project/assembly_name` | `"Tetris.Godot"` |
| `dotnet/project/solution_directory` | `"../../"` |
| `rendering/renderer/rendering_method` | `"gl_compatibility"` |
| `rendering/renderer/rendering_method.mobile` | `"gl_compatibility"` |
| `textures/vram_compression/import_etc2_astc` | `true` |

`src/Tetris.Godot/export_presets.cfg` 两个预设（参数对齐 [development.md §2.4](../development.md#24-export_presetscfg-关键项)）：

- **`Windows Desktop`**：`export_path="../../build/windows/Tetris.exe"`、`binary_format/architecture="x86_64"`、`binary_format/embed_pck=true`、`exclude_filter="addons/godot_ai/*"`、`dotnet/include_scripts_content=false`、`dotnet/include_debug_symbols=true`。
- **`Android`**：`export_path="../../build/android/Tetris.apk"`、`gradle_build/use_gradle_build=true`、`architectures/arm64-v8a=true`（其余架构关闭）、`dotnet/android_use_linux_bionic=true`、`exclude_filter="addons/godot_ai/*"`、`dotnet/include_scripts_content=false`、`dotnet/include_debug_symbols=false`、`screen/immersive_mode=true`、`package/unique_name="com.tetris.lan"`、`package/name="Tetris"`，必开权限：`internet`、`access_network_state`、`access_wifi_state`、`change_wifi_multicast_state`。

### 2.4 最小启动场景（`Startup`）

- `src/Tetris.Godot/Scenes/Startup.tscn`：根节点 `Control`（全屏锚点），挂接 `res://Scripts/Startup.cs`；子节点含纯色背景 `ColorRect`（`#0D1117`）与居中标题 `Label`（`Tetris`）。
- `src/Tetris.Godot/Scripts/Startup.cs`：
  - 启动时调用 `CoreInfo.EngineName` 与 `CoreInfo.ProtocolVersion`，打印 `TETRIS CORE OK version=1`（确保 ILC 保留对 `Tetris.Core` 的引用链）。
  - 检查 `OS.GetCmdlineArgs()`（及 `OS.GetCmdlineUserArgs()`）是否包含 `--smoke`：
    - 含 `--smoke`：打印 `M1 SMOKE OK`，累计 `_Process` 第 2 帧后调用 `GetTree().Quit(0)`。
    - 不含 `--smoke`：打印 `TETRIS READY` 并保持运行。

## 3. 分步实施任务表（T1–T6）

| 任务 | 内容 | 写作用域 | 验收层 | 依赖 | 状态 |
|---|---|---|---|---|---|
| T1 | 初始化 Git 仓库与根级配置（`.gitignore`/`.gitattributes`/`.editorconfig`/`global.json`/`Directory.Build.props`/`Directory.Packages.props`/`NuGet.config`） | 仓库根目录 | L2 | — | 已完成 |
| T2 | 创建 `Tetris.sln`、`Tetris.Core`（含 `CoreInfo.cs`）、`Tetris.Core.Tests`（含 `AssemblyDependencyTests.cs`、`SmokeTests.cs`） | `Tetris.sln`、`src/Tetris.Core/`、`src/Tetris.Core.Tests/` | L1 | T1 | 已完成 |
| T3 | 创建 `src/Tetris.Godot` 工程（`Tetris.Godot.csproj`、`project.godot`、`export_presets.cfg`、`Startup.tscn`、`Startup.cs`） | `src/Tetris.Godot/` | L1 | T2 | 已完成 |
| T4 | 本地安装并启用 [`hi-godot/godot-ai`](https://github.com/hi-godot/godot-ai) 到 `src/Tetris.Godot/addons/godot_ai/`；核对 `git status` 未追踪插件文件且 Godot MCP 探活通过 | `src/Tetris.Godot/addons/godot_ai/`（gitignored） | 手工/MCP | T3 | 进行中（已复制且 gitignored；待用户在 Godot 4.8 打开工程并启用插件） |
| T5 | 执行 L1 全量构建与单测、L3 前置自检与 Windows Desktop 最小 NativeAOT 导出 + `--smoke` 冒烟 | `build/windows/`（gitignored） | L1, L3 | T3 | 进行中（L1 与 headless JIT `--smoke` 已通过；Windows AOT 导出缺 `4.8.stable.mono/windows_release_x86_64.exe` 模板未跑） |
| T6 | 检查 `project.godot` 无残留 `_mcp_game_helper`/`[editor_plugins]`，跑 L2 校验，完成本地 Conventional Commit（不 push）并停下汇报 | 全仓 | L2 | T4, T5 | 已完成（待最终汇报） |

注：T4 插件安装后若 Godot 编辑器自动向 `project.godot` 写入 `[editor_plugins]` 或 `_mcp_game_helper` 自动加载项，在执行 T5 导出与 T6 提交前须先剥离这些临时项，避免把 MCP 调试代码打进 AOT 产物或提交到仓库。

## 4. 精确验收命令与通过判据

### 4.1 L1 构建与单测

```powershell
dotnet build Tetris.sln
dotnet test Tetris.sln
```

- 判据：两条命令均退出码 `0`、零警告；`AssemblyDependencyTests` 与 `SmokeTests` 全部通过。

### 4.2 L3 前置自检

```powershell
dotnet --list-sdks
Test-Path "D:\Program Files\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe"
Test-Path "$env:APPDATA\Godot\export_templates\4.8.stable.mono\windows_release_x86_64.exe"
Get-ItemProperty "HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots" -Name KitsRoot10 -ErrorAction SilentlyContinue
vswhere -latest -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
```

- 判据：.NET SDK 含 `10.0.401`、Godot 4.8.0 控制台版与导出模板存在、Windows SDK `KitsRoot10` 与 MSVC C++ 工具链均存在。缺任一项则停下报告缺项，不伪造 AOT 通过。

### 4.3 L3 Windows Desktop 最小 NativeAOT 导出与 `--smoke`

```powershell
Remove-Item -LiteralPath E:\learn\Tetris\build\windows -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory E:\learn\Tetris\build\windows -Force | Out-Null

& "D:\Program Files\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" `
  --headless --path E:\learn\Tetris\src\Tetris.Godot `
  --export-release "Windows Desktop" E:\learn\Tetris\build\windows\Tetris.exe

# 断言 NativeAOT 数据目录不含托管运行库 dll
$dataDir = "E:\learn\Tetris\build\windows\data_Tetris.Godot_windows_x86_64"
Get-ChildItem $dataDir -Filter *.dll | Select-Object -ExpandProperty Name

# 独立运行冒烟
& E:\learn\Tetris\build\windows\Tetris.exe --log-file E:\learn\Tetris\build\m1-smoke.log --smoke
```

- 判据：
  1. 导出退出码 `0` 且无 `ERROR:` 行。
  2. `data_Tetris.Godot_windows_x86_64` 存在且不含 `coreclr.dll`、`hostfxr.dll`、`GodotSharp.dll`。
  3. 导出产物（`Tetris.exe` 及非日志产物）不含 `_mcp_game_helper` 字节串。
  4. `Tetris.exe --smoke` 退出码 `0`，stdout 同时含 `TETRIS CORE OK version=1` 与 `M1 SMOKE OK`。
  5. 若 stderr 仅出现参考文档所述的 Godot Windows 证书库固定两行错误（`get_system_ca_certificates`），记录原样但不判为业务失败；出现任何其它错误行则判失败。

### 4.4 Git 与 MCP 隔离检查

```powershell
git status --ignored -s
Select-String -Path E:\learn\Tetris\src\Tetris.Godot\project.godot -Pattern '_mcp_game_helper|\[editor_plugins\]'
```

- 判据：`addons/godot_ai/` 与 `build/` 均被忽略（`!!`）而不会出现在待提交列表中；`project.godot` 无 `_mcp_game_helper` 与 `[editor_plugins]` 残留。

## 5. 风险与失败处置

| 现象 | 处置 |
|---|---|
| `%APPDATA%\Godot\export_templates\4.8.stable.mono\` 不存在 | 停下提示用户在 Godot 编辑器下载 4.8.0 Mono 导出模板；T1–T4 可先验收，T5 标注「待补模板后重跑」 |
| `dotnet build` 报 CPM 与 `GodotSharp` 版本冲突 | 检查 `src/Tetris.Godot/Tetris.Godot.csproj` 是否设置了 `<ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally>` |
| NativeAOT 导出报 `IL2104` / `IL3053` 变成错误 | 检查 `WarningsNotAsErrors` 是否包含 `IL2104;IL3053` |
| NativeAOT 导出报 `Microsoft.DotNet.ILCompiler` `NU1903` | 切勿强 pin 到无配套 runtime pack 的补丁版；参照 [development.md §2.2](../development.md#22-godot-客户端-csproj-配方基于参考项目迁移至-480) 核查 `NuGetAuditSuppress` 处置 |
| 导出前报错“路径不存在” | 确认先创建 `E:\learn\Tetris\build\windows` 目录再执行导出 |
| 导出产物出现 `_mcp_game_helper` | 先在 `project.godot` 剥离 MCP 自动加载项并重跑导出，检查 `export_presets.cfg` 含 `exclude_filter="addons/godot_ai/*"` |
| `godot_ai` 插件安装后 MCP 未联通 | 确认插件位于 `src/Tetris.Godot/addons/godot_ai/` 且在 Godot 编辑器「项目 → 插件」已启用，不直接跳过 MCP 检查 |

## 6. 实施记录（开工后回填）

| 检查项 | 命令 / 工具 | 结果 | 备注 |
|---|---|---|---|
| T1 Git 与根配置 | `git init -b main` + 根配置写入 | 通过 | 首提交 `048ed0c`（docs）；补充 `NuGet.config` 解决本机双包源触发的 `NU1507` |
| T2/T3 L1 构建与单测 | `dotnet build Tetris.sln` / `dotnet test Tetris.sln --no-build` | 通过（0 警告 0 错误；2/2 单测通过） | `Tetris.Godot.csproj` 按 §5 抑制 `GHSA-p3jp-9v83-76w9`（`NU1903`） |
| T4 `godot_ai` 插件与 MCP 探活 | 从只读参考复制至 `src/Tetris.Godot/addons/godot_ai/` + `git status --ignored -s` | 部分完成 | 文件已就绪且被 Git 忽略（`!! src/Tetris.Godot/addons/`）；待用户在 Godot 4.8 打开工程并启用插件后探活 MCP |
| T5 Headless JIT 冒烟（非 AOT） | `Godot_v4.8-stable_mono_win64_console.exe --headless --path E:\learn\Tetris\src\Tetris.Godot --smoke` | 通过（exit 0） | 输出 `TETRIS CORE OK version=1`、`M1 SMOKE OK`（仅为无头 JIT 功能验证，不作 AOT 证据） |
| T5 L3 前置自检 | 检查 SDK / Godot / 导出模板 / Windows SDK / MSVC | 缺 1 项 | SDK `10.0.401`、Godot 4.8、`E:\Windows Kits\10\`、VS 18 MSVC 均在；`4.8.stable.mono\` 仅含 Android 模板，缺 `windows_release_x86_64.exe` |
| T5 Windows AOT 导出冒烟 | `--export-release "Windows Desktop"` | 未跑 | 阻塞于缺少 `%APPDATA%\Godot\export_templates\4.8.stable.mono\windows_release_x86_64.exe` |
| T6 `project.godot` 卫生与本地提交 | 正则检查 + `git commit` | 通过 | 无 `_mcp_game_helper` / `[editor_plugins]` 残留；本地提交不 push（见 `git log -1`） |
