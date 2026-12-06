// SPDX-License-Identifier: Apache-2.0
using Avalonia; using Avalonia.Controls; using Avalonia.Headless; using Avalonia.Headless.XUnit;
using Avalonia.Threading; using Xunit;
namespace PCL.Tests;

/// <summary>
/// 启动器卡片布局回归：行间距、图标不重叠、输入框与下拉框右边界对齐。
/// </summary>
public class RenderLauncherCardTests {
    [AvaloniaFact]
    public void Launcher_card_rows_do_not_overlap() {
        var page = new global::PCL.PageSetupSystem();
        var window = new Window { Width = 900, Height = 900, Content = page };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        for (var i = 0; i < 20; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); }

        try {
            var update = page.ComboUpdateMode;
            var channel = page.ComboUpdateChannel;
            var check = page.BtnUpdateCheck;
            var notice = page.ComboNoticeLevel;
            var dataRadio = page.RadioDataModeSystem;
            var cache = page.TextSystemCache;

            // 检查更新按钮不能和下拉框重叠
            var updateBox = update.TranslatePoint(new Point(update.Bounds.Width, 0), page)!.Value;
            var checkPos = check.TranslatePoint(new Point(0, 0), page)!.Value;
            Assert.True(checkPos.X >= updateBox.X - 0.5, $"检查更新按钮与下拉框重叠（{checkPos.X} < {updateBox.X}）");

            // 公告行要在更新行下方、数据目录上方，且彼此留出间距
            var updateBottom = update.TranslatePoint(new Point(0, update.Bounds.Height), page)!.Value.Y;
            var noticeTop = notice.TranslatePoint(new Point(0, 0), page)!.Value.Y;
            var dataTop = dataRadio.TranslatePoint(new Point(0, 0), page)!.Value.Y;
            var noticeBottom = notice.TranslatePoint(new Point(0, notice.Bounds.Height), page)!.Value.Y;
            Assert.True(noticeTop - updateBottom > 4, $"更新与公告之间没有间隙（{noticeTop - updateBottom:F1}px）");
            Assert.True(dataTop - noticeBottom > 4, $"公告与数据目录之间没有间隙（{dataTop - noticeBottom:F1}px）");

            // 缓存输入框与公告下拉框右边界对齐
            var cacheRight = cache.TranslatePoint(new Point(cache.Bounds.Width, 0), page)!.Value.X;
            var noticeRight = notice.TranslatePoint(new Point(notice.Bounds.Width, 0), page)!.Value.X;
            Assert.True(Math.Abs(cacheRight - noticeRight) < 2, $"输入框 {cacheRight} 与下拉框 {noticeRight} 右边界不一致");
        } finally {
            window.Close();
        }
    }
}
