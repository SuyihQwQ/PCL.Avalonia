// SPDX-License-Identifier: Apache-2.0
using Avalonia; using Avalonia.Controls; using Avalonia.Headless; using Avalonia.Headless.XUnit;
using Avalonia.Threading; using Xunit;
namespace PCL.Tests;

/// <summary>过长的资源名必须被裁剪在卡片内，不能溢出边框。</summary>
public class ResourceTitleLayoutTests {
    [AvaloniaFact]
    public void Long_resource_title_stays_inside_the_card() {
        var item = new global::PCL.MyResourceItem { Width = 560, Height = 64 };
        var window = new Window { Width = 640, Height = 120, Content = item };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var title = item.FindControl<TextBlock>("LabTitle")!;
        title.Text = "AppleStats - Beyond AppleSkin & Jade: Feed Timer, Effect Clock, Coordinates & Horse Stats";
        for (var i = 0; i < 10; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); }

        Assert.True(title.Bounds.Width <= item.Bounds.Width,
            $"标题宽度 {title.Bounds.Width} 超出卡片宽度 {item.Bounds.Width}");
        var right = title.TranslatePoint(new Point(title.Bounds.Width, 0), item);
        Assert.NotNull(right);
        Assert.True(right!.Value.X <= item.Bounds.Width + 1,
            $"标题右边界 {right.Value.X} 超出卡片宽度 {item.Bounds.Width}");
        window.Close();
    }
}
