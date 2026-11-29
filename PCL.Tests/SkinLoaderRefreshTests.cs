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
        var legacyRuns = 0;
        var legacyLoader = new global::PCL.ModLoader.LoaderTask<(string, string), string>("legacy skin",
            data => { legacyRuns++; data.Output = global::PCL.ModBase.PathImage + "Skins/Steve.png"; },
            () => ("0", "Tester"));
        var oldLegacy = global::PCL.PageLaunchLeft.SkinLegacy;
        global::PCL.PageLaunchLeft.SkinLegacy = legacyLoader;
        var window = new Window { Width = 400, Height = 400 };
        try {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var page = new global::PCL.PageLoginLegacy();
            window.Content = page;
            Dispatcher.UIThread.RunJobs();
            for (var i = 0; i < 100 && legacyLoader.State != global::PCL.ModBase.LoadState.Finished; i++) {
                Thread.Sleep(10); Dispatcher.UIThread.RunJobs();
            }
            Assert.Equal(global::PCL.ModBase.LoadState.Finished, legacyLoader.State);
            var runsAfterFirst = legacyRuns;
            Assert.False(string.IsNullOrEmpty(page.Skin.Address), "离线页首次进入应渲染皮肤");

            // 再次进入（模拟从正版切回离线）：加载器不会重跑，但必须重新渲染
            page.Skin.Address = "";
            window.Content = null;
            Dispatcher.UIThread.RunJobs();
            window.Content = page;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(runsAfterFirst, legacyRuns);
            Assert.False(string.IsNullOrEmpty(page.Skin.Address), "重新进入离线页后头像仍停在加载中");
        } finally {
            global::PCL.PageLaunchLeft.SkinLegacy = oldLegacy;
            window.Close();
        }
    }
}
