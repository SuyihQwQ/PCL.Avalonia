# PCL.Avalonia — 编码代理指南

本文件由 DSH 等编码代理自动加载。人类文档见 [README.md](README.md)（英文）与 [README.zh-CN.md](README.zh-CN.md)。

## 项目速览

- PCL 2.14（VB.NET / WPF / .NET Framework 4.8）的跨平台移植：**Avalonia 12.1.4 + .NET 10**，主程序保持 **VB.NET**（`Option Strict Off`）。C# 仅用于 `PCL.Compat/`、`MeloongCore.Avalonia/`(submodule)、`PCLCS/`、`PCL.Tests/`、`tools/XamlGen/`。
- 稳定版：**14.3.1**（标签 `v14.3.1-Stable`，`main` 分支，定义 `STABLE`）；快照版：**14.3.2**（`dev` 分支，`PCL.vbproj` 不定义 `STABLE`）。
- 本仓库是**第三方非官方移植**，不是 Mojang / Microsoft 官方产品。

## 平台支持

- **正式支持**：Windows、Linux（Wayland / X11）。**实验性支持**：macOS（可构建运行）、BSD（仅源码级，无官方 .NET/Avalonia 运行时包）。
- 平台识别与能力开关集中在 `PCL/Modules/Base/ModPlatform.vb`：`IsWindows` / `IsLinux` / `IsMacOS` / `IsBSD`、`PlatformName`、`MinecraftOsName`（BSD 复用 `linux`）、`UserConfigHome`，以及 `SupportsRamOptimize` / `SupportsJavaLaunchWrapper` / `SupportsGpuPreference` / `CanCustomizeTheme`。新增平台相关功能时优先用这些属性，不要在页面里散写 `OperatingSystem.IsXxx`。
- 路径布局：数据目录有**系统 / 便携 / 自定义**三种模式，由共享的 `PathConfig.ini`（`ModDataPath.SharedRoot` 下，键为可执行文件完整路径）决定，见 `PCL/Modules/Base/ModDataPath.vb`。
  - 系统模式 `~/PCL.Avalonia/`、便携模式为程序旁（macOS 为 `.app` 父目录）、自定义模式为指定目录；目标不可写时回退系统模式。
  - 首次运行无记录时：程序旁已有 `PCL.Avalonia/` → 便携模式；否则 `Program.AskStartupChoice` 弹窗询问（Windows MessageBox / zenity / kdialog / osascript）。
  - **账号等 `Sources.Registry` 设置写在共享配置目录的 `Registry.ini`**（`PathConfigFolder` = `ModDataPath.SharedRoot`），所有实例共用登录状态；`Setup.ini` 与界面偏好跟随各数据目录。
  - 已移除 `--working-dir` 参数与全部旧版布局迁移逻辑（不再兼容 exe 旁的旧数据目录搬迁）；`ModBase.WorkingDirectoryOverride` 仅供测试使用。
  - 测试通过 `PCL.Tests/TestBootstrap.cs` 的 `[ModuleInitializer]` 把工作目录指向临时目录，**不要在测试里读写真实 `~/PCL.Avalonia` 或 `~/.minecraft`**。
- BSD：`Program.BuildAvaloniaApp` 显式使用 Avalonia X11 后端；Azul Zulu 自动下载禁用；Java 搜索 `/usr/local/openjdk*`、`/usr/local/*jdk*`、`/usr/pkg/java` 等；系统信息走 `sysctl`（CPU/内存/运行时间/桌面环境）。macOS：Avalonia 原生后端、`osascript` 错误提示、Java 搜索 `/Library/Java/...` 与 Homebrew/MacPorts、`sysctl`/`system_profiler` 系统信息。
- 游戏窗口检测（`ModWatcher`）：Windows 用 user32；macOS 用 `PCL.Compat/MacWindowHelper.cs`（CoreGraphics `CGWindowListCopyWindowInfo`，只读所属进程与窗口层级，不需要屏幕录制权限）；其他平台用 X11（含 XWayland）。都不可用时退回日志进度与运行时长，发布时间未知的远古版本在 30 秒后兜底。
- 测试总数 **353**（含 `DataModeTests`：三种数据目录模式的 PathConfig.ini 往返、共享配置目录、路径解析）。

## 功能区速览（2026-11 新增）

