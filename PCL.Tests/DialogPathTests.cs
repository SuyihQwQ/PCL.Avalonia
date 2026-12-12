// SPDX-License-Identifier: Apache-2.0
using System.IO; using System.Linq; using Xunit;
namespace PCL.Tests;

/// <summary>文件弹窗的起始目录与类型过滤必须正确。</summary>
public class DialogPathTests {
    [Fact]
    public void File_path_is_converted_to_its_directory() {
        var file = Path.Combine(Path.GetTempPath(), "pcl-dialog-test", "export_config.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "x");
        try {
            var dir = global::MeloongCore.Compat.Dialogs.NormalizeStartDirectory(file);
            Assert.Equal(Path.GetDirectoryName(file), dir);
        } finally {
            Directory.Delete(Path.GetDirectoryName(file)!, true);
        }
    }

    [Fact]
    public void Missing_directory_falls_back_to_null() {
        Assert.Null(global::MeloongCore.Compat.Dialogs.NormalizeStartDirectory("/definitely/not/here/pcl"));
    }

    [Fact]
    public void Empty_input_is_null() {
        Assert.Null(global::MeloongCore.Compat.Dialogs.NormalizeStartDirectory(null));
        Assert.Null(global::MeloongCore.Compat.Dialogs.NormalizeStartDirectory("   "));
    }

    [Fact]
    public void Existing_directory_is_kept() {
        var dir = Path.GetTempPath();
        Assert.Equal(dir.TrimEnd(Path.DirectorySeparatorChar),
            global::MeloongCore.Compat.Dialogs.NormalizeStartDirectory(dir)!.TrimEnd(Path.DirectorySeparatorChar));
    }
}
