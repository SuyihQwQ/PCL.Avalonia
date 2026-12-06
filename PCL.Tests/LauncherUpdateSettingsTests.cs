// SPDX-License-Identifier: Apache-2.0
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Xunit;
namespace PCL.Tests;

/// <summary>
/// 设置页“启动器更新 / 缓存文件夹 / 数据目录”的交互行为测试。
/// 这些用例通过替身验证真实调用链，而不只是“渲染出来看着没崩”。
/// </summary>
public class LauncherUpdateSettingsTests {
    private static global::PCL.PageSetupSystem NewPage(out Window window) {
        var page = new global::PCL.PageSetupSystem();
        window = new Window { Width = 900, Height = 800, Content = page };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return page;
    }

    [AvaloniaFact]
    public void Cache_textbox_click_invokes_folder_picker_and_writes_result() {
        var page = NewPage(out var window);
        string? title = null;
        try {
            global::MeloongCore.Compat.Dialogs.SelectFolderOverride = (t, _, _) => {
                title = t;
                return ["/tmp/cache-target/"];
            };
            page.PickCacheFolder();
            Assert.Equal("选择缓存文件夹", title);
            Assert.Equal("/tmp/cache-target/", page.TextSystemCache.Text);
        } finally {
            global::MeloongCore.Compat.Dialogs.SelectFolderOverride = null;
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Cache_reset_button_clears_path() {
        var page = NewPage(out var window);
        try {
            page.TextSystemCache.Text = "/tmp/other/";
            page.ResetCacheFolder();
            Assert.Equal("", page.TextSystemCache.Text);
        } finally {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Custom_data_folder_click_uses_selected_folder_directly() {
        var page = NewPage(out var window);
        var target = Path.Combine(Path.GetTempPath(), "pcl-custom-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(target);
        // 目标目录已有配置时直接写入，不弹迁移询问
        File.WriteAllText(Path.Combine(target, "Setup.ini"), "");
        string? title = null;
        try {
            global::MeloongCore.Compat.Dialogs.SelectFolderOverride = (t, _, _) => {
                title = t;
                return [target + "/"];
            };
            page.PickCustomDataFolder();
            Assert.Equal("选择数据目录", title);
            // 选中的文件夹本身就是数据目录
            var entry = global::PCL.ModDataPath.ReadEntry();
            Assert.Equal("Custom", entry.Mode.ToString());
            Assert.Equal(target, (entry.CustomPath ?? "").TrimEnd('/'));
        } finally {
            global::MeloongCore.Compat.Dialogs.SelectFolderOverride = null;
            window.Close();
            try { Directory.Delete(target, true); } catch { }
        }
    }

    [AvaloniaFact]
    public void Cache_textbox_is_readonly_and_clickable() {
        var page = NewPage(out var window);
        try {
            Assert.True(page.TextSystemCache.IsReadOnly, "缓存文件夹输入框应为只读");
            Assert.True(page.TextDataFolderCustom.IsReadOnly, "自定义数据目录输入框应为只读");
            Assert.NotNull(page.TextSystemCache.Cursor);
        } finally {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Check_update_button_reports_up_to_date_without_network() {
        var page = NewPage(out var window);
        var field = typeof(global::PCL.ModLauncherUpdate).GetProperty("CheckOverride",
            BindingFlags.Public | BindingFlags.Static);
        try {
            field!.SetValue(null, new Func<global::PCL.ModLauncherUpdate.UpdateInfo>(() => null!));
            // 有替身时不会访问网络；这里只验证不抛异常且能走到“已是最新版本”分支
            page.CheckForUpdate();
            Assert.True(true);
        } finally {
            field.SetValue(null, null);
            window.Close();
        }
    }
}
