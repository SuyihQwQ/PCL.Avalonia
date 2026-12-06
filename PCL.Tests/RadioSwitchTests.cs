// SPDX-License-Identifier: Apache-2.0
using Avalonia; using Avalonia.Controls; using Avalonia.Headless; using Avalonia.Headless.XUnit;
using Avalonia.Input; using Avalonia.Interactivity; using Avalonia.Threading;
using Xunit;
namespace PCL.Tests;

public class RadioSwitchTests {
    private static PointerPressedEventArgs Press(Interactive target) =>
        new(target, new Pointer(0, PointerType.Mouse, true), (Visual)target,
            new Point(5, 5), 0, new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed),
            KeyModifiers.None);

    [AvaloniaFact]
    public void Clicking_random_controls_does_not_open_folder_picker() {
        var page = new global::PCL.PageSetupSystem();
        var window = new Window { Width = 900, Height = 900, Content = page };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var calls = new List<string>();
        try {
            global::MeloongCore.Compat.Dialogs.SelectFolderOverride = (t, _, _) => { calls.Add(t); return []; };
            foreach (var c in new Control[] { page.CheckUpdateRelease, page.RadioDataModeSystem, page.ComboNoticeLevel, page.PanBack }) {
                c.RaiseEvent(Press(c));
                Dispatcher.UIThread.RunJobs();
            }
            Assert.Empty(calls);
        } finally {
            global::MeloongCore.Compat.Dialogs.SelectFolderOverride = null;
            window.Close();
        }
    }
}

public class DataModePickerReentrancyTests {
    [AvaloniaFact]
    public void Cancelling_custom_picker_does_not_reopen_it() {
        var page = new global::PCL.PageSetupSystem();
        var window = new Window { Width = 900, Height = 900, Content = page };
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var calls = 0;
        try {
            global::MeloongCore.Compat.Dialogs.SelectFolderOverride = (_, _, _) => { calls++; return []; };
            // 切到自定义只展开路径行，不应主动弹选择器
            page.RadioDataModeCustom.SetChecked(true, true);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, calls);
            Assert.True(page.PanDataFolderCustom.IsVisible, "自定义路径行没有展开");
            // 再点全局也不应该弹选择器
            page.RadioDataModeSystem.SetChecked(true, true);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, calls);
        } finally {
            global::MeloongCore.Compat.Dialogs.SelectFolderOverride = null;
            window.Close();
        }
    }
}
