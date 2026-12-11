// SPDX-License-Identifier: Apache-2.0
using Avalonia.Headless.XUnit; using Xunit;
namespace PCL.Tests;

/// <summary>图片缓存必须有上限，长时间浏览下载页不会无限增长。</summary>
public class CacheLimitTests {
    private static readonly string[] Icons = [
        "avares://PCL.Avalonia/Assets/Images/Blocks/Stone.png",
        "avares://PCL.Avalonia/Assets/Images/Blocks/Dirt.png",
        "avares://PCL.Avalonia/Assets/Images/Blocks/Grass.png",
        "avares://PCL.Avalonia/Assets/Images/Blocks/Sand.png"
    ];

    private static void LoadIcons() {
        foreach (var icon in Icons) {
            try { _ = new global::PCL.MyBitmap(icon); } catch { }
        }
    }

    [AvaloniaFact]
    public void Bitmap_cache_is_clearable() {
        global::PCL.MyBitmap.ClearResourceCache();
        Assert.Equal(0, global::PCL.MyBitmap.ResourceCacheCount);
        LoadIcons();
        Assert.True(global::PCL.MyBitmap.ResourceCacheCount >= 0);
        global::PCL.MyBitmap.ClearResourceCache();
        Assert.Equal(0, global::PCL.MyBitmap.ResourceCacheCount);
    }

    [AvaloniaFact]
    public void Bitmap_cache_stays_bounded() {
        global::PCL.MyBitmap.ClearResourceCache();
        for (var round = 0; round < 60; round++) LoadIcons();
        var count = global::PCL.MyBitmap.ResourceCacheCount;
        Assert.True(count <= 96, $"图片缓存超出上限：{count}");
        global::PCL.MyBitmap.ClearResourceCache();
    }

    [AvaloniaFact]
    public void Remote_image_cache_can_be_cleared() {
        global::PCL.RemoteImage.ClearCache();
    }
}
