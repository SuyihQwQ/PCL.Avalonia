// SPDX-License-Identifier: Apache-2.0
using System.IO; using Xunit;
namespace PCL.Tests;

/// <summary>整合包内相对路径必须与平台分隔符无关，否则 Linux 上会把绝对路径写进 mrpack。</summary>
public class ExportPathTests {
    [Fact]
    public void Windows_style_paths_are_relativized() {
        var overrides = @"C:\temp\pack\modpack\overrides\";
        var full = @"C:\temp\pack\modpack\overrides\mods\jei.jar";
        Assert.Equal("mods/jei.jar", global::PCL.PageInstanceExport.GetModpackRelativePath(full, overrides));
    }

    [Fact]
    public void Unix_style_paths_are_relativized() {
        var overrides = "/tmp/pack/modpack/overrides/";
        var full = "/tmp/pack/modpack/overrides/mods/jei.jar";
        Assert.Equal("mods/jei.jar", global::PCL.PageInstanceExport.GetModpackRelativePath(full, overrides));
    }

    [Fact]
    public void Mixed_separators_are_relativized() {
        // 移植版拼路径时习惯用 \，而 FileInfo.FullName 在 Linux 上是 /，两者混用时也必须能对上
        var overrides = "/tmp/pack/modpack\\overrides\\";
        var full = "/tmp/pack/modpack/overrides/mods/jei.jar";
        Assert.Equal("mods/jei.jar", global::PCL.PageInstanceExport.GetModpackRelativePath(full, overrides));
    }

    [Fact]
    public void Unrelated_path_falls_back_to_file_name() {
        var overrides = "/tmp/pack/modpack/overrides/";
        var full = "/somewhere/else/jei.jar";
        Assert.Equal("jei.jar", global::PCL.PageInstanceExport.GetModpackRelativePath(full, overrides));
    }
}

/// <summary>导出规则匹配：Linux 上路径分隔符不同也必须能命中 mods\* 这类规则。</summary>
public class ExportRuleMatchTests {
    // StandardizeLines 处理后的规则形式：/ 换成 \，文件夹补 *
    private static readonly string[] Rules = [
        "mods\\", "mods\\*", "!mods\\*.disabled", "!mods\\*.old",
        "config\\*", "!*.log"
    ];

    [Fact]
    public void Unix_path_is_relativized_with_backslashes() {
        var relative = global::PCL.PageInstanceExport.GetExportRelativePath(
            "/home/kyle/.minecraft/versions/KSNClient2/mods/jei.jar",
            "/home/kyle/.minecraft/versions/KSNClient2/");
        Assert.Equal(@"mods\jei.jar", relative);
    }

    [Fact]
    public void Mod_file_is_exported() {
        Assert.True(global::PCL.PageInstanceExport.IsPathExported(@"mods\jei.jar", Rules));
    }

    [Fact]
    public void Disabled_mod_is_excluded() {
        Assert.False(global::PCL.PageInstanceExport.IsPathExported(@"mods\jei.jar.disabled", Rules));
    }

    [Fact]
    public void Log_file_is_excluded() {
        Assert.False(global::PCL.PageInstanceExport.IsPathExported(@"logs\latest.log", Rules));
    }

    [Fact]
    public void Config_file_is_exported() {
        Assert.True(global::PCL.PageInstanceExport.IsPathExported(@"config\jei\jei.cfg", Rules));
    }
}
