// SPDX-License-Identifier: Apache-2.0
using System; using System.Collections.Generic; using Avalonia.Controls; using Avalonia.Headless.XUnit;
using Avalonia.Threading; using Xunit;
namespace PCL.Tests;

/// <summary>
/// 每个页面都要能被构造出来。XAML 里少了控件、资源键拼错、类型强转不匹配
/// 都会在构造时抛异常——这正是「界面看着完整、点进去就崩」的常见来源。
/// </summary>
public class PageConstructionTests {
    public static IEnumerable<object[]> Pages => [
        [typeof(global::PCL.PageLaunchLeft)],
        [typeof(global::PCL.PageLaunchRight)],
        [typeof(global::PCL.PageSelectLeft)],
        [typeof(global::PCL.PageSelectRight)],
        [typeof(global::PCL.PageDownloadLeft)],
        [typeof(global::PCL.PageDownloadInstall)],
        [typeof(global::PCL.PageDownloadMod)],
        [typeof(global::PCL.PageDownloadPack)],
        [typeof(global::PCL.PageDownloadShader)],
        [typeof(global::PCL.PageDownloadResourcePack)],
        [typeof(global::PCL.PageDownloadDataPack)],
        [typeof(global::PCL.PageInstanceLeft)],
        [typeof(global::PCL.PageInstanceOverall)],
        [typeof(global::PCL.PageInstanceSetup)],
        [typeof(global::PCL.PageInstanceMod)],
        [typeof(global::PCL.PageInstanceExport)],
        [typeof(global::PCL.PageSetupLeft)],
        [typeof(global::PCL.PageSetupLaunch)],
        [typeof(global::PCL.PageSetupUI)],
        [typeof(global::PCL.PageSetupSystem)],
        [typeof(global::PCL.PageOtherLeft)],
        [typeof(global::PCL.PageOtherAbout)],
        [typeof(global::PCL.PageOtherHelp)],
        [typeof(global::PCL.PageOtherHelpDetail)],
        [typeof(global::PCL.PageOtherTest)],
        [typeof(global::PCL.PageSpeedLeft)],
        [typeof(global::PCL.PageSpeedRight)],
        [typeof(global::PCL.PageInstanceModDisabled)],
        [typeof(global::PCL.PageDownloadResourceDetail)],
        [typeof(global::PCL.PageDownloadModify)],
        [typeof(global::PCL.PageLoginLegacy)],
        [typeof(global::PCL.PageLoginAuth)],
        [typeof(global::PCL.PageLoginMs)],
        [typeof(global::PCL.PageLoginNide)],
        [typeof(global::PCL.PageLoginYggdrasilConnect)],
    ];

    [AvaloniaTheory]
    [MemberData(nameof(Pages))]
    public void Page_can_be_constructed(Type pageType) {
        var page = Activator.CreateInstance(pageType);
        Assert.NotNull(page);
        Assert.IsAssignableFrom<Control>(page);
        Dispatcher.UIThread.RunJobs();
    }
}
