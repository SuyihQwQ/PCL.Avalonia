// SPDX-License-Identifier: Apache-2.0
using System.Runtime.CompilerServices;

namespace PCL.Tests;

/// <summary>
/// 测试环境隔离：默认数据文件夹现在位于用户家目录，测试必须改用临时目录，
/// 否则会读写真实的 ~/PCL.Avalonia 与 ~/.minecraft。
/// </summary>
internal static class TestBootstrap {

    internal static string WorkingDir { get; private set; } = "";

    [ModuleInitializer]
    internal static void Init() {
        var dir = Path.Combine(Path.GetTempPath(), "PCL.Tests.WorkingDir");
        Directory.CreateDirectory(dir);
        WorkingDir = dir + Path.DirectorySeparatorChar;
        // 先设置覆盖目录，再固定 PathData，避免任何测试读到家目录
        global::PCL.ModBase.WorkingDirectoryOverride = WorkingDir;
        global::PCL.ModBase.PathData = Path.Combine(dir, "PCL.Avalonia") + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(global::PCL.ModBase.PathData);
    }
}
