// SPDX-License-Identifier: Apache-2.0
using Xunit;
namespace PCL.Tests;

/// <summary>网络请求分类要能按域名自动识别，否则「网络代理」里的分类开关对相关请求不生效。</summary>
public class NetCategoryTests {
    [Theory]
    [InlineData("https://api.curseforge.com/v1/mods/238222", "Download")]
    [InlineData("https://edge.forgecdn.net/files/1/2/x.jar", "Download")]
    [InlineData("https://api.modrinth.com/v2/version_files", "Download")]
    [InlineData("https://cdn.modrinth.com/data/x.jar", "Download")]
    [InlineData("https://mod.mcimirror.top/curseforge/v1/mods", "Download")]
    [InlineData("https://bmclapi2.bangbang93.com/neoforge/meta/api", "Download")]
    [InlineData("https://launchermeta.mojang.com/mc/game/version_manifest.json", "Download")]
    [InlineData("https://login.microsoftonline.com/consumers/oauth2/v2.0/token", "Login")]
    [InlineData("https://littleskin.cn/api/yggdrasil", "Login")]
    [InlineData("https://example.com/whatever", "Other")]
    public void Requests_are_classified_by_host(string url, string expected) {
        var category = global::PCL.ModNet.ClassifyRequestCategoryForTests(url);
        Assert.Equal(expected, category.ToString());
    }
}
