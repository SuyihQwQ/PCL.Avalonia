// SPDX-License-Identifier: Apache-2.0
using Avalonia.Controls; using Avalonia.Headless.XUnit; using Xunit;
namespace PCL.Tests;

/// <summary>
/// 资源列表项创建时会从标题容器里移除副标题控件（没有副标题时），
/// 容器类型变了却没同步改代码就会在每次创建列表项时抛异常，把下载页卡死。
/// </summary>
public class ResourceItemLayoutContractTests {
    [AvaloniaFact]
    public void Subtitle_can_be_removed_from_its_parent_panel() {
        var item = new global::PCL.MyResourceItem();
        var parent = item.LabTitleRaw.Parent as Panel;
        Assert.NotNull(parent);
        // 这正是 ResourceProject.ToResourceItem 里做的事情，容器不是 Panel 就会抛 InvalidCastException
        parent!.Children.Remove(item.LabTitleRaw);
        Assert.DoesNotContain(item.LabTitleRaw, parent.Children);
    }

    [AvaloniaFact]
    public void Title_container_constrains_width() {
        // 标题容器必须是能约束宽度的 Panel（StackPanel 在排列方向上无限宽，TextTrimming 会失效）
        var item = new global::PCL.MyResourceItem();
        var parent = item.LabTitle.Parent as Panel;
        Assert.NotNull(parent);
        Assert.IsNotType<StackPanel>(parent);
    }
}
