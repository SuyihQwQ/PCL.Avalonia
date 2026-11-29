// SPDX-License-Identifier: Apache-2.0
using System.Reflection;
using Avalonia; using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Threading;
using Xunit;
namespace PCL.Tests;

public class AprilZOrderTests {
    private static readonly FieldInfo EnabledField =
        typeof(global::PCL.ModMain).GetField("_IsAprilEnabled", BindingFlags.Static | BindingFlags.NonPublic)!;

    /// <summary>
    /// 愚人节模式下令牌按钮会飞出左侧面板，左侧面板必须盖在右侧页面上方，
    /// 否则按钮会被页面挡住（用户看到“移到主页下面”）。
    /// </summary>
    [AvaloniaFact]
    public void April_mode_raises_left_panel_above_pages() {
        var oldFrmMain = global::PCL.ModMain.FrmMain;
        var oldLaunchLeft = global::PCL.ModMain.FrmLaunchLeft;
        var window = new global::PCL.FormMain { Width = 900, Height = 600 };
        var oldGiveup = global::PCL.ModMain.IsAprilGiveup;
        try {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var frm = global::PCL.ModMain.FrmMain!;
            EnabledField.SetValue(null, false);
            global::PCL.ModMain.IsAprilGiveup = true;
            frm.PageChange(new global::PCL.FormMain.PageStackData { Page = global::PCL.FormMain.PageType.Launch });
            for (var i = 0; i < 60; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); }
            Assert.True(frm.PanMainLeft.ZIndex <= 0, "非愚人节模式不应抬高左侧面板");

            EnabledField.SetValue(null, true);
            global::PCL.ModMain.IsAprilGiveup = false;
            global::PCL.ModMain.FrmLaunchLeft!.RefreshAprilZOrder();
            Dispatcher.UIThread.RunJobs();
            Assert.True(frm.PanMainLeft.ZIndex > 0, "愚人节模式应把左侧面板抬到页面之上");
        } finally {
            global::PCL.ModMain.IsAprilGiveup = oldGiveup;
            EnabledField.SetValue(null, false);
            window.Close();
            global::PCL.ModMain.FrmMain = oldFrmMain;
            global::PCL.ModMain.FrmLaunchLeft = oldLaunchLeft;
        }
    }
}