- **字体**：`PCL/Assets/Fonts/` 内嵌 `PCLEnglish.ttf`、`MiSans-Regular.ttf`、`Twemoji.Mozilla.ttf`（许可说明见同目录 `FontLicenses.txt`）；`PCL/FontConfig.vb` 统一管理内嵌字体链、emoji 回退（Twemoji）与“完全使用系统字体”（设置项 `UiSystemFont`，运行时通过改写 `PCLFont` 动态资源生效，emoji 回退在重启后完全生效）。改字体时同时改 `FontConfig.EmbeddedFamily` 与 `App.axaml` 的 `PCLFont`。
- **启动脚本导出**：版本设置 → 概览 → 高级选项的“导出启动脚本”按平台生成：Windows 为 `.bat`（与原版一致），Linux/macOS 为可执行 Bash `.sh`（`ModLaunch.BuildLaunchShellScript`/`LatestLaunchScriptPath`，UTF-8 + 执行权限）。导出内容包含 PATH、appdata、全局/实例环境变量、Linux 独显环境变量、包装命令（mangohud 等）与启动前自定义命令。崩溃报告附带最近一次启动脚本，Windows 名为 `启动脚本.bat`、Unix 为 `启动脚本.sh`。
- **网络代理**：`PCL/Modules/Base/ModProxy.vb`（类型 `NetProxyType`：0 系统代理/1 无/2 SOCKS5/3 HTTP；地址端口用户名密码；系统代理在 Linux 依次读环境变量、KDE `kioslaverc`、GNOME `gsettings`，macOS 读 `scutil --proxy`，Windows 读系统代理）+ `PCL/Modules/Base/ModNet.vb`（`NetRequestCategory` + `CreateHttpHandler`/`GetSharedHttpClient`，SOCKS5 用 `PCL.Compat/Socks5Proxy.cs` 的 ConnectCallback）。五个分类开关（下载/主页/更新/登录/其他，默认全开）；**默认类型为“不使用代理”**；代理仅作用于启动器自身，游戏需自行设置 JVM 参数。设置页在“设置 → 其他 → 网络代理”，自定义类型才显示地址/认证。
- **Windows 主题限制**：按《PCL 存储库合理使用指南》，Windows 版固定龙猫蓝、不允许修改主题配色（`ModSecret.ThemeRefresh` 强制 0；`PageSetupUI` 在 Windows 下禁用主题单选框并显示提示）。不要移除该限制。
- **百宝箱系统信息卡片**：`PCL/Modules/Base/ModSystemInfo.vb` + `PageOtherTest.axaml`，位于“实用工具”之前、始终展开，fastfetch 风格；OS logo 为 simple-icons（CC0）Path Data，Linux 发行版按 `/etc/os-release` 匹配、未知回退 Tux。跨平台信息读取全部有“未知”兜底与超时，不要在 UI 线程读磁盘。
- **帮助页**：`PageOtherHelp`/`PageOtherHelpDetail` 实现 `IRefreshable`（刷新重解压/重载），非简体中文界面显示“帮助库目前只支持简体中文”提示。帮助内容 `Help.zip` 与原版 2.14 逐字节一致，不需要“迁移内容”。
- **翻译**：`PCL/Assets/Language/zh-CN.json` / `en-US.json` 两侧 key 必须一致、en-US 不得含 CJK；新增界面文案必须同步加两个 JSON（`LocalizationCoverageTests` 会检查 XAML/VB 里引用的 `Lang*` 是否都存在）。大量硬编码中文尚未迁移，清单在迁移报告的 `/tmp/translation-hardcoded.md`（临时文件，可重新生成）。

## 常用命令

```bash
dotnet build PCL.sln                              # 全量构建
dotnet run --project PCL/PCL.vbproj               # 运行启动器
dotnet test PCL.Tests/PCL.Tests.csproj            # xunit.v3 + Avalonia.Headless，无需显示服务器
python3 tools/XamlGen/gen_fields.py [--check]     # 改 XAML x:Name 后重新生成 PCL/Generated/*.g.vb
```

发布/打包命令见 README 的 *Publish self-contained single-file builds* 一节；产物落在 `dist/`（已 gitignore）。

## 硬约束

- **未经用户明确要求不要 `git push`**；用户说“提交”时只做本地 commit。
- **提交信息一律使用英文**（可带 `fix:`、`docs:`、`release:` 等前缀）。
- 不要提交 `bin/obj`、`dist/`、`reference/`、任何密钥或 token；日志/错误输出分享前脱敏。
- `reference/` 是原版 PCL 源码，只读，用于对照移植，不要修改。
- `PCL/Generated/*.g.vb` 由脚本生成，不要手改。
- 不要做实时桌面截图/录屏，不要向用户桌面注入模拟输入（除非用户明确授权）。
- 许可证是分范围的：`PCL/`、`PCLCS/` 归 `LICENCE`（PCL 有限分发许可）；`PCL.Compat/`、`MeloongCore.Avalonia/`(submodule)、`PCL.Tests/`、`tools/XamlGen/` 归 Apache-2.0（文件头 SPDX），范围见 `NOTICE`。不要给 PCL 派生文件换许可证，也不要删掉原版署名与“非官方”声明。

## 凭据与版本策略

