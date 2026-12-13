// SPDX-License-Identifier: Apache-2.0
using System.Collections.Generic; using System.IO; using System.Linq; using Xunit;
namespace PCL.Tests;

/// <summary>
/// 模拟导出时的文件筛选：用真实的临时目录 + 真实的规则集，
/// 验证「哪些文件会被放进整合包」。这是「导出为空」的直接回归测试。
/// </summary>
public class ExportCollectionTests {
    // 取自 PageInstanceExport.axaml 里默认勾选项的规则，经 StandardizeLines 处理后的形式
    private static readonly string[] Rules = [
        "options.txt", "configureddefaults\\*",
        "mods\\*", "!mods\\*.disabled", "!mods\\*.old", "!mods\\.connector\\*", "coremods\\*", "lib\\*",
        "config\\*", "!config\\jei\\world\\*", "!config\\spark\\*", "config\\spark\\config.json",
        "defaultconfigs\\*", "scripts\\*", "datapacks\\*",
        "!*.log", "!*.dat_old", "!hmclversion.cfg", "!log4j2.xml"
    ];

    private static List<string> Collect(string root) {
        var indie = PathUtilsForTest(root);
        var kept = new List<string>();
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)) {
            var relative = global::PCL.PageInstanceExport.GetExportRelativePath(file, indie);
            if (global::PCL.PageInstanceExport.IsPathExported(relative, Rules)) kept.Add(relative.Replace('\\', '/'));
        }
        kept.Sort();
        return kept;
    }

    private static string PathUtilsForTest(string dir) =>
        global::MeloongCore.PathUtils.AddSlashSuffix(global::MeloongCore.PathUtils.ForApi(dir));

    [Fact]
    public void Typical_instance_keeps_mods_configs_and_options() {
        var root = Directory.CreateTempSubdirectory("pcl-export-").FullName;
        try {
            void Touch(string rel) {
                var full = Path.Combine(root, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                File.WriteAllText(full, "x");
            }
            Touch("mods/jei.jar");
            Touch("mods/disabled.jar.disabled");
            Touch("mods/old.jar.old");
            Touch("config/jei/jei.cfg");
            Touch("config/jei/world/world.dat");
            Touch("config/spark/config.json");
            Touch("config/spark/spark.log");
            Touch("options.txt");
            Touch("logs/latest.log");
            Touch("crash-reports/crash.txt");
            Touch("saves/world/level.dat");
            Touch("resourcepacks/pack.zip");

            var kept = Collect(root);

            Assert.Contains("mods/jei.jar", kept);
            Assert.DoesNotContain("mods/disabled.jar.disabled", kept);
            Assert.DoesNotContain("mods/old.jar.old", kept);
            Assert.Contains("config/jei/jei.cfg", kept);
            Assert.DoesNotContain("config/jei/world/world.dat", kept);
            Assert.Contains("config/spark/config.json", kept);
            Assert.Contains("options.txt", kept);
            Assert.DoesNotContain("logs/latest.log", kept);
            Assert.DoesNotContain("saves/world/level.dat", kept);
            Assert.DoesNotContain("resourcepacks/pack.zip", kept);
        } finally {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Collection_is_not_empty_for_a_minimal_instance() {
        var root = Directory.CreateTempSubdirectory("pcl-export-min-").FullName;
        try {
            Directory.CreateDirectory(Path.Combine(root, "mods"));
            File.WriteAllText(Path.Combine(root, "mods", "a.jar"), "x");
            var kept = Collect(root);
            Assert.NotEmpty(kept);
        } finally {
            Directory.Delete(root, true);
        }
    }
}
