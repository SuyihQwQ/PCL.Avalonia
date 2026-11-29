# MeloongCore.Avalonia 与原版 MeloongCore 的差异梳理

- 上游：`https://github.com/Meloong-Git/MeloongCore`，分支 `pcl-dev`（commit `1734236`）
- 本 fork：`https://github.com/SuyihQwQ/MeloongCore.Avalonia`，分支 `avalonia`
- 比对基准：`origin/pcl-dev..HEAD`，共 32 个文件、+385/−79 行

## 一、构建与许可（必要，无逻辑影响）

| 改动 | 说明 |
|---|---|
| `MeloongCore.csproj` → `MeloongCore.Shared.csproj` | 去掉 WPF 项目，只保留 `Shared/`；`Wpf/` 目录保留但不参与构建 |
| 目标框架 netstandard2.0 → **net10.0** | 与 PCL.Avalonia 一致，可用新 API（如 `HttpClient.Options`） |
| 每个源文件加 `// SPDX-License-Identifier: Apache-2.0` | 许可合规（`NOTICE`、`Shared/LICENSE.txt`） |
| 新增 `README.md`、`NOTICE`、`UPSTREAM.md` | fork 说明与上游同步记录 |

## 二、跨平台适配（必要，PCL 依赖这些行为）

| 文件 | 改动 | 原因 |
|---|---|---|
| `PathUtils.AddSlashSuffix` / `RemoveSlashSuffix` | 同时识别 `/` 与 `\` | PCL 的路径字符串按 Windows 习惯用 `\`，非 Windows 上也要能识别 |
| `PathUtils.ForCompare` | 非 Windows 先把 `\` 换成 `/` 再 `GetFullPath` | 否则 `\` 会被当成普通字符 |
| `PathUtils.ForApi` | 非 Windows 直接返回（只把 `\` 换成 `/`） | 非 Windows 没有 `\\?\` 与 Win32 路径规则 |
| `PathUtils.IsParentOf` | 用 `Path.DirectorySeparatorChar` 拼接 | 硬编码 `\` 在非 Windows 上失效 |
| `PathUtils.ToShortPath` | 缓冲区从 `stackalloc` 改为字段 + `fixed` | 避免 Span 生命周期问题 |
| `RegistryUtils` | 非 Windows 全部返回 `(null, false)` / 直接返回，并记日志 | PCL 在非 Windows 用 `Registry.ini` 替代 |
| `FileUtils.OpenZip`（嵌入资源） | 依次尝试原路径、`/`、`\` 三种写法 | 资源名分隔符在不同平台不一致 |
| `FileUtils` 回收站删除 | 非 Windows 抛 `PlatformNotSupportedException` | 无对应 API |
| `WebExtensions` | `request.Properties` → `(IDictionary<string,object?>)request.Options` | .NET 5+ 移除了 `Properties` |
| `EnumerableExtensions` | `DistinctBy`/`Remove` 加 `where TKey : notnull` | 可空引用类型约束 |

## 三、对 PCL.Avalonia 的行为修正（有意为之）

| 文件 | 改动 | 原因 |
|---|---|---|
| `Config.cs` | 新增 `JsonConfigProvider.GetShared(path)`，`ConfigProviders.Default` 改用它 | 同一路径共享缓存；否则同一版本的多个 `McInstance` 各持过期副本，页面里刚设置的“使用指定的 Java”在启动时读不到（AGENTS 已列为约定） |
| `FileUtils.IsAvailable` | 文件不存在时返回 `true`（上游返回 `false`） | 唯一调用方是“Natives 文件正在被占用”判断，缺失文件不应报“被占用” |
| `StringUtils` 时长格式化 | `span.Hours` → `(int)span.TotalHours` | 分支条件是 `TotalHours >= 1`，用 `span.Hours` 会把 36 小时显示成 12 小时 |
| `ValueRange.GetHashCode` | `EqualityComparer<T?>` → 显式 null 检查 | 可空值类型比较器在 `Lower`/`Upper` 为 null 时抛异常 |
| `WebUtils.HttpRequestCodeException.StatusCode` | 加 `new` 隐藏基类同名属性 | 消除隐藏警告，行为不变 |
| `ConfigUtils` 密钥文件读取 | 捕获后统一抛 `InvalidDataException`，不保留原始异常 | 避免异常信息里带出凭据内容 |

## 四、本次修掉的回归

| 项 | 说明 |
|---|---|
| `CryptographyUtils.EcdsaVerify` | fork 的基线提交把上游 `a7f1fc1`（“修复 ECDSA 验签时写死缓冲区长度的问题，改用实际数组长度，避免异常输入导致越界读取”）**改回了硬编码 72/64**。已恢复上游实现。该函数目前在 PCL.Avalonia 中没有调用方，属于潜在问题，但会随上游同步继续存在，已修正 |

## 五、检查结论

- 除 `EcdsaVerify` 外，fork 与上游的差异**全部**属于「构建/许可」或「跨平台必要适配」，或上面列出的少数行为修正，**没有发现遗漏的上游提交**（`HEAD..origin/pcl-dev` 为空）。
- 上游 `Wpf/` 目录不在 fork 的构建范围内，PCL.Avalonia 也没有使用其中的任何类型（`MeloongCore.Wpf.Main.Init()` 未被调用）。
- 后续同步建议按 `UPSTREAM.md` 的清单执行：`git fetch upstream` → 比对 `upstream/master..avalonia` → 合并后 `dotnet build` → 回到 PCL 更新子模块并跑全量测试。
