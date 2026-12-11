// SPDX-License-Identifier: Apache-2.0
using Avalonia.Headless.XUnit; using Avalonia.Threading; using Xunit;
namespace PCL.Tests;

/// <summary>启动器进入后台（隐藏/最小化）时应挂起动画引擎并整理内存。</summary>
public class LauncherBackgroundTests {
    [AvaloniaFact]
    public void Animation_engine_suspends_and_resumes() {
        var before = global::PCL.ModAnimation.AniIsSuspended;
        try {
            global::PCL.ModAnimation.AniSuspend();
            Dispatcher.UIThread.RunJobs();
            Assert.True(global::PCL.ModAnimation.AniIsSuspended, "挂起后状态应为已挂起");

            global::PCL.ModAnimation.AniResume();
            Dispatcher.UIThread.RunJobs();
            Assert.False(global::PCL.ModAnimation.AniIsSuspended, "恢复后状态应为未挂起");
        } finally {
            if (!before) global::PCL.ModAnimation.AniResume();
        }
    }

    [AvaloniaFact]
    public void Background_notification_does_not_throw() {
        try {
            global::PCL.ModMemory.NotifyVisibilityChanged(false);
            Dispatcher.UIThread.RunJobs();
            global::PCL.ModMemory.NotifyVisibilityChanged(true);
            Dispatcher.UIThread.RunJobs();
        } finally {
            global::PCL.ModMemory.NotifyVisibilityChanged(true);
        }
    }

    [AvaloniaFact]
    public void Forced_trim_runs_even_when_throttled() {
        // 连续两次强制整理都不应抛异常（节流被绕过）
        global::PCL.ModMemory.TrimIdle("测试整理一", Force: true);
        global::PCL.ModMemory.TrimIdle("测试整理二", Force: true);
    }
}
