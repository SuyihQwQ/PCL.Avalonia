# 移植完整性修复进度（持久记忆）

> 本文件是长任务的持久记忆，避免上下文压缩后丢失进度。每完成一项就更新。
> 基准：`reference/PCL-2.14.0.0/Plain Craft Launcher 2/`（原版 WPF）
> 目标：除跨平台与必要更改外，全部复活原版逻辑。

## 总目标

1. 重新梳理原版与移植版差异，找出「未移植 / 缺失 / 逻辑错误」的功能
2. 优先修复用户已知问题（见下）
3. 全量自测

## 用户已知问题清单

| # | 问题 | 状态 |
|---|---|---|
| 1 | 导出功能实质空壳，且没有针对移植版做更改 | **已修复**（见下） |
| 2 | 文件选择器起始路径总是不正确；导出/选择文件时没有文件类型与后缀匹配 | **已修复**（见下） |
| 3 | Mod 管理界面删除按钮失效 | **已修复**（见下） |

## 已完成

### Mod 管理删除按钮失效（2026-12-12）

根因：`MyIconButton.Click` 事件的参数类型是 `EventArgs`，且 `RaiseEvent Click(Me, EventArgs.Empty)`；
而 `PageInstanceMod.Delete_Click` 的签名声明成 `e As PointerReleasedEventArgs`（为了读 Shift 修饰键）。
`Option Strict Off` 下 VB 允许这种放宽的委托转换，但运行时把 `EventArgs.Empty` 塞进
`PointerReleasedEventArgs` 形参会抛 `InvalidCastException`，于是点击删除什么也不会发生。

修复：`MyIconButton.Click` 改为携带真实的 `PointerReleasedEventArgs` 并 `RaiseEvent Click(Me, e)`。
所有声明为 `EventArgs` 的既有处理函数仍然兼容（逆变），声明为 `PointerReleasedEventArgs` 的现在正确工作。
已用脚本扫描全仓库 `AddHandler *.Click, AddressOf X` 的处理函数签名，无其它不匹配。

### 整合包导出为空（2026-12-12）

两处路径分隔符问题叠加，导致 Linux 上**一个文件都导不出去**：

