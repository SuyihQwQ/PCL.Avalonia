// SPDX-License-Identifier: Apache-2.0
using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text.RegularExpressions;
using Xunit;
namespace PCL.Tests;

/// <summary>
/// 代码里读写的设置项必须在 Settings.vb 里声明过，否则运行期会抛 KeyNotFoundException
/// （界面看着正常，一操作就报错）。
/// </summary>
public class SettingsKeyCoverageTests {
    private static string RepoRoot() {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "PCL.sln"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void Every_setting_used_in_code_is_declared() {
        var root = RepoRoot();
        var settingsFile = Path.Combine(root, "PCL", "Pages", "PageSetup", "Settings.vb");
        var declared = Regex.Matches(File.ReadAllText(settingsFile), "New Setting\\(\"(\\w+)\"")
            .Select(m => m.Groups[1].Value).ToHashSet();

        // 动态拼接键名的写法（如 "Cache" & Token & "Username"）无法静态判断，这里只认纯字面量
        var pattern = new Regex("Settings\\.(?:Get|Set|SetSafe|GetSafe|HasSaved|GetDefault)\\s*(?:\\(Of\\s+[\\w\\.]+\\))?\\s*\\(\\s*\"(\\w+)\"\\s*[,)]");
        var missing = new List<string>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "PCL"), "*.vb", SearchOption.AllDirectories)) {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")) continue;
            if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")) continue;
            if (file.EndsWith("Settings.vb")) continue;
            foreach (Match m in pattern.Matches(File.ReadAllText(file))) {
                var key = m.Groups[1].Value;
                if (!declared.Contains(key)) missing.Add($"{key} ({Path.GetFileName(file)})");
            }
        }
        Assert.True(missing.Count == 0, "使用了未声明的设置项：" + string.Join(", ", missing.Distinct()));
    }
}
