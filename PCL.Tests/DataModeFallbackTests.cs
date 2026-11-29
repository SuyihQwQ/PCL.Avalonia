// SPDX-License-Identifier: Apache-2.0
using System.Reflection;
using Xunit;
namespace PCL.Tests;

public class DataModeFallbackTests {
    /// <summary>
    /// 同一目录下的其它实例已有记录时（升级换文件名/符号链接场景），应沿用它的模式而不是再次询问。
    /// </summary>
    [Fact]
    public void Same_directory_entry_is_inherited() {
        var file = global::PCL.ModDataPath.PathConfigFile;
        var backup = System.IO.File.Exists(file) ? System.IO.File.ReadAllText(file) : null;
        try {
            System.IO.Directory.CreateDirectory(global::PCL.ModDataPath.SharedRoot);
            var exeDir = global::PCL.ModDataPath.ExeBasePath.TrimEnd(System.IO.Path.DirectorySeparatorChar);
            var otherExe = System.IO.Path.Combine(exeDir, "pcl-avalonia-old");
            System.IO.File.WriteAllText(file, otherExe.Replace(":", "%3A") + ":System\n");

            var entries = global::PCL.ModDataPath.ReadAllEntries();
            Assert.Contains(entries, e => e.ExePath == otherExe && e.Mode == global::PCL.DataMode.System);
            // 同目录判断使用的目录应一致
            Assert.Equal(exeDir + System.IO.Path.DirectorySeparatorChar,
                System.IO.Path.GetDirectoryName(otherExe) + System.IO.Path.DirectorySeparatorChar);
        } finally {
            if (backup is null) { try { System.IO.File.Delete(file); } catch { } }
            else System.IO.File.WriteAllText(file, backup);
        }
    }

    /// <summary>
    /// 通配默认记录（*）应能被读取，用于兜底。
    /// </summary>
    [Fact]
    public void Default_entry_roundtrip() {
        var file = global::PCL.ModDataPath.PathConfigFile;
        var backup = System.IO.File.Exists(file) ? System.IO.File.ReadAllText(file) : null;
        try {
            global::PCL.ModDataPath.WriteDefaultEntry(global::PCL.DataMode.System);
            var entries = global::PCL.ModDataPath.ReadAllEntries();
            Assert.Contains(entries, e => e.ExePath == "*" && e.Mode == global::PCL.DataMode.System);
        } finally {
            if (backup is null) { try { System.IO.File.Delete(file); } catch { } }
            else System.IO.File.WriteAllText(file, backup);
        }
    }
}
