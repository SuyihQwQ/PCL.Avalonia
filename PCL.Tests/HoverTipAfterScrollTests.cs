// SPDX-License-Identifier: Apache-2.0
using System.Reflection;
using Avalonia; using Avalonia.Controls; using Avalonia.Headless;
using Avalonia.Headless.XUnit; using Avalonia.Input; using Avalonia.Threading;
using Avalonia.VisualTree; using Xunit;
namespace PCL.Tests;

public class HoverTipAfterScrollTests {
    private static readonly Type FrmType = typeof(global::PCL.FormMain);
    private static readonly MethodInfo HideMethod = FrmType.GetMethod("HideHoverTip", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo ControlField = FrmType.GetField("HoverTipControl", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo TimerField = FrmType.GetField("HoverTipTimer", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo HidingField = FrmType.GetField("HoverTipHiding", BindingFlags.Instance | BindingFlags.NonPublic)!;

    /// <summary>
    /// 滚动时的“立即收起”必须跳过淡出动画：否则动画结束回调会把刚重新显示的提示又关掉，
    /// 表现为滚动后提示再也不出现。
    /// </summary>
    [AvaloniaFact]
    public void Immediate_hide_skips_fade_animation() {
        var window = new global::PCL.FormMain { Width = 900, Height = 600 };
        var oldFrm = global::PCL.ModMain.FrmMain;
        try {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var frm = global::PCL.ModMain.FrmMain!;
            frm.BorderToolTip.IsVisible = true;
            frm.BorderToolTip.Opacity = 1;
            HideMethod.Invoke(frm, new object[] { true });
            Assert.False(frm.BorderToolTip.IsVisible, "立即收起应立即隐藏");
            Assert.False((bool)HidingField.GetValue(frm)!, "立即收起不应留下淡出状态");
        } finally {
            window.Close();
            global::PCL.ModMain.FrmMain = oldFrm;
        }
    }

    /// <summary>
    /// 滚轮滚动后指针仍在带提示的控件上时，必须重新计时，停手后提示自动回来，无需移动鼠标。
    /// </summary>
    [AvaloniaFact]
    public void Hover_tip_is_rearmed_after_scrolling() {
        var window = new global::PCL.FormMain { Width = 900, Height = 600 };
        var oldFrm = global::PCL.ModMain.FrmMain;
        try {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var frm = global::PCL.ModMain.FrmMain!;
            frm.PageChange(new global::PCL.FormMain.PageStackData { Page = global::PCL.FormMain.PageType.Setup });
            for (var i = 0; i < 80; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); }

            var target = window.GetVisualDescendants().OfType<Control>()
                .FirstOrDefault(c => ToolTip.GetTip(c) is not null && c.Bounds.Width > 20 && c.Bounds.Height > 10);
            Assert.NotNull(target);
            var center = target!.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window);
            Assert.True(center.HasValue);
            window.MouseMove(center!.Value, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();

            window.MouseWheel(center.Value, new Vector(0, -1));
            Dispatcher.UIThread.RunJobs();

            Assert.NotNull(ControlField.GetValue(frm));
            var timer = (DispatcherTimer)TimerField.GetValue(frm)!;
            Assert.True(timer.IsEnabled, "指针仍在带提示的控件上时应重新计时，停手后提示自动恢复");
        } finally {
            window.Close();
            global::PCL.ModMain.FrmMain = oldFrm;
        }
    }
}
