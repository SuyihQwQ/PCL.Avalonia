// SPDX-License-Identifier: Apache-2.0
using System.Reflection;
using Xunit;

namespace PCL.Tests;

public class PortablePathTests {

    [Fact]
    public void Data_folder_is_next_to_writable_program_folder() {
        var expected = global::PCL.ModBase.GetWritableBasePath() + "PCL.Avalonia" + System.IO.Path.DirectorySeparatorChar;
        Assert.Equal(expected, global::PCL.ModBase.GetDefaultPathData());
    }

    [Fact]
    public void Default_minecraft_folder_is_under_writable_program_folder() {
        var expected = System.IO.Path.Combine(
            global::PCL.ModBase.GetWritableBasePath(), ".minecraft") + System.IO.Path.DirectorySeparatorChar;
        Assert.Equal(expected, global::PCL.ModMinecraft.McDefaultFolder);
    }

    [Fact]
    public void Linux_registry_values_are_stored_in_user_config_folder() {
        if (OperatingSystem.IsWindows()) return;
        // 账号等设置要与原版注册表语义一致：所有实例共用，因此放在用户配置目录而不是数据文件夹
        Assert.Equal(global::PCL.ModDataPath.SharedRoot, global::PCL.ModBase.PathConfigFolder);
        Assert.Equal(System.IO.Path.Combine(global::PCL.ModDataPath.SharedRoot, "Registry.ini"), global::PCL.ModBase.PathRegistryIni);
        // 数据文件夹仍跟随可写基础目录（默认家目录，测试中被覆盖为临时目录）
        Assert.StartsWith(global::PCL.ModBase.GetWritableBasePath(), global::PCL.ModBase.PathData);
    }

    [Fact]
    public void Default_data_and_minecraft_folders_live_in_home() {
        var home = global::PCL.ModPlatform.HomePath;
        Assert.True(System.IO.Path.IsPathRooted(home));
        Assert.StartsWith(home, global::PCL.ModPlatform.DefaultDataRoot);
        Assert.StartsWith(home, global::PCL.ModPlatform.DefaultMinecraftRoot);
        Assert.EndsWith("PCL.Avalonia" + System.IO.Path.DirectorySeparatorChar, global::PCL.ModPlatform.DefaultDataRoot);
        Assert.EndsWith(".minecraft" + System.IO.Path.DirectorySeparatorChar, global::PCL.ModPlatform.DefaultMinecraftRoot);
        // 系统模式的数据目录固定在家目录，便携模式由 PathConfig.ini 决定
        Assert.Equal(global::PCL.ModPlatform.DefaultDataRoot, global::PCL.ModDataPath.SystemDataPath);
    }

    [Fact]
    public void Working_dir_override_still_wins_over_home() {
        var original = global::PCL.ModBase.WorkingDirectoryOverride;
        var temp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "PCL-WD-" + Guid.NewGuid().ToString("N")) + System.IO.Path.DirectorySeparatorChar;
        try {
            global::PCL.ModBase.WorkingDirectoryOverride = temp;
            Assert.Equal(temp, global::PCL.ModBase.GetWritableBasePath());
            Assert.Equal(System.IO.Path.Combine(temp, "PCL.Avalonia") + System.IO.Path.DirectorySeparatorChar, global::PCL.ModBase.GetDefaultPathData());
        } finally {
            global::PCL.ModBase.WorkingDirectoryOverride = original;
        }
    }

    [Fact]
    public void Empty_folder_selection_targets_minecraft_and_writes_pcl_ini_there() {
        var temp = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), "PCL-Select-" + Guid.NewGuid().ToString("N"));
        var cacheField = typeof(global::PCL.ModMinecraft).GetField(
            "_McFolderSelected", BindingFlags.Static | BindingFlags.NonPublic)!;
        var originalCache = cacheField.GetValue(null);
        var originalOverride = global::PCL.ModBase.WorkingDirectoryOverride;
        var originalSetting = global::PCL.Settings.Get<string>("LaunchFolderSelect");
        try {
            global::PCL.ModBase.WorkingDirectoryOverride = temp + System.IO.Path.DirectorySeparatorChar;
            global::PCL.ModMinecraft.McFolderSelected = "";
            var folder = global::PCL.ModMinecraft.McFolderSelected;
            Assert.Equal(global::PCL.ModMinecraft.McDefaultFolder, folder);
            Assert.EndsWith(".minecraft" + System.IO.Path.DirectorySeparatorChar, folder);

            Directory.CreateDirectory(folder);
            global::PCL.ModBase.WriteIni(folder + "PCL.ini", "Version", "TestVersion");
            var iniFile = System.IO.Path.Combine(folder, "PCL.ini");
            Assert.True(File.Exists(iniFile), $"PCL.ini 未写入 .minecraft：{iniFile}");
            Assert.Contains("Version:TestVersion", File.ReadAllText(iniFile));
            global::PCL.ModBase.IniClearCache(iniFile);
        } finally {
            cacheField.SetValue(null, originalCache);
            global::PCL.ModBase.WorkingDirectoryOverride = originalOverride;
            global::PCL.Settings.Set("LaunchFolderSelect", originalSetting);
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
        }
    }
}
