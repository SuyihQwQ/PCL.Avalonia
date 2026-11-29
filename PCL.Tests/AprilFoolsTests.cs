// SPDX-License-Identifier: Apache-2.0
using System.Reflection;
using Avalonia; using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Threading;
using Avalonia.VisualTree; using Xunit;
namespace PCL.Tests;

public class AprilFoolsTests {
    private static readonly FieldInfo EnabledField =
        typeof(global::PCL.ModMain).GetField("_IsAprilEnabled", BindingFlags.Static | BindingFlags.NonPublic)!;

    private static void ForceEnable(bool enabled) => EnabledField.SetValue(null, CTypeBox(enabled));
    private static object? CTypeBox(bool value) => value;

    /// <summary>
    /// 开启愚人节模式后，指针靠近启动按钮时按钮必须移动（TimerFool 生效）。
    /// </summary>
    [AvaloniaFact]
    public void April_fools_button_escapes_from_pointer() {
        var oldFrmMain = global::PCL.ModMain.FrmMain;
        var oldLaunchLeft = global::PCL.ModMain.FrmLaunchLeft;
        var window = new global::PCL.FormMain { Width = 900, Height = 600 };
        var oldGiveup = global::PCL.ModMain.IsAprilGiveup;
        try {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            ForceEnable(true);
            global::PCL.ModMain.IsAprilGiveup = false;
            var frm = global::PCL.ModMain.FrmMain;
            var left = global::PCL.ModMain.FrmLaunchLeft;
            Assert.NotNull(left);
            Assert.NotNull(frm);
            // 停在启动页，并把指针放到按钮中心附近
            frm.PageChange(new global::PCL.FormMain.PageStackData { Page = global::PCL.FormMain.PageType.Launch });
            for (var i = 0; i < 40; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); }
            var button = left!.BtnLaunch;
            var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), frm!);
            Assert.True(center.HasValue);
            // 稍微偏离中心，避免指针正好在按钮中心时方向向量为零
            frm.LastMousePosition = new Point(center!.Value.X + 6, center.Value.Y + 4);
            var before = (left.AprilPosTrans.X, left.AprilPosTrans.Y);
            for (var i = 0; i < 120; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); }
            var after = (left.AprilPosTrans.X, left.AprilPosTrans.Y);
            Assert.True(Math.Abs(after.Item1 - before.Item1) + Math.Abs(after.Item2 - before.Item2) > 0.5,
                $"按钮没有移动：{before} → {after}");
        } finally {
            global::PCL.ModMain.IsAprilGiveup = oldGiveup;
            ForceEnable(false);
            window.Close();
            global::PCL.ModMain.FrmMain = oldFrmMain;
            global::PCL.ModMain.FrmLaunchLeft = oldLaunchLeft;
        }
    }

    /// <summary>
    /// 环境变量 PCL_FORCE_APRIL=1 时，任意日期都应判定为愚人节。
    /// </summary>
    [Fact]
    public void Force_env_enables_april_mode() {
        var old = Environment.GetEnvironmentVariable("PCL_FORCE_APRIL");
        try {
            Environment.SetEnvironmentVariable("PCL_FORCE_APRIL", "1");
            EnabledField.SetValue(null, null);
            Assert.True(global::PCL.ModMain.IsAprilEnabled);
        } finally {
            Environment.SetEnvironmentVariable("PCL_FORCE_APRIL", old);
            EnabledField.SetValue(null, null);
        }
    }
}
