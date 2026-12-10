// SPDX-License-Identifier: Apache-2.0
using Avalonia.Platform.Storage;
using Xunit;
namespace PCL.Tests;

/// <summary>xdg-desktop-portal 文件选择器的纯逻辑与连通性检查（不会弹窗）。</summary>
public class PortalFileChooserTests {
    [Fact]
    public async Task Portal_probe_does_not_throw() {
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsFreeBSD()) return;
        // 有门户时应报告可用；容器等无门户环境下返回 false 也算正常，这里只验证不抛异常
        var available = await MeloongCore.Compat.PortalFileChooser.IsAvailableAsync();
        Assert.True(available, "本机有 xdg-desktop-portal，探测应成功");
    }

    [Fact]
    public void Filters_are_converted_to_portal_rules() {
        var types = new List<FilePickerFileType> {
            new("图片") { Patterns = ["*.png", "*.jpg"], MimeTypes = ["image/png"] },
            new("压缩包") { Patterns = ["*.zip"] }
        };
        var ok = MeloongCore.Compat.PortalFileChooser.TryBuildFilters(types, out var filters);
        Assert.True(ok);
        Assert.Equal(2, filters.Count);
        Assert.Equal("图片", filters[0].Name);
        Assert.Contains(filters[0].Rules, rule => rule.Kind == 0 && rule.Value == "*.png");
        Assert.Contains(filters[0].Rules, rule => rule.Kind == 1 && rule.Value == "image/png");
    }

    [Fact]
    public void Request_path_matches_portal_convention() {
        var path = MeloongCore.Compat.PortalFileChooser.BuildRequestPathForTests(":1.42", "pcltoken");
        Assert.Equal("/org/freedesktop/portal/desktop/request/1_42/pcltoken", path);
    }
}
