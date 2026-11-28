// SPDX-License-Identifier: Apache-2.0
using Avalonia; using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Threading; using Xunit;
namespace PCL.Tests;

public class PageChangeNavTests {
    private static void Settle(int frames = 40) {
        for (var i = 0; i < frames; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); }
    }

    /// <summary>
    /// 程序化切换子页面时，左侧导航必须同步勾选（原版行为），否则会出现
    /// “高亮在不存在的页面上、再点该分类无反应”的问题。
    /// </summary>
    [AvaloniaFact]
    public void Page_change_syncs_left_navigation() {
        var window = new global::PCL.FormMain { Width = 900, Height = 600 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try {
            var frm = global::PCL.ModMain.FrmMain;
            frm.PageChange(new global::PCL.FormMain.PageStackData { Page = global::PCL.FormMain.PageType.Setup },
                global::PCL.FormMain.PageSubType.SetupUI);
            Settle();
            Assert.Equal(global::PCL.FormMain.PageType.Setup, frm.PageCurrent.Page);
            var index = (int)global::PCL.FormMain.PageSubType.SetupUI;
            var item = Assert.IsType<global::PCL.MyListItem>(frm.FrmSetupLeft.PanItem.Children[index]);
            Assert.True(item.Checked, "切换页面后左侧导航应勾选对应项");
        } finally {
            window.Close();
        }
    }

    /// <summary>
    /// 切换动画期间发起的跳转不能被丢弃（原版没有重入拦截）。
    /// </summary>
    [AvaloniaFact]
    public void Page_change_during_animation_is_applied() {
        var window = new global::PCL.FormMain { Width = 900, Height = 600 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try {
            var frm = global::PCL.ModMain.FrmMain;
            frm.PageChange(new global::PCL.FormMain.PageStackData { Page = global::PCL.FormMain.PageType.Setup });
            // 动画尚未结束时立刻再切一页
            frm.PageChange(new global::PCL.FormMain.PageStackData { Page = global::PCL.FormMain.PageType.Other },
                global::PCL.FormMain.PageSubType.OtherAbout);
            Settle(80);
            Assert.Equal(global::PCL.FormMain.PageType.Other, frm.PageCurrent.Page);
            Assert.Equal(global::PCL.FormMain.PageSubType.OtherAbout, frm.PageCurrentSub);
        } finally {
            window.Close();
        }
    }
}
