/**
 * PCL.Avalonia 公告服务（Cloudflare Worker）
 *
 * GET /notice.json  → 客户端公告源
 * GET /            → 纯文本说明，方便浏览器直接打开确认部署成功
 *
 * 修改下方 RELEASE_CODE / SNAPSHOT_CODE / NOTICES 后 `wrangler deploy` 即可生效。
 * 客户端设置：设置 → 系统 → 启动器 → 公告源 = https://<你的域名>/notice.json
 */

// 最新启动器的版本码：客户端 VersionCode 小于它就会认为有更新。
// 例如 PCL.Avalonia 14.2.3 的版本码是 1423，正式版填在这里。
const RELEASE_CODE = 1423;
const SNAPSHOT_CODE = 1423;

/**
 * 公告列表。
 * level: 0 普通 / 1 重要 / 2 警告
 * channels: 只在这些渠道显示，省略表示都显示（"release" 正式版 / "snapshot" 快照版）
 */
const NOTICES = [
  {
    id: "welcome-2026",
    title: "公告服务已启用",
    content: "这条公告来自你自己的 Cloudflare Worker。修改 src/index.js 里的 NOTICES 即可发布新公告。",
    level: 0,
    time: "2026-12-05",
    channels: ["release", "snapshot"],
  },
];

const CORS = {
  "Access-Control-Allow-Origin": "*",
  "Access-Control-Allow-Methods": "GET, HEAD, OPTIONS",
  "Access-Control-Allow-Headers": "*",
};

function buildNotice(url) {
  const channel = (url.searchParams.get("channel") || "release").toLowerCase();
  const notices = NOTICES.filter(
    (n) => !n.channels || n.channels.includes(channel)
  ).map(({ channels, ...rest }) => rest);
  return {
    release: RELEASE_CODE,
    snapshot: SNAPSHOT_CODE,
    updated: new Date().toISOString(),
    notices,
  };
}

export default {
  async fetch(request) {
    const url = new URL(request.url);
    if (request.method === "OPTIONS") {
      return new Response(null, { status: 204, headers: CORS });
    }
    if (url.pathname === "/notice.json" || url.pathname === "/notice") {
      return new Response(JSON.stringify(buildNotice(url), null, 2), {
        headers: {
          "Content-Type": "application/json; charset=utf-8",
          // 客户端会自己缓存，这里给 5 分钟，方便紧急公告也能较快生效
          "Cache-Control": "public, max-age=300",
          ...CORS,
        },
      });
    }
    return new Response(
      "PCL.Avalonia notice service\n\nGET /notice.json\n",
      { headers: { "Content-Type": "text/plain; charset=utf-8", ...CORS } }
    );
  },
};
