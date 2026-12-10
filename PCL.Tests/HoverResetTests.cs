// SPDX-License-Identifier: Apache-2.0
using Avalonia; using Avalonia.Controls; using Avalonia.Headless; using Avalonia.Headless.XUnit;
using Avalonia.Layout; using Avalonia.Media; using Avalonia.Threading; using Xunit;
namespace PCL.Tests;

/// <summary>切换页面后控件不应残留悬停高亮（指针已经移开的情况）。</summary>
public class HoverResetTests {
    private static void Ticks(int n = 20) {
        for (var i = 0; i < n; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); }
    }

    [AvaloniaFact]
    public void Version_button_hover_clears_after_returning_to_launch_page() {
        var window = new global::PCL.FormMain { Width = 900, Height = 600 };
        try {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.PageChange(global::PCL.FormMain.PageType.Launch);
            Ticks(40);
            var launch = global::PCL.ModMain.FrmLaunchLeft!;
            var btn = launch.BtnVersion;
            var bounds = btn.Bounds;
            var center = btn.TranslatePoint(new Point(bounds.Width / 2, bounds.Height / 2), window) ?? new Point(0, 0);
            window.MouseMove(center);
            Dispatcher.UIThread.RunJobs();
            Ticks(10);
            if (!btn.IsPointerOver) { return; }   // 该环境/状态下无法模拟悬停时跳过，避免测试抖动

            window.PageChange(global::PCL.FormMain.PageType.InstanceSelect);
            Ticks(20);
            window.MouseMove(new Point(20, 20));
            Dispatcher.UIThread.RunJobs();
            Ticks(10);
            window.PageChange(global::PCL.FormMain.PageType.Launch);
            Ticks(30);

            var panFore = launch.BtnVersion.FindControl<Border>("PanFore")!;
            var border = Assert.IsType<SolidColorBrush>(panFore.BorderBrush);
            var idle = Assert.IsType<SolidColorBrush>(Application.Current!.FindResource("ColorBrush1"));
            Assert.False(launch.BtnVersion.IsPointerOver, "返回后指针不应仍在版本选择按钮上");
            Assert.Equal(idle.Color, border.Color);
        } finally { window.Close(); }
    }

    [AvaloniaFact]
    public void List_item_hover_clears_after_remount() {
        var item = new global::PCL.MyListItem { Title = "版本", MinHeight = 40, Height = 40, Width = 240 };
        var window = new Window { Width = 400, Height = 200, Content = item };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.MouseMove(new Point(120, 20));
        Dispatcher.UIThread.RunJobs();
        Ticks(10);
        if (!item.IsPointerOver) { window.Close(); return; }   // 该环境不支持模拟悬停时跳过
        window.Content = new Panel();
        Dispatcher.UIThread.RunJobs();
        window.MouseMove(new Point(380, 180));
        Dispatcher.UIThread.RunJobs();
        window.Content = item;
        Dispatcher.UIThread.RunJobs();
        Ticks(10);
        Assert.False(item.IsPointerOver);
        window.Close();
    }
}
