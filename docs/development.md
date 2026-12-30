# 开发、AOT 导出与验证手册（development）

本文档汇集本机工具链现状、Godot 4.8.0 NativeAOT（Windows PC 与 Android `linux-bionic-arm64`）配置配方、验证分层与提交规范。参考项目 `E:\learn\mahjong`（Godot 4.7.2）仅作只读对照，严禁修改。

## 1. 本机工具链基线

| 工具 | 路径 / 版本 | 状态说明 |
|---|---|---|
| .NET SDK | `10.0.401` (`C:\Program Files\dotnet\sdk`) | 已验证 |
| Godot Mono | `4.8.0-stable` (`D:\Program Files\Godot_v4.8-stable_mono_win64`) | 控制台程序 `Godot_v4.8-stable_mono_win64_console.exe` |
| JDK | OpenJDK 17（`D:\Android\jdk17`） | 已验证（含 `keytool.exe`） |
| Android SDK | `D:\Android\Sdk` | 已验证 |
| Android NDK | r27（`D:\Android\Sdk\ndk\27.2.12479018`） | 已验证；优先 NDK r27 以规避 r29 在 `.NET 10` NativeAOT 链接阶段的符号冲突 |
| Godot 导出模板 | `%APPDATA%\Godot\export_templates\4.8.stable.mono\` | 已含 `android_debug.apk`、`android_release.apk`、`android_source.zip` |
| 发布签名目录（仓外） | `E:\learn\keys\`（`tetris-release.keystore`） | **严禁入库**；仅通过环境变量注入构建 |

## 2. 解决方案与 NativeAOT 工程配置

### 2.1 根级 MSBuild 属性（`Directory.Build.props`）

- `TargetFramework = net10.0`
- `LangVersion = latest`
- `Nullable = enable`
- `ImplicitUsings = enable`
- `TreatWarningsAsErrors = true`

### 2.2 Godot 客户端 `.csproj` 配方（基于参考项目迁移至 4.8.0）

`src/Tetris.Godot/Tetris.Godot.csproj` 关键配置项：

```xml
<Project Sdk="Godot.NET.Sdk/4.8.0">

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <!-- 桌面端与 Android linux-bionic-* 走 NativeAOT；传统 android-* 走标准 Mono 运行时 -->
    <PublishAot Condition="!$([System.String]::Copy('$(RuntimeIdentifier)').StartsWith('android'))">true</PublishAot>
    <!-- Godot.NET.Sdk 会隐式注入带版本的 GodotSharp 包，避免与中央包管理冲突 -->
    <ManagePackageVersionsCentrally>false</ManagePackageVersionsCentrally>
    <!-- GodotSharp 未提供裁剪/AOT 标注，ILC 对其聚合出 IL2104/IL3053，仅降级为告警 -->
    <WarningsNotAsErrors>IL2104;IL3053</WarningsNotAsErrors>
  </PropertyGroup>

  <!-- Android NativeAOT（linux-bionic-*）实验性编译与 NDK 链接参数 -->
  <PropertyGroup Condition="$([System.String]::Copy('$(RuntimeIdentifier)').StartsWith('linux-bionic'))">
    <DisableUnsupportedError>true</DisableUnsupportedError>
    <PublishAotUsingRuntimePack>true</PublishAotUsingRuntimePack>
  </PropertyGroup>

  <ItemGroup Condition="$([System.String]::Copy('$(RuntimeIdentifier)').StartsWith('linux-bionic'))">
    <LinkerArg Include="-Wl,--undefined-version" />
  </ItemGroup>

  <ItemGroup>
    <ProjectReference Include="../Tetris.Core/Tetris.Core.csproj" />
  </ItemGroup>

  <!-- AOT 裁剪时保留 Godot 宿主与核心程序集元数据 -->
  <ItemGroup>
    <TrimmerRootAssembly Include="Tetris.Godot" />
    <TrimmerRootAssembly Include="Tetris.Core" />
    <TrimmerRootAssembly Include="GodotSharp" />
  </ItemGroup>

