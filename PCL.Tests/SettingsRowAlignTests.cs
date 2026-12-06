// SPDX-License-Identifier: Apache-2.0
using Avalonia; using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Threading;
using Xunit;
namespace PCL.Tests;
public class SettingsRowAlignTests {
    [AvaloniaFact]
    public void Notice_row_matches_cache_row() {
        var page = new global::PCL.PageSetupSystem();
        var window = new Window { Width = 614, Height = 700, Content = page };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try {
            var cacheBox = page.TextSystemCache;
            var cacheBtn = page.BtnSystemCacheReset;
            var combo = page.ComboNoticeLevel;
            var noticeBtn = page.BtnNoticeShow;
            var cacheRight = cacheBox.TranslatePoint(new Point(cacheBox.Bounds.Width, 0), page)!.Value.X;
            var comboRight = combo.TranslatePoint(new Point(combo.Bounds.Width, 0), page)!.Value.X;
            Assert.True(Math.Abs(cacheRight - comboRight) < 2, $"下拉框右边界 {comboRight} 与输入框 {cacheRight} 不一致");
            Assert.True(Math.Abs(cacheBox.Bounds.Height - combo.Bounds.Height) < 1.5,
                $"高度不一致：输入框 {cacheBox.Bounds.Height}，下拉框 {combo.Bounds.Height}");
            var cacheBtnRight = cacheBtn.TranslatePoint(new Point(cacheBtn.Bounds.Width, 0), page)!.Value.X;
            var noticeBtnRight = noticeBtn.TranslatePoint(new Point(noticeBtn.Bounds.Width, 0), page)!.Value.X;
            Assert.True(Math.Abs(cacheBtnRight - noticeBtnRight) < 2, $"按钮右边界不一致：{cacheBtnRight} vs {noticeBtnRight}");
        } finally {
            window.Close();
        }
    }
}
