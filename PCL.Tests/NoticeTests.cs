// SPDX-License-Identifier: Apache-2.0
using Xunit;
namespace PCL.Tests;

public class NoticeTests {
    private static string CacheFile => Path.Combine(global::PCL.ModBase.PathTemp, "Cache", "Notice.cfg");

    private static void WithCache(string content, Action body) {
        var dir = Path.GetDirectoryName(CacheFile)!;
        Directory.CreateDirectory(dir);
        var backup = File.Exists(CacheFile) ? File.ReadAllText(CacheFile) : null;
        try {
            File.WriteAllText(CacheFile, content);
            typeof(global::PCL.ModNotice).GetField("_Current", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!
                .SetValue(null, null);
            body();
        } finally {
            typeof(global::PCL.ModNotice).GetField("_Current", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!
                .SetValue(null, null);
            if (backup is null) File.Delete(CacheFile); else File.WriteAllText(CacheFile, backup);
        }
    }

    /// <summary>
    /// 公告源 JSON 应能解析出版本号与公告条目，并按“启动器公告”设置过滤。
    /// </summary>
    [Fact]
    public void Json_notice_source_is_parsed_and_filtered() {
        const string json = """
        {"release":9999,"snapshot":8888,"notices":[
          {"id":"a","title":"普通公告","content":"内容","level":0},
          {"id":"b","title":"重要公告","content":"内容","level":1},
          {"id":"c","title":"警告公告","content":"内容","level":2}
        ]}
        """;
        WithCache(json, () => {
            var data = global::PCL.ModNotice.EnsureNoticeCache();
            Assert.NotNull(data);
            Assert.Equal(9999, data!.ReleaseCode);
            Assert.Equal(8888, data.SnapshotCode);
            Assert.Equal(3, data.Items.Count);

            var old = global::PCL.Settings.Get<int>("HintNotice");
            try {
                global::PCL.Settings.Set("HintNotice", 0);
                Assert.Equal(3, global::PCL.ModNotice.GetVisibleNotices().Count);
                global::PCL.Settings.Set("HintNotice", 1);
                Assert.All(global::PCL.ModNotice.GetVisibleNotices(), n => Assert.True(n.Level >= 1));
                global::PCL.Settings.Set("HintNotice", 2);
                Assert.Empty(global::PCL.ModNotice.GetVisibleNotices());
            } finally {
                global::PCL.Settings.Set("HintNotice", old);
            }
        });
    }

    /// <summary>
    /// 兼容原版 Notice.cfg 的 “x|快照版本码|正式版本码” 格式。
    /// </summary>
    [Fact]
    public void Legacy_pipe_format_is_supported() {
        WithCache("ignored|1200|1100", () => {
            var data = global::PCL.ModNotice.EnsureNoticeCache();
            Assert.NotNull(data);
            Assert.Equal(1200, data!.SnapshotCode);
            Assert.Equal(1100, data.ReleaseCode);
            Assert.Empty(data.Items);
        });
    }

    /// <summary>
    /// 公告源留空时不启用，也不会发起请求。
    /// </summary>
    [Fact]
    public void Notice_is_disabled_when_url_is_empty() {
        var old = global::PCL.Settings.Get<string>("SystemNoticeUrl");
        try {
            global::PCL.Settings.Set("SystemNoticeUrl", "");
            Assert.False(global::PCL.ModNotice.IsNoticeEnabled);
            global::PCL.Settings.Set("SystemNoticeUrl", "https://example.com/notice.json");
            Assert.True(global::PCL.ModNotice.IsNoticeEnabled);
        } finally {
            global::PCL.Settings.Set("SystemNoticeUrl", old);
        }
    }
}
