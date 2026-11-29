// SPDX-License-Identifier: Apache-2.0
using Avalonia.Controls; using Avalonia.Headless.XUnit; using Avalonia.Threading; using Xunit;
namespace PCL.Tests;

public class DataFolderUiTests {
    /// <summary>
    /// 程序所在目录不可写时，设置页必须禁用“便携模式”选项，避免用户选了又被回退。
    /// </summary>
    [AvaloniaFact]
    public void Portable_option_disabled_when_exe_folder_unwritable() {
        var page = new global::PCL.PageSetupSystem();
        var window = new Window { Width = 900, Height = 700, Content = page };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try {
            var expected = global::PCL.ModDataPath.IsWritable(global::PCL.ModDataPath.ExeBasePath);
            Assert.Equal(expected, page.RadioDataModePortable.IsEnabled);
            if (!expected) Assert.True(page.RadioDataModePortable.Opacity < 1);
        } finally {
            window.Close();
        }
    }
}
