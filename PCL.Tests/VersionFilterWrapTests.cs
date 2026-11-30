// SPDX-License-Identifier: Apache-2.0
using System.Reflection;
using Avalonia; using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Threading;
using Xunit;
namespace PCL.Tests;

public class VersionFilterWrapTests {
    /// <summary>
    /// 资源详情页的版本筛选条目很多，容器必须能换行（WrapPanel），
    /// 否则宽度不够时最后几项会被裁在卡片外。
    /// </summary>
    [Fact]
    public void Version_filter_uses_a_wrapping_panel() {
        var type = typeof(global::PCL.PageDownloadResourceDetail);
        // VB 的 WithEvents 字段会编译成属性（PanFilter）加私有字段（_PanFilter），两种都试
        var property = type.GetProperty("PanFilter", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        var field = type.GetField("_PanFilter", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            ?? type.GetField("PanFilter", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        var memberType = property?.PropertyType ?? field?.FieldType;
        Assert.NotNull(memberType);
        Assert.Equal(typeof(WrapPanel), memberType);
    }

    /// <summary>
    /// 换行容器在宽度不足时把条目排到第二行，而不是超出容器宽度。
    /// </summary>
    [AvaloniaFact]
    public void Wrapping_panel_keeps_children_inside() {
        var panel = new WrapPanel { Width = 300, Orientation = Avalonia.Layout.Orientation.Horizontal };
        for (var i = 0; i < 20; i++) {
            panel.Children.Add(new Border { Width = 60, Height = 24, Margin = new Thickness(2, 0, 2, 4) });
        }
        var window = new Window { Width = 320, Height = 300, Content = panel };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try {
            Assert.True(panel.Bounds.Height > 24, "条目应换行");
            foreach (var child in panel.Children.OfType<Control>()) {
                Assert.True(child.Bounds.Right <= panel.Bounds.Width + 1, "条目不应超出容器宽度");
            }
        } finally {
            window.Close();
        }
    }
}
