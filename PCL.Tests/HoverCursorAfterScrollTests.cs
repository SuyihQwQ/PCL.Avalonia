// SPDX-License-Identifier: Apache-2.0
using Avalonia; using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Input;
using Avalonia.Threading; using Avalonia.VisualTree; using Xunit;
namespace PCL.Tests;

public class HoverCursorAfterScrollTests {
    /// <summary>
    /// 卡片头部可点击（鼠标变手型）；滚动后指针没动，光标必须按新的命中结果重算，
    /// 不能停留在滚动前的状态。
    /// </summary>
    [AvaloniaFact]
    public void Card_header_cursor_is_recomputed_after_scroll() {
        var content = new StackPanel();
        var card = new global::PCL.MyCard { Title = "卡片", CanSwap = true };
        var body = new Border { Height = 400 };
        card.Children.Add(body);
        content.Children.Add(card);
        for (var i = 0; i < 30; i++) content.Children.Add(new Border { Height = 60 });
        var sv = new global::PCL.MyScrollViewer { Width = 300, Height = 300, Content = content };
        var window = new Window { Width = 400, Height = 400, Content = sv };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try {
            card.SwapControl = body;
            card.IsSwapped = true; // 折叠状态：整块可见区域都是头部，可点击
            Dispatcher.UIThread.RunJobs();

            // 指针在卡片头部：卡片自身的光标应为手型（Avalonia 的 Cursor 会向下继承，
            // 因此只能由控件自己设置，不能在顶层统一设置）
            var headerPoint = card.TranslatePoint(new Point(card.Bounds.Width / 2, 20), window);
            Assert.True(headerPoint.HasValue);
            global::PCL.ModHover.RefreshAfterScroll(window, headerPoint!.Value);
            Dispatcher.UIThread.RunJobs();
            Assert.NotNull(card.Cursor);

            // 滚动后指针落到卡片之外的空白：卡片必须清掉自己的手型光标
            var blank = new Point(2, 398);
            global::PCL.ModHover.RefreshAfterScroll(window, blank);
            Dispatcher.UIThread.RunJobs();
            Assert.Null(card.Cursor);
        } finally {
            window.Close();
        }
    }
}
