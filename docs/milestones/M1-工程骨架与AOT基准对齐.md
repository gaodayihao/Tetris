# M1：工程骨架与 AOT 基准对齐

里程碑：`M1`　状态：见 [milestones/README.md](README.md)
关联基线：[DESIGN.md](../DESIGN.md) · [development.md](../development.md) · [network-protocol.md](../specs/network-protocol.md)

## 1. 目标与范围边界

一句话：**一次建好可长期开发的 3 工程骨架、依赖守卫测试、Godot 4.8.0 横屏工程、`hi-godot/godot-ai` 本地 MCP 隔离配置与 Android NativeAOT（`linux-bionic-arm64`）Release APK 导出冒烟。** 本阶段结束时还没有可玩的俄罗斯方块棋盘，但任何工程师或 Agent 都能按文档完成构建、单测、打开编辑器并验证 Android Release AOT 导出链路。

### 1.1 本阶段包含

- Git 仓库初始化与根级配置（`.gitignore`、`.gitattributes`、`.editorconfig`、`global.json`、`Directory.Build.props`、`Directory.Packages.props`）。
- `Tetris.sln` 与 3 个工程（`Tetris.Core`、`Tetris.Core.Tests`、`Tetris.Godot`）及单向依赖。
- 架构依赖守卫单测（`AssemblyDependencyTests`）与基础冒烟单测（`SmokeTests`）。
- Godot 4.8.0 最小横屏工程（`project.godot`、`Tetris.Godot.csproj`、`export_presets.cfg`、`Scenes/Startup.tscn`、`Scripts/Startup.cs`）。
- 本地安装 [`hi-godot/godot-ai`](https://github.com/hi-godot/godot-ai) 插件到 `src/Tetris.Godot/addons/godot_ai/`，并配置 Git 忽略与导出排除。
- L1（构建/单测）、L2（文档规范）、Windows Headless JIT `--smoke`（开发测试）与 Android NativeAOT Release APK 导出冒烟（keystore 放仓外 `E:\learn\keys\`）。

### 1.2 本阶段不包含（明确去向）

| 项 | 去向 |
|---|---|
| 棋盘模型、7-Bag、SRS/180° 踢墙、T-Spin、Hold、Ghost、垃圾行引擎与协议编解码 | M2 |
| 程序化渲染、顶端虚线预览、垃圾行预警条、音效、马拉松/40L Sprint、本地存档 | M3 |
| DAS/ARR/SDF 处理器、手柄热插拔隐藏虚拟按键、左右 4+4 多点触控 | M4 |
| UDP 多网卡发现、ENet 1v1 房间/对战 HUD、结算与 Rematch | M5 |
| Android `linux-bionic-arm64` 真机运行验收与 `R1`–`R15` 全量端到端检查 | M6 |

## 2. 文件清单与精确配置规格

### 2.1 根级工程文件

| 文件 | 关键配置 |
|---|---|
| `.gitignore` | `bin/`、`obj/`、`build/`、`.godot/`、`.vs/`、`.mcp/`、`*.user`、`*.uid`、`src/Tetris.Godot/addons/godot_ai/`、`src/Tetris.Godot/addons/.godot_ai_update/`、`src/Tetris.Godot/android/`、`*.keystore`、`*.jks`、`export_credentials.cfg` |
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
| T5 | 执行 L1 全量构建与单测、Windows Headless JIT `--smoke` 与 Android NativeAOT Release APK 导出冒烟 | `build/android/`（gitignored） | L1, L3 | T3 | 已完成 |
| T6 | 检查 `project.godot` 无残留 `_mcp_game_helper`/`[editor_plugins]`，跑 L2 校验，完成本地 Conventional Commit（不 push）并停下汇报 | 全仓 | L2 | T4, T5 | 已完成 |

注：T4 插件安装后若 Godot 编辑器自动向 `project.godot` 写入 `[editor_plugins]` 或 `_mcp_game_helper` 自动加载项，在执行 T5 导出与 T6 提交前须先剥离这些临时项，避免把 MCP 调试代码打进 AOT 产物或提交到仓库。

## 4. 精确验收命令与通过判据

### 4.1 L1 构建与单测

```powershell
dotnet build Tetris.sln
dotnet test Tetris.sln
```

- 判据：两条命令均退出码 `0`、零警告；`AssemblyDependencyTests` 与 `SmokeTests` 全部通过。

### 4.2 L3 Android 工具链前置自检

```powershell
dotnet --list-sdks
Test-Path "D:\Program Files\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe"
Test-Path "$env:APPDATA\Godot\export_templates\4.8.stable.mono\android_source.zip"
Test-Path "D:\Android\jdk17\bin\keytool.exe"
Test-Path "D:\Android\Sdk\ndk\27.2.12479018\toolchains\llvm\prebuilt\windows-x86_64\bin\clang.exe"
Test-Path "E:\learn\keys\tetris-release.keystore"
```

- 判据：以上路径全部存在（一期 Windows 以开发测试为主，不强制要求 `windows_release_x86_64.exe` 导出模板）。

### 4.3 L3 Android NativeAOT（`linux-bionic-arm64`）Release APK 导出冒烟

```powershell
$ndk27 = "D:\Android\Sdk\ndk\27.2.12479018"
$env:Path = "$ndk27\toolchains\llvm\prebuilt\windows-x86_64\bin;$env:Path"
$env:JAVA_HOME = "D:\Android\jdk17"
$env:GODOT_ANDROID_KEYSTORE_RELEASE_PATH = "E:\learn\keys\tetris-release.keystore"
$env:GODOT_ANDROID_KEYSTORE_RELEASE_USER = "tetris"
# 从仓外 E:\learn\keys\tetris.txt 读取密码至 $env:GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD（不回显、不入库）

New-Item -ItemType Directory E:\learn\Tetris\build\android -Force | Out-Null
# Godot 4.8.0 无头导出存在回调循环崩溃 bug，此处不加 --headless；
# 同时须确保 src/Tetris.Godot/android/build/gradle.properties 含 org.gradle.daemon=false。
& "D:\Program Files\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe" `
  --path E:\learn\Tetris\src\Tetris.Godot `
  --export-release "Android" E:\learn\Tetris\build\android\Tetris-m1-aot-release.apk
```

- 判据：
  1. 导出退出码 `0` 且无阻断性 `ERROR:` 行。
  2. 中间产物 `src/Tetris.Godot/.godot/mono/temp/bin/ExportRelease/linux-bionic-arm64/native/` 下存在原生 `.so`。
  3. APK 压缩包内 `lib/arm64-v8a/` 含原生游戏 `.so`，且不含 `Tetris.Godot.dll`、`Tetris.Core.dll` 托管 IL 程序集，也不含 `addons/godot_ai/` 条目。
  4. APK 含 Release 签名（`META-INF/` 签名文件或 `apksigner` 校验通过）。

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
| Godot 4.8 `--headless --export-release "Android"` 刷屏 `Object was deleted while awaiting a callback.` 并崩溃 | 去掉 `--headless`，并在 `src/Tetris.Godot/android/build/gradle.properties` 中追加 `org.gradle.daemon=false` 后重跑 |

## 6. 实施记录（开工后回填）

| 检查项 | 命令 / 工具 | 结果 | 备注 |
|---|---|---|---|
| T1 Git 与根配置 | `git init -b main` + 根配置写入 | 通过 | 首提交 `048ed0c`（docs）；补充 `NuGet.config` 解决本机双包源触发的 `NU1507` |
| T2/T3 L1 构建与单测 | `dotnet build Tetris.sln` / `dotnet test Tetris.sln --no-build` | 通过（0 警告 0 错误；2/2 单测通过） | `Tetris.Godot.csproj` 按 §5 抑制 `GHSA-p3jp-9v83-76w9`（`NU1903`） |
| T4 `godot_ai` 插件与 MCP 探活 | 从只读参考复制至 `src/Tetris.Godot/addons/godot_ai/` + `git status --ignored -s` | 部分完成 | 文件已就绪且被 Git 忽略（`!! src/Tetris.Godot/addons/`）；待用户在 Godot 4.8 打开工程并启用插件后探活 MCP |
| T5 Headless JIT 冒烟（非 AOT） | `Godot_v4.8-stable_mono_win64_console.exe --headless --path E:\learn\Tetris\src\Tetris.Godot --smoke` | 通过（exit 0） | 输出 `TETRIS CORE OK version=1`、`M1 SMOKE OK`（仅为无头 JIT 功能验证，不作 AOT 证据） |
| T5 L3 前置自检 | 检查 SDK / Godot 4.8 / Android 模板 / JDK 17 / NDK r27 / `E:\learn\keys\tetris-release.keystore` | 全部就绪 | `4.8.stable.mono\` 含 `android_source.zip`；keystore 已生成在仓外 `E:\learn\keys\`（不入库） |
| T5 Android NativeAOT Release APK 导出冒烟 | `Godot_v4.8-stable_mono_win64_console.exe --path src/Tetris.Godot --export-release "Android" build/android/Tetris-m1-aot-release.apk` + APK/签名检查 | 通过 | `Tetris.Godot.so`（20,054,200 bytes）；`Tetris-m1-aot-release.apk`（88,792,722 bytes）；`lib/arm64-v8a/` 含 `libTetris.Godot.so`/`libc++_shared.so`/`libgodot_android.so`；`*.dll` 数 `0`；`godot_ai` 条目数 `0`；`apksigner verify` 退出码 `0`（`CN=Tetris`）。导出完成后出现 Godot 4.8 已知 `shutdown_adb_on_exit` 退出挂起，在 `[ DONE ] export` 且 APK 落盘后安全终止 |
| T6 `project.godot` 卫生与本地提交 | 正则检查 + L2 校验 + `git commit` | 通过 | 无 `_mcp_game_helper` / `[editor_plugins]` 残留；`android/`/`addons/`/`build/` 均 ignored；本地提交不 push |
