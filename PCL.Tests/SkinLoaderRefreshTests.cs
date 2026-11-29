// SPDX-License-Identifier: Apache-2.0
using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Threading; using Xunit;
namespace PCL.Tests;

public class SkinLoaderRefreshTests {
    /// <summary>
    /// 皮肤加载器已结束（输入未变化）时，重新进入登录页必须直接渲染皮肤，
    /// 否则头像会一直停在“加载中”。离线页与正版页都要覆盖。
    /// </summary>
    [AvaloniaFact]
    public void Reentering_login_pages_renders_skin_without_restart() {
        var runs = 0;
        var loader = new global::PCL.ModLoader.LoaderTask<(string, string), string>("legacy skin",
            data => { Interlocked.Increment(ref runs); data.Output = global::PCL.ModBase.PathImage + "Skins/Steve.png"; },
            () => ("0", "Tester"));
        var oldLoader = global::PCL.PageLaunchLeft.SkinLegacy;
        global::PCL.PageLaunchLeft.SkinLegacy = loader;
        var window = new Window { Width = 400, Height = 400 };
        try {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var page = new global::PCL.PageLoginLegacy();
            window.Content = page;
            Dispatcher.UIThread.RunJobs();
            for (var i = 0; i < 100 && loader.State != global::PCL.ModBase.LoadState.Finished; i++) {
                Thread.Sleep(10); Dispatcher.UIThread.RunJobs();
            }
            Assert.Equal(global::PCL.ModBase.LoadState.Finished, loader.State);

            // 模拟重新进入页面：加载器已结束、输入未变，Start 不会重跑，必须直接渲染
            page.Skin.Address = "";
            page.Skin.RefreshFromLoader();
            Dispatcher.UIThread.RunJobs();
            Assert.False(string.IsNullOrEmpty(page.Skin.Address), "加载器已结束时必须直接渲染皮肤");

            var runsAfter = runs;
            page.Skin.Address = "";
            page.Skin.RefreshFromLoader();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(runsAfter, runs); // 不应重复执行加载器
            Assert.False(string.IsNullOrEmpty(page.Skin.Address), "重复进入时仍应渲染皮肤");
        } finally {
            global::PCL.PageLaunchLeft.SkinLegacy = oldLoader;
            window.Close();
        }
    }
}