1. `RelativePath = Entry.FullName.AfterFirst(PathIndie)`
   `FileInfo.FullName` 在 Linux 用 `/`，而 `PathIndie` 是 PCL 风格的 `\`（`...\versions\Name\`），
   `AfterFirst` 匹配不上会**原样返回绝对路径**，于是规则 `mods\*` 一条都命中不了 → `ShouldKeep` 恒为 False。
2. 即使截出相对路径，`StandardizeLines` 已把规则统一成反斜杠形式（`mods\*`），
   相对路径用 `/` 仍然匹配不上。

修复：抽出 `GetExportRelativePath` / `IsPathExported` 两个 `Friend Shared` 函数，
先把两侧都 `PathUtils.ForApi` 归一化再截前缀，最后把相对路径换回反斜杠与规则对齐。

另外修了 mrpack 里的 `path` 字段（`GetModpackRelativePath`）：原来同样因为分隔符不一致，
`AfterFirst` 失败后会把**本机绝对路径**写进整合包，现在统一成 `/` 分隔的相对路径，
匹配不上时退化成文件名。Java 打包目标也加了「必须在版本目录内」的守卫，
避免 `Path.Combine` 直接采用绝对路径把系统 Java 复制到整合包外。

测试：`ExportPathTests`（4 个）+ `ExportRuleMatchTests`（5 个）。

### 文件选择器起始路径 / 类型过滤（2026-12-12）

1. **原生选择器完全不做类型过滤**：`Dialogs.SelectFile` 调用 kdialog / zenity 时把 `filter` 传成 `null`，
   只有门户那条路径有过滤器。新增 `ToExtensionList` 把 `OneOf` 过滤器转成扩展名列表并传给两处原生选择器。
2. **起始目录是文件路径**：`PageInstanceExport` 把 `CacheExportConfig`（上次保存的**文件**路径）
   当目录传进来，门户拿到无效 `current_folder` 就开到奇怪的位置。
   新增 `NormalizeStartDirectory`：文件路径换成父目录、目录不存在则退回 `null`。
3. **没有记住上次目录**：WPF 对话框自带该行为，移植版改用门户后丢失。
   新增 `ModDialogCache`（设置项 `CacheDialogDirectories`），按弹窗标题记住上次使用的目录，
   通过 `Dialogs.GetRememberedDirectory` / `SetRememberedDirectory` 两个钩子接入。
4. 保存弹窗缺扩展名时自动补全（上游 #8214 的行为）移植版本来就有，保留。

### 启动器窗口尺寸不记忆（2026-12-13）

上游 `FormMain` 在 Loaded 里读 `WindowWidth/WindowHeight` 恢复窗口尺寸，`SizeChanged` 里写回；
移植版完全没做，每次启动都是默认大小。
已补 `RestoreWindowSize()` + `FormMain_SizeChanged`（`IsSizeSaveable` 守卫，最大化/最小化时不覆盖）。

### 「功能隐藏 → 版本修改」不生效（2026-12-13）

`UiHiddenFunctionInstanceModify` 设置项和对应复选框都在，但**没有任何代码读取它**，
勾选后什么也不会发生（上游会隐藏版本设置左侧的「修改」入口）。
已补 `PageInstanceLeft.RefreshHidden()`，并从 `PageSetupUI.HiddenRefresh()` 调用。

### Mod 搜索框 Ctrl+A（2026-12-13）

上游：搜索框为空时按 Ctrl+A 会把焦点移出搜索框，从而全选 Mod 列表。
已补 `SearchBox_PreviewKeyDown`。

### 整合包里的启动器重复且名字错误（2026-12-13）

导出页同时做了两件事：
1. `ModLauncherBundle.Download` 下载目标平台的启动器放进包根目录；
2. 上游遗留的 `If BuildType = Release Then Copy(PathExe, "Plain Craft Launcher.exe")`。

结果正式版导出时包里出现两份启动器，而且 Linux 上会把正在运行的 AppImage 复制成 `Plain Craft Launcher.exe`。

修复：
- 目标是当前平台且当前是正式版时，直接用正在运行的启动器（离线也能导出），
  按平台命名为 `PCL.Avalonia.AppImage` / `PCL.Avalonia.exe` / `PCL.Avalonia.app.zip`；
- 否则才走 `ModLauncherBundle.Download`；
- 删掉上游遗留的 `Plain Craft Launcher.exe` 复制。

### 新增页面构造冒烟测试（2026-12-13）

`PageConstructionTests`：35 个页面类逐个构造。XAML 少控件、资源键拼错、类型强转不匹配
都会在构造时抛异常，这是「界面看着完整、点进去就崩」最常见的来源。

## 本轮审计方法与结论（2026-12-13）

用脚本做了四类**结构性**比对，结论是「结构高度忠实，问题都在行为细节」：

| 比对项 | 结果 |
|---|---|
| 原版 `.vb` 文件是否有对应实现 | 13 个「缺失」，逐个核对后全部是 WPF 专有（`Application`/`AssemblyInfo`/`Resources.Designer`/`Settings.Designer`/`MyWpfExtension`/`GlobalSuppressions`）、Windows 专用（`ClipboardInterceptor` 修 OpenClipboard 异常）、已重写（`MyResizer`→`BeginResizeDrag`）、已合并（`MySliderDot`、`PageDownloadCompDetail`→`PageDownloadResourceDetail`）、上游本身就是空实现（`ModDevelop.Start`、`InputPotatoCode`、`GeneratePotatoCode`）或只被注释掉的死代码（`HideAllHint`） |
| 模块成员缺失 | `ModLaunch` / `ModWatcher` / `ModMinecraft` / `ModNet` / `ModCrash` / `ModModpack` / `ModMusic` / `ModEvent` 全部 0 缺失；`ModMain`/`ModBase` 的「缺失」是函数搬家（`ArgumentReplace`→ModLaunch、`HelpLoad`→ModHelp、`Search*`→ModSearch、`TimerMain`→AniTimer） |
| `PageType` / `PageSubType` 枚举 | 与上游完全一致（10 / 21） |
| 设置项 | 上游 192 项，移植 232 项；仅 `UiHiddenOtherVote` 未移植（投票页在上游就无服务端，UI 已整体移除）；默认值仅 `ToolUpdateRelease` 不同（移植版改用自有更新源） |
| 交互控件是否有代码引用 | 排除 `SettingService` 声明式绑定后，仅 9 个「恢复」按钮无引用，但它们在 `PageDownloadModify` 里通过继承 `Handles`，已确认接通 |

真正的问题集中在三类，都已修：
1. **路径分隔符**（导出为空、mrpack 写绝对路径、Java 打包越界）
2. **事件参数类型不匹配**（删除按钮点了没反应）
3. **逻辑漏接**（窗口尺寸不记忆、功能隐藏不生效、下载域名没归类、设置项未声明）

### 设置页「调试」整张卡片缺失（2026-12-13，第二轮）

`SystemDebugMode` / `SystemDebugAnim` / `SystemDebugDelay` / `SystemDebugSkipCopy`
四个设置项都声明了、也有代码读取（`ModeDebug`、`AniSpeed` 等），
但 `PageSetupSystem.axaml` 里**整张调试卡片都不存在**，用户根本无法开启调试模式、
调不了动画速度、用不了「添加延迟」和「禁止跨文件夹复制」这两个测试开关。

已按上游布局补回：动画速度滑块 + 三个复选框，并补 `CheckDebugMode_Change` 的提示
（上游：改动后提示「部分调试信息将在刷新或启动器重启后切换显示！」）。
新增 8 个翻译键（中英各一套），已跑 `gen_fields.py` 更新生成代码。

### 排查过但确认无需修改的项（第二轮）

- 「声明了但从未被读取」的 40 个设置项逐个人工核对：
  `Cache*` 为只写缓存或走动态键名（`"Cache" & Token & "Client"`）；
  `Hint*` 由 `MyHint.RelativeSetup` 声明式读取；
  `ToolDownloadCert` 在 `Settings.vb` 的 `OnChanged` 里读取（`ModNet.ShouldValidateSslCertificateOnLogin`）；
  `UiLauncherHue/Sat/Light/Delta` 对应上游的自定义主题滑块，上游本来就是 `Collapsed` 且依赖主题解锁，
  移植版没有主题解锁，UI 已整体移除；
  `SystemSystemActivity` / `SystemSystemUpdate` / `CacheDownloadFolder` / `CacheJavaListVersion` /
  `LaunchArgumentIndie` 上游同样只声明不读取（死设置或仅用于旧版迁移）。
- `OnChanged` 钩子：上游 35 个、移植 44 个；缺的 4 个中 `LaunchRamType`/`VersionRamType`
  由单选框的 `Changed` 事件覆盖，`UiHiddenOtherVote` 无投票页，
  `LaunchSkinID` 由皮肤页自身的刷新逻辑覆盖。

### 运行时冒烟（第二轮，已自动化）

新增 `PageNavigationSmokeTests`：
1. 在真实 `FormMain` 窗口里依次切换 7 个顶层页面（启动/下载/设置/更多/版本选择/任务管理/启动）；
2. 依次切换 12 个子页面（下载 6 个 + 设置 3 个 + 更多 3 个）。

每次切换都跑 `RunJobs` + 推进一次动画时钟，让页面 Init/Unloaded、切换动画收尾回调都执行完，
收集所有异常。全部通过 —— 说明页面生命周期、控件查找、资源键、类型强转在运行时都没问题。

### Release 构建自测（第二轮）

`dotnet publish -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true` 成功；
把产物拷到临时目录直接运行，日志中 **没有任何 E/W 级记录**，Java 探测、桌面图标、字体、加载器全部正常。

## 待办（后续轮次）

- **手动冒烟仍未做**（需要真实桌面交互，代理无法完成）。建议路径：
  启动 → 版本设置（重命名/图标/删除版本/修改入口）→ Mod 管理（启用/禁用/删除/Shift 删除/详情/Ctrl+A）
  → 资源下载（保存/安装/翻页）→ **导出整合包**（包内应有 mods/config 等文件，且只有一份启动器）
  → 设置各页（系统页现在有「调试」卡片）
- 结构性比对（文件/成员/枚举/设置项/XAML 控件名）已穷尽，剩余问题只能靠实际交互或用户反馈暴露

## 进行中

（无）

### 网络代理分类漏掉下载域名（2026-12-13）

`ClassifyRequestCategory` 只识别登录域名，其余全部落到 `Other`，
于是「设置 → 网络代理 → 下载」开关对资源搜索/版本文件请求完全不生效。
已补：curseforge / forgecdn / modrinth / mcimirror / bmclapi / mojang / minecraft.net /
minecraftforge / neoforged / fabricmc / liteloader 都归到 `Download`。
同时把登录判断里的 `mojang.com` 收窄成 `authserver` / `sessionserver` / `api` 三个具体域名，
避免 `launchermeta.mojang.com` 被误判成登录请求。

## 测试基础设施注意事项

- **根因之一已定位并修复**：`ModMemory.StartHiddenTrim` 会创建一个 5 分钟的 `DispatcherTimer`，
  在测试里最小化窗口就会留下一个永不停止的常驻定时器，拖住 headless 收尾导致用例挂死。
  已在 `PCL_DISABLE_ANIM_ENGINE=1`（测试环境）下直接不创建该定时器。
- headless 清理阶段偶发 `Test Case Cleanup Failure: The calling thread cannot access this object`，
  与具体改动无关（AGENTS.md 已记录该历史问题）。判断某次失败是否真实：单独重跑该用例即可。
- `PageConstructionTests` 刻意把 35 个页面放在**同一个**用例里构造：
  拆成 35 个用例会让 Avalonia 多做 35 次清理，显著放大上述竞争。

## 保留的差异（判定为必要）

见 `.agents/audit-upstream-2.14.md` 的「保留的差异」与「确认为平台必需」两节。

## 自测清单

- [ ] `dotnet build PCL.sln`
- [ ] `dotnet test PCL.Tests/PCL.Tests.csproj`
- [ ] 手动冒烟：启动 → 版本设置 → Mod 管理（启用/禁用/删除/详情）→ 资源下载 → 导出整合包 → 设置各页
