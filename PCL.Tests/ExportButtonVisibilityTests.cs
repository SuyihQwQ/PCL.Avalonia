// SPDX-License-Identifier: Apache-2.0
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Xunit;
namespace PCL.Tests;

/// <summary>
/// 底部悬浮按钮（MyExtraTextButton）必须由页面进入动画展开，
/// 否则 ScaleTransform 会一直停在 0，按钮虽然存在但完全看不见。
/// </summary>
public class ExportButtonVisibilityTests {
    [AvaloniaFact]
    public void Page_enter_animation_shows_extra_text_button() {
        var page = new global::PCL.PageInstanceExport();
        var window = new Window { Width = 900, Height = 700, Content = page };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var btn = page.BtnExport;
        Assert.NotNull(btn);
        Assert.False(btn.Show, "初始状态应为收起");

        // 触发页面进入动画
        var trigger = typeof(global::PCL.MyPageRight).GetMethod("TriggerEnterAnimation",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
        var target = page.PanAllBack ?? (Control)page;
        trigger.Invoke(page, new object?[] { new Control[] { target } });
        for (var i = 0; i < 20; i++) { global::PCL.ModAnimation.AniTimer(16); Dispatcher.UIThread.RunJobs(); }

        Assert.True(btn.Show, "页面进入动画没有展开底部悬浮按钮");
        window.Close();
    }
}
