// SPDX-License-Identifier: Apache-2.0
using Avalonia; using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Threading;
using Xunit;
namespace PCL.Tests;

/// <summary>元素多的页面不能为每个控件都生成入场动画，否则进入页面会长时间掉帧。</summary>
public class PageAnimationScaleTests {
    private static (Window Window, Panel Root, TextBlock[] Blocks) BuildPage(int count) {
        var panel = new StackPanel();
        var blocks = new TextBlock[count];
        for (var i = 0; i < count; i++) {
            blocks[i] = new TextBlock { Text = "line " + i };
            panel.Children.Add(blocks[i]);
        }
        var page = new global::PCL.MyPageRight { Content = panel };
        var window = new Window { Width = 800, Height = 600, Content = page };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, panel, blocks);
    }

    [AvaloniaFact]
    public void Far_controls_appear_immediately_instead_of_waiting() {
        var (window, root, blocks) = BuildPage(400);
        try {
            var page = (global::PCL.MyPageRight)window.Content!;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            page.TriggerEnterAnimation(root);
            sw.Stop();
            Dispatcher.UIThread.RunJobs();

            // 超出动画上限的控件必须已经是完全可见，不能停在 Opacity=0 等好几秒
            var last = blocks[^1];
            Assert.True(last.Opacity > 0.9, $"末尾控件仍在等待动画：Opacity={last.Opacity}");
            // 触发的动画数不应随控件数量线性膨胀
            Assert.True(sw.ElapsedMilliseconds < 500,
                $"生成入场动画耗时 {sw.ElapsedMilliseconds} ms，明显随控件数量膨胀");
        } finally {
            window.Close();
        }
    }
}
