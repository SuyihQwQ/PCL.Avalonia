// SPDX-License-Identifier: Apache-2.0
// ComboBox 的项容器在第一次展开下拉时才实例化，首项上的 IsSelected="True" 会在那一刻
// 把选中项强行拉回第 0 项（正版+离线）。这里做静态校验，避免这个坑被重新引入。
using Xunit;
namespace PCL.Tests;

public class LoginTypeDropdownTests {
    [Fact]
    public void Setup_page_combo_items_do_not_preset_selection() {
        var root = AppContext.BaseDirectory;
        var dir = new DirectoryInfo(root);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "PCL", "Pages", "PageInstance", "PageInstanceSetup.axaml")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        var xaml = File.ReadAllText(Path.Combine(dir!.FullName, "PCL", "Pages", "PageInstance", "PageInstanceSetup.axaml"));
        var start = xaml.IndexOf("x:Name=\"ComboServerLogin\"", StringComparison.Ordinal);
        Assert.True(start >= 0, "找不到 ComboServerLogin");
        var end = xaml.IndexOf("</local:MyComboBox>", start, StringComparison.Ordinal);
        var block = xaml[start..end];
        Assert.DoesNotContain("IsSelected=\"True\"", block);
    }
}
