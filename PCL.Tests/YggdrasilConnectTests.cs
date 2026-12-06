// SPDX-License-Identifier: Apache-2.0
using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Threading; using Xunit;
namespace PCL.Tests;

/// <summary>Yggdrasil Connect 必须作为独立登录方式存在，且使用自己的缓存键。</summary>
public class YggdrasilConnectTests {
    [Fact]
    public void Login_type_is_independent_from_authlib_injector() {
        Assert.Equal(6, (int)global::PCL.ModLaunch.McLoginType.YggdrasilConnect);
        Assert.NotEqual((int)global::PCL.ModLaunch.McLoginType.Auth, (int)global::PCL.ModLaunch.McLoginType.YggdrasilConnect);
    }

    [Fact]
    public void Connect_caches_do_not_touch_authlib_caches() {
        global::PCL.Settings.Set("CacheAuthAccess", "auth-should-stay");
        global::PCL.Settings.Set("CacheYggdrasilConnectAccess", "yc-token");
        var session = new global::PCL.ModYggdrasilConnect.ConnectSession {
            ApiRoot = "https://example.com/api/yggdrasil",
            AccessToken = "yc-new",
            ClientToken = "yc-client",
            Uuid = "0123456789abcdef0123456789abcdef",
            Name = "Tester",
            LoginName = "Tester"
        };
        global::PCL.ModYggdrasilConnect.SaveSession(session);
        Assert.Equal("auth-should-stay", global::PCL.Settings.Get<string>("CacheAuthAccess"));
        Assert.Equal("yc-new", global::PCL.Settings.Get<string>("CacheYggdrasilConnectAccess"));
        Assert.Equal("Tester", global::PCL.Settings.Get<string>("CacheYggdrasilConnectName"));
        Assert.Equal(global::PCL.ModLaunch.McLoginType.YggdrasilConnect, global::PCL.Settings.Get<global::PCL.ModLaunch.McLoginType>("LoginType"));
    }

    [Fact]
    public void Origin_is_derived_from_api_root() {
        Assert.Equal("https://mc.example.com:55522",
            global::PCL.ModYggdrasilConnect.GetOrigin("https://mc.example.com:55522/api/yggdrasil/"));
        Assert.Equal("https://mc.example.com",
            global::PCL.ModYggdrasilConnect.GetOrigin("https://mc.example.com/api/yggdrasil"));
    }

    [AvaloniaFact]
    public void Login_page_shows_server_and_account_fields() {
        //其它用例可能留下了令牌缓存，这里先清空以测试未登录界面
        global::PCL.Settings.Set("CacheYggdrasilConnectAccess", "");
        global::PCL.Settings.Set("CacheYggdrasilConnectName", "");
        var page = new global::PCL.PageLoginYggdrasilConnect();
        var window = new Window { Width = 560, Height = 240, Content = page };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try {
            Assert.NotNull(page.ComboAccounts);
            Assert.NotNull(page.BtnLogin);
            Assert.NotNull(page.BtnRegister);
            Assert.NotNull(page.BtnSwitchAccount);
            page.Reload(false);
            Dispatcher.UIThread.RunJobs();
            Assert.True(page.PanEmpty.IsVisible, "未登录时应显示登录界面");
            Assert.False(page.PanLoggedIn.IsVisible);
            Assert.False(page.HintNoServer.IsVisible, "已配置服务器时不应显示红色提示");
        } finally {
            window.Close();
        }
    }
}
