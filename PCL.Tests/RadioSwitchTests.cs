// SPDX-License-Identifier: Apache-2.0
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless; using Avalonia.Headless.XUnit;
using Avalonia.Input; using Avalonia.Interactivity; using Avalonia.Threading;
using Xunit;
namespace PCL.Tests;

/// <summary>数据目录模式切换的交互回归：切换自定义弹一次选择器，取消不应回退到别的模式。</summary>
public class DataModePickerReentrancyTests {
    private static PointerPressedEventArgs Press(Interactive target) =>
        new(target, new Pointer(0, PointerType.Mouse, true), (Visual)target,
            new Point(5, 5), 0, new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
            KeyModifiers.None);

    [AvaloniaFact]
    public void Switching_to_custom_opens_picker_once() {
        var page = new global::PCL.PageSetupSystem();
        var window = new Window { Width = 900, Height = 900, Content = page };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var calls = 0;
        try {
            global::MeloongCore.Compat.Dialogs.SelectFolderOverride = (_, _, _) => { calls++; return []; };
            // 先确保处于全局模式（其它用例可能留下自定义模式的配置）
            if (!page.RadioDataModeSystem.Checked) {
                page.RadioDataModeSystem.SetChecked(true, true);
                Dispatcher.UIThread.RunJobs();
            }
            calls = 0;
            // 切换到自定义：应弹一次选择器
            page.RadioDataModeCustom.SetChecked(true, true);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(1, calls);
            // 取消后仍保持自定义模式
            Assert.True(page.PanDataFolderCustom.IsVisible);
        } finally {
            global::MeloongCore.Compat.Dialogs.SelectFolderOverride = null;
            try { page.RadioDataModeSystem.SetChecked(true, true); } catch { }
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Cancelling_custom_path_change_restores_previous_custom_path() {
        var page = new global::PCL.PageSetupSystem();
        var window = new Window { Width = 900, Height = 900, Content = page };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var target = Path.Combine(Path.GetTempPath(), "pcl-custom-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(target);
        File.WriteAllText(Path.Combine(target, "Setup.ini"), "");
        try {
            // 先成功选一次自定义目录
            global::MeloongCore.Compat.Dialogs.SelectFolderOverride = (_, _, _) => [target + "/"];
            page.PickCustomDataFolder();
            Dispatcher.UIThread.RunJobs();
            var committed = page.TextDataFolderCustom.Text;
            Assert.Contains("pcl-custom-", committed);

            // 再点一次但取消：应回到上一个自定义目录，而不是切到单实例
            global::MeloongCore.Compat.Dialogs.SelectFolderOverride = (_, _, _) => [];
            page.PickCustomDataFolder();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(committed, page.TextDataFolderCustom.Text);
            Assert.True(page.RadioDataModeCustom.Checked, "取消后不应切回单实例模式");
            Assert.Equal("Custom", global::PCL.ModDataPath.ReadEntry().Mode.ToString());
        } finally {
            global::MeloongCore.Compat.Dialogs.SelectFolderOverride = null;
            try { Directory.Delete(target, true); } catch { }
            window.Close();
        }
    }
}
