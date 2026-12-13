// SPDX-License-Identifier: Apache-2.0
using System; using System.Collections.Generic; using System.Linq; using Avalonia.Controls; using Avalonia.Headless.XUnit;
using Avalonia.Threading; using Xunit;
namespace PCL.Tests;

/// <summary>
/// 每个页面都要能被构造出来。XAML 里少了控件、资源键拼错、类型强转不匹配
/// 都会在构造时抛异常——这正是「界面看着完整、点进去就崩」的常见来源。
/// <para/> 所有页面在同一个用例里构造：每个用例结束时 Avalonia 都要做一次清理，
/// 拆成 35 个用例会显著放大 headless 清理阶段的线程竞争（偶发 Cleanup Failure）。
/// </summary>
public class PageConstructionTests {
    private static readonly Type[] Pages = [
        typeof(global::PCL.PageLaunchLeft),
        typeof(global::PCL.PageLaunchRight),
        typeof(global::PCL.PageSelectLeft),
        typeof(global::PCL.PageSelectRight),
        typeof(global::PCL.PageDownloadLeft),
        typeof(global::PCL.PageDownloadInstall),
        typeof(global::PCL.PageDownloadMod),
        typeof(global::PCL.PageDownloadPack),
        typeof(global::PCL.PageDownloadShader),
        typeof(global::PCL.PageDownloadResourcePack),
        typeof(global::PCL.PageDownloadDataPack),
        typeof(global::PCL.PageDownloadResourceDetail),
        typeof(global::PCL.PageDownloadModify),
        typeof(global::PCL.PageInstanceLeft),
        typeof(global::PCL.PageInstanceOverall),
        typeof(global::PCL.PageInstanceSetup),
        typeof(global::PCL.PageInstanceMod),
        typeof(global::PCL.PageInstanceModDisabled),
        typeof(global::PCL.PageInstanceExport),
        typeof(global::PCL.PageSetupLeft),
        typeof(global::PCL.PageSetupLaunch),
        typeof(global::PCL.PageSetupUI),
        typeof(global::PCL.PageSetupSystem),
        typeof(global::PCL.PageOtherLeft),
        typeof(global::PCL.PageOtherAbout),
        typeof(global::PCL.PageOtherHelp),
        typeof(global::PCL.PageOtherHelpDetail),
        typeof(global::PCL.PageOtherTest),
        typeof(global::PCL.PageSpeedLeft),
        typeof(global::PCL.PageSpeedRight),
        typeof(global::PCL.PageLoginLegacy),
        typeof(global::PCL.PageLoginAuth),
        typeof(global::PCL.PageLoginMs),
        typeof(global::PCL.PageLoginNide),
        typeof(global::PCL.PageLoginYggdrasilConnect),
    ];

    [AvaloniaFact]
    public void Every_page_can_be_constructed() {
        var failures = new List<string>();
        foreach (var pageType in Pages) {
            try {
                var page = Activator.CreateInstance(pageType);
                if (page is not Control) failures.Add($"{pageType.Name}: 不是 Control");
                Dispatcher.UIThread.RunJobs();
            } catch (Exception ex) {
                failures.Add($"{pageType.Name}: {ex.GetType().Name} {ex.Message}");
            }
        }
        Assert.True(failures.Count == 0, "页面构造失败：" + Environment.NewLine + string.Join(Environment.NewLine, failures));
    }
}
