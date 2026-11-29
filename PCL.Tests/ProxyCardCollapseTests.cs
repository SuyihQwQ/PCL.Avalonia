// SPDX-License-Identifier: Apache-2.0
using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Threading; using Xunit;
namespace PCL.Tests;

public class ProxyCardCollapseTests {
    /// <summary>
    /// 网络代理卡片默认折叠，展开后才显示具体设置，并且与内容面板正确关联。
    /// </summary>
    [AvaloniaFact]
    public void Proxy_card_is_collapsible_by_default() {
        var page = new global::PCL.PageSetupSystem();
        var window = new Window { Width = 900, Height = 700, Content = page };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try {
            Assert.True(page.CardNetProxy.IsSwapped, "网络代理卡片应默认折叠");
            Assert.Same(page.PanNetProxy, page.CardNetProxy.SwapControl);
            page.CardNetProxy.IsSwapped = false;
            Dispatcher.UIThread.RunJobs();
            Assert.False(page.CardNetProxy.IsSwapped);
            Assert.True(page.PanNetProxy.IsVisible, "展开后应显示设置内容");
        } finally {
            window.Close();
        }
    }
}