- `main`：Microsoft OAuth Client ID 直接写在 `PCL/Modules/ModSecret.vb`；CurseForge API Key 只能构建期通过 `PCL_CURSEFORGE_API_KEY` 注入（只写 `obj/` 下的生成文件），**绝不进入受版本控制的文件**。
- **打包稳定版时必须同时注入 `PCL_NOTICE_URL` 与 `PCL_CURSEFORGE_API_KEY`**（公告源与 CF Key），否则公告显示"未配置"、CurseForge 请求退回 MCIM 镜像；打完用 `PCL/obj/Release/net10.0/<rid>/PCL.BuildSecrets.g.vb` 确认两个常量都非空。无 Key 时 CurseForge 走 MCIM 镜像（`mod.mcimirror.top`）。
- `dev`：Client ID 和 CF Key 读环境变量 `PCL_MS_CLIENT_ID` / `PCL_CURSEFORGE_API_KEY`（构建期注入优先）。
- 购买正版提示完全沿用原版 `ModLaunch` 逻辑、不区分构建类型：非 MS 登录且未 `HintBuy` 时，中文系统在 `SystemLaunchCount` 为 3/8/15/30/… 弹提示；非中文系统的离线（Legacy）登录会弹“购买正版/试玩(`--demo`)/返回”对话框；登录过一次正版账号后写 `HintBuy=True`。这只是提示，**不会阻止启动**。
- 稳定版与快照版都**不强制**登录微软正版账号，`RequirePremiumLogin` 已移除；改动启动/登录流程时不要重新引入强制校验。

## 技术坑

- `Imports System.Runtime.InteropServices` 会撞 VB 的 `Java` / `Version` 类型名（BC30182），请用全限定名。
- 资源 URI 形如 `avares://PCL.Avalonia/...`，依赖程序集名 `PCL.Avalonia`；改名需全量替换。
- 非单文件构建用 `UseAppHost=false`；Linux 发布后 apphost 由 `RenameLinuxExecutable` 改名为 `pcl-avalonia`。数据目录默认在 `~/PCL.Avalonia/`（见「平台支持」的路径布局），不再跟随可执行文件。
- `MyCard`/`MyComboBox`/`MyTextBox`/`MySlider`/`MyScrollViewer`/`MyLoading` 承担悬停、阴影、下拉、焦点联动，改动后跑对应 headless 测试；指针捕获会让 `MouseLeave` 误触发，卡片内有 `SetHoverLock` 与延迟补偿。
- 固定用 `dotnet`（.NET 10）。测试总数 **353**，headless 并行清理偶发失败，重跑一般即过。
- 周期任务（下载按钮进度环、愚人节躲避按钮）挂在 `ModAnimation.AniTimer` 里，**不要挂在 `AniEngineTick`**：后者只有 DispatcherTimer 会调用，测试与手动 `AniTimer()` 都不会触发。
- 调试愚人节彩蛋：设置环境变量 `PCL_FORCE_APRIL=1` 可在任意日期触发（`ModMain.IsAprilEnabled`）。
- `PCL/Pages/PageSetup/Settings.vb` 的 `New List(Of Setting) From {...}` 集合初始化器内**不能出现独占一行的注释**（VB 会 BC30201 并级联一堆 BC30035），注释请挂在条目行尾。
- 内嵌字体使程序集变大，`dotnet publish` 单文件压缩会明显变慢（首次几分钟），属正常。
- 改 `.axaml` 的 `x:Name` 后必须 `python3 tools/XamlGen/gen_fields.py`，否则运行期 `FindControl` 抛“找不到控件”。
- 新建 `JsonConfigProvider` 一律用 `JsonConfigProvider.GetShared(path)`：同路径共享缓存，否则同一版本的多个 `McInstance` 会各持过期副本，导致页面里刚设置的“使用指定的 Java”等单实例配置在启动时读不到。
- 网络请求新增入口时，记得用 `ModNet.CreateHttpHandler(Category)` / `NetRequestByClient(..., Category:=...)` 传入合适分类，否则代理开关对它不生效。启动器自身请求失败的提示应引导用户到“设置 → 其他 → 网络代理”；会打开浏览器（反馈、网页登录）的提示才保留 VPN 说法。

## 历史交接

本项目从 qodercli 的两个连续会话迁移而来（2026-11-23 迁移到 DSH）：

- **起点会话** `267922d7-…`（2026-10-25 → 11-04）：可行性验证、里程碑 1 方案、批量移植、Linux 适配、GPG 签名与打包。
  - `.agents/handoff/qodercli-267922d7.md` — 时间线、架构决策、结束状态、踩坑
  - `.agents/handoff/qodercli-267922d7-compaction-summary.md` — 逐文件细节
  - `.agents/handoff/pcl-avalonia-milestone1-plan.md` — 移植方案原文（架构蓝图）
- **接续会话** `43f9dc11-…`（2026-11-04 → 11-07）：Snapshot 14.1.0、界面细节、Zulu、语言跟随、Stable 14.1.2、分支/凭据/许可证、AppID 申诉。
  - `.agents/handoff/qodercli-43f9dc11.md` — 时间线、决策、待办、迁移过程
  - `.agents/handoff/qodercli-43f9dc11-compaction-summary.md` — 逐文件细节

更高的细节在各自 `-compaction-summary.md`；这些是本地迁移存档，尚未提交，不需要时可直接删除。
