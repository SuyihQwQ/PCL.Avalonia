// SPDX-License-Identifier: Apache-2.0
using System; using System.IO; using System.Text.RegularExpressions; using Xunit;
namespace PCL.Tests;

/// <summary>
/// 源码里写死的图片资源必须真实存在。缺少一张图会让 New MyBitmap 抛异常，
/// 在列表刷新路径上没人捕获就会直接带崩启动器。
/// </summary>
public class AssetAvailabilityTests {
    private static string RepoRoot() {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "PCL.sln"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void Referenced_image_assets_exist() {
        var root = RepoRoot();
        var imageRoot = Path.Combine(root, "PCL", "Assets", "Images");
        var pattern = new Regex("\"((?:Blocks|Heads|Icons|Skins|ReleaseTypes)/[A-Za-z0-9_.-]+\\.(?:png|jpg|jpeg|gif|webp))\"",
            RegexOptions.IgnoreCase);
        var missing = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "PCL"), "*.*", SearchOption.AllDirectories)) {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")) continue;
            if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")) continue;
            var ext = Path.GetExtension(file);
            if (ext is not (".vb" or ".cs" or ".axaml")) continue;
            var lines = File.ReadAllLines(file);
            foreach (Match m in pattern.Matches(string.Join("\n", lines))) {
                var rel = m.Groups[1].Value;
                // 用作字符串替换源的旧名字（例如 ModHelp 里修正大小写）不需要真实存在
                if (lines.Any(l => l.Contains(".Replace(") && l.Contains(rel))) continue;
                if (!File.Exists(Path.Combine(imageRoot, rel.Replace('/', Path.DirectorySeparatorChar))))
                    missing.Add($"{rel} ({Path.GetFileName(file)})");
            }
        }
        Assert.True(missing.Count == 0, "引用了不存在的图片资源：" + string.Join(", ", missing.Distinct()));
    }

    [Fact]
    public void Disabled_state_icon_is_available() {
        var icon = Path.Combine(RepoRoot(), "PCL", "Assets", "Images", "Icons", "Disabled.png");
        Assert.True(File.Exists(icon), "禁用状态图标缺失，Mod 管理页会崩溃");
    }
}
