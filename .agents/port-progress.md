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

## 进行中

- 全量差异审计（分模块并行）

## 审计发现（待修）

（随审计补充）

## 保留的差异（判定为必要）

见 `.agents/audit-upstream-2.14.md` 的「保留的差异」与「确认为平台必需」两节。

## 自测清单

- [ ] `dotnet build PCL.sln`
- [ ] `dotnet test PCL.Tests/PCL.Tests.csproj`
- [ ] 手动冒烟：启动 → 版本设置 → Mod 管理（启用/禁用/删除/详情）→ 资源下载 → 导出整合包 → 设置各页
