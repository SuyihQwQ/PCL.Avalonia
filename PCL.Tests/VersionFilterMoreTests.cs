// SPDX-License-Identifier: Apache-2.0
using System.Reflection;
using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Threading;
using Xunit;
namespace PCL.Tests;

public class VersionFilterMoreTests {
    private static readonly Type PageType = typeof(global::PCL.PageDownloadResourceDetail);
    private static readonly MethodInfo Build = PageType.GetMethod("BuildFilterBar", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo AllField = PageType.GetField("AllFilterNames", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo ShownField = PageType.GetField("ShownFilters", BindingFlags.Instance | BindingFlags.NonPublic)!;
    private static readonly FieldInfo ShowAllField = PageType.GetField("ShowAllFilters", BindingFlags.Instance | BindingFlags.NonPublic)!;

    //不挂到窗口上：避免触发 Loaded → LoadPageArguments（需要真实页面参数）
    private static global::PCL.PageDownloadResourceDetail NewPage(out Window window) {
        window = new Window { Width = 800, Height = 600 };
        return new global::PCL.PageDownloadResourceDetail();
    }

    private static List<string> Texts(global::PCL.PageDownloadResourceDetail page) =>
        page.PanFilter.Children.OfType<global::PCL.MyRadioButton>().Select(b => b.Text).ToList();

    /// <summary>
    /// 折叠时显示“更多”，点击后展开全部版本且“更多”消失，不会把整条筛选条清空。
    /// </summary>
    [AvaloniaFact]
    public void More_expands_all_versions() {
        var page = NewPage(out var window);
        try {
            AllField.SetValue(page, new List<string> { "1.21", "1.20", "1.19", "1.18", "1.17", "1.16", "1.12" });
            ShownField.SetValue(page, new List<string> { "1.21", "1.20", "1.19", "1.18" });
            ShowAllField.SetValue(page, false);
            Build.Invoke(page, new object?[] { null });
            Dispatcher.UIThread.RunJobs();

            var before = Texts(page);
            Assert.Contains("更多", before);
            Assert.Equal(6, before.Count); // 全部 + 4 个 + 更多

            // 点击“更多”等价于把 ShowAllFilters 置真后整体重建（事件处理里就是这么做的）
            ShowAllField.SetValue(page, true);
            Build.Invoke(page, new object?[] { "1.21" });
            Dispatcher.UIThread.RunJobs();

            var after = Texts(page);
            Assert.DoesNotContain("更多", after);
            Assert.Equal(8, after.Count); // 全部 + 7 个版本
            Assert.Contains("1.12", after);
        } finally {
            window.Close();
        }
    }
}
