// SPDX-License-Identifier: Apache-2.0
using System.Reflection;
using Xunit;
namespace PCL.Tests;

public class DataModeTests {
    /// <summary>
    /// PathConfig.ini 以可执行文件完整路径为键，记录三种模式；键里的冒号要能正确往返。
    /// </summary>
    [Fact]
    public void Path_config_roundtrip_for_three_modes() {
        var oldRoot = typeof(global::PCL.ModDataPath).GetProperty("SharedRoot")!.GetValue(null) as string;
        var temp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pcl-pathcfg-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(temp);
        try {
            // 用临时目录替换 SharedRoot 不可行（只读属性），这里直接验证真实文件行为
            global::PCL.ModDataPath.WriteEntry(global::PCL.DataMode.GlobalMode);
            Assert.Equal(global::PCL.DataMode.GlobalMode, global::PCL.ModDataPath.ReadEntry().Mode);

            global::PCL.ModDataPath.WriteEntry(global::PCL.DataMode.SingleInstance);
            Assert.Equal(global::PCL.DataMode.SingleInstance, global::PCL.ModDataPath.ReadEntry().Mode);

            var custom = System.IO.Path.Combine(temp, "data");
            global::PCL.ModDataPath.WriteEntry(global::PCL.DataMode.Custom, custom);
            var entry = global::PCL.ModDataPath.ReadEntry();
            Assert.Equal(global::PCL.DataMode.Custom, entry.Mode);
            Assert.Equal(custom, entry.CustomPath);
        } finally {
            try { System.IO.File.Delete(global::PCL.ModDataPath.ConfigPathFile); } catch { }
            try { System.IO.Directory.Delete(temp, true); } catch { }
        }
    }

    /// <summary>
    /// 数据目录模式只影响数据位置，账号等共享设置必须放在所有实例共用的配置目录里。
    /// </summary>
    [Fact]
    public void Shared_registry_folder_is_outside_data_folder() {
        Assert.Equal(global::PCL.ModDataPath.SharedRoot, global::PCL.ModBase.PathConfigFolder);
        Assert.NotEqual(global::PCL.ModBase.PathData, global::PCL.ModBase.PathConfigFolder);
        Assert.Contains("PCL.Avalonia", global::PCL.ModDataPath.SharedRoot);
        Assert.EndsWith("ConfigPath.ini", global::PCL.ModDataPath.ConfigPathFile);
    }

    [Fact]
    public void Exe_base_path_is_absolute() {
        Assert.True(System.IO.Path.IsPathRooted(global::PCL.ModDataPath.ExeBasePath));
        Assert.True(System.IO.Path.IsPathRooted(global::PCL.ModDataPath.PortableDataPath));
        Assert.True(System.IO.Path.IsPathRooted(global::PCL.ModDataPath.SystemDataPath));
        Assert.EndsWith("PCL.Avalonia" + System.IO.Path.DirectorySeparatorChar, global::PCL.ModDataPath.PortableDataPath);
    }
}
