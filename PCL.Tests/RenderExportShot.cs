// SPDX-License-Identifier: Apache-2.0
using Avalonia; using Avalonia.Controls; using Avalonia.Headless; using Avalonia.Headless.XUnit;
using Avalonia.Threading; using Avalonia.VisualTree; using Xunit;
namespace PCL.Tests;
public class RenderExportShot {
    [AvaloniaFact]
    public void Export_page_has_visible_action_button() {
        var page = new global::PCL.PageInstanceExport();
        var window = new Window { Width = 900, Height = 700, Content = page };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        for (var i = 0; i < 20; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); }
        window.CaptureRenderedFrame()!.Save("/tmp/shot-export.png");
        var btn = page.GetVisualDescendants().OfType<global::PCL.MyExtraTextButton>()
            .FirstOrDefault(b => b.Name == "BtnExport");
        Assert.NotNull(btn);
        Assert.True(btn!.Bounds.Width > 0, "导出按钮没有布局尺寸（可能被挤出可视区域）");
        window.Close();
    }
}
