# 与原版 PCL 2.14.0.0 的逻辑差异审计

审计基准：`reference/PCL-2.14.0.0/Plain Craft Launcher 2/`
审计范围：`PCL/` 全部 VB 代码（192 文件 / 5.2 万行）按模块分片对照
排除项：Avalonia 控件重写、Linux/macOS/BSD 适配、家目录路径布局、代理/字体/许可证/系统信息卡片、日志措辞与命名

结论：**移植整体忠实**（下载源顺序、重试/超时/并发、加载器状态机、版本分类与隔离、崩溃判定关键词、整合包安装流程、设置项默认值均与原版逐行一致）。真正的行为偏差集中在「原版由设置项或主时钟驱动的行为被硬编码/漏接」和「少数条件判断被改写」。

---

## 一、已按原版恢复（本次提交 `542abcc`）

### 高危
1. **Natives 解压目标路径**（Windows 致命）：`ForApi` 去掉结尾分隔符导致本地库写到文件夹外、清理步骤误删。→ 改为 `AddSlashSuffix(RemoveExtendedPrefix(ForApi(...)))`。
2. **`os.version` 规则字符串**：`VersionString` 带 `Microsoft Windows NT ` 前缀导致规则恒不匹配。→ 改为 `Environment.OSVersion.Version.ToString()`。

### 中危
3. `ModNet.CheckExistingFile` 恢复 `Folders.AddRange(McFolderList…)` —— 安装时可复用用户所有 MC 文件夹里已有的文件（Linux 上此前完全失效）。
4. `ModeDebug` 恢复读取 `SystemDebugMode`（调试模式重新生效：Trace 日志、主页日志面板、Alert 级错误提示）。
5. `AniSpeed` 恢复读取 `SystemDebugAnim`（动画速度/关闭动画设置生效）。
6. `LoaderTaskbarProgressRefresh` 接入动画时钟（每 50ms）—— 下载按钮进度环恢复显示，完成任务重新被周期移除。
7. `PathTemp` 恢复读取 `SystemSystemCache`（自定义缓存目录生效）。
8. 「下载限速」「跳过 SSL 校验」恢复 `OnChanged`（立即生效，无需重启）。
9. `RequestTaskTempFolder` 恢复「整次运行清理一次 TaskTemp」。
10. 剪贴板写入恢复 4 次重试（200ms 间隔）。
11. `{login}` 改用 `McLoginLoader.Input.Type` 枚举匹配（此前用 `"Ms"` 匹配展示字符串 `"Microsoft"`，永不命中）；补回 `{cave}` 替换与 `PageOtherTest.GetRandomCave()`。
12. `ModEvent` 的提示类型改用 `EnumUtils.FromString`（支持小写与数字序号）。
13. `MyResourceItem` 恢复向详情页传递 `TargetInstance` / `TargetLoader` 与已展开卡片标题；为此在 `PageDownloadLeft` 新增 `GetResourcePage`。
14. `FormMain.PageChange` 恢复左侧导航与标题栏勾选同步；`CheckNavItem` 统一处理 `MyListItem` / `MyRadioButton`。
15. `PageChangeActual` 的切换动画期间请求改为**排队**（原版无重入拦截），动画结束后执行；「版本设置 → Mod 管理 → 选择版本」恢复可用。
16. `TriggerPageBack` 恢复「下载安装选择页先退出选择」。
17. 弹窗期间吞掉其它按键；恢复按键自动重复过滤（自行维护按下键集合）。
18. F12 / 功能隐藏变更后立即刷新「版本选择/版本设置/启动」入口按钮。
19. 拖入无法识别的文件时恢复「PCL 无法确定适合的操作……」提示。
20. `MyScrollViewer` 每格滚动距离 50 → 120px（与 WPF 的 120 对齐）。
21. `MyTextBox` 恢复「仅校验通过且文本变化才写设置」，避免非法值入库。
22. `MyLoading` 错误文案改用 `GetDisplay(False)`（展开内层异常与建议）；只响应左键。
23. `MySlider` 恢复「按下只记录拖动，不立即跳值」。
24. `MyExtraButton` 右键不再触发自定义事件。
25. `MyListItem` 恢复 `Info` 换行直接拼接、悬停缩放回弹 1.2× 时长。
26. `MyRadioBox` 恢复悬停时文字变蓝（离开时动画回 `ColorBrush1`）。
27. `ModLaunch` 恢复 `McInstanceSelected <> CurrentLaunchOptions.Instance`（值比较）。
28. `PageLaunchLeft.RefreshButtonsUI` 恢复「列表加载中显示正在加载」。
29. `ModJava` 移除自加的「MC ≤ 1.12.2 必须 Java < 9」硬约束（见下方注意事项）。
30. `ModNet` HTTP 缓存写入不再要求 `Content-Length == 解压后长度`（压缩响应此前永不缓存）。
31. `ModJava` Zulu 下载补上大小/`sha256_hash` 校验。

## 二、保留的差异（判定为有意为之或平台必需）

| 项 | 原因 |
|---|---|
| `MyTextBox` 错误提示条高度 24（原版 21） | Avalonia 行高更高，21 会裁掉文字底部（已有测试守护） |
| `os.arch` 严格白名单 | 修正 arm64 误匹配 x86_64 库 |
| 统一通行证 / Authlib 的「已登录」判定放宽、服务器地址回退缓存 | 修掉切版本后静默重登失败的问题 |
| `McInstance` 配置缓存按路径共享 | 修掉「页面刚设置的 Java 启动时读不到」 |
| `MyRadioBox` 互斥按设置键分组 | 修掉同容器多组单选互相取消 |
| 设置页「自动更新 / 公告」入口移除 | 移植版没有对应的上游更新源 |
| 愚人节「逃跑按钮」动画（`TimerFool`） | 需要 1ms 高频时钟，彩蛋价值低 |
| Windows 显卡首选项失败后以管理员重启重试 | 需要新增 `--gpu` 重启参数链路 |

## 三、注意事项

移除「MC ≤ 1.12.2 必须 Java < 9」后，与原版一致：只有 Java 17/21 的机器上启动 1.7.10/1.8.9/1.12.2 会按原版逻辑选中较新的 Java，LWJGL 2 可能加载失败。若希望保留这条平台修正（Linux 上尤其有用），可以在 `ModJava` 里恢复该约束——这是**唯一**本次为对齐原版而可能降低可用性的改动，需要你确认。
