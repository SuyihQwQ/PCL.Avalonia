// SPDX-License-Identifier: Apache-2.0
using System.Reflection;
using Avalonia; using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Threading;
using Xunit;
namespace PCL.Tests;

public class AprilFoolsBoundaryTests {
    private static readonly FieldInfo EnabledField =
        typeof(global::PCL.ModMain).GetField("_IsAprilEnabled", BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly FieldInfo SpeedField =
        typeof(global::PCL.ModMain).GetField("AprilSpeed", BindingFlags.Static | BindingFlags.NonPublic)!;

    private static void ForceEnable(bool enabled) => EnabledField.SetValue(null, enabled);
    private static Vector GetSpeed() => (Vector)SpeedField.GetValue(null)!;
    private static void SetSpeed(Vector value) => SpeedField.SetValue(null, value);

    /// <summary>
    /// 指针停在远处时，按钮速度必须被阻尼到 0（原版用 Static 变量保存速度，
    /// 移植时漏了写回，速度会被边界回弹不断累加，按钮再也停不下来）。
    /// </summary>
    [AvaloniaFact]
    public void April_button_speed_decays_when_pointer_is_far() {
        var window = new global::PCL.FormMain { Width = 900, Height = 600 };
        var oldGiveup = global::PCL.ModMain.IsAprilGiveup;
        var oldSpeed = GetSpeed();
        try {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            ForceEnable(true);
            global::PCL.ModMain.IsAprilGiveup = false;
            var frm = global::PCL.ModMain.FrmMain!;
            var left = global::PCL.ModMain.FrmLaunchLeft!;
            frm.PageChange(new global::PCL.FormMain.PageStackData { Page = global::PCL.FormMain.PageType.Launch });
            for (var i = 0; i < 60; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); }

            // 指针放在窗口左上角（远离启动按钮），并给按钮一个很大的初速度
            frm.LastMousePosition = new Point(5, 5);
            SetSpeed(new Vector(60, 45));
            for (var i = 0; i < 120; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); }

            var speed = GetSpeed().Length;
            Assert.True(speed < 1, $"指针静止时按钮速度没有衰减到 0：{speed:0.0}px/帧");
            Assert.NotNull(left);
        } finally {
            global::PCL.ModMain.IsAprilGiveup = oldGiveup;
            SetSpeed(oldSpeed);
            ForceEnable(false);
            window.Close();
        }
    }
}
