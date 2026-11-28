// SPDX-License-Identifier: Apache-2.0
using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Threading; using Xunit;
namespace PCL.Tests;

public class MySkinRefreshTests {
    /// <summary>
    /// 加载器已经结束（输入未变化，Start 会直接返回）时，新建的皮肤卡片必须直接渲染，
    /// 否则会一直停在“加载中”。
    /// </summary>
    [AvaloniaFact]
    public void Finished_loader_is_rendered_without_restart() {
        var skin = new global::PCL.MySkin();
        var window = new Window { Width = 200, Height = 200, Content = skin };
        var runs = 0;
        var loader = new global::PCL.ModLoader.LoaderTask<(string, string), string>("test skin",
            data => { runs++; data.Output = global::PCL.ModBase.PathImage + "Skins/Steve.png"; },
            () => ("Name", "00000000-0000-0000-0000-000000000000"));
        skin.Loader = loader;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try {
            skin.RefreshFromLoader();
            // 等待加载器结束
            for (var i = 0; i < 200 && loader.State != global::PCL.ModBase.LoadState.Finished; i++) {
                Thread.Sleep(10); Dispatcher.UIThread.RunJobs();
            }
            Assert.Equal(global::PCL.ModBase.LoadState.Finished, loader.State);
            var firstRuns = runs;

            // 模拟重新进入页面：加载器已结束，输入未变化
            skin.RefreshFromLoader();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(firstRuns, runs);            // 不应重复执行
            Assert.False(string.IsNullOrEmpty(skin.Address)); // 但必须已经渲染
        } finally {
            window.Close();
        }
    }
}
