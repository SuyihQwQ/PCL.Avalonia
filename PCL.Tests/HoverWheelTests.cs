// SPDX-License-Identifier: Apache-2.0
using Avalonia; using Avalonia.Controls; using Avalonia.Headless; using Avalonia.Headless.XUnit;
using Avalonia.Input; using Avalonia.Threading; using Avalonia.VisualTree; using Xunit;
namespace PCL.Tests;

public class HoverWheelTests {
    /// <summary>
    /// 滚动后必须按真实指针位置刷新悬停状态：指针下的控件高亮，其余控件取消高亮
    /// （macOS 等平台滚动滚轮不会自动重算指针悬停）。
    /// </summary>
    [AvaloniaFact]
    public void Scroll_refreshes_hover_state_by_pointer_position() {
        var stack = new StackPanel { Spacing = 4 };
        for (var i = 0; i < 20; i++) stack.Children.Add(new global::PCL.MyListItem { Title = "行 " + i, Height = 42 });
        var sv = new ScrollViewer { Content = stack, Height = 180, Width = 300 };
        var window = new Window { Width = 340, Height = 220, Content = sv };
        window.Show(); Dispatcher.UIThread.RunJobs();
        try {
            var items = stack.Children.Cast<global::PCL.MyListItem>().ToList();
            var pointer = new Point(150, 60);

            // 断言：刷新后只有命中测试命中的那一行处于悬停状态
            void AssertOnlyHitIsHovered() {
                global::PCL.ModHover.RefreshAfterScroll(window, pointer);
                Dispatcher.UIThread.RunJobs();
                var hit = window.InputHitTest(pointer) as Visual;
                foreach (var item in items) {
                    var expected = hit is not null && (hit == item || item.IsVisualAncestorOf(hit));
                    Assert.Equal(expected, item.EffectiveHover);
                }
            }

            window.MouseMove(pointer, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            AssertOnlyHitIsHovered();

            // 滚动到别的位置后，悬停状态必须跟着更新
            sv.Offset = new Vector(0, 150);
            Dispatcher.UIThread.RunJobs();
            AssertOnlyHitIsHovered();

            sv.Offset = new Vector(0, 0);
            Dispatcher.UIThread.RunJobs();
            AssertOnlyHitIsHovered();
        } finally {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Refresh_after_scroll_is_idempotent() {
        var list = new global::PCL.MyListItem { Title = "行", Height = 42 };
        var window = new Window { Width = 200, Height = 100, Content = list };
        window.Show(); Dispatcher.UIThread.RunJobs();
        try {
            var p = list.TranslatePoint(new Point(20, 20), window)!.Value;
            global::PCL.ModHover.RefreshAfterScroll(window, p);
            global::PCL.ModHover.RefreshAfterScroll(window, p);
            global::PCL.ModHover.RefreshAfterScroll(window, new Point(-10, -10));
            Dispatcher.UIThread.RunJobs();
            Assert.False(list.EffectiveHover);
        } finally {
            window.Close();
        }
    }
}
