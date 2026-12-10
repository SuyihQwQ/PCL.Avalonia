// SPDX-License-Identifier: Apache-2.0
// 连续修改登录方式时，必须以界面上的最后一次选择为准：
// 动画期间被暂存的旧值不能在稍后补写时把新值覆盖回去。
using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Threading; using Xunit;
namespace PCL.Tests;

public class LoginTypeChangeSequenceTests {
    private static void Settle(int n = 20) {
        for (var i = 0; i < n; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); Thread.Sleep(3); }
    }

    [AvaloniaFact]
    public void Last_change_wins_even_when_an_earlier_one_was_deferred() {
        var originalAniControl = global::PCL.ModAnimation.AniControlEnabled;
        var root = Path.Combine(Path.GetTempPath(), "pcl-seq3-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "PCL"));
        File.WriteAllText(Path.Combine(root, "PCL", "Setup.ini"),
            "VersionServerLogin:0\nVersionServerAuthServer:https://littleskin.cn/api/yggdrasil\nVersionServerYggdrasilConnect:https://skin.ka4u.cn/api/yggdrasil",
            System.Text.Encoding.UTF8);
        var instance = new global::PCL.ModMinecraft.McInstance(root);
        global::PCL.PageInstanceLeft.Instance = instance;
        global::PCL.ModMinecraft.McInstanceSelected = instance;
        global::PCL.ModMain.FrmInstanceSetup = null;
        global::PCL.FormMain? window = null;
        try {
            window = new global::PCL.FormMain { Width = 900, Height = 600 };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.PageChange(global::PCL.FormMain.PageType.InstanceSetup, global::PCL.FormMain.PageSubType.InstanceSetup);
            Settle(40);
            var page = Assert.IsType<global::PCL.PageInstanceSetup>(window.PageRight);

            page.ComboServerLogin.SelectedIndex = 4;
            Settle(8);
            // 第二次修改发生在页面动画期间：会被暂存，稍后补写
            global::PCL.ModAnimation.AniControlEnabled = originalAniControl + 1;
            page.ComboServerLogin.SelectedIndex = 5;
            global::PCL.ModAnimation.AniControlEnabled = originalAniControl;
            Settle(8);
            // 第三次修改正常保存，结果必须以它为准
            page.ComboServerLogin.SelectedIndex = 4;
            Settle(20);

            Assert.Equal(4, global::PCL.Settings.Get<int>("VersionServerLogin", instance));
            Assert.Equal(4, global::PCL.Settings.Get<int>("LoginPageType"));
        } finally {
            global::PCL.ModAnimation.AniControlEnabled = originalAniControl;
            window?.Close();
            global::PCL.PageInstanceLeft.Instance = null;
            global::PCL.ModMinecraft.McInstanceSelected = null;
            try { Directory.Delete(root, true); } catch { }
        }
    }
}
