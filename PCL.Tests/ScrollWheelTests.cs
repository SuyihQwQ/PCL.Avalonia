// SPDX-License-Identifier: Apache-2.0
using Avalonia; using Avalonia.Controls; using Avalonia.Headless; using Avalonia.Headless.XUnit;
using Avalonia.Input; using Avalonia.Threading; using Xunit;
namespace PCL.Tests;

public class ScrollWheelTests {
    private static global::PCL.MyScrollViewer BuildScroll(out Window window, double deltaMult = 1) {
        var content = new StackPanel();
        for (var i = 0; i < 40; i++) content.Children.Add(new Border { Height = 60 });
        var sv = new global::PCL.MyScrollViewer { Width = 300, Height = 300, Content = content, DeltaMult = deltaMult };
        window = new Window { Width = 400, Height = 400, Content = sv };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return sv;
    }

    /// <summary>
    /// 滚轮一格必须滚动 120px（与原版 WPF 的 e.Delta=120 一致）并且是动画滚动，
    /// 不能被内部 ScrollContentPresenter 抢成默认的 50px 无动画跳转。
    /// </summary>
    [AvaloniaFact]
    public void One_wheel_notch_scrolls_120px_with_animation() {
        var sv = BuildScroll(out var window);
        try {
            Assert.True(sv.ScrollBarMaximum.Y > 0, "内容应可滚动");
            window.MouseWheel(new Point(150, 150), new Vector(0, -1));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, sv.Offset.Y, 1); // 起步是动画，不应立刻跳过去
            for (var i = 0; i < 30; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); }
            Assert.Equal(120, sv.Offset.Y, 0);
        } finally {
            window.Close();
        }
    }

    /// <summary>
    /// DeltaMult 按比例缩放滚动距离（部分列表用 0.7）。
    /// </summary>
    [AvaloniaFact]
    public void Delta_mult_scales_the_step() {
        var sv = BuildScroll(out var window, 0.7);
        try {
            window.MouseWheel(new Point(150, 150), new Vector(0, -1));
            for (var i = 0; i < 30; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); }
            Assert.Equal(84, sv.Offset.Y, 0);
        } finally {
            window.Close();
        }
    }
}
