// SPDX-License-Identifier: Apache-2.0
using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Threading; using Xunit;
namespace PCL.Tests;

/// <summary>
/// 挂起动画引擎前必须把进行中的动画推进到结束状态。
/// 否则隐藏期间动画停在半途，提示框不会消失，窗口重新出现时才"补播"，看起来像提示迟到。
/// </summary>
public class AnimationSuspendFlushTests {
    [AvaloniaFact]
    public void Suspending_finishes_pending_animations() {
        var panel = new StackPanel();
        var target = new Border { Opacity = 0, Height = 10 };
        panel.Children.Add(target);
        var window = new Window { Width = 300, Height = 200, Content = panel };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var removed = false;
        global::PCL.ModAnimation.AniStart(new global::PCL.ModAnimation.AniData[] {
            global::PCL.ModAnimation.AaOpacity(target, 1, 5000),
            global::PCL.ModAnimation.AaCode(() => { removed = true; }, 5000)
        }, "Test Suspend Flush");

        try {
            Assert.True(global::PCL.ModAnimation.AniGroups.ContainsKey("Test Suspend Flush"));

            global::PCL.ModAnimation.AniSuspend();
            Dispatcher.UIThread.RunJobs();

            // 挂起时应当已经跑完：透明度到位、结束回调执行、动画组清空
            Assert.Equal(1d, target.Opacity, 3);
            Assert.True(removed, "挂起时结束回调没有执行，说明动画被冻在半途");
            Assert.False(global::PCL.ModAnimation.AniGroups.ContainsKey("Test Suspend Flush"));
        } finally {
            global::PCL.ModAnimation.AniResume();
            window.Close();
        }
    }
}
