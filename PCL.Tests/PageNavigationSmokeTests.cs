// SPDX-License-Identifier: Apache-2.0
using System; using System.Collections.Generic; using Avalonia.Headless.XUnit; using Avalonia.Threading;
using Xunit;
namespace PCL.Tests;

/// <summary>
/// 在真实主窗口里把所有顶层页面切一遍。
/// 页面切换会跑 InitPages、页面动画、页面 Init/Unloaded 生命周期，
/// 任何「控件找不到 / 资源键不存在 / 强转失败」都会在这里暴露。
/// </summary>
public class PageNavigationSmokeTests {
    [AvaloniaFact]
    public void Switching_every_top_level_page_does_not_throw() {
        var window = new global::PCL.FormMain();
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var failures = new List<string>();
        var pages = new[] {
            global::PCL.FormMain.PageType.Launch,
            global::PCL.FormMain.PageType.Download,
            global::PCL.FormMain.PageType.Setup,
            global::PCL.FormMain.PageType.Other,
            global::PCL.FormMain.PageType.InstanceSelect,
            global::PCL.FormMain.PageType.TaskManager,
            global::PCL.FormMain.PageType.Launch,
        };
        try {
            foreach (var page in pages) {
                try {
                    window.PageChange(page);
                    Dispatcher.UIThread.RunJobs();
                    // 页面切换动画是异步的，推进一次时钟让收尾逻辑（含 AaCode 回调）跑完
                    global::PCL.ModAnimation.AniTimer(500);
                    Dispatcher.UIThread.RunJobs();
                } catch (Exception ex) {
                    failures.Add($"{page}: {ex.GetType().Name} {ex.Message}");
                }
            }
        } finally {
            window.Close();
        }
        Assert.True(failures.Count == 0, "页面切换失败：" + Environment.NewLine + string.Join(Environment.NewLine, failures));
    }

    /// <summary>顶层页面下的各个子页面也切一遍（子页面才是真正有内容的页面）。</summary>
    [AvaloniaFact]
    public void Switching_every_sub_page_does_not_throw() {
        var window = new global::PCL.FormMain();
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var failures = new List<string>();
        var cases = new (global::PCL.FormMain.PageType Page, global::PCL.FormMain.PageSubType Sub)[] {
            (global::PCL.FormMain.PageType.Download, global::PCL.FormMain.PageSubType.DownloadInstall),
            (global::PCL.FormMain.PageType.Download, global::PCL.FormMain.PageSubType.DownloadMod),
            (global::PCL.FormMain.PageType.Download, global::PCL.FormMain.PageSubType.DownloadPack),
            (global::PCL.FormMain.PageType.Download, global::PCL.FormMain.PageSubType.DownloadDataPack),
            (global::PCL.FormMain.PageType.Download, global::PCL.FormMain.PageSubType.DownloadResourcePack),
            (global::PCL.FormMain.PageType.Download, global::PCL.FormMain.PageSubType.DownloadShader),
            (global::PCL.FormMain.PageType.Setup, global::PCL.FormMain.PageSubType.SetupLaunch),
            (global::PCL.FormMain.PageType.Setup, global::PCL.FormMain.PageSubType.SetupUI),
            (global::PCL.FormMain.PageType.Setup, global::PCL.FormMain.PageSubType.SetupSystem),
            (global::PCL.FormMain.PageType.Other, global::PCL.FormMain.PageSubType.OtherHelp),
            (global::PCL.FormMain.PageType.Other, global::PCL.FormMain.PageSubType.OtherAbout),
            (global::PCL.FormMain.PageType.Other, global::PCL.FormMain.PageSubType.OtherTest),
        };
        try {
            foreach (var (page, sub) in cases) {
                try {
                    window.PageChange(page, sub);
                    Dispatcher.UIThread.RunJobs();
                    global::PCL.ModAnimation.AniTimer(500);
                    Dispatcher.UIThread.RunJobs();
                } catch (Exception ex) {
                    failures.Add($"{page}/{sub}: {ex.GetType().Name} {ex.Message}");
                }
            }
        } finally {
            window.Close();
        }
        Assert.True(failures.Count == 0, "子页面切换失败：" + Environment.NewLine + string.Join(Environment.NewLine, failures));
    }
}
