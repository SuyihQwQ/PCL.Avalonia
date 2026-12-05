// SPDX-License-Identifier: Apache-2.0
using Xunit;
namespace PCL.Tests;

public class DataModeFallbackTests {
    /// <summary>
    /// PathConfig 以“启动器所在文件夹”为键，替换可执行文件后仍应沿用同一条记录。
    /// </summary>
    [Fact]
    public void Entry_key_is_the_launcher_folder() {
        var file = global::PCL.ModDataPath.ConfigPathFile;
        var backup = System.IO.File.Exists(file) ? System.IO.File.ReadAllText(file) : null;
        try {
            global::PCL.ModDataPath.WriteEntry(global::PCL.DataMode.GlobalMode);
            var key = global::PCL.ModDataPath.EntryKey;
            Assert.False(string.IsNullOrWhiteSpace(key));
            Assert.Equal(global::PCL.ModDataPath.ExeBasePath.TrimEnd(System.IO.Path.DirectorySeparatorChar), key);
            var content = System.IO.File.ReadAllText(file);
            Assert.Contains(key.Replace(":", "%3A"), content);
            Assert.Equal(global::PCL.DataMode.GlobalMode, global::PCL.ModDataPath.ReadEntry().Mode);
        } finally {
            if (backup is null) { try { System.IO.File.Delete(file); } catch { } }
            else System.IO.File.WriteAllText(file, backup);
        }
    }
}
