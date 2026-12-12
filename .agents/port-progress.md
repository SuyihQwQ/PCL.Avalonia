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
| 1 | 导出功能实质空壳，且没有针对移植版做更改 | 待处理 |
| 2 | 文件选择器起始路径总是不正确；导出/选择文件时没有文件类型与后缀匹配 | 待处理 |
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
