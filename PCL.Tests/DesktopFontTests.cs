// SPDX-License-Identifier: Apache-2.0
using Xunit;
namespace PCL.Tests;
public class DesktopFontTests {
    [Fact]
    public void Reads_kde_font_when_available() {
        if (!OperatingSystem.IsLinux()) return;
        var cfg = Path.Combine(Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config"), "kdeglobals");
        if (!File.Exists(cfg)) return;
        var desktop = Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "";
        if (!desktop.Contains("KDE", StringComparison.OrdinalIgnoreCase)) return;
        var family = global::PCL.FontConfig.GetSystemFamily();
        Assert.Contains("汉仪跑男体", family);
    }
}
