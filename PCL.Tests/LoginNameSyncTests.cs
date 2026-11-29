// SPDX-License-Identifier: Apache-2.0
using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Threading;
using Avalonia.VisualTree; using Xunit;
namespace PCL.Tests;

public class LoginNameSyncTests {
    /// <summary>
    /// 登录页 XAML 里的名称默认文本是“加载中”，进入页面时必须立刻同步成缓存里的账号名，
    /// 否则从其它登录方式切回来会一直显示“加载中”。
    /// </summary>
    [AvaloniaFact]
    public void Skin_pages_sync_account_name_on_load() {
        var oldMs = global::PCL.Settings.Get<string>("CacheMsV2Name");
        try {
            global::PCL.Settings.Set("CacheMsV2Name", "TestPlayer");
            var page = new global::PCL.PageLoginMsSkin();
            var window = new Window { Width = 400, Height = 400, Content = page };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            try {
                var texts = page.GetVisualDescendants().OfType<TextBlock>().Where(t => t.Text is not null).Select(t => t.Text!).ToList();
                Assert.Contains("TestPlayer", texts);
                Assert.DoesNotContain(texts, t => t == "加载中");
            } finally {
                window.Close();
            }
        } finally {
            global::PCL.Settings.Set("CacheMsV2Name", oldMs);
        }
    }
}
