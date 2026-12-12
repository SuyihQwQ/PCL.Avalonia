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
