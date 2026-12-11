// SPDX-License-Identifier: Apache-2.0
using Avalonia.Headless.XUnit; using Xunit;
namespace PCL.Tests;

/// <summary>
/// 缓存淘汰或清空时不能释放位图的原生内存：图片可能正被 MyImage 绘制，
/// 释放后再次绘制会访问已释放内存，表现为界面卡死甚至直接崩溃。
/// </summary>
public class BitmapEvictionSafetyTests {
    private const string Icon = "avares://PCL.Avalonia/Assets/Images/Icons/NoIcon.png";

    [AvaloniaFact]
    public void Clearing_cache_keeps_bitmaps_alive() {
        global::PCL.MyBitmap.ClearResourceCache();
        var image = new global::PCL.MyBitmap(Icon);
        Assert.NotEqual(System.IntPtr.Zero, image.Pic.Handle);

        global::PCL.MyBitmap.ClearResourceCache();

        // 句柄归零代表原生内存已被释放，之后绘制就是释放后使用
        Assert.NotEqual(System.IntPtr.Zero, image.Pic.Handle);
        Assert.NotNull(image.ToBitmap());
    }

    [AvaloniaFact]
    public void Evicting_cache_keeps_bitmaps_alive() {
        global::PCL.MyBitmap.ClearResourceCache();
        var first = new global::PCL.MyBitmap(Icon);
        // 反复载入同一张图，把缓存推过上限并触发淘汰
        for (var i = 0; i < 120; i++) {
            try { _ = new global::PCL.MyBitmap(Icon); } catch { }
        }
        Assert.NotEqual(System.IntPtr.Zero, first.Pic.Handle);
        Assert.NotNull(first.ToBitmap());
        global::PCL.MyBitmap.ClearResourceCache();
    }
}
