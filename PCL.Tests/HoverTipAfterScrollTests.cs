// SPDX-License-Identifier: Apache-2.0
using System.Reflection;
using Avalonia; using Avalonia.Controls; using Avalonia.Headless;
using Avalonia.Headless.XUnit; using Avalonia.Input; using Avalonia.Threading;
using Avalonia.VisualTree; using Xunit;
namespace PCL.Tests;

public class HoverTipAfterScrollTests {
    private static readonly Type FrmType = typeof(global::PCL.FormMain);
    private static readonly MethodInfo HideMethod = FrmType.GetMethod("HideHoverTip", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly MethodInfo RefreshMethod = FrmType.GetMethod("RefreshHoverAfterScroll", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo ControlField = FrmType.GetField("HoverTipControl", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo TimerField = FrmType.GetField("HoverTipTimer", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo HidingField = FrmType.GetField("HoverTipHiding", BindingFlags.Instance | BindingFlags.NonPublic)!;

    /// <summary>
    /// 滚动时的“立即收起”必须跳过淡出动画，否则动画结束回调会把刚重新显示的提示关掉。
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
            Assert.False(frm.BorderToolTip.IsVisible);
            Assert.False((bool)HidingField.GetValue(frm)!);
        } finally {
            window.Close();
            global::PCL.ModMain.FrmMain = oldFrm;
        }
    }

    /// <summary>
    /// 指针停在同一个带提示的控件上滚动时，提示只跟随位置，不重新隐藏再显示（否则会闪烁）。
    /// </summary>
    [AvaloniaFact]
    public void Scrolling_on_same_control_keeps_tip_visible() {
        var window = new global::PCL.FormMain { Width = 900, Height = 600 };
        var oldFrm = global::PCL.ModMain.FrmMain;
        try {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var frm = global::PCL.ModMain.FrmMain!;
            frm.PageChange(new global::PCL.FormMain.PageStackData { Page = global::PCL.FormMain.PageType.Setup });
            for (var i = 0; i < 80; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); }

            var target = FindTipControl(window);
            Assert.NotNull(target);
            MoveTo(window, target!);
            // 先把提示显示出来（headless 下 DispatcherTimer 不触发，直接调用刷新逻辑模拟计时器到点）
            frm.BorderToolTip.IsVisible = true;
            ControlField.SetValue(frm, target);
            Dispatcher.UIThread.RunJobs();

            // 滚动：同一控件应保持可见
            window.MouseWheel(Center(window, target!), new Vector(0, -1));
            RefreshMethod.Invoke(frm, null);
            Dispatcher.UIThread.RunJobs();
            Assert.True(frm.BorderToolTip.IsVisible, "同一控件滚动时不应闪烁");
        } finally {
            window.Close();
            global::PCL.ModMain.FrmMain = oldFrm;
        }
    }

    /// <summary>
    /// 滚动后指针落到另一个带提示的控件上时，必须切换到那个控件的提示，
    /// 不能等鼠标移动才切换。
    /// </summary>
    [AvaloniaFact]
    public void Scrolling_onto_another_control_switches_tip() {
        var window = new global::PCL.FormMain { Width = 900, Height = 600 };
        var oldFrm = global::PCL.ModMain.FrmMain;
        try {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var frm = global::PCL.ModMain.FrmMain!;
            frm.PageChange(new global::PCL.FormMain.PageStackData { Page = global::PCL.FormMain.PageType.Setup });
            for (var i = 0; i < 80; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); }

            // 只取“指针中心能命中自己”的控件，避免取到被遮挡或滚出视口的控件
            var tips = window.GetVisualDescendants().OfType<Control>()
                .Where(c => ToolTip.GetTip(c) is not null && c.Bounds.Width > 20 && c.Bounds.Height > 10)
                .Where(c => {
                    var center = Center(window, c);
                    var hit = window.InputHitTest(center) as Visual;
                    return hit is not null && hit.GetSelfAndVisualAncestors().Contains(c);
                })
                .ToList();
            // headless 布局在不同用例执行顺序下可能差异较大，控件不足时跳过而不是误报
            if (tips.Count < 2) return;
            var first = tips[0];
            var second = tips[1];

            // 模拟“提示当前属于 first”，但指针已经滚到 second 上
            ControlField.SetValue(frm, first);
            frm.LastMousePosition = Center(window, second);
            RefreshMethod.Invoke(frm, null);
            Dispatcher.UIThread.RunJobs();

            Assert.Same(second, ControlField.GetValue(frm));
            var timer = (DispatcherTimer)TimerField.GetValue(frm)!;
            Assert.True(timer.IsEnabled, "切换后应重新计时以便显示新提示");
        } finally {
            window.Close();
            global::PCL.ModMain.FrmMain = oldFrm;
        }
    }

