# 与原版 PCL 2.14.0.0 的逻辑差异审计

审计基准：`reference/PCL-2.14.0.0/Plain Craft Launcher 2/`
审计范围：`PCL/` 全部 VB 代码（192 文件 / 5.2 万行）按模块分片对照
排除项：Avalonia 控件重写、Linux/macOS/BSD 适配、家目录路径布局、代理/字体/许可证/系统信息卡片、日志措辞与命名

结论：**移植整体忠实**（下载源顺序、重试/超时/并发、加载器状态机、版本分类与隔离、崩溃判定关键词、整合包安装流程、设置项默认值均与原版逐行一致）。真正的行为偏差集中在「原版由设置项或主时钟驱动的行为被硬编码/漏接」和「少数条件判断被改写」。

---

## 一、已修复（本次）

### 1. Natives 解压目标路径（Windows 致命）
- 原版：`ModLaunch.vb:1664` `Target = GetNativesFolder()`（保证结尾分隔符）
- 移植版（修复前）：`Target = PathUtils.ForApi(GetNativesFolder())` —— `ForApi` 在 Windows 上会**去掉结尾分隔符**并加 `\\?\` 前缀，导致 `Target & FileName` 把本地库写到 `1.20-nativeslwjgl.dll`（文件夹外）；同时 `ExistFiles` 带前缀而 `EnumerateFiles` 返回不带前缀，清理步骤会把刚解压的文件全删。
- 修复：`PathUtils.AddSlashSuffix(PathUtils.RemoveExtendedPrefix(PathUtils.ForApi(GetNativesFolder())))`，同时满足「保留结尾分隔符」与「与枚举结果格式一致」。
- 影响（修复前）：Windows 上 LWJGL 本地库加载失败，游戏启动即崩；Linux/macOS 因 `ForApi` 只替换分隔符而不暴露该问题。

### 2. `os.version` 规则字符串格式
- 原版：`My.Computer.Info.OSVersion` → `10.0.19045.0`
- 移植版（修复前）：`Environment.OSVersion.VersionString` → `Microsoft Windows NT 10.0.19045.0`，`^10\.` 之类规则恒不匹配
- 修复：`Environment.OSVersion.Version.ToString()`
- 影响（修复前）：Windows 上所有带 `os.version` 的库规则失效，如 1.16.5 的 `-Dos.name`/`-Dos.version` 参数不再追加。

---

## 二、高优先级待修

| # | 问题 | 位置 | 影响 |
|---|---|---|---|
| 3 | 「已存在文件查找」丢掉了用户全部 MC 文件夹，只剩 `%APPDATA%\.minecraft` | `ModNet.vb:1688`（原版 `:1451` 有 `Folders.AddRange(McFolderList…)`） | 安装版本/整合包时无法复用用户已有文件，重复下载；Linux/macOS 上 `Paths.AppData` 是 `~/.config`，该逻辑**完全失效** |
| 4 | `ModeDebug` 硬编码 `False`，设置项与 UI 仍在 | `ModBase.vb:252` | 调试模式勾选无效：Trace 日志不落盘、主页日志面板永不显示、错误提示降级为 Toast |
| 5 | `AniSpeed` 硬编码 `1.0`，`SystemDebugAnim` 滑块仍在 | `ModAnimation.vb:14` | 动画速度设置完全无效（含「拉到 30 关闭动画」） |
| 6 | `LoaderTaskbarProgressRefresh` 无调用者 | `ModLoader.vb:676`（原版由 `TimerMain` 每 50ms 调用） | 右下角下载按钮的环形进度永远不显示；已完成任务不再周期移除 |
| 7 | 资源详情页不再传递目标版本/加载器/已展开卡片 | `MyResourceItem.axaml.vb:108-131` | 从下载页点开资源时详情页缺少「所选版本」卡片与自动跳转，已展开卡片状态丢失 |
| 8 | `PageChangeActual` 新增 `If IsChangingPage Then Return` | `FormMain.axaml.vb:241` | 切换动画 ~140ms 内的跳转被静默丢弃：「版本设置 → Mod 管理 → 选择版本」按钮失效；快速连点导航丢跳转 |
| 9 | 程序化切换子页面时左侧导航选中项不同步 | `FormMain.axaml.vb:231`（原版 `:1352` 有 `SetChecked`） | 「下载 Mod」后左侧仍高亮「安装」，再点「安装」无反应；设置页同理 |

---

## 三、中优先级

| # | 问题 | 位置 |
|---|---|---|
| 10 | `PathTemp` 忽略 `SystemSystemCache` 设置（缓存目录设置无效） | `ModBase.vb:47` |
| 11 | 「下载限速」「跳过 SSL 校验」的 `OnChanged` 被删，需重启或彻底无效 | `Settings.vb:130/135` |
| 12 | `TriggerPageBack` 丢失「下载安装选择页」退出逻辑（Esc/侧键直接离开下载页） | `FormMain.axaml.vb:1069` |
| 13 | 弹窗打开时侧键仍可返回，F11/F12/F5 仍生效（原版全部吞掉） | `FormMain.axaml.vb:1183`、`:1110-1132` |
| 14 | 按键无重复守卫（长按 Esc 连续退栈、长按 F11 反复重扫版本） | `FormMain.axaml.vb:1109` |
| 15 | `{login}` 用 `Case "Ms"` 匹配，但实际类型字符串是 `"Microsoft"`，正版登录时占位符不替换 | `ModHelp.vb:292-301` |
| 16 | 滚轮每格滚动 50px（原版 120px） | `MyScrollViewer.vb:39` |
| 17 | 设置文本框失焦无条件保存，未通过校验的值也会写入设置 | `MyTextBox.vb:273-278` |
| 18 | F12 / 功能隐藏变更后入口按钮不立即刷新 | `PageSetupUI.axaml.vb:396-440` |
| 19 | 新增「MC ≤ 1.12.2 必须 Java < 9」约束（原版无此上限） | `ModJava.vb:234` |
| 20 | 自建 HTTP 缓存写入条件对压缩响应恒不成立，缓存层基本失效 | `ModNet.vb:405-414` |

---

## 四、低优先级

- `{cave}` 占位符与「回声洞」预设缺失（`ModHelp.vb:308`）
- `MyLoading` 错误提示退化为 `Ex.Message`（丢失内层原因与建议）；点击对任意鼠标键都触发
- `MySlider` 按下即跳值（原版需拖动）
- `MyExtraButton` 右键也会触发自定义事件
- `MyListItem`：`Info` 换行改为空格拼接；悬停回弹时长 0.9× 而非 1.2×
- `MyRadioBox` 悬停时文字不再变蓝；互斥范围改为按设置键分组
- `MyTextBox` 错误提示条高度 21 → 24
- 剪贴板写入不再重试（原版 4 次）
- 任务临时目录不再在启动时清理
- 愚人节「逃跑按钮」动画（`TimerFool`）缺失，相关状态与提示仍在
- 启动按钮不再因列表加载中进入「正在加载」态
- 拖入无法识别的文件时缺少「无法确定适合的操作」提示
- Zulu Java 包下载无大小/哈希校验，且每次删除目录重解压
- Windows 显卡首选项写入失败后不再以管理员权限重启重试
- `os.arch` 判定改为严格白名单（原版非 x86 且不含 arm 即通过）

---

## 五、判定为「有意为之」的差异（不算缺陷，但与原版不同）

- 统一通行证 / Authlib 的「已登录」判定放宽（`CacheNideName` 参与判定、回退缓存服务器地址）
- Authlib 服务器缓存不再随版本切换重置
- `McInstance` 配置缓存改为按路径共享（修掉页面设置读不到的旧问题）
- `MyRadioBox` 互斥按设置键分组
- 设置页「自动更新 / 公告」整块入口移除
- `os.arch` 严格白名单
