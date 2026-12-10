// SPDX-License-Identifier: Apache-2.0
using Xunit;
namespace PCL.Tests;

/// <summary>AppImage 临时挂载目录不应被写进数据目录记录。</summary>
public class AppImageDataPathTests {
    [Theory]
    [InlineData("/tmp/.mount_PCL.AvMAkEho/usr/bin/", true)]
    [InlineData("/home/user/Applications/.mount_x/", true)]
    [InlineData("/home/user/Applications/", false)]
    [InlineData("/opt/PCL.Avalonia", false)]
    [InlineData("", false)]
    public void Ephemeral_mount_paths_are_detected(string path, bool expected) {
        Assert.Equal(expected, global::PCL.ModDataPath.IsEphemeralPath(path));
    }
}