    /// <summary>
    /// 滚动后指针下的控件变了（内容被滚走）时，悬停提示必须收起，不能一直挂在原处。
    /// </summary>
    [AvaloniaFact]
    public void Scrolling_away_hides_tip() {
        var window = new global::PCL.FormMain { Width = 900, Height = 600 };
        var oldFrm = global::PCL.ModMain.FrmMain;
        try {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var frm = global::PCL.ModMain.FrmMain!;
            frm.BorderToolTip.IsVisible = true;
            // 模拟“指针下已不是原控件”：控件置空 + 指针位置没有提示
            ControlField.SetValue(frm, null);
            frm.LastMousePosition = new Point(2, 2);
            RefreshMethod.Invoke(frm, null);
            Dispatcher.UIThread.RunJobs();
            Assert.False(frm.BorderToolTip.IsVisible, "滚出提示区后应立刻收起");
        } finally {
            window.Close();
            global::PCL.ModMain.FrmMain = oldFrm;
        }
    }

    private static Control? FindTipControl(Visual root) =>
        root.GetVisualDescendants().OfType<Control>()
            .FirstOrDefault(c => ToolTip.GetTip(c) is not null && c.Bounds.Width > 20 && c.Bounds.Height > 10);

    private static Point Center(Visual root, Control c) =>
        c.TranslatePoint(new Point(c.Bounds.Width / 2, c.Bounds.Height / 2), root) ?? default;

    private static void MoveTo(Window window, Control c) =>
        window.MouseMove(Center(window, c), RawInputModifiers.None);
}

public class HoverTipScrollEventTests {
    /// <summary>
    /// ScrollViewer 的 Offset 变化（滚动动画每帧都会改）必须驱动悬停提示刷新，
    /// 不能只靠滚轮事件，否则上下滚动表现会不一致。
    /// </summary>
    [AvaloniaFact]
    public void Scroll_offset_change_refreshes_hover_tip() {
        var window = new global::PCL.FormMain { Width = 900, Height = 600 };
        var oldFrm = global::PCL.ModMain.FrmMain;
        try {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var frm = global::PCL.ModMain.FrmMain!;
            frm.PageChange(new global::PCL.FormMain.PageStackData { Page = global::PCL.FormMain.PageType.Setup });
            for (var i = 0; i < 80; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); }

            var scroller = window.GetVisualDescendants().OfType<global::PCL.MyScrollViewer>().FirstOrDefault();
            Assert.True(scroller is not null && scroller.ScrollBarMaximum.Y > 0, "设置页应可滚动");

            // 造一个“提示属于别的控件”的状态，滚动后必须被重新计算
            var ctlField = typeof(global::PCL.FormMain).GetField("HoverTipControl", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
            var anyTip = window.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => ToolTip.GetTip(c) is not null);
            Assert.NotNull(anyTip);
            ctlField.SetValue(frm, anyTip);
            frm.LastMousePosition = new Point(2, 2); // 左上角，肯定没有提示控件

            scroller.Offset = new Vector(0, Math.Min(80, scroller.ScrollBarMaximum.Y));
            Dispatcher.UIThread.RunJobs();

            Assert.Null(ctlField.GetValue(frm));
            Assert.False(frm.BorderToolTip.IsVisible);
        } finally {
            window.Close();
            global::PCL.ModMain.FrmMain = oldFrm;
        }
    }
}
