// SPDX-License-Identifier: Apache-2.0
using System;
using System.Net;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Headless.XUnit;
using Xunit;

namespace PCL.Tests;

/// <summary>
/// 内嵌字体与网络代理设置的回归测试。
/// </summary>
public class FontAndProxyTests {
    private static void WithSetting<T>(string key, T value, Action action) {
        var original = global::PCL.Settings.Get<T>(key);
        try {
            global::PCL.Settings.Set(key, value);
            action();
        } finally {
            global::PCL.Settings.Set(key, original);
        }
    }

    [AvaloniaFact]
    public void Embedded_font_assets_are_packaged() {
        var fonts = new[] {
            "avares://PCL.Avalonia/Assets/Fonts/PCLEnglish.ttf",
            "avares://PCL.Avalonia/Assets/Fonts/MiSans-Regular.ttf",
            "avares://PCL.Avalonia/Assets/Fonts/Twemoji.Mozilla.ttf"
        };
        foreach (var uri in fonts) {
            using var stream = AssetLoader.Open(new Uri(uri));
            Assert.True(stream.Length > 10_000, $"{uri} 大小异常：{stream.Length}");
        }
    }

    [AvaloniaFact]
    public void Embedded_font_families_resolve() {
        var fonts = new (string Uri, string Family)[] {
            ("avares://PCL.Avalonia/Assets/Fonts/PCLEnglish.ttf#PCL English", "PCL English"),
            ("avares://PCL.Avalonia/Assets/Fonts/MiSans-Regular.ttf#MiSans", "MiSans"),
            ("avares://PCL.Avalonia/Assets/Fonts/Twemoji.Mozilla.ttf#Twemoji Mozilla", "Twemoji Mozilla")
        };
        foreach (var (uri, family) in fonts) {
            var ok = FontManager.Current.TryGetGlyphTypeface(new Typeface(new FontFamily(uri)), out var glyph);
            Assert.True(ok, $"{family} 字体未能解析");
            Assert.Equal(family, glyph!.FamilyName);
        }
    }

    [AvaloniaFact]
    public void Font_family_always_uses_embedded_fonts() {
        var family = global::PCL.FontConfig.ActiveFamily();
        Assert.Contains("MiSans", family);
        Assert.Contains("Twemoji", family);
        global::PCL.FontConfig.ApplyRuntime();
        var resource = Assert.IsType<Avalonia.Media.FontFamily>(Avalonia.Application.Current!.Resources["PCLFont"]);
        Assert.Contains("MiSans", resource.ToString());
    }

    [AvaloniaFact]
    public void Proxy_clients_are_rebuilt_after_reset() {
        var first = global::PCL.ModNet.GetSharedHttpClient("unit-test", global::PCL.ModNet.NetRequestCategory.Other, 5);
        var second = global::PCL.ModNet.GetSharedHttpClient("unit-test", global::PCL.ModNet.NetRequestCategory.Other, 5);
        Assert.Same(first, second);
        global::PCL.ModNet.ResetProxyClients();
        var third = global::PCL.ModNet.GetSharedHttpClient("unit-test", global::PCL.ModNet.NetRequestCategory.Other, 5);
        Assert.NotSame(first, third);
    }
}
