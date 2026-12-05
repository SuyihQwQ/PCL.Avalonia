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
        // 测试自己推进 AniTimer，禁用渲染帧驱动，否则动画会被多推进一次
        Environment.SetEnvironmentVariable("PCL_DISABLE_RENDER_FRAMES", "1");
        // 动画引擎定时器会跨用例 tick 到已关闭窗口，测试里统一关闭
        Environment.SetEnvironmentVariable("PCL_DISABLE_ANIM_ENGINE", "1");
        var dir = Path.Combine(Path.GetTempPath(), "PCL.Tests.WorkingDir");
        Directory.CreateDirectory(dir);
        WorkingDir = dir + Path.DirectorySeparatorChar;
        // 先设置覆盖目录，再固定 PathData，避免任何测试读到家目录
        global::PCL.ModBase.WorkingDirectoryOverride = WorkingDir;
        global::PCL.ModBase.PathData = Path.Combine(dir, "PCL.Avalonia") + Path.DirectorySeparatorChar;
        Directory.CreateDirectory(global::PCL.ModBase.PathData);
    }
}
