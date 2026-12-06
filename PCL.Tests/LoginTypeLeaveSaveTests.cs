// SPDX-License-Identifier: Apache-2.0
using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Threading; using Xunit;
namespace PCL.Tests;

/// <summary>离开版本设置页时必须把当前登录方式写回该版本的设置。</summary>
public class LoginTypeLeaveSaveTests {
    private static void Settle(int n = 80) {
        for (var i = 0; i < n; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); Thread.Sleep(4); }
    }

    [AvaloniaFact]
    public void Leaving_setup_page_persists_login_type() {
        var root = Path.Combine(Path.GetTempPath(), "pcl-leave-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "PCL"));
        File.WriteAllText(Path.Combine(root, "PCL", "Setup.ini"),
            "VersionServerLogin:0\nVersionServerYggdrasilConnect:https://skin.ka4u.cn/api/yggdrasil", System.Text.Encoding.UTF8);
        var instance = new global::PCL.ModMinecraft.McInstance(root);
        var oldInstance = global::PCL.PageInstanceLeft.Instance;
        var oldSelected = global::PCL.ModMinecraft.McInstanceSelected;
        global::PCL.PageInstanceLeft.Instance = instance;
        global::PCL.ModMinecraft.McInstanceSelected = instance;
        global::PCL.ModMain.FrmInstanceSetup = null;
        global::PCL.FormMain? window = null;
        try {
            window = new global::PCL.FormMain();
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.PageChange(global::PCL.FormMain.PageType.InstanceSetup, global::PCL.FormMain.PageSubType.InstanceSetup);
            Settle();
            var page = Assert.IsType<global::PCL.PageInstanceSetup>(window.PageRight);
            page.ComboServerLogin.SelectedIndex = 5;
            Settle(20);
            // 直接离开页面（模拟用户点返回），不依赖选择事件有没有被动画挡住
            window.PageChange(global::PCL.FormMain.PageType.Launch);
            Settle();
            Assert.Equal(5, global::PCL.Settings.Get<int>("VersionServerLogin", instance));
        } finally {
            window?.Close();
            global::PCL.PageInstanceLeft.Instance = oldInstance;
            global::PCL.ModMinecraft.McInstanceSelected = oldSelected;
            try { Directory.Delete(root, true); } catch { }
        }
    }
}
