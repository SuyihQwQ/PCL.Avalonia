// SPDX-License-Identifier: Apache-2.0
using Avalonia; using Avalonia.Controls; using Avalonia.Controls.Primitives; using Avalonia.Headless.XUnit;
using Avalonia.Threading; using Avalonia.VisualTree; using Xunit;
namespace PCL.Tests;

public class ScrollBarThumbTests {
    private static Thumb BuildThumb(int items, out Window window) {
        var content = new StackPanel();
        for (var i = 0; i < items; i++) content.Children.Add(new Border { Height = 40 });
        var sv = new global::PCL.MyScrollViewer { Width = 300, Height = 300, Content = content };
        window = new Window { Width = 400, Height = 400, Content = sv };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var thumb = window.GetVisualDescendants().OfType<Thumb>().FirstOrDefault();
        Assert.NotNull(thumb);
        return thumb!;
    }

    /// <summary>
    /// 页面极长时滑块不能缩成一个点：与原版一致保留最小可点击长度。
    /// </summary>
    [AvaloniaFact]
    public void Thumb_keeps_a_minimum_length_for_very_long_pages() {
        var thumb = BuildThumb(400, out var window);
        try {
            Assert.True(thumb.Bounds.Height >= 30, $"滑块长度过小：{thumb.Bounds.Height}");
        } finally {
            window.Close();
        }
    }

    /// <summary>
    /// 普通长度的页面仍按比例计算滑块长度（不被最小值顶住）。
    /// </summary>
    [AvaloniaFact]
    public void Thumb_is_proportional_for_normal_pages() {
        // 8 项 × 40 = 320px 内容，视口 300px → 滑块应接近满长
        var thumb = BuildThumb(8, out var window);
        try {
            Assert.True(thumb.Bounds.Height > 100, $"滑块长度异常：{thumb.Bounds.Height}");
        } finally {
            window.Close();
        }
    }
}
