// SPDX-License-Identifier: Apache-2.0
using Avalonia; using Avalonia.Controls; using Avalonia.Headless; using Avalonia.Headless.XUnit;
using Avalonia.Threading; using Xunit;
namespace PCL.Tests;

public class MyCardSwapTests {
    /// <summary>
    /// 折叠后再展开（且卡片尚未加载）时必须同时生成内容，
    /// 否则版本选择页在只有“不常用版本”时会出现伪展开，需要点两次才显示。
    /// </summary>
    [AvaloniaFact]
    public void Expanding_before_load_builds_content() {
        var stack = new StackPanel();
        var card = new global::PCL.MyCard { Title = "不常用版本 (1)", CanSwap = true, SwapControl = stack };
        card.Children.Add(stack);
        var built = 0;
        card.SetContentBuilder(panel => {
            built++;
            panel.Children.Add(new TextBlock { Text = "rd-132211" });
        });
        // 模拟 PageSelectRight：先折叠，再因“只有一张卡片”强制展开
        card.IsSwapped = true;
        card.IsSwapped = false;
        Assert.Equal(1, built);

        var window = new Window { Width = 400, Height = 300, Content = card };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try {
            Assert.NotEmpty(stack.Children);
            Assert.True(stack.IsVisible);
            Assert.False(card.IsSwapped);
            // 重复展开不应重复生成内容
            card.IsSwapped = true;
            card.IsSwapped = false;
            Assert.Equal(1, built);
            Assert.Single(stack.Children);
        } finally {
            window.Close();
        }
    }
}