</Project>
```

> **提示（NuGetAudit / ILCompiler）**：若 `dotnet publish` / Godot 导出时遇到 `Microsoft.DotNet.ILCompiler` 的 `NU1903` 审计错误，切勿随意强行 pin 到无配套 NativeAOT runtime pack 的补丁版本；可先核查参考项目 `E:\learn\mahjong\src\Mahjong.Client\Mahjong.Client.csproj` 的 `NuGetAuditSuppress` 处置方式。

### 2.3 `linux-bionic` 运行时禁忌

Android `linux-bionic` 只包含 Bionic libc，不含 OpenSSL 与 Android JNI 加密桥；调用以下 .NET API 会在真机直接触发 `SIGABRT`：

| 禁用 API | 项目内替代方案 |
|---|---|
| `System.Security.Cryptography.RandomNumberGenerator` | 纯托管确定性 PRNG（对局）+ Windows BCrypt / 非 Windows `/dev/urandom` 或时间+进程熵（新局初始种子与 `RoomId`） |
| `SHA256`、`IncrementalHash` 等原生加密哈希 | 项目一期无需加密哈希；如需哈希改用纯托管实现 |
| `HttpClient`（HTTPS）、`ClientWebSocket`（WSS） | 一期纯局域网无 HTTPS；后续如需改用 Godot 原生网络 API |
| 反射式 `JsonSerializer`、`BinaryFormatter`、`[Rpc]` 反射分发 | 协议用手写二进制编解码；存档用 `System.Text.Json` Source Generation（`[JsonSerializable]`）或手写读写 |

### 2.4 `export_presets.cfg` 关键项

- **Windows Desktop 预设**：
  - `binary_format/architecture="x86_64"`、`binary_format/embed_pck=true`
  - `dotnet/include_scripts_content=false`
  - `exclude_filter` 排除编辑器调试插件（如 `addons/godot_ai/*`）
- **Android 预设**：
  - `gradle_build/use_gradle_build=true`
  - `dotnet/android_use_linux_bionic=true`
  - `architectures/arm64-v8a=true`（关闭其余架构）
  - `dotnet/include_scripts_content=false`、`dotnet/include_debug_symbols=false`（发包）
  - `screen/immersive_mode=true`
  - **必开权限**：`permissions/internet=true`、`permissions/access_network_state=true`、`permissions/access_wifi_state=true`、`permissions/change_wifi_multicast_state=true`
  - **签名安全**：Android Release 签名凭据严禁写入 `export_presets.cfg`、脚本源码或提交到 Git；keystore 与密码一律存放在仓外 `E:\learn\keys\`，导出时通过环境变量注入：
    - `GODOT_ANDROID_KEYSTORE_RELEASE_PATH`（指向 `E:\learn\keys\tetris-release.keystore`）
    - `GODOT_ANDROID_KEYSTORE_RELEASE_USER`（别名 `tetris`）
    - `GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD`（从仓外密码文件读取至当前进程环境变量，不回显）
  - **构建防坑（Godot 4.x）**：
    - `src/Tetris.Godot/android/build/gradle.properties` 须追加 `org.gradle.daemon=false`，避免 Gradle daemon 在命令行导出时挂起。
    - Godot 4.8.0 使用 `--headless --export-release "Android"` 可能触发 `Object was deleted while awaiting a callback.` 循环崩溃；执行命令行 Android 导出时**不要加 `--headless`**，直接调用 `Godot_v4.8-stable_mono_win64_console.exe --path ... --export-release "Android" ...`。
    - 导出日志出现 `[ DONE ] export` 且 APK 已落盘后，Godot 4.8.0 退出阶段可能打印 `ERROR: EditorSettings not instantiated yet when getting setting "export/android/shutdown_adb_on_exit"` 并挂起不退出（即使已设 `org.gradle.daemon=false`）；确认 `[ DONE ] export` 和 APK 文件写入完成后可安全结束该进程并校验 APK。
  - 导出前确保已安装 Android Build Template（位于 `src/Tetris.Godot/android/`，本地生成并加入 `.gitignore`），且在 PowerShell 当前会话把 `D:\Android\Sdk\ndk\27.2.12479018\toolchains\llvm\prebuilt\windows-x86_64\bin` 置顶到 `Path` 并设置 `JAVA_HOME=D:\Android\jdk17`。

### 2.5 GitHub Actions 自动发布（仅 Android）

- 工作流位于 `.github/workflows/release.yml`：
  - 推送语义化版本标签（`v*`，如 `v0.1.0` 或预发布 `v0.1.0-rc.1`）自动构建并发布 GitHub Release（仅打包签名版 Android `arm64-v8a` NativeAOT APK 与 `SHA256SUMS.txt`）。
  - 支持 `workflow_dispatch` 手动 dry-run（只构建与校验 APK，不创建 Release）。
  - 自动从 tag 解析 `version_name` 与 `version_code`（`MMmmppPP`，预发布 `00..98`、正式版 `99`），并注入 `src/Tetris.Godot/project.godot`（`config/version`，主界面右下角展示）与 `src/Tetris.Godot/export_presets.cfg`（`version/name`、`version/code`）。
- 需在 GitHub 仓库 `Settings → Secrets and variables → Actions` 配置以下 3 个 Repository Secrets：
  - `ANDROID_KEYSTORE_BASE64`：`tetris-release.keystore` 的 Base64 编码内容
  - `ANDROID_KEYSTORE_ALIAS`：签名别名
  - `ANDROID_KEYSTORE_PASSWORD`：签名密码

## 3. 验证分层（L1 / L2 / L3）

按改动面选择对应验证层；汇报时只列出**真正执行过**的命令与结果，未执行必须写「未跑」。

| 层 | 范围 | 命令 / 方法 | 触发时机 |
|---|---|---|---|
| L1 | 构建与核心单测 | `dotnet build Tetris.sln` 与 `dotnet test Tetris.sln` | 每次代码改动与提交前 |
| L2 | 文档格式与链接 | 检查无 UTF-8 BOM、仅 LF 换行、仓内相对链接可解析、`AGENTS.md` ≤6 KB | 改动 `AGENTS.md` 或 `docs/**` 时 |
| L3 | Android NativeAOT Release APK 导出冒烟 | `--export-release "Android"`；断言 APK `lib/arm64-v8a/` 含原生 `.so`、不含 `Tetris.*.dll`、不含 `addons/godot_ai/` 且含发布签名；真机 `adb logcat` 无 `libc.so abort`（Windows 以开发测试为主，导出为可选项） | 里程碑 M1（骨架冒烟）与 M6（发布验收） |

注：Godot 启动时若 `logcat` 出现 `ERROR: Can't open dynamic library: libmonosgen-2.0.so`，属于 Godot 先探测 Mono 再回退 NativeAOT 的预期无害日志，不判失败。

## 4. Godot MCP 与编辑器工作流

- 本项目的 Godot MCP 由 [`hi-godot/godot-ai`](https://github.com/hi-godot/godot-ai) 插件提供，本地安装路径固定为 `src/Tetris.Godot/addons/godot_ai/`。
- **本地必装**：开发机须在该路径安装并启用 `godot_ai` 插件；涉及创建/修改 `.tscn` 场景、节点属性、资源或运行时检查时，优先探活并调用 Godot MCP。
- **不提交 Git**：`.gitignore` 必须忽略 `src/Tetris.Godot/addons/godot_ai/` 与 `src/Tetris.Godot/addons/.godot_ai_update/`；插件更新和本地配置不得进入仓库历史。
- **导出与提交卫生**：`export_presets.cfg` 的 `Windows Desktop` 与 `Android` 预设均须设置 `exclude_filter="addons/godot_ai/*"`；提交与 AOT 导出前必须检查 `src/Tetris.Godot/project.godot`，确保不残留仅编辑器调试插件写入的自动加载项（如 `_mcp_game_helper`）或本地 `[editor_plugins]` 状态。
- 若 MCP 不可用，停下提示用户启动 Godot 编辑器并确认 `godot_ai` 插件已启用，不盲写复杂 `.tscn` 文本。

## 5. Git 与协作规范

- 一个任务一个本地 Conventional Commit：`feat` / `fix` / `docs` / `refactor` / `chore` / `test`。
- **不执行 `git push`**，由用户自行推送。
- 每个任务或里程碑完成后，汇报：改动清单、实际运行的验证命令与结果、遗留风险或待确认项，然后等待用户确认再推进下一步。
