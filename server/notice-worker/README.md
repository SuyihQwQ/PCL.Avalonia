# PCL.Avalonia 公告服务（Cloudflare Worker）

## 部署

```bash
cd server/notice-worker
npx wrangler login          # 首次需要
npx wrangler deploy         # 部署后得到 https://pcl-avalonia-notice.<你的子域>.workers.dev
```

部署完浏览器打开 `https://<地址>/notice.json` 应能看到 JSON。

## 客户端配置

启动器 → 设置 → 系统 → 启动器：

- **公告源**：`https://<地址>/notice.json`
- **启动器公告**：显示所有公告 / 仅在有重要通知时显示 / 关闭所有公告

保存后点「立即刷新公告」，右上角会显示公告卡片。

## 修改公告

编辑 `src/index.js` 顶部的 `NOTICES`、`RELEASE_CODE`、`SNAPSHOT_CODE`，再 `npx wrangler deploy`。

字段说明：

| 字段 | 说明 |
| --- | --- |
| `id` | 唯一标识，客户端可用于去重（可选） |
| `title` | 标题 |
| `content` | 正文，纯文本 |
| `level` | `0` 普通 / `1` 重要 / `2` 警告（左侧色条颜色） |
| `time` | 时间字符串，仅用于展示 |
| `channels` | 只在这些渠道显示：`["release"]` / `["snapshot"]`，省略表示都显示 |

`RELEASE_CODE` / `SNAPSHOT_CODE` 用于「启动器是否最新」判断：客户端 `VersionCode`（14.2.3 → `1423`）小于对应值时会提示更新，并在提交反馈前拦一次。

## 纯静态方案（Cloudflare Pages）

不想用 Worker 的话，`server/notice-worker-pages/public/notice.json` 就是同样格式的静态文件：
把 `public/` 目录拖到 Pages 项目里，公告源填 `https://<项目>.pages.dev/notice.json` 即可。
改公告 = 重新上传文件。
