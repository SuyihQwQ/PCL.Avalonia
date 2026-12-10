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
    public void Request_path_matches_portal_convention() {
        var path = MeloongCore.Compat.PortalFileChooser.BuildRequestPathForTests(":1.42", "pcltoken");
        Assert.Equal("/org/freedesktop/portal/desktop/request/1_42/pcltoken", path);
    }
}
